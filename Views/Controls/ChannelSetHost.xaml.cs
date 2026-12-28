using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Curves;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Pure width arithmetic for <see cref="ChannelSetHost"/>, kept in a plain
    /// static class so the chronon-vs-PPQ regression test can pin it without
    /// initializing any WPF type.
    /// </summary>
    internal static class ChannelSetWidthMath
    {
        /// <summary>
        /// Content width for the composition branch. Measure EndTime is in
        /// CHRONONS, so scale by pixels-per-CHRONON (pixelsPerQuarter /
        /// CHRONONS_PER_QUARTER_NOTE), matching the note lane (NoteChannelLane).
        /// Dividing by the MIDI ticks-per-quarter (480) here once made MinWidth
        /// ~1e9x too large — a ~24-trillion-pixel width that wedged the WPF
        /// renderer whenever a child lane took focus (the focus rectangle's
        /// bounds computation never returned).
        /// </summary>
        internal static double CompositionMinWidth(ulong measuresEndChronons, double pixelsPerUnit)
        {
            double endChronons = measuresEndChronons > (ulong)long.MaxValue ? long.MaxValue : (long)measuresEndChronons;
            double pixelsPerQuarter = Math.Max(0.0001, pixelsPerUnit);
            double pxPerChronon = pixelsPerQuarter / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            return endChronons * pxPerChronon + 1.0;
        }
    }

    public partial class ChannelSetHost : UserControl
    {
        // Ensure function lanes inherit a reasonable starting VerticalScale
        private const double DefaultFunctionLaneVScale = 1.0;
        private const double MinFunctionLaneVScale = 0.25;
        private const double MaxFunctionLaneVScale = 5.0;
        private readonly Dictionary<int, List<FunctionChannelLane>> _functionLanesByChannel = new();
        private readonly Dictionary<int, double> _functionLaneVerticalScale = new();
        private Composition? _compositionSubscription;
        private Composition? _shadowSubscription;

        // Expose whether a NoteChannelLane is present in the current build
        public static readonly DependencyProperty HasNoteLaneProperty = DependencyProperty.Register(
        nameof(HasNoteLane), typeof(bool), typeof(ChannelSetHost), new PropertyMetadata(false));
        public bool HasNoteLane
        {
            get => (bool)GetValue(HasNoteLaneProperty);
            private set => SetValue(HasNoteLaneProperty, value);
        }

        // Raised whenever lanes are rebuilt
        public event EventHandler? LanesRebuilt;

        public ChannelSetHost()
        {
            InitializeComponent();
            Loaded += (_, __) =>
            {
                Rebuild();
                HookParentScrollViewer();
            };
        }

        // External resolver: map deep channelId -> tree-owned function curve (preferred source)
        // Return a ContinuousCurveAbstraction or any IPiecewiseMeteredCurve instance owned by the sheaf/tree.
        public Func<int, IPiecewiseMeteredCurve?>? FunctionCurveResolver { get; set; }

        /// <summary>
        /// Shadow Composition created for asset/workspace mode tempo lane.
        /// Null when not in asset mode. Accessible by playback code for curve evaluation.
        /// </summary>
        public Composition? ShadowComposition { get; private set; }

        /// <summary>
        /// The active tempo curve from the shadow composition (asset mode).
        /// Null when not in asset mode or no tempo curve exists.
        /// </summary>
        public IPiecewiseMeteredCurve? ActiveTempoCurve { get; private set; }

        // Persisted vertical scale for note lane across rebuilds
        public double NotesVerticalScale { get; set; } = 1.0; // externally updated by PianoRollView

        public static readonly DependencyProperty CompositionProperty = DependencyProperty.Register(
        nameof(Composition), typeof(Composition), typeof(ChannelSetHost), new PropertyMetadata(null, OnInputsChanged));
        public Composition? Composition { get => (Composition?)GetValue(CompositionProperty); set => SetValue(CompositionProperty, value); }

        public static readonly DependencyProperty ChannelIndicesProperty = DependencyProperty.Register(
        nameof(ChannelIndices), typeof(IReadOnlyList<int>), typeof(ChannelSetHost), new PropertyMetadata(null, OnInputsChanged));
        public IReadOnlyList<int>? ChannelIndices { get => (IReadOnlyList<int>?)GetValue(ChannelIndicesProperty); set => SetValue(ChannelIndicesProperty, value); }

        public static readonly DependencyProperty MeasurePositions01Property = DependencyProperty.Register(
        nameof(MeasurePositions01), typeof(IReadOnlyList<double>), typeof(ChannelSetHost), new PropertyMetadata(null, OnViewportChanged));
        public IReadOnlyList<double>? MeasurePositions01 { get => (IReadOnlyList<double>?)GetValue(MeasurePositions01Property); set => SetValue(MeasurePositions01Property, value); }

        public static readonly DependencyProperty ViewportCenterX01Property = DependencyProperty.Register(
        nameof(ViewportCenterX01), typeof(double), typeof(ChannelSetHost), new PropertyMetadata(0.5, OnViewportChanged));
        public double ViewportCenterX01 { get => (double)GetValue(ViewportCenterX01Property); set => SetValue(ViewportCenterX01Property, value); }
        public static readonly DependencyProperty PixelsPerUnitProperty = DependencyProperty.Register(
        nameof(PixelsPerUnit), typeof(double), typeof(ChannelSetHost), new PropertyMetadata(100.0, OnViewportChanged));
        public double PixelsPerUnit { get => (double)GetValue(PixelsPerUnitProperty); set => SetValue(PixelsPerUnitProperty, value); }

        // Global toggle for measure line visibility in deep-level lanes
        public static readonly DependencyProperty ShowDeepMeasureLinesProperty = DependencyProperty.Register(
        nameof(ShowDeepMeasureLines), typeof(bool), typeof(ChannelSetHost), new PropertyMetadata(true, OnViewportChanged));
        public bool ShowDeepMeasureLines { get => (bool)GetValue(ShowDeepMeasureLinesProperty); set => SetValue(ShowDeepMeasureLinesProperty, value); }

        public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.Register(
        nameof(IsExpanded), typeof(bool), typeof(ChannelSetHost), new PropertyMetadata(true, OnExpandedChanged));
        public bool IsExpanded { get => (bool)GetValue(IsExpandedProperty); set => SetValue(IsExpandedProperty, value); }
        private static void OnExpandedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        { if (d is ChannelSetHost host) host.Rebuild(); }

        private static void OnInputsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ChannelSetHost host)
            {
                if (e.Property == CompositionProperty)
                {
                    host.OnCompositionChanged(e.OldValue as Composition, e.NewValue as Composition);
                }
                host.Rebuild();
            }
        }
        private static void OnViewportChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        { if (d is ChannelSetHost host) host.PropagateViewport(); }

        public void HandleFunctionCurveChanged(FunctionCurveChangedEventArgs? args)
        {
            if (args == null) return;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => HandleFunctionCurveChanged(args)));
                return;
            }

            bool hasLanes = _functionLanesByChannel.TryGetValue(args.ChannelId, out var lanes) && lanes != null && lanes.Count > 0;

            // Curve added to a channel with no existing lane: rebuild so the new lane appears.
            // Removed events on unrepresented channels are no-ops.
            if (!hasLanes)
            {
                if (args.ChangeType == FunctionCurveChangeType.AddedOrUpdated)
                {
                    Rebuild();
                }
                return;
            }

            Debug.WriteLine($"[ChannelSetHost] Refreshing function lanes for channel {args.ChannelId} ('{args.Name}')");
            var updatedCurve = AcquireCurve(args.ChannelId, args.Name);
            foreach (var lane in lanes!)
            {
                lane.Curve = updatedCurve;
                lane.RenderContent();
            }

            // Tempo-curve swap (asset mode): refresh ActiveTempoCurve so playback re-snapshots
            // the new curve at start-of-play instead of holding the replaced reference.
            if (ShadowComposition != null
                && string.Equals(args.Name, Composition.TempoCurveName, StringComparison.Ordinal))
            {
                ActiveTempoCurve = args.ChangeType == FunctionCurveChangeType.Removed
                    ? null
                    : updatedCurve;
            }

            // ISS-001 is closed (2026-10-18): a curve now measures by the composition's own
            // meters (Composition.AttachTimeRuler), so a span crossing a meter change draws
            // correctly and the warning that stood here is gone.
        }

        private void OnCompositionChanged(Composition? oldValue, Composition? newValue)
        {
            if (oldValue != null)
            {
                oldValue.FunctionCurveChanged -= OnCompositionFunctionCurveChanged;
                oldValue.ModWheelCurveChanged -= OnCompositionModWheelCurveChanged;
            }
            if (newValue != null)
            {
                newValue.FunctionCurveChanged -= OnCompositionFunctionCurveChanged;
                newValue.FunctionCurveChanged += OnCompositionFunctionCurveChanged;
                newValue.ModWheelCurveChanged -= OnCompositionModWheelCurveChanged;
                newValue.ModWheelCurveChanged += OnCompositionModWheelCurveChanged;
            }
            _compositionSubscription = newValue;
        }

        /// <summary>A voice was given a mod wheel curve or had it taken away: its lane comes or goes.</summary>
        private void OnCompositionModWheelCurveChanged(object? sender, int channelIndex)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(Rebuild));
                return;
            }
            Rebuild();
        }

        private void OnCompositionFunctionCurveChanged(object? sender, FunctionCurveChangedEventArgs e)
        {
            HandleFunctionCurveChanged(e);
        }

        private void Rebuild()
        {
            if (!IsLoaded) return;
            Debug.WriteLine("[ChannelSetHost] Rebuilding lanes due to input change");
            // Capture previous note lane vertical scale before clearing
            foreach (object child in PART_Stack.Children)
            {
                if (child is UIElement elem)
                {
                    if (ExtractLane<NoteChannelLane>(elem) is NoteChannelLane nl)
                    {
                        NotesVerticalScale = nl.VerticalScale; // remember
                    }
                    if (ExtractLane<FunctionChannelLane>(elem) is FunctionChannelLane fl && fl.ChannelId >= 0)
                    {
                        _functionLaneVerticalScale[fl.ChannelId] = fl.VerticalScale;
                    }
                }
            }

            PART_Stack.Children.Clear();
            _functionLanesByChannel.Clear();
            if (_shadowSubscription != null)
            {
                _shadowSubscription.FunctionCurveChanged -= OnCompositionFunctionCurveChanged;
                _shadowSubscription = null;
            }
            ShadowComposition = null;
            ActiveTempoCurve = null;

            Debug.WriteLine($"[ChannelSetHost] Composition: {Composition != null}");

            // Check for asset/input mode FIRST � workspace lane takes priority over composition lanes
            var vm = TryGetPianoRollViewModel();
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                Debug.WriteLine("[ChannelSetHost] Creating input mode note lane...");
                var noteLane = new NoteChannelLane
                {
                    ChannelIndices = new List<int> { 0 }, // Workspace notes use channel 0
                    IsOpen = true,
                    Composition = null, // No composition in input/asset mode
                    MeasurePositions01 = MeasurePositions01,
                    PixelsPerUnit = PixelsPerUnit,
                    VerticalScale = NotesVerticalScale,
                    PreviewPlayer = vm.SoundfontPlayer
                };
                PART_Stack.Children.Add(WrapWithFrame(noteLane));
                HasNoteLane = true;
                Debug.WriteLine("[ChannelSetHost] Input mode note lane created and added");

                // Transient tempo lane: create a shadow Composition that mirrors the workspace's
                // measure layout so FunctionChannelLane can render a tempo curve.
                // This shadow is never persisted � it exists only while the asset is open.
                //
                // The shadow's total quarter-note span must match the workspace's total
                // chronon span so the tempo curve aligns with the note lane:
                //   note-lane width  = totalChronons � PixelsPerUnit / CHRONONS_PER_QUARTER_NOTE
                //   tempo-lane width = totalQuarters � PixelsPerUnit
                // Each 4/4 measure contributes 4 quarters (= 1 whole note in chronons),
                // so shadowMeasureCount = ceil(totalChronons / CHRONONS_PER_WHOLE_NOTE).
                // For uniform-bar assets this equals ws.MeasureCount; for variable-width
                // bars (e.g. Free Metric a-metric words) it adjusts the shadow so both
                // lanes render to the same pixel width.
                try
                {
                    var ws = vm.InputWorkspace;
                    ulong totalChronons = ws.TotalDurationChronons;
                    int shadowMeasureCount = totalChronons > 0
                        ? (int)((totalChronons + ChrononTime.CHRONONS_PER_WHOLE_NOTE - 1) / ChrononTime.CHRONONS_PER_WHOLE_NOTE)
                        : ws.MeasureCount;
                    shadowMeasureCount = Math.Max(1, shadowMeasureCount);
                    var shadow = new Composition(surfaceChannelCount: 0, initialMeasureCount: shadowMeasureCount);
                    shadow.TicksPerQuarterNote = ws.TicksPerQuarterNote;
                    shadow.Tempo = vm.AssetTempo;

                    var foundation = shadow.GetFoundationChannel();
                    if (foundation != null)
                    {
                        var first = shadow.Measures.FirstOrDefault();
                        var last = shadow.Measures.LastOrDefault() ?? first;
                        // Domain is half-open [Start..End). Use last+1 so the
                        // curve spans through the end of the final measure.
                        int domainEndMeasure = (last?.MeasureNumber ?? 1) + 1;
                        var domain = new MeasureSpanEx(
                            StartPositionEx.Create(first?.MeasureNumber ?? 1, 1),
                            StartPositionEx.Create(domainEndMeasure, 1));
                        // Restore the asset's persisted tempo curve if one was saved
                        // (clone it so edits to this session's lane don't alias the
                        // template); otherwise seed the default flat curve.
                        PiecewiseCurve tempoCurve;
                        var savedTempo = vm.GetSavedAssetFunctionCurve(Composition.TempoCurveName);
                        if (savedTempo != null)
                        {
                            tempoCurve = Zylafaun.Services.Curves.CurveSerializer.FromDto(
                                Zylafaun.Services.Curves.CurveSerializer.ToDto(savedTempo));
                            tempoCurve.Title = "Tempo";
                        }
                        else
                        {
                            // Seed a flat line at the asset's set tempo on the lane's fixed
                            // absolute 40..208 BPM range (ruling 2026-07-17).
                            double tempoY = Composition.CurveYFromTempoBpm(vm.AssetTempo);
                            var anchors = new[]
                            {
                                new MeteredAnchor(StartPositionEx.Create(domain.Start.MeasureNumber, 1, 0, 1), tempoY),
                                new MeteredAnchor(StartPositionEx.Create(domainEndMeasure, 1, 0, 1), tempoY)
                            };
                            tempoCurve = new PiecewiseCurve(domain, anchors) { Title = "Tempo" };
                        }
                        shadow.SetFunctionCurve(foundation.ChannelIndex, Composition.TempoCurveName, tempoCurve);
                        ShadowComposition = shadow;
                        ActiveTempoCurve = tempoCurve;
                        shadow.FunctionCurveChanged += OnCompositionFunctionCurveChanged;
                        _shadowSubscription = shadow;
                        // D520 fifth amendment: the curves just laid are the saved ones, so
                        // the Save button counts any change made to them from here.
                        vm.TakeAssetCurvesBaseline();

                        var tempoLane = new FunctionChannelLane
                        {
                            HeaderText = "Tempo",
                            IsOpen = true,
                            ShowMeasureLines = ShowDeepMeasureLines,
                            MeasurePositions01 = MeasurePositions01,
                            ChannelId = foundation.ChannelIndex,
                            Composition = shadow,
                            Curve = tempoCurve,
                            VerticalScale = GetFunctionLaneVerticalScale(foundation.ChannelIndex)
                        };
                        PART_Stack.Children.Add(WrapWithFrame(tempoLane));
                        RegisterFunctionLane(foundation.ChannelIndex, tempoLane);
                        Debug.WriteLine("[ChannelSetHost] Transient tempo lane created for asset mode");

                        // Velocity / Aftertouch lane for asset mode: the shadow composition
                        // supplies time-domain sizing; the lane reads and writes the
                        // WORKSPACE's notes directly (D104: velocity is note data).
                        var velLane = new VelocityAftertouchLane
                        {
                            HeaderText = "Velocity / Aftertouch",
                            IsOpen = true,
                            ShowMeasureLines = ShowDeepMeasureLines,
                            MeasurePositions01 = MeasurePositions01,
                            Composition = shadow,
                            Workspace = vm.InputWorkspace
                        };
                        PART_Stack.Children.Add(WrapWithFrame(velLane));

                        // Annotation lane for asset mode: the loaded asset's responsorial
                        // sections (A22), when it carries any. The shadow composition
                        // supplies time-domain sizing; the sections themselves come as
                        // span data from the asset via the view model.
                        var assetSections = vm.AssetResponsorialSections;
                        if (assetSections is { Count: > 0 })
                        {
                            var metadataLane = new AnnotationChannelLane
                            {
                                HeaderText = "Annotations",
                                IsOpen = true,
                                ShowMeasureLines = ShowDeepMeasureLines,
                                MeasurePositions01 = MeasurePositions01,
                                PixelsPerUnit = PixelsPerUnit,
                                Composition = shadow,
                                ResponsorialSectionsOverride = assetSections
                            };
                            PART_Stack.Children.Add(WrapWithFrame(metadataLane));
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[ChannelSetHost] Failed to create transient tempo lane: {ex.Message}");
                }

                LanesRebuilt?.Invoke(this, EventArgs.Empty);
                PropagateViewport();
                UpdateHeaderOffsets();
                return;
            }

            if (Composition == null)
            {
                // D420: with no piece and no asset the roll shows its pitch rows, across
                // the window's width, with the keyboard beside them. The lane holds no
                // events and takes no mouse: nothing can be written until a piece or an
                // asset is open.
                var emptyLane = new NoteChannelLane
                {
                    ChannelIndices = Array.Empty<int>(),
                    IsOpen = true,
                    Composition = null,
                    MeasurePositions01 = MeasurePositions01,
                    PixelsPerUnit = PixelsPerUnit,
                    VerticalScale = NotesVerticalScale,
                    IsHitTestVisible = false
                };
                PART_Stack.Children.Add(WrapWithFrame(emptyLane));
                MinWidth = 0;
                HasNoteLane = true;
                LanesRebuilt?.Invoke(this, EventArgs.Empty);
                return;
            }
            Debug.WriteLine("[ChannelSetHost] Has composition - proceeding with normal rebuild");

            IEnumerable<int> resolvedChannelIds = ChannelIndices ?? Array.Empty<int>();
            if (!resolvedChannelIds.Any() && Composition != null)
            {
                resolvedChannelIds = Composition.ChannelMetadata.Keys
                    .OrderBy(id => id)
                    .ToList();
            }

            var metas = resolvedChannelIds
                .Select(i => Composition.GetChannelMetadata(i))
                .Where(m => m != null)
                .Cast<ChannelMetadata>()
                .ToList();

            int lanesAdded = 0;

            // 1. NoteChannelLane for surface channels
            var voiceChannels = metas
            .Where(m => m.ChannelKind == ChannelKind.MetricPitchSurface || m.ChannelKind == ChannelKind.MetricIndefPitchSurface)
            .Select(m => m.ChannelIndex)
            .ToList();

            HasNoteLane = voiceChannels.Any();

            if (voiceChannels.Any())
            {
                var noteLane = new NoteChannelLane
                {
                    ChannelIndices = voiceChannels,
                    IsOpen = true, // Notes are ALWAYS visible, not controlled by ShowPianoRoll
                    Composition = Composition, // Set composition immediately
                    MeasurePositions01 = MeasurePositions01, // Set measure positions
                    PixelsPerUnit = PixelsPerUnit, // Set pixels per unit
                    VerticalScale = NotesVerticalScale, // preserve previous vertical scale
                    PreviewPlayer = TryGetPianoRollViewModel()?.SoundfontPlayer
                };
                PART_Stack.Children.Add(WrapWithFrame(noteLane));

                // Rendering will be forced synchronously by PianoRollView.DrawPianoKeyboard()

                lanesAdded++;

                // 1b. Velocity / Aftertouch lane — a view of the voice channels' notes
                // (D104): one diamond per note, channel-colored, with the S / A button and channel
                // filter in its header bar.
                var velLane = new VelocityAftertouchLane
                {
                    HeaderText = "Velocity / Aftertouch",
                    IsOpen = true,
                    ShowMeasureLines = ShowDeepMeasureLines,
                    MeasurePositions01 = MeasurePositions01,
                    Composition = Composition
                };
                PART_Stack.Children.Add(WrapWithFrame(velLane));
                lanesAdded++;
            }

            // 1c. Annotation channel lane — ChronLine tags about the composition (e.g. the derived
            // responsorial-section spans), shown right under the note/velocity block.
            foreach (var metaChannel in metas.Where(m => m.ChannelKind == ChannelKind.Annotation).ToList())
            {
                var metadataLane = new AnnotationChannelLane
                {
                    HeaderText = string.IsNullOrWhiteSpace(metaChannel.Name) ? "Annotations" : metaChannel.Name,
                    IsOpen = true,
                    ShowMeasureLines = ShowDeepMeasureLines,
                    MeasurePositions01 = MeasurePositions01,
                    PixelsPerUnit = PixelsPerUnit,
                    Composition = Composition
                };
                PART_Stack.Children.Add(WrapWithFrame(metadataLane));
                metas.Remove(metaChannel);
                lanesAdded++;
            }

            // C50 sixth amendment: a score with no annotation channel (an agent's voices written
            // into it) has the lane too when it holds cadences.
            if (Composition.GetAnnotationChannel() == null
                && Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Any(Composition))
            {
                PART_Stack.Children.Add(WrapWithFrame(new AnnotationChannelLane
                {
                    HeaderText = "Annotations",
                    IsOpen = true,
                    ShowMeasureLines = ShowDeepMeasureLines,
                    MeasurePositions01 = MeasurePositions01,
                    PixelsPerUnit = PixelsPerUnit,
                    Composition = Composition
                }));
                lanesAdded++;
            }

            // 1d. A mod wheel lane for each voice shown that has a mod wheel curve (D281
            // fourteenth amendment), in score order. The curve is the voice's own, held by its
            // channel; the lane reads it as MIDI values, 0 to 127.
            Composition.FitModWheelCurvesToMeasures();
            foreach (var voice in metas
                .Where(m => voiceChannels.Contains(m.ChannelIndex) && m.ModWheelCurve != null)
                .OrderBy(m => m.ScoreOrder ?? m.ChannelIndex)
                .ThenBy(m => m.ChannelIndex))
            {
                string voiceName = string.IsNullOrWhiteSpace(voice.Name) ? $"Channel {voice.ChannelIndex}" : voice.Name;
                var wheelLane = new FunctionChannelLane
                {
                    HeaderText = $"Mod wheel \u2013 {voiceName}",
                    IsOpen = true,
                    ShowMeasureLines = ShowDeepMeasureLines,
                    MeasurePositions01 = MeasurePositions01,
                    ChannelId = voice.ChannelIndex,
                    ShowsMidiValue = true,
                    Curve = voice.ModWheelCurve,
                    VerticalScale = GetFunctionLaneVerticalScale(voice.ChannelIndex)
                };
                PART_Stack.Children.Add(WrapWithFrame(wheelLane));
                lanesAdded++;
            }

            // 2. Tempo lane (render only if explicitly selected via channel set)
            var tempoChannel = metas.FirstOrDefault(IsTempoChannel);
            if (tempoChannel != null)
            {
                var header = string.IsNullOrWhiteSpace(tempoChannel.Name) ? "Tempo" : tempoChannel.Name;
                var lane = CreateFunctionLane(tempoChannel.ChannelIndex, header, tempoChannel, preferOverride: Zylafaun.Models.Composition.TempoCurveName);
                if (lane != null)
                {
                    PART_Stack.Children.Add(WrapWithFrame(lane));
                    RegisterFunctionLane(tempoChannel.ChannelIndex, lane);
                    metas.Remove(tempoChannel);
                    lanesAdded++;
                }
            }

            // 3. Function lanes for deep structure functions (including non-tempo foundation functions)
            foreach (var func in metas.Where(m => m.ChannelKind == ChannelKind.DeepStructure))
            {
                var header = func.GetParameter<string>("LaneHeader") ?? $"Function � {func.Name}";
                var lane = CreateFunctionLane(func.ChannelIndex, header, func);
                if (lane != null)
                {
                    PART_Stack.Children.Add(WrapWithFrame(lane));
                    RegisterFunctionLane(func.ChannelIndex, lane);
                    lanesAdded++;
                }
            }

            // 4. Fallback demo lane so you can smoke test without data wiring
            if (lanesAdded == 0)
            {
                var demo = new FunctionChannelLane { HeaderText = "Demo Function (smoke test)", IsOpen = true, ShowMeasureLines = ShowDeepMeasureLines };
                demo.MeasurePositions01 = MeasurePositions01;
                demo.Curve = BuildDemoCurve(Composition);
                PART_Stack.Children.Add(WrapWithFrame(demo));
            }

            // Sync all lanes after rebuild
            PropagateViewport();
            UpdateHeaderOffsets();

            LanesRebuilt?.Invoke(this, EventArgs.Empty);
        }

        private IPiecewiseMeteredCurve? ResolveCurveFromRegistry(int channelId, string? preferName)
        {
            if (Composition == null) return null;
            // Prefer a named curve if present
            if (!string.IsNullOrWhiteSpace(preferName) && Composition.TryGetFunctionCurve(channelId, preferName!, out var named) && named != null)
                return named;
            // Otherwise first available curve on that channel
            var map = Composition.GetFunctionCurves(channelId);
            if (map.Count > 0) return map.First().Value;
            return null;
        }

        private IPiecewiseMeteredCurve? AcquireCurve(int channelId, string? preferName)
        {
            var viaResolver = FunctionCurveResolver?.Invoke(channelId);
            if (viaResolver != null) return viaResolver;
            var viaRegistry = ResolveCurveFromRegistry(channelId, preferName);
            if (viaRegistry != null) return viaRegistry;
            return Composition?.GetFunctionCurves(channelId).FirstOrDefault().Value;
        }

        private static bool IsTempoChannel(ChannelMetadata metadata)
        {
            var channelFunction = metadata.GetParameter<string>("ChannelFunction");
            return string.Equals(channelFunction, Composition.TempoChannelFunctionName, StringComparison.OrdinalIgnoreCase);
        }

        private static string GetPreferredCurveName(ChannelMetadata metadata)
        {
            var prefer = metadata.GetParameter<string>("PreferredCurveName");
            if (!string.IsNullOrWhiteSpace(prefer)) return prefer;
            var channelFunction = metadata.GetParameter<string>("ChannelFunction");
            if (!string.IsNullOrWhiteSpace(channelFunction))
            {
                return channelFunction.ToLowerInvariant();
            }
            return "Function";
        }

        private void RegisterFunctionLane(int channelId, FunctionChannelLane lane)
        {
            if (!_functionLanesByChannel.TryGetValue(channelId, out var list))
            {
                list = new List<FunctionChannelLane>();
                _functionLanesByChannel[channelId] = list;
            }
            if (!list.Contains(lane)) list.Add(lane);
        }

        private void PropagateViewport()
        {
            // In workspace/asset mode the note lane must NOT receive a Composition reference �
            // doing so corrupts AbsoluteStartTime (the getter resolves from the composition's
            // measure table instead of the stored _absoluteStartTime) and renders notes as 1px dashes.
            var vm = TryGetPianoRollViewModel();
            bool isWorkspaceMode = vm != null && vm.IsInputMode && vm.InputWorkspace != null;

            foreach (var child in PART_Stack.Children)
            {
                if (ExtractTimelineChannel(child) is ITimelineChannel channel)
                {
                    channel.ViewportCenterX01 = ViewportCenterX01;
                    channel.PixelsPerUnit = PixelsPerUnit;
                    channel.MeasurePositions01 = MeasurePositions01;
                    channel.ShowMeasureLines = ShowDeepMeasureLines;
                    if (!isWorkspaceMode)
                        channel.Composition = Composition;
                }
            }

            // Ensure the host requests at least the full content width so the parent ScrollViewer can scroll to the end
            UpdateDesiredWidthFromComposition();

            UpdateHeaderOffsets();
        }

        private void UpdateHeaderOffsets()
        {
            // Acquire parent scroll viewer horizontal offset (0 if none). We counter-scroll headers so they appear stationary.
            var sv = this.FindParent<ScrollViewer>();
            ApplyScrollOffsetToLanes(sv?.HorizontalOffset ?? 0.0);
        }

        /// <summary>
        /// During transform-based playback scrolling (ISS-009) the parent
        /// ScrollViewer's offset is frozen while the content slides via
        /// RenderTransform, so PianoRollView feeds the VIRTUAL offset here
        /// each frame to keep lane headers counter-scrolled and the function
        /// lanes' draw-band virtualization tracking the true view position.
        /// The note lanes draw only the notes near the screen and draw again when
        /// a scroll nears the edge of what they built; the transform raises no
        /// ScrollChanged, so they are asked here (his report 2026-11-02: in
        /// playback the notes vanished after about eight bars and came back on a
        /// click in the roll).
        /// </summary>
        public void SetPlaybackScrollOffset(double virtualOffset)
        {
            ApplyScrollOffsetToLanes(virtualOffset);
            foreach (object child in PART_Stack.Children)
            {
                if (child is UIElement elem && ExtractLane<NoteChannelLane>(elem) is NoteChannelLane noteLane)
                    noteLane.RedrawIfScrolledNearEdge();
            }
        }

        private void ApplyScrollOffsetToLanes(double scrollOffset)
        {
            foreach (object child in PART_Stack.Children)
            {
                if (child is UIElement elem && ExtractLane<FunctionChannelLane>(elem) is FunctionChannelLane lane)
                {
                    lane.HorizontalHeaderOffset = scrollOffset;
                    lane.HorizontalContentOffset = scrollOffset;
                }
                else if (child is UIElement velElem && ExtractLane<VelocityAftertouchLane>(velElem) is VelocityAftertouchLane velLane)
                {
                    // Same counter-scroll trick keeps the velocity lane's header sticky.
                    velLane.HorizontalHeaderOffset = scrollOffset;
                    velLane.HorizontalContentOffset = scrollOffset;
                }
                else if (child is UIElement noteElem && ExtractLane<NoteChannelLane>(noteElem) is NoteChannelLane noteLane)
                {
                    // Mirror the function-lane behavior so the note lane's
                    // footer band counter-scrolls and stays stationary.
                    noteLane.HorizontalHeaderOffset = scrollOffset;
                }
                else if (child is UIElement metaElem && ExtractLane<AnnotationChannelLane>(metaElem) is AnnotationChannelLane metadataLane)
                {
                    metadataLane.HorizontalHeaderOffset = scrollOffset;
                }
            }
        }

        /// <summary>
        /// Set the instantaneous playback BPM on the tempo function lane.
        /// Pass a negative value to indicate playback has stopped.
        /// </summary>
        public void SetPlaybackBpm(double bpm)
        {
            foreach (object child in PART_Stack.Children)
            {
                if (child is UIElement elem && ExtractLane<FunctionChannelLane>(elem) is FunctionChannelLane lane)
                {
                    lane.SetPlaybackBpm(bpm);
                }
            }
        }

        /// <summary>
        /// Forward the playhead position (in quarter notes) to all function lanes
        /// so they can display the curve value at that position.
        /// Pass a negative value to clear.
        /// </summary>
        public void SetCursorQuarters(double quarters)
        {
            foreach (object child in PART_Stack.Children)
            {
                if (child is UIElement elem && ExtractLane<FunctionChannelLane>(elem) is FunctionChannelLane lane)
                {
                    lane.SetCursorQuarters(quarters);
                }
                else if (child is UIElement velElem && ExtractLane<VelocityAftertouchLane>(velElem) is VelocityAftertouchLane velLane)
                {
                    velLane.SetCursorQuarters(quarters);
                }
            }
        }

        private void UpdateDesiredWidthFromComposition()
        {
            // Workspace mode: compute width from workspace chronon duration
            var vm = TryGetPianoRollViewModel();
            if (vm != null && vm.IsInputMode && vm.InputWorkspace != null)
            {
                ulong endChronons = vm.InputWorkspace.TotalDurationChronons;
                double contentWidth = vm.InputWorkspace.ChrononToPixel(endChronons, Math.Max(0.0001, PixelsPerUnit), vm.InputWorkspace.TicksPerQuarterNote) + 1.0;
                if (contentWidth > 0)
                {
                    MinWidth = contentWidth;
                }
                return;
            }

            if (Composition == null)
            {
                // D420: the empty roll is as wide as the window; an asset's width left
                // standing here gave it room to scroll sideways.
                MinWidth = 0;
                return;
            }
            ulong measuresEndU = Composition.Measures.LastOrDefault()?.EndTime ?? 0UL;
            double compWidth = ChannelSetWidthMath.CompositionMinWidth(measuresEndU, PixelsPerUnit);
            if (compWidth > 0)
            {
                MinWidth = compWidth;
            }
        }

        private static IPiecewiseMeteredCurve BuildDemoCurve(Composition comp)
        {
            // Domain: from first to last measure; simple 3-anchor curve
            var first = comp.Measures.FirstOrDefault();
            var last = comp.Measures.LastOrDefault() ?? first;
            var start = StartPositionEx.Create(first?.MeasureNumber ?? 1, 1);
            // Assume 4/4 for demo end; safe for smoke test visualization
            var end = StartPositionEx.Create(last?.MeasureNumber ?? 4, 4);
            var domain = new MeasureSpanEx(start, end);
            var anchors = new List<MeteredAnchor>
 {
 new(Zylafaun.Models.StartPositionEx.Create(start.MeasureNumber,1,0,1),0.6),
 new(Zylafaun.Models.StartPositionEx.Create((start.MeasureNumber + end.MeasureNumber)/2,2,0,1),0.2),
 new(Zylafaun.Models.StartPositionEx.Create(end.MeasureNumber,4,0,1),0.8)
 };
            var segs = new List<SegmentDef>
 {
 new(CurveSegmentKind.CatmullRom, new CatmullRomParams(0.5)),
 new(CurveSegmentKind.CatmullRom, new CatmullRomParams(0.5))
 };
            return new PiecewiseCurve(domain, anchors, segs);
        }

        private bool _parentScrollHooked;
        private void HookParentScrollViewer()
        {
            if (_parentScrollHooked) return;
            var sv = this.FindParent<ScrollViewer>();
            if (sv != null)
            {
                sv.ScrollChanged -= ParentScrollChanged;
                sv.ScrollChanged += ParentScrollChanged;
                _parentScrollHooked = true;
                UpdateHeaderOffsets();
            }
        }

        private void ParentScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.HorizontalChange != 0)
            {
                UpdateHeaderOffsets();
            }
        }

        private FunctionChannelLane? CreateFunctionLane(int channelId, string header, ChannelMetadata metadata, string? preferOverride = null)
        {
            var lane = new FunctionChannelLane
            {
                HeaderText = header,
                IsOpen = true,
                ShowMeasureLines = ShowDeepMeasureLines,
                MeasurePositions01 = MeasurePositions01,
                ChannelId = channelId
            };

            var preferCurve = preferOverride ?? GetPreferredCurveName(metadata);
            IPiecewiseMeteredCurve? curve = AcquireCurve(channelId, preferCurve)
                ?? metadata.GetParameter<IPiecewiseMeteredCurve>("FunctionCurve");

            if (curve == null)
                return null;

            lane.Curve = curve;
            lane.VerticalScale = GetFunctionLaneVerticalScale(channelId);
            return lane;
        }

        private double GetFunctionLaneVerticalScale(int channelId)
        {
            if (channelId >= 0 && _functionLaneVerticalScale.TryGetValue(channelId, out var scale))
            {
                return System.Math.Clamp(scale, MinFunctionLaneVScale, MaxFunctionLaneVScale);
            }
            return DefaultFunctionLaneVScale;
        }

        /// <summary>
        /// Room above each lane's frame. The note lane's first pitch row stands this far
        /// below the top of the host, so the keyboard beside it starts its keys this far
        /// down too (<c>PianoRollView.DrawPianoKeyboard</c>); without it every key stood
        /// two pixels above its row (measured 2026-10-31).
        /// </summary>
        internal const double LaneFrameTopMargin = 2.0;

        private FrameworkElement WrapWithFrame(UIElement lane)
        {
            var container = new Grid { Margin = new Thickness(0, LaneFrameTopMargin, 0, 6) };

            var frameBorder = new Border
            {
                BorderThickness = new Thickness(1),
                BorderBrush = _laneIdleBrush,
                Background = Brushes.Transparent,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };
            frameBorder.SetValue(Panel.ZIndexProperty, 1);

            container.Children.Add(lane);
            container.Children.Add(frameBorder);

            if (lane is FrameworkElement fe)
            {
                fe.Margin = new Thickness(0);
            }

            container.MouseEnter += (_, __) => frameBorder.BorderBrush = _laneHoverBrush;
            container.MouseLeave += (_, __) => frameBorder.BorderBrush = _laneIdleBrush;

            return container;
        }

        // Frozen, so that a roll opened on another thread (two tests of one run) can draw with them.
        private static readonly Brush _laneIdleBrush = FrozenBrush(Color.FromRgb(58, 58, 58));
        private static readonly Brush _laneHoverBrush = FrozenBrush(Color.FromRgb(29, 221, 224));

        private static Brush FrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static ITimelineChannel? ExtractTimelineChannel(object element)
        {
            if (element is ITimelineChannel channel) return channel;
            if (element is Border border && border.Child is ITimelineChannel nestedBorder) return nestedBorder;
            if (element is Grid grid)
            {
                foreach (var child in grid.Children)
                {
                    if (child is ITimelineChannel nestedGrid) return nestedGrid;
                }
            }
            return null;
        }

        private ViewModels.PianoRollViewModel? TryGetPianoRollViewModel()
        {
            try
            {
                // Walk up the visual tree to find PianoRollView
                DependencyObject? current = this;
                while (current != null)
                {
                    if (current is FrameworkElement fe && fe.DataContext is ViewModels.PianoRollViewModel vm)
                        return vm;
                    current = VisualTreeHelper.GetParent(current);
                }
            }
            catch { }
            return null;
        }

        private static T? ExtractLane<T>(UIElement elem) where T : class
        {
            if (elem is T direct) return direct;
            if (elem is Border border && border.Child is T nestedBorder) return nestedBorder;
            if (elem is Grid grid)
            {
                foreach (var child in grid.Children)
                {
                    if (child is T nestedGrid) return nestedGrid;
                }
            }
            return null;
        }
    }

    public static class VisualTreeHelperExtensions
    {
        public static T? FindParent<T>(this DependencyObject child) where T : DependencyObject
        {
            DependencyObject? parent = VisualTreeHelper.GetParent(child);
            while (parent != null)
            {
                if (parent is T typedParent)
                    return typedParent;
                parent = VisualTreeHelper.GetParent(parent);
            }
            return null;
        }
    }
}
