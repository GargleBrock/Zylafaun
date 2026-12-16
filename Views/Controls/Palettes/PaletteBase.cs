using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models.Palettes;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Palettes;

namespace Zylafaun.Views.Controls.Palettes
{
    /// <summary>
    /// What every palette IS (ruling D252 and its amendments): a control configured
    /// ONCE by its consumer, when it is made, and never after. The
    /// <see cref="PaletteConfiguration"/> given to the constructor — the palette,
    /// the composition, the width and height, the spacing — is all the palette will
    /// ever be told; the buttons are built here, from the definition as it stands at
    /// that moment, and stay as built. There is no setter and no Rebuild. A consumer
    /// that wants the palette to show something else makes a new one.
    /// <para>
    /// The FUNCTION is the same for every palette and lives here, so that every
    /// palette in the program behaves alike whatever its layout: the buttons hold
    /// REFERENCES only; all stand at the palette's one button height — set per
    /// palette, in its definition — and each at whatever width its own visual
    /// takes; they flow in order into stacked lanes, each lane center-justified
    /// (point 7); overflow scrolls behind the house dark vertical scroll bar and
    /// never sideways, and the palette never grows past the size it was given
    /// (point 8); dragging a button carries a REFERENCE to it (point 9), offered
    /// under <see cref="DragFormat"/> as a <see cref="PaletteReference"/>, and what
    /// a drop target does with it is the target's business.
    /// </para>
    /// <para>
    /// The buttons are SELECTABLE (D252 fifth amendment, his order 2026-10-21:
    /// "Palette buttons must be selectable, or they're not usable"). A click selects
    /// one button alone; Ctrl+click adds or removes one; Shift+click selects the run
    /// from the button last clicked to this one, in flow order; a click on the
    /// palette's empty space clears the selection. A press that moves far enough
    /// drags instead of selecting. A selected button carries a 1px WHITE outline
    /// (D252 ninth amendment, his order 2026-10-23: the house teal read as a shift of
    /// the type color, not as a selection), drawn over its edge so nothing moves; it
    /// lies along the outer pixel of the two-pixel type-colored outline the visual
    /// carries (seventh and eighth amendments), the inner pixel still showing the type
    /// color while the button is selected, and white is never a type color. The selection
    /// is what the user does with the palette, not part of its configuration: it
    /// changes nothing the palette was given. <see cref="SelectedIndices"/> names
    /// the selected buttons by their index in <see cref="Palette"/>'s button list,
    /// <see cref="SelectionChanged"/> says when they change, and a consumer may set
    /// or clear the selection itself.
    /// </para>
    /// <para>
    /// The palette formats nothing: each button's look is made by the referenced
    /// type's own maker, from <see cref="PaletteButtonVisualRegistry"/> (point 10).
    /// A reference that cannot be resolved — a deleted asset, a local object of some
    /// other composition — makes no button at all: it VANISHES (his ruling,
    /// 2026-08-27).
    /// </para>
    /// <para>
    /// A derived palette adds behaviour beyond this shared function and nothing
    /// else; it reaches the buttons through <see cref="ButtonHosts"/>. The plain
    /// palette, which adds nothing, is <see cref="PaletteControl"/>.
    /// </para>
    /// </summary>
    public abstract class PaletteBase : UserControl
    {
        /// <summary>
        /// The drag-and-drop format a palette button offers: one
        /// <see cref="PaletteReference"/>, the reference the button holds.
        /// </summary>
        public const string DragFormat = "Zylafaun.Palette.Reference";

        private readonly List<FrameworkElement> _buttonHosts = new();

        /// <summary>For each host, the index of its button in <see cref="Palette"/>'s list.</summary>
        private readonly List<int> _hostButtonIndex = new();

        /// <summary>For each host, the outline that shows while it is selected.</summary>
        private readonly List<Rectangle> _selectionMarks = new();

        /// <summary>The selected buttons, by index in <see cref="Palette"/>'s list.</summary>
        private readonly HashSet<int> _selected = new();

        /// <summary>The button last clicked alone, the start of a Shift+click run; -1 for none.</summary>
        private int _anchor = -1;

        private readonly bool _built;

        private Point _dragOrigin;
        private PaletteReference? _dragCandidate;

        static PaletteBase()
        {
            // The size was given once, with the configuration; a later change is a
            // programming error and is refused before WPF stores it, rather than
            // silently re-flowing the lanes.
            WidthProperty.OverrideMetadata(typeof(PaletteBase),
                new FrameworkPropertyMetadata(null, (d, value) => FixedAfterBuild((PaletteBase)d, WidthProperty, value)));
            HeightProperty.OverrideMetadata(typeof(PaletteBase),
                new FrameworkPropertyMetadata(null, (d, value) => FixedAfterBuild((PaletteBase)d, HeightProperty, value)));
        }

        protected PaletteBase(PaletteConfiguration configuration)
        {
            Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

            // The definition as it stands now; what the consumer does to its own copy
            // afterwards does not reach this palette.
            Palette = configuration.Palette.Clone();

            // The buttons of one type stand together on every palette (D252 eleventh
            // amendment). A stored order that no longer has them so — an attribute's
            // Type was changed after its button was put on — is put right in this
            // copy before the buttons are made. A consumer that acts on its own
            // definition by SelectedIndices gathers that definition the same way
            // first, so the two orders agree.
            Palette.GatherByType(PaletteButtonTypes.In(configuration.Composition));

            Width = configuration.Width;
            Height = configuration.Height;
            Background = Application.Current?.TryFindResource("ZyWndBackground") as Brush
                         ?? new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30));

            var lanes = new PaletteLanePanel
            {
                ItemSpacing = configuration.ItemSpacing,
                LaneSpacing = configuration.LaneSpacing,
            };

            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = lanes,
            };

            // The house dark vertical scroll bar (D252 point 8). Applied to the
            // scroller's own bars only, so nothing else in the host window is touched.
            if (Application.Current?.TryFindResource("DarkHalfWidthScrollBar") is Style bar)
                scroller.Resources.Add(typeof(ScrollBar), bar);

            Content = scroller;

            // A release on the palette's empty space clears the selection. A release
            // on a button is handled by the button and never arrives here; one on
            // the scroll bar is the scroll bar's and clears nothing.
            MouseLeftButtonUp += (_, e) =>
            {
                _dragCandidate = null;
                if (!IsInsideScrollBar(e.OriginalSource as DependencyObject))
                    ClearSelection();
            };

            BuildButtons(lanes);
            _built = true;
        }

        /// <summary>What the consumer gave this palette when it was made.</summary>
        public PaletteConfiguration Configuration { get; }

        /// <summary>
        /// The palette this control shows, as it stood when the control was made —
        /// its own copy, not the consumer's object.
        /// </summary>
        public PaletteDefinition Palette { get; }

        /// <summary>The one height every button on this palette stands at.</summary>
        public double ButtonHeight => Palette.ButtonHeight;

        /// <summary>How many buttons were made.</summary>
        public int ButtonCount => _buttonHosts.Count;

        /// <summary>
        /// How many of the palette's references made no button because they could
        /// not be resolved. Zero when everything on the palette was found.
        /// </summary>
        public int VanishedButtonCount { get; private set; }

        /// <summary>
        /// The selected buttons, as indices into <see cref="Palette"/>'s button list,
        /// in flow order. Only a button that was drawn can be selected.
        /// </summary>
        public IReadOnlyList<int> SelectedIndices => _selected.OrderBy(i => i).ToList();

        /// <summary>The references the selected buttons hold, in flow order.</summary>
        public IReadOnlyList<PaletteReference> SelectedReferences =>
            SelectedIndices.Select(i => Palette.Buttons[i]).ToList();

        /// <summary>Raised whenever the selection changes, by the user or by a call.</summary>
        public event EventHandler? SelectionChanged;

        /// <summary>
        /// Makes exactly these buttons the selection, by index into
        /// <see cref="Palette"/>'s button list. An index with no drawn button is
        /// passed over. The highest kept index becomes the start of the next
        /// Shift+click run.
        /// </summary>
        public void SetSelection(IEnumerable<int> indices)
        {
            ArgumentNullException.ThrowIfNull(indices);

            _selected.Clear();
            foreach (int index in indices)
                if (_hostButtonIndex.Contains(index))
                    _selected.Add(index);

            _anchor = _selected.Count > 0 ? _selected.Max() : -1;
            SelectionApplied();
        }

        /// <summary>Selects nothing. Says so only if something was selected.</summary>
        public void ClearSelection()
        {
            if (_selected.Count == 0) return;

            _selected.Clear();
            _anchor = -1;
            SelectionApplied();
        }

        /// <summary>
        /// The buttons, in lane order: each the element that holds one reference's
        /// visual at the button height. A derived palette hangs its own behaviour on
        /// these; <see cref="ReferenceOf"/> gives the reference one holds.
        /// </summary>
        protected IReadOnlyList<FrameworkElement> ButtonHosts => _buttonHosts;

        /// <summary>The reference a button from <see cref="ButtonHosts"/> holds.</summary>
        protected static PaletteReference ReferenceOf(FrameworkElement buttonHost) =>
            (PaletteReference)buttonHost.Tag;

        /// <summary>
        /// The index in <see cref="Palette"/>'s button list of the button a host from
        /// <see cref="ButtonHosts"/> holds — the index <see cref="SelectedIndices"/> and
        /// <see cref="SetSelection"/> speak in.
        /// </summary>
        protected int ButtonIndexOf(FrameworkElement buttonHost) =>
            _hostButtonIndex[_buttonHosts.IndexOf(buttonHost)];

        /// <summary>
        /// The coercion that holds Width and Height at their configured values once
        /// the palette is built: the same value passes, any other throws, and WPF
        /// keeps the value it had.
        /// </summary>
        private static object FixedAfterBuild(PaletteBase palette, DependencyProperty property, object value)
        {
            if (!palette._built) return value;

            double configured = property == WidthProperty ? palette.Configuration.Width : palette.Configuration.Height;
            if (value is double asked && asked == configured) return value;

            throw new InvalidOperationException(
                $"A palette's {property.Name} is configured when the palette is made and cannot be changed after " +
                "(D252 point 1, amended 2026-10-20). Make a new palette instead.");
        }

        private void BuildButtons(PaletteLanePanel lanes)
        {
            var context = new PaletteVisualContext
            {
                ButtonHeight = ButtonHeight,
                Composition = Configuration.Composition,
                // A lane's width: the palette's, less the dark scroll bar that shows
                // when the lanes overflow, and a spacing at either side.
                MaxButtonWidth = Math.Max(1, Configuration.Width
                    - SystemParameters.VerticalScrollBarWidth - 2 * Configuration.ItemSpacing),
            };

            for (int index = 0; index < Palette.Buttons.Count; index++)
            {
                var reference = Palette.Buttons[index];
                var visual = PaletteButtonVisualRegistry.CreateVisual(reference, context);
                if (visual is null)
                {
                    VanishedButtonCount++;
                    continue;
                }

                var host = WrapAsButton(visual, reference, index, ButtonHeight);
                _buttonHosts.Add(host);
                _hostButtonIndex.Add(index);
                lanes.Children.Add(host);
            }

            if (VanishedButtonCount > 0)
            {
                TraceLogger.LogInspectorEvent("Palettes",
                    $"Palette \"{Palette.Name}\": {VanishedButtonCount} of {Palette.Buttons.Count} " +
                    "reference(s) could not be resolved; those buttons are not shown.");
            }
        }

        /// <summary>
        /// Holds one type's visual at the palette's button height, makes it a drag
        /// source for its reference, and gives it the selection outline. The visual
        /// itself is left alone — the palette does not restyle what a type made; the
        /// outline lies over the host's outermost pixel ring and moves nothing.
        /// </summary>
        private FrameworkElement WrapAsButton(FrameworkElement visual, PaletteReference reference, int index, double buttonHeight)
        {
            var mark = new Rectangle
            {
                // White, not the house teal (D252 ninth amendment): over a colored
                // type outline the teal read as a bluer, dimmer type color.
                Stroke = Brushes.White,
                StrokeThickness = 1,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                SnapsToDevicePixels = true,
            };
            _selectionMarks.Add(mark);

            var host = new Border
            {
                Height = buttonHeight,
                Background = Brushes.Transparent,
                Child = new Grid { Children = { visual, mark } },
                Tag = reference,
                ClipToBounds = true,
                UseLayoutRounding = true,
            };

            host.PreviewMouseLeftButtonDown += (_, e) =>
            {
                _dragOrigin = e.GetPosition(this);
                _dragCandidate = reference;
            };

            host.MouseMove += (sender, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || _dragCandidate is null) return;

                var now = e.GetPosition(this);
                if (Math.Abs(now.X - _dragOrigin.X) < SystemParameters.MinimumHorizontalDragDistance
                    && Math.Abs(now.Y - _dragOrigin.Y) < SystemParameters.MinimumVerticalDragDistance)
                    return;

                var carried = _dragCandidate;
                _dragCandidate = null;
                DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(DragFormat, carried),
                    DragDropEffects.Copy);
            };

            // A release with no drag begun is a click: it selects.
            host.MouseLeftButtonUp += (_, e) =>
            {
                bool click = _dragCandidate is not null;
                _dragCandidate = null;
                if (!click) return;

                ClickSelect(index, Keyboard.Modifiers);
                e.Handled = true;
            };

            return host;
        }

        /// <summary>The selection rules of a click on the button at this index.</summary>
        private void ClickSelect(int index, ModifierKeys modifiers)
        {
            if ((modifiers & ModifierKeys.Control) != 0)
            {
                if (!_selected.Remove(index)) _selected.Add(index);
                _anchor = index;
            }
            else if ((modifiers & ModifierKeys.Shift) != 0 && _anchor >= 0)
            {
                int low = Math.Min(_anchor, index);
                int high = Math.Max(_anchor, index);
                _selected.Clear();
                foreach (int drawn in _hostButtonIndex)
                    if (drawn >= low && drawn <= high)
                        _selected.Add(drawn);
            }
            else
            {
                _selected.Clear();
                _selected.Add(index);
                _anchor = index;
            }

            SelectionApplied();
        }

        /// <summary>Shows the outline on each selected button and tells the consumer.</summary>
        private void SelectionApplied()
        {
            for (int i = 0; i < _selectionMarks.Count; i++)
                _selectionMarks[i].Visibility = _selected.Contains(_hostButtonIndex[i])
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        private static bool IsInsideScrollBar(DependencyObject? element)
        {
            for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
                if (current is ScrollBar) return true;
            return false;
        }
    }
}
