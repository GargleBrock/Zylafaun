using System;
using System.Windows;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// The Blackboard in a window of our own (D482, 2026-11-10), opened by View ▸ Blackboard
    /// now that the Blackboard is no longer a tab of the main window's right-hand tabbed
    /// window. It holds the main window's one <see cref="BlackboardInspector"/>, which lives
    /// for the whole run, and lets go of it when it closes, so the next window can hold it.
    /// Like the Notation window it switches to a docking window and back (D482 first
    /// amendment): its dock button asks the main window to hand the view to the docking
    /// system.
    /// </summary>
    public partial class BlackboardWindow : DialogLiteWindow
    {
        private readonly BlackboardInspector _view;

        /// <summary>True once <see cref="ReleaseView"/> has taken the view out of this window.</summary>
        private bool _viewReleased;

        /// <summary>A window holding <paramref name="view"/>, the main window's Blackboard.</summary>
        public BlackboardWindow(BlackboardInspector view)
        {
            InitializeComponent();
            _view = view;
            _view.Tag = "Interactive";
            ViewGrid.Children.Insert(0, _view);
            // Let go of the view, so a later window can take it: a view still held by this
            // closed window's grid could not be put in another.
            Closed += (_, _) =>
            {
                if (!_viewReleased) ViewGrid.Children.Remove(_view);
            };
        }

        /// <summary>The Blackboard view this window holds.</summary>
        public BlackboardInspector View => _view;

        /// <summary>
        /// True for a window that takes over a Blackboard already on the screen — the docking
        /// Blackboard coming back: it appears at once, in one step with the window it replaces,
        /// instead of fading in as every DialogLite does (D52), as the Notation window does
        /// (D415 fifth amendment). View ▸ Blackboard's window still fades in.
        /// </summary>
        public bool AppearsAtOnce { get; init; }

        protected override bool FadesInOnShow => !AppearsAtOnce;

        /// <summary>The dock button was clicked. The main window answers by moving this
        /// window's view into a floating docking window and closing this one.</summary>
        public event EventHandler? MakeDockableRequested;

        /// <summary>
        /// Takes the view out of this window, so it can be shown elsewhere; the window is then
        /// closed by its caller.
        /// </summary>
        public BlackboardInspector ReleaseView()
        {
            _viewReleased = true;
            ViewGrid.Children.Remove(_view);
            return _view;
        }

        private void MakeDockableButton_Click(object sender, RoutedEventArgs e)
            => MakeDockableRequested?.Invoke(this, EventArgs.Empty);

        /// <summary>Chrome "?" button: the main window's help page, which describes the
        /// Blackboard among the working views.</summary>
        protected override void OnHelpRequested()
        {
            Help.HelpService.Show("main-window", this);
        }

        // Corner grip drag → resize the window (borderless DialogLite has no OS resize edges).
        private void ResizeGrip_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        {
            Width = Math.Max(MinWidth, Width + e.HorizontalChange);
            Height = Math.Max(MinHeight, Height + e.VerticalChange);
        }
    }
}
