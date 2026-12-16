using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Piano-roll lane for the annotation channel (<see cref="ChannelKind.Annotation"/>). Displays the
    /// channel's <see cref="ChronLine"/> tag events along the shared timeline. First content: the
    /// responsorial-section tags (<see cref="ZyResponsorialSection"/>) — per ruling D14 each tag is
    /// a sky-blue DIAMOND at its chronon position (meta marks are sky blue by mapping A) with the
    /// choir's name beside it ("choir", "soloist choir", "first choir", "second choir"; end tags
    /// append " end"). No extent bands or color-coding — the name carries the information.
    /// A generated piece's cadences stand on the lane's lower edge as small outlined boxes
    /// (AnnotationChannelLane.Cadences.cs); these are read from the notes, not from tags.
    ///
    /// <para>Code-only control on <see cref="TimelineChannelBase"/> (the documented base for non-XAML
    /// lanes); layout mirrors the house lane frame — black plot area above, 16px footer band with an
    /// open/close toggle and the lane title below, counter-scrolled via
    /// <see cref="HorizontalHeaderOffset"/> like the other lanes.</para>
    /// </summary>
    public partial class AnnotationChannelLane : TimelineChannelBase
    {
        public override string ChannelTypeName => "Annotation";

        #region Dependency properties

        public static readonly DependencyProperty HeaderTextProperty = DependencyProperty.Register(
            nameof(HeaderText), typeof(string), typeof(AnnotationChannelLane),
            new PropertyMetadata("Annotation"));

        public string HeaderText
        {
            get => (string)GetValue(HeaderTextProperty);
            set => SetValue(HeaderTextProperty, value);
        }

        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
            nameof(IsOpen), typeof(bool), typeof(AnnotationChannelLane),
            new PropertyMetadata(true, OnIsOpenChanged));

        public bool IsOpen
        {
            get => (bool)GetValue(IsOpenProperty);
            set => SetValue(IsOpenProperty, value);
        }

        private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is AnnotationChannelLane lane)
            {
                if ((bool)e.NewValue)
                {
                    // Restore content first, then roll the row up from 0 to its height.
                    lane._contentBorder.Visibility = Visibility.Visible;
                    lane.UpdateLayout();
                    double target = Math.Max(lane._contentBorder.MinHeight, lane._contentBorder.DesiredSize.Height);
                    LaneRoll.Open(lane._contentRow, target);
                }
                else
                {
                    // Roll closed; hide the content only after the roll completes.
                    LaneRoll.Close(lane._contentRow, () =>
                        lane._contentBorder.Visibility = Visibility.Collapsed);
                }
            }
        }

        /// <summary>Counter-scroll offset so the footer band stays stationary while the content scrolls.</summary>
        public static readonly DependencyProperty HorizontalHeaderOffsetProperty = DependencyProperty.Register(
            nameof(HorizontalHeaderOffset), typeof(double), typeof(AnnotationChannelLane),
            new PropertyMetadata(0.0, (d, e) =>
            {
                if (d is AnnotationChannelLane lane)
                    lane._headerTranslate.X = (double)e.NewValue;
            }));

        public double HorizontalHeaderOffset
        {
            get => (double)GetValue(HorizontalHeaderOffsetProperty);
            set => SetValue(HorizontalHeaderOffsetProperty, value);
        }

        private IReadOnlyList<ResponsorialSectionSpan>? _responsorialSectionsOverride;

        /// <summary>
        /// When set, the lane renders these responsorial-section spans directly instead of reading
        /// a composition's annotation channel. Used in ASSET mode, where the responsorial sections
        /// are span data carried by the loaded <c>MelodyAsset</c> (asset bars cannot hold marker
        /// events yet); the lane's Composition is then only the time-domain sizing reference (the
        /// shadow composition). Null = composition mode, read the annotation channel's events.
        /// </summary>
        public IReadOnlyList<ResponsorialSectionSpan>? ResponsorialSectionsOverride
        {
            get => _responsorialSectionsOverride;
            set
            {
                _responsorialSectionsOverride = value;
                RenderContent();
            }
        }

        #endregion

        #region Visual tree

        private readonly Border _contentBorder;
        private readonly RowDefinition _contentRow;
        private readonly Canvas _plotCanvas;
        private readonly TranslateTransform _headerTranslate = new();

        public AnnotationChannelLane()
        {
            _plotCanvas = new Canvas { Background = Brushes.Transparent };

            _contentBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0, 0, 0)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 58)),
                BorderThickness = new Thickness(1),
                MinHeight = 44,
                // Top-anchored so the roll animation clips it from below while the
                // footer bar sweeps over stationary content.
                VerticalAlignment = VerticalAlignment.Top,
                ClipToBounds = true,
                Child = _plotCanvas
            };

            var toggle = new System.Windows.Controls.Primitives.ToggleButton
            {
                Width = 14,
                Height = 14,
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Open/Close"
            };
            toggle.SetResourceReference(StyleProperty, "HeaderOpenCloseToggle");
            toggle.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,
                new System.Windows.Data.Binding(nameof(IsOpen)) { Source = this, Mode = System.Windows.Data.BindingMode.TwoWay });

            var headerLabel = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0xD0, 0xD0, 0xD0)),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            headerLabel.SetBinding(TextBlock.TextProperty,
                new System.Windows.Data.Binding(nameof(HeaderText)) { Source = this });

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(toggle, 0);
            Grid.SetColumn(headerLabel, 1);
            headerGrid.Children.Add(toggle);
            headerGrid.Children.Add(headerLabel);

            var headerBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x2F, 0x2F, 0x2F)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)),
                BorderThickness = new Thickness(0, 1, 0, 1),
                Padding = new Thickness(2, 0, 2, 0),
                Height = 16,
                HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = _headerTranslate,
                Cursor = System.Windows.Input.Cursors.Hand,
                Child = headerGrid
            };
            // The whole header bar toggles open/closed, not only the chevron button
            // (clicks on the button itself never bubble here).
            headerBorder.MouseLeftButtonUp += (_, __) => IsOpen = !IsOpen;

            var rootGrid = new Grid();
            _contentRow = new RowDefinition { Height = new GridLength(1, GridUnitType.Star) };
            rootGrid.RowDefinitions.Add(_contentRow);
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
            Grid.SetRow(_contentBorder, 0);
            Grid.SetRow(headerBorder, 1);
            rootGrid.Children.Add(_contentBorder);
            rootGrid.Children.Add(headerBorder);

            Content = rootGrid;

            SizeChanged += (_, __) => RenderContent();
            Loaded += (_, __) => { HookCursorSource(); HookCadenceNotes(); };
            Unloaded += (_, __) => { UnhookCursorSource(); UnhookCadenceNotes(); };
        }

        #endregion

        #region Composition change tracking

        protected override void OnCompositionChanged(Composition? oldComposition, Composition? newComposition)
        {
            if (oldComposition != null)
                oldComposition.PropertyChanged -= OnCompositionPropertyChanged;
            if (newComposition != null)
                newComposition.PropertyChanged += OnCompositionPropertyChanged;

            base.OnCompositionChanged(oldComposition, newComposition);
            HookCadenceNotes();
        }

        private void OnCompositionPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            // The tag derivation runs inside the deep-structure projection, which signals completion
            // by raising RootSheaf — redraw so freshly derived tags appear without a lane rebuild.
            if (e.PropertyName == nameof(Composition.RootSheaf))
            {
                if (Dispatcher.CheckAccess()) RenderContent();
                else Dispatcher.BeginInvoke(new Action(RenderContent));
            }
        }

        protected override void OnViewportChanged() => RenderContent();
        protected override void OnMeasureLinesChanged() => RenderContent();

        #endregion

        #region Rendering

        private static readonly Color SkyBlue = Color.FromRgb(0x87, 0xCE, 0xEB);

        public override void RenderContent()
        {
            double height = _contentBorder.ActualHeight > 0 ? _contentBorder.ActualHeight : _contentBorder.MinHeight;
            double contentWidth = ComputeContentWidth();

            DrawMeasureLines(_plotCanvas, contentWidth, height); // clears the canvas first

            // The canvas was just cleared — the cursor-value label went with it.
            // DrawTensionTags restores the rendered-tag state when it draws.
            _tensionValueLabel = null;
            _labeledTensionTag = null;
            _renderedTensionTags = Array.Empty<ZyHarmonicTension>();

            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double pxPerChronon = PixelsPerUnit / cpq;

            // Asset mode: responsorial sections handed in as span data — a begin tag at each
            // span's start, an end tag at its end.
            if (_responsorialSectionsOverride is { Count: > 0 })
            {
                foreach (var span in _responsorialSectionsOverride)
                {
                    double sx0 = span.StartChronon * pxPerChronon;
                    double sx1 = (span.StartChronon + span.DurationChronons) * pxPerChronon;
                    DrawTag(span.Group, isEnd: false, sx0, height);
                    DrawTag(span.Group, isEnd: true, sx1, height);
                }
                return;
            }

            var composition = Composition;
            if (composition == null) return;
            DrawCadenceBoxes(pxPerChronon, height);
            var channel = composition.GetAnnotationChannel();
            if (channel == null) return;

            // Composition mode: every stored endpoint is one tag; Open = begin, Close = end.
            var tensionTags = new List<ZyHarmonicTension>();
            foreach (var measure in composition.Measures)
            {
                var bar = measure.GetChannelBar(channel.ChannelIndex);
                if (bar == null) continue;
                foreach (var tag in bar.Events.OfType<ZyResponsorialSection>())
                {
                    DrawTag(tag.Group, isEnd: tag.Boundary == SpanBoundary.Close,
                        tag.AbsoluteStartTime * pxPerChronon, height);
                }
                tensionTags.AddRange(bar.Events.OfType<ZyHarmonicTension>());
                foreach (var dead in bar.Events.OfType<ZySearchDeadEnd>())
                    DrawDeadEndMark(dead, pxPerChronon, height);
            }
            DrawTensionTags(tensionTags, pxPerChronon, height);
        }

        /// <summary>
        /// The harmonic-tension tags (user order 2026-07-27): one thin sky-blue
        /// vertical bar per onset, rising from the lane floor, its height the tag's
        /// tension against the largest tension in the channel; the exact value is
        /// the bar's tooltip. Sky blue because tension tags are META information
        /// (mapping A, ruling D14).
        /// </summary>
        /// <summary>
        /// The point where a counterpoint search died (his ruling of 2026-08-30):
        /// a magenta vertical line the full height of the lane, at the onset the
        /// failing voice could not get past, naming the voice and the engine's
        /// cause in its tooltip. Magenta because nothing else in this lane uses
        /// it, so the failure point cannot be mistaken for a tension bar.
        /// </summary>
        private void DrawDeadEndMark(ZySearchDeadEnd mark, double pxPerChronon, double height)
        {
            var line = new System.Windows.Shapes.Rectangle
            {
                Width = 2,
                Height = height,
                Fill = new SolidColorBrush(Color.FromArgb(0xE0, 0xFF, 0x00, 0xC8)),
                ToolTip = $"Search dead end: {mark.VoiceName}, note {mark.OnsetNumber}, "
                    + $"phrase {mark.PhraseNumber} ({mark.Cause})."
            };
            Canvas.SetLeft(line, mark.AbsoluteStartTime * pxPerChronon - 1);
            Canvas.SetTop(line, 0);
            _plotCanvas.Children.Add(line);
        }

        private void DrawTensionTags(List<ZyHarmonicTension> tags, double pxPerChronon, double height)
        {
            if (tags.Count == 0) return;
            double max = tags.Max(t => t.Tension);
            if (max <= 0) return;

            var brush = new SolidColorBrush(Color.FromArgb(0xB0, SkyBlue.R, SkyBlue.G, SkyBlue.B));
            foreach (var tag in tags)
            {
                double h = Math.Max(1.0, height * (tag.Tension / max));
                var bar = new System.Windows.Shapes.Rectangle
                {
                    Width = 2,
                    Height = h,
                    Fill = brush,
                    ToolTip = $"tension {tag.Tension:F2}"
                };
                Canvas.SetLeft(bar, tag.AbsoluteStartTime * pxPerChronon - 1);
                Canvas.SetTop(bar, height - h);
                _plotCanvas.Children.Add(bar);
                if (_cadencePointerSurfaces.TryGetValue(tag.AbsoluteStartTime, out var surface))
                    surface.ToolTip = bar.ToolTip;   // the surface lies over the bar's foot
            }

            _renderedTensionTags = tags.OrderBy(t => t.AbsoluteStartTime).ToArray();
            _renderedMaxTension = max;
            _renderedPxPerChronon = pxPerChronon;
            _renderedHeight = height;
            UpdateTensionValueLabel();
        }

        #region Cursor-following tension readout

        // The numeric tension value of the onset the piano-roll cursor last passed
        // is drawn beside that onset's bar (user order 2026-07-27). The lane follows
        // the cursor by listening to the piano-roll view model's CursorChronon; the
        // label is rebuilt only when the cursor crosses into the next onset's span.
        private Zylafaun.ViewModels.PianoRollViewModel? _cursorSource;
        private ZyHarmonicTension[] _renderedTensionTags = Array.Empty<ZyHarmonicTension>();
        private double _renderedMaxTension;
        private double _renderedPxPerChronon;
        private double _renderedHeight;
        private TextBlock? _tensionValueLabel;
        private ZyHarmonicTension? _labeledTensionTag;

        private void HookCursorSource()
        {
            if (_cursorSource != null) return;
            DependencyObject? current = this;
            while (current != null)
            {
                if (current is FrameworkElement fe && fe.DataContext is Zylafaun.ViewModels.PianoRollViewModel vm)
                {
                    _cursorSource = vm;
                    break;
                }
                current = VisualTreeHelper.GetParent(current);
            }
            if (_cursorSource != null)
            {
                _cursorSource.PropertyChanged += OnCursorSourceChanged;
                UpdateTensionValueLabel();
            }
        }

        private void UnhookCursorSource()
        {
            if (_cursorSource == null) return;
            _cursorSource.PropertyChanged -= OnCursorSourceChanged;
            _cursorSource = null;
        }

        private void OnCursorSourceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Zylafaun.ViewModels.PianoRollViewModel.CursorChronon))
                UpdateTensionValueLabel();
        }

        /// <summary>
        /// Places the numeric tension value beside the bar of the last onset at or
        /// before the cursor; before the first onset no value shows. Runs on every
        /// cursor move but only touches the visual tree when the current onset
        /// changes, so playback frames stay cheap.
        /// </summary>
        private void UpdateTensionValueLabel()
        {
            if (_renderedTensionTags.Length == 0 || _cursorSource == null)
            {
                RemoveTensionValueLabel();
                return;
            }

            ulong cursor = _cursorSource.CursorChronon;
            ZyHarmonicTension? current = null;
            foreach (var tag in _renderedTensionTags)
            {
                if (tag.AbsoluteStartTime > cursor) break;
                current = tag;
            }

            if (current == null)
            {
                RemoveTensionValueLabel();
                return;
            }
            if (ReferenceEquals(current, _labeledTensionTag) && _tensionValueLabel != null) return;

            RemoveTensionValueLabel();

            var label = new TextBlock
            {
                Text = current.Tension.ToString("F2"),
                Foreground = new SolidColorBrush(SkyBlue),
                FontSize = 10
            };
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            double barHeight = Math.Max(1.0, _renderedHeight * (current.Tension / _renderedMaxTension));
            double barTop = _renderedHeight - barHeight;
            // Beside the bar, and clear of a cadence box where one stands.
            double beside = _cadencePointerSurfaces.ContainsKey(current.AbsoluteStartTime) ? CadenceBoxSize / 2 + 3 : 3;
            Canvas.SetLeft(label, current.AbsoluteStartTime * _renderedPxPerChronon + beside);
            Canvas.SetTop(label, Math.Max(0, Math.Min(barTop, _renderedHeight - label.DesiredSize.Height)));
            _plotCanvas.Children.Add(label);
            _tensionValueLabel = label;
            _labeledTensionTag = current;
        }

        private void RemoveTensionValueLabel()
        {
            if (_tensionValueLabel != null)
                _plotCanvas.Children.Remove(_tensionValueLabel);
            _tensionValueLabel = null;
            _labeledTensionTag = null;
        }

        #endregion

        /// <summary>
        /// One tag mark (ruling D14): a sky-blue diamond at the tag's chronon position with the
        /// choir's name beside it — "first choir" / "second choir" / "choir" / "soloist choir",
        /// with " end" appended on a responsorial section's end tag. A begin tag's name sits to
        /// the RIGHT of its diamond and an end tag's name to the LEFT, so back-to-back
        /// responsorial sections don't collide.
        /// </summary>
        private void DrawTag(PerformingGroup group, bool isEnd, double x, double height)
        {
            var brush = new SolidColorBrush(SkyBlue);
            double midY = height / 2;
            const double r = 5; // half-diagonal of the diamond

            var diamond = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(x, midY - r),
                    new Point(x + r, midY),
                    new Point(x, midY + r),
                    new Point(x - r, midY)
                },
                Fill = brush
            };
            _plotCanvas.Children.Add(diamond);

            string caption = isEnd ? $"{group.DisplayName()} end" : group.DisplayName();
            var text = new TextBlock
            {
                Text = caption,
                Foreground = brush,
                FontSize = 10
            };
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(text, isEnd ? x - r - 3 - text.DesiredSize.Width : x + r + 3);
            Canvas.SetTop(text, midY - text.DesiredSize.Height / 2);
            _plotCanvas.Children.Add(text);
        }

        private double ComputeContentWidth()
        {
            var composition = Composition;
            if (composition == null) return ActualWidth;
            ulong endChronons = composition.Measures.LastOrDefault()?.EndTime ?? 0UL;
            double cpq = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double width = endChronons / cpq * PixelsPerUnit;
            return width > 0 ? width : ActualWidth;
        }

        #endregion
    }
}
