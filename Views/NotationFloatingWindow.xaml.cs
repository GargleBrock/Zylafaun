using System;
using System.Collections.Generic;
using System.Windows;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// The Notation view in a floating window of its own (D415 first amendment), opened by the
    /// piano roll's treble-clef button. The main window owns it, binds its view to the piano
    /// roll and closes it; closing it shuts the view down, so nothing stays subscribed to the
    /// playback feed or the roll — unless the view was first handed on to the docking system
    /// by the dock button (D415 second amendment), which then owns it.
    /// </summary>
    public partial class NotationFloatingWindow : DialogLiteWindow
    {
        private readonly NotationView _view;

        /// <summary>True once <see cref="ReleaseView"/> has taken the view out of this window.</summary>
        private bool _viewReleased;

        /// <summary>A window holding a fresh Notation view, as the clef button opens it.</summary>
        public NotationFloatingWindow() : this(new NotationView()) { }

        /// <summary>
        /// A window holding <paramref name="view"/>, a Notation view already bound and drawn —
        /// the one coming back from the docking system (D415 fourth amendment), so the score is
        /// not drawn again and keeps its scroll place.
        /// </summary>
        public NotationFloatingWindow(NotationView view)
        {
            InitializeComponent();
            // D415 eighth amendment: Windows resizes the window from the gray frame and the
            // top of the title bar, its buttons kept for clicking.
            WindowEdgeResize.Attach(this, side: ResizeFrame.Padding.Left, top: TopResizeEdge,
                                    corner: ResizeCorner, keptRects: TitleBarButtonRects);
            _view = view;
            _view.Tag = "Interactive";
            ViewGrid.Children.Insert(0, _view);
            Closed += (_, _) =>
            {
                if (!_viewReleased) _view.Shutdown();
            };
            // Brought to the front with nothing inside holding the keyboard (its title bar
            // pressed), the window hands the keyboard to the view, so Ctrl+Z and Ctrl+Shift+Z
            // reach its edit-history keys at once.
            Activated += (_, _) =>
            {
                if (!_viewReleased && !IsKeyboardFocusWithin) System.Windows.Input.Keyboard.Focus(_view);
            };
        }

        /// <summary>The Notation view this window holds.</summary>
        public NotationView View => _view;

        /// <summary>
        /// True for a window that takes over a Notation already on the screen — the docking
        /// Notation coming back (D415 fifth amendment): it appears at once, in one step with
        /// the window it replaces, instead of fading in as every DialogLite does (D52). The
        /// clef button's window still fades in.
        /// </summary>
        public bool AppearsAtOnce { get; init; }

        protected override bool FadesInOnShow => !AppearsAtOnce;

        /// <summary>
        /// The window fades out as it closes, over the half second it fades in (his report
        /// 2026-12-13: "It pops closed rather than fading out. Fix that"). It goes at once when its
        /// view was handed to the docking system, whose window already stands in its place.
        /// </summary>
        protected override bool FadesOutOnClose => !_viewReleased;

        /// <summary>
        /// The dock button was clicked (D415 second amendment). The main window answers by
        /// moving this window's view into a floating docking window and closing this one.
        /// </summary>
        public event EventHandler? MakeDockableRequested;

        /// <summary>
        /// Takes the Notation view out of this window, still bound and still drawn, so it can
        /// be shown elsewhere. Closing the window afterwards does not shut the view down; the
        /// new holder does that when it closes.
        /// </summary>
        public NotationView ReleaseView()
        {
            _viewReleased = true;
            ViewGrid.Children.Remove(_view);
            return _view;
        }

        private void MakeDockableButton_Click(object sender, RoutedEventArgs e)
            => MakeDockableRequested?.Invoke(this, EventArgs.Empty);

        /// <summary>Chrome "?" button: the Notation help page, as the view's own "?" opens.</summary>
        protected override void OnHelpRequested()
        {
            Help.HelpService.Show("notation", this);
        }

        /// <summary>The top resize edge: the accent line and the top 4 units of the title bar.</summary>
        private const double TopResizeEdge = 5;

        /// <summary>How far along each edge from a corner the corner's resize reaches.</summary>
        private const double ResizeCorner = 16;

        /// <summary>The title bar's button groups, in window coordinates: clicks there stay the
        /// buttons' own, never a resize.</summary>
        private IEnumerable<Rect> TitleBarButtonRects()
        {
            foreach (var name in new[] { "TopLeftButtons", "TopRightButtons" })
            {
                if (GetTemplateChild(name) is FrameworkElement group && group.IsVisible && group.ActualWidth > 0)
                    yield return group.TransformToAncestor(this).TransformBounds(new Rect(group.RenderSize));
            }
        }

        // Corner grip drag → resize the window (borderless DialogLite has no OS resize edges).
        private void ResizeGrip_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        {
            Width = Math.Max(MinWidth, Width + e.HorizontalChange);
            Height = Math.Max(MinHeight, Height + e.VerticalChange);
        }
    }
}
