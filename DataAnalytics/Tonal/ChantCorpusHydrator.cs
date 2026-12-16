using System.Collections.Frozen;
using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Analysis;

namespace Zylafaun.DataAnalytics.Tonal;

/// <summary>
/// Hydraulic Factory that inflates the compact ChantCorpus into rich Domain Objects.
/// </summary>
public static class ChantCorpusHydrator
{
    /// <summary>
    /// Inflates a specific melody from the corpus into a rich object hierarchy.
    /// </summary>
    public static ChantMelody HydrateMelody(ChantMelodyRef melodyRef)
    {
        var corpus = ChantCorpus.Instance;
        var rawNotes = corpus.Notes.Slice(melodyRef.Offset, melodyRef.Length);

        // Resolve text tags for this melody (if loaded)
        ushort[]? tagIds = null;
        corpus.MelodyTextMap.TryGetValue(melodyRef.Id, out tagIds);
        int wordIndex = 0;

        var phrases = new List<ChantPhrase>();
        var currentPhraseWords = new List<ChantWord>();
        var currentWordNeumes = new List<ChantNeume>();
        var currentNeumeRawNotes = new List<ChantNote>();

        var span = rawNotes.Span;
        for (int i = 0; i < span.Length; i++)
        {
            var note = span[i];

            // Check boundaries
            bool isStartOfNeume = (note.Flags & ChantNoteFlags.StartOfNeume) != 0;
            bool isStartOfWord = (note.Flags & ChantNoteFlags.StartOfWord) != 0;
            bool isStartOfPhrase = (note.Flags & ChantNoteFlags.StartOfPhrase) != 0;

            // Any high-level start implies lower-level starts conceptually, 
            // but we rely on flags having been set or we assume hierarchy.
            // Safe bet: if StartOfPhrase, we must flush everything.

            if (i > 0)
            {
                if (isStartOfPhrase)
                {
                    FlushNeume(currentNeumeRawNotes, currentWordNeumes);
                    FlushWord(currentWordNeumes, currentPhraseWords, ResolveTag(tagIds, corpus.TagDictionary, ref wordIndex));
                    FlushPhrase(currentPhraseWords, phrases);
                }
                else if (isStartOfWord)
                {
                    FlushNeume(currentNeumeRawNotes, currentWordNeumes);
                    FlushWord(currentWordNeumes, currentPhraseWords, ResolveTag(tagIds, corpus.TagDictionary, ref wordIndex));
                }
                else if (isStartOfNeume)
                {
                    FlushNeume(currentNeumeRawNotes, currentWordNeumes);
                }
            }

            currentNeumeRawNotes.Add(note);
        }

        // Final flush
        FlushNeume(currentNeumeRawNotes, currentWordNeumes);
        FlushWord(currentWordNeumes, currentPhraseWords, ResolveTag(tagIds, corpus.TagDictionary, ref wordIndex));
        FlushPhrase(currentPhraseWords, phrases);

        return new ChantMelody(melodyRef.Id, melodyRef.Mode, phrases);
    }

    private static void FlushNeume(List<ChantNote> rawNotes, List<ChantNeume> neumeAccumulator)
    {
        if (rawNotes.Count == 0) return;
        
        // 1. Classify
        var neumeType = ClassifyNeume(rawNotes);
        
        // 2. Create Views
        var views = rawNotes.Select(n => new ChantNoteView(
            n.Pitch,
            n.Degree,
            n.Flags,
            neumeType
        )).ToImmutableList();
        
        // 3. Create Neume
        neumeAccumulator.Add(new ChantNeume(neumeType, views));
        
        rawNotes.Clear();
    }
    
    private static void FlushWord(List<ChantNeume> neumeBuffer, List<ChantWord> wordAccumulator, string text = "")
    {
        if (neumeBuffer.Count == 0) return;
        var profile = ComputeProfile(neumeBuffer);
        wordAccumulator.Add(new ChantWord(neumeBuffer, text, profile));
        neumeBuffer.Clear();
    }

    private static string ResolveTag(
        ushort[]? tagIds,
        System.Collections.Frozen.FrozenDictionary<ushort, string> tagDictionary,
        ref int wordIndex)
    {
        if (tagIds is null || wordIndex >= tagIds.Length) return "";
        ushort id = tagIds[wordIndex++];
        return tagDictionary.TryGetValue(id, out var text) ? text : "";
    }

    private static ChantWordProfile ComputeProfile(List<ChantNeume> neumes)
    {
        int neumeCount = neumes.Count;
        if (neumeCount == 0) return ChantWordProfile.Empty;

        sbyte lo = sbyte.MaxValue, hi = sbyte.MinValue;
        bool hasAccent = false;
        bool hasCadence = false;
        int noteCount = 0;

        // Collect all pitches and scan flags in a single pass
        var pitches = new List<sbyte>();
        foreach (var neume in neumes)
        {
            foreach (var n in neume.Notes)
            {
                pitches.Add(n.Pitch);
                if (n.Pitch < lo) lo = n.Pitch;
                if (n.Pitch > hi) hi = n.Pitch;

                var f = n.Flags;
                if ((f & (ChantNoteFlags.AccentWord | ChantNoteFlags.AccentPhrase)) != 0)
                    hasAccent = true;
                if ((f & (ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal | ChantNoteFlags.CadenceInternal)) != 0)
                    hasCadence = true;

                noteCount++;
            }
        }

        var contour = ClassifyContour(pitches, lo, hi);
        return new ChantWordProfile(contour, noteCount, neumeCount, lo, hi, hasAccent, hasCadence);
    }

    private static MelodicContour ClassifyContour(List<sbyte> pitches, sbyte lo, sbyte hi)
    {
        if (pitches.Count <= 1 || lo == hi)
            return MelodicContour.Static;

        sbyte first = pitches[0];
        sbyte last = pitches[^1];

        // Find positions of global extremes (first occurrence)
        int peakIdx = 0, valleyIdx = 0;
        for (int i = 1; i < pitches.Count; i++)
        {
            if (pitches[i] > pitches[peakIdx]) peakIdx = i;
            if (pitches[i] < pitches[valleyIdx]) valleyIdx = i;
        }

        bool peakInterior = peakIdx > 0 && peakIdx < pitches.Count - 1;
        bool valleyInterior = valleyIdx > 0 && valleyIdx < pitches.Count - 1;

        // Arch: peak in interior, higher than both endpoints
        if (peakInterior && pitches[peakIdx] > first && pitches[peakIdx] > last)
        {
            // If there's also an interior valley after the peak, could be undulating
            if (valleyInterior && valleyIdx > peakIdx && pitches[valleyIdx] < first && pitches[valleyIdx] < last)
                return MelodicContour.Undulating;
            return MelodicContour.Arch;
        }

        // Valley: trough in interior, lower than both endpoints
        if (valleyInterior && pitches[valleyIdx] < first && pitches[valleyIdx] < last)
        {
            if (peakInterior && peakIdx > valleyIdx && pitches[peakIdx] > first && pitches[peakIdx] > last)
                return MelodicContour.Undulating;
            return MelodicContour.Valley;
        }

        // Simple directional: compare endpoints
        if (last > first) return MelodicContour.Ascending;
        if (last < first) return MelodicContour.Descending;

        // Same endpoint pitches but not static (interior motion)
        return MelodicContour.Undulating;
    }
    
    /// <summary>
    /// Hydrates all tagged melodies and aggregates word profiles by unique text.
    /// Returns one <see cref="ChantWordAggregate"/> per unique word observed.
    /// </summary>
    public static FrozenDictionary<string, ChantWordAggregate> BuildWordAggregates()
    {
        var corpus = ChantCorpus.Instance;

        // Collect profiles grouped by word text
        var buckets = new Dictionary<string, List<ChantWordProfile>>(StringComparer.Ordinal);

        foreach (var (melodyId, melodyRef) in corpus.Melodies)
        {
            // Only process melodies that have text tags loaded
            if (!corpus.MelodyTextMap.ContainsKey(melodyId)) continue;

            var melody = HydrateMelody(melodyRef);
            foreach (var phrase in melody.Phrases)
            {
                foreach (var word in phrase.Words)
                {
                    if (string.IsNullOrEmpty(word.Text)) continue;

                    if (!buckets.TryGetValue(word.Text, out var list))
                    {
                        list = [];
                        buckets[word.Text] = list;
                    }
                    list.Add(word.Profile);
                }
            }
        }

        // Aggregate each bucket
        var result = new Dictionary<string, ChantWordAggregate>(buckets.Count, StringComparer.Ordinal);
        foreach (var (text, profiles) in buckets)
        {
            result[text] = Aggregate(text, profiles);
        }

        return result.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static ChantWordAggregate Aggregate(string text, List<ChantWordProfile> profiles)
    {
        int count = profiles.Count;

        // Contour distribution → predominant
        var contourCounts = new Dictionary<MelodicContour, int>();
        var noteCounts = new List<int>(count);
        var ambitusValues = new List<int>(count);
        int accents = 0, cadences = 0, melismatic = 0;

        foreach (var p in profiles)
        {
            contourCounts[p.Contour] = contourCounts.GetValueOrDefault(p.Contour) + 1;
            noteCounts.Add(p.NoteCount);
            ambitusValues.Add(p.Ambitus);
            if (p.HasAccent) accents++;
            if (p.HasCadence) cadences++;
            if (p.IsMelismatic) melismatic++;
        }

        var predominant = contourCounts.MaxBy(kv => kv.Value).Key;

        noteCounts.Sort();
        ambitusValues.Sort();

        return new ChantWordAggregate(
            Text: text,
            OccurrenceCount: count,
            PredominantContour: predominant,
            MedianNoteCount: noteCounts[count / 2],
            MinNoteCount: noteCounts[0],
            MaxNoteCount: noteCounts[^1],
            MedianAmbitus: ambitusValues[count / 2],
            AccentRate: (double)accents / count,
            CadenceRate: (double)cadences / count,
            MelismaticRate: (double)melismatic / count
        );
    }

    // ══════════════════════════════════════════════════════════════════
    // Degree Conversion (corpus diatonic pitch → ChantSchematic semitones)
    // ══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Semitone offsets within one diatonic octave (A=0, B=2, C=3, D=5, E=7, F=8, G=10).
    /// </summary>
    private static ReadOnlySpan<int> OctaveSemitones => [0, 2, 3, 5, 7, 8, 10];

    /// <summary>
    /// Converts a diatonic pitch index (as stored in <see cref="ChantNote.Pitch"/>) to
    /// an absolute semitone value. The pitch index follows the A‑B‑C‑D‑E‑F‑G cycle
    /// with period 7 (A=0, D=3, G=6, A'=7, …).
    /// </summary>
    public static int DiatonicPitchToSemitone(int diatonicPitch)
    {
        // Floor-safe modular arithmetic for negative pitches
        int remainder = ((diatonicPitch % 7) + 7) % 7;
        int octave = (diatonicPitch - remainder) / 7;
        return octave * 12 + OctaveSemitones[remainder];
    }

    /// <summary>
    /// Extracts scale degrees (diatonic step positions relative to the modal finalis:
    /// finalis = 0, each ascending scale step = +1, octave = +7) from a hydrated
    /// <see cref="ChantWord"/>, producing a sequence directly compatible with
    /// <c>ChantSchematic.Degrees</c>.
    /// </summary>
    public static ImmutableArray<int> ExtractDegrees(ChantWord word, int mode)
    {
        int finalisDiatonic = VolpianoParser.GetModalFinalPitch(mode);

        var builder = ImmutableArray.CreateBuilder<int>(word.Profile.NoteCount);
        foreach (var neume in word.Neumes)
        {
            foreach (var note in neume.Notes)
            {
                builder.Add(note.Pitch - finalisDiatonic);
            }
        }
        return builder.MoveToImmutable();
    }

    /// <summary>
    /// Extracts per-note structural flags from a hydrated <see cref="ChantWord"/> in note order.
    /// </summary>
    public static ImmutableArray<ChantNoteFlags> ExtractNoteFlags(ChantWord word)
    {
        var builder = ImmutableArray.CreateBuilder<ChantNoteFlags>(word.Profile.NoteCount);
        foreach (var neume in word.Neumes)
        {
            foreach (var note in neume.Notes)
            {
                builder.Add(note.Flags);
            }
        }
        return builder.MoveToImmutable();
    }

    // ══════════════════════════════════════════════════════════════════
    // Corpus Query Layer
    // ══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Searches the corpus for words whose mode and profile match the given criteria,
    /// returning their pitch-degree sequences ready for <c>ChantSchematic</c> consumption.
    /// </summary>
    /// <param name="mode">Gregorian mode (1–8). Only melodies in this mode are considered.</param>
    /// <param name="contour">If specified, only words with this predominant contour are returned.</param>
    /// <param name="minNotes">Minimum note count (inclusive). Null = no lower bound.</param>
    /// <param name="maxNotes">Maximum note count (inclusive). Null = no upper bound.</param>
    /// <param name="requireCadence">If true, only words containing a cadence flag are returned.</param>
    /// <returns>All matching candidates, each containing extracted degrees and the source profile.</returns>
    public static List<CorpusWordQueryCandidate> QueryCorpusWords(
        int mode,
        MelodicContour? contour = null,
        int? minNotes = null,
        int? maxNotes = null,
        bool? requireCadence = null)
    {
        var corpus = ChantCorpus.Instance;
        var candidates = new List<CorpusWordQueryCandidate>();

        foreach (var (_, melodyRef) in corpus.Melodies)
        {
            if (melodyRef.Mode != mode) continue;

            var melody = HydrateMelody(melodyRef);
            foreach (var phrase in melody.Phrases)
            {
                foreach (var word in phrase.Words)
                {
                    var p = word.Profile;
                    if (p.NoteCount == 0) continue;

                    if (contour.HasValue && p.Contour != contour.Value) continue;
                    if (minNotes.HasValue && p.NoteCount < minNotes.Value) continue;
                    if (maxNotes.HasValue && p.NoteCount > maxNotes.Value) continue;
                    if (requireCadence == true && !p.HasCadence) continue;

                    candidates.Add(new CorpusWordQueryCandidate(
                        ExtractDegrees(word, mode),
                        ExtractNoteFlags(word),
                        p));
                }
            }
        }

        return candidates;
    }

    // ══════════════════════════════════════════════════════════════════
    // Whole-Melody Query (Corpus Fitting γ pathway)
    // ══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Searches the corpus for complete melodies matching the given mode and optional
    /// genre filter, returning hydrated <see cref="CorpusMelodyCandidate"/> instances
    /// ready for component-level corpus fitting.
    ///
    /// <para>This is the γ (corpus fitting) pathway query — it operates at the
    /// chant-unit level, returning whole melodies with per-phrase degree sequences,
    /// unlike <see cref="QueryCorpusWords"/> which operates at the word level.</para>
    /// </summary>
    /// <param name="mode">Gregorian mode (1–8). Only melodies in this mode are considered.</param>
    /// <param name="genreCode">
    /// Optional Cantus genre code (e.g., "a" for antiphon, "R" for responsory).
    /// When null, all genres are considered.
    /// </param>
    /// <param name="maxResults">Maximum number of candidates to return.</param>
    /// <returns>Matching corpus melodies with pre-extracted degree sequences.</returns>
    public static List<CorpusMelodyCandidate> QueryCorpusMelodies(
        int mode,
        string? genreCode = null,
        int maxResults = 64)
    {
        var corpus = ChantCorpus.Instance;
        var candidates = new List<CorpusMelodyCandidate>();

        foreach (var (_, melodyRef) in corpus.Melodies)
        {
            if (melodyRef.Mode != mode) continue;
            if (genreCode is not null && !string.Equals(melodyRef.Genre, genreCode, StringComparison.OrdinalIgnoreCase))
                continue;

            var melody = HydrateMelody(melodyRef);
            if (melody.Phrases.Count == 0) continue;

            int finalisDiatonic = Analysis.VolpianoParser.GetModalFinalPitch(mode);

            // Extract degrees and note flags per phrase
            var phraseDegrees = new List<ImmutableArray<int>>(melody.Phrases.Count);
            var phraseFlags = new List<ImmutableArray<ChantNoteFlags>>(melody.Phrases.Count);
            int totalNotes = 0;
            foreach (var phrase in melody.Phrases)
            {
                var builder = ImmutableArray.CreateBuilder<int>();
                var flagBuilder = ImmutableArray.CreateBuilder<ChantNoteFlags>();
                foreach (var word in phrase.Words)
                {
                    foreach (var neume in word.Neumes)
                    {
                        foreach (var note in neume.Notes)
                        {
                            builder.Add(note.Pitch - finalisDiatonic);
                            flagBuilder.Add(note.Flags);
                        }
                    }
                }
                if (builder.Count > 0)
                {
                    phraseDegrees.Add(builder.ToImmutable());
                    phraseFlags.Add(flagBuilder.ToImmutable());
                    totalNotes += builder.Count;
                }
            }

            if (phraseDegrees.Count == 0) continue;

            candidates.Add(new CorpusMelodyCandidate(
                melodyRef.Id,
                melodyRef.Genre,
                phraseDegrees,
                phraseFlags,
                totalNotes));

            if (candidates.Count >= maxResults)
                break;
        }

        return candidates;
    }

    private static void FlushPhrase(List<ChantWord> wordBuffer, List<ChantPhrase> phraseAccumulator)
    {
        if (wordBuffer.Count == 0) return;
        phraseAccumulator.Add(new ChantPhrase(wordBuffer));
        wordBuffer.Clear();
    }

    private static ChantNeumeType ClassifyNeume(List<ChantNote> notes)
    {
        int count = notes.Count;
        if (count == 1)
        {
            // If it's a Virga (tailed note), flagged in some way? 
            // For now, Punctum is the standard single note.
            // If the note has "Virga" flag (not in current set), we'd use it.
            // Default to Punctum.
            return ChantNeumeType.Punctum;
        }

        // 2 notes
        if (count == 2)
        {
            int p0 = notes[0].Pitch;
            int p1 = notes[1].Pitch;

            if (p1 > p0) return ChantNeumeType.Podatus;
            if (p1 < p0) return ChantNeumeType.Clivis;
            return ChantNeumeType.Distropha;
        }

        // 3 notes
        if (count == 3)
        {
            int p0 = notes[0].Pitch;
            int p1 = notes[1].Pitch;
            int p2 = notes[2].Pitch;

            bool up1 = p1 > p0;
            bool down1 = p1 < p0;
            bool up2 = p2 > p1;
            bool down2 = p2 < p1;

            if (p0 == p1 && p1 == p2) return ChantNeumeType.Tristropha;

            if (up1 && down2) return ChantNeumeType.Torculus;    // L-H-L
            if (down1 && up2) return ChantNeumeType.Porrectus;   // H-L-H
            if (up1 && up2) return ChantNeumeType.Scandicus;     // L-M-H
            if (down1 && down2) return ChantNeumeType.Climacus;  // H-M-L

            // Specials
            if (p0 == p1 && down2) return ChantNeumeType.Pressus; // H-H-L
            if (p0 == p1 && up2) return ChantNeumeType.Salicus;   // L-L-H (Oriscus-like)

            // Fallback for irregular 3-note shapes
            return ChantNeumeType.Compound;
        }

        return ChantNeumeType.Compound;
    }
}
