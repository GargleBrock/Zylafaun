using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D404 (his order and his choice 1b, 2026-10-25): a key-signature marker stores its
    /// tonic's NOTE NAME — a letter and its alteration — and computes the pitch class from
    /// it, so F♯ major and G♭ major stay apart through every reader and through a save.
    /// </summary>
    public class KeySignatureNameTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private static KeySignature Key(int letter, int alteration, string mode = "Major") => new(letter, alteration, mode);

        [Fact]
        public void APitchClassAlone_IsNamedAsBefore_TheBlackKeysFlat()
        {
            Assert.Equal(new[] { "C", "D♭", "D", "E♭", "E", "F", "G♭", "G", "A♭", "A", "B♭", "B" },
                Enumerable.Range(0, 12).Select(pc => new KeySignature(pc, "Major").TonicName));
            var gFlat = new KeySignature(6, "Major");
            Assert.Equal((4, -1, 6, -6), (gFlat.TonicLetter, gFlat.TonicAlteration, gFlat.TonicPitchClass, gFlat.TonicFifths));
        }

        [Fact]
        public void ANamedTonic_KeepsItsName_AndItsPitchClassFollows()
        {
            var fSharp = Key(3, 1);
            Assert.Equal("F♯", fSharp.TonicName);
            Assert.Equal(6, fSharp.TonicPitchClass);
            Assert.Equal(6, fSharp.TonicFifths);
            Assert.NotEqual(new KeySignature(6, "Major"), fSharp);   // G♭ major is another key
            Assert.Equal(11, Key(0, -1).TonicPitchClass);            // C♭
            Assert.Equal(-7, Key(0, -1).TonicFifths);
        }

        [Fact]
        public void FromSignature_NamesTheMajorKey_OrItsRelativeMinor()
        {
            string Name(int sf, bool minor) { var k = KeySignature.FromSignature(sf, minor); return $"{k.TonicName} {k.Mode}"; }
            Assert.Equal("C Major", Name(0, false));
            Assert.Equal("F♯ Major", Name(6, false));
            Assert.Equal("G♭ Major", Name(-6, false));
            Assert.Equal("C♯ Major", Name(7, false));
            Assert.Equal("C♭ Major", Name(-7, false));
            Assert.Equal("A Minor", Name(0, true));
            Assert.Equal("D Minor", Name(-1, true));
            Assert.Equal("D♯ Minor", Name(6, true));
            Assert.Equal("E♭ Minor", Name(-6, true));
            Assert.Equal("A♭ Minor", Name(-7, true));
        }

        [Fact]
        public void TheNotationsLetters_FollowTheTonicsName()
        {
            Assert.Equal(6, StaffLetterMap.ForKey(Key(3, 1)).Signature);              // F♯ major: six sharps
            Assert.Equal(-6, StaffLetterMap.ForKey(Key(4, -1)).Signature);            // G♭ major: six flats
            Assert.Equal(7, StaffLetterMap.ForKey(Key(0, 1)).Signature);              // C♯ major: seven sharps
            Assert.Equal(-7, StaffLetterMap.ForKey(Key(0, -1)).Signature);            // C♭ major: seven flats
            var dSharpMinor = StaffLetterMap.ForKey(Key(1, 1, "Minor"));
            Assert.Equal((6, true), (dSharpMinor.Signature, dSharpMinor.IsMinor));    // D♯ minor: six sharps
            Assert.Equal(-6, StaffLetterMap.ForKey(Key(2, -1, "Minor")).Signature);   // E♭ minor: six flats
            Assert.Equal(-1, StaffLetterMap.ForKey(Key(1, 0, "Dorian")).Signature);   // D Dorian keeps its native B♭
            Assert.Equal(2, StaffLetterMap.ForKey(Key(1, 0)).Signature);              // D major unchanged
        }

        [Fact]
        public void TheBarSignaturesSpelling_FollowsTheTonicsName()
        {
            Assert.Equal(6, KeySignatureSpelling.Fifths(Key(3, 1)));
            Assert.Equal(-6, KeySignatureSpelling.Fifths(Key(4, -1)));
            Assert.Equal((5, 1), KeySignatureSpelling.SpellTonic(Key(3, 1)));          // F (index 5 of A..G), sharp
            var back = KeySignatureSpelling.KeyOf(5, 1, "Major");
            Assert.Equal(Key(3, 1), back);
        }

        /// <summary>
        /// D404 second amendment (2026-11-07): the Chord at the Cursor window built its key
        /// from the tonic's pitch class, so an F♯ major piece showed G♭ major's six flats and
        /// spelled its chords flat. It now builds the key from the stored name.
        /// </summary>
        [Fact]
        public void TheChordWindowsKey_FollowsTheTonicsName()
        {
            var sharp = Views.Controls.GrandStaffChordControl.SpelledAccidental.Sharp;
            var flat = Views.Controls.GrandStaffChordControl.SpelledAccidental.Flat;

            (int Sharps, int Flats) Count(KeySignature k)
            {
                var drawn = Views.Controls.HarmonicAnalysisToGrandStaff.BuildKeySignature(
                    Services.Analysis.Harmony.HarmonicAnalysisService.CreateKeyFromSignature(k)) ?? new();
                return (drawn.Count(a => a.Accidental == sharp), drawn.Count(a => a.Accidental == flat));
            }

            Assert.Equal((6, 0), Count(Key(3, 1)));                 // F♯ major: six sharps
            Assert.Equal((0, 6), Count(Key(4, -1)));                // G♭ major: six flats
            Assert.Equal((7, 0), Count(Key(0, 1)));                 // C♯ major: seven sharps
            Assert.Equal((0, 7), Count(Key(0, -1)));                // C♭ major: seven flats
            Assert.Equal((6, 0), Count(Key(1, 1, "Minor")));        // D♯ minor: six sharps
            Assert.Equal((0, 6), Count(Key(2, -1, "Minor")));       // E♭ minor: six flats
            Assert.Equal((2, 0), Count(Key(1, 0)));                 // D major unchanged
            Assert.Equal((0, 0), Count(new KeySignature(0, "Major")));   // C major: none

            // The F♯ major triad is spelled F♯ A♯ C♯ in F♯ major, G♭ B♭ D♭ in G♭ major.
            var fSharpTriad = Views.Controls.HarmonicAnalysisToGrandStaff.BuildSpelledChord(
                new[] { 66, 70, 73 },
                Services.Analysis.Harmony.HarmonicAnalysisService.CreateKeyFromSignature(Key(3, 1)))!;
            Assert.Equal(new[] { (3, sharp), (5, sharp), (0, sharp) },
                fSharpTriad.Select(n => (n.LetterStep, n.Accidental)));
            var gFlatTriad = Views.Controls.HarmonicAnalysisToGrandStaff.BuildSpelledChord(
                new[] { 66, 70, 73 },
                Services.Analysis.Harmony.HarmonicAnalysisService.CreateKeyFromSignature(Key(4, -1)))!;
            Assert.Equal(new[] { (4, flat), (6, flat), (1, flat) },
                gFlatTriad.Select(n => (n.LetterStep, n.Accidental)));

            Assert.Null(Services.Analysis.Harmony.HarmonicAnalysisService.CreateKeyFromSignature(
                new KeySignature(0, "NoSuchMode")));
        }

        [Fact]
        public void ASave_KeepsTheTonicsName()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            comp.PlaceRootMarker(0, new ZyKeySignature(Key(3, 1)));            // F♯ major
            comp.PlaceRootMarker(2 * W, new ZyKeySignature(Key(4, -1)));       // G♭ major

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            Assert.Equal("F♯", restored.RootKeySignatureAt(0)!.Key!.Value.TonicName);
            Assert.Equal("G♭", restored.RootKeySignatureAt(2 * W)!.Key!.Value.TonicName);
        }

        [Fact]
        public void AFileSavedBeforeTheName_IsReadByItsPitchClass_TheBlackKeyFlat()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            comp.PlaceRootMarker(0, new ZyKeySignature(Key(3, 1)));            // F♯ major, saved...
            string json = JsonSerializer.Serialize(CompositionMapper.ToFileDto(comp));
            // ...as a file written before D404 would hold it: the pitch class only.
            json = Regex.Replace(json, "\"KeyTonicLetter\":-?\\d+", "\"KeyTonicLetter\":null");
            json = Regex.Replace(json, "\"KeyTonicAlteration\":-?\\d+", "\"KeyTonicAlteration\":null");
            var old = JsonSerializer.Deserialize<CompositionFileDto>(json)!;

            var restored = CompositionMapper.FromFileDto(old);

            Assert.Equal("G♭", restored.RootKeySignatureAt(0)!.Key!.Value.TonicName);
        }
    }
}
