using System.Linq;
using System.Reflection;
using System.Windows;
using Xunit;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D490: the program reads Windows' right-handed menu setting as off, so menus drop
    /// from their heading's left side and submenus open on the right — and it stays off
    /// when Windows announces a settings change and WPF refills its copy of the setting.
    /// Where the menus land on the screen was measured in a visible scratch window
    /// (see <see cref="MenusOpenRightward"/>); an off-screen test window cannot show it,
    /// because a popup is pushed back onto the monitor.
    /// </summary>
    public class MenusOpenRightwardTests
    {
        private const int SPI_SETMENUDROPALIGNMENT = 0x001C;

        [Fact]
        public void The_setting_reads_off_after_install_and_after_a_settings_change()
        {
            MenusOpenRightward.Install();
            Assert.True(MenusOpenRightward.IsInForce, "the private field was not found or not set");
            Assert.False(SystemParameters.MenuDropAlignment);

            // What WPF does on WM_SETTINGCHANGE: refill one setting, then every setting.
            var invalidate = typeof(SystemParameters).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                .Where(m => m.Name == "InvalidateCache").ToArray();
            var one = invalidate.Single(m => m.GetParameters().Length == 1);
            one.Invoke(null, new object[] { SPI_SETMENUDROPALIGNMENT });
            Assert.False(SystemParameters.MenuDropAlignment, "a refill of the one setting brought the mirroring back");

            var all = invalidate.SingleOrDefault(m => m.GetParameters().Length == 0);
            all?.Invoke(null, null);
            Assert.False(SystemParameters.MenuDropAlignment, "a refill of every setting brought the mirroring back");
        }
    }
}
