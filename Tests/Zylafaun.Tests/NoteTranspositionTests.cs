using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The D142 transposition arithmetic: degree location, diatonic movement,
    /// the mutable step's two forms, scale snapping, range clamping, the
    /// spelling sides, and the inflection plan (figure raise and tritone
    /// repair). Pure math — no WPF, no composition.
    /// </summary>
    public class NoteTranspositionTests
    {
        // Mode 1 (Dorian, Protus) on D: D E F G A B♭ C — B♭ NATIVE (degree 5).
        private static PitchContext Protus() => PitchContextResolver.FromContractMode(1, 2);

        // The unrooted white-note set (the hand-built Diatonic Modal idiom):
        // anchored C, B♮ native at degree 6, mutable.
        private static PitchContext WhiteSet() => PitchContextResolver.FromDiatonicSet(
            ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11))!;

        // ── Context construction ─────────────────────────────────────────────

        [Fact]
        public void ProtusContext_HasBFlatNativeScaleAndMutableStep()
        {
            var ctx = Protus();
            Assert.Equal(PitchRegime.Modal, ctx.Regime);
            Assert.Equal(2, ctx.AnchorPitchClass);
            Assert.Equal(new[] { 2, 1, 2, 2, 1, 2, 2 }, ctx.ScaleIntervals);
            Assert.Equal(5, ctx.MutableDegreeIndex);
            Assert.True(ctx.HasContractSemantics);
            Assert.Equal(1, NoteTransposition.MutableAltDirection(ctx)); // B♭ → B♮ upward
        }

        [Fact]
        public void WhiteSetContext_IsUnrootedWithMutableB()
        {
            var ctx = WhiteSet();
            Assert.Equal(PitchRegime.Modal, ctx.Regime);
            Assert.Equal(0, ctx.AnchorPitchClass);
            Assert.Equal(6, ctx.MutableDegreeIndex); // pc 11 = B, tritone partner F
            Assert.False(ctx.HasContractSemantics);
            Assert.Equal(-1, NoteTransposition.MutableAltDirection(ctx)); // B♮ → B♭ downward
        }

        [Fact]
        public void NonSevenMemberSet_YieldsNoModalContext()
        {
            Assert.Null(PitchContextResolver.FromDiatonicSet(
                ImmutableArray.Create(0, 2, 4, 6, 8, 10))); // whole-tone
        }

        [Fact]
        public void KeySignature_ChurchModeTakesContract_MajorTakesKey()
        {
            Assert.True(PitchContextResolver.TryFromKeySignature(
                new KeySignature(2, "Dorian"), out var dorian));
            Assert.Equal(PitchRegime.Modal, dorian!.Regime);
            Assert.True(dorian.HasContractSemantics);

            Assert.True(PitchContextResolver.TryFromKeySignature(
                new KeySignature(4, "Major"), out var eMajor));
            Assert.Equal(PitchRegime.Chromatic, eMajor!.Regime);
            Assert.True(eMajor.SpellSharpSide);

            Assert.True(PitchContextResolver.TryFromKeySignature(
                new KeySignature(5, "Major"), out var fMajor));
            Assert.False(fMajor!.SpellSharpSide);

            Assert.False(PitchContextResolver.TryFromKeySignature(
                new KeySignature(0, "NoSuchMode"), out _));
        }

        // ── Degree arithmetic ────────────────────────────────────────────────

        [Fact]
        public void TransposeDiatonic_StepsInsideTheMode()
        {
            var ctx = Protus();
            Assert.Equal(64, NoteTransposition.TransposeDiatonic(62, 1, ctx));  // D4 → E4
            Assert.Equal(70, NoteTransposition.TransposeDiatonic(69, 1, ctx));  // A4 → B♭4 (native)
            Assert.Equal(74, NoteTransposition.TransposeDiatonic(62, 7, ctx));  // octave
            Assert.Equal(60, NoteTransposition.TransposeDiatonic(62, -1, ctx)); // D4 → C4
        }

        [Fact]
        public void TransposeDiatonic_OutOfScaleNoteKeepsItsOffset()
        {
            var ctx = Protus();
            // F#4 (66) = F (degree 2) + 1. Up one degree: G + 1 = G#4 (68).
            Assert.Equal(68, NoteTransposition.TransposeDiatonic(66, 1, ctx));
        }

        [Fact]
        public void TransposeDiatonic_AlternateMutableFormLandsNative()
        {
            var ctx = Protus();
            // B♮4 (71) is the alternate form of degree 5 (native B♭). Up one
            // degree it lands on C5 (72); by zero degrees it normalizes to the
            // native B♭4 (70) — inflections are recomputed at the destination.
            Assert.Equal(72, NoteTransposition.TransposeDiatonic(71, 1, ctx));
            Assert.Equal(70, NoteTransposition.TransposeDiatonic(71, 0, ctx));
        }

        [Fact]
        public void SnapToScale_TakesNearestScalePitch_TieDown()
        {
            var ctx = Protus();
            Assert.Equal(65, NoteTransposition.SnapToScale(66, ctx)); // F#→F (tie down)
            Assert.Equal(70, NoteTransposition.SnapToScale(71, ctx)); // B♮→B♭
            Assert.Equal(62, NoteTransposition.SnapToScale(62, ctx)); // already on scale
        }

        [Fact]
        public void DegreeDistance_CountsScaleSteps()
        {
            var ctx = Protus();
            Assert.Equal(5, NoteTransposition.DegreeDistance(62, 70, ctx));  // D4→B♭4
            Assert.Equal(-7, NoteTransposition.DegreeDistance(62, 50, ctx)); // down an octave
        }

        // ── Clamping ─────────────────────────────────────────────────────────

        [Fact]
        public void ClampChromaticDelta_ShrinksTowardZero()
        {
            var pitches = new[] { 100, 60 };
            Assert.Equal(8, NoteTransposition.ClampChromaticDelta(pitches, 15, 21, 108));
            Assert.Equal(-39, NoteTransposition.ClampChromaticDelta(pitches, -50, 21, 108));
            Assert.Equal(5, NoteTransposition.ClampChromaticDelta(pitches, 5, 21, 108));
        }

        [Fact]
        public void ClampDegreeDelta_ShrinksTowardZero()
        {
            var ctx = Protus();
            var pitches = new[] { 105, 62 };
            int clamped = NoteTransposition.ClampDegreeDelta(pitches, 4, ctx, 21, 108);
            Assert.True(clamped < 4);
            Assert.True(NoteTransposition.TransposeDiatonic(105, clamped, ctx) <= 108);
        }

        // ── Spelling ─────────────────────────────────────────────────────────

        [Fact]
        public void ApplySpelling_SharpSideKeySpellsBlackKeysSharp_ModalSpellsFlat()
        {
            var sharpKey = PitchContextResolver.TonalContext(4, ModeName.Major); // E Major
            var note = new ZyNote { MidiNoteNum = 66, IsSpellingManual = true };
            NoteTransposition.ApplySpelling(note, sharpKey);
            Assert.Equal(Accidental.Sharp, note.Accidental);
            Assert.False(note.IsSpellingManual);

            var modal = Protus();
            note.Accidental = Accidental.Sharp;
            NoteTransposition.ApplySpelling(note, modal);
            Assert.Equal(Accidental.Natural, note.Accidental); // flat name tables
        }

        // ── The inflection plan ──────────────────────────────────────────────

        private static ZyNote N(int midi, ulong start) =>
            new() { MidiNoteNum = midi, AbsoluteStartTime = start };

        [Fact]
        public void Plan_UpperNeighborFigureRaisesTheMovedMutableStep()
        {
            var ctx = Protus();
            var c1 = N(72, 0); var b = N(70, 10); var c2 = N(72, 20);
            var seq = new List<ChannelEvent> { c1, b, c2 };
            var moved = new Dictionary<ChannelEvent, int> { [b] = 70 };

            var plan = NoteTransposition.PlanPitchAssignments(ctx, seq, moved);
            Assert.Equal(71, plan[b]); // C–B♭–C → C–B♮–C
        }

        [Fact]
        public void Plan_TritoneRepair_RaisesEFlatDiabolus()
        {
            var ctx = Protus();
            // E4 then B♭4: six semitones — the E–B♭ diabolus of the B♭ modes
            // (ISS-045). The moved B♭ is toggled to B♮ (a perfect fifth).
            var e4 = N(64, 0); var bflat = N(70, 10);
            var seq = new List<ChannelEvent> { e4, bflat };
            var moved = new Dictionary<ChannelEvent, int> { [bflat] = 70 };

            var plan = NoteTransposition.PlanPitchAssignments(ctx, seq, moved);
            Assert.Equal(71, plan[bflat]);
        }

        [Fact]
        public void Plan_TritoneRepair_FlattensBAgainstF_InWhiteSet()
        {
            var ctx = WhiteSet();
            // F4 then B4: the F–B tritone; the moved B♮ is toggled to B♭.
            var f4 = N(65, 0); var b4 = N(71, 10);
            var seq = new List<ChannelEvent> { f4, b4 };
            var moved = new Dictionary<ChannelEvent, int> { [b4] = 71 };

            var plan = NoteTransposition.PlanPitchAssignments(ctx, seq, moved);
            Assert.Equal(70, plan[b4]);
        }

        [Fact]
        public void Plan_SandwichedMutableStepKeepsNativeForm()
        {
            var ctx = Protus();
            // E4 – B♭4 – F5: raising the B♭ to escape E–B♭ would make B♮–F —
            // another tritone — so the note keeps the native form (stated
            // limitation: the repair is a single pass, no search).
            var e4 = N(64, 0); var bflat = N(70, 10); var f5 = N(77, 20);
            var seq = new List<ChannelEvent> { e4, bflat, f5 };
            var moved = new Dictionary<ChannelEvent, int> { [bflat] = 70 };

            var plan = NoteTransposition.PlanPitchAssignments(ctx, seq, moved);
            Assert.False(plan.ContainsKey(bflat));
        }

        [Fact]
        public void Plan_RestBreaksAdjacency()
        {
            var ctx = Protus();
            var e4 = N(64, 0);
            var rest = new ZyRest(10, 0);
            var bflat = N(70, 20);
            var seq = new List<ChannelEvent> { e4, rest, bflat };
            var moved = new Dictionary<ChannelEvent, int> { [bflat] = 70 };

            var plan = NoteTransposition.PlanPitchAssignments(ctx, seq, moved);
            Assert.Empty(plan); // the rest breaks the pair; no tritone read
        }

        [Fact]
        public void Plan_ChromaticContextPlansNoInflections()
        {
            var ctx = PitchContextResolver.NeutralChromatic();
            var f4 = N(65, 0); var b4 = N(71, 10);
            var seq = new List<ChannelEvent> { f4, b4 };
            var moved = new Dictionary<ChannelEvent, int> { [b4] = 73 };

            var plan = NoteTransposition.PlanPitchAssignments(ctx, seq, moved);
            Assert.Equal(73, plan[b4]); // the moved target only, untouched
            Assert.Single(plan);
        }
    }
}
