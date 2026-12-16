using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Resources;
using Zylafaun.Services;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// Event args carrying a created Composition instance.
    /// </summary>
    public sealed class CompositionEventArgs : EventArgs
    {
        public CompositionEventArgs(Composition composition) => Composition = composition;
        public Composition Composition { get; }
    }

    /// <summary>
    /// Event log filter settings (for debug view)
    /// </summary>
    public class EventLogFilterSettings
    {
        public bool ShowNotes { get; set; } = true;
        public bool ShowRests { get; set; } = true;
        public bool UserEventsOnly { get; set; } = false;
        public bool ShowArtifacts { get; set; } = true;
    }

    /// <summary>
    /// Categories for event logging
    /// </summary>
    public enum PianoRollEventCategory
    {
        NoteOperation,
        RestOperation,
        Artifact
    }

    /// <summary>
    /// ViewModel for a meter in the Explorer meters list.
    /// </summary>
    public class MeterListItem
    {
        public string Key { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public ZyMeter Meter { get; set; } = null!;
    }

    /// <summary>
    /// Interaction logic for Explorer.xaml
    /// Music resource explorer and debug tools
    /// </summary>
    public partial class Explorer : UserControl
    {
        // Routed command to clear the log (Ctrl+L)
        public static readonly RoutedUICommand ClearLogCommand = new(
        text: "Clear Log",
        name: "ClearLogCommand",
        ownerType: typeof(Explorer),
        inputGestures: new InputGestureCollection { new KeyGesture(Key.L, ModifierKeys.Control) }
        );

        private Composition? _currentComposition;
        private readonly EventLogFilterSettings _logFilters = new();
        private bool _loadedOnce = false;
        private bool _fsInspectorSubscribed = false; // subscribe once to FunctionSurface inspector
        private static readonly MeterRegistry _meterRegistry = MeterRegistry.Instance;

        // Raised whenever a new composition is created by any test routine
        public event EventHandler<CompositionEventArgs>? CompositionCreated;

        private StochasticChantGeneratorWindow? _stochasticChantGeneratorInstance;

        private sealed class GeneratorListItem
        {
            public required string Name { get; init; }
            public required Action Activate { get; init; }
            public override string ToString() => Name;
        }

        private DiatonicModalMonophonyStudioWindow? _modalChantStudioWindow;

        private sealed class MelodyListItem
        {
            public required string Id { get; init; }
            public required int Version { get; init; }
            public required string Summary { get; init; }
            public required ResourceRef Reference { get; init; }
            public override string ToString() => $"{Id} v{Version}";
        }

        private int _toneRowCounter = 0;

        public Explorer()
        {
            InitializeComponent();
            Loaded += Explorer_Loaded;
            Unloaded += Explorer_Unloaded;
        }

        private void Explorer_Loaded(object sender, RoutedEventArgs e)
        {
            if (_loadedOnce) return;
            _loadedOnce = true;

            _meterRegistry.MetersChanged += MeterRegistry_MetersChanged;

            LoadMetersTab();
            LoadGeneratorsTab();
            RefreshMelodiesList();
        }

        private void Explorer_Unloaded(object sender, RoutedEventArgs e)
        {
            _meterRegistry.MetersChanged -= MeterRegistry_MetersChanged;
        }

        private void MeterRegistry_MetersChanged(object? sender, EventArgs e)
        {
            // Ensure UI-thread refresh
            Dispatcher.Invoke(RefreshMetersList);
        }

        private void LoadGeneratorsTab()
        {
            if (GeneratorsList == null) return;

            GeneratorsList.Items.Clear();
            GeneratorsList.Items.Add(new GeneratorListItem
            {
                Name = "Gregorian Style Generator",
                Activate = OpenDiatonicModalMonophonyStudio
            });
        }

        private void BtnCreateTestComposition_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var testComposition = Composition.CreateTestComposition();
                // Ensure artifacts exist for movement tests
                InjectArtifacts(testComposition);
                _currentComposition = testComposition;

                UpdateDebugInfo();
                // Notify listeners (e.g., main window) so the piano roll can load it
                CompositionCreated?.Invoke(this, new CompositionEventArgs(testComposition));
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Error", ex);
            }
        }

        private async void BtnCreateLargeTestComposition_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Render);

                var testComposition = await Task.Run(() => Composition.CreateLargeTestComposition());
                // Ensure artifacts exist for movement tests
                InjectArtifacts(testComposition);
                _currentComposition = testComposition;

                UpdateDebugInfo();
                CompositionCreated?.Invoke(this, new CompositionEventArgs(testComposition));
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Error", ex);
            }
        }

        private void BtnClearDebugLog_Click(object sender, RoutedEventArgs e)
        {
            // This method is now handled by InspectorWindow
            // Kept for compatibility if there are any remaining references
        }

        public void UpdateDebugInfo()
        {
            // This information is now displayed in the InspectorWindow
            // Keep the method for compatibility but don't update any UI here
        }

        public void LogPianoRollEvent(string message, PianoRollEventCategory category)
        {
            // Logging is now handled by InspectorWindow
            // Keep the method for compatibility
        }

        public void LogNoteAdded(ChannelEvent noteEvent, ChannelMetadata? channelMeta = null)
        {
            if (noteEvent is ZyNote note)
            {
                if (note.MetricLength == null && note.MetricChronons.HasValue)
                {
                    note.MetricLength = ChrononTime.ToMetricLength(note.MetricChronons.Value);
                }

                string channelInfo = "";
                if (channelMeta != null)
                {
                    channelInfo = $" [Ch:{channelMeta.ChannelIndex} SO:{channelMeta.ScoreOrder ?? -1}]";
                }

                LogPianoRollEvent($"Note added: {note}{channelInfo}", PianoRollEventCategory.NoteOperation);
            }
        }

        public void LogRestAdded(ChannelEvent restEvent, ChannelMetadata? channelMeta = null)
        {
            if (restEvent is ZyRest rest)
            {
                if (rest.MetricLength == null && rest.MetricChronons.HasValue)
                {
                    rest.MetricLength = ChrononTime.ToMetricLength(rest.MetricChronons.Value);
                }

                string channelInfo = "";
                if (channelMeta != null)
                {
                    channelInfo = $" [Ch:{channelMeta.ChannelIndex} SO:{channelMeta.ScoreOrder ?? -1}]";
                }

                LogPianoRollEvent($"Rest added: {rest}{channelInfo}", PianoRollEventCategory.RestOperation);
            }
        }

        public void LogArtifact(string operation)
        {
            LogPianoRollEvent($"Artifact: {operation}", PianoRollEventCategory.Artifact);
        }

        private void OnFunctionSurfaceInspectorEvent(string message)
        {
            // Note: FunctionSurface diagnostics removed in simplified version
            // This method kept for compatibility but does nothing
        }

        // Test routine button handlers
        private void BtnTestRoutine1_Click(object sender, RoutedEventArgs e)
        {
            // Use the built-in test composition factory (50 measures with generated notes)
            try
            {
                var testComposition = Composition.CreateTestComposition();
                InjectArtifacts(testComposition);
                _currentComposition = testComposition;
                UpdateDebugInfo();
                CompositionCreated?.Invoke(this, new CompositionEventArgs(testComposition));
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Error", ex);
            }
        }

        private void BtnTestRoutine2_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var composition = GetActiveComposition();
                if (composition == null)
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition is loaded.", "Pitch Context", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dlg = new ToneRowEditorDialog();
                dlg.Owner = Window.GetWindow(this);
                if (dlg.ShowDialog() != true)
                    return;

                string id = $"PitchContextToneRow_{DateTime.UtcNow:yyyyMMdd_HHmmss}";
                var toneRowRef = composition.RegisterToneRow(id, version: 1, pitchClasses: dlg.ToneRow, label: id);

                var localParams = new Dictionary<string, object?>
                {
                    [PitchContextKeys.PitchSystemKind] = "ToneRow",
                    [PitchContextKeys.OriginPc] = dlg.OriginPc
                };

                var length = GetDefaultSpan(composition);

                var descriptor = new SurfaceSpanDescriptor(
                    id: "PitchContext",
                    channelIndex: 0,
                    time: length,
                    resourceRefs: new[] { toneRowRef },
                    localParams: localParams,
                    precedence: PrecedencePolicy.DefaultLocalPrecedence);

                composition.SurfaceSpanStore.Upsert(descriptor);
                RefreshMelodiesList();

                Zylafaun.Views.Dialogs.HouseMessageBox.Show(
                    $"Pitch context saved for span {length} (id=PitchContext).",
                    "Pitch Context",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Pitch Context", ex);
            }
        }

        private Composition? GetActiveComposition()
        {
            if (_currentComposition != null)
                return _currentComposition;

            var window = Window.GetWindow(this);
            if (window is not MainWindow mw)
                return null;

            if (mw.pianoRollView?.DataContext is ViewModels.PianoRollViewModel vm)
                return vm.Composition;

            return null;
        }

        private static Span GetDefaultSpan(Composition composition)
        {
            // Minimal slice: apply to the whole piece (chronons) if measures exist; otherwise a small non-empty span.
            var total = composition.TotalDuration;
            if (total > 0)
                return new Span(0, total);

            return new Span(0, 1);
        }

        private void BtnTestRoutine3_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_stochasticChantGeneratorInstance == null || !_stochasticChantGeneratorInstance.IsLoaded)
                {
                    _stochasticChantGeneratorInstance = new StochasticChantGeneratorWindow(_currentComposition)
                    {
                        Owner = Window.GetWindow(this)
                    };

                    _stochasticChantGeneratorInstance.Closed += (_, __) => _stochasticChantGeneratorInstance = null;
                }

                if (!_stochasticChantGeneratorInstance.IsVisible)
                {
                    _stochasticChantGeneratorInstance.Show();
                }
                else
                {
                    _stochasticChantGeneratorInstance.Activate();
                }
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Error", ex);
            }
        }

        private void BtnTestRoutine7_Click(object sender, RoutedEventArgs e) => CreateTestComposition(2000);
        private void BtnTestRoutine8_Click(object sender, RoutedEventArgs e) => CreateTestComposition(5000);

        private void CreateTestComposition(int measureCount)
        {
            string label = $"Test ({measureCount} measures)";

            Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);

            // Create a composition with the exact requested measure count
            var testComposition = new Composition(surfaceChannelCount: 2, initialMeasureCount: Math.Max(1, measureCount))
            {
                Title = $"Test Composition - {measureCount} Measures",
                Tempo = 120
            };

            // Ensure artifacts exist for movement tests
            InjectArtifacts(testComposition);

            _currentComposition = testComposition;

            UpdateDebugInfo();
            CompositionCreated?.Invoke(this, new CompositionEventArgs(testComposition));
        }

        // Helper to locate child element by type in visual tree
        private static T? FindChild<T>(DependencyObject root) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T t) return t;
                var d = FindChild<T>(child);
                if (d != null) return d;
            }
            return null;
        }

        // Insert periodic rests and leave explicit gaps (undefined areas) to exercise movement constraints
        private void InjectArtifacts(Composition composition)
        {
            if (composition.Measures.Count == 0) return;
            long ppq = composition.TicksPerQuarterNote;
            ulong quarter = ChrononTime.GetNoteLength(4, 0, 1, 1);
            ulong eighth = ChrononTime.GetNoteLength(8, 0, 1, 1);

            var surfaceChannels = composition.GetSurfaceChannelsByScoreOrder().ToList();
            foreach (var measure in composition.Measures)
            {
                foreach (var ch in surfaceChannels)
                {
                    var bar = measure.GetChannelBar(ch.ChannelIndex);
                    if (bar == null) continue;

                    //1) On every8th measure, insert an artifact (quarter) at beat2 if free
                    if (measure.MeasureNumber % 8 == 0)
                    {
                        ulong restStart = measure.StartTime + quarter; // beat2
                        bool occupied = composition
                        .GetChannelEventsInRange(ch.ChannelIndex, restStart, restStart + quarter)
                        .OfType<ZyNote>()
                        .Any();
                        if (!occupied)
                        {
                            var artifact = new ZyArtifact(startTime: quarter, duration: quarter, channel: ch.ChannelIndex)
                            {
                                AbsoluteStartTime = restStart
                            };

                            bar.AddEvent(artifact, composition);
                            LogArtifact($"Inserted {nameof(ZyArtifact)} m{measure.MeasureNumber} ch{ch.ChannelIndex} @ beat2");
                        }
                    }

                    //2) Leave an undefined gap: remove any events in a small window on every5th measure at end
                    if (measure.MeasureNumber % 5 == 0)
                    {
                        ulong gapStart = measure.EndTime - eighth; // last eighth
                        var toRemove = composition
                        .GetChannelEventsInRange(ch.ChannelIndex, gapStart, measure.EndTime)
                        .ToList();
                        foreach (var ev in toRemove)
                        {
                            bar.RemoveEvent(ev);
                        }
                        if (toRemove.Count > 0)
                        {
                            LogArtifact($"Cleared events for gap m{measure.MeasureNumber} ch{ch.ChannelIndex} last1/8");
                        }
                    }
                }
            }
        }

        #region Meter Management

        private void LoadMetersTab()
        {
            RefreshMetersList();
        }

        private void RefreshMetersList()
        {
            MetersList.Items.Clear();

            var meters = _meterRegistry.GetAllMeters();

            // Only show meters that have accent data (user-created meters)
            foreach (var meter in meters
                .Where(m => m.BeatMap.AccentsBySubdivision.Count > 0)
                .OrderBy(m => m.Signature.Numerator)
                .ThenBy(m => m.Signature.Denominator)
                .ThenBy(m => m.Label ?? string.Empty))
            {
                string key = $"{meter.Signature.Numerator}/{meter.Signature.Denominator}";

                // Extract grouping from meter Label if present
                string? actualGrouping = ExtractGroupingFromLabel(meter.Label);

                // Determine meter type (don't override grouping from label)
                string meterType = DetermineMeterType(meter.Signature.Numerator, meter.Signature.Denominator, out string? defaultGrouping);

                // Use extracted grouping from label, or fall back to default
                string? grouping = actualGrouping ?? defaultGrouping;

                // Build structure display
                string structure = BuildMeterStructure(meter.Signature.Numerator, meter.Signature.Denominator, grouping);

                // Format: (structure) padded to 20 chars, then Type
                string description = $"{structure,-20} {meterType}";

                MetersList.Items.Add(new MeterListItem
                {
                    Key = key,
                    Description = description,
                    Meter = meter
                });
            }

            System.Diagnostics.Debug.WriteLine($"[Explorer] Refreshed meters list: {MetersList.Items.Count} meters with accent data");
        }

        /// <summary>
        /// Extracts the actual grouping pattern from a meter's Label.
        /// Example: "5-4_2plus3" -> "2+3", "7-8_3plus4" -> "3+4"
        /// </summary>
        private static string? ExtractGroupingFromLabel(string? label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return null;

            // Pattern: "n-d_XplusY" or "n-d_XplusYplusZ" etc.
            // Extract everything after the underscore, replace "plus" with "+""
            int underscoreIndex = label.IndexOf('_');
            if (underscoreIndex < 0)
                return null;

            string groupingPart = label.Substring(underscoreIndex + 1);

            // Skip standard/compound labels
            if (groupingPart is "Standard" or "Compound" or "Irregular")
                return null;

            // Convert "2plus3" -> "2+3"
            return groupingPart.Replace("plus", "+");
        }

        private static string BuildMeterDescription(ZyMeter meter)
        {
            int numerator = meter.Signature.Numerator;
            int denominator = meter.Signature.Denominator;

            // Determine meter type and build description
            string meterType = DetermineMeterType(numerator, denominator, out string? grouping);
            string structure = BuildMeterStructure(numerator, denominator, grouping);

            return $"{structure} - {meterType}";
        }

        private static string DetermineMeterType(int numerator, int denominator, out string? grouping)
        {
            grouping = null;

            // Compound meter: numerator divisible by 3, but NOT a single group of 3 (like 3/4)
            if (numerator % 3 == 0 && numerator > 3)
            {
                return "Compound";
            }

            // Simple meter: numerator divisible by 2
            if (numerator % 2 == 0)
            {
                return "Simple";
            }

            // Irregular meter: prime numerators (5, 7, 11, 13)
            if (IsIrregularPrime(numerator))
            {
                grouping = GetLikelyGrouping(numerator);
                return "Irregular";
            }

            // Fallback: covers 3/4, 3/8, etc.
            return "Simple";
        }

        private static bool IsIrregularPrime(int numerator)
        {
            if (numerator <= 1 || numerator > 13)
                return false;
            if (numerator % 2 == 0 || numerator % 3 == 0)
                return false;

            for (int i = 5; i * i <= numerator; i += 2)
            {
                if (numerator % i == 0)
                    return false;
            }
            return true;
        }

        private static string? GetLikelyGrouping(int numerator)
        {
            return numerator switch
            {
                5 => "2+3",
                7 => "3+4",
                11 => "3+4+4",
                13 => "3+3+3+4",
                _ => null
            };
        }

        private static string BuildMeterStructure(int numerator, int denominator, string? grouping)
        {
            if (!string.IsNullOrEmpty(grouping))
            {
                // Irregular meter with explicit grouping from label
                // Example: (2+3) for 5/4, (3+2) for 5/4 (different meter!)
                return $"({grouping})";
            }

            // Compound meter: numerator divisible by 3, but NOT a single group of 3 (like 3/4)
            if (numerator % 3 == 0 && numerator > 3)
            {
                // Show dotted-beat groupings
                // 6/8 = 2 dotted quarters = (2×3)
                // 9/8 = 3 dotted quarters = (3×3)
                // 12/8 = 4 dotted quarters = (4×3)
                int dottedBeats = numerator / 3;
                return $"({dottedBeats}×3)";
            }

            // Simple meter: numerator divisible by 2
            if (numerator % 2 == 0)
            {
                // Binary subdivisions
                if (numerator == 2)
                    return "(2)";
                if (numerator == 4)
                    return "(2×2)";
                if (numerator == 8)
                    return "(2×2×2)";
                if (numerator == 16)
                    return "(2×2×2×2)";

                // General even numbers
                return $"({numerator})";
            }

            // Fallback for odd meters (3/4, etc.)
            return $"({numerator})";
        }

        private void BtnCreateMeter_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new MeterAccentDialog
                {
                    Owner = Window.GetWindow(this)
                };

                if (dialog.ShowDialog() == true && dialog.Result != null)
                {
                    // Meter is already registered in MeterRegistry by the dialog's OnOkClick
                    RefreshMetersList();
                }
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to create meter:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnEditMeter_Click(object sender, RoutedEventArgs e)
        {
            if (MetersList.SelectedItem is not MeterListItem selectedItem)
                return;

            try
            {
                System.Diagnostics.Debug.WriteLine($"[Explorer] Opening edit dialog for meter Id={selectedItem.Meter.Id}");
                System.Diagnostics.Debug.WriteLine($"[Explorer]   Signature: {selectedItem.Meter.Signature}");
                System.Diagnostics.Debug.WriteLine($"[Explorer]   Label: {selectedItem.Meter.Label ?? "(null)"}");
                System.Diagnostics.Debug.WriteLine($"[Explorer]   BeatMap AccentsBySubdivision count: {selectedItem.Meter.BeatMap.AccentsBySubdivision.Count}");

                foreach (var kvp in selectedItem.Meter.BeatMap.AccentsBySubdivision)
                {
                    System.Diagnostics.Debug.WriteLine($"[Explorer]     Subdivision {kvp.Key}: {kvp.Value.Length} accent values");
                }

                var dialog = new MeterAccentDialog(
                    existing: selectedItem.Meter.Signature,
                    existingBeatMap: selectedItem.Meter.BeatMap,
                    meterId: selectedItem.Meter.Id,
                    meterLabel: selectedItem.Meter.Label)
                {
                    Owner = Window.GetWindow(this)
                };

                if (dialog.ShowDialog() == true && dialog.Result != null)
                {
                    // Meter is already updated in MeterRegistry by the dialog's OnOkClick
                    RefreshMetersList();
                }
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to edit meter:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDeleteMeter_Click(object sender, RoutedEventArgs e)
        {
            if (MetersList.SelectedItem is not MeterListItem selectedItem)
                return;

            var result = Zylafaun.Views.Dialogs.HouseMessageBox.Show(
                $"Are you sure you want to delete the meter {selectedItem.Key}?",
                "Confirm Delete",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    _meterRegistry.DeleteMeter(selectedItem.Meter.Id);
                    RefreshMetersList();
                }
                catch (Exception ex)
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to delete meter:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void MetersList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            bool hasSelection = MetersList.SelectedItem != null;

            // Show/hide button text instead of enabling/disabling
            EditButtonText.Text = hasSelection ? "Edit" : "";
            DeleteButtonText.Text = hasSelection ? "Delete" : "";
        }

        private void GeneratorsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (GeneratorsList?.SelectedItem is GeneratorListItem item)
            {
                item.Activate();
            }
        }

        private void OpenDiatonicModalMonophonyStudio()
        {
            try
            {
                var activeComposition = GetActiveComposition();

                bool created = DiatonicModalMonophonyStudioWindow.Instance == null;
                _modalChantStudioWindow = DiatonicModalMonophonyStudioWindow.ShowOrActivate(Window.GetWindow(this), activeComposition);
                if (created)
                {
                    _modalChantStudioWindow.Closed += (_, __) => _modalChantStudioWindow = null;
                }
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Error", ex);
            }
        }

        private void RefreshMelodiesList()
        {
            if (MelodiesList == null) return;

            var composition = GetActiveComposition();
            if (composition == null)
            {
                MelodiesList.ItemsSource = Array.Empty<MelodyListItem>();
                return;
            }

            var items = composition.Resources
                .EnumerateAll()
                .Where(x => x.Kind == ResourceKind.Melody)
                .Select(x => new MelodyListItem
                {
                    Id = x.Id,
                    Version = x.Version,
                    Summary = x.Payload?.ToString() ?? string.Empty,
                    Reference = new ResourceRef(x.Id, x.Kind, x.Version, followLatest: false, label: null)
                })
                .OrderBy(x => x.Id, StringComparer.Ordinal)
                .ThenBy(x => x.Version)
                .ToList();

            MelodiesList.ItemsSource = items;
        }

        private void BtnCreateToneRow_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var composition = GetActiveComposition();
                if (composition == null)
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition is loaded.", "Melodies", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dlg = new ToneRowEditorDialog { Owner = Window.GetWindow(this) };
                if (dlg.ShowDialog() != true)
                    return;

                string id = $"ToneRow_{++_toneRowCounter:000}";
                var reference = composition.RegisterToneRow(id, version: 1, pitchClasses: dlg.ToneRow, label: id);

                RefreshMelodiesList();

                // auto-select the newly created item
                if (MelodiesList?.ItemsSource is IEnumerable<MelodyListItem> items)
                {
                    var match = items.FirstOrDefault(i => string.Equals(i.Id, reference.Id, StringComparison.Ordinal) && i.Version == reference.Version);
                    if (match != null) MelodiesList.SelectedItem = match;
                }
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Melodies", ex);
            }
        }

        private void BtnApplyToneRowToSpan_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var composition = GetActiveComposition();
                if (composition == null)
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition is loaded.", "Melodies", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (MelodiesList?.SelectedItem is not MelodyListItem selected)
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("Select a tone row first.", "Melodies", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var length = GetDefaultSpan(composition);

                var descriptor = new SurfaceSpanDescriptor(
                    id: $"Melody:{selected.Id}",
                    channelIndex: 0,
                    time: length,
                    resourceRefs: new[] { selected.Reference },
                    localParams: new Dictionary<string, object?>(),
                    precedence: PrecedencePolicy.DefaultLocalPrecedence);

                composition.SurfaceSpanStore.Upsert(descriptor);

                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Applied {selected.Id} to span {length}.", "Melodies", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Melodies", ex);
            }
        }
        #endregion
    }
}
