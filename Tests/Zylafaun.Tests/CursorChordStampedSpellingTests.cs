using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The cursor-chord window's key-free spelling honors a note's stamped sharp
    /// (his report 2026-09-07, Credo_56_d m58: the F# the piano-roll staff shows —
    /// stamped Sharp from the kern source's own spelling — displayed as Gb in the
    /// Chord at the cursor window, whose flat-default rule never read the stamp).
    /// A stamped pitch spells with the sharp names in the sounding column, in the
    /// analysis spelling context, and so in the root-position column; unstamped
    /// pitches keep the flat-default rule unchanged.
    /// </summary>
    public class CursorChordStampedSpellingTests
    {
        [Fact]
        public void StampedSharpSpellsSharpInTheSoundingColumn()
        {
            // D4 + F#4 (stamped) + A4. Letter indices: C=0 D=1 E=2 F=3 G=4 A=5 B=6.
            var stamped = new HashSet<int> { 66 };
            var spelled = HarmonicAnalysisToGrandStaff.BuildFlatSpelledChord(
                new[] { 62, 66, 69 }, stamped.Contains);

            var head = Assert.Single(spelled, n => n.MidiPitch == 66);
            Assert.Equal(3, head.LetterStep);   // F, not G
            Assert.Equal(GrandStaffChordControl.SpelledAccidental.Sharp, head.Accidental);
        }

        [Fact]
        public void UnstampedBlackKeyKeepsTheFlatDefault()
        {
            var spelled = HarmonicAnalysisToGrandStaff.BuildFlatSpelledChord(
                new[] { 62, 66, 69 });

            var head = Assert.Single(spelled, n => n.MidiPitch == 66);
            Assert.Equal(4, head.LetterStep);   // G
            Assert.Equal(GrandStaffChordControl.SpelledAccidental.Flat, head.Accidental);
        }

        [Fact]
        public void StampedSpellingReachesTheRootPositionColumn()
        {
            Intervals.ApplyProfile(DissonanceProfile.CreateDefault());
            HarmonicAnalysisService.EnsureInitialized();

            int[] pitches = { 62, 66, 69 };   // D major, the F# stamped
            var stamped = new HashSet<int> { 66 };
            var spelling = HarmonicAnalysisToGrandStaff.FlatChromaticSpelling(
                pitches, stamped.Contains);
            var an = HarmonicAnalysisService.Analyze(pitches, spelling);
            var notes = HarmonicAnalysisToGrandStaff.BuildSoundingRootPositionChord(
                an, pitches, null);

            Assert.NotNull(notes);
            var third = Assert.Single(notes!, n => ((n.MidiPitch % 12) + 12) % 12 == 6);
            Assert.Equal(3, third.LetterStep);  // F#, not Gb
            Assert.Equal(GrandStaffChordControl.SpelledAccidental.Sharp, third.Accidental);
        }
    }
}
