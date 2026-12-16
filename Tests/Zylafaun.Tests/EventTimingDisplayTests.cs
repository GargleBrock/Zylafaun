using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    public class EventTimingDisplayTests
    {
        [Fact]
        public void ReadOnlyTimingDisplay_UsesExactMetricSymbolForExactValue()
        {
            var result = FormatExactChrononValue(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, useRestSymbol: false);

            Assert.False(string.IsNullOrEmpty(result.Symbol));
            Assert.Equal("Eighth", result.Description);
        }

        [Fact]
        public void ReadOnlyTimingDisplay_UsesExactQuarterFractionForCompoundOffset()
        {
            ulong measure31PickupOffset = ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3
                + ChrononTime.CHRONONS_PER_QUARTER_NOTE * 7 / 8;

            var result = FormatExactChrononValue(measure31PickupOffset, useRestSymbol: false);

            Assert.Equal(string.Empty, result.Symbol);
            Assert.Equal("3 7/8 quarter-note units", result.Description);
        }

        [Fact]
        public void ReadOnlyTimingDisplay_DoesNotUseApproximateMetricLengthForCompoundOffset()
        {
            ulong measure31PickupOffset = ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3
                + ChrononTime.CHRONONS_PER_QUARTER_NOTE * 7 / 8;

            var approximate = ChrononTime.ToMetricLength(measure31PickupOffset);
            var result = FormatExactChrononValue(measure31PickupOffset, useRestSymbol: false);

            Assert.NotEqual(measure31PickupOffset, approximate.GetDurationInChronons());
            Assert.DoesNotContain(approximate.GetDescription(), result.Description, StringComparison.Ordinal);
        }

        [Fact]
        public void DurationDisplay_CompoundLength_ShowsTiedNoteSeries()
        {
            // 1 3/8 quarter-notes — cannot be a single plain/dotted/double-dotted note,
            // so the duration is written as a series of tied notes.
            ulong oneAndThreeEighthsQuarters = ChrononTime.CHRONONS_PER_QUARTER_NOTE
                + ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3 / 8;

            var result = FormatDurationDisplay(oneAndThreeEighthsQuarters, useRestSymbol: false);

            // The undertie (U+203F) binds the note glyphs together, drawn beneath them.
            Assert.Contains("‿", result.Symbol);
            // "Dotted16th" (no space) matches MetricLength.GetDescription's existing
            // convention, the same text a single dotted note shows elsewhere.
            Assert.Equal("Quarter + Dotted16th (tied)", result.Description);
        }

        [Fact]
        public void OffsetDisplay_CompoundOffset_ShowsGlyphSeriesKeepsFraction()
        {
            // A compound offset now renders as a side-by-side note-glyph series — but NOT
            // tied (a position is not a sounding note) — while the wording stays the exact
            // quarter-unit fraction.
            ulong measure31PickupOffset = ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3
                + ChrononTime.CHRONONS_PER_QUARTER_NOTE * 7 / 8;

            var result = FormatOffsetDisplay(measure31PickupOffset);

            Assert.False(string.IsNullOrEmpty(result.Symbol));
            Assert.DoesNotContain("‿", result.Symbol);
            Assert.Equal("3 7/8 quarter-note units", result.Description);
        }

        [Fact]
        public void DurationDisplay_ExactValue_StillShowsSingleGlyph()
        {
            var result = FormatDurationDisplay(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, useRestSymbol: false);

            Assert.False(string.IsNullOrEmpty(result.Symbol));
            Assert.DoesNotContain("‿", result.Symbol);
            Assert.Equal("Eighth", result.Description);
        }

        [Fact]
        public void TiedNoteGlyphs_TiedNote_ShowsTotalLengthAndMarkedTied()
        {
            // Two eighths tied across a bar line make a quarter.
            ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
            var segments = new List<ulong> { eighth, eighth };

            var (tokens, lengthText, isTied, total) = BuildTiedNoteGlyphs(segments);

            Assert.True(isTied);
            Assert.Equal("Quarter", lengthText);
            Assert.Equal(2 * eighth, total);
            Assert.DoesNotContain("‿", tokens);
        }

        [Fact]
        public void TiedNoteGlyphs_TiedCompoundTotal_ShowsFractionAndTiedSeries()
        {
            ulong dotted32 = ChrononTime.GetNoteLength(32, 1);
            ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var segments = new List<ulong> { dotted32, quarter };

            var (tokens, lengthText, isTied, total) = BuildTiedNoteGlyphs(segments);

            Assert.True(isTied);
            Assert.Equal("1 3/16 quarter-note units", lengthText);
            Assert.Equal(dotted32 + quarter, total);
            Assert.Contains("‿", tokens);
        }

        [Fact]
        public void TiedNoteGlyphs_SingleNote_NotTiedAndNamed()
        {
            var segments = new List<ulong> { ChrononTime.CHRONONS_PER_EIGHTH_NOTE };

            var (tokens, lengthText, isTied, _) = BuildTiedNoteGlyphs(segments);

            Assert.False(isTied);
            Assert.Equal("Eighth", lengthText);
            Assert.DoesNotContain("‿", tokens);
        }

        private static (List<string> Tokens, string LengthText, bool IsTied, ulong Total) BuildTiedNoteGlyphs(List<ulong> segments)
        {
            var method = typeof(EventPropertiesDialog).GetMethod(
                "BuildTiedNoteGlyphs",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(method);
            object? boxed = method!.Invoke(null, new object[] { segments });
            Assert.NotNull(boxed);

            object v = boxed!;
            var fields = v.GetType().GetFields();
            var tokens = (List<string>)fields.Single(f => f.Name == "Item1").GetValue(v)!;
            var lengthText = (string)fields.Single(f => f.Name == "Item2").GetValue(v)!;
            var isTied = (bool)fields.Single(f => f.Name == "Item3").GetValue(v)!;
            var total = (ulong)fields.Single(f => f.Name == "Item4").GetValue(v)!;
            return (tokens, lengthText, isTied, total);
        }

        private static (string Symbol, string Description) FormatExactChrononValue(ulong chronons, bool useRestSymbol)
            => InvokeFormatter("FormatExactChrononValue", chronons, useRestSymbol);

        private static (string Symbol, string Description) FormatDurationDisplay(ulong chronons, bool useRestSymbol)
            => InvokeFormatter("FormatDurationDisplay", chronons, useRestSymbol);

        private static (string Symbol, string Description) FormatOffsetDisplay(ulong chronons)
        {
            var method = typeof(EventPropertiesDialog).GetMethod(
                "FormatOffsetDisplay",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(method);
            object? boxed = method!.Invoke(null, new object[] { chronons });
            Assert.NotNull(boxed);

            object boxedValue = boxed!;
            var fields = boxedValue.GetType().GetFields();
            string symbol = (string)fields.Single(f => f.Name == "Item1").GetValue(boxedValue)!;
            string description = (string)fields.Single(f => f.Name == "Item2").GetValue(boxedValue)!;

            return (symbol, description);
        }

        private static (string Symbol, string Description) InvokeFormatter(string methodName, ulong chronons, bool useRestSymbol)
        {
            var method = typeof(EventPropertiesDialog).GetMethod(
                methodName,
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(method);
            object? boxed = method!.Invoke(null, new object[] { chronons, useRestSymbol });
            Assert.NotNull(boxed);

            object boxedValue = boxed!;
            var fields = boxedValue.GetType().GetFields();
            string symbol = (string)fields.Single(f => f.Name == "Item1").GetValue(boxedValue)!;
            string description = (string)fields.Single(f => f.Name == "Item2").GetValue(boxedValue)!;

            return (symbol, description);
        }
    }
}
