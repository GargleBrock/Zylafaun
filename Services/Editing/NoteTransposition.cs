using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The transposition arithmetic and inflection rules of ruling D142: rigid
    /// chromatic transposition under a key-governed context; diatonic degree
    /// transposition inside the mode under a modal context, with the mutable
    /// step (B♭/B♮) decided by the chant contract's figures and the tritone
    /// repaired by half-step counting (ISS-045). Pure planning — callers apply
    /// the returned pitch assignments through their own model machinery, so a
    /// caller with no window can drive this (D78).
    /// </summary>
    public static class NoteTransposition
    {
        /// <summary>A note's place in the governing scale.</summary>
        /// <param name="AnchorMidi">The anchor-pitch-class MIDI note at or below the note.</param>
        /// <param name="DegreeIndex">Scale degree 0–6 above <paramref name="AnchorMidi"/>.</param>
        /// <param name="ChromaticOffset">Semitones above the degree for an out-of-scale note (0–2).</param>
        /// <param name="IsRaisedMutable">True when the note is the raised form of the mutable step.</param>
        public readonly record struct DegreePosition(
            int AnchorMidi, int DegreeIndex, int ChromaticOffset, bool IsRaisedMutable);

        /// <summary>
        /// The direction from the mutable step's native form to its other form:
        /// +1 where the native form is the flat (the B♭-native contract rows,
        /// B♭→B♮), −1 where the native form is the natural (a B♮-native set,
        /// B♮→B♭ — the semitone above the natural already belongs to the scale).
        /// Zero when the context has no mutable step.
        /// </summary>
        public static int MutableAltDirection(PitchContext ctx)
        {
            if (ctx.MutableDegreeIndex is not int mut) return 0;
            var cum = ctx.CumulativeSemitones;
            int above = (cum[mut] + 1) % 12;
            return cum.Contains(above) ? -1 : 1;
        }

        /// <summary>
        /// Locates <paramref name="midi"/> in the context's scale. The alternate
        /// form of the mutable step (B♮ against a native B♭, or B♭ against a
        /// native B♮) is recognized as that degree, not as an offset carrier;
        /// any other non-scale pitch is an inflection of the nearest scale
        /// degree below it, keeping its chromatic offset (D142 second
        /// amendment, answer 2).
        /// </summary>
        public static DegreePosition Locate(int midi, PitchContext ctx)
        {
            var cum = ctx.CumulativeSemitones;
            int rel = Mod12(midi - ctx.AnchorPitchClass);
            int anchorMidi = midi - rel;

            if (ctx.MutableDegreeIndex is int mut)
            {
                int altRel = Mod12(cum[mut] + MutableAltDirection(ctx));
                if (rel == altRel && !cum.Contains(rel))
                    return new DegreePosition(anchorMidi, mut, 0, IsRaisedMutable: true);
            }

            int idx = 0;
            for (int i = 6; i >= 0; i--)
            {
                if (cum[i] <= rel) { idx = i; break; }
            }
            return new DegreePosition(anchorMidi, idx, rel - cum[idx], IsRaisedMutable: false);
        }

        /// <summary>The note's absolute degree number, octave-spanning (7 per octave).</summary>
        public static int AbsoluteDegree(int midi, PitchContext ctx)
        {
            var pos = Locate(midi, ctx);
            return 7 * FloorDiv(pos.AnchorMidi, 12) + pos.DegreeIndex;
        }

        /// <summary>
        /// Moves a note by <paramref name="degreeDelta"/> scale degrees. A raised
        /// mutable step lands in the mode's NATIVE form — inflections are
        /// recomputed at the destination by <see cref="PlanPitchAssignments"/>.
        /// An out-of-scale note keeps its chromatic offset from its degree.
        /// </summary>
        public static int TransposeDiatonic(int midi, int degreeDelta, PitchContext ctx)
        {
            var cum = ctx.CumulativeSemitones;
            var pos = Locate(midi, ctx);
            int target = pos.DegreeIndex + degreeDelta;
            int octaves = FloorDiv(target, 7);
            int idx = target - octaves * 7;
            return pos.AnchorMidi + octaves * 12 + cum[idx] + pos.ChromaticOffset;
        }

        /// <summary>
        /// The nearest scale pitch to <paramref name="midi"/> — the modal drag's
        /// vertical snap (his words, D142 second amendment answer 3: "a vertical
        /// drag snaps to scale pitches only"). The raised mutable form is not a
        /// snap target. A tie takes the lower pitch.
        /// </summary>
        public static int SnapToScale(int midi, PitchContext ctx)
        {
            var cum = ctx.CumulativeSemitones;
            for (int k = 0; k <= 6; k++)
            {
                foreach (int candidate in stackalloc int[] { midi - k, midi + k })
                {
                    int rel = Mod12(candidate - ctx.AnchorPitchClass);
                    if (cum.Contains(rel)) return candidate;
                }
            }
            return midi;
        }

        /// <summary>Degree distance from one pitch to another in the context's scale.</summary>
        public static int DegreeDistance(int fromMidi, int toMidi, PitchContext ctx)
            => AbsoluteDegree(toMidi, ctx) - AbsoluteDegree(fromMidi, ctx);

        /// <summary>
        /// Shrinks a chromatic semitone delta toward zero until every pitch in
        /// <paramref name="pitches"/> lands inside [<paramref name="lo"/>, <paramref name="hi"/>].
        /// </summary>
        public static int ClampChromaticDelta(IReadOnlyCollection<int> pitches, int delta, int lo, int hi)
        {
            while (delta != 0 && pitches.Any(p => p + delta < lo || p + delta > hi))
                delta -= Math.Sign(delta);
            return delta;
        }

        /// <summary>
        /// Shrinks a degree delta toward zero until every pitch's diatonic target
        /// lands inside [<paramref name="lo"/>, <paramref name="hi"/>].
        /// </summary>
        public static int ClampDegreeDelta(IReadOnlyCollection<int> pitches, int delta, PitchContext ctx, int lo, int hi)
        {
            while (delta != 0 && pitches.Any(p =>
            {
                int t = TransposeDiatonic(p, delta, ctx);
                return t < lo || t > hi;
            }))
                delta -= Math.Sign(delta);
            return delta;
        }

        /// <summary>
        /// Writes the context's spelling onto a transposed note: under a modal
        /// context flat names (the only accidental the gamut can show is B♭);
        /// under a chromatic context sharp names when the key's collection sits
        /// on the sharp side. The manual-spelling flag is cleared — the manual
        /// choice was about the old pitch (D142 first amendment, answer 3).
        /// </summary>
        public static void ApplySpelling(ZyNote note, PitchContext ctx)
        {
            bool blackKey = IsBlackKey(note.MidiNoteNum);
            note.Accidental = ctx.Regime == PitchRegime.Chromatic && ctx.SpellSharpSide && blackKey
                ? Accidental.Sharp
                : Accidental.Natural;
            note.IsSpellingManual = false;
        }

        /// <summary>
        /// The modal inflection plan for a set of moved notes on one channel.
        /// Inputs: the channel's events in time order (notes, rests and
        /// artifacts — a rest or artifact between two notes breaks their
        /// adjacency, so no figure or tritone reads across it), and each moved
        /// note's post-transposition target pitch. Under contract semantics the
        /// mutable step defaults native and is raised in the upper-neighbor
        /// figure (C–B–C) and the cadential figure (A–B–C onto a note carrying a
        /// D124 cadence annotation). Then one left-to-right repair pass: a direct
        /// tritone — six semitones at any octave displacement, ISS-045 — with a
        /// mutable-step member is removed by toggling that member to its other
        /// form, unless the toggle would make a new tritone with the member's
        /// other neighbor; a moved member is preferred over an unmoved one.
        /// Returns every event whose pitch differs from its current model value.
        /// </summary>
        public static Dictionary<ChannelEvent, int> PlanPitchAssignments(
            PitchContext ctx,
            IReadOnlyList<ChannelEvent> channelEventsInTimeOrder,
            IReadOnlyDictionary<ChannelEvent, int> movedTargets)
        {
            // Working pitches: targets for moved notes, model values for the rest.
            var working = new Dictionary<ChannelEvent, int>();
            var notes = new List<ChannelEvent>();
            var breakBefore = new HashSet<ChannelEvent>();
            bool pendingBreak = false;
            foreach (var evt in channelEventsInTimeOrder)
            {
                int? pitch = PitchOf(evt);
                if (pitch == null) { pendingBreak = true; continue; }
                if (pendingBreak) breakBefore.Add(evt);
                pendingBreak = false;
                notes.Add(evt);
                working[evt] = movedTargets.TryGetValue(evt, out int t) ? t : pitch.Value;
            }

            if (ctx.Regime == PitchRegime.Modal && ctx.MutableDegreeIndex is int)
            {
                if (ctx.HasContractSemantics)
                    ApplyFigureRaises(ctx, notes, breakBefore, working, movedTargets);
                ApplyTritoneRepair(ctx, notes, breakBefore, working, movedTargets);
            }

            var changes = new Dictionary<ChannelEvent, int>();
            foreach (var evt in notes)
            {
                if (working[evt] != PitchOf(evt))
                    changes[evt] = working[evt];
            }
            return changes;
        }

        // ── Inflection internals ─────────────────────────────────────────────

        private static void ApplyFigureRaises(
            PitchContext ctx,
            List<ChannelEvent> notes,
            HashSet<ChannelEvent> breakBefore,
            Dictionary<ChannelEvent, int> working,
            IReadOnlyDictionary<ChannelEvent, int> movedTargets)
        {
            int mut = ctx.MutableDegreeIndex!.Value;
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                if (!movedTargets.ContainsKey(n)) continue;
                var pos = Locate(working[n], ctx);
                if (pos.DegreeIndex != mut || pos.ChromaticOffset != 0 || pos.IsRaisedMutable) continue;

                var prev = i > 0 && !breakBefore.Contains(n) ? notes[i - 1] : null;
                var next = i < notes.Count - 1 && !breakBefore.Contains(notes[i + 1]) ? notes[i + 1] : null;
                if (prev == null || next == null) continue;

                int deg = AbsoluteDegree(working[n], ctx);
                int prevDeg = AbsoluteDegree(working[prev], ctx);
                int nextDeg = AbsoluteDegree(working[next], ctx);

                bool upperNeighbor = prevDeg == deg + 1 && nextDeg == deg + 1;
                bool cadential = prevDeg == deg - 1 && nextDeg == deg + 1
                    && next is ZyNote zn
                    && CounterpointNoteRole.Read(zn.Role) is { Cadence: not null };

                if (upperNeighbor || cadential)
                    working[n] = working[n] + MutableAltDirection(ctx);
            }
        }

        private static void ApplyTritoneRepair(
            PitchContext ctx,
            List<ChannelEvent> notes,
            HashSet<ChannelEvent> breakBefore,
            Dictionary<ChannelEvent, int> working,
            IReadOnlyDictionary<ChannelEvent, int> movedTargets)
        {
            for (int i = 0; i < notes.Count - 1; i++)
            {
                var a = notes[i];
                var b = notes[i + 1];
                if (breakBefore.Contains(b)) continue;
                if (!movedTargets.ContainsKey(a) && !movedTargets.ContainsKey(b)) continue;
                if (Math.Abs(working[a] - working[b]) % 12 != 6) continue;

                // Toggle a mutable-step member to its other form. Moved first.
                foreach (var member in movedTargets.ContainsKey(a)
                             ? new[] { a, b } : new[] { b, a })
                {
                    var other = ReferenceEquals(member, a) ? b : a;
                    if (!TryToggleMutable(ctx, working[member], out int toggled)) continue;
                    if (Math.Abs(toggled - working[other]) % 12 == 6) continue;

                    // The member's other neighbor must not gain a tritone.
                    int mi = notes.IndexOf(member);
                    var outerNeighbor = ReferenceEquals(member, a)
                        ? (mi > 0 && !breakBefore.Contains(member) ? notes[mi - 1] : null)
                        : (mi < notes.Count - 1 && !breakBefore.Contains(notes[mi + 1]) ? notes[mi + 1] : null);
                    if (outerNeighbor != null && Math.Abs(toggled - working[outerNeighbor]) % 12 == 6)
                        continue;

                    working[member] = toggled;
                    break;
                }
            }
        }

        /// <summary>
        /// The mutable step's two forms: native ↔ alternate (a semitone apart,
        /// direction per <see cref="MutableAltDirection"/>). False when the pitch
        /// is not on the mutable step in either form.
        /// </summary>
        private static bool TryToggleMutable(PitchContext ctx, int midi, out int toggled)
        {
            toggled = midi;
            int dir = MutableAltDirection(ctx);
            if (dir == 0) return false;
            var pos = Locate(midi, ctx);
            if (ctx.MutableDegreeIndex is not int mut || pos.DegreeIndex != mut) return false;
            if (pos.IsRaisedMutable) { toggled = midi - dir; return true; }
            if (pos.ChromaticOffset == 0) { toggled = midi + dir; return true; }
            return false;
        }

        // ── Small helpers ────────────────────────────────────────────────────

        /// <summary>The pitch of a sounding event; null for rests, artifacts and markers.</summary>
        public static int? PitchOf(ChannelEvent evt) => evt switch
        {
            ZyNote n => n.MidiNoteNum,
            ZyAMNote am => am.MidiNoteNum,
            _ => null
        };

        private static bool IsBlackKey(int midi) => Mod12(midi) is 1 or 3 or 6 or 8 or 10;

        private static int Mod12(int v) => ((v % 12) + 12) % 12;

        private static int FloorDiv(int a, int b)
        {
            int q = a / b;
            if (a % b != 0 && (a < 0) != (b < 0)) q--;
            return q;
        }
    }
}
