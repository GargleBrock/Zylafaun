using System;
using System.Collections.Generic;
using System.IO;
using Xunit;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D564 (his order 2026-12-04, "yes, build the zip page turn"; ISS-231): the zip's
    /// arithmetic. The view shows whole systems from a top system down; the cursor reads them
    /// while they stand still; going on from the last whole system to the next moves every
    /// system up by one; any other move places the view at once.
    /// </summary>
    public class NotationZipMapTests
    {
        // A title block 50 high, then systems 100 high, four bars each.
        private static List<SystemBand> EvenSystems(int count)
        {
            var list = new List<SystemBand>();
            for (int i = 0; i < count; i++)
                list.Add(new SystemBand(4 * i, 4 * i + 3, 50 + 100 * i, 150 + 100 * i));
            return list;
        }

        // Three whole systems fit, and 30 of a fourth.
        private const double View = 330;

        /// <summary>His report 2026-12-13 ("When playback begins, the title lane is removed, and the
        /// score jumps up"): the title counts as part of the first system, so fewer systems may
        /// stand under it, and it leaves with the first system; a view too low for both keeps the
        /// system.</summary>
        [Fact]
        public void TheTitleStandsWithTheFirstSystem_AndLeavesWithIt()
        {
            var plain = EvenSystems(10);
            var systems = NotationZipMap.WithTitle(plain, -4, View);
            Assert.Equal((-4.0, 150.0), (systems[0].Top, systems[0].Bottom));
            Assert.Equal(plain[1], systems[1]);
            Assert.Equal(1, NotationZipMap.LastWholeSystem(systems, 0, View));     // the title takes the third one's place
            Assert.Equal(0, NotationZipMap.TopSystemAt(systems, -4));
            Assert.Equal(1, NotationZipMap.TopFor(systems, 2, 0, View));
            Assert.True(NotationZipMap.IsZipStep(systems, 2, 0, View));

            Assert.Same(plain, NotationZipMap.WithTitle(plain, -4, 120));          // title and first system need 154
            Assert.Empty(NotationZipMap.WithTitle(new List<SystemBand>(), -4, View));
        }

        [Fact]
        public void TheCursorReadsDownAStillView_ThenEachNextSystemMovesTheViewOnByOne()
        {
            var systems = EvenSystems(10);

            Assert.Equal(2, NotationZipMap.LastWholeSystem(systems, 0, View));
            for (int reading = 0; reading <= 2; reading++)
            {
                Assert.Equal(0, NotationZipMap.TopFor(systems, reading, 0, View));
                Assert.False(NotationZipMap.IsZipStep(systems, reading, 0, View));
            }

            // The cursor goes on from the bottom system to the next: one system on, as a slide.
            Assert.Equal(1, NotationZipMap.TopFor(systems, 3, 0, View));
            Assert.True(NotationZipMap.IsZipStep(systems, 3, 0, View));

            // After it the cursor reads in the bottom place: each next system is one more step.
            for (int top = 1; top < 7; top++)
            {
                int reading = top + 2;
                Assert.Equal(top, NotationZipMap.TopFor(systems, reading, top, View));
                Assert.Equal(top + 1, NotationZipMap.TopFor(systems, reading + 1, top, View));
                Assert.True(NotationZipMap.IsZipStep(systems, reading + 1, top, View));
            }
        }

        [Fact]
        public void AJumpBackShowsTheReadSystemAtTheTop_AndAJumpForwardIsPlacedAtOnce()
        {
            var systems = EvenSystems(10);

            // Back above the view (a restart): that system at the top, as a page shows it.
            Assert.Equal(1, NotationZipMap.TopFor(systems, 1, 3, View));
            Assert.False(NotationZipMap.IsZipStep(systems, 1, 3, View));

            // Forward past the next system: the reading system in the bottom place, not a slide.
            Assert.Equal(5, NotationZipMap.TopFor(systems, 7, 0, View));
            Assert.False(NotationZipMap.IsZipStep(systems, 7, 0, View));

            // No top yet (the first frame): the reading system at the top.
            Assert.Equal(4, NotationZipMap.TopFor(systems, 4, -1, View));
        }

        [Fact]
        public void OnlyWholeSystemsAreUncovered_AndTheTopIsTheFirstSystemStartingInView()
        {
            var systems = EvenSystems(10);

            Assert.Equal(300, NotationZipMap.WholeSystemsDepth(systems, 0, View));
            Assert.Equal(300, NotationZipMap.WholeSystemsDepth(systems, 4, View));
            // At the end fewer systems are left than the view holds: they are all whole.
            Assert.Equal(200, NotationZipMap.WholeSystemsDepth(systems, 8, View));

            Assert.Equal(0, NotationZipMap.TopSystemAt(systems, 0));    // the title block above
            Assert.Equal(0, NotationZipMap.TopSystemAt(systems, 50));
            Assert.Equal(1, NotationZipMap.TopSystemAt(systems, 60));   // system 0 is cut: the first whole one
            Assert.Equal(9, NotationZipMap.TopSystemAt(systems, 5000));
            Assert.Equal(-1, NotationZipMap.TopSystemAt(new List<SystemBand>(), 0));

            Assert.Equal(0, NotationZipMap.SystemOfBar(systems, 3));
            Assert.Equal(1, NotationZipMap.SystemOfBar(systems, 4));
            Assert.Equal(9, NotationZipMap.SystemOfBar(systems, 39));
            Assert.Equal(-1, NotationZipMap.SystemOfBar(systems, 40));
        }

        [Fact]
        public void ASystemTallerThanTheViewStandsAlone_AndTheNextIsStillAStep()
        {
            var systems = EvenSystems(5);
            const double small = 80;

            Assert.Equal(0, NotationZipMap.LastWholeSystem(systems, 0, small));
            Assert.Equal(1, NotationZipMap.TopFor(systems, 1, 0, small));
            Assert.True(NotationZipMap.IsZipStep(systems, 1, 0, small));
            Assert.Equal(small, NotationZipMap.WholeSystemsDepth(systems, 0, small));   // nothing to cover
        }

        [Fact]
        public void SystemsOfUnequalHeight_TheNewTopIsTheFirstUnderWhichTheReadingSystemIsWhole()
        {
            // Heights 100, 60, 60, 160, 100: the tall fourth system needs two systems to leave.
            var systems = new List<SystemBand>
            {
                new SystemBand(0, 3, 0, 100),
                new SystemBand(4, 7, 100, 160),
                new SystemBand(8, 11, 160, 220),
                new SystemBand(12, 15, 220, 380),
                new SystemBand(16, 19, 380, 480),
            };
            Assert.Equal(2, NotationZipMap.LastWholeSystem(systems, 0, 300));
            Assert.Equal(1, NotationZipMap.TopFor(systems, 3, 0, 300));    // 380 - 100 = 280 fits
            Assert.True(NotationZipMap.IsZipStep(systems, 3, 0, 300));

            // In a view 250 high: from top 2 the cursor goes on to system 4, which is whole only
            // with itself at the top (480 - 220 = 260 does not fit): the step moves two systems.
            Assert.Equal(3, NotationZipMap.LastWholeSystem(systems, 2, 250));
            Assert.Equal(4, NotationZipMap.TopFor(systems, 4, 2, 250));
            Assert.True(NotationZipMap.IsZipStep(systems, 4, 2, 250));
        }

        [Fact]
        public void TheAdvanceIsKeptInTheSettingsFileByName_AndAnOlderFileTakesThePageTurn()
        {
            string dir = Path.Combine(Path.GetTempPath(), "zylafaun-zip-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "settings.json");
                var store = new SharedSettingsStore(path);
                var s = store.Load();
                Assert.Equal(NotationAdvance.PageTurn, s.NotationAdvance);
                s.NotationAdvance = NotationAdvance.Zip;
                store.Save(s);

                string text = File.ReadAllText(path);
                Assert.Contains("\"NotationAdvance\": \"Zip\"", text);
                Assert.Equal(NotationAdvance.Zip, new SharedSettingsStore(path).Load().NotationAdvance);

                // A file written before the setting existed: the page turn.
                File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(
                    text, "^\\s*\"NotationAdvance\": \"Zip\",\\r?\\n", "", System.Text.RegularExpressions.RegexOptions.Multiline));
                Assert.DoesNotContain("NotationAdvance", File.ReadAllText(path));
                Assert.Equal(NotationAdvance.PageTurn, new SharedSettingsStore(path).Load().NotationAdvance);
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }
    }
}
