using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The row of the profile a studio word reads (D294 ninety-first amendment, his "2b"): by
    /// its kind and its phrase's place in its unit — an Initium after the unit's first phrase
    /// reads the Body row, a Termination before the unit's last phrase the interior close's.
    /// </summary>
    public class WordProfileRowTests
    {
        [Fact]
        public void AnInitium_ReadsItsOwnRow_OnlyInTheUnitsFirstPhrase()
        {
            Assert.Equal("Initium", WordProfileRow.RowOf(MelodicSegmentKind.Initium, phraseOpensUnit: true, phraseClosesUnit: false));
            Assert.Equal("Initium", WordProfileRow.RowOf(MelodicSegmentKind.Initium, phraseOpensUnit: true, phraseClosesUnit: true));
            Assert.Equal("Body", WordProfileRow.RowOf(MelodicSegmentKind.Initium, phraseOpensUnit: false, phraseClosesUnit: false));
            Assert.Equal("Body", WordProfileRow.RowOf(MelodicSegmentKind.Initium, phraseOpensUnit: false, phraseClosesUnit: true));
        }

        [Fact]
        public void ATermination_ReadsItsOwnRow_OnlyInTheUnitsLastPhrase()
        {
            Assert.Equal("Termination", WordProfileRow.RowOf(MelodicSegmentKind.Termination, phraseOpensUnit: false, phraseClosesUnit: true));
            Assert.Equal("Termination", WordProfileRow.RowOf(MelodicSegmentKind.Termination, phraseOpensUnit: true, phraseClosesUnit: true));
            Assert.Equal(WordProfileRow.InteriorCloseRow, WordProfileRow.RowOf(MelodicSegmentKind.Termination, phraseOpensUnit: true, phraseClosesUnit: false));
            Assert.Equal(WordProfileRow.InteriorCloseRow, WordProfileRow.RowOf(MelodicSegmentKind.Termination, phraseOpensUnit: false, phraseClosesUnit: false));
        }

        [Fact]
        public void EveryOtherKind_ReadsItsOwnRow_WhereverItsPhraseStands()
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>()
                .Where(k => k is not (MelodicSegmentKind.Initium or MelodicSegmentKind.Termination)))
                foreach (bool opens in new[] { true, false })
                    foreach (bool closes in new[] { true, false })
                        Assert.Equal(kind.ToString(), WordProfileRow.RowOf(kind, opens, closes));
        }

        [Fact]
        public void TheRowsTheLookupNames_AreInTheShippedLibrary()
        {
            var read = WordMorphologyLibraryStore.Read(WordMorphologyLibraryStore.NewestVersion()!.Value);
            Assert.Null(read.Problem);
            var kinds = read.Library!.Rows.Select(r => r.Kind).ToHashSet();
            Assert.Contains("Body", kinds);
            Assert.Contains(WordProfileRow.InteriorCloseRow, kinds);
            Assert.Contains("Initium", kinds);
            Assert.Contains("Termination", kinds);
        }

        [Fact]
        public void APhrasesPlace_IsReadFromItsUnit_AHolePhraseKeepingItsPlace()
        {
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
            var first = new PhraseNode(PhraseComponentKind.Intonation) { IsHole = true };
            var middle = new PhraseNode(PhraseComponentKind.Intonation);
            var last = new PhraseNode(PhraseComponentKind.Intonation);
            unit.Children.Add(first);
            unit.Children.Add(middle);
            unit.Children.Add(last);
            var opening = new WordNode(MelodicSegmentKind.Initium);
            var closing = new WordNode(MelodicSegmentKind.Termination);
            middle.Children.Add(opening);
            middle.Children.Add(closing);

            Assert.Equal((true, false), WordProfileRow.PlaceOf(first, unit));
            Assert.Equal((false, false), WordProfileRow.PlaceOf(middle, unit));
            Assert.Equal((false, true), WordProfileRow.PlaceOf(last, unit));
            Assert.Equal("Body", WordProfileRow.RowOf(opening, middle, unit));
            Assert.Equal(WordProfileRow.InteriorCloseRow, WordProfileRow.RowOf(closing, middle, unit));

            var sole = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
            var only = new PhraseNode(PhraseComponentKind.Intonation);
            sole.Children.Add(only);
            Assert.Equal((true, true), WordProfileRow.PlaceOf(only, sole));
        }
    }
}
