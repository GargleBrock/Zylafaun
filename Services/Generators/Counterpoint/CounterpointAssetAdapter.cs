using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Stage 2 — Asset I/O. Adapter between the persisted MelodyAsset world and
    // the pure engine's VoiceEvent world.
    //
    // This is the ONLY place ZyNote / ChannelBar_Voice / MelodyAsset meet the
    // engine's pure types. The engine itself never sees these (purity invariant).
    // The blackboard host (Stage 3) calls these adapters; it does not reach into
    // the engine with asset types.
    //
    // Chronons only. The given voice is always an asset (decision #2). Stage 2
    // handles METRIC assets (ChannelBar_Voice + ZyNote). A-metric assets throw a
    // clear NotSupportedException until a later stage handles them.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Reads a <see cref="MelodyAsset"/> into the engine's pure inputs, and back.</summary>
    public static class CounterpointAssetAdapter
    {
        /// <summary>Provenance stamped on generated counterpoint assets.</summary>
        public const string GeneratorCounterpoint = "Counterpoint";

        /// <summary>
        /// Flatten a metric melody asset's bars into a single given voice, in
        /// absolute chronons. Each bar's span is derived from its own events (the
        /// asset is free-floating in the LocalResource domain, so bar length is not
        /// stored on the bar); notes accumulate across bars by that span. Rests and
        /// artifacts are skipped — a cantus firmus is read as a melodic pitch line.
        ///
        /// <para>Tied chains are MERGED into single events here. The asset stores a
        /// tied pair/run as distinct notes (an extension value's struck base + tail;
        /// a barline-split sustain), but a tie means no re-attack — analytically ONE
        /// event — and the engine reasons over events, not notation. VoiceEvent
        /// carries no tie (purity), so the merge is this adapter's job; the assembler
        /// re-derives notation-legal tied notes when the piece is written out.</para>
        /// </summary>
        public static GivenVoice ReadGivenVoice(MelodyAsset asset)
        {
            if (asset is null) throw new ArgumentNullException(nameof(asset));
            if (asset.BarKind == SurfaceBarKind.Ametric)
                throw new NotSupportedException(
                    "Counterpoint Stage 2 reads metric melody assets only; a-metric assets are handled later.");

            // Pass 1: flatten to absolute time, keeping each note's tie bits
            // (and its D124 role/provenance, which the chain head carries).
            var flat = new List<(long Start, long Length, int Pitch, TieFlags Tie,
                NoteRoleRecord Role, NoteProvenance Provenance)>();
            ulong barOrigin = 0; // absolute chronon position where the current bar starts

            foreach (var bar in asset.Bars)
            {
                if (bar is not ChannelBar_Voice voiceBar)
                    continue;

                ulong barEnd = barOrigin; // grows to the furthest note end in this bar
                foreach (var note in voiceBar.Notes.OrderBy(n => n.StartTime))
                {
                    ulong len = note.MetricChronons ?? 0UL;
                    if (len == 0) continue;

                    long start = checked((long)(barOrigin + note.StartTime));
                    var tie = note.Tie & TieFlags.Both;
                    flat.Add((start, checked((long)len), note.MidiNoteNum, tie,
                        note.Role, note.Provenance));

                    ulong end = barOrigin + note.StartTime + len;
                    if (end > barEnd) barEnd = end;
                }

                barOrigin = barEnd; // next bar begins where this one's content ended
            }

            return new GivenVoice(MergeTiedChains(flat));
        }

        /// <summary>
        /// Merge tied chains — same pitch, Right-tied into Left-tied, contiguous (no
        /// gap) — into single <see cref="VoiceEvent"/>s. A chain stays open while
        /// segments keep a Right flag; the Left-only segment closes it. A tie means no
        /// re-attack, so a chain is analytically ONE event; every reader that converts
        /// asset notes to engine events must pass through here (three separate copies
        /// of this read once existed, and the two that skipped merging put untied
        /// extension tails on the surface — ISS-105).
        /// </summary>
        internal static List<VoiceEvent> MergeTiedChains(
            List<(long Start, long Length, int Pitch, TieFlags Tie,
                NoteRoleRecord Role, NoteProvenance Provenance)> flat)
        {
            flat.Sort((a, b) => a.Start.CompareTo(b.Start));

            var events = new List<VoiceEvent>(flat.Count);
            int i = 0;
            while (i < flat.Count)
            {
                var head = flat[i];
                long length = head.Length;
                long chainEnd = head.Start + head.Length;
                bool open = (head.Tie & TieFlags.Right) != 0;
                int j = i + 1;

                while (open && j < flat.Count)
                {
                    var next = flat[j];
                    if (next.Pitch != head.Pitch
                        || (next.Tie & TieFlags.Left) == 0
                        || next.Start != chainEnd)
                        break;

                    length += next.Length;
                    chainEnd += next.Length;
                    open = (next.Tie & TieFlags.Right) != 0;
                    j++;
                }

                // The chain HEAD carries the merged event's identity — its
                // D124 role and provenance ride the one analytical event
                // (D124.3.5: an index names a chain head; the tail segments'
                // records are the head's by construction).
                events.Add(new VoiceEvent(
                    StartChronons: head.Start,
                    LengthChronons: length,
                    Pitch: head.Pitch,
                    Role: head.Role,
                    Provenance: head.Provenance));
                i = j;
            }

            return events;
        }

        /// <summary>
        /// Build the engine's <see cref="ModeContext"/> from the asset's own
        /// self-description (its finalis + mode number, §6B layer (a)). When the
        /// asset does not carry a finalis, <paramref name="fallback"/> is used.
        /// Full layered resolution (user override / composition Foundation) is the
        /// blackboard's job (Stage 3); this only reads what the asset asserts.
        /// </summary>
        public static ModeContext ReadModeContext(MelodyAsset asset, ModeContext fallback)
        {
            if (asset is null) throw new ArgumentNullException(nameof(asset));

            if (asset.FinalisMidi is not int finalis)
                return fallback;

            // Derive the diatonic pitch-class set from the church-mode number when
            // present; otherwise default to the natural (white-key relative to the
            // finalis) collection. Mode numbers 1..8 are the eight church modes;
            // their PCS is the white-key set rotated to the mode's final.
            var pcs = DiatonicPitchClassesFor(finalis, asset.Mode);

            // Ruling C14.5 (2026-08-03): the collection carries what the chant
            // itself SINGS. The Gregorian generator's Dorian output uses the Bb
            // (a licit modal variable tone), and a collection that excludes a
            // tone the given voice sounds 23 times judges the whole texture
            // against the wrong reference. Union the asset's sounded pitch
            // classes into the derived set; the chant sings only legal tones by
            // construction, so this widens the collection exactly as far as the
            // melody's own practice.
            var sung = asset.Bars
                .OfType<ChannelBar_Voice>()
                .SelectMany(b => b.Notes)
                .Where(n => (n.MetricChronons ?? 0UL) > 0UL)
                .Select(n => ((n.MidiNoteNum % 12) + 12) % 12)
                .Distinct();
            var extra = sung.Where(pc => !pcs.Contains(pc)).ToList();
            if (extra.Count == 0)
                return new ModeContext(Finalis: finalis, PitchClasses: pcs,
                    AllowFicta: fallback.AllowFicta);

            // Ruling C167 (2026-12-03, his "1." at the audit of a bass C sharp standing
            // under an augmented triad): a RAISED note the given melody sings stays the
            // given melody's alone. C14.5 was made for the chant's B flat, a tone of the
            // mode in two forms; a melody of Palestrina's also sings the raised leading
            // tones of its cadences (C sharp, F sharp, G sharp where the collection is the
            // white keys), and joined to the collection they became ordinary tones of the
            // mode for every generated voice. They are no longer joined: a generated voice
            // sings one only as a cadence raises it (the cadence plan's own tone, or the
            // leading tone to its phrase's closing tone, C18.1). The lowered tones (B flat,
            // E flat) are joined as before.
            int tonic = CollectionTonicPc(finalis, asset.Mode);
            bool Raised(int pc)
                => !ProbeRaisedNotesJoinTheMode && ((((pc - tonic) % 12) + 12) % 12) is 1 or 6 or 8;

            // Ruling C16/C18.4 (2026-08-03): a union-added tone adjacent by
            // semitone to a BASE tone is that tone's RE-INFLECTION — two
            // admitted forms of one letter. Chant's added tones are flat forms
            // (Bb beside B), so the base neighbor a semitone ABOVE names the
            // pair; a tone with only a lower base neighbor reads as a raised
            // form. The pairs feed the engine's chromatic-step refusal and
            // cross-relation price.
            // C167: a raised note's pair is the tone BELOW it (C beside C sharp), so a
            // generated C against the melody's C sharp is charged as the cross-relation
            // it is; before, the pair read D flat beside D.
            var pairLows = ImmutableArray.CreateBuilder<int>();
            foreach (var e in extra)
            {
                if (Raised(e)) pairLows.Add((e + 11) % 12);
                else if (pcs.Contains((e + 1) % 12)) pairLows.Add(e);
                else if (pcs.Contains((e + 11) % 12)) pairLows.Add((e + 11) % 12);
            }

            return new ModeContext(
                Finalis: finalis,
                PitchClasses: pcs.AddRange(extra.Where(e => !Raised(e))).Sort(),
                AllowFicta: fallback.AllowFicta,
                InflectionPairLows: pairLows.ToImmutable());
        }

        /// <summary>Ruling C167 (test switch): true = a raised note the given melody sings
        /// is joined to the mode's collection for every voice, as before the ruling, so the
        /// ruling's effect is measured from one build. False in production.</summary>
        internal static bool ProbeRaisedNotesJoinTheMode;

        /// <summary>
        /// Wrap an engine outcome's free voice into a new single-bar metric melody
        /// asset of <see cref="ZyNote"/> events (chronons; <see cref="EventSourceKind.Generated"/>).
        /// Segmentation into multiple bars is not the engine's concern, so the
        /// whole line is emitted into one <see cref="ChannelBar_Voice"/>.
        /// </summary>
        public static MelodyAsset WriteFreeVoice(
            GenerationOutcome outcome,
            string resourceNameId,
            ModeContext mode,
            int channelKey = 0)
        {
            if (outcome is null) throw new ArgumentNullException(nameof(outcome));
            if (string.IsNullOrWhiteSpace(resourceNameId))
                throw new ArgumentException("ResourceNameId must not be empty.", nameof(resourceNameId));

            // Bar 1 of a free-floating local-resource channel; measureNumber 1.
            var bar = new ChannelBar_Voice(channelIndex: channelKey, measureNumber: 1);
            ulong total = 0;
            foreach (var ev in outcome.FreeVoice)
            {
                var note = new ZyNote(
                    startTime: (ulong)Math.Max(0, ev.StartChronons),
                    duration: (ulong)Math.Max(1, ev.LengthChronons),
                    pitch: ev.Pitch,
                    velocity: 100,
                    channel: channelKey,
                    sourceKind: EventSourceKind.Generated)
                {
                    MetricLength = ChrononTime.ToMetricLength((ulong)Math.Max(1, ev.LengthChronons)),
                };
                // No composition context here (free-floating asset): add without clamping.
                bar.AddEvent(note);

                ulong end = (ulong)Math.Max(0, ev.StartChronons) + (ulong)Math.Max(1, ev.LengthChronons);
                if (end > total) total = end;
            }

            return new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = RhythmApproach.PseudoMetric,
                ChannelKey = channelKey,
                ResourceNameId = resourceNameId,
                FinalisMidi = mode.Finalis == 0 ? (int?)null : mode.Finalis,
                TotalChronons = total,
                GeneratorProvenance = GeneratorCounterpoint,
            };
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        /// <summary>
        /// The diatonic pitch-class set for a mode whose final is <paramref name="finalisMidi"/>.
        /// The eight church modes all draw from one diatonic collection; we anchor
        /// that collection so the finalis is a member and return the seven pitch
        /// classes. Mode number is accepted for future authentic/plagal nuance but
        /// does not change the membership set (which is what the engine needs).
        /// </summary>
        /// <summary>
        /// The mode a piece composed on this given melody stands in, as a name and a
        /// final (his "yes." of 2026-11-19 on the Harmonic Flow thread: the agent writes
        /// its mode into each piece it composes, so the Harmonic Flow Analysis window
        /// reads it and does not guess). The same two sources
        /// <see cref="ReadModeContext"/> reads, in the same order: the asset's own final
        /// and church-mode number, else the fallback context. The name is one of the six
        /// the window's tables are keyed by; null when the reading is none of them (a
        /// final on the seventh degree, or a fallback collection that is not diatonic).
        /// </summary>
        public static (string KeyNote, string ModeName)? ReadModeName(MelodyAsset asset, ModeContext fallback)
        {
            if (asset is null) throw new ArgumentNullException(nameof(asset));

            string[] pcNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
            if (asset.FinalisMidi is int finalis)
            {
                // The names DiatonicPitchClassesFor's own degree table stands for.
                string name = asset.Mode switch
                {
                    1 or 2 => "Dorian",
                    3 or 4 => "Phrygian",
                    5 or 6 => "Lydian",
                    7 or 8 => "Mixolydian",
                    9 or 10 => "Aeolian",   // ruling C170: Glarean's ninth and tenth modes
                    _ => "Ionian",          // 11 and 12, and a melody that names no mode
                };
                return (pcNames[((finalis % 12) + 12) % 12], name);
            }

            // The fallback names no mode, only a final and a collection: the mode is
            // the place of the final in the major-scale pattern the collection forms.
            if (fallback.PitchClasses.IsDefaultOrEmpty || fallback.PitchClasses.Length != 7) return null;
            int[] majorSteps = { 0, 2, 4, 5, 7, 9, 11 };
            string?[] byDegree = { "Ionian", "Dorian", "Phrygian", "Lydian", "Mixolydian", "Aeolian", null };
            int finalPc = ((fallback.Finalis % 12) + 12) % 12;
            for (int degree = 0; degree < 7; degree++)
            {
                int tonic = ((finalPc - majorSteps[degree]) % 12 + 12) % 12;
                if (majorSteps.All(s => fallback.PitchClasses.Contains((tonic + s) % 12)))
                    return byDegree[degree] is { } modeName ? (pcNames[finalPc], modeName) : null;
            }
            return null;
        }

        /// <summary>The pitch class the diatonic collection of <paramref name="finalisMidi"/>
        /// and <paramref name="modeNumber"/> is a major scale on (C where the collection is
        /// the white keys): the place its altered tones are told from (C167).</summary>
        private static int CollectionTonicPc(int finalisMidi, int? modeNumber)
        {
            var set = DiatonicPitchClassesFor(finalisMidi, modeNumber);
            int[] majorSteps = { 0, 2, 4, 5, 7, 9, 11 };
            for (int t = 0; t < 12; t++)
                if (majorSteps.All(s => set.Contains((t + s) % 12))) return t;
            return ((finalisMidi % 12) + 12) % 12;
        }

        private static ImmutableArray<int> DiatonicPitchClassesFor(int finalisMidi, int? modeNumber)
        {
            // Church-mode finals on the natural collection: D Dorian, E Phrygian,
            // F Lydian, G Mixolydian, A Aeolian, C Ionian — all white keys. We take
            // the natural (no-accidental) collection rooted so the finalis is in it.
            // The natural collection's pitch classes are the white keys: C D E F G A B.
            // For a finalis that is itself a white key this is exactly right; for a
            // transposed mode the same interval pattern is rotated to the finalis.
            int finalPc = ((finalisMidi % 12) + 12) % 12;

            // Diatonic (major-scale) interval pattern from a tonic: 0 2 4 5 7 9 11.
            // Build the church-mode collection by rotating so that the finalis sits
            // at the correct scale degree. For the common modal cases the underlying
            // collection is the same diatonic set; we return it rooted at the
            // collection tonic that places the finalis on its modal degree.
            int[] majorSteps = { 0, 2, 4, 5, 7, 9, 11 };

            // Degree offset of the modal final within the major-scale pattern:
            // Ionian=0, Dorian=1, Phrygian=2, Lydian=3, Mixolydian=4, Aeolian=5, Locrian=6.
            int degree = modeNumber switch
            {
                1 or 2 => 1, // Dorian (authentic/plagal of D)
                3 or 4 => 2, // Phrygian
                5 or 6 => 3, // Lydian
                7 or 8 => 4, // Mixolydian
                9 or 10 => 5, // Aeolian (ruling C170, 2026-12-04; Glarean's count)
                _ => 0,      // Ionian (11 and 12), and the default: Ionian-rooted
            };

            int collectionTonicPc = ((finalPc - majorSteps[degree]) % 12 + 12) % 12;
            var set = majorSteps.Select(s => (collectionTonicPc + s) % 12).OrderBy(x => x).ToImmutableArray();
            return set;
        }
    }
}
