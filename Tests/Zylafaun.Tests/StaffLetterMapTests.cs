using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The staff letters (D397): which letter a pitch is written on under a key or mode, and
    /// which pitch stands one staff position away — the arithmetic the Notation tab's pitch
    /// drag and the engraving's spelling share.
    /// </summary>
    public class StaffLetterMapTests
    {
        [Fact]
        public void CMajor_StepsByLetter_DroppingTheNoteOwnAccidental()
        {
            var m = StaffLetterMap.CMajor;
            Assert.Equal(62, m.Step(60, Accidental.Natural, 1));    // C4 → D4
            Assert.Equal(60, m.Step(59, Accidental.Natural, 1));    // B3 → C4, across the octave mark
            Assert.Equal(59, m.Step(60, Accidental.Natural, -1));   // C4 → B3
            Assert.Equal(67, m.Step(66, Accidental.Sharp, 1));      // F♯4 → G4: the sharp is not carried
            Assert.Equal(64, m.Step(66, Accidental.Sharp, -1));     // F♯4 → E4
            Assert.Equal(64, m.Step(61, Accidental.Natural, 1));    // D♭4 (the flat default) → E4
            Assert.Equal(60, m.Step(61, Accidental.Natural, -1));   // D♭4 → C4
            Assert.Equal(62, m.Step(61, Accidental.Sharp, 1));      // C♯4 → D4
            Assert.Equal(74, m.Step(60, Accidental.Natural, 8));    // an octave and a step: D5
            Assert.Equal(60, m.Step(60, Accidental.Natural, 0));
            Assert.Equal(127, m.Step(126, Accidental.Natural, 3));  // clamped at the top
        }

        [Fact]
        public void Place_ReadsLetterOctaveAndOffset_AndNamesThePitch()
        {
            var m = StaffLetterMap.CMajor;
            Assert.Equal((0, 4, 0), m.Place(60, Accidental.Natural));
            Assert.Equal((6, 3, 0), m.Place(59, Accidental.Natural));
            Assert.Equal((3, 4, 1), m.Place(66, Accidental.Sharp));     // F♯4
            Assert.Equal((4, 4, -1), m.Place(66, Accidental.Natural));  // G♭4
            Assert.Equal("C4", m.NameOf(60, Accidental.Natural));
            Assert.Equal("F♯4", m.NameOf(66, Accidental.Sharp));
            Assert.Equal("G♭4", m.NameOf(66, Accidental.Natural));
            Assert.Equal("B3", m.NameOf(59, Accidental.Natural));
        }

        [Fact]
        public void DMajor_TheKeysSharpsAreItsLetters_AndANaturalIsOnePosition()
        {
            var d = StaffLetterMap.FromSignature(2);                 // F♯ C♯
            Assert.Equal(1, d.AlterationOf(3));
            Assert.Equal(1, d.AlterationOf(0));
            Assert.Equal(0, d.AlterationOf(1));
            Assert.Equal(62, d.Step(61, Accidental.Natural, 1));    // C♯4, whatever the field says, is letter C → D4
            Assert.Equal(61, d.Step(59, Accidental.Natural, 1));    // B3 → C♯4: the key's inflection
            Assert.Equal(67, d.Step(65, Accidental.Natural, 1));    // F♮4 under a sharp F → G4, one position
            Assert.Equal(64, d.Step(65, Accidental.Natural, -1));   // F♮4 → E4
            Assert.Equal((3, 4, 0), d.Place(65, Accidental.Natural));
            Assert.Equal("F4", d.NameOf(65, Accidental.Natural));
            Assert.Equal("C♯4", d.NameOf(61, Accidental.Natural));
            Assert.Equal("G♯4", d.NameOf(68, Accidental.Sharp));     // out of the key, by the field
            Assert.Equal("A♭4", d.NameOf(68, Accidental.Natural));
        }

        [Fact]
        public void FMajorCollection_TheProtusChant_WritesBFlatOnB()
        {
            var f = StaffLetterMap.FromCollection(new[] { 2, 4, 5, 7, 9, 10, 0 });   // D E F G A B♭ C
            Assert.NotNull(f);
            Assert.Equal(-1, f!.Signature);
            Assert.Equal(70, f.Step(69, Accidental.Natural, 1));    // A4 → B♭4
            Assert.Equal(72, f.Step(70, Accidental.Natural, 1));    // B♭4 → C5
            Assert.Equal(69, f.Step(70, Accidental.Natural, -1));   // B♭4 → A4
            Assert.Equal(72, f.Step(71, Accidental.Natural, 1));    // B♮4, the raised mutable step → C5
            Assert.Equal(69, f.Step(71, Accidental.Natural, -1));   // B♮4 → A4
            Assert.Equal("B♭4", f.NameOf(70, Accidental.Natural));
            Assert.Equal("B4", f.NameOf(71, Accidental.Natural));
        }

        [Fact]
        public void FromCollection_RefusesNonDiatonicSets_AndTakesSixAccidentalsAsFlats()
        {
            Assert.Null(StaffLetterMap.FromCollection(new[] { 0, 2, 4, 7, 9 }));          // pentatonic
            Assert.Null(StaffLetterMap.FromCollection(new[] { 0, 2, 4, 6, 8, 10 }));      // whole tone
            Assert.Null(StaffLetterMap.FromCollection(new[] { 0, 2, 3, 5, 7, 8, 11 }));   // harmonic minor
            var gb = StaffLetterMap.FromCollection(new[] { 6, 8, 10, 11, 1, 3, 5 });      // G♭ major = F♯ major
            Assert.Equal(-6, gb!.Signature);
            Assert.Equal(71, gb.Step(70, Accidental.Natural, 1));   // B♭4 → C♭5
            Assert.Equal("C♭5", gb.NameOf(71, Accidental.Natural));
            Assert.Equal(5, StaffLetterMap.FromCollection(new[] { 11, 1, 3, 4, 6, 8, 10 })!.Signature);   // B major
            Assert.Equal(0, StaffLetterMap.FromCollection(new[] { 0, 2, 4, 5, 7, 9, 11 })!.Signature);
        }

        [Fact]
        public void ForKey_AndFor_ResolveMarkersAndContexts()
        {
            Assert.Equal(-3, StaffLetterMap.ForKey(new KeySignature(3, "Major")).Signature);           // E♭ major
            Assert.Equal(-3, StaffLetterMap.ForKey(new KeySignature(0, "Minor")).Signature);           // C minor, the natural-minor collection
            Assert.Equal(-3, StaffLetterMap.ForKey(new KeySignature(0, "HarmonicMinor")).Signature);
            Assert.Equal(2, StaffLetterMap.ForKey(new KeySignature(2, "Ionian")).Signature);
            Assert.Equal(0, StaffLetterMap.ForKey(new KeySignature(0, "MajorPentatonic")).Signature);
            Assert.Equal(0, StaffLetterMap.ForKey(new KeySignature(0, "Nonsense")).Signature);
            // A church-mode marker takes the chant contract (D142): Protus on D with B♭ native.
            Assert.Equal(-1, StaffLetterMap.ForKey(new KeySignature(2, "Dorian")).Signature);
            Assert.Equal(-1, StaffLetterMap.For(PitchContextResolver.FromContractMode(1, 2)).Signature);
            Assert.Equal(0, StaffLetterMap.For(PitchContextResolver.NeutralChromatic()).Signature);
            Assert.Equal(0, StaffLetterMap.For(null).Signature);
            Assert.Same(StaffLetterMap.CMajor, StaffLetterMap.FromSignature(0));
        }

        [Fact]
        public void Resolve_ReadsTheCompositionsOwnKeyMarker()
        {
            const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var comp = Composition.CreateTestComposition();
            int channel = comp.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
            comp.PlaceRootMarker(4 * Q, new ZyKeySignature(new KeySignature(3, "Major")));   // E♭ major from bar 2
            comp.PlaceRootMarker(12 * Q, new ZyKeySignature(new KeySignature(2, "Minor")));  // D minor from bar 4
            Assert.Equal(-3, StaffLetterMap.Resolve(comp, channel, 4 * Q).Signature);
            Assert.Equal(-3, StaffLetterMap.Resolve(comp, channel, 8 * Q).Signature);
            Assert.False(StaffLetterMap.Resolve(comp, channel, 8 * Q).IsMinor);
            Assert.Equal(-1, StaffLetterMap.Resolve(comp, channel, 12 * Q).Signature);
            Assert.True(StaffLetterMap.Resolve(comp, channel, 20 * Q).IsMinor);
            Assert.Same(StaffLetterMap.CMajor, StaffLetterMap.Resolve(null, channel, 0));
        }

        [Fact]
        public void MinorKeys_KeepTheirLetters_AndSayTheyAreMinor()
        {
            var cMinor = StaffLetterMap.ForKey(new KeySignature(0, "Minor"));
            Assert.True(cMinor.IsMinor);
            Assert.Equal(-3, cMinor.Signature);
            Assert.Equal(-1, cMinor.AlterationOf(2));                                  // E♭
            Assert.False(StaffLetterMap.ForKey(new KeySignature(3, "Major")).IsMinor);
            Assert.True(StaffLetterMap.ForKey(new KeySignature(9, "Aeolian")).IsMinor);   // A aeolian: the contract's letters, named minor
            Assert.True(StaffLetterMap.ForKey(new KeySignature(0, "HarmonicMinor")).IsMinor);
            var aMinor = StaffLetterMap.FromSignature(0, isMinor: true);
            Assert.NotSame(StaffLetterMap.CMajor, aMinor);
            Assert.True(aMinor.IsMinor);
            Assert.Equal(0, aMinor.Signature);
            Assert.False(StaffLetterMap.CMajor.IsMinor);
        }
    }
}
