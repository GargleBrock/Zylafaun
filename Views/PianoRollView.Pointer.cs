using System.Windows;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D498 (his order 2026-11-13) as D579 has it (2026-12-13): Space plays and stops ONLY, and
    /// ALWAYS, while the pointer is over the lanes — the scrolling area holding every channel's
    /// lane, note lanes and function lanes alike, right of the keyboard and below the measure
    /// numbers and the marker lanes — whichever of the program's windows has the keyboard. With
    /// the pointer anywhere else Space goes to what has the keyboard (the Name box types it).
    /// The key itself is heard by <see cref="PointerPlaceKeys"/>.
    /// </summary>
    public partial class PianoRollView : IPlaysUnderPointer
    {
        bool IPlaysUnderPointer.PlaysAt(DependencyObject over) => PointerPlaceKeys.IsWithin(over, TimelineScrollViewer);

        void IPlaysUnderPointer.PlayOrStop() => ToggleRunStop_Click(this, new RoutedEventArgs());
    }
}
