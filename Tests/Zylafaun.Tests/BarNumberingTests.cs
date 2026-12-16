using System.Linq;
using Xunit;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D568 (his order 2026-12-05: "In settings, add an entry for how frequently the numbers
    /// appear. Add a checkbox if this is to apply to the piano roll."): which bars carry a number.
    /// </summary>
    public class BarNumberingTests
    {
        private static int[] Numbered(BarNumberInterval interval, int bars, params int[] lineStarts)
            => Enumerable.Range(1, bars).Where(b => BarNumbering.Shows(interval, b, lineStarts.Contains(b))).ToArray();

        [Fact]
        public void EveryBar_NumbersEachBar()
            => Assert.Equal(Enumerable.Range(1, 12).ToArray(), Numbered(BarNumberInterval.EveryBar, 12));

        [Fact]
        public void AnInterval_NumbersBarOne_ThenItsMultiples()
        {
            Assert.Equal(new[] { 1, 2, 4, 6, 8, 10, 12 }, Numbered(BarNumberInterval.EverySecondBar, 12));
            Assert.Equal(new[] { 1, 4, 8, 12 }, Numbered(BarNumberInterval.EveryFourthBar, 12));
            Assert.Equal(new[] { 1, 5, 10, 15, 20 }, Numbered(BarNumberInterval.EveryFifthBar, 22));
            Assert.Equal(new[] { 1, 10, 20 }, Numbered(BarNumberInterval.EveryTenthBar, 25));
        }

        [Fact]
        public void FirstBarOfEachLine_NumbersOnlyTheBarsThatBeginALine()
        {
            Assert.Equal(new[] { 1, 6, 11 }, Numbered(BarNumberInterval.FirstBarOfEachLine, 14, 1, 6, 11));
            // Under an interval the line's start counts for nothing.
            Assert.Equal(new[] { 1, 5, 10 }, Numbered(BarNumberInterval.EveryFifthBar, 14, 1, 6, 11));
        }

        [Fact]
        public void TheSetting_IsKeptByName_AndAnOldFileNumbersEveryBar()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zylafaun-bar-numbering-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var store = new SharedSettingsStore(System.IO.Path.Combine(folder, "settings.json"));
                store.Save(new SharedSettings { BarNumberInterval = BarNumberInterval.EveryFifthBar, BarNumbersInPianoRoll = true });
                Assert.Contains("\"BarNumberInterval\": \"EveryFifthBar\"", System.IO.File.ReadAllText(store.SettingsPath).Replace("\":\"", "\": \""));
                var back = store.Load();
                Assert.Equal(BarNumberInterval.EveryFifthBar, back.BarNumberInterval);
                Assert.True(back.BarNumbersInPianoRoll);

                var oldStore = new SharedSettingsStore(System.IO.Path.Combine(folder, "old.json"));
                System.IO.File.WriteAllText(oldStore.SettingsPath, "{ \"DefaultVelocity\": 80 }");
                var old = oldStore.Load();
                Assert.Equal(BarNumberInterval.EveryBar, BarNumbering.Read(old));
                Assert.False(old.BarNumbersInPianoRoll);
                // D568: the Gray slider starts at 78% where the file holds no value.
                Assert.Equal(78.0, old.NotationDarkFontGrayPercent);
            }
            finally
            {
                try { System.IO.Directory.Delete(folder, recursive: true); } catch { }
            }
        }
    }
}
