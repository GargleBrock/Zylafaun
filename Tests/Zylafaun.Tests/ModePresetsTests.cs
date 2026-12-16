using System.Linq;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class ModePresetsTests
    {
        [Fact]
        public void GetAllModes_ReturnsNineModesWithDistinctNumbers()
        {
            // The Gregorian octoechos (1-8) plus the post-Gregorian Aeolian (9).
            var modes = ModePresets.GetAllModes();
            Assert.Equal(9, modes.Count);
            Assert.Equal(9, modes.Select(m => m.ModeNumber).Distinct().Count());
            Assert.All(modes, m => Assert.InRange(m.ModeNumber, 1, 9));
        }

        [Theory]
        [InlineData(1, true)]
        [InlineData(2, false)]
        [InlineData(3, true)]
        [InlineData(4, false)]
        [InlineData(5, true)]
        [InlineData(6, false)]
        [InlineData(7, true)]
        [InlineData(8, false)]
        [InlineData(9, true)]
        public void ModePreset_IsAuthentic_IsCorrect(int modeNumber, bool isAuthentic)
        {
            var m = ModePresets.GetAllModes().Single(x => x.ModeNumber == modeNumber);
            Assert.Equal(isAuthentic, m.IsAuthentic);
        }

        [Fact]
        public void ModePreset_Validates()
        {
            foreach (var m in ModePresets.GetAllModes())
                Assert.True(m.Validate(out var err), $"Mode {m.ModeNumber} invalid: {err}");
        }

        [Theory]
        [InlineData(1, 15)]
        [InlineData(2, 30)]
        [InlineData(3, 7)]
        [InlineData(4, 30)]
        [InlineData(5, 30)]
        [InlineData(6, 1)]
        [InlineData(7, 10)]
        [InlineData(8, 20)]
        [InlineData(9, 15)] // Aeolian: analytic stand-in (no corpus; borrows Dorian's window)
        public void ModePreset_IncipitLockInWindow_IsEmpirical(int modeNumber, int expectedWindow)
        {
            var m = ModePresets.GetAllModes().Single(x => x.ModeNumber == modeNumber);
            Assert.Equal(expectedWindow, m.IncipitLockInWindowSize);
        }
    }
}
