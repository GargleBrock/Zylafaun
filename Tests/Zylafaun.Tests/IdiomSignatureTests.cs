using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;
using AtClef = AlphaTab.Model.Clef;
using AtOttavia = AlphaTab.Model.Ottavia;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D414 (the idiom signatures, built 2026-10-29 as slice 1a): a key-signature marker holds
    /// an idiom signature — a tonal key, a chant mode (always authentic or plagal), the atonal
    /// marker, or a mode not yet assigned to an idiom — each naming its idiom and its staff,
    /// drawing itself, and saved and read by the composition file. A channel holds one staff
    /// type. Under a chant letter a C clef takes the modern editors' substitution.
    /// </summary>
    public class IdiomSignatureTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        [Theory]
        [InlineData("Major", SignatureIdiom.Tonality)]
        [InlineData("Minor", SignatureIdiom.Tonality)]
        [InlineData("HarmonicMinor", SignatureIdiom.Tonality)]
        [InlineData("Dorian", SignatureIdiom.Chant)]
        [InlineData("Phrygian", SignatureIdiom.Chant)]
        [InlineData("Lydian", SignatureIdiom.Chant)]
        [InlineData("Mixolydian", SignatureIdiom.Chant)]
        [InlineData("Ionian", SignatureIdiom.None)]
        [InlineData("Aeolian", SignatureIdiom.None)]
        [InlineData("Locrian", SignatureIdiom.None)]
        [InlineData("PhrygianDominant", SignatureIdiom.None)]
        public void AKeysMode_NamesItsIdiom(string mode, SignatureIdiom idiom)
        {
            var signature = IdiomSignature.FromKey(new KeySignature(2, 0, mode));
            Assert.Equal(idiom, signature.Idiom);
            Assert.Same(FiveLineStaff.Instance, signature.StaffType);
            Assert.Equal(new KeySignature(2, 0, mode), signature.ImpliedKey);
        }

        [Fact]
        public void AChantMode_IsAuthenticUnlessToldOtherwise()
        {
            var placed = IdiomSignature.FromKey(new KeySignature(1, 0, "Dorian"));
            Assert.Equal(new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic), placed);
            var plagal = IdiomSignature.FromKey(new KeySignature(1, 0, "Dorian"), ModeAmbitus.Plagal);
            Assert.Equal("D Hypodorian (plagal)", plagal.LaneName);
        }

        [Fact]
        public void TheAtonalMarker_ImpliesNoKey_DrawsNothing_AndReadsChromatic()
        {
            var atonal = new AtonalSignature();
            Assert.Equal(SignatureIdiom.Atonal, atonal.Idiom);
            Assert.Equal("Atonal", atonal.LaneName);
            Assert.Null(atonal.ImpliedKey);
            Assert.Same(StaffLetterMap.CMajor, StaffLetterMap.ForSignature(atonal));

            // After a key of three flats, the atonal marker returns the staff to naturals and
            // the pitch context to chromatic.
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            comp.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(3, "Major")));
            comp.PlaceRootMarker(2 * W, new ZyKeySignature(atonal));
            Assert.Equal(-3, StaffLetterMap.Resolve(comp, 1, Q).Signature);
            Assert.Equal(0, StaffLetterMap.Resolve(comp, 1, 3 * W).Signature);
            var context = PitchContextResolver.Resolve(comp, 1, 3 * W, out var broken);
            Assert.Null(broken);
            Assert.Equal(PitchRegime.Chromatic, context!.Regime);
        }

        [Fact]
        public void EveryKind_SurvivesTheFile()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 8);
            comp.PlaceRootMarker(0, new ZyKeySignature(new TonalKeySignature(new KeySignature(4, -1, "Major"))));
            comp.PlaceRootMarker(2 * W, new ZyKeySignature(new ChantModeSignature(4, 0, ChantMode.Mixolydian, ModeAmbitus.Plagal)));
            comp.PlaceRootMarker(4 * W, new ZyKeySignature(new AtonalSignature()));
            comp.PlaceRootMarker(6 * W, new ZyKeySignature(new UnassignedModeSignature(new KeySignature(6, 0, "Locrian"))));

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            Assert.Equal(new TonalKeySignature(new KeySignature(4, -1, "Major")), restored.RootKeySignatureAt(Q)!.Signature);
            Assert.Equal(new ChantModeSignature(4, 0, ChantMode.Mixolydian, ModeAmbitus.Plagal), restored.RootKeySignatureAt(3 * W)!.Signature);
            Assert.Equal(new AtonalSignature(), restored.RootKeySignatureAt(5 * W)!.Signature);
            Assert.Equal(new UnassignedModeSignature(new KeySignature(6, 0, "Locrian")), restored.RootKeySignatureAt(7 * W)!.Signature);
        }

        [Fact]
        public void AFileSavedBefore_IsReadByItsModes()
        {
            // Markers as a file saved before D414 holds them: no idiom; a church mode with or
            // without D408's ambitus; an Aeolian marker once set authentic.
            static ChannelEventDto Old(string mode, string? ambitus) => new()
            {
                Type = "ZyKeySignature", KeyTonicLetter = 1, KeyTonicAlteration = 0, KeyMode = mode, KeyAmbitus = ambitus
            };
            Assert.Equal(new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic),
                ((ZyKeySignature)CompositionMapper.FromDto(Old("Dorian", null))!).Signature);
            Assert.Equal(new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Plagal),
                ((ZyKeySignature)CompositionMapper.FromDto(Old("Dorian", "Plagal"))!).Signature);
            Assert.Equal(new GlareanModeSignature(1, 0, GlareanMode.Aeolian, ModeAmbitus.Authentic),
                ((ZyKeySignature)CompositionMapper.FromDto(Old("Aeolian", "Authentic"))!).Signature);
            Assert.Equal(new TonalKeySignature(new KeySignature(1, 0, "Major")),
                ((ZyKeySignature)CompositionMapper.FromDto(Old("Major", null))!).Signature);
        }

        [Fact]
        public void AnAtonalMarker_WritesNoKey()
        {
            var dto = CompositionMapper.ToDto(new ZyKeySignature(new AtonalSignature()));
            Assert.Equal("Atonal", dto.SignatureIdiom);
            Assert.Null(dto.KeyMode);
            Assert.Null(dto.KeyAmbitus);
        }

        [Fact]
        public void AChannel_HoldsTheFiveLineStaff_AndKeepsItThroughTheFile()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            var meta = comp.GetChannelMetadata(1)!;
            Assert.Same(FiveLineStaff.Instance, meta.StaffType);
            Assert.Equal("FiveLine", CompositionMapper.ToDto(meta).StaffType);
            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
            Assert.Same(FiveLineStaff.Instance, restored.GetChannelMetadata(1)!.StaffType);
            Assert.Same(FiveLineStaff.Instance, StaffType.FromName(null));
        }

        [Fact]
        public void TheFiveLineStaff_ListsEachIdiomsClefs()
        {
            var staff = FiveLineStaff.Instance;
            Assert.All(System.Enum.GetValues<ClefType>(), c => Assert.True(staff.Accepts(c)));
            Assert.Equal(6, staff.ClefsOf(SignatureIdiom.Chant).Count);
            Assert.DoesNotContain(ClefType.AltoC, staff.ClefsOf(SignatureIdiom.Chant));
            Assert.Contains(ClefType.AltoC, staff.ClefsOf(SignatureIdiom.Tonality));
            Assert.Equal(staff.ClefsOf(SignatureIdiom.Tonality), staff.ClefsOf(SignatureIdiom.Atonal));   // ninth amendment
            Assert.DoesNotContain(ClefType.Percussion, staff.ClefsOf(SignatureIdiom.Tonality));
        }

        [Fact]
        public void UnderAChantLetter_AnAltoOrTenorStaff_KeepsItsOwnClef()
        {
            // D408 sixth amendment (2026-11-22): the letter stands in the key signature's
            // place on the staff as it is — D414 twenty-third amendment's substitution (alto
            // as G, tenor as G−8) and the fourth amendment's treble reading are withdrawn.
            // Three bars of D Dorian: the first in the alto clef, the second in the tenor
            // clef, the third in the alto clef under a C major key.
            var measures = new List<Measure>();
            for (int i = 0; i < 3; i++)
            {
                var m = new Measure(i + 1, 1);
                var bar = new ChannelBar_Voice(0, i + 1);
                bar.AddEventDirect(new ZyNote(0, W, 62, 80, 0, EventSourceKind.Generated));
                m.SetChannelBar(0, bar);
                measures.Add(m);
            }
            var dorian = StaffLetterMap.ForSignature(new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic));
            var cMajor = StaffLetterMap.ForKey(new KeySignature(0, "Major"));
            StaffLetterMap Letters(int ch, Measure m) => measures.IndexOf(m) < 2 ? dorian : cMajor;
            ClefType? Clefs(int ch, Measure m) => measures.IndexOf(m) == 1 ? ClefType.TenorC : ClefType.AltoC;

            var score = CompositionToAlphaTab.Build(measures, new[] { 0 }, "", null, null, Letters, clefForBar: Clefs);
            var bars = score.Tracks[0].Staves[0].Bars;

            Assert.Equal(CompositionToAlphaTab.EngravedClef(ClefType.AltoC), (bars[0].Clef, bars[0].ClefOttava));
            Assert.Equal(new ChantModeMark("D", "A"), EngravedModeLetters.MarkOf(bars[0]));
            Assert.Equal(CompositionToAlphaTab.EngravedClef(ClefType.TenorC), (bars[1].Clef, bars[1].ClefOttava));
            Assert.Equal(new ChantModeMark("D", "A"), EngravedModeLetters.MarkOf(bars[1]));
            Assert.Equal(AtClef.C3, bars[0].Clef);
            Assert.Equal(AtClef.C3, bars[2].Clef);   // no chant letter: the alto clef as itself, as before
            Assert.Null(EngravedModeLetters.MarkOf(bars[2]));
            Assert.All(bars, b => Assert.Null(b.Style));   // every clef sign drawn
        }
    }
}
