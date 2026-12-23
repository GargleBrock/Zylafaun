using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D91 (2026-08-02) — the cursor-chord window's two columns. The right
    /// (root-position) column exists for every interval and chord: an interval's
    /// column holds only its two SOUNDING pitch classes (the rectified stack's
    /// interpolated member is left out), and the octave shows its root with the
    /// octave above. Ruling D163 (2026-08-13) extends sounding-only to EVERY
    /// cardinality: a chord's root-position display holds only pitch classes the
    /// chord contains — interpolated stack members never show (retiring D23's
    /// interpolated-included chord display). The left (sounding) column draws every
    /// note at its own octave: the staff grows ledger room past the former C2..B5
    /// frame instead of dropping the note, and content inside the frame keeps the
    /// fixed minimums.
    /// </summary>
    public class HarmonicAnalyzerRootPositionDisplayTests
    {
        private static KeyDiatonic AMinor()
        {
            return HarmonicAnalysisService.CreateKey(ToneName.A, Accidental.None, Symbol.Minor);
        }

        private static void UseDefaultProfile()
        {
            Intervals.ApplyProfile(DissonanceProfile.CreateDefault());
        }

        // ------------------------------------------------- the root-position column

        /// <summary>D367 (2026-10-16): the cursor-chord window's root-position root
        /// stands from A3 (MIDI 57) to A4 (69), both included — a chord outside moves
        /// by whole octaves; a chord whose root is already there keeps D100's register
        /// (first amendment, same day: the ceiling an octave above the floor).</summary>
        [Theory]
        [InlineData(new[] { 36, 40, 43 }, 60)]   // C2 E2 G2 -> root C4
        [InlineData(new[] { 45, 52, 60 }, 57)]   // A2 E3 C4 -> root A3, the floor itself
        [InlineData(new[] { 43, 47, 50 }, 67)]   // G2 B2 D3 -> root G4 (G3 would be below A3)
        [InlineData(new[] { 60, 64, 67 }, 60)]   // C4 E4 G4 -> unchanged
        [InlineData(new[] { 69, 72, 76 }, 69)]   // A4 C5 E5 -> unchanged, the ceiling itself
        [InlineData(new[] { 72, 76, 79 }, 60)]   // C5 E5 G5 -> root C4 (C5 is above A4)
        [InlineData(new[] { 83, 86, 89 }, 59)]   // B5 D6 F6 -> root B3
        [InlineData(new[] { 36, 48 }, 60)]       // the octave C2-C3 -> C4 and C5
        public void CursorChordRootStandsFromA3ToA4(int[] pitches, int expectedRoot)
        {
            UseDefaultProfile();
            var spelling = HarmonicAnalysisToGrandStaff.FlatChromaticSpelling(pitches);
            var an = HarmonicAnalysisService.Analyze(pitches, spelling);
            var notes = HarmonicAnalysisToGrandStaff.BuildSoundingRootPositionChord(an, pitches, null);

            Assert.NotNull(notes);
            Assert.Equal(expectedRoot, notes![0].MidiPitch);
            Assert.InRange(notes[0].MidiPitch, 57, 69);
        }

        /// <summary>D409 (2026-10-26, his Mozart 39 first-movement bar-4 report): the
        /// B♭ dominant seventh, rooted at B♭3 by D367, drew on the bass staff three
        /// ledger lines up, every note between the staves. The stack now takes the
        /// staff needing fewer ledger lines: the treble, one line (middle C's).</summary>
        [Fact]
        public void DominantSeventhOnBFlat3DrawsOnTheTrebleStaff()
        {
            UseDefaultProfile();
            int[] pitches = { 46, 58, 62, 65, 68 };   // Bb2 Bb3 D4 F4 Ab4
            var spelling = HarmonicAnalysisToGrandStaff.FlatChromaticSpelling(pitches);
            var an = HarmonicAnalysisService.Analyze(pitches, spelling);
            var notes = HarmonicAnalysisToGrandStaff.BuildSoundingRootPositionChord(an, pitches, null);

            Assert.NotNull(notes);
            Assert.Equal(58, notes![0].MidiPitch);
            Assert.Equal(3, GrandStaffChordControl.LedgerLinesNeeded(notes, onTreble: false));
            Assert.Equal(1, GrandStaffChordControl.LedgerLinesNeeded(notes, onTreble: true));
            Assert.True(GrandStaffChordControl.RootPositionStackOnTreble(notes));
        }

        /// <summary>D409 keeps D59's own example — G3 B3 D4 needs one ledger line on the
        /// bass staff, two on the treble — and a tie keeps D59's lowest-note rule.</summary>
        [Fact]
        public void RootPositionStaffKeepsD59WhereTheBassNeedsNoMore()
        {
            var gbd = new List<GrandStaffChordControl.SpelledChordNote>
            {
                new(55, 4, GrandStaffChordControl.SpelledAccidental.None),   // G3
                new(59, 6, GrandStaffChordControl.SpelledAccidental.None),   // B3
                new(62, 1, GrandStaffChordControl.SpelledAccidental.None),   // D4
            };
            Assert.False(GrandStaffChordControl.RootPositionStackOnTreble(gbd));

            var ace = new List<GrandStaffChordControl.SpelledChordNote>
            {
                new(57, 5, GrandStaffChordControl.SpelledAccidental.None),   // A3
                new(60, 0, GrandStaffChordControl.SpelledAccidental.None),   // C4
                new(64, 2, GrandStaffChordControl.SpelledAccidental.None),   // E4
            };
            Assert.Equal(2, GrandStaffChordControl.LedgerLinesNeeded(ace, onTreble: false));
            Assert.Equal(2, GrandStaffChordControl.LedgerLinesNeeded(ace, onTreble: true));
            Assert.False(GrandStaffChordControl.RootPositionStackOnTreble(ace));
        }

        [Fact]
        public void IntervalRootPositionHoldsOnlySoundingTones()
        {
            UseDefaultProfile();
            // C3 + G3, a perfect fifth. The rectified stack on C interpolates a third
            // between them; the interval's display must hold C and G alone.
            var an = HarmonicAnalysisService.Analyze(new[] { 48, 55 }, AMinor());
            var notes = HarmonicAnalysisToGrandStaff.BuildRootPositionChord(an);

            Assert.NotNull(notes);
            Assert.Equal(2, notes!.Count);
            var pcs = notes.Select(n => n.MidiPitch % 12).ToHashSet();
            Assert.Contains(0, pcs);   // C
            Assert.Contains(7, pcs);   // G
            Assert.DoesNotContain(4, pcs);   // the interpolated E must NOT show
        }

        [Fact]
        public void IntervalRootPositionPutsTheSelectedRootAtTheBottom()
        {
            UseDefaultProfile();
            // G3 + C4, a perfect fourth: the analyzer's root is C (the upper tone), so
            // the root-position column re-arranges — root at the bottom, the other tone
            // above it.
            var an = HarmonicAnalysisService.Analyze(new[] { 55, 60 }, AMinor());
            var notes = HarmonicAnalysisToGrandStaff.BuildRootPositionChord(an);

            Assert.NotNull(notes);
            Assert.Equal(2, notes!.Count);
            int rootPc = an.RootMidiValue % 12;
            Assert.Equal(rootPc, notes[0].MidiPitch % 12);            // root first
            Assert.True(notes[1].MidiPitch > notes[0].MidiPitch);     // the other tone above it
        }

        [Fact]
        public void OctaveRootPositionIsRootPlusOctave()
        {
            UseDefaultProfile();
            // C3 + C5, a double octave: the display is the root with its simple octave.
            var an = HarmonicAnalysisService.Analyze(new[] { 48, 72 }, AMinor());
            var notes = HarmonicAnalysisToGrandStaff.BuildRootPositionChord(an);

            Assert.NotNull(notes);
            Assert.Equal(2, notes!.Count);
            Assert.Equal(48, notes[0].MidiPitch);
            Assert.Equal(60, notes[1].MidiPitch);
            Assert.Equal(notes[0].LetterStep, notes[1].LetterStep);
        }

        [Fact]
        public void ChordRootPositionHoldsOnlySoundingTones()
        {
            UseDefaultProfile();
            // C3 + G3 + B3 — a seventh chord missing its third. Ruling D163
            // (2026-08-13, retiring D23's interpolated-included chord display): the
            // root-position result holds only pitch classes the chord contains, so
            // the interpolated E must NOT show.
            var an = HarmonicAnalysisService.Analyze(new[] { 48, 55, 59 }, AMinor());
            var notes = HarmonicAnalysisToGrandStaff.BuildRootPositionChord(an);

            Assert.NotNull(notes);
            var pcs = notes!.Select(n => n.MidiPitch % 12).ToHashSet();
            Assert.Contains(0, pcs);
            Assert.Contains(7, pcs);
            Assert.Contains(11, pcs);
            Assert.DoesNotContain(4, pcs);   // the interpolated third never displays
        }

        [Fact]
        public void OctaveDoubledChordSeatsEveryToneWithItsOwnSpelling()
        {
            UseDefaultProfile();
            // The user's 2026-08-13 report: A4 B4 A5 Db6, key-free. The A is doubled
            // at the octave, so the analyzer's sans-octave index space diverges from
            // its full note list — and the seating code copied the WRONG note's
            // letter onto the Db (it displayed as a bare A). Pin: the sounding
            // root-position display holds exactly the sounding pitch classes, and
            // the Db head carries the letter D with a flat.
            int[] pitches = { 69, 71, 81, 85 };
            var spelling = HarmonicAnalysisToGrandStaff.FlatChromaticSpelling(pitches);
            var an = HarmonicAnalysisService.Analyze(pitches, spelling);
            var notes = HarmonicAnalysisToGrandStaff.BuildSoundingRootPositionChord(
                an, pitches, null);

            Assert.NotNull(notes);
            var pcs = notes!.Select(n => ((n.MidiPitch % 12) + 12) % 12).ToHashSet();
            Assert.Equal(new HashSet<int> { 9, 11, 1 }, pcs);   // A, B, Db — nothing else

            // D101 second amendment (2026-12-22): the name is read on the selected root's own
            // row, so the row on A is spelled as chord degrees (D205) and the tone is the third
            // above A: the letter C with a sharp. Until then the name was read on another row
            // and this head kept the flat-default letter D with a flat. What is pinned is
            // unchanged: the head carries its own tone's letter, never the doubled A's.
            var thirdHead = Assert.Single(notes, n => ((n.MidiPitch % 12) + 12) % 12 == 1);
            Assert.Equal(0, thirdHead.LetterStep);              // the letter C
            Assert.Equal(GrandStaffChordControl.SpelledAccidental.Sharp, thirdHead.Accidental);

            // The studio's own builder obeys D163 on the same analysis: only
            // sounding pitch classes, the interpolated members left out.
            var studio = HarmonicAnalysisToGrandStaff.BuildRootPositionChord(an);
            Assert.NotNull(studio);
            Assert.All(studio!, n =>
                Assert.Contains(((n.MidiPitch % 12) + 12) % 12, pcs));
        }

        [Fact]
        public void RootPositionDisplaysTheSelectedRootsOwnRow_UnderBothMethods()
        {
            UseDefaultProfile();
            // G3 G4 C5 E5 — the G doubled at the octave BELOW the other tones, so the
            // full note list and the one-row-per-pitch-class grid disagree about every
            // index from the doubling onward (ruling D164: the display keyed on
            // ChordRootIdx AS a row number and drew another root's stack here).
            int[] pitches = { 55, 67, 72, 76 };
            var methods = new[]
            {
                RootMethodPreference.Hindemith,
                RootMethodPreference.StackedThirds,
                RootMethodPreference.FewestForeignTones,
            };
            var saved = HarmonicAnalyzer.SelectedRootMethod;
            try
            {
                foreach (var method in methods)
                {
                    HarmonicAnalyzer.SelectedRootMethod = method;
                    var spelling = HarmonicAnalysisToGrandStaff.FlatChromaticSpelling(pitches);
                    var an = HarmonicAnalysisService.Analyze(pitches, spelling);
                    Assert.True(an.ChordRootIdx >= 0);
                    Assert.True(an.SelectedRootRowIdx >= 0);

                    // The resolved row IS the selected root's row.
                    int rootPc = an.Notes[an.ChordRootIdx].m_pitch.Midi % 12;
                    Assert.Equal(rootPc,
                        an.RectifiedChords[an.SelectedRootRowIdx, 0].Midi % 12);

                    // Both display builders put THAT root at the bottom and hold only
                    // the chord's own pitch classes.
                    var soundingPcs = pitches.Select(p => p % 12).ToHashSet();
                    foreach (var built in new[]
                    {
                        HarmonicAnalysisToGrandStaff.BuildRootPositionChord(an),
                        HarmonicAnalysisToGrandStaff.BuildSoundingRootPositionChord(
                            an, pitches, null),
                    })
                    {
                        Assert.NotNull(built);
                        Assert.Equal(rootPc, ((built![0].MidiPitch % 12) + 12) % 12);
                        Assert.All(built, n =>
                            Assert.Contains(((n.MidiPitch % 12) + 12) % 12, soundingPcs));
                    }

                    // The text readout lists the same row's tones — its first name is
                    // the selected root's letter class, and it is never empty.
                    Assert.False(string.IsNullOrWhiteSpace(an.ChordRootPositionString()));
                }
            }
            finally
            {
                HarmonicAnalyzer.SelectedRootMethod = saved;
            }
        }

        // ------------------------------------------------- the sounding column's room

        private static double MeasuredHeight(IReadOnlyList<GrandStaffChordControl.SpelledChordNote>? spelled)
        {
            return RunSta(() =>
            {
                var control = new GrandStaffChordControl { SpelledChord = spelled };
                control.Measure(new Size(140, double.PositiveInfinity));
                return control.DesiredSize.Height;
            });
        }

        private static GrandStaffChordControl.SpelledChordNote Natural(int midi, int letterStep) =>
            new(midi, letterStep, GrandStaffChordControl.SpelledAccidental.None);

        [Fact]
        public void StaffGrowsForNotesPastTheFormerFrame()
        {
            // C4 E4 G4 sits inside the staves; adding C6 (past the former B5 ceiling)
            // must grow the measured height, and adding A0 below the former C2 floor
            // must grow it further. Before D91 both notes were silently not drawn.
            double inFrame = MeasuredHeight(new[] { Natural(60, 0), Natural(64, 2), Natural(67, 4) });
            double withHigh = MeasuredHeight(new[] { Natural(60, 0), Natural(64, 2), Natural(67, 4), Natural(84, 0) });
            double withLow = MeasuredHeight(new[] { Natural(60, 0), Natural(64, 2), Natural(67, 4), Natural(21, 5) });

            Assert.True(withHigh > inFrame + 1.0,
                $"a C6 must grow the staff ({withHigh:F1} vs {inFrame:F1})");
            Assert.True(withLow > inFrame + 1.0,
                $"an A0 must grow the staff ({withLow:F1} vs {inFrame:F1})");
        }

        [Fact]
        public void ContentInsideTheFrameKeepsTheFixedMinimums()
        {
            // The frame's fixed minimums hold C2..B5; content at those extremes measures
            // exactly the empty staff's height, so an in-frame display is unchanged.
            double empty = MeasuredHeight(null);
            double atExtremes = MeasuredHeight(new[] { Natural(36, 0), Natural(83, 6) });

            Assert.Equal(empty, atExtremes, 1);
        }

        private static T RunSta<T>(Func<T> body)
        {
            T result = default!;
            Exception? error = null;
            var thread = new Thread(() =>
            {
                try { result = body(); }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) throw error;
            return result;
        }
    }
}
