using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zylafaun.Views.Controls
{
    public enum ExtremaPointKind
    {
        Maxima,
        Minima,
        Tween,
        Endpoint
    }

    public readonly record struct ExtremaPoint(double XPercent, int MidiNote, ExtremaPointKind Kind);

    public partial class ExtremaFunctionEditorControl : UserControl
    {
        private const double HandleRadius = 4.0;















































































































































































































































































































































































































































































































































































































































































































































































































































































































































































































































        private const double NoteLaneHeight = 4.0;

        private readonly Polyline _polyline;
        private readonly List<Point> _points = new(); // normalized [0..1]
        private readonly List<Ellipse> _handles = new();
        private readonly List<ExtremaPointKind> _kinds = new();
        // The full, unfiltered point set as last given to SetTypedPoints. The
        // smoothing slider re-derives the displayed subset from this snapshot.
        // Read-only (2026-11-04): each point stands on the lane of the note it was given —
        // a B♭ on the B♭ lane. The editor's B♭ snapping, which moved a B♭ onto the A lane
        // unless a drag had come from B♮, was removed with the editing.
        private List<ExtremaPoint> _sourcePoints = new();
        private int? _ambitusHighMidi;
        private int? _ambitusLowMidi;

        public int? AmbitusHighMidi => _ambitusHighMidi;
        public int? AmbitusLowMidi => _ambitusLowMidi;

        public int FinalMidiNote { get; set; } = 60;

        // The node the pointer is reading (his order 2026-11-04), or -1.
        private int _hotIndex = -1;

        private double _perNoteHeight = 16.0;
        private double _canvasHeight = 0.0;

        public ExtremaFunctionEditorControl()
        {
            InitializeComponent();

            _polyline = new Polyline
            {
                Stroke = new SolidColorBrush(Color.FromRgb(0x7A, 0xFF, 0x00)),
                StrokeThickness = 1.0,
                StrokeDashArray = new DoubleCollection { 2, 2 },
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };
            FunctionCanvas.Children.Add(_polyline);

            Loaded += (_, __) =>
            {
                ApplyFallbackRangeIfUnset();
                if (_points.Count == 0) ResetDefaultShape();
                UpdateLayoutMetrics();
                DrawNoteLanes();
                UpdatePolylineGeometry();
                UpdateHandles();
                UpdateNoteDisplay();
                UpdateModeLabel();
                EnsureFinalAnchors();
            };

        }

        #region Dependency Properties
        public static readonly DependencyProperty TopMidiNoteProperty = DependencyProperty.Register(
            nameof(TopMidiNote), typeof(int), typeof(ExtremaFunctionEditorControl),
            new PropertyMetadata(127, OnNoteRangeChanged));
        public int TopMidiNote
        {
            get => (int)GetValue(TopMidiNoteProperty);
            set => SetValue(TopMidiNoteProperty, value);
        }

        public static readonly DependencyProperty BottomMidiNoteProperty = DependencyProperty.Register(
            nameof(BottomMidiNote), typeof(int), typeof(ExtremaFunctionEditorControl),
            new PropertyMetadata(0, OnNoteRangeChanged));
        public int BottomMidiNote
        {
            get => (int)GetValue(BottomMidiNoteProperty);
            set => SetValue(BottomMidiNoteProperty, value);
        }

        public static readonly DependencyProperty NoteDisplayTextProperty = DependencyProperty.Register(
            nameof(NoteDisplayText), typeof(string), typeof(ExtremaFunctionEditorControl),
            new PropertyMetadata(string.Empty, OnNoteDisplayChanged));
        public string NoteDisplayText
        {
            get => (string)GetValue(NoteDisplayTextProperty);
            set => SetValue(NoteDisplayTextProperty, value);
        }

        private static void OnNoteRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ExtremaFunctionEditorControl c)
            {
                c.UpdateLayoutMetrics();
                c.DrawNoteLanes();
                c.EnsureFinalAnchors();
                c.UpdateHandles();
                c.UpdateNoteDisplay();
            }
        }

        private static void OnNoteDisplayChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ExtremaFunctionEditorControl c)
            {
                c.SetNoteDisplayContent(e.NewValue as string ?? string.Empty);
            }
        }
        #endregion

        #region Events
        public event EventHandler? PointsChanged;
        #endregion

        #region Mode metadata
        public int ModeNumber { get; set; } = 1;
        public string ModeName { get; set; } = string.Empty;
        public bool IsAuthenticMode { get; set; } = true;

        private static readonly string[] Roman =
        {
            "I", "II", "III", "IV", "V", "VI", "VII", "VIII"
        };

        private void UpdateModeLabel()
        {
            if (ModeLabelName == null || ModeLabelNumber == null || ModeLabelKind == null) return;
            string numeral = (ModeNumber >= 1 && ModeNumber <= Roman.Length) ? Roman[ModeNumber - 1] : ModeNumber.ToString();

            ModeLabelName.Text = string.IsNullOrWhiteSpace(ModeName) ? "Mode" : StripParenthetical(ModeName);
            ModeLabelNumber.Text = numeral;

            string kind = IsAuthenticMode ? "authentic" : "plagal";
            ModeLabelKind.Text = string.IsNullOrWhiteSpace(kind) ? string.Empty : kind;
        }

        private static string StripParenthetical(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            int idx = text.IndexOf('(');
            if (idx >= 0)
            {
                return text.Substring(0, idx).Trim();
            }
            return text.Trim();
        }
        #endregion

        #region Layout helpers
        private (int top, int bottom) GetOrderedRange()
        {
            int top = TopMidiNote;
            int bottom = BottomMidiNote;
            if (bottom > top) (top, bottom) = (bottom, top);
            return (top, bottom);
        }

        private void ApplyFallbackRangeIfUnset()
        {
            // When no mode context has been applied yet, the default full MIDI range
            // can place endpoints outside the visible editor viewport. Use a local
            // fallback range around the final so extrema points are visible.
            if (_ambitusHighMidi.HasValue || _ambitusLowMidi.HasValue)
                return;

            if (TopMidiNote != 127 || BottomMidiNote != 0)
                return;

            const int fallbackNotesAboveFinal = 10;
            const int fallbackNotesBelowFinal = 10;
            TopMidiNote = Math.Clamp(FinalMidiNote + fallbackNotesAboveFinal, 0, 127);
            BottomMidiNote = Math.Clamp(FinalMidiNote - fallbackNotesBelowFinal, 0, 127);
        }

        private int NoteCount
        {
            get
            {
                var (top, bottom) = GetOrderedRange();
                return Math.Max(1, top - bottom + 1);
            }
        }

        private void FunctionCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateLayoutMetrics();
            DrawNoteLanes();
            UpdatePolylineGeometry();
            UpdateHandles();
            DrawSections();
            DrawBarScale();
        }

        private void UpdateLayoutMetrics()
        {
            var noteCount = NoteCount;
            _perNoteHeight = NoteLaneHeight;
            _canvasHeight = _perNoteHeight * noteCount;
            FunctionCanvas.Height = _canvasHeight;
            NoteCanvas.Height = _canvasHeight;
            NoteCanvas.Width = FunctionCanvas.ActualWidth;
            SectionCanvas.Height = _canvasHeight;
        }

        private void DrawNoteLanes()
        {
            NoteCanvas.Children.Clear();
            int noteCount = NoteCount;
            double width = Math.Max(1.0, FunctionCanvas.ActualWidth);
            var (top, _) = GetOrderedRange();

            for (int i = 0; i < noteCount; i++)
            {
                double y = i * _perNoteHeight;
                int laneMidi = top - i;
                int pc = (laneMidi % 12 + 12) % 12;
                bool isNatural = IsNaturalPitchClass(pc);
                bool isFinalLane = IsFinalLane(i);
                bool isAmbitusBoundaryLane = (_ambitusHighMidi.HasValue && laneMidi == _ambitusHighMidi.Value)
                    || (_ambitusLowMidi.HasValue && laneMidi == _ambitusLowMidi.Value);

                Color fill = isNatural
                    ? Color.FromRgb(0x3A, 0x3A, 0x3A)
                    : Color.FromRgb(0x0F, 0x0F, 0x0F);

                if (isFinalLane)
                {
                    fill = Color.FromRgb(0x65, 0x65, 0x65);
                }

                if (isAmbitusBoundaryLane)
                {
                    fill = Color.FromRgb(0x57, 0x57, 0x57);
                }

                var rect = new Rectangle
                {
                    Width = width,
                    Height = _perNoteHeight,
                    Fill = new SolidColorBrush(fill),
                    Stroke = isAmbitusBoundaryLane ? new SolidColorBrush(Color.FromRgb(0x57, 0x57, 0x57)) : null,
                    StrokeThickness = isAmbitusBoundaryLane ? 1.0 : 0
                };
                Canvas.SetTop(rect, y);
                NoteCanvas.Children.Add(rect);
            }
            DrawKeyboard();
        }

        private void EnsureFinalAnchors()
        {
            int final = ClampMidiNote(FinalMidiNote);
            double y = MidiNoteToYNorm(final);

            if (_points.Count < 2)
            {
                _points.Clear();
                _kinds.Clear();
                _points.Add(new Point(0, y));
                _points.Add(new Point(1, y));
                _kinds.Add(ExtremaPointKind.Endpoint);
                _kinds.Add(ExtremaPointKind.Endpoint);
            }
            else
            {
                _points[0] = new Point(0, y);
                _points[^1] = new Point(1, y);

                if (_kinds.Count == 0)
                {
                    _kinds.Add(ExtremaPointKind.Endpoint);
                    _kinds.Add(ExtremaPointKind.Endpoint);
                }
                else
                {
                    _kinds[0] = ExtremaPointKind.Endpoint;
                    if (_kinds.Count < _points.Count)
                    {
                        while (_kinds.Count < _points.Count)
                        {
                            _kinds.Add(ExtremaPointKind.Maxima);
                        }
                    }
                    _kinds[^1] = ExtremaPointKind.Endpoint;
                }
            }


            UpdatePolylineGeometry();
            UpdateHandles();
            UpdateNoteDisplay();
        }

        private bool IsFinalLane(int laneIndex)
        {
            var (top, bottom) = GetOrderedRange();
            int laneMidi = top - laneIndex;
            return laneMidi == ClampMidiNote(FinalMidiNote);
        }
        #endregion

        #region API
        public IReadOnlyList<(double XPercent, int MidiNote)> GetPoints()
        {
            return _points.Select(p => (XPercent: Math.Clamp(p.X, 0, 1), MidiNote: RawMidiFromYNorm(p.Y))).ToList();
        }

        public IReadOnlyList<ExtremaPoint> GetTypedPoints()
        {
            var list = new List<ExtremaPoint>(_points.Count);
            for (int i = 0; i < _points.Count; i++)
            {
                var p = _points[i];
                var kind = i < _kinds.Count ? _kinds[i] : ExtremaPointKind.Maxima;
                list.Add(new ExtremaPoint(Math.Clamp(p.X, 0, 1), RawMidiFromYNorm(p.Y), kind));
            }
            return list;
        }

        public void SetPoints(IEnumerable<(double XPercent, int MidiNote)> points)
        {
            if (points == null) return;
            SetTypedPoints(points.Select(p => new ExtremaPoint(p.XPercent, p.MidiNote, ExtremaPointKind.Maxima)));
        }

        public void SetTypedPoints(IEnumerable<ExtremaPoint> points)
        {
            if (points == null) return;
            _sourcePoints = points.OrderBy(p => p.XPercent).ToList();
            ApplySourcePoints();
        }

        /// <summary>
        /// Rebuilds the displayed point set from the last full set given to
        /// <see cref="SetTypedPoints"/>, filtered by the smoothing slider so only
        /// the most important extrema show.
        /// </summary>
        private void ApplySourcePoints()
        {
            var shown = FilterBySmoothing(_sourcePoints, SmoothingSlider?.Value ?? 0);

            var ordered = shown
                .Select(p => (x: Math.Clamp(p.XPercent, 0, 1), n: ClampMidiNote(p.MidiNote), k: p.Kind))
                .OrderBy(p => p.x)
                .ToList();

            _points.Clear();
            _kinds.Clear();
            if (ordered.Count == 0)
            {
                ResetDefaultShape();
            }
            else
            {
                foreach (var p in ordered)
                {
                    _points.Add(new Point(p.x, MidiNoteToYNorm(p.n)));
                    _kinds.Add(p.k);
                }

                // Force endpoints to special endpoint kind
                if (_kinds.Count > 0) _kinds[0] = ExtremaPointKind.Endpoint;
                if (_kinds.Count > 1) _kinds[^1] = ExtremaPointKind.Endpoint;
            }


            UpdatePolylineGeometry();
            UpdateHandles();
            UpdateNoteDisplay();
            PointsChanged?.Invoke(this, EventArgs.Empty);
        }

        // ── Smoothing ────────────────────────────────────────────────────────
        // Shows only the most important extrema. The filter keeps a point when it
        // stands out vertically (in semitones) from the straight line joining the
        // nearest kept points on either side, by at least the slider's threshold —
        // a vertical-deviation line simplification. 0 keeps every point.

        private void SmoothingSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_sourcePoints.Count > 0) ApplySourcePoints();
        }

        private static List<ExtremaPoint> FilterBySmoothing(List<ExtremaPoint> source, double thresholdSemitones)
        {
            if (thresholdSemitones <= 0 || source.Count <= 2)
                return source;

            var keep = new bool[source.Count];
            keep[0] = true;
            keep[source.Count - 1] = true;

            void Simplify(int lo, int hi)
            {
                if (hi <= lo + 1) return;
                var a = source[lo];
                var b = source[hi];
                double maxDev = -1.0;
                int maxIdx = -1;
                for (int i = lo + 1; i < hi; i++)
                {
                    double span = b.XPercent - a.XPercent;
                    double t = span < 1e-9 ? 0.0 : (source[i].XPercent - a.XPercent) / span;
                    double interpolated = a.MidiNote + t * (b.MidiNote - a.MidiNote);
                    double dev = Math.Abs(source[i].MidiNote - interpolated);
                    if (dev > maxDev)
                    {
                        maxDev = dev;
                        maxIdx = i;
                    }
                }
                if (maxIdx >= 0 && maxDev > thresholdSemitones)
                {
                    keep[maxIdx] = true;
                    Simplify(lo, maxIdx);
                    Simplify(maxIdx, hi);
                }
            }

            Simplify(0, source.Count - 1);
            return source.Where((_, i) => keep[i]).ToList();
        }

        public void ApplyModeContext(int modeNumber, string modeName, bool isAuthentic, int finalMidi, int topMidi, int bottomMidi, int ambitusHighMidi, int ambitusLowMidi)
        {
            ModeNumber = modeNumber;
            ModeName = modeName ?? string.Empty;
            IsAuthenticMode = isAuthentic;
            FinalMidiNote = finalMidi;
            TopMidiNote = topMidi;
            BottomMidiNote = bottomMidi;
            _ambitusHighMidi = Math.Clamp(ambitusHighMidi, 0, 127);
            _ambitusLowMidi = Math.Clamp(ambitusLowMidi, 0, 127);

            UpdateModeLabel();
            UpdateLayoutMetrics();
            DrawNoteLanes();
            EnsureFinalAnchors();
            UpdatePolylineGeometry();
            UpdateHandles();
            UpdateNoteDisplay();
        }

        public void ResetAnchorsToFinal()
        {
            EnsureFinalAnchors();
        }
        #endregion

        #region Interaction
        // READ-ONLY (his word, 2026-11-04): the map is a display of the generated chant. No
        // click, drag or menu changes it; the pointer only reads it. When the pointer comes
        // within HoverReachPixels (horizontally) of a node, a vertical line is drawn through
        // the node from the top lane to the bottom lane and the header's centre shows the
        // node's note name, highlighted — the name only, no percentage (his correction).
        // Anywhere else the centre is blank. The two end anchors (drawn on the final at 0%
        // and 100%, not turning points of the melody) are not read.

        /// <summary>How near, in pixels across, the pointer must come to a node to read it.</summary>
        internal const double HoverReachPixels = 6.0;

        private void FunctionCanvas_MouseMove(object sender, MouseEventArgs e)
            => ReadAt(e.GetPosition(FunctionCanvas).X);

        private void FunctionCanvas_MouseLeave(object sender, MouseEventArgs e) => ReadAt(null);

        /// <summary>
        /// Reads the map at <paramref name="xCanvas"/> pixels across the lanes (null = the
        /// pointer has left them): the node within reach is read, or none. Internal so the
        /// tests can drive it without a pointer.
        /// </summary>
        internal void ReadAt(double? xCanvas)
        {
            int hot = xCanvas is double x ? NearestNodeAcross(x) : -1;
            if (hot == _hotIndex) return;
            _hotIndex = hot;
            UpdateHandles();
            UpdateNoteDisplay();
        }

        /// <summary>The text the header's centre shows now (empty when no node is read).</summary>
        internal string ReadoutText => NoteDisplay == null ? string.Empty
            : string.Concat(NoteDisplay.Inlines.OfType<Run>().Select(r => r.Text));

        /// <summary>True while the vertical read line is drawn.</summary>
        internal bool IsReadLineShown => _readLine?.Visibility == Visibility.Visible;

        /// <summary>
        /// The node (not an end anchor) whose horizontal place is nearest
        /// <paramref name="xCanvas"/> and within <see cref="HoverReachPixels"/> of it, or -1.
        /// </summary>
        internal int NearestNodeAcross(double xCanvas)
        {
            int best = -1;
            double bestDistance = HoverReachPixels;
            for (int i = 1; i < _points.Count - 1; i++)
            {
                double d = Math.Abs(ToCanvas(_points[i]).X - xCanvas);
                if (d <= bestDistance)
                {
                    best = i;
                    bestDistance = d;
                }
            }
            return best;
        }
        #endregion

        #region Mapping
        private int ClampMidiNote(int midi)
        {
            var (top, bottom) = GetOrderedRange();
            return Math.Clamp(midi, bottom, top);
        }

        private static bool IsNaturalPitchClass(int pitchClass)
        {
            return pitchClass is 0 or 2 or 4 or 5 or 7 or 9 or 11;
        }

        private int RawMidiFromYNorm(double yNorm)
        {
            var (top, bottom) = GetOrderedRange();
            if (top == bottom) return top;

            double canvasHeight = Math.Max(_canvasHeight, _perNoteHeight * NoteCount);
            yNorm = Math.Clamp(yNorm, 0, 1);
            double yPx = Math.Clamp(yNorm * canvasHeight, 0, canvasHeight);

            double laneIndexFloat = (yPx / _perNoteHeight) - 0.5;
            int laneIndex = (int)Math.Round(laneIndexFloat);
            laneIndex = Math.Clamp(laneIndex, 0, NoteCount - 1);

            int midi = top - laneIndex;
            return Math.Clamp(midi, bottom, top);
        }

        private double MidiNoteToYNorm(int midiNote)
        {
            var (top, bottom) = GetOrderedRange();
            midiNote = Math.Clamp(midiNote, bottom, top);

            int laneIndex = top - midiNote;
            laneIndex = Math.Clamp(laneIndex, 0, NoteCount - 1);

            double canvasHeight = Math.Max(_canvasHeight, _perNoteHeight * NoteCount);
            double centerPx = (laneIndex + 0.5) * _perNoteHeight;
            return centerPx / canvasHeight;
        }

        // A note's name with its octave. (It was natural names only and read a B♭ as "C".)
        internal static string MidiToNoteName(int midi)
        {
            midi = Math.Clamp(midi, 0, 127);
            int pc = (midi % 12 + 12) % 12;
            int octave = (midi / 12) - 1;

            return pc switch
            {
                0 => $"C{octave}",
                1 => $"C♯{octave}",
                2 => $"D{octave}",
                3 => $"E♭{octave}",
                4 => $"E{octave}",
                5 => $"F{octave}",
                6 => $"F♯{octave}",
                7 => $"G{octave}",
                8 => $"G♯{octave}",
                9 => $"A{octave}",
                10 => $"B♭{octave}",
                _ => $"B{octave}"
            };
        }

        /// <summary>The readout's highlight: the house on-state text colour (LightTeal).</summary>
        private static readonly Brush ReadoutHighlight = Frozen(new SolidColorBrush(Color.FromRgb(0x5E, 0xFC, 0xFF)));

        private static Brush Frozen(SolidColorBrush b) { b.Freeze(); return b; }

        /// <summary>
        /// The header's centre readout: a node's note name, highlighted, and nothing else —
        /// no percentage (his correction 2026-11-04: "the exact number is just a
        /// distraction here"). An empty name clears it.
        /// </summary>
        private void SetNoteDisplayContent(string noteName)
        {
            if (NoteDisplay == null) return;

            NoteDisplay.Inlines.Clear();

            if (string.IsNullOrWhiteSpace(noteName))
            {
                NoteDisplay.Text = string.Empty;
                return;
            }

            // Split trailing digits as octave
            int octaveStart = noteName.Length;
            for (int i = noteName.Length - 1; i >= 0; i--)
            {
                if (char.IsDigit(noteName[i]))
                {
                    octaveStart = i;
                }
                else
                {
                    break;
                }
            }

            string namePart = noteName;
            string octavePart = string.Empty;
            if (octaveStart < noteName.Length)
            {
                namePart = noteName.Substring(0, octaveStart);
                octavePart = noteName.Substring(octaveStart);
            }

            NoteDisplay.Inlines.Add(new Run(namePart) { FontWeight = FontWeights.Normal, Foreground = ReadoutHighlight });
            if (!string.IsNullOrEmpty(octavePart))
            {
                NoteDisplay.Inlines.Add(new Run(octavePart) { FontSize = 10, FontWeight = FontWeights.Normal, Foreground = ReadoutHighlight });
            }
        }
        #endregion

        #region Rendering helpers
        private void ResetDefaultShape()
        {
            var (top, bottom) = GetOrderedRange();
            int mid = ClampMidiNote(FinalMidiNote);
            _points.Clear();
            _kinds.Clear();
            _points.Add(new Point(0, MidiNoteToYNorm(mid)));
            _points.Add(new Point(1, MidiNoteToYNorm(mid)));
            _kinds.Add(ExtremaPointKind.Tween);
            _kinds.Add(ExtremaPointKind.Tween);
            UpdatePolylineGeometry();
        }

        private Point ToCanvas(Point norm)
        {
            var w = Math.Max(1.0, FunctionCanvas.ActualWidth);
            return new Point(norm.X * w, norm.Y * Math.Max(1.0, _canvasHeight));
        }

        // The nodes: a dot per point, drawn over the dashed line and the read line.
        private void UpdateHandles()
        {
            for (int i = _handles.Count; i < _points.Count; i++)
            {
                var dot = new Ellipse
                {
                    Width = HandleRadius * 2,
                    Height = HandleRadius * 2,
                    Fill = Brushes.White,
                    Stroke = Brushes.Black,
                    StrokeThickness = 1,
                    IsHitTestVisible = false
                };
                _handles.Add(dot);
                FunctionCanvas.Children.Add(dot);
            }

            while (_handles.Count > _points.Count)
            {
                var last = _handles[^1];
                FunctionCanvas.Children.Remove(last);
                _handles.RemoveAt(_handles.Count - 1);
            }

            UpdatePolylineGeometry();
            for (int i = 0; i < _points.Count; i++)
            {
                var p = ToCanvas(_points[i]);
                Canvas.SetLeft(_handles[i], p.X - HandleRadius);
                Canvas.SetTop(_handles[i], p.Y - HandleRadius);

                _handles[i].Fill = GetHandleFill(i);
                var kind = i < _kinds.Count ? _kinds[i] : ExtremaPointKind.Maxima;
                if (i == _hotIndex)
                {
                    _handles[i].Stroke = ReadLineBrush;
                    _handles[i].StrokeThickness = 2;
                }
                else
                {
                    _handles[i].Stroke = kind == ExtremaPointKind.Tween ? Brushes.White : Brushes.Black;
                    _handles[i].StrokeThickness = 1;
                }
            }
            UpdateReadLine();
        }

        private Brush GetHandleFill(int index)
        {
            var kind = index < _kinds.Count ? _kinds[index] : ExtremaPointKind.Maxima;
            if (index == 0 || index == _points.Count - 1)
            {
                return new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC));
            }
            return kind switch
            {
                // White (his order 2026-11-04; they were bright red).
                ExtremaPointKind.Maxima => Brushes.White,
                ExtremaPointKind.Minima => new SolidColorBrush(Color.FromRgb(0x02, 0xD1, 0xD4)),
                ExtremaPointKind.Tween => Brushes.Transparent,
                _ => Brushes.White
            };
        }

        /// <summary>The read line's colour: the house highlight (ZySplitBorderHighlight).</summary>
        private static readonly Brush ReadLineBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x02, 0xD1, 0xD4)));

        // The vertical line through the node the pointer is reading, from the top lane to
        // the bottom lane. Created once, under the nodes; hidden while no node is read.
        private Line? _readLine;

        private void UpdateReadLine()
        {
            if (_readLine == null)
            {
                _readLine = new Line
                {
                    Stroke = ReadLineBrush,
                    StrokeThickness = 1,
                    SnapsToDevicePixels = true,
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed,
                };
                RenderOptions.SetEdgeMode(_readLine, EdgeMode.Aliased);
                // Just above the dashed line, below every node.
                FunctionCanvas.Children.Insert(Math.Min(1, FunctionCanvas.Children.Count), _readLine);
            }
            if (_hotIndex < 0 || _hotIndex >= _points.Count)
            {
                _readLine.Visibility = Visibility.Collapsed;
                return;
            }
            double x = Math.Round(ToCanvas(_points[_hotIndex]).X) + 0.5;
            _readLine.X1 = x;
            _readLine.X2 = x;
            _readLine.Y1 = 0;
            _readLine.Y2 = Math.Max(1.0, _canvasHeight);
            _readLine.Visibility = Visibility.Visible;
        }

        private void UpdatePolylineGeometry()
        {
            _polyline.Points.Clear();
            foreach (var norm in _points)
            {
                _polyline.Points.Add(ToCanvas(norm));
            }
        }

        /// <summary>The header's centre: the read node's note name, or blank.</summary>
        private void UpdateNoteDisplay()
        {
            if (NoteDisplay == null) return;

            if (_hotIndex > 0 && _hotIndex < _points.Count - 1)
            {
                SetNoteDisplayContent(MidiToNoteName(RawMidiFromYNorm(_points[_hotIndex].Y)));
                return;
            }

            SetNoteDisplayContent(string.Empty);
        }
        #endregion

        #region Keyboard
        /// <summary>
        /// The piano keyboard at the left of the lanes: 60% as wide as the piano roll's
        /// (54 pixels there), one key per lane, black keys dark and white keys light as
        /// there. Standing text, none; the keys carry no names, as there (D421).
        /// </summary>
        internal const double KeyboardWidth = 32.0;

        private void DrawKeyboard()
        {
            if (KeyboardCanvas == null) return;
            KeyboardCanvas.Children.Clear();
            KeyboardCanvas.Height = _canvasHeight;
            var (top, _) = GetOrderedRange();
            var white = Frozen(new SolidColorBrush(Color.FromRgb(230, 230, 230)));
            var black = Frozen(new SolidColorBrush(Color.FromRgb(22, 22, 22)));
            for (int i = 0; i < NoteCount; i++)
            {
                int midi = top - i;
                int pc = (midi % 12 + 12) % 12;
                var key = new Rectangle
                {
                    Width = KeyboardWidth,
                    Height = _perNoteHeight,
                    Fill = IsNaturalPitchClass(pc) ? white : black,
                    Stroke = Brushes.Black,
                    StrokeThickness = 0.5,
                    Tag = midi,
                };
                Canvas.SetTop(key, i * _perNoteHeight);
                KeyboardCanvas.Children.Add(key);
            }
        }
        #endregion

        #region Bars, units and phrases
        // His answer 2026-11-08: "a measure number every fifth bar plus a black vertical line
        // at every chant unit and a lighter line at the end of every phrase." The map's width
        // is the piece's time, from its first note to the end of its last.
        private double _pieceBars;                       // the piece's length in bars
        private IReadOnlyList<double> _unitStarts = Array.Empty<double>();   // each 0..1
        private IReadOnlyList<double> _phraseEnds = Array.Empty<double>();   // each 0..1

        internal static readonly Color UnitLineColor = Colors.Black;
        internal static readonly Color PhraseLineColor = Color.FromRgb(0x9A, 0x9A, 0x9A);
        internal const double UnitLineThickness = 2.0;
        internal const double PhraseLineThickness = 1.0;
        internal const int BarNumberEvery = 5;

        /// <summary>
        /// The piece's time along the map: <paramref name="totalChronons"/> from the first note
        /// to the end of the last, <paramref name="barChronons"/> to a bar (bar 1 begins at 0),
        /// the chronon where each chant unit begins and where each phrase's last note ends.
        /// Draws the bar scale under the lanes and the unit and phrase lines across them.
        /// </summary>
        public void SetPieceTimeline(ulong totalChronons, ulong barChronons,
            IEnumerable<ulong> unitStarts, IEnumerable<ulong> phraseEnds)
        {
            if (totalChronons == 0 || barChronons == 0)
            {
                _pieceBars = 0;
                _unitStarts = Array.Empty<double>();
                _phraseEnds = Array.Empty<double>();
            }
            else
            {
                double total = totalChronons;
                _pieceBars = total / barChronons;
                _unitStarts = unitStarts.Select(c => c / total).Where(x => x >= 0 && x <= 1).ToList();
                _phraseEnds = phraseEnds.Select(c => c / total).Where(x => x > 0 && x < 1).ToList();
            }
            DrawSections();
            DrawBarScale();
        }

        /// <summary>The bars, unit starts and phrase ends the map shows — for the tests.</summary>
        internal (double Bars, IReadOnlyList<double> UnitStarts, IReadOnlyList<double> PhraseEnds) PieceTimeline
            => (_pieceBars, _unitStarts, _phraseEnds);

        private void DrawSections()
        {
            if (SectionCanvas == null) return;
            SectionCanvas.Children.Clear();
            SectionCanvas.Height = _canvasHeight;
            double width = FunctionCanvas.ActualWidth;
            if (width <= 0) return;
            var phraseBrush = Frozen(new SolidColorBrush(PhraseLineColor));
            var unitBrush = Frozen(new SolidColorBrush(UnitLineColor));
            foreach (double x in _phraseEnds)
                SectionCanvas.Children.Add(VerticalLine(x * width, _canvasHeight, phraseBrush, PhraseLineThickness, "phrase"));
            // A unit line drawn after the phrase lines, so where the two meet the unit's shows.
            foreach (double x in _unitStarts)
                SectionCanvas.Children.Add(VerticalLine(Math.Clamp(x * width, UnitLineThickness / 2, width - UnitLineThickness / 2),
                    _canvasHeight, unitBrush, UnitLineThickness, "unit"));
        }

        private static Line VerticalLine(double x, double height, Brush brush, double thickness, string tag) => new()
        {
            X1 = x, X2 = x, Y1 = 0, Y2 = height,
            Stroke = brush,
            StrokeThickness = thickness,
            SnapsToDevicePixels = true,
            IsHitTestVisible = false,
            Tag = tag,
        };

        private void DrawBarScale()
        {
            if (BarScaleCanvas == null) return;
            BarScaleCanvas.Children.Clear();
            double width = FunctionCanvas.ActualWidth;
            if (width <= 0 || _pieceBars <= 0) return;
            var tickBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)));
            var textBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD4)));
            double perBar = width / _pieceBars;
            for (int bar = 1; bar - 1 <= _pieceBars + 1e-9; bar++)
            {
                double x = (bar - 1) * perBar;
                bool numbered = bar % BarNumberEvery == 0;
                BarScaleCanvas.Children.Add(new Line
                {
                    X1 = x, X2 = x, Y1 = 0, Y2 = numbered ? 5 : 3,
                    Stroke = tickBrush,
                    StrokeThickness = 1,
                    SnapsToDevicePixels = true,
                    Tag = bar,
                });
                // The number stands under the bar line where its bar begins; one that would
                // run off the right end is left out.
                if (numbered && x < width - 8)
                {
                    var label = new TextBlock
                    {
                        Text = bar.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        Foreground = textBrush,
                        FontSize = 10,
                        Tag = bar,
                    };
                    label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Canvas.SetLeft(label, Math.Max(0, x - label.DesiredSize.Width / 2));
                    Canvas.SetTop(label, 4);
                    BarScaleCanvas.Children.Add(label);
                }
            }
        }

        /// <summary>The measure numbers the scale shows — for the tests.</summary>
        internal IReadOnlyList<int> BarNumbersShown => BarScaleCanvas?.Children.OfType<TextBlock>()
            .Select(t => (int)t.Tag).ToList() ?? new List<int>();
        #endregion
    }
}
