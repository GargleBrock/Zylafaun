using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Zylafaun.DataAnalytics.Generated.Cantus;
using Zylafaun.DataAnalytics.Analysis;

namespace Zylafaun.DataAnalytics.Tonal;

/// <summary>
/// A monolithic, high-performance in-memory database of all chant melodies.
/// Stores notes in a single contiguous array of compact structs.
/// </summary>
public sealed class ChantCorpus
{
    private static readonly Lazy<ChantCorpus> _lazy = new(() => new ChantCorpus());
    public static ChantCorpus Instance => _lazy.Value;

    /// <summary>
    /// The entire corpus of notes flattened into a single memory block.
    /// </summary>
    public ReadOnlyMemory<ChantNote> Notes { get; }

    /// <summary>
    /// Index of melodies by ID.
    /// </summary>
    public FrozenDictionary<string, ChantMelodyRef> Melodies { get; }

    /// <summary>
    /// Interned text labels indexed by tag ID. Cardinality &lt; 512.
    /// Populated via <see cref="LoadTags"/>.
    /// </summary>
    public FrozenDictionary<ushort, string> TagDictionary { get; private set; } = FrozenDictionary<ushort, string>.Empty;

    /// <summary>
    /// Maps MelodyId → ordered array of tag IDs (one per word).
    /// Populated via <see cref="LoadTags"/>.
    /// </summary>
    public FrozenDictionary<string, ushort[]> MelodyTextMap { get; private set; } = FrozenDictionary<string, ushort[]>.Empty;

    private FrozenDictionary<string, ChantWordAggregate>? _wordAggregates;

    /// <summary>
    /// Corpus-wide aggregate profile per unique word text.
    /// Built lazily on first access after <see cref="LoadTags"/> has been called.
    /// Empty if no tags are loaded.
    /// </summary>
    public FrozenDictionary<string, ChantWordAggregate> WordAggregates =>
        _wordAggregates ??= MelodyTextMap.Count > 0
            ? ChantCorpusHydrator.BuildWordAggregates()
            : FrozenDictionary<string, ChantWordAggregate>.Empty;

    public ChantMelodyRef? GetMelody(string id)
    {
        return Melodies.TryGetValue(id, out var refVal) ? refVal : null;
    }

    /// <summary>
    /// Total memory usage in bytes for the note data.
    /// </summary>
    public int SizeInBytes => Notes.Length * Marshal.SizeOf<ChantNote>();

    /// <summary>
    /// Late-binds text labels to the corpus. Each melody maps to an ordered array
    /// of word-level text strings. Duplicate strings are interned into a compact
    /// tag dictionary (ushort keys).
    /// </summary>
    /// <param name="externalTags">MelodyId → ordered word texts (one string per word).</param>
    public void LoadTags(Dictionary<string, string[]> externalTags)
    {
        var stringToId = new Dictionary<string, ushort>(StringComparer.Ordinal);
        var idToString = new Dictionary<ushort, string>();
        var melodyMap = new Dictionary<string, ushort[]>(externalTags.Count);
        ushort nextId = 0;

        foreach (var (melodyId, words) in externalTags)
        {
            if (!Melodies.ContainsKey(melodyId)) continue;

            var tagIds = new ushort[words.Length];
            for (int i = 0; i < words.Length; i++)
            {
                string text = words[i] ?? string.Empty;
                if (!stringToId.TryGetValue(text, out ushort id))
                {
                    id = nextId++;
                    stringToId[text] = id;
                    idToString[id] = text;
                }
                tagIds[i] = id;
            }
            melodyMap[melodyId] = tagIds;
        }

        TagDictionary = idToString.ToFrozenDictionary();
        MelodyTextMap = melodyMap.ToFrozenDictionary();
        _wordAggregates = null; // Invalidate cached aggregates
    }

    private ChantCorpus()
    {
        var corpusDto = GeneratedCantusMelodyCorpus.Get();
        var noteBuffer = new List<ChantNote>(corpusDto.Melodies.Length * 50); // Estimate ~50 notes per chant
        var melodyIndex = new Dictionary<string, ChantMelodyRef>(corpusDto.Melodies.Length);

        foreach (var entry in corpusDto.Melodies)
        {
            int startOffset = noteBuffer.Count;
            
            // Parse and append notes for this entry
            ParseAndAppend(entry, noteBuffer);

            int length = noteBuffer.Count - startOffset;
            
            // Create reference
            // Default to Mode 1 if missing/parsing fails
            int mode = (entry.Mode > 0 && entry.Mode <= 8) ? entry.Mode : 1;
            
            var melodyRef = new ChantMelodyRef(startOffset, length, entry.MelodyId, mode, entry.Genre ?? "");
            
            // Handle duplicate IDs if they exist (though corpus usually unique)
            if (!melodyIndex.ContainsKey(entry.MelodyId))
            {
                melodyIndex.Add(entry.MelodyId, melodyRef);
            }
        }

        Notes = noteBuffer.ToArray();
        Melodies = melodyIndex.ToFrozenDictionary();
    }

    /// <summary>
    /// Parses a raw Volpiano entry and appends compact notes to the buffer.
    /// Implements a specialized stream parser to avoid intermediate object allocations.
    /// </summary>
    private static void ParseAndAppend(CantusMelodyEntryDto entry, List<ChantNote> buffer)
    {
        string raw = entry.Raw;
        if (string.IsNullOrWhiteSpace(raw)) return;

        // Determine mode-specific values
        int mode = (entry.Mode > 0 && entry.Mode <= 8) ? entry.Mode : 1;
        
        // Modal Final (D=3, E=4, F=5, G=6)
        // Volpiano pitch map: a=0, b=1, c=2, d=3, e=4, f=5, g=6, h=7 (skip i)
        int finalPitch = VolpianoParser.GetModalFinalPitch(mode);

        // Scan state
        bool isDuctus = VolpianoParser.IsDuctus(raw);
        if (isDuctus)
        {
            // Ductus: "1-k-k-h"
            // Skip prefix "1-"
            int start = raw.StartsWith("1-") ? 2 : 0;
            for (int i = start; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '-') continue;

                int? p = VolpianoParser.MapPitch(c);
                if (p.HasValue)
                {
                    sbyte pitch = (sbyte)p.Value;
                    sbyte degree = (sbyte)(pitch - finalPitch + 1);
                    buffer.Add(new ChantNote(pitch, degree, ChantNoteFlags.None));
                }
            }
            return;
        }

        // Full Parsing logic
        int initialBufferCount = buffer.Count;
        ChantNoteFlags pendingFlags = ChantNoteFlags.StartOfPhrase | ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfSyllable | ChantNoteFlags.StartOfNeume;

        // Canonical Volpiano mapping for this corpus pipeline:
        //   -    = intra-neume spacing
        //   --   = inter-syllabic boundary
        //   ---  = inter-word boundary
        //   ---- = inter-phrase boundary (hard phrase split)
        // Seed first note as phrase start for melody-initial context.
        pendingFlags |= ChantNoteFlags.AccentPhrase;

        int iChar = 0;
        int lastNoteIndex = -1;
        int dashCount = 0;

        while (iChar < raw.Length)
        {
            char c = raw[iChar];

            // 1. Handle Boundaries (Dashes)
            if (c == '-')
            {
                dashCount++;
                iChar++;
                continue;
            }

            // If we just finished a run of dashes, apply structural logic
            if (dashCount > 0)
            {
                // Canonical dash hierarchy:
                // ---- (Inter-phrase) -> Next note starts a new phrase
                // ---  (Inter-word)   -> Next note starts a new word (same phrase)
                // --   (Inter-syllabic)-> Next note starts a new syllable/word unit
                // -    (Intra-neume)  -> Next note starts a new neume/syllable unit

                // Mark *previous* note as cadence if significant boundary
                if (lastNoteIndex >= initialBufferCount && dashCount >= 3)
                {
                    // If boundary >= 3, previous note ends a phrase
                    var prevNote = buffer[lastNoteIndex];
                    ChantNoteFlags cadenceFlag = (dashCount >= 4) ? ChantNoteFlags.CadenceConfinal : ChantNoteFlags.CadenceInternal;
                    buffer[lastNoteIndex] = new ChantNote(prevNote.Pitch, prevNote.Degree, prevNote.Flags | cadenceFlag);
                }

                if (dashCount >= 1)
                {
                    pendingFlags |= ChantNoteFlags.StartOfNeume;
                    pendingFlags |= ChantNoteFlags.StartOfSyllable;
                }

                if (dashCount >= 2)
                    pendingFlags |= ChantNoteFlags.StartOfWord;

                if (dashCount >= 3)
                {
                    // Word-level restart emphasis within the current phrase.
                    pendingFlags |= ChantNoteFlags.AccentWord;
                }

                if (dashCount >= 4)
                {
                    // Hard phrase boundary for pseudo-metric handling.
                    pendingFlags |= ChantNoteFlags.StartOfPhrase;
                    pendingFlags |= ChantNoteFlags.AccentPhrase;
                }

                dashCount = 0;
            }

            // 2. Handle Pitches
            int? p = VolpianoParser.MapPitch(c);
            if (p.HasValue)
            {
                sbyte pitch = (sbyte)p.Value;
                sbyte degree = (sbyte)(pitch - finalPitch + 1);

                ChantNoteFlags flags = pendingFlags;
                if (char.IsUpper(c)) flags |= ChantNoteFlags.Liquescent;

                buffer.Add(new ChantNote(pitch, degree, flags));
                lastNoteIndex = buffer.Count - 1;

                // Clear structural start flags
                pendingFlags = ChantNoteFlags.None;
            }
            // 3. Handle Volpiano barline '7' as an internal phrase boundary.
            //    Cantus Volpiano uses '7' for phrase divisions within a melody
            //    (common in Benedicamus Domino and similar multi-chant-section genres).
            else if (c == '7')
            {
                if (lastNoteIndex >= initialBufferCount)
                {
                    var prevNote = buffer[lastNoteIndex];
                    buffer[lastNoteIndex] = new ChantNote(
                        prevNote.Pitch, prevNote.Degree,
                        prevNote.Flags | ChantNoteFlags.CadenceConfinal);
                }
                pendingFlags |= ChantNoteFlags.StartOfPhrase
                              | ChantNoteFlags.AccentPhrase
                              | ChantNoteFlags.StartOfWord
                              | ChantNoteFlags.StartOfNeume
                              | ChantNoteFlags.StartOfSyllable;
            }
            // 4. Other numbers/barlines (1, 3, 4, 5, 6) — ignored in pitch sequence

            iChar++;
        }

        // Post-Processing: Mark Final Note Cadence
        if (lastNoteIndex >= initialBufferCount)
        {
            var finalNote = buffer[lastNoteIndex];
            buffer[lastNoteIndex] = new ChantNote(finalNote.Pitch, finalNote.Degree, finalNote.Flags | ChantNoteFlags.CadenceFinal);
        }

        // Post-Processing: Mark Local Peaks/Valleys
        // Iterate only the notes added for this melody
        int count = buffer.Count - initialBufferCount;
        if (count >= 3)
        {
            for (int i = initialBufferCount + 1; i < buffer.Count - 1; i++)
            {
                sbyte prev = buffer[i - 1].Pitch;
                sbyte curr = buffer[i].Pitch;
                sbyte next = buffer[i + 1].Pitch;

                if (curr > prev && curr > next)
                {
                    var n = buffer[i];
                    buffer[i] = new ChantNote(n.Pitch, n.Degree, n.Flags | ChantNoteFlags.MelodyPeak);
                }
                else if (curr < prev && curr < next)
                {
                    var n = buffer[i];
                    buffer[i] = new ChantNote(n.Pitch, n.Degree, n.Flags | ChantNoteFlags.MelodyValley);
                }
            }
        }

        // Post-Processing: Detect imperfect cadences by pitch content.
        // Pass 1: CadenceInternal notes whose pitch matches the modal Tenor
        // are promoted to CadenceConfinal + CadenceTenor (strongest signal).
        // Pass 2: CadenceInternal notes whose pitch matches other mode-specific
        // interior cadence targets (finalis, mediant, etc.) are tagged with
        // AccentMelodic so the phrase boundary promoter can prefer them.
        PromotePitchSignificantCadences(buffer, initialBufferCount, count, mode);

        // Post-Processing: Smart phrase boundary promotion.
        // When a melody has no internal StartOfPhrase flags (only the implicit
        // melody-initial one), the Volpiano encoding lacks ---- phrase boundaries.
        // Promote the best-spaced CadenceInternal points to CadenceConfinal +
        // StartOfPhrase so the hydrator creates proper phrase groupings and the
        // rhythm allocator applies confinal lengthening to the most structurally
        // significant internal cadences. Pitch-aware: prefers CadenceInternal
        // notes tagged AccentMelodic (landing on a modal interior cadence pitch).
        PromotePhrasesBoundaries(buffer, initialBufferCount, count, mode);
    }

    /// <summary>
    /// Post-processing pass that detects structurally significant interior cadences
    /// by pitch content rather than barline presence alone.
    ///
    /// <b>Pass 1 — Tenor cadences:</b>
    /// Any <see cref="ChantNoteFlags.CadenceInternal"/> note whose absolute diatonic
    /// pitch matches the modal Tenor (reciting tone / dominant) is promoted to
    /// <see cref="ChantNoteFlags.CadenceConfinal"/> | <see cref="ChantNoteFlags.CadenceTenor"/>
    /// and the following note is marked <see cref="ChantNoteFlags.StartOfPhrase"/>.
    ///
    /// <b>Pass 2 — Non-tenor interior cadence pitches:</b>
    /// Remaining <see cref="ChantNoteFlags.CadenceInternal"/> notes whose pitch
    /// matches a mode-specific interior cadence target (finalis, mediant, etc.)
    /// are tagged with <see cref="ChantNoteFlags.AccentMelodic"/> so that
    /// <see cref="PromotePhrasesBoundaries"/> can prefer them when choosing
    /// split locations.
    ///
    /// This runs BEFORE <see cref="PromotePhrasesBoundaries"/> so that the phrase
    /// promotion logic can prefer pitch-significant cadence points when choosing
    /// split locations.
    /// </summary>
    private static void PromotePitchSignificantCadences(List<ChantNote> buffer, int offset, int count, int mode)
    {
        if (count < 3)
            return;

        int tenorPitch = VolpianoParser.GetModalTenorPitch(mode);
        ReadOnlySpan<int> interiorTargets = VolpianoParser.GetModalInteriorCadencePitches(mode);
        int last = offset + count - 1; // exclude the final note (CadenceFinal territory)

        for (int i = offset; i < last; i++)
        {
            var note = buffer[i];

            // Only consider CadenceInternal notes that are NOT already CadenceConfinal.
            if ((note.Flags & ChantNoteFlags.CadenceInternal) == 0)
                continue;
            if ((note.Flags & ChantNoteFlags.CadenceConfinal) != 0)
                continue;

            // Pass 1: Tenor pitch → full promotion to CadenceConfinal + CadenceTenor.
            if (note.Pitch == tenorPitch)
            {
                var promoted = (note.Flags & ~ChantNoteFlags.CadenceInternal)
                             | ChantNoteFlags.CadenceConfinal
                             | ChantNoteFlags.CadenceTenor;
                buffer[i] = new ChantNote(note.Pitch, note.Degree, promoted);

                // Mark the following note as a phrase start.
                if (i + 1 < offset + count)
                {
                    var next = buffer[i + 1];
                    buffer[i + 1] = new ChantNote(
                        next.Pitch, next.Degree,
                        next.Flags | ChantNoteFlags.StartOfPhrase | ChantNoteFlags.AccentPhrase);
                }
                continue;
            }

            // Pass 2: Non-tenor interior cadence target → tag with AccentMelodic.
            // This signals pitch significance to PromotePhrasesBoundaries without
            // altering the cadence hierarchy (the note stays CadenceInternal).
            foreach (int target in interiorTargets)
            {
                if (note.Pitch == target)
                {
                    buffer[i] = new ChantNote(
                        note.Pitch, note.Degree,
                        note.Flags | ChantNoteFlags.AccentMelodic);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Promotes evenly-spaced <see cref="ChantNoteFlags.CadenceInternal"/> points to
    /// <see cref="ChantNoteFlags.CadenceConfinal"/> + <see cref="ChantNoteFlags.StartOfPhrase"/>
    /// when the melody contains no explicit phrase boundaries (no <c>----</c> in Volpiano).
    ///
    /// Target phrase count is derived from the total note count:
    ///   ≤12 notes → no promotion (too short to subdivide),
    ///   ≤20 → 2 phrases (1 split),
    ///   ≤40 → 3 phrases (2 splits),
    ///   else → 4 phrases (3 splits).
    ///
    /// <b>Pitch-aware scoring:</b> Candidates tagged with
    /// <see cref="ChantNoteFlags.AccentMelodic"/> (landing on a mode-specific
    /// interior cadence pitch — finalis, mediant, etc.) receive a distance
    /// bonus, making them preferred over equidistant candidates that lack
    /// pitch significance. This avoids "tenor-fixation" by allowing the
    /// phrase-boundary promoter to choose musically meaningful split points
    /// even when they are not on the reciting tone.
    ///
    /// If there are fewer CadenceInternal candidates than the target split count,
    /// all available candidates are promoted.
    /// </summary>
    private static void PromotePhrasesBoundaries(List<ChantNote> buffer, int offset, int count, int mode)
    {
        if (count <= 12)
            return;

        // Check whether any internal StartOfPhrase flags already exist
        // (skip index 0 which always has StartOfPhrase as the melody opener).
        bool hasExplicitPhrases = false;
        for (int i = offset + 1; i < offset + count; i++)
        {
            if ((buffer[i].Flags & ChantNoteFlags.StartOfPhrase) != 0)
            {
                hasExplicitPhrases = true;
                break;
            }
        }

        if (hasExplicitPhrases)
            return;

        // Collect CadenceInternal note indices (candidate split points).
        // Exclude the last note (that's CadenceFinal territory).
        var candidates = new List<int>();
        for (int i = offset; i < offset + count - 1; i++)
        {
            if ((buffer[i].Flags & ChantNoteFlags.CadenceInternal) != 0)
                candidates.Add(i);
        }

        if (candidates.Count == 0)
            return;

        // Target phrase count based on melody length.
        int targetPhrases = count switch
        {
            <= 20 => 2,
            <= 40 => 3,
            _ => 4
        };

        int targetSplits = targetPhrases - 1;
        if (targetSplits > candidates.Count)
            targetSplits = candidates.Count;

        // Pitch-significance bonus: AccentMelodic-tagged candidates (those landing
        // on a modal interior cadence pitch) have their effective distance from the
        // ideal split point reduced by this factor, biasing selection toward them.
        const double pitchSignificanceBonus = 0.7;

        // Choose split points that divide the melody most evenly, preferring
        // pitch-significant cadence points when candidates are roughly equidistant.
        // Ideal positions: count/(N+1), 2·count/(N+1), ..., N·count/(N+1)
        var chosen = new List<int>();
        var used = new HashSet<int>();
        for (int s = 1; s <= targetSplits; s++)
        {
            double ideal = offset + (double)count * s / (targetSplits + 1);
            int bestIdx = -1;
            double bestScore = double.MaxValue;
            for (int ci = 0; ci < candidates.Count; ci++)
            {
                if (used.Contains(ci)) continue;
                double dist = Math.Abs(candidates[ci] - ideal);

                // Reduce effective distance for pitch-significant candidates.
                bool isPitchSignificant =
                    (buffer[candidates[ci]].Flags & ChantNoteFlags.AccentMelodic) != 0;
                double score = isPitchSignificant ? dist * pitchSignificanceBonus : dist;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = ci;
                }
            }
            if (bestIdx >= 0)
            {
                used.Add(bestIdx);
                chosen.Add(candidates[bestIdx]);
            }
        }

        // Apply promotions
        foreach (int idx in chosen)
        {
            var note = buffer[idx];
            // Promote CadenceInternal → CadenceConfinal
            var newFlags = (note.Flags & ~ChantNoteFlags.CadenceInternal)
                         | ChantNoteFlags.CadenceConfinal;
            buffer[idx] = new ChantNote(note.Pitch, note.Degree, newFlags);

            // Mark the following note as a phrase start
            if (idx + 1 < offset + count)
            {
                var next = buffer[idx + 1];
                buffer[idx + 1] = new ChantNote(
                    next.Pitch, next.Degree,
                    next.Flags | ChantNoteFlags.StartOfPhrase | ChantNoteFlags.AccentPhrase);
            }
        }
    }
}
