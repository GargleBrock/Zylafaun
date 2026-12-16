using System.Windows.Controls.Primitives;

namespace Zylafaun.Views.Controls
{
    // Dedicated header open/close toggle control to prevent style drift.
    // Always styled via global style defined in Styles/ButtonStyles.xaml
    // with TargetType = HeaderToggle BasedOn = HeaderOpenCloseToggle.
    public class HeaderToggle : ToggleButton
    {
        static HeaderToggle()
        {
            // No default style key override is needed when App resources provide
            // a style for this TargetType. This keeps theme wiring simple.
        }
    }
}
