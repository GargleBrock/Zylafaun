using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C12 (2026-08-03) as AMENDED 2026-08-09 and 2026-11-08: an imported
    // MODAL CHANT melody serving as a cantus firmus is normalized
    // PROPORTIONALLY — his 2026-08-09 correction of the original build, which
    // had flattened every tone to an identical whole note: "By normalized, I
    // meant everything should be increased in length proportionally so that
    // the longest notes were those used in practice." Every duration is
    // multiplied by ONE factor and keeps its proportion to the others, so the
    // chant KEEPS its rhythmic profile.
    //
    // THIRD AMENDMENT (2026-11-08, his "2b for sure"): the factor makes the
    // chant's MOST COMMON sounding value (tied chains merged — a tie is one
    // sound) the semibreve, not its longest; and NOTHING IS ABSORBED — every
    // sounding note stays a cantus tone. It replaces the 2026-08-09 minim
    // floor and its absorption, which with the longest value as the reference
    // let one long note of a chant written mostly in eighths make every other
    // note an "ornament": a 312-note chant kept 27 tones, its reciting tone and
    // final. Repeated pitches are all kept (his 2026-08-09 repercussion rule
    // kept them above the floor; there is no floor now).
    //
    // Unchanged: (b) the inter-phrase breath stays EXACTLY ONE SEMIBREVE
    // regardless of the source gap (C15's breath rule and the Form B
    // pre-imitation detection built on it). Every tone is SNAPPED to the
    // practice's duration lattice (minim, dotted minim, semibreve, dotted
    // semibreve, breve — ties round down): a value scaled below the minim
    // becomes the minim, one beyond the breve the breve — "those used in
    // practice" read literally [DESIGNER].
    //
    // Ruling C15/C18.3 stands: a WORD-LEVEL breath (a same-phrase gap) inserts
    // no time — the preceding tone gives up its last CROTCHET as the breath
    // rest (for a semibreve tone that is exactly the old dotted-half shape).
    //
    // Scope, as ruled: modal chant melodies ONLY — an asset with Gregorian
    // generator provenance or a chant recipe. Every other asset returns
    // unchanged. The normalization is a property of the melody's USE as a
    // cantus firmus: the store asset itself is never touched; this produces a
    // derived, counterpoint-internal asset that is never registered or edited.
    //
    // Asset-adapter territory (like CounterpointAssetAdapter): this is the
    // layer where ZyNote / ChannelBar_Voice / MelodyAsset meet the counterpoint
    // pipeline. Applied at every import seam and IDEMPOTENT, so a path that
    // normalizes twice (deployment, then composer) does no second work. The
    // idempotency mechanics: a normalized asset re-enters with its most common
    // value already the semibreve once its word-breath shapes are read back (a
    // same-phrase gap of exactly one crotchet given back to the tone before
    // it) — scale factor 1, every tone already on the lattice, phrase gaps of
    // exactly one semibreve re-inserted identically, so re-shortening
    // reproduces the input.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Rewrites a modal chant cantus-firmus asset by proportional scaling
    /// (ruling C12 as amended 2026-08-09 and 2026-11-08): the most common
    /// sounding value becomes one semibreve, every other duration keeps its
    /// proportion, and every note is kept, snapped to the practice's duration
    /// lattice (minim to breve). Non-chant assets, a-metric assets, and
    /// already-normalized assets are returned unchanged (same instance).
    /// </summary>
    public static class CantusFirmusSemibreveNormalizer
    {
        private const ulong Semibreve = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Minim = Semibreve / 2;
        // Ruling C15/C18.3: the word-level breath rest is the tone's last
        // crotchet — no time inserted.
        private const ulong Crotchet = Semibreve / 4;
        // The practice's cantus duration lattice (his (a) + the snap rule).
        private static readonly ulong[] SnapLattice =
            { Minim, Semibreve / 4 * 3, Semibreve, Semibreve / 2 * 3, Semibreve * 2 };

        public static MelodyAsset Normalize(MelodyAsset asset)
        {
            if (asset is null) throw new ArgumentNullException(nameof(asset));

            // Modal chant only (the ruling's scope). A-metric assets never enter
            // the counterpoint pipeline; leave them for its own refusal message.
            if (asset.BarKind == SurfaceBarKind.Ametric)
                return asset;
            bool isModalChant =
                asset.GeneratorProvenance == MelodyAsset.GeneratorGregorian
                || asset.Recipe is not null;
            if (!isModalChant)
                return asset;

            var chains = MergeTiedChains(asset, out var sourceNotes);
            if (chains.Count == 0)
                return asset;

            // Breath gaps classify by phrase provenance (C15/C18.3): a gap
            // between two notes of the SAME phrase is a WORD-LEVEL breath (no
            // time inserted; the preceding tone gives up its last crotchet); a
            // gap between DIFFERENT phrases — or one with no resolvable
            // provenance, the C12 default — is a PHRASE breath, exactly one
            // semibreve of silence (his (b)), so phrase articulation stays
            // structurally present for the form tree and the drone planner.
            var phraseOf = ResolvePhrases(asset, chains);

            // ── Pass 1: the proportional scale, set by the MOST COMMON value ──
            // C12 third amendment (2026-11-08, his "2b"): the factor makes the
            // chant's most common sounding length (tied chains merged) the
            // semibreve. Idempotency: a same-phrase gap of exactly one crotchet
            // after a tone may be this normalizer's own word-breath shape, so the
            // lengths are first read with that crotchet given back; when the most
            // common of THOSE is already the semibreve the asset is read as
            // normalized (factor 1, the given-back lengths standing).
            var raw = new ulong[chains.Count];
            var givenBack = new ulong[chains.Count];
            for (int i = 0; i < chains.Count; i++)
            {
                raw[i] = chains[i].Length;
                givenBack[i] = chains[i].Length;
                if (i + 1 < chains.Count)
                {
                    ulong gap = chains[i + 1].Start > chains[i].End
                        ? chains[i + 1].Start - chains[i].End : 0UL;
                    if (gap == Crotchet && SamePhrase(phraseOf, i, i + 1))
                        givenBack[i] += gap;
                }
            }
            bool unscaled = MostCommon(givenBack) == Semibreve;
            var baseLengths = unscaled ? givenBack : raw;
            ulong reference = unscaled ? Semibreve : MostCommon(raw);
            ulong Scale(ulong x) => unscaled ? x : (ulong)((UInt128)x * Semibreve / reference);

            // ── Pass 2: snap to the practice lattice, classify boundaries, place ──
            // Nothing is absorbed (his "2b"): every sounding note stays a cantus
            // tone, a value scaled below the minim lengthened to the minim and one
            // beyond the breve held to the breve by the snap.
            ulong pos = 0;
            bool alreadyNormalized = true;
            var placed = new List<(ZyNote Head, ulong NewStart, ulong NewLength,
                NoteProvenance Provenance)>(chains.Count);
            for (int j = 0; j < chains.Count; j++)
            {
                ulong slot = SnapToLattice(Scale(baseLengths[j]));

                // The boundary after this tone: a PHRASE-level gap inserts one
                // semibreve; a WORD-level gap marks the breath that shortens this
                // tone. A phrase-final tone is never shortened.
                bool gapAfter = j + 1 < chains.Count && chains[j + 1].Start > chains[j].End;
                bool wordBreathAfter = gapAfter && SamePhrase(phraseOf, j, j + 1);
                int phraseGapsAfter = gapAfter && !wordBreathAfter ? 1 : 0;
                ulong sounding = wordBreathAfter ? slot - Crotchet : slot;

                var chain = chains[j];
                // D124 Stage C provenance: a tone whose sounding length survives
                // untouched is Identical; any duration change (the scale, the snap,
                // the word-breath crotchet) is Rescaled. No tones fuse now, so
                // nothing is Merged; pitch never changes in this pass.
                var relation = sounding == chain.Length
                    ? SourceRelationKind.Identical
                    : SourceRelationKind.Rescaled;
                placed.Add((chain.Head, pos, sounding,
                    new NoteProvenance(chain.HeadIndex, relation)));
                if (chain.NoteCount != 1 || chain.Length != sounding || chain.Start != pos)
                    alreadyNormalized = false;

                pos += slot;
                if (j + 1 < chains.Count)
                    pos += Semibreve * (ulong)phraseGapsAfter;
            }

            if (alreadyNormalized)
                return asset;

            // One bar holds the whole normalized line (the WriteFreeVoice
            // precedent): bar-local StartTime and AbsoluteStartTime coincide, so
            // the AbsoluteStartTime readers (PhraseSpanExtractor, ReadCfEvents,
            // TwoSidedTreeBuilder) and the bar-accumulating reader
            // (ReadGivenVoice) agree on every position.
            var bar = new ChannelBar_Voice(channelIndex: asset.ChannelKey, measureNumber: 1);
            foreach (var (head, newStart, newLength, provenance) in placed)
            {
                var note = new ZyNote(
                    startTime: newStart,
                    duration: newLength,
                    pitch: head.MidiNoteNum,
                    velocity: head.Velocity,
                    channel: asset.ChannelKey,
                    sourceKind: head.SourceKind)
                {
                    MetricLength = ChrononTime.ToMetricLength(newLength),
                    // Phrase form is note-level provenance (PhraseSpanExtractor);
                    // the merged chain's head carries the word link.
                    ProgenitorLink = head.ProgenitorLink,
                    AbsoluteStartTime = newStart,
                    // D124 Stage C: which source tone this cantus tone IS, and
                    // how it relates (Identical/Rescaled/Merged). The index
                    // points into CantusSourceTones below, embedded on the
                    // assembled composition as the frozen source layer.
                    Provenance = provenance,
                };
                bar.AddEvent(note);
            }

            // D124.2: the ORIGINAL pre-normalization tones, one per stored
            // note in the exact flattened order the provenance indices name.
            var sourceTones = ImmutableArray.CreateBuilder<CantusSourceTone>(sourceNotes.Count);
            foreach (var n in sourceNotes)
                sourceTones.Add(new CantusSourceTone(
                    n.AbsoluteStartTime, n.MetricChronons ?? 0UL, n.MidiNoteNum,
                    n.Tie & TieFlags.Both));

            return asset with
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                TotalChronons = pos,
                CantusSourceTones = sourceTones.MoveToImmutable(),
                // Timeline-bound extras do not survive retiming; the derived
                // asset is counterpoint-internal, never registered or edited.
                FunctionCurves = ImmutableArray<MelodyFunctionCurve>.Empty,
                VelocityEnvelope = null,
                HoleSpans = ImmutableArray<ChrononSpan>.Empty,
                ResponsorialSections = ImmutableArray<ResponsorialSectionSpan>.Empty,
            };
        }

        /// <summary>
        /// The recipe phrase each chain's head note belongs to, via the same
        /// word-to-phrase join <see cref="Zylafaun.Services.Composing.PhraseSpanExtractor"/>
        /// uses. Null entries (no recipe, or an unresolvable head) make every
        /// adjacent gap classify as phrase-level — the C12 behavior.
        /// </summary>
        private static Guid?[] ResolvePhrases(MelodyAsset asset, List<SoundingChain> chains)
        {
            var result = new Guid?[chains.Count];
            if (asset.Recipe is null) return result;
            var map = Zylafaun.Services.Composing.PhraseSpanExtractor
                .BuildWordToPhraseMap(asset.Recipe.Suite);
            for (int i = 0; i < chains.Count; i++)
                if (Zylafaun.Services.Composing.PhraseSpanExtractor
                    .TryResolvePhrase(chains[i].Head, map, out var phrase))
                    result[i] = phrase;
            return result;
        }

        private static bool SamePhrase(Guid?[] phraseOf, int a, int b)
            => phraseOf[a] is Guid pa && phraseOf[b] is Guid pb && pa == pb;

        /// <summary>The nearest practice duration (his snap rule under the C12
        /// amendment); a tie rounds DOWN (the lattice is ascending and only a
        /// strictly smaller distance displaces the held value). A slot beyond
        /// the breve clamps to the breve.</summary>
        private static ulong SnapToLattice(ulong slot)
        {
            ulong best = SnapLattice[0];
            ulong bestDistance = ulong.MaxValue;
            foreach (ulong v in SnapLattice)
            {
                ulong distance = slot > v ? slot - v : v - slot;
                if (distance < bestDistance) { best = v; bestDistance = distance; }
            }
            return best;
        }

        /// <summary>One sounding note: a tied chain merged to its head.
        /// <paramref name="HeadIndex"/> is the head note's index in the
        /// flattened source-note order — the D124 provenance index space.</summary>
        private readonly record struct SoundingChain(
            ZyNote Head, ulong Start, ulong Length, int NoteCount, int HeadIndex)
        {
            public ulong End => Start + Length;
        }

        /// <summary>C12 third amendment: the most common of the lengths; equally
        /// common lengths go to the LONGER [DESIGNER — the shorter piece of the
        /// two; with every length occurring once this is the longest note, the
        /// amended rule's own reference].</summary>
        internal static ulong MostCommon(IReadOnlyList<ulong> lengths)
        {
            ulong best = 0;
            int bestCount = 0;
            foreach (var group in lengths.GroupBy(l => l))
            {
                int count = group.Count();
                if (count > bestCount || (count == bestCount && group.Key > best))
                {
                    best = group.Key;
                    bestCount = count;
                }
            }
            return best;
        }

        /// <summary>
        /// Flatten the asset's notes in absolute-time order and merge tied chains
        /// (same pitch, Right-tied into Left-tied, contiguous) — the same chain
        /// rule as <see cref="CounterpointAssetAdapter.MergeTiedChains"/>, kept
        /// separate because this walk must carry the head <see cref="ZyNote"/>
        /// (provenance, velocity, source kind), which the pure VoiceEvent merge
        /// discards.
        /// </summary>
        private static List<SoundingChain> MergeTiedChains(
            MelodyAsset asset, out List<ZyNote> sourceNotes)
        {
            var notes = asset.Bars
                .OfType<ChannelBar_Voice>()
                .SelectMany(b => b.Notes)
                .Where(n => (n.MetricChronons ?? 0UL) > 0UL)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();
            // The flattened order IS the D124 provenance index space: the
            // frozen embedded source is built from this list one-for-one, and
            // every chain remembers its head's position in it.
            sourceNotes = notes;

            var chains = new List<SoundingChain>(notes.Count);
            int i = 0;
            while (i < notes.Count)
            {
                var head = notes[i];
                ulong start = head.AbsoluteStartTime;
                ulong length = head.MetricChronons ?? 0UL;
                bool open = (head.Tie & TieFlags.Right) != 0;
                int count = 1;
                int j = i + 1;

                while (open && j < notes.Count)
                {
                    var next = notes[j];
                    var nextTie = next.Tie & TieFlags.Both;
                    if (next.MidiNoteNum != head.MidiNoteNum
                        || (nextTie & TieFlags.Left) == 0
                        || next.AbsoluteStartTime != start + length)
                        break;

                    length += next.MetricChronons ?? 0UL;
                    open = (nextTie & TieFlags.Right) != 0;
                    count++;
                    j++;
                }

                chains.Add(new SoundingChain(head, start, length, count, HeadIndex: i));
                i = j;
            }

            return chains;
        }
    }
}
