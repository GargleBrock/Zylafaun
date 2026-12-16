using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services;
using Xunit;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The spans lane's counting rules (D406): a span holds its own number of row
    /// repetitions, a motif stands in it at most that many times, and it is complete
    /// when every motif on the spans staff stands in it that many times.
    /// </summary>
    public class MotivicSpanRulesTests
    {
        private static readonly RowMarker A = new(RowMarkerKind.Span, 0, 3, "1-4");
        private static readonly RowMarker B = new(RowMarkerKind.Span, 4, 7, "5-8");
        private static readonly RowMarker C = new(RowMarkerKind.Span, 8, 11, "9-12");

        [Fact]
        public void AMotifStandsAtMostAsOftenAsTheSpansRepetitions()
        {
            var placements = MotivicSpanRules.Placements(new[] { A, B, A });
            Assert.Equal(2, placements[A]);
            Assert.True(MotivicSpanRules.CanPlace(placements, B, 2));
            Assert.False(MotivicSpanRules.CanPlace(placements, A, 2));
            Assert.True(MotivicSpanRules.CanPlace(placements, A, 3));
            Assert.True(MotivicSpanRules.CanPlace(placements, C, 1));
        }

        [Fact]
        public void TheSpanIsCompleteWhenEveryDrawnMotifStandsItsRepetitions()
        {
            var drawn = new[] { A, B, C };
            Assert.False(MotivicSpanRules.IsComplete(drawn, MotivicSpanRules.Placements(new[] { A, B, C }), 2));
            Assert.True(MotivicSpanRules.IsComplete(drawn, MotivicSpanRules.Placements(new[] { A, B, C, C, B, A }), 2));
            Assert.False(MotivicSpanRules.IsComplete(new RowMarker[0], new Dictionary<RowMarker, int>(), 1));
        }

        [Fact]
        public void ASpanTakesDropsOnlyWhileItsMotifsAreOnTheStaff()
        {
            Assert.True(MotivicSpanRules.BelongsToDrawn(new[] { A, B }, new[] { A, B, C }));
            Assert.True(MotivicSpanRules.BelongsToDrawn(new RowMarker[0], new[] { A }));
            Assert.False(MotivicSpanRules.BelongsToDrawn(new[] { A, C }, new[] { A, B }));
        }

        // D406 sixth and seventh amendments: a span holds the motifs of one composition
        // only, the one it was defined under.
        [Fact]
        public void ASpanTakesDropsOnlyWhileTheStaffShowsItsOwnComposition()
        {
            var fourFiveThree = SetOf(4, 5, 3);
            var fourThreeFive = SetOf(4, 3, 5);

            Assert.True(MotivicSpanRules.TakesDrops(false, fourFiveThree, fourFiveThree.Spans()));
            Assert.False(MotivicSpanRules.TakesDrops(true, fourFiveThree, fourFiveThree.Spans()));
            // 1-4 is a motif of both, but the span is bound to 4, 5, 3 and refuses under 4, 3, 5.
            Assert.False(MotivicSpanRules.TakesDrops(false, fourFiveThree, fourThreeFive.Spans()));
            // A row's own saved spans are no composition.
            Assert.False(MotivicSpanRules.TakesDrops(false, fourFiveThree,
                new[] { new RowMarker(RowMarkerKind.Span, 0, 3, "1-4"), new RowMarker(RowMarkerKind.Span, 4, 11, "5-12") }));
            // A span that carries no set takes nothing.
            Assert.False(MotivicSpanRules.TakesDrops(false, null, fourFiveThree.Spans()));
        }

        [Fact]
        public void APressSelectsWithNoSpanHoldingItAndAsksBeforeChangingASpansSet()
        {
            var fourFiveThree = SetOf(4, 5, 3);
            var fourThreeFive = SetOf(4, 3, 5);
            var none = new RowMarker[0];

            Assert.Equal(CompositionPress.Select, MotivicSpanRules.OnCompositionPress(false, null, none, 0, fourThreeFive));
            Assert.Equal(CompositionPress.ShowAgain,
                MotivicSpanRules.OnCompositionPress(true, fourFiveThree, none, 0, fourFiveThree));
            // Another set clears a span holding anything, even when that set holds its motifs.
            Assert.Equal(CompositionPress.ClearAndStartOver,
                MotivicSpanRules.OnCompositionPress(true, fourFiveThree, new[] { fourFiveThree.Spans()[0] }, 1, fourThreeFive));
            // A span holding only a dropped row holds something.
            Assert.Equal(CompositionPress.ClearAndStartOver,
                MotivicSpanRules.OnCompositionPress(true, fourFiveThree, none, 1, fourThreeFive));
        }

        // D406 ninth amendment: an empty span takes another set with no box.
        [Fact]
        public void AnEmptySpanTakesAnotherSetWithoutClearing()
        {
            Assert.Equal(CompositionPress.Assign,
                MotivicSpanRules.OnCompositionPress(true, SetOf(4, 5, 3), new RowMarker[0], 0, SetOf(4, 3, 5)));
        }

        [Fact]
        public void ASpanSavedWithoutItsSetTakesOneHoldingItsMotifsWithoutClearing()
        {
            var fourFiveThree = SetOf(4, 5, 3);
            var fourThreeFive = SetOf(4, 3, 5);
            var oneToFour = new[] { fourFiveThree.Spans()[0] };
            var fiveToNine = new[] { fourFiveThree.Spans()[1] };

            Assert.Equal(CompositionPress.Assign, MotivicSpanRules.OnCompositionPress(true, null, oneToFour, 1, fourThreeFive));
            Assert.Equal(CompositionPress.ClearAndStartOver,
                MotivicSpanRules.OnCompositionPress(true, null, fiveToNine, 1, fourThreeFive));
        }

        [Fact]
        public void ASpanSavedWithoutItsSetIsGivenTheOneItsMotifsOrTheStaffName()
        {
            var fourFiveThree = SetOf(4, 5, 3);
            var fourThreeFive = SetOf(4, 3, 5);
            var rowSpans = new[] { new RowMarker(RowMarkerKind.Span, 0, 11, "1-12") };

            // 5-9 belongs to 4, 5, 3 alone, whatever the staff shows.
            Assert.Equal(fourFiveThree,
                MotivicSpanRules.InferComposition(new[] { fourFiveThree.Spans()[1] }, rowSpans));
            // 1-4 belongs to three sets: the one on the staff decides, and with none on it, none.
            Assert.Equal(fourThreeFive,
                MotivicSpanRules.InferComposition(new[] { fourFiveThree.Spans()[0] }, fourThreeFive.Spans()));
            Assert.Null(MotivicSpanRules.InferComposition(new[] { fourFiveThree.Spans()[0] }, rowSpans));
            // An empty span takes the set on the staff, or none.
            Assert.Equal(fourThreeFive, MotivicSpanRules.InferComposition(new RowMarker[0], fourThreeFive.Spans()));
            Assert.Null(MotivicSpanRules.InferComposition(new RowMarker[0], rowSpans));
        }

        [Fact]
        public void TheSetsThatLetASpanGoOnAreThoseHoldingAllItsMotifs()
        {
            var fourFiveThree = SetOf(4, 5, 3).Spans();
            Assert.Equal(new[] { "4, 5, 3" },
                MotivicSpanRules.CompositionSetsHolding(new[] { fourFiveThree[1] }).Select(s => s.Label));
            Assert.Equal(new[] { "4, 3, 5", "4, 4, 4", "4, 5, 3" },
                MotivicSpanRules.CompositionSetsHolding(new[] { fourFiveThree[0], fourFiveThree[0] })
                    .Select(s => s.Label).OrderBy(l => l));
            // No set has a motif starting at the row's second note.
            Assert.Empty(MotivicSpanRules.CompositionSetsHolding(
                new[] { new RowMarker(RowMarkerKind.Span, 1, 4, "2-5") }));
        }

        // D406 eighth amendment: deleting a part from a complete span reopens it; since the
        // twelfth amendment a dropped row counts too, so deleting one reopens it as well.
        [Fact]
        public void DeletingAnyPartReopensACompleteSpan()
        {
            Assert.True(MotivicSpanRules.ReopensOnDelete(wasComplete: true));
            Assert.False(MotivicSpanRules.ReopensOnDelete(wasComplete: false));
        }

        // D406 twelfth amendment (his report 2026-11-04: a span holding a complete row was
        // left unfinished): a dropped row counts once for every motif of the composition.
        [Fact]
        public void ADroppedRow_CountsOnceForEveryMotif_AndCompletesASpanOfOneRepetition()
        {
            var composition = new[] { A, B, C };

            var placements = MotivicSpanRules.Placements(new[] { A }, rows: 1, composition);
            Assert.Equal(2, placements[A]);
            Assert.Equal(1, placements[B]);
            Assert.Equal(1, placements[C]);

            Assert.True(MotivicSpanRules.IsSpanComplete(composition, new RowMarker[0], rows: 1, repetitions: 1));
            Assert.False(MotivicSpanRules.IsSpanComplete(composition, new RowMarker[0], rows: 1, repetitions: 2));
            Assert.True(MotivicSpanRules.IsSpanComplete(composition, new[] { C, A, B }, rows: 1, repetitions: 2));
            Assert.True(MotivicSpanRules.IsSpanComplete(composition, new RowMarker[0], rows: 2, repetitions: 2));
            // A motif of another composition keeps it from completing.
            var foreign = new RowMarker(RowMarkerKind.Span, 1, 4, "2-5");
            Assert.False(MotivicSpanRules.IsSpanComplete(composition, new[] { foreign }, rows: 1, repetitions: 1));
        }

        // The floor binds a row as it binds a motif: refused once any motif of the
        // composition already stands its full number of times.
        [Fact]
        public void ARow_IsRefused_WhenAnyMotifAlreadyStandsItsRepetitions()
        {
            var composition = new[] { A, B, C };
            Assert.True(MotivicSpanRules.CanPlaceRow(MotivicSpanRules.Placements(new[] { A, B }), composition, 2));
            Assert.False(MotivicSpanRules.CanPlaceRow(MotivicSpanRules.Placements(new[] { A, A }), composition, 2));
            Assert.False(MotivicSpanRules.CanPlaceRow(MotivicSpanRules.Placements(new RowMarker[0], 1, composition), composition, 1));
        }

        private static _12ToneCompositionSet SetOf(params int[] parts)
            => _12ToneCompositionSet.All.Single(s => s.Parts.SequenceEqual(parts));

        [Fact]
        public void TheDropGoesBeforeTheFirstMotifRightOfThePointer()
        {
            var centers = new[] { 10.0, 30.0, 50.0 };
            Assert.Equal(0, MotivicSpanRules.InsertionIndex(centers, 5));
            Assert.Equal(1, MotivicSpanRules.InsertionIndex(centers, 20));
            Assert.Equal(3, MotivicSpanRules.InsertionIndex(centers, 60));
            Assert.Equal(0, MotivicSpanRules.InsertionIndex(new double[0], 60));
        }

        // D406 fifth amendment: "A - Z; AA - AZ, BA - BZ, ... ZA - ZZ; AAA - AAZ ..."
        [Theory]
        [InlineData(0, "A")]
        [InlineData(25, "Z")]
        [InlineData(26, "AA")]
        [InlineData(51, "AZ")]
        [InlineData(52, "BA")]
        [InlineData(77, "BZ")]
        [InlineData(676, "ZA")]
        [InlineData(701, "ZZ")]
        [InlineData(702, "AAA")]
        [InlineData(727, "AAZ")]
        [InlineData(728, "ABA")]
        public void SpanLettersRunAToZThenAAOnward(int ordinal, string letter)
        {
            Assert.Equal(letter, MotivicSpanRules.LetterFor(ordinal));
            Assert.Equal(ordinal, MotivicSpanRules.OrdinalOf(letter));
        }

        [Fact]
        public void EveryLetterReadsBackToItsOrdinalAndNoneRepeats()
        {
            var seen = new HashSet<string>();
            for (int n = 0; n < 20000; n++)
            {
                string letter = MotivicSpanRules.LetterFor(n);
                Assert.True(seen.Add(letter));
                Assert.Equal(n, MotivicSpanRules.OrdinalOf(letter));
            }
            Assert.Equal(-1, MotivicSpanRules.OrdinalOf(""));
            Assert.Equal(-1, MotivicSpanRules.OrdinalOf("a"));
            Assert.Equal(-1, MotivicSpanRules.OrdinalOf("S1"));
        }

        // ── The span box (D453) ──

        [Fact]
        public void TheTransFieldTakesOneSignedDigitAndNothingElse()
        {
            Assert.True(MotivicSpanRules.TryParseTransposition("+3", out int up) && up == 3);
            Assert.True(MotivicSpanRules.TryParseTransposition("-2", out int down) && down == -2);
            Assert.True(MotivicSpanRules.TryParseTransposition(" 7 ", out int plain) && plain == 7);
            Assert.True(MotivicSpanRules.TryParseTransposition("", out int empty) && empty == 0);
            Assert.True(MotivicSpanRules.TryParseTransposition(null, out int none) && none == 0);
            Assert.False(MotivicSpanRules.TryParseTransposition("12", out _));
            Assert.False(MotivicSpanRules.TryParseTransposition("+", out _));
            Assert.False(MotivicSpanRules.TryParseTransposition("a", out _));
            Assert.False(MotivicSpanRules.TryParseTransposition("+-1", out _));
            Assert.Equal(new[] { 63, 65 }, MotivicSpanRules.Transpose(new[] { 60, 62 }, 3));
            Assert.Equal(new[] { 60, 62 }, MotivicSpanRules.Transpose(new[] { 60, 62 }, 0));
        }

        [Fact]
        public void TheRepsFieldMayNotGoBelowWhatAMotifAlreadyStands()
        {
            var placements = MotivicSpanRules.Placements(new[] { A, B, A, A });
            Assert.True(MotivicSpanRules.CanSetRepetitions(placements, 3));
            Assert.True(MotivicSpanRules.CanSetRepetitions(placements, 5));
            Assert.False(MotivicSpanRules.CanSetRepetitions(placements, 2));
            Assert.False(MotivicSpanRules.CanSetRepetitions(placements, 0));
            Assert.True(MotivicSpanRules.CanSetRepetitions(new Dictionary<RowMarker, int>(), 1));
        }

        [Fact]
        public void ACopiedSpanTakesItsTagWithTheLowestFreeNumber()
        {
            var taken = new HashSet<string> { "Fred", "Fred 2", "Fred 3" };
            Assert.Equal("Fred 4", MotivicSpanRules.CopyTag("Fred", taken.Contains));
            Assert.Equal("Alto 2", MotivicSpanRules.CopyTag("Alto", taken.Contains));
            Assert.Equal("", MotivicSpanRules.CopyTag("", taken.Contains));
            Assert.Equal("", MotivicSpanRules.CopyTag(null, taken.Contains));
        }
    }
}
