using System;
using System.Windows.Threading;

namespace Zylafaun.Views
{
    /// <summary>
    /// A label's text is drawn into a picture sized for the screen at the moment the tree
    /// is drawn; a camera move alone does not draw it again, so after a move toward the
    /// tree the picture was shown larger than it was drawn and the text blurred (his
    /// report 2026-12-17; D591). When the camera comes to rest after the wheel, or after a drag
    /// that moved it, the tree is drawn again at the new distance, its positions kept.
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>How long the camera stays still before the tree is drawn again.</summary>
        internal static readonly TimeSpan RedrawAfterCameraRestsFor = TimeSpan.FromMilliseconds(250);

        private DispatcherTimer? _redrawAfterCameraMoveTimer;

        /// <summary>
        /// Draws the tree again once the camera has been still for
        /// <see cref="RedrawAfterCameraRestsFor"/>; each further move starts the wait again.
        /// </summary>
        private void RedrawWhenTheCameraRests()
        {
            if (_redrawAfterCameraMoveTimer == null)
            {
                _redrawAfterCameraMoveTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
                {
                    Interval = RedrawAfterCameraRestsFor
                };
                _redrawAfterCameraMoveTimer.Tick += (_, _) =>
                {
                    _redrawAfterCameraMoveTimer!.Stop();
                    if (_rootNode == null) return;
                    // A camera glide or the tree's growth draws the tree itself as it runs.
                    if (_isExpandingTree) return;
                    RenderScene(recalculateScale: false);
                };
            }
            _redrawAfterCameraMoveTimer.Stop();
            _redrawAfterCameraMoveTimer.Start();
        }
    }
}
