using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// Result returned from MeterAccentDialog when user clicks OK.
    /// </summary>
    public sealed class MeterMapResult
    {
        public TimeSignature Signature { get; init; }
        public BeatMap BeatMap { get; init; } = null!;
        public string Name { get; init; } = string.Empty;
        public MeterType MeterType { get; init; }
        public String? Grouping { get; init; }
    }
    
    /// <summary>
    /// ViewModel for a system meter in the quick-select list.
    /// </summary>
    public class SystemMeterViewModel
    {
        public string Key { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public ZyMeter Meter { get; set; } = null!;
    }

    public partial class MeterAccentDialog : DialogLiteWindow, INotifyPropertyChanged
    {
        private int _numerator;
        private int _denominator;
        private bool _showSystemMeters = true;
        private string? _editingMeterId; // Track the Id of the meter being edited
        
        // Chronon-based constants - matches Zylafaun chronon system
        private const long CHRONONS_PER_WHOLE_NOTE = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        
        // Maximum subdivision denominator supported (256th notes)
        private const int MAX_SUBDIVISION_DENOMINATOR = 256;
        
        private int _displaySubdivision = 256;
        private readonly ObservableCollection<AccentBarViewModel> _accentBars = new();
        private int? _hoveredBarIndex = null;
        private const double BarWidth = 9.0;
        private const double MaxBarWidth = 40.0;
        private const double MinCanvasWidth = 800.0;

        // Actual per-bar width in use. At zoom 1.0 the whole measure is squeezed to fit the visible
        // canvas (never truncated); W + wheel widens it beyond that, revealing a horizontal scrollbar.
        private double _effectiveBarWidth = BarWidth;

        // Bar-width zoom, driven by W + mouse wheel. 1.0 = fit-to-window (the minimum); larger widens.
        private double _barZoom = 1.0;
        
        private int _minAccentLevel = 0;
        private int[] _fullAccentPattern = Array.Empty<int>();
        private int[]? _irregularGrouping;
        private MeterType _currentMeterType = MeterType.Simple;
        
        private readonly ObservableCollection<SystemMeterViewModel> _systemMeters = new();
        private static readonly MeterRegistry _meterRegistry = MeterRegistry.Instance;

        // 9-level color palette (levels 0-8)
        private static readonly Color[] AccentColors = new[]
        {
            Color.FromRgb(0x00, 0x00, 0x00),    // 0: Black
            Color.FromRgb(0x78, 0x05, 0xAD),    // 1: Purple
            Color.FromRgb(0x00, 0x7C, 0xCF),    // 2: Blue
            Color.FromRgb(0x02, 0xB5, 0x9A),    // 3: Cyan
            Color.FromRgb(0x02, 0xBA, 0x1B),    // 4: Green
            Color.FromRgb(0xAA, 0xFF, 0x00),    // 5: Yellow-Green
            Color.FromRgb(0xF8, 0xFF, 0x1F),    // 6: Yellow
            Color.FromRgb(0xFF, 0x6B, 0x21),    // 7: Orange
            Color.FromRgb(0xFF, 0x0A, 0x43)     // 8: Red-Pink
        };

        public MeterAccentDialog(TimeSignature? existing = null, BeatMap? existingBeatMap = null, string? meterId = null, string? meterLabel = null)
        {
            // Initialize to 0 BEFORE InitializeComponent so bindings see empty values
            _numerator = 0;
            _denominator = 0;
            _editingMeterId = meterId;
            
            DataContext = this;
            InitializeComponent();

            LoadSystemMeters();
            ApplyAccentLineOpacityFromSettings();

            if (existing.HasValue)
            {
                _numerator = existing.Value.BeatsPerMeasure;
                _denominator = existing.Value.Denominator;
                ShowSystemMeters = false; // Use property setter, not field assignment
                OnPropertyChanged(nameof(NumeratorText));
                OnPropertyChanged(nameof(DenominatorText));

                System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] Editing existing meter: {_numerator}/{_denominator}, Id={meterId ?? "(new)"}, Label={meterLabel ?? "(none)"}");
                
                // Extract and restore the grouping from the label if it's an irregular meter
                if (!string.IsNullOrWhiteSpace(meterLabel))
                {
                    string? extractedGrouping = ExtractGroupingFromLabel(meterLabel);
                    if (!string.IsNullOrWhiteSpace(extractedGrouping))
                    {
                        // Convert "2+3" to int[] { 2, 3 }
                        var parts = extractedGrouping.Split('+');
                        var grouping = new List<int>();
                        foreach (var part in parts)
                        {
                            if (int.TryParse(part.Trim(), out int value))
                                grouping.Add(value);
                        }
                        if (grouping.Count > 0 && grouping.Sum() == _numerator)
                        {
                            _irregularGrouping = grouping.ToArray();
                            _currentMeterType = MeterType.Irregular;
                            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] Restored irregular grouping: {string.Join("+", _irregularGrouping)}");
                        }
                    }
                }
                
                if (existingBeatMap != null && existingBeatMap.AccentsBySubdivision.Count > 0)
                {
                    System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] BeatMap has {existingBeatMap.AccentsBySubdivision.Count} subdivision level(s)");
                    
                    // Get the highest subdivision level (most detailed pattern)
                    var highestSubdivision = existingBeatMap.AccentsBySubdivision
                        .OrderByDescending(kvp => kvp.Key)
                        .First();
                    
                    System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] Using subdivision level {highestSubdivision.Key} with {highestSubdivision.Value.Length} values");
                    
                    InitializeFromExisting(highestSubdivision.Value);
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] No accent data in BeatMap, user must press Build Map");
                    // start blank; user must press Build Map
                    EditorArea.Visibility = Visibility.Collapsed;
                    OkButton.IsEnabled = false;
                }
            }
            else
            {
                // start with blank meter; user must press Build Map
                EditorArea.Visibility = Visibility.Collapsed;
                OkButton.IsEnabled = false;
            }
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
        
        public ObservableCollection<SystemMeterViewModel> SystemMeters => _systemMeters;
       
       public bool ShowSystemMeters
       {
           get => _showSystemMeters;
           set => SetProperty(ref _showSystemMeters, value);
       }
        
        public ObservableCollection<AccentBarViewModel> AccentBarsCollection => _accentBars;
        
        private void LoadSystemMeters()
        {
            _systemMeters.Clear();
            
            var meters = _meterRegistry.GetAllMeters();
            foreach (var meter in meters.OrderBy(m => m.Signature.Numerator).ThenBy(m => m.Signature.Denominator))
            {
                string key = $"{meter.Signature.Numerator}/{meter.Signature.Denominator}";
                string description = GetMeterDescription(meter.Signature.Numerator, meter.Signature.Denominator);
                
                _systemMeters.Add(new SystemMeterViewModel
                {
                    Key = key,
                    Description = description,
                    Meter = meter
                });
            }
        }
        
        private static string GetMeterDescription(int numerator, int denominator)
        {
            return (numerator, denominator) switch
            {
                (4, 4) => "Common time",
                (3, 4) => "Waltz",
                (6, 8) => "Compound duple",
                (2, 4) => "March",
                (5, 4) => "Quintuple",
                (7, 8) => "Septuple",
                (9, 8) => "Compound triple",
                (12, 8) => "Compound quadruple",
                _ => $"{numerator} over {denominator}"
            };
        }
        
        /// <summary>
        /// Click behavior on the system-meters quick-select list, matching the header label
        /// "Click to View / Shift-Click for Quick Select":
        /// <list type="bullet">
        ///   <item>plain click loads the meter into the accent-bar editor for viewing/tweaking
        ///   (dialog stays open);</item>
        ///   <item>Shift-click quick-selects the meter — accepts and closes immediately.</item>
        /// </list>
        /// </summary>
        private void OnSystemMeterClick(object sender, MouseButtonEventArgs e)
        {
            var selected = FindMeterFromClick(e.OriginalSource as DependencyObject);
            if (selected == null)
                return;

            // Handle the click ourselves so the default ListBox selection churn doesn't fight
            // the view/editor swap.
            e.Handled = true;

            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            if (shift)
                QuickSelectMeter(selected);
            else
                LoadMeterIntoEditor(selected);
        }

        /// <summary>
        /// Walks up the visual tree from the click source to the containing ListBoxItem and
        /// returns its <see cref="SystemMeterViewModel"/>, or null if the click missed a row.
        /// </summary>
        private static SystemMeterViewModel? FindMeterFromClick(DependencyObject? source)
        {
            while (source != null && source is not System.Windows.Controls.ListBoxItem)
                source = VisualTreeHelper.GetParent(source);

            return (source as System.Windows.Controls.ListBoxItem)?.DataContext as SystemMeterViewModel;
        }

        /// <summary>
        /// Shift-click path: accept the chosen system meter and close, preferring its
        /// highest-resolution stored accent pattern.
        /// </summary>
        private void QuickSelectMeter(SystemMeterViewModel selected)
        {
            double[]? accents = HighestResolutionAccents(selected);

            // Set result and close. If no accent data exists, return an empty BeatMap for the signature.
            var signature = selected.Meter.Signature;
            var beatMap = new BeatMap(signature);
            if (accents != null)
            {
                int countsPerBeat = Math.Max(1, accents.Length / Math.Max(1, signature.BeatsPerMeasure));
                // Ensure we store the same pattern resolution if possible.
                beatMap.SetAccents(countsPerBeat, accents);
            }

            Result = new MeterMapResult
            {
                Signature = signature,
                BeatMap = beatMap,
                Name = selected.Meter.Label ?? MeterMapDefinition.GenerateName(signature, MeterType.Simple, grouping: null),
                MeterType = MeterType.Simple,
                Grouping = null
            };

            _editingMeterId = selected.Meter.Id;

            TrySetDialogResult(true);
            Close();
        }

        /// <summary>
        /// Plain-click path: load the chosen system meter into the accent-bar editor so the user
        /// can view (and optionally tweak) its accent map. The dialog stays open; pressing OK then
        /// commits it like editing an existing meter.
        /// </summary>
        private void LoadMeterIntoEditor(SystemMeterViewModel selected)
        {
            var signature = selected.Meter.Signature;

            _editingMeterId = selected.Meter.Id;
            _currentMeterType = MeterType.Simple;
            _irregularGrouping = null;

            // Push the signature into the bound text boxes FIRST. This fires OnTimeSignatureChanged,
            // which clears any in-progress editor — so the accent bars must be (re)built afterward.
            _numerator = signature.BeatsPerMeasure;
            _denominator = signature.Denominator;
            OnPropertyChanged(nameof(NumeratorText));
            OnPropertyChanged(nameof(DenominatorText));

            double[]? accents = HighestResolutionAccents(selected);
            if (accents != null && accents.Length > 0)
            {
                // Rebuilds the accent bars, hides the list, shows the editor, enables OK.
                InitializeFromExisting(accents);
            }
            else
            {
                // No stored pattern — generate one from the signature and show the editor.
                RebuildAccentBars();
                ShowSystemMeters = false;
                SystemMetersArea.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// Returns the highest-resolution accent pattern stored on a system meter, or null if it
        /// carries no accent data.
        /// </summary>
        private static double[]? HighestResolutionAccents(SystemMeterViewModel selected)
        {
            if (selected.Meter.BeatMap.AccentsBySubdivision.Count == 0)
                return null;

            return selected.Meter.BeatMap.AccentsBySubdivision
                .OrderByDescending(kvp => kvp.Key)
                .First().Value;
        }

        public int Numerator
        {
            get => _numerator;
            set => SetProperty(ref _numerator, value);
        }

        private static readonly int[] ValidDenominators = { 1, 2, 4, 8, 16, 32, 64 };

        public int Denominator
        {
            get => _denominator;
            set => SetProperty(ref _denominator, value);
        }
        
       public string NumeratorText
       {
           get => _numerator > 0 ? _numerator.ToString() : string.Empty;
           set
           {
               if (int.TryParse(value, out int num) && num > 0)
               {
                   Numerator = num;
               }
               else if (string.IsNullOrWhiteSpace(value))
               {
                   Numerator = 0;
               }
           }
       }
       
       public string DenominatorText
       {
           get => _denominator > 0 ? _denominator.ToString() : string.Empty;
           set
           {
               if (int.TryParse(value, out int den) && den > 0)
               {
                   Denominator = den;
               }
               else if (string.IsNullOrWhiteSpace(value))
               {
                   Denominator = 0;
               }
           }
       }

        public TimeSignature GetTimeSignature() => new TimeSignature(Numerator, Denominator);

        public BeatMap GetBeatMap()
        {
            var sig = GetTimeSignature();
            var beatMap = new BeatMap(sig);

            int beatsPerMeasure = sig.BeatsPerMeasure;
            if (beatsPerMeasure <= 0)
                return beatMap;

            // Store the full high-resolution accent pattern for editing
            // Convert from 0-8 levels to 0.0-1.0 range
            if (_fullAccentPattern.Length > 0)
            {
                var fullPatternNormalized = new double[_fullAccentPattern.Length];
                for (int i = 0; i < _fullAccentPattern.Length; i++)
                {
                    fullPatternNormalized[i] = _fullAccentPattern[i] / 8.0;
                }
                
                // Calculate the subdivision level for the full pattern
                // _fullAccentPattern.Length is the total subdivisions per measure
                // beatsPerMeasure is the number of beats
                // So subdivisions per beat = _fullAccentPattern.Length / beatsPerMeasure
                int subdivisionsPerBeat = _fullAccentPattern.Length / beatsPerMeasure;
                if (subdivisionsPerBeat > 0)
                {
                    beatMap.SetAccents(subdivisionsPerBeat, fullPatternNormalized);
                }
            }

            // Also create a simplified beat-level view (subdivision level 1)
            var beatLevelAccents = new double[beatsPerMeasure];

            if (_fullAccentPattern.Length > 0)
            {
                // Map high-resolution pattern down to one value per beat
                int positionsPerBeat = _fullAccentPattern.Length / beatsPerMeasure;
                if (positionsPerBeat <= 0) positionsPerBeat = 1;

                for (int beat = 0; beat < beatsPerMeasure; beat++)
                {
                    int start = beat * positionsPerBeat;
                    int end = Math.Min(start + positionsPerBeat, _fullAccentPattern.Length);
                    int maxLevel = 0;
                    for (int i = start; i < end; i++)
                    {
                        if (_fullAccentPattern[i] > maxLevel)
                            maxLevel = _fullAccentPattern[i];
                    }
                    beatLevelAccents[beat] = maxLevel / 8.0;
                }
            }
            else if (_accentBars.Count > 0)
            {
                // Fallback: use visible bars
                int positionsPerBeat = _accentBars.Count / beatsPerMeasure;
                if (positionsPerBeat <= 0) positionsPerBeat = 1;

                for (int beat = 0; beat < beatsPerMeasure; beat++)
                {
                    int start = beat * positionsPerBeat;
                    int end = Math.Min(start + positionsPerBeat, _accentBars.Count);
                    int maxLevel = 0;
                    for (int i = start; i < end; i++)
                    {
                        if (_accentBars[i].Level > maxLevel)
                            maxLevel = _accentBars[i].Level;
                    }
                    beatLevelAccents[beat] = maxLevel / 8.0;
                }
            }
            else
            {
                // No pattern at all; leave BeatMap to generate its own defaults on demand.
                return beatMap;
            }

            beatMap.SetAccents(1, beatLevelAccents);
            return beatMap;
        }

        private void OnTimeSignatureChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            // Hide system meters list when user starts typing
            if (ShowSystemMeters)
            {
                ShowSystemMeters = false;
            }
            
            if (!int.TryParse(NumeratorBox.Text, out var num) || num < 1) return;
            if (!int.TryParse(DenominatorBox.Text, out var den) || den < 1) return;

            if (!ValidDenominators.Contains(den))
            {
                den = ValidDenominators.OrderBy(d => Math.Abs(d - den)).First();
                DenominatorBox.Text = den.ToString();
                return;
            }

            _numerator = num;
            _denominator = den;

            // Clear existing accent map; require explicit Build Map
            _accentBars.Clear();
            _fullAccentPattern = Array.Empty<int>();
            EditorArea.Visibility = Visibility.Collapsed;
            OkButton.IsEnabled = false;
            OkButton.Content = "�";
            OkButton.Foreground = Brushes.DimGray;
        }

        private void OnBuildMapClick(object sender, RoutedEventArgs e)
        {
            AnalyzeTimeSignature();
        }

        private void AnalyzeTimeSignature()
        {
            // No templates - just rebuild accent bars based on meter type
            RebuildAccentBars();
        }

        private void RebuildAccentBars()
        {
            _accentBars.Clear();

            // Determine divisions per measure based on meter type
            _fullAccentPattern = BuildAccentPatternForCurrentMeter();
            _displaySubdivision = _fullAccentPattern.Length;

            int totalPositions = _displaySubdivision;

            int visualIndex = 0;
            for (int i = 0; i < totalPositions; i++)
            {
                int level = i < _fullAccentPattern.Length ? _fullAccentPattern[i] : 0;

                if (level < _minAccentLevel)
                    continue;

                var bar = new AccentBarViewModel(i + 1, level, visualIndex * BarWidth);
                bar.IsLastBar = (i == totalPositions - 1);
                _accentBars.Add(bar);
                visualIndex++;
            }

            RecomputeBarLayout();

            EditorArea.Visibility = Visibility.Visible;
            OkButton.IsEnabled = true;
            OkButton.Content = "OK";
            OkButton.Foreground = Brushes.White;
        }

        /// <summary>
        /// The accent map for the meter now in the editor, as 0–8 levels per 256th-note
        /// position across one measure. The computation lives in
        /// <see cref="MetricAccentMap"/> (ruling D217): this method only classifies the
        /// meter for the dialog's own label, asks the user which grouping an irregular meter
        /// takes, and hands both to that generator.
        /// <para>Until 2026-08-22 the whole computation was private to this dialog — a
        /// second and better accent generator than the hand-written table the rest of the
        /// program read. D217 moved it to the model unchanged so that one map serves
        /// everything; nothing about the pattern the user sees here has changed.</para>
        /// </summary>
        private int[] BuildAccentPatternForCurrentMeter()
        {
            _currentMeterType = MetricAccentMap.Classify(Numerator);

            if (_currentMeterType == MeterType.Irregular && !AskForIrregularGrouping())
                return Array.Empty<int>();   // the user cancelled the grouping choice

            return MetricAccentMap.Build(
                Numerator, Denominator,
                _currentMeterType == MeterType.Irregular ? _irregularGrouping : null);
        }

        /// <summary>
        /// Makes sure <see cref="_irregularGrouping"/> holds a grouping that adds up to the
        /// numerator, asking through <see cref="IrregularGroupingDialog"/> when it does not.
        /// Returns false only when the user cancels that dialog. A grouping already restored
        /// from the meter's label is kept and nothing is asked.
        /// </summary>
        private bool AskForIrregularGrouping()
        {
            if (_irregularGrouping != null && _irregularGrouping.Sum() == Numerator)
                return true;

            var groupings = MetricAccentMap.Groupings(Numerator);
            if (groupings.Count == 0)
                return true;   // nothing to choose; Build falls back to a simple reading

            var dialog = new IrregularGroupingDialog(Numerator, Denominator, groupings.ToList())
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true && dialog.SelectedGrouping != null)
            {
                _irregularGrouping = dialog.SelectedGrouping;
                return true;
            }
            return false;
        }

        private void InitializeFromExisting(double[] existingAccents)
        {
            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] InitializeFromExisting called with {existingAccents.Length} accent values");
            
            _accentBars.Clear();
            _fullAccentPattern = new int[existingAccents.Length];
            
            for (int i = 0; i < existingAccents.Length; i++)
            {
                int level = (int)Math.Round(existingAccents[i] * 8.0);
                level = Math.Clamp(level, 0, 8);
                _fullAccentPattern[i] = level;
                
                var bar = new AccentBarViewModel(i + 1, level, i * BarWidth);
                bar.IsLastBar = (i == existingAccents.Length - 1);
                _accentBars.Add(bar);
            }

            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] Created {_accentBars.Count} accent bars");

            RecomputeBarLayout();

            // CRITICAL: Force property change notification for ShowSystemMeters
            ShowSystemMeters = false;
            
            // Force immediate rendering update
            Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
            
            EditorArea.Visibility = Visibility.Visible;
            SystemMetersArea.Visibility = Visibility.Collapsed; // Explicit collapse
            OkButton.IsEnabled = true;
            OkButton.Content = "OK";
            OkButton.Foreground = Brushes.White;
            
            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] EditorArea visibility set to Visible, OK button enabled");
            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] SystemMetersArea visibility: {SystemMetersArea.Visibility}");
            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] EditorArea visibility: {EditorArea.Visibility}");
            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] AccentBars ItemsControl ItemsSource count: {((System.Collections.ICollection)AccentBars.ItemsSource)?.Count ?? 0}");
            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] AccentMapCanvas ActualWidth: {AccentMapCanvas.ActualWidth}, ActualHeight: {AccentMapCanvas.ActualHeight}");
            
            // Force layout update
            AccentMapCanvas.UpdateLayout();
            EditorArea.UpdateLayout();
            
            System.Diagnostics.Debug.WriteLine($"[MeterAccentDialog] After UpdateLayout - Canvas ActualWidth: {AccentMapCanvas.ActualWidth}, ActualHeight: {AccentMapCanvas.ActualHeight}");
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Bar-width zoom is driven by W + mouse wheel (see OnBarMouseWheel); no key handling needed here.
        }

        private void OnCanvasMouseMove(object sender, MouseEventArgs e)
        {
            var pos = e.GetPosition(AccentMapCanvas);
            int barIndex = (int)Math.Floor(pos.X / _effectiveBarWidth);

            if (barIndex >= 0 && barIndex < _accentBars.Count)
            {
                if (_hoveredBarIndex != barIndex)
                {
                    ClearDelimiterHighlights();
                    _hoveredBarIndex = barIndex;

                    // Frame the hovered bar. Bars carry only a right-edge delimiter, so the bar's
                    // left boundary is the previous bar's right delimiter.
                    _accentBars[barIndex].RightDelimiterHighlighted = true;
                    if (barIndex > 0)
                        _accentBars[barIndex - 1].RightDelimiterHighlighted = true;

                    // Show active bar position, plus the note value of its offset from the downbeat.
                    int position = _accentBars[barIndex].Position;
                    ActiveBarPositionLabel.Text = $"{position}";
                    ActiveBarPositionLabel.Visibility = Visibility.Visible;

                    string noteSymbol = NoteSymbolForPosition(position);
                    NoteSymbolLabel.Text = noteSymbol;
                    // The downbeat has no offset, so it carries no note symbol.
                    NoteSymbolLabel.Visibility = string.IsNullOrEmpty(noteSymbol)
                        ? Visibility.Collapsed
                        : Visibility.Visible;
                }
            }
            else
            {
                ClearDelimiterHighlights();
                _hoveredBarIndex = null;
                ActiveBarPositionLabel.Visibility = Visibility.Collapsed;
                NoteSymbolLabel.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// The note value of a hovered position's offset from the downbeat, in standard notation,
        /// in its most compact form. The grid is a 256th-note lattice (a whole note = 256 units), so
        /// the offset — (position - 1) units — is spelled as a sum of note values, but consecutive
        /// values collapse into a single dotted note: a run of set bits from 2^high down to 2^low is
        /// the note at 2^high with (high - low) augmentation dots. e.g. 3/8 → dotted quarter,
        /// 7/16 → double-dotted quarter, 5/8 → half + eighth. Largest first; the downbeat is empty.
        /// </summary>
        private static string NoteSymbolForPosition(int position)
        {
            int units = position - 1;
            if (units <= 0)
                return string.Empty;                       // downbeat: no offset, no symbol

            string result = string.Empty;
            int bit = 8;                                   // 2^8 = whole ... 2^0 = 256th
            while (bit >= 0)
            {
                if ((units & (1 << bit)) == 0) { bit--; continue; }

                int high = bit;                            // start of a run of consecutive values
                while (bit - 1 >= 0 && (units & (1 << (bit - 1))) != 0)
                    bit--;
                int low = bit;                             // end of the run
                bit--;

                string glyph = NoteGlyph(256 >> high) + new string('.', high - low);
                result += (result.Length > 0 ? " " : string.Empty) + glyph;
            }
            return result;
        }

        /// <summary>Standard-notation glyph for a plain note value (1 = whole … 128 = 128th).</summary>
        private static string NoteGlyph(int denominator) => denominator switch
        {
            1 => "\U0001D15D",     // whole note
            2 => "\U0001D15E",     // half note
            4 => "\U0001D15F",     // quarter note
            8 => "\U0001D160",     // eighth note
            16 => "\U0001D161",    // sixteenth note
            32 => "\U0001D162",    // thirty-second note
            64 => "\U0001D163",    // sixty-fourth note
            _ => "\U0001D164",     // hundred-twenty-eighth note (and finer)
        };

        private void OnCanvasMouseLeave(object sender, MouseEventArgs e)
        {
            ClearDelimiterHighlights();
            _hoveredBarIndex = null;
            ActiveBarPositionLabel.Visibility = Visibility.Collapsed;
            NoteSymbolLabel.Visibility = Visibility.Collapsed;
        }

        private void OnBarMouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is AccentBarViewModel bar)
            {
                bar.LeftDelimiterHighlighted = true;
                bar.RightDelimiterHighlighted = true;
            }
        }

        private void OnBarMouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is AccentBarViewModel bar)
            {
                bar.LeftDelimiterHighlighted = false;
                bar.RightDelimiterHighlighted = false;
            }
        }

        private void ClearDelimiterHighlights()
        {
            foreach (var bar in _accentBars)
            {
                bar.LeftDelimiterHighlighted = false;
                bar.RightDelimiterHighlighted = false;
            }
        }

        private void OnBarMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // W + wheel zooms the bar width. Wheel up widens the bars (a horizontal scrollbar
            // appears to reach the whole measure); wheel down shrinks them back toward the
            // fit-to-window width, but no smaller.
            if (Keyboard.IsKeyDown(Key.W))
            {
                AdjustBarZoom(widen: e.Delta > 0);
                e.Handled = true;
            }
            // Q + wheel pans the track horizontally (consistent with W + wheel for width zoom).
            // Wheel up scrolls toward the start of the measure, wheel down toward the end.
            else if (Keyboard.IsKeyDown(Key.Q))
            {
                double step = Math.Max(_effectiveBarWidth * 3, 24);
                double target = AccentScrollViewer.HorizontalOffset + (e.Delta > 0 ? -step : step);
                AccentScrollViewer.ScrollToHorizontalOffset(target);
                e.Handled = true;
            }
            // Check if Ctrl is pressed for filtering mode
            else if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl))
            {
                // Adjust minimum accent level filter
                if (e.Delta > 0)
                    _minAccentLevel = Math.Min(_minAccentLevel + 1, 8);
                else
                    _minAccentLevel = Math.Max(_minAccentLevel - 1, 0);
                
                RebuildAccentBars();
                e.Handled = true;
            }
            // Check if Shift is pressed for editing mode
            else if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift))
            {
                // Adjust accent level of individual bar
                if (sender is FrameworkElement element && element.DataContext is AccentBarViewModel bar)
                {
                    if (e.Delta > 0)
                        bar.Level = (bar.Level + 1) % 9;
                    else
                        bar.Level = (bar.Level + 8) % 9;

                    e.Handled = true;
                }
            }
            else
            {
                // Normal mode (no modifier): do nothing or show hint
                e.Handled = true;
            }
        }

        /// <summary>Width of the scroll viewport available to the accent map, with fallbacks for
        /// the pre-layout state.</summary>
        private double AvailableWidth()
        {
            double w = AccentScrollViewer.ViewportWidth;
            if (w <= 0) w = AccentScrollViewer.ActualWidth;
            if (w <= 0) w = MinCanvasWidth;
            return w;
        }

        /// <summary>The fit-to-window per-bar width (zoom 1.0): the whole measure squeezed to fill
        /// the viewport, but never wider than the natural <see cref="BarWidth"/> for short meters.</summary>
        private double FitBarWidth()
        {
            if (_accentBars.Count == 0)
                return BarWidth;
            return Math.Min(BarWidth, AvailableWidth() / _accentBars.Count);
        }

        /// <summary>
        /// Recomputes the per-bar width and the canvas extent. At zoom 1.0 the measure is squeezed
        /// to fit the viewport (no horizontal scrollbar); zooming in widens the bars past the
        /// viewport so the ScrollViewer shows a horizontal scrollbar to reach the rest.
        /// </summary>
        private void RecomputeBarLayout()
        {
            if (_accentBars.Count == 0)
                return;

            double fit = FitBarWidth();
            double width = Math.Clamp(fit * _barZoom, fit, MaxBarWidth);
            _effectiveBarWidth = width;

            // Give the canvas an explicit extent so the ScrollViewer knows when to show a scrollbar.
            AccentMapCanvas.Width = width * _accentBars.Count;

            for (int i = 0; i < _accentBars.Count; i++)
            {
                _accentBars[i].Width = width;
                _accentBars[i].CanvasLeft = i * width;
            }
        }

        /// <summary>
        /// Reads the persisted accent-level line opacity from Settings and applies it to the
        /// reference-line overlay. Non-fatal on any failure — the XAML default opacity stands.
        /// </summary>
        private void ApplyAccentLineOpacityFromSettings()
        {
            try
            {
                var settings = new SharedSettingsStore().Load();
                double fraction = Math.Clamp(settings.AccentLevelLineOpacityPercent, 0.0, 100.0) / 100.0;
                if (LevelLinesOverlay != null)
                    LevelLinesOverlay.Opacity = fraction;
            }
            catch
            {
                // Leave the overlay at its XAML default opacity.
            }
        }

        /// <summary>
        /// W + mouse wheel zooms the bar width. Widening pushes the bars past the viewport (a
        /// horizontal scrollbar appears); narrowing shrinks them back toward fit-to-window, no smaller.
        /// </summary>
        private void AdjustBarZoom(bool widen)
        {
            double fit = FitBarWidth();
            if (fit <= 0)
                return;

            double maxZoom = Math.Max(1.0, MaxBarWidth / fit);
            double factor = widen ? 1.25 : 1.0 / 1.25;
            _barZoom = Math.Clamp(_barZoom * factor, 1.0, maxZoom);
            RecomputeBarLayout();
        }

        private void OnScrollViewerSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.WidthChanged)
                RecomputeBarLayout();
        }

        private void OnResetClick(object sender, RoutedEventArgs e)
        {
            // Reset to algorithmically generated pattern
            RebuildAccentBars();
        }

        /// <summary>
        /// Clear: abandon the current edit and return the dialog to its opening state — the
        /// pre-defined system-meters list, no accent editor, empty time signature, OK disabled.
        /// </summary>
        private void OnClearClick(object sender, RoutedEventArgs e)
        {
            // Clear the time signature first; this fires OnTimeSignatureChanged, which returns
            // early on empty input. Because we're in the editor, ShowSystemMeters is already false,
            // so that handler won't fight the list-restore below.
            Numerator = 0;
            Denominator = 0;

            _accentBars.Clear();
            _fullAccentPattern = Array.Empty<int>();
            _minAccentLevel = 0;
            _irregularGrouping = null;
            _currentMeterType = MeterType.Simple;
            _editingMeterId = null;

            EditorArea.Visibility = Visibility.Collapsed;
            ShowSystemMeters = true;
            SystemMetersArea.Visibility = Visibility.Visible;

            OkButton.IsEnabled = false;
            OkButton.Content = "OK";
            OkButton.Foreground = Brushes.White;
        }

        private void OnOkClick(object sender, RoutedEventArgs e) => Accept();

        private void OnCancelClick(object sender, RoutedEventArgs e) => Cancel();

        /// <summary>
        /// Accept path shared by the bottom OK button and the DialogLite chrome's green-check
        /// corner button. Guards on <see cref="OkButton"/> being enabled so the chrome button
        /// can't commit before a map has been built.
        /// </summary>
        protected override void Accept()
        {
            if (!IsVisible || !OkButton.IsEnabled)
                return;

            // Generate the result with auto-generated name
            var signature = GetTimeSignature();
            var beatMap = GetBeatMap();

            // Generate grouping string for irregular meters
            string? grouping = null;
            if (_currentMeterType == MeterType.Irregular && _irregularGrouping != null)
            {
                grouping = string.Join("+", _irregularGrouping);
            }

            // Generate descriptive name
            string name = MeterMapDefinition.GenerateName(signature, _currentMeterType, grouping);

            // Create meter with preserved Id if editing, or new Id if creating
            var meter = new ZyMeter(signature, beatMap, _editingMeterId, name);

            // Register the meter in the system registry.
            // If a duplicate exists, the registry returns the existing meter Id.
            var registeredId = _meterRegistry.RegisterMeter(meter);

            Result = new MeterMapResult
            {
                Signature = signature,
                BeatMap = beatMap,
                Name = name,
                MeterType = _currentMeterType,
                Grouping = grouping
            };

            _editingMeterId = registeredId;

            TrySetDialogResult(true);
            Close();
        }

        protected override void Cancel()
        {
            if (!IsVisible)
                return;

            TrySetDialogResult(false);
            Close();
        }

        /// <summary>
        /// Gets the result to return when dialog completes successfully.
        /// </summary>
        public MeterMapResult? Result { get; private set; }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        
        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;
            field = value;
            OnPropertyChanged(propertyName);
            
            // Update text properties when numeric properties change
            if (propertyName == nameof(Numerator))
                OnPropertyChanged(nameof(NumeratorText));
            else if (propertyName == nameof(Denominator))
                OnPropertyChanged(nameof(DenominatorText));
            
            return true;
        }

        private void OnLegendLevelClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement fe) return;

            if (fe.Tag is string s && int.TryParse(s, out var level))
            {
                _minAccentLevel = Math.Clamp(level, 0, 8);
                RebuildAccentBars();
                e.Handled = true;
            }
            else if (fe.Tag is int i)
            {
                _minAccentLevel = Math.Clamp(i, 0, 8);
                RebuildAccentBars();
                e.Handled = true;
            }
        }
    }

    public class AccentBarViewModel : INotifyPropertyChanged
    {
        private int _level;
        private double _canvasLeft;
        private double _width = 9.0;
        private bool _leftDelimiterHighlighted;
        private bool _rightDelimiterHighlighted;
        private const double TrackHeight = 200.0;
        private const double BarVerticalPadding = 0.0;
        private const double MaxBarHeight = TrackHeight - BarVerticalPadding;
        private const double MinVisibleHeight = 2.0;

        private static readonly string[] LevelColors = new[]
        {
            "#FF000000",  // Level 0 - Black
            "#FF7805AD",  // Level 1 - Purple
            "#FF007CCF",  // Level 2 - Blue
            "#FF02B59A",  // Level 3 - Cyan
            "#FF02BA1B",  // Level 4 - Green
            "#FFAAFF00",  // Level 5 - Yellow-Green
            "#FFF8FF1F",  // Level 6 - Yellow
            "#FFFF6B21",  // Level 7 - Orange
            "#FFFF0A43"   // Level 8 - Red-Pink
        };

        private static readonly Brush DefaultDelimiterBrush;
        private static readonly Brush HighlightDelimiterBrush;

        static AccentBarViewModel()
        {
            var converter = new BrushConverter();
            DefaultDelimiterBrush = (Brush)converter.ConvertFromString("#FF555555")!;
            HighlightDelimiterBrush = (Brush)converter.ConvertFromString("#FFFFFFFF")!;
        }

        public AccentBarViewModel(int position, int level, double canvasLeft)
        {
            Position = position;
            _level = Math.Clamp(level, 0, 8);
            _canvasLeft = canvasLeft;
        }

        public int Position { get; }
        public bool IsLastBar { get; set; }

        /// <summary>Rendered width of the bar cell in device-independent pixels. Set by the
        /// dialog's layout pass so a full measure squeezes to fit the visible canvas.</summary>
        public double Width
        {
            get => _width;
            set
            {
                if (Math.Abs(_width - value) < 0.01) return;
                _width = value;
                OnPropertyChanged();
            }
        }

        public double CanvasLeft
        {
            get => _canvasLeft;
            set
            {
                if (Math.Abs(_canvasLeft - value) < 0.01) return;
                _canvasLeft = value;
                OnPropertyChanged();
            }
        }

        public bool LeftDelimiterHighlighted
        {
            get => _leftDelimiterHighlighted;
            set
            {
                if (_leftDelimiterHighlighted == value) return;
                _leftDelimiterHighlighted = value;
                OnPropertyChanged(nameof(LeftDelimiterBrush));
            }
        }

        public bool RightDelimiterHighlighted
        {
            get => _rightDelimiterHighlighted;
            set
            {
                if (_rightDelimiterHighlighted == value) return;
                _rightDelimiterHighlighted = value;
                OnPropertyChanged(nameof(RightDelimiterBrush));
            }
        }

        public Brush LeftDelimiterBrush => _leftDelimiterHighlighted ? HighlightDelimiterBrush : DefaultDelimiterBrush;
        public Brush RightDelimiterBrush => (_rightDelimiterHighlighted || IsLastBar) ? HighlightDelimiterBrush : DefaultDelimiterBrush;

        public int Level
        {
            get => _level;
            set
            {
                var clamped = Math.Clamp(value, 0, 8);
                if (_level == clamped) return;

                _level = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(BarHeight));
                OnPropertyChanged(nameof(Color));
            }
        }

        public double BarHeight
        {
            get
            {
                var h = (_level / 8.0) * MaxBarHeight;
                if (_level > 0 && h < MinVisibleHeight) h = MinVisibleHeight;
                return h;
            }
        }

        public Brush Color
        {
            get
            {
                var converter = new BrushConverter();
                return (Brush)converter.ConvertFromString(LevelColors[_level])!;
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
