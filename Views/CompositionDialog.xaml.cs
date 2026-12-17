using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Meters;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    public partial class CompositionDialog : DialogLiteWindow, INotifyPropertyChanged
    {
        private readonly MeterMapStore _meterMapStore;
        private MeterMapDefinition? _selectedMeterMap;
        private Composition? _loadedComposition;

        // The three idiom IDs (α, β, γ) of the composition being initialized, and
        // everything each ID stands for: its name, idiom, style, weight, attributes,
        // creation time and computed order. One record per ID, indexed 0 = α, 1 = β,
        // 2 = γ (his order 2026-08-12 — this replaced eleven parallel arrays of length
        // three, which spread one ID's fields across eleven places).
        //
        // On accept this set is copied into the composition's own set, so the three
        // IDs survive the dialog; before 2026-08-12 nothing carried them out and they
        // were discarded when the dialog closed.
        private readonly CompositionIdiomSet _idiomSet = new();

        /// <summary>
        /// The three idiom IDs as this dialog currently holds them. The caller copies
        /// this into the composition once the dialog is accepted.
        /// </summary>
        public CompositionIdiomSet IdiomSet => _idiomSet;

        // Currently selected Idiom slot for display (0, 1, or 2)
        private int _selectedIdiomSlot = 0;

        // Every brush this class shares between its windows is FROZEN (2026-12-03). An
        // unfrozen static brush belongs to the thread that first made it, and a window
        // on any other thread that draws with it brings the program down ("Cannot use a
        // DependencyObject that belongs to a different thread than its parent
        // Freezable"); met when the Idiom button's picture took the highlight brush
        // and the off-screen tests opened this window on more than one thread.
        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        // Button foreground colors for dim (no Idiom) vs bright (Idiom exists)
        private static readonly Brush DimButtonForeground = FrozenBrush(0x55, 0x55, 0x55);
        private static readonly Brush BrightButtonForeground = Brushes.White;
        // Selected button border color
        private static readonly Brush SelectedButtonBorder = FrozenBrush(0x1D, 0xDD, 0xE0);
        // Border for a slot that holds an Idiom but is not the selected slot
        private static readonly Brush AssignedButtonBorder = Brushes.White;
        // Border for an empty slot (its button is disabled)
        private static readonly Brush UnassignedButtonBorder = FrozenBrush(0x55, 0x55, 0x55);

        public ObservableCollection<string> NoteNames { get; } = new(new[]
        {
            // Chromatic with ASCII and custom double symbols
            "C", "C#", "C*", "Db", "D", "D#", "D*", "Eb", "E", "F", "F#", "F*", "Gb", "G", "G#", "G*", "Ab", "A", "A#",
            "A*", "Bb", "B"
        });

        public ObservableCollection<string> ModeNames { get; } = new(System.Enum.GetNames(typeof(ModeName)));
        public ObservableCollection<string> SymbolNames { get; } = new();

        private readonly List<int> _accentPattern = new();

        // Immutable read-only collection for ZySymbol?AttributeSet enum names
        private readonly ObservableCollection<string> _symbolValueTypes = new();
        public ReadOnlyObservableCollection<string> SymbolValueTypes { get; }

        // Initial tempo (BPM) for the composition. No longer user-editable in this dialog;
        // defaults to 120 and is restored from a loaded composition in LoadFromComposition.
        private int _selectedBpm = 120;

        public int SelectedBpm
        {
            get => _selectedBpm;
            set
            {
                if (_selectedBpm == value) return;
                _selectedBpm = value;
                OnPropertyChanged();
            }
        }

        // Tracks whether a loaded composition carried an explicit meter selection.
        private bool _meterSpecified;

        // Build immutable init data from current fields
        public CompositionInitData BuildInitData() => new(
            CompositionTitle,
            Creator,
            SelectedBpm,
            BeatsPerBar,
            BeatUnit,
            Measures,
            Ppq,
            SelectedKeyNote,
            SelectedKeyMode,
            AutoFill: false,
            // Channels left this dialog on 2026-08-14 (D168): they are defined in
            // the sketch window and materialize by instantiation, so the init
            // data carries none.
            SurfaceChannelCount: 0,
            StrictMeasureCount,
            MeterMap: _selectedMeterMap,
            MeterSpecified: _meterSpecified);

        // Rename the data-bound Title to avoid hiding Window.Title (fix CS0108)
        private string _compositionTitle = "Untitled";

        public string CompositionTitle
        {
            get => _compositionTitle;
            set
            {
                if (_compositionTitle == value) return;
                _compositionTitle = value;
                OnPropertyChanged();
            }
        }

        private string _creator = "Anon";

        public string Creator
        {
            get => _creator;
            set
            {
                if (_creator == value) return;
                _creator = value;
                OnPropertyChanged();
            }
        }

        private int _ppq = 480;

        public int Ppq
        {
            get => _ppq;
            set
            {
                if (_ppq == value) return;
                _ppq = value;
                OnPropertyChanged();
            }
        }

        private int _beatsPerBar = 4;

        public int BeatsPerBar
        {
            get => _beatsPerBar;
            set
            {
                if (_beatsPerBar == value) return;
                _beatsPerBar = value;
                OnPropertyChanged();
                EnsureAccentPatternLength(_beatsPerBar);
            }
        }

        private int _beatUnit = 4;

        public int BeatUnit
        {
            get => _beatUnit;
            set
            {
                if (_beatUnit == value) return;
                _beatUnit = value;
                OnPropertyChanged();
            }
        }

        // D494 fourth amendment (his "3b", 2026-11-21): a new piece starts with one bar, not
        // 96; Create Score in the Sketch then makes it the sketch's length. This window shows
        // no bar count and sets none; a piece opened for editing keeps its own.
        private int _measures = 1;

        public int Measures
        {
            get => _measures;
            set
            {
                if (_measures == value) return;
                _measures = value;
                OnPropertyChanged();
            }
        }

        private bool _strictMeasureCount = false;

        public bool StrictMeasureCount
        {
            get => _strictMeasureCount;
            set
            {
                if (_strictMeasureCount == value) return;
                _strictMeasureCount = value;
                OnPropertyChanged();
            }
        }

        private bool _attributesLaneEnabled = true;
        public bool AttributesLaneEnabled
        {
            get => _attributesLaneEnabled;
            set
            {
                if (_attributesLaneEnabled == value) return;
                _attributesLaneEnabled = value;
                OnPropertyChanged();
            }
        }

        private string _selectedKeyNote = "C";

        public string SelectedKeyNote
        {
            get => _selectedKeyNote;
            set
            {
                if (_selectedKeyNote == value) return;
                _selectedKeyNote = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedKey));
            }
        }

        private string _selectedKeyMode = nameof(ModeName.Major);

        public string SelectedKeyMode
        {
            get => _selectedKeyMode;
            set
            {
                if (_selectedKeyMode == value) return;
                _selectedKeyMode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedKey));
            }
        }

        // Compatibility: exposes the combined key name as previously used by MainWindow
        public string SelectedKey => $"{SelectedKeyNote} {SelectedKeyMode}";

        private string _symbolSearchText = string.Empty;

        public string SymbolSearchText
        {
            get => _symbolSearchText;
            set
            {
                if (_symbolSearchText == value) return;
                _symbolSearchText = value;
                OnPropertyChanged();
                UpdateSymbolAutoScroll();
            }
        }

        private string? _selectedSymbol;

        public string? SelectedSymbol
        {
            get => _selectedSymbol;
            set
            {
                if (_selectedSymbol == value) return;
                _selectedSymbol = value;
                OnPropertyChanged();
            }
        }

        private bool _addSymbolMode;
        private bool _addValueMode;
        private bool _awaitingValueType;
        private string? _pendingSymbol;
        private static readonly Brush Cyan = FrozenBrush(0x1D, 0xDD, 0xE0);
        private static readonly Brush Grey = FrozenBrush(0x55, 0x55, 0x55);
        // The Idiom button's picture at rest: white. It shows in the highlight color
        // (Cyan) while the idiom editor's bar is open (D528 fourth amendment, 2026-12-03; until then
        // the "Idiom:" label highlighted instead).
        private static readonly Brush IdiomPictureAtRest = Brushes.White;
        private static readonly Brush Yellow = Brushes.Yellow;

        /// <summary>
        /// Save and Continue's command: it can run only while <see cref="SetupIsComplete"/>,
        /// so the button is greyed until then (D586).
        /// </summary>
        public static readonly RoutedCommand SaveAndContinueCommand = new();

        public CompositionDialog()
        {
            InitializeComponent();

            CommandBindings.Add(new CommandBinding(SaveAndContinueCommand,
                (_, _) => SaveAndContinue(),
                (_, e) => e.CanExecute = SetupIsComplete));
            SaveAndContinueButton.Command = SaveAndContinueCommand;

            // The Voice/Surface channel drawer left this dialog on 2026-08-14
            // (D168): channels are defined from the sketch window's channel
            // drawer, at the division or first-level section that instantiates
            // them, and this dialog no longer defines channels at all.

            // The Attributes drawer content is authored as a sibling of AttributesBar
            // for the same reason (its x:Named children — the attribute list and the
            // idiom creation control — must register in this window's name scope).
            // Relocate it into that bar's drawer here.
            System.Windows.NameScope.SetNameScope(AttributesDrawerContent, System.Windows.NameScope.GetNameScope(this));
            ((System.Windows.Controls.Panel)AttributesDrawerContent.Parent).Children.Remove(AttributesDrawerContent);
            AttributesBar.DrawerContent = AttributesDrawerContent;

            // The Idiom drawer content is authored as a sibling of IdiomBar for the same
            // name-scope reason (its IdiomSpecControl must register in this window's name
            // scope). Relocate it into that bar's drawer here. The bar itself stays hidden
            // until the Idiom button is clicked; once it rolls shut it removes itself.
            System.Windows.NameScope.SetNameScope(IdiomBarContent, System.Windows.NameScope.GetNameScope(this));
            ((System.Windows.Controls.Panel)IdiomBarContent.Parent).Children.Remove(IdiomBarContent);
            IdiomBar.DrawerContent = IdiomBarContent;
            IdiomBar.Closed += IdiomBar_Closed;

            DataContext = this;
            SymbolValueTypes = new ReadOnlyObservableCollection<string>(_symbolValueTypes);

            // Idiom creation control wiring. Place raises Committed (commit into the
            // slot, then roll the bar shut); Cancel abandons and rolls the bar shut,
            // the same as the bar's own chevron.
            IdiomSpecPanel.Committed += IdiomSpecPanel_Committed;
            IdiomSpecPanel.Cancelled += (_, __) => HideIdiomPanel();
            IdiomSpecPanel.AttributeAddRequested += IdiomSpecPanel_AttributeAddRequested;

            // The Attributes bar works in one destination at a time. It rests in the
            // composition's, and returns there once shut, so opening it on its own
            // reads correctly.
            AimAttributesBarAt(CompositionDestination, CompositionAttributeCreateTitle);
            AttributesBar.Closed += (_, __) =>
            {
                // D545: an attribute opened for changing stays in the bar while the bar
                // is rolled shut, and the title goes on saying so.
                AimAttributesBarAt(CompositionDestination,
                    _editingAttribute != null ? CompositionAttributeEditTitle : CompositionAttributeCreateTitle);
                // An idiom's Add made this bar actionable so it could be rolled
                // shut by its own strip; shut again, the gate re-applies.
                UpdateDropBarGates();
            };

            // The attribute-create bar opens from the start (D15 first amendment,
            // 2026-11-19); only an initialized composition shuts it.
            UpdateDropBarGates();

            // The attribute definition control's one submit, "Add attribute to …".
            AttributeDefiner.AttributeDefined += AttributeDefiner_AttributeDefined;

            // The control's OK (after an accepted submit) and Cancel both ask for
            // the drawer to close; rolling the bar shut also re-aims it at the
            // composition through the bar's own Closed handler above. Cancel on an
            // attribute opened for changing (D545) leaves it as it was and ends the
            // change; OK has ended it already, in the submit.
            AttributeDefiner.CloseRequested += (_, __) =>
            {
                if (_editingAttribute != null) EndEditing();
                AttributesBar.IsOpen = false;
            };

            // D545: a click on an attribute in the Global Composition Attributes list
            // opens it in the attribute bar, to be changed.
            CompositionAttributesList.PreviewMouseLeftButtonUp += CompositionAttributesList_Click;

            // The top region's list shows the composition's attributes as they stand —
            // both the ones a loaded composition came with and the ones added here — in
            // the order of every attribute list (D538): by the attribute's own symbol and
            // that symbol's type, then by name. Only the list's view is sorted; the
            // composition keeps its attributes in the order they were added.
            CompositionAttributesList.ItemsSource = new System.Windows.Data.ListCollectionView(_compositionAttributes)
            {
                CustomSort = AttributeClassification.ListOrder,
            };

            // Meter is undefined until a loaded composition supplies one.
            _meterSpecified = false;

            if (DesignerProperties.GetIsInDesignMode(this))
            {
                // Keep designer lightweight: avoid touching disk/services and avoid relying on runtime-only resources.
                _meterMapStore = new MeterMapStore();
                return;
            }

            // Initialize meter map store
            _meterMapStore = new MeterMapStore();

            LoadSymbols();
            LoadSymbolValueTypes();

            // hook mouse-wheel scrolling for remaining listboxes (removed AttributesSymbolList)
            HookListBoxScrolling("SymbolList");
            HookListBoxScrolling("SymbolValuesList");

            EnsureAccentPatternLength(_beatsPerBar);

            // baseline ZySymbol list border
            if (FindName("SymbolListBorder") is Border symBorder)
            {
                symBorder.BorderBrush = Grey;
                symBorder.BorderThickness = new Thickness(1);
            }

            if (FindName("SymbolValuesListBorder") is Border valBorder)
            {
                valBorder.BorderBrush = Grey;
                valBorder.BorderThickness = new Thickness(1);
            }

            Loaded += (_, __) =>
            {
                // Initialize Idiom display: all slots start empty, so all three slot
                // buttons are disabled and none is highlighted.
                UpdateIdiomButtonStates();
            };
        }

        public void LoadFromComposition(Composition composition)
        {
            _loadedComposition = composition;

            CompositionTitle = composition.Title;
            Creator = composition.Creator;

            SelectedBpm = composition.Tempo;
            Ppq = composition.TicksPerQuarterNote;
            Measures = Math.Max(1, composition.Measures?.Count ?? composition.ToInitData().MeasureCount);

            var initData = composition.ToInitData();
            BeatsPerBar = initData.BeatsPerBar;
            BeatUnit = initData.BeatUnit;
            _meterSpecified = initData.MeterSpecified;
            _selectedMeterMap = initData.MeterMap;

            SelectedKeyNote = initData.KeyNote;
            SelectedKeyMode = initData.KeyMode;

            // Seed the composition's attributes so a save writes back what it loaded,
            // plus whatever is added here. The attributes are taken by reference, as the
            // composition holds them. The top region's list shows them: it is bound to
            // this store, so clearing and refilling here refreshes it.
            _compositionAttributes.Clear();
            foreach (var a in composition.Attributes)
                _compositionAttributes.TryAdd(a);

            // The composition's three idiom IDs, so reopening this dialog on it shows
            // the α β γ buttons and weight bars as they were left, and opening an ID
            // loads its record back into the editor. Copied rather than referenced:
            // the dialog's set is its working copy and reaches the composition again
            // only if the dialog is accepted.
            _idiomSet.CopyFrom(composition.Idioms);
            RecalculateIdiomOrders();
            UpdateIdiomButtonStates();

            // This window is now open on an INITIALIZED composition, so D76 applies.
            FreezeInitializedValues();

            // No channel restore: the channel drawer left this dialog on
            // 2026-08-14 (D168). The composition's channels are seen and edited
            // in the sketch window, at the members that instantiate them.
        }

        private static int? TryGetInt(Dictionary<string, object> parameters, string key)
        {
            if (!parameters.TryGetValue(key, out var v) || v is null) return null;
            if (v is int i) return i;
            if (v is long l) return unchecked((int)l);
            if (v is double d) return (int)d;
            if (v is string s && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return parsed;
            return null;
        }

        private static Color? TryGetColor(Dictionary<string, object> parameters, string key)
        {
            if (!parameters.TryGetValue(key, out var v) || v is null) return null;
            if (v is Color c) return c;
            if (v is string s)
            {
                try { return (Color)ColorConverter.ConvertFromString(s.Trim()); } catch { return null; }
            }

            return null;
        }

        private static ClefType? TryGetClefType(Dictionary<string, object> parameters, string key)
        {
            if (!parameters.TryGetValue(key, out var v) || v is null) return null;

            if (v is ClefType ct) return ct;

            if (v is int i && Enum.IsDefined(typeof(ClefType), i))
                return (ClefType)i;

            if (v is long l && Enum.IsDefined(typeof(ClefType), (int)l))
                return (ClefType)(int)l;

            if (v is string s)
            {
                s = s.Trim();
                if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && Enum.IsDefined(typeof(ClefType), parsed))
                    return (ClefType)parsed;
                if (Enum.TryParse<ClefType>(s, ignoreCase: true, out var parsedEnum))
                    return parsedEnum;
            }

            return null;
        }

        /// <summary>
        /// True once Accept has run. Callers read it from the Closed event, because
        /// Window.DialogResult does not survive a modeless Show() — the assignment
        /// throws and TrySetDialogResult swallows it, so the outcome would otherwise
        /// be lost.
        /// </summary>
        public bool WasAccepted { get; private set; }

        // The DialogLite chrome's accept (check) and cancel (X) corner buttons
        // route here, replacing the former in-content OK/Cancel footer buttons.
        // TrySetDialogResult is used so the assignment is safe whether the dialog
        // was shown modally (ShowDialog) or modeless (Show).
        /// <summary>
        /// Asked at the start of Accept (the chrome check button and Save and Continue);
        /// false keeps the dialog open with nothing accepted. The main window sets it for
        /// File ▸ New: the dialog is modeless (A9 first amendment), so the composition it
        /// is to replace can be changed while it stands open, and that is asked about
        /// before it is replaced.
        /// </summary>
        public Func<bool>? BeforeAccept { get; set; }

        /// <summary>
        /// D586 (his order 2026-12-16): "One should not be able to use the Continue button
        /// until an idiom + style is fully specified (and installed if not pre-existing) by
        /// the user. That's the minimum. It did that in a previous run to bad results." True
        /// when the composition has an idiom installed with its style
        /// (<see cref="IdiomSpecControl.IsFullySpecified"/>), or the Idiom bar holds an
        /// installed idiom loaded from System Assets, unchanged and complete, which Save and
        /// Continue installs itself. Always true on a composition already initialized:
        /// nothing in this window can be set there (D76).
        /// </summary>
        internal bool SetupIsComplete =>
            _initializationFrozen
            || Enumerable.Range(0, CompositionIdiomSet.Capacity)
                .Any(slot => _idiomSet.IsAssigned(slot) && IdiomSpecControl.IsFullySpecified(_idiomSet[slot]))
            || EditorHoldsLoadedIdiomReady;

        /// <summary>True while the Idiom bar, open on a new idiom, holds an installed idiom
        /// loaded unchanged and ready to install (D586).</summary>
        private bool EditorHoldsLoadedIdiomReady =>
            IdiomBar.IsOpen && _idiomPanelSlot >= 0 && _idiomPanelIsCreate
            && IdiomSpecPanel.HoldsLoadedIdiomReadyToInstall;

        /// <summary>The corner check button is greyed with Save and Continue (D586).</summary>
        protected override bool CanAccept() => SetupIsComplete;

        protected override void Accept()
        {
            if (!IsVisible) return;

            // D586: an installed idiom loaded into the Idiom bar and not changed there
            // needs no Install; it is installed here. A refusal (its name already taken
            // in this composition) is reported and nothing is accepted.
            if (EditorHoldsLoadedIdiomReady
                && !(IdiomSpecPanel.TryBuildResult() && InstallPanelResult()))
                return;

            if (!SetupIsComplete) return;
            if (BeforeAccept != null && !BeforeAccept()) return;

            if (_loadedComposition != null)
            {
                _loadedComposition.Title = CompositionTitle;
                _loadedComposition.Creator = Creator;
                _loadedComposition.Tempo = SelectedBpm;
                _loadedComposition.TicksPerQuarterNote = Ppq;

                // Safe to write back again: _compositionAttributes is seeded from the
                // composition on load, so this returns what it loaded plus whatever was
                // added here — it cannot wipe what it never read.
                _loadedComposition.Attributes.Clear();
                foreach (var s in GetAttributes())
                    _loadedComposition.Attributes.Add(s);

                // The three idiom IDs, written back for the same reason: this set was
                // seeded from the composition on load, so it returns what it loaded
                // plus whatever was installed here. A caller that also copies the set
                // across after the dialog closes is harmless — the copy replaces.
                _loadedComposition.Idioms.CopyFrom(_idiomSet);
            }

            WasAccepted = true;
            TrySetDialogResult(true);
            Close();
        }

        protected override void Cancel()
        {
            if (!IsVisible) return;
            WasAccepted = false;
            TrySetDialogResult(false);
            Close();
        }

        /// <summary>
        /// Raised after Save and Continue has accepted this setup (the same accept as
        /// the chrome check button) and closed the dialog, with the composition applied
        /// and loaded: the host writes it to a .zycomp file (a file save dialog opens),
        /// keeps it as the current composition, and titles the window with its name.
        /// </summary>
        public event EventHandler? SaveAndContinueRequested;

        /// <summary>
        /// Save and Continue: accepts this setup — the same accept as the chrome check
        /// button, which closes the dialog and (through the host's Closed handling)
        /// applies the setup and loads the composition — then asks the host to write it
        /// to a composition file and keep it as the current composition.
        /// </summary>
        private void SaveAndContinue()
        {
            Accept();
            if (WasAccepted) SaveAndContinueRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The in-dialog Cancel: the same as the chrome X.</summary>
        private void DialogCancelButton_Click(object sender, RoutedEventArgs e) => Cancel();

        private void EnsureAccentPatternLength(int beats)
        {
            beats = Math.Max(1, beats);

            while (_accentPattern.Count < beats)
            {
                _accentPattern.Add(_accentPattern.Count == 0 ? 5 : 0);
            }

            if (_accentPattern.Count > beats)
            {
                _accentPattern.RemoveRange(beats, _accentPattern.Count - beats);
            }
        }

        private void HookListBoxScrolling(string name)
        {
            if (FindName(name) is ListBox lb)
            {
                lb.PreviewMouseWheel += ListBox_PreviewMouseWheel;
                ScrollViewer.SetVerticalScrollBarVisibility(lb, ScrollBarVisibility.Hidden);
                ScrollViewer.SetHorizontalScrollBarVisibility(lb, ScrollBarVisibility.Hidden);
            }
        }

        private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T t)
                    return t;
                var result = FindDescendant<T>(child);
                if (result != null)
                    return result;
            }

            return null;
        }

        private void ListBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is not ListBox lb) return;
            var sv = FindDescendant<ScrollViewer>(lb);
            if (sv == null) return;

            if (e.Delta > 0)
                sv.LineUp();
            else if (e.Delta < 0)
                sv.LineDown();

            e.Handled = true;
        }


        private void SymbolValuesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_addValueMode || !_awaitingValueType || string.IsNullOrEmpty(_pendingSymbol)) return;
            if (sender is not ListBox lb) return;
            var typeName = lb.SelectedItem as string;
            if (string.IsNullOrEmpty(typeName)) return;

            if (!TryPromptForValue(typeName, out string displayText)) return; // user cancelled or invalid

            // Add ZySymbol:value display to attributes symbolic value list
            if (FindName("AttributesSymbolicValueList") is ListBox dest)
            {
                dest.Items.Add($"{_pendingSymbol}: {displayText}");
            }

            // Reset back to picking more symbols
            _awaitingValueType = false;
            _pendingSymbol = null;
            UpdateHighlights();
            if (FindName("SymbolList") is Control c2) c2.Focus();
        }

        private void LoadSymbols()
        {
            SymbolNames.Clear();
            // Show all ZySymbols including Undefined and LASTSYMBOL as requested
            foreach (var n in System.Enum.GetNames(typeof(ZySymbol)))
            {
                // Range sentinels are section boundaries, not choosable symbols.
                if (ZySymbolGroups.IsSentinel(n)) continue;
                SymbolNames.Add(n);
            }
        }

        private void LoadSymbolValueTypes()
        {
            _symbolValueTypes.Clear();
            // Value types removed - ZySymbol is now just an enum without type metadata
            // If needed, add basic types manually
            _symbolValueTypes.Add("Integer");
            _symbolValueTypes.Add("FloatingPoint");
            _symbolValueTypes.Add("Boolean");
            _symbolValueTypes.Add("String");
        }
        private void UpdateSymbolAutoScroll()
        {
            if (SymbolNames.Count == 0) return;
            var text = SymbolSearchText ?? string.Empty;
            if (string.IsNullOrEmpty(text)) return;
            // exact prefix match first
            var index = SymbolNames.TakeWhile(n => !n.StartsWith(text, System.StringComparison.OrdinalIgnoreCase))
                .Count();
            if (index >= SymbolNames.Count)
            {
                // closest match: binary-like next higher by alphabetical order
                var sorted = SymbolNames.OrderBy(n => n).ToList();
                var candidate =
                    sorted.FirstOrDefault(n => string.Compare(n, text, true, CultureInfo.InvariantCulture) >= 0) ??
                    sorted.Last();
                index = SymbolNames.IndexOf(candidate);
            }

            SelectedSymbol = SymbolNames[index];
            if (FindName("SymbolList") is ListBox lb)
            {
                lb.SelectedIndex = index;
                lb.UpdateLayout();
                // bring to top by scrolling previous items count lines
                if (FindDescendant<ScrollViewer>(lb) is ScrollViewer sv)
                {
                    // Using item-based scroll
                    sv.ScrollToTop();
                    for (int i = 0; i < index; i++) sv.LineDown();
                }
                else
                {
                    lb.ScrollIntoView(lb.SelectedItem);
                }
            }
        }


        private void IdiomButton_Click(object sender, RoutedEventArgs e)
        {
            // Create a new Idiom whenever a free ID remains — the creation control
            // resolves the final ID (user-chosen, or first free at OK). This button
            // only creates, never edits (editing is reached through the slot buttons
            // α β γ); with all three IDs taken it reports that no slot is left.
            int freeSlot = _idiomSet.FirstFreeId;
            if (freeSlot < 0)
            {
                MessageBoxLite.Show(
                    "All three idiom IDs (α, β, γ) are in use — there are no slots left. " +
                    "You can go back and clear an existing idiom to free its ID.",
                    "No Free Idiom ID",
                    this);
                return;
            }

            CreateIdiomInSlot(freeSlot);
        }

        // The slot the inline Idiom panel is currently editing, and whether this is a
        // fresh creation (so the commit stamps a new creation time). -1 = panel closed.
        private int _idiomPanelSlot = -1;
        private bool _idiomPanelIsCreate;

        /// <summary>
        /// Opens the inline Idiom specification panel to create a new Idiom. The slot
        /// passed here is only the provisional target; the panel's ResultSlot (the ID
        /// the user chose, or the first free ID) decides where the commit lands.
        /// </summary>
        private void CreateIdiomInSlot(int slot)
        {
            _idiomPanelSlot = slot;
            _idiomPanelIsCreate = true;
            _idiomAsInstalledAtOpen = null;
            IdiomSpecPanel.Open(initial: null, slotAssigned: SlotAssignments());
            IdiomSpecPanel.SetReadOnly(_initializationFrozen);
            ShowIdiomPanel();
        }

        /// <summary>
        /// Opens the inline Idiom specification panel to edit the Idiom in the slot.
        /// </summary>
        private void OpenIdiomForEditing(int slot)
        {
            var record = _idiomSet[slot];
            if (!record.IsAssigned) return;

            _idiomPanelSlot = slot;
            _idiomPanelIsCreate = false;
            // The idiom as it stands installed, before anything is changed: what its
            // own record in System Assets holds, if this idiom wrote one (D576).
            _idiomAsInstalledAtOpen = Services.IdiomAsset.From(
                record, IdiomSpecControl.BaseIdiomNameFor(record.Idiom!.SystemKind));
            IdiomSpecPanel.Open(
                initial: record.Idiom,
                existingName: record.StyleName,
                existingWeight: record.Weight,
                slotAssigned: SlotAssignments(),
                editSlot: slot,
                // This idiom's own attributes, so opening it again shows what was put
                // on it rather than an empty list.
                attributes: record.Attributes,
                // The user's own readable name for this ID, put back in the Name box
                // it was typed into (his order 2026-08-12).
                existingDefinitionName: record.Name);
            // On an initialized composition this opens to be READ, not edited (D76).
            IdiomSpecPanel.SetReadOnly(_initializationFrozen);
            ShowIdiomPanel();
        }

        /// <summary>
        /// Reveals the Idiom drop bar (above the Attributes bar) and rolls its drawer
        /// open, showing the idiom creation control.
        /// </summary>
        private void ShowIdiomPanel()
        {
            IdiomBar.Visibility = Visibility.Visible;
            // Force a layout pass so the freshly-shown bar has a real width before the
            // open animation measures its content height.
            IdiomBar.UpdateLayout();
            IdiomBar.IsOpen = true;
            // The Idiom button's picture highlights while the editor is open, in step
            // with the highlighted word on the bar's own title (D528 fourth amendment). Its border
            // stays white.
            IdiomButtonPicture.Fill = Cyan;
        }

        /// <summary>
        /// Rolls the Idiom drop bar shut and clears the pending-edit state. The chevron
        /// rolls up and, once the close finishes, <see cref="IdiomBar_Closed"/> removes
        /// the bar from view.
        /// </summary>
        private void HideIdiomPanel()
        {
            if (IdiomBar.IsOpen)
            {
                // Animated close; IdiomBar_Closed finishes hiding the bar and resets state.
                IdiomBar.IsOpen = false;
            }
            else
            {
                IdiomBar.Visibility = Visibility.Collapsed;
                _idiomPanelSlot = -1;
                IdiomButtonPicture.Fill = IdiomPictureAtRest;
            }
        }

        /// <summary>
        /// After the Idiom bar has rolled shut (chevron up), take it out of view. Fires
        /// whether it was closed by its own chevron, the control's Cancel, or a
        /// successful Place.
        /// </summary>
        private void IdiomBar_Closed(object? sender, EventArgs e)
        {
            IdiomBar.Visibility = Visibility.Collapsed;
            _idiomPanelSlot = -1;
            // The button picture's highlight follows the editor: bar shut, picture
            // back to white.
            IdiomButtonPicture.Fill = IdiomPictureAtRest;
            // An idiom loaded in the bar no longer counts toward Save and Continue (D586).
            CommandManager.InvalidateRequerySuggested();
        }

        // The Attributes drop bar's title names both the scope it is working in and
        // whether it is making a new attribute or changing an existing one. Changing is
        // reachable for the composition's own attributes since D545 (2026-11-24): a click
        // in the Global Composition Attributes list.
        private const string CompositionAttributeCreateTitle = "Composition Attributes Create";
        private const string CompositionAttributeEditTitle = "Composition Attributes Edit";
        private const string IdiomAttributeCreateTitle = "Idiom Attribute Create";

        /// <summary>The submit button's caption while an attribute is open for changing
        /// (D545), as on the Sketch's window for a placed attribute.</summary>
        private const string ApplyChangesCaption = "Apply the changes";

        // The two places this dialog can put a finished attribute. The name is what the
        // definition control's submit button says ("Add attribute to Composition"), and
        // it is what tells this dialog which place a submit meant.
        private const string CompositionDestination = "Composition";
        private const string IdiomDestination = "Idiom";

        /// <summary>
        /// True once this window has been opened on a composition that already exists.
        /// D76 (2026-08-01): "Once an initialization is done, it's fixed… So much
        /// depends on it that resetting any of its values would be pretty much like
        /// starting over." D77 the same day excepted the Length; the Length left this
        /// window on 2026-11-22 (D74 first amendment), so there is no exception now.
        /// </summary>
        private bool _initializationFrozen;

        /// <summary>
        /// True when this window was opened on a composition that already exists, so
        /// D76 froze every value it sets. A caller MUST NOT apply structural init data
        /// to the composition in that case: nothing can have changed, and
        /// <see cref="Composition.ApplyInitData"/> rebuilds the channel table and
        /// empties the measure list whenever it is handed a channel blueprint —
        /// which every reopen path hands it — so applying it would destroy the score
        /// to write back values identical to the ones already there.
        /// </summary>
        public bool IsInitializationFrozen => _initializationFrozen;

        /// <summary>
        /// Applies D76 to a window opened on an initialized composition: every value
        /// it sets is shown but takes no edits.
        /// <para>
        /// The freeze SHOWS rather than hides. Text boxes go read-only instead of
        /// disabled so their text stays crisp; a surface whose only purpose is to
        /// create something is closed, while a surface that also DISPLAYS what was set
        /// stays open with its editing controls dead. That is what makes reopening
        /// worth doing at all — the window is how the user looks at what a composition
        /// was built on.
        /// </para>
        /// <para>
        /// Half of D76's list needs nothing done: tempo, PPQ, meter, key and the
        /// measure count have had NO controls in this window since earlier
        /// restructures. They travel from the loaded composition through
        /// <see cref="BuildInitData"/> and back unchanged, so there is nothing to
        /// freeze. What follows is the whole of what this window can still edit.
        /// </para>
        /// </summary>
        private void FreezeInitializedValues()
        {
            _initializationFrozen = true;

            // Title and Author: readable and selectable, not editable.
            TitleTextBox.IsReadOnly = true;
            CreatorTextBox.IsReadOnly = true;
            SetFrozenTip(TitleTextBox, "Title");
            SetFrozenTip(CreatorTextBox, "Author");

            // Idioms: no new one. The α β γ buttons stay live so an installed idiom
            // can still be OPENED and read; the editor itself opens read-only, which
            // is applied wherever this dialog opens it.
            IdiomButton.IsEnabled = false;

            // Attributes: the bar's drawer is a creation surface only, so it is shut
            // rather than opened onto dead controls. The composition's attributes stay
            // visible in the Global Composition Attributes list above it, which was
            // already read-only.
            AttributesBar.IsActionable = false;
            AddCompositionAttributeButton.Visibility = Visibility.Collapsed;

            // Channels: nothing to freeze here since 2026-08-14 (D168) — the
            // channel drawer lives in the sketch window now, where channels stay
            // editable by design (Add/EDIT Channels at their owning member).
        }

        /// <summary>
        /// The help card a frozen lane carries, naming the lane so the card says
        /// which value it is talking about.
        /// </summary>
        private static void SetFrozenTip(DependencyObject control, string laneName)
        {
            Help.HelpCard.SetTitle(control, $"{laneName} — fixed");
            // One sentence (D291 first amendment, his notes of 2026-12-06: a card is for
            // the user and is not a treatise). The reasons it once gave are not card text.
            Help.HelpCard.SetText(control,
                $"The {laneName} was set when this composition was initialized and cannot be changed.");
        }

        /// <summary>
        /// Points the Attributes drop bar at one destination: its title says what is
        /// being made, and the definition control's submit button names the same place.
        /// </summary>
        private void AimAttributesBarAt(string destination, string title)
        {
            AttributesBar.Title = title;
            AttributeDefiner.DestinationName = destination;
        }

        /// <summary>
        /// The attribute-create bar can be opened at any time before the composition
        /// is initialized: the wait for an idiom (D15) was lifted on 2026-11-19 (D15
        /// first amendment), there having been no way to give the composition a
        /// global attribute before an idiom existed. (The channel bar the old gate
        /// also reached left for the sketch window on 2026-08-14, D168.)
        /// </summary>
        private void UpdateDropBarGates()
        {
            // The attributes bar's drawer is a creation surface and nothing else —
            // the composition's attributes are shown in the always-visible list above
            // it — so a frozen composition closes it outright rather than opening it
            // onto controls that cannot act.
            if (!AttributesBar.IsOpen)
                AttributesBar.IsActionable = !_initializationFrozen;
            AddCompositionAttributeButton.Visibility =
                _initializationFrozen ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>
        /// The "+" on the Global Attributes caption: opens the attribute-create bar
        /// aimed at the composition, or rolls it shut if it already stands open for
        /// the composition. While the bar is open for an idiom the button does
        /// nothing, so an idiom attribute in progress is not re-aimed under the hand.
        /// </summary>
        private void AddCompositionAttributeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_initializationFrozen) return;
            if (AttributesBar.IsOpen)
            {
                if (AttributeDefiner.DestinationName == CompositionDestination)
                    AttributesBar.IsOpen = false;
                return;
            }
            // D545: the "+" begins a new attribute, so an attribute held open for
            // changing is left first, asking when it has changes not applied.
            if (!LeaveEditing("begin a new attribute")) return;
            AimAttributesBarAt(CompositionDestination, CompositionAttributeCreateTitle);
            AttributesBar.IsActionable = true;
            AttributesBar.IsOpen = true;
        }

        /// <summary>
        /// The idiom control's Add button asks for an attribute: open the Attributes drop
        /// bar, aimed at the idiom being edited rather than at the composition.
        /// </summary>
        private void IdiomSpecPanel_AttributeAddRequested(object? sender, EventArgs e)
        {
            // D545: a composition attribute held open for changing is left first.
            if (!LeaveEditing("begin an attribute for the idiom")) return;
            AimAttributesBarAt(IdiomDestination, IdiomAttributeCreateTitle);
            // This path runs before any idiom is defined, so the bar may be gated
            // shut: make it actionable for the idiom flow (its strip can then also
            // roll it shut). The Closed handler re-applies the gate.
            AttributesBar.IsActionable = true;
            AttributesBar.IsOpen = true;
        }

        /// <summary>
        /// Commits the panel's result into its resolved ID (the Place button). On
        /// success the Idiom bar rolls shut — the idiom, with whatever attributes were
        /// staged on it, is placed.
        /// </summary>
        private void IdiomSpecPanel_Committed(object? sender, EventArgs e) => InstallPanelResult();

        /// <summary>
        /// Installs the idiom the panel has built (its <see cref="IdiomSpecControl.Result"/>)
        /// into its ID, as Install does. False, with the reason shown, when it is refused.
        /// Save and Continue calls it too, for an installed idiom loaded unchanged (D586).
        /// </summary>
        private bool InstallPanelResult()
        {
            if (_idiomPanelSlot < 0 || IdiomSpecPanel.Result is null)
            {
                return false;
            }

            // The panel resolves the target ID: the user's chosen free ID (or the
            // first free ID when none was chosen) for a create; the idiom's own
            // fixed slot for an edit.
            int slot = IdiomSpecPanel.ResultSlot;
            if (slot is < 0 or > 2)
            {
                return false;
            }

            // The typed NAME is what must be distinct (his ruling 2026-08-12): "the
            // typed Name becomes the identifier that must be distinct, otherwise, we
            // can't distinguish among styles that have been given distinct attributes
            // some of which can alter a style." The STYLE name lost that job in the
            // same breath — two IDs may carry the same base idiom and the same style,
            // differing in their names, weights and attributes, which is the case the
            // Name box exists to serve.
            //
            // A name is required as well as distinct: a blank identifier distinguishes
            // nothing, and two blanks would be the same identifier twice. Both refusals
            // leave the editor open so the name can be corrected and Install pressed
            // again.
            string definitionName = IdiomSpecPanel.DefinitionName.Trim();
            if (definitionName.Length == 0)
            {
                MessageBoxLite.Show(
                    "This idiom needs a name. Type one in the Name box at the top of the idiom lanes.\n\n" +
                    "The name is what tells this idiom apart from the others in this composition: a style can be " +
                    "tweaked by the attributes put on it, so the base idiom and the style name alone are not enough " +
                    "to tell two idioms apart.",
                    "Idiom Needs a Name",
                    this);
                return false;
            }

            for (int other = 0; other < CompositionIdiomSet.Capacity; other++)
            {
                if (other == slot || !_idiomSet.IsAssigned(other)) continue;

                if (string.Equals(_idiomSet[other].Name, definitionName, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBoxLite.Show(
                        $"This composition already has an idiom named \"{definitionName}\" (ID {SlotIdLetter(other)}). " +
                        "Give this one a different name.\n\n" +
                        "Two idioms may share a base idiom and a style — that is what the name is for — but the name " +
                        "itself has to differ, since it is what tells them apart.",
                        "Duplicate Idiom Name",
                        this);
                    return false;
                }
            }

            // A name System Assets already holds for a different idiom: nothing is
            // installed until the user replaces the old record or changes the name
            // (D576 fourth amendment).
            if (!SystemAssetsNameMayStand(definitionName, slot))
            {
                IdiomSpecPanel.FocusNameBox();
                return false;
            }

            var record = _idiomSet[slot];

            // The commit is what resolves WHICH ID a created idiom lands in. A create
            // staged its attributes on the control's own scratch store (adds happen
            // before Place now); carry them into this ID's store, then point the
            // control at that store. An edit is already on the ID's store, and the
            // guard keeps the copy from reading the store it writes.
            _idiomPanelSlot = slot;
            var slotStore = record.Attributes;
            if (!ReferenceEquals(IdiomSpecPanel.StagedAttributes, slotStore))
            {
                foreach (var staged in IdiomSpecPanel.StagedAttributes.ToList())
                    slotStore.TryAdd(staged);
                IdiomSpecPanel.UseAttributeStore(slotStore);
            }

            record.Idiom = IdiomSpecPanel.Result;
            record.Name = definitionName;
            record.StyleName = IdiomSpecPanel.StyleName;
            record.Weight = IdiomSpecPanel.AlephWeight;
            if (_idiomPanelIsCreate)
            {
                record.CreatedAt = DateTime.UtcNow;
            }
            record.OriginLocked = IdiomSpecPanel.IsOriginConstant;
            record.SequenceLocked = IdiomSpecPanel.IsSequenceLocked;
            record.AttributesCount = IdiomSpecPanel.AttributesCount;
            record.SequenceText = IdiomSpecPanel.SequenceText;
            record.OriginText = IdiomSpecPanel.OriginText;

            RecalculateIdiomOrders();
            UpdateIdiomButtonStates();
            SelectIdiomSlot(slot);

            // Installed: recorded in System Assets under its name (D576).
            RecordIdiomInSystemAssets(record);

            // An idiom now exists: the other drop bars unlock.
            UpdateDropBarGates();

            // Placed: the bar rolls shut. Reopening the slot's button edits the idiom
            // again, attributes included.
            HideIdiomPanel();

            // Save and Continue may now be enabled (D586).
            CommandManager.InvalidateRequerySuggested();
            return true;
        }

        /// <summary>
        /// The idiom opened for changing, in its System Assets form, as it stood when
        /// the editor opened; null while a new idiom is being created.
        /// </summary>
        private Services.IdiomAsset? _idiomAsInstalledAtOpen;

        /// <summary>
        /// Answers the question <see cref="SystemAssetsNameMayStand"/> asks without a
        /// window: true is Replace It, false is Change the Name. For the tests.
        /// </summary>
        internal Func<string, bool>? ReplaceIdiomAssetAskOverride { get; set; }

        /// <summary>
        /// D576 fourth amendment (his order 2026-12-17: "If it has the same name and
        /// differs, it shouldn't be installed. The user should be taken back to change the
        /// name or to accept the replacement of the existing one with the one currently
        /// just defined."). Asked BEFORE the idiom is installed. True when the idiom about
        /// to be installed may go into System Assets under <paramref name="name"/>: no
        /// record stands under that name; or the record there is this same idiom; or it is
        /// this idiom's own earlier record (it equals the idiom as it stood when the editor
        /// opened on it); or the user pressed Replace It. False when the user pressed
        /// Change the Name, or closed the question: nothing is installed and the bar stays
        /// open on the Name box. Nothing of his is discarded unasked (D212).
        /// </summary>
        private bool SystemAssetsNameMayStand(string name, int slot)
        {
            var result = IdiomSpecPanel.Result;
            if (result is null) return true;

            var standing = Services.IdiomAssetRegistry.Instance.Get(name);
            if (standing is null) return true;

            var wouldBe = new Services.IdiomAsset
            {
                Name = name,
                IdiomName = IdiomSpecControl.BaseIdiomNameFor(result.SystemKind),
                Idiom = Services.Serialization.CompositionMapper.ToDto(result),
                StyleName = IdiomSpecPanel.StyleName,
                Weight = IdiomSpecPanel.AlephWeight,
                Attributes = [.. AttributesOnInstall(slot).Select(Services.Serialization.CompositionMapper.ToDto)],
            };
            if (standing.SameContentAs(wouldBe) || standing.SameContentAs(_idiomAsInstalledAtOpen))
                return true;

            string question =
                $"System Assets already holds a different idiom named \"{name}\".\n\n" +
                "Replace It puts this idiom there in place of the old one, and installs it. " +
                "Change the Name takes you back to the Name box; nothing is installed.";
            return ReplaceIdiomAssetAskOverride?.Invoke(question)
                ?? MessageBoxLite.ShowConfirmOverride(
                    question, "Name Already in System Assets", this,
                    overrideButtonText: "Replace It", cancelButtonText: "Change the Name");
        }

        /// <summary>
        /// The attributes the idiom ID will hold once <see cref="InstallPanelResult"/> has
        /// carried the editor's staged attributes into it: the ID's own, then each staged
        /// one whose name the ID does not hold yet (as <see cref="Models.Sketch.AttributeIndex.TryAdd"/>).
        /// </summary>
        private IEnumerable<Models.Sketch.ZyAttribute> AttributesOnInstall(int slot)
        {
            var slotStore = _idiomSet[slot].Attributes;
            var staged = IdiomSpecPanel.StagedAttributes;
            if (ReferenceEquals(staged, slotStore)) return slotStore.ToList();

            var all = slotStore.ToList();
            foreach (var attribute in staged)
            {
                if (attribute is null || string.IsNullOrWhiteSpace(attribute.Name)) continue;
                if (all.Any(a => string.Equals(a.Name, attribute.Name, StringComparison.OrdinalIgnoreCase))) continue;
                all.Add(attribute);
            }
            return all;
        }

        /// <summary>
        /// D576 (his order 2026-12-12: "When we install an idiom, it should be recorded
        /// in system assets"): writes the idiom just installed into the store of system
        /// idioms, under its name. Whether a record standing under that name may be
        /// replaced was settled before the install (<see cref="SystemAssetsNameMayStand"/>).
        /// </summary>
        private void RecordIdiomInSystemAssets(IdiomIdRecord record)
        {
            if (record.Idiom is null) return;

            var asset = Services.IdiomAsset.From(
                record, IdiomSpecControl.BaseIdiomNameFor(record.Idiom.SystemKind));
            var store = Services.IdiomAssetRegistry.Instance;
            if (store.Get(asset.Name)?.SameContentAs(asset) == true) return;

            store.Record(asset);
        }

        /// <summary>
        /// One flag per idiom slot: true when the slot holds an Idiom. Passed to the
        /// idiom creation control so its Idiom ID buttons can disable assigned slots.
        /// </summary>
        private bool[] SlotAssignments() => _idiomSet.AssignmentFlags();

        /// <summary>The ID letter shown to the user for an idiom slot.</summary>
        private static string SlotIdLetter(int slot) => CompositionIdiomSet.IdLetterFor(slot);

        /// <summary>
        /// Recalculates Idiom orders based on weights and creation times.
        /// Highest weight = Order 1 (dominant). Ties broken by creation time (earlier = higher precedence).
        /// </summary>
        private void RecalculateIdiomOrders() => _idiomSet.RecalculateOrders();

        private void IdiomButton1_Click(object sender, RoutedEventArgs e) => HandleNumberedIdiomButtonClick(0);
        private void IdiomButton2_Click(object sender, RoutedEventArgs e) => HandleNumberedIdiomButtonClick(1);
        private void IdiomButton3_Click(object sender, RoutedEventArgs e) => HandleNumberedIdiomButtonClick(2);

        /// <summary>
        /// Handles click on an Idiom slot button (α β γ). The button is only enabled
        /// while its slot holds an Idiom, so a click selects the slot and opens that
        /// Idiom for editing; a click while THAT idiom is the one in the editor closes
        /// the editor instead (D437).
        /// </summary>
        private void HandleNumberedIdiomButtonClick(int slot)
        {
            // Always select the slot first
            SelectIdiomSlot(slot);

            if (!_idiomSet.IsAssigned(slot)) return;

            // The editor is open on this very idiom: the same button rolls it shut, the
            // close the bar's own chevron makes (anything not installed is let go).
            if (IdiomBar.IsOpen && _idiomPanelSlot == slot && !_idiomPanelIsCreate)
            {
                HideIdiomPanel();
                return;
            }

            OpenIdiomForEditing(slot);
        }

        /// <summary>
        /// Selects an Idiom slot and updates the display control and button states.
        /// </summary>
        private void SelectIdiomSlot(int slot)
        {
            _selectedIdiomSlot = slot;

            // Update button selection visuals
            UpdateIdiomButtonSelection();
        }


        /// <summary>
        /// Updates the border of each Idiom slot button (α β γ): highlight (cyan) when
        /// its slot holds an Idiom and is the selected slot, white when its slot holds
        /// an Idiom but is not selected, grey when its slot is empty (the button is
        /// disabled then — an empty slot is never highlighted).
        /// </summary>
        private void UpdateIdiomButtonSelection()
        {
            UpdateIdiomButtonBorder(IdiomButton1, 0);
            UpdateIdiomButtonBorder(IdiomButton2, 1);
            UpdateIdiomButtonBorder(IdiomButton3, 2);
        }

        private void UpdateIdiomButtonBorder(Button button, int slot)
        {
            if (!_idiomSet.IsAssigned(slot))
            {
                button.BorderBrush = UnassignedButtonBorder;
            }
            else
            {
                button.BorderBrush = _selectedIdiomSlot == slot ? SelectedButtonBorder : AssignedButtonBorder;
            }
        }

        private void UpdateIdiomButtonStates()
        {
            // A slot button is enabled only while its slot holds an Idiom; an empty
            // slot's button is disabled (dim character, grey border).
            UpdateIdiomButtonState(IdiomButton1, 0);
            UpdateIdiomButtonState(IdiomButton2, 1);
            UpdateIdiomButtonState(IdiomButton3, 2);

            // Refresh the per-slot weight bars.
            UpdateWeightBars();

            // Also update the info display for the currently selected slot
            SelectIdiomSlot(_selectedIdiomSlot);
        }

        private void UpdateIdiomButtonState(Button button, int slot)
        {
            bool assigned = _idiomSet.IsAssigned(slot);
            button.IsEnabled = assigned;
            button.Foreground = assigned ? BrightButtonForeground : DimButtonForeground;
        }

        // Pixel width of a full (weight = 1.0) weight bar; matches the bar Width in XAML.
        private const double WeightBarWidth = 120.0;

        /// <summary>
        /// Sets each weight bar's cyan fill width to its idiom's weight (0.0–1.0). Empty
        /// slots show an empty (all-black) bar.
        /// </summary>
        private void UpdateWeightBars()
        {
            WeightBar1Fill.Width = WeightFillWidth(0);
            WeightBar2Fill.Width = WeightFillWidth(1);
            WeightBar3Fill.Width = WeightFillWidth(2);

            // Under each bar, the name of the idiom in that slot (D528).
            SetWeightName(WeightName1, 0);
            SetWeightName(WeightName2, 1);
            SetWeightName(WeightName3, 2);
        }

        private static readonly Brush EmptyWeightNameBrush = FrozenBrush(0x77, 0x77, 0x77);

        /// <summary>
        /// Writes one slot's idiom name under its weight bar: the name in white, with
        /// the whole name as the tool tip (the lane cuts a long one with an ellipsis);
        /// an empty slot reads "(empty)", dimmed.
        /// </summary>
        private void SetWeightName(TextBlock label, int slot)
        {
            bool assigned = _idiomSet.IsAssigned(slot);
            string name = assigned ? (_idiomSet[slot].Name ?? string.Empty) : string.Empty;
            bool named = name.Length > 0;
            label.Text = named ? name : "(empty)";
            label.Foreground = named ? Brushes.White : EmptyWeightNameBrush;
            label.ToolTip = named ? name : null;
        }

        private double WeightFillWidth(int slot)
        {
            if (!_idiomSet.IsAssigned(slot)) return 0.0;
            double weight = Math.Clamp(_idiomSet[slot].Weight, 0.0, 1.0);
            return weight * WeightBarWidth;
        }

        public sealed record TempoOption(string Name, int Bpm)
        {
            public override string ToString() => Name;
        }


        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }


        private bool TryPromptForValue(string valueTypeName, out string displayText)
        {
            displayText = string.Empty;
            return false;
        }

        private void UpdateHighlights()
        {
        }

        /// <summary>
        /// The composition's attributes: seeded from the composition on load, then added
        /// to by the Attributes drop bar's "Add attribute to Composition". Holds
        /// REFERENCES to the attributes themselves, indexed by name, so an attribute's
        /// atoms, time shape and category membership travel with it. Nothing removes one
        /// yet — no control asks for that.
        /// </summary>
        private readonly AttributeIndex _compositionAttributes = new();

        /// <summary>The composition's attributes as entered in this dialog.</summary>
        public IReadOnlyList<ZyAttribute> GetAttributes() => _compositionAttributes;

        /// <summary>
        /// The definition control's one submit. Where the attribute goes is the
        /// destination this dialog aimed the bar at when it opened it — the control
        /// itself knows neither place. Both destinations refuse a name they already
        /// hold: a name is an attribute's identity, so the same name twice would be
        /// the same attribute twice.
        /// </summary>
        private void AttributeDefiner_AttributeDefined(object? sender, AttributeDefinedEventArgs e)
        {
            // D545: an attribute opened for changing takes the changes in place — the
            // same object, so its place in the composition stays — unless its new name
            // is another attribute's.
            if (AttributeDefiner.DestinationName == CompositionDestination && _editingAttribute is { } editing)
            {
                if (_compositionAttributes[e.Attribute.Name] is { } holder && !ReferenceEquals(holder, editing))
                {
                    RefuseDuplicateName(e);
                    return;
                }
                editing.CopyFrom(e.Attribute);
                // The list shows names through a sorted view of plain objects: rebuilt,
                // it shows the new name in its new place.
                (CompositionAttributesList.ItemsSource as System.Windows.Data.ListCollectionView)?.Refresh();
                EndEditing();
                return;
            }

            bool taken = AttributeDefiner.DestinationName == IdiomDestination
                ? IdiomSpecPanel.TryAddAttribute(e.Attribute)
                : _compositionAttributes.TryAdd(e.Attribute);

            if (taken) return;
            RefuseDuplicateName(e);
        }

        /// <summary>
        /// Refuses a submit whose name the destination already holds: the entry stays as
        /// it stands, so the name can be changed and submitted again rather than typed out
        /// from the beginning.
        /// </summary>
        private void RefuseDuplicateName(AttributeDefinedEventArgs e)
        {
            e.Accepted = false;
            string text =
                $"This {AttributeDefiner.DestinationName.ToLowerInvariant()} already has an " +
                $"attribute named \"{e.Attribute.Name}\". Give this one a different name " +
                "to distinguish it.";
            if (MessageSink != null) { MessageSink(text); return; }
            MessageBoxLite.Show(text, "Duplicate Attribute Name", this);
        }

        // ── D545: changing a composition attribute ─────────────────────────────

        /// <summary>
        /// The composition attribute the Attributes bar holds open for changing (D545);
        /// null while the bar makes a new attribute. The bar works on a copy: the
        /// attribute itself changes only when Apply the changes or OK hands the copy back.
        /// </summary>
        private ZyAttribute? _editingAttribute;

        /// <summary>The attribute open for changing, for a test.</summary>
        internal ZyAttribute? EditingAttribute => _editingAttribute;

        /// <summary>A test's stand-in for the question asked before unsaved work is left:
        /// 0 = add or apply it, 1 = discard it, anything else = Cancel. Null asks him.</summary>
        internal Func<string, int>? LeaveEntryAskOverride { get; set; }

        /// <summary>Where this window's messages go: a box unless a test listens here.</summary>
        internal Action<string>? MessageSink { get; set; }

        /// <summary>
        /// A click on an attribute in the Global Composition Attributes list (D545, his
        /// words 2026-11-24: "Clicking on an entry there should open it in the control
        /// drop bar where it was created so it can be edited"). Run after the click has
        /// finished, so a question box does not open under a held mouse button.
        /// </summary>
        private void CompositionAttributesList_Click(object sender, MouseButtonEventArgs e)
        {
            if (ItemsControl.ContainerFromElement(CompositionAttributesList, e.OriginalSource as DependencyObject)
                    is not ListBoxItem item
                || item.DataContext is not ZyAttribute attribute) return;
            Dispatcher.BeginInvoke(new Action(() => OpenCompositionAttributeForEditing(attribute)));
        }

        /// <summary>
        /// Opens one of the composition's attributes in the Attributes bar, to be changed
        /// (D545): the bar's title reads "Composition Attributes Edit", the entry holds a
        /// copy of the attribute, the submit button reads "Apply the changes", and the
        /// Global / Local pair is not offered (the attribute is the composition's already).
        /// Nothing opens on a composition already initialized (D76: the list is there to
        /// be read), nor while the bar stands open on an idiom's attribute in progress (as
        /// the "+" does nothing then). Work not yet added or applied in the bar is asked
        /// about first. The list's selection shows the attribute open for changing.
        /// Returns true when the attribute is open.
        /// </summary>
        internal bool OpenCompositionAttributeForEditing(ZyAttribute attribute)
        {
            bool opened = TryOpenForEditing(attribute);
            CompositionAttributesList.SelectedItem = _editingAttribute;
            return opened;
        }

        private bool TryOpenForEditing(ZyAttribute attribute)
        {
            if (_initializationFrozen || attribute == null) return false;
            if (AttributesBar.IsOpen && AttributeDefiner.DestinationName == IdiomDestination) return false;

            if (!ReferenceEquals(attribute, _editingAttribute))
            {
                if (!ConfirmLeavingEntry($"open \"{attribute.DisplayName}\"")) return false;
                _editingAttribute = attribute;
                AimAttributesBarAt(CompositionDestination, CompositionAttributeEditTitle);
                AttributeDefiner.SubmitCaptionOverride = ApplyChangesCaption;
                AttributeDefiner.ShowsScopeChoice = false;
                AttributeDefiner.LoadAttribute(attribute);
            }
            AttributesBar.IsActionable = true;
            AttributesBar.IsOpen = true;
            return true;
        }

        /// <summary>
        /// Leaves an attribute held open for changing before the bar is put to another
        /// use: asks first when it has changes not applied. True when the caller may go
        /// on (nothing was held, or it was applied, discarded, or unchanged).
        /// </summary>
        private bool LeaveEditing(string next)
        {
            if (_editingAttribute == null) return true;
            if (!ConfirmLeavingEntry(next)) return false;
            if (_editingAttribute != null)
            {
                // Unchanged: put away with nothing to ask.
                AttributeDefiner.ClearEntry();
                EndEditing();
            }
            return true;
        }

        /// <summary>
        /// Asks before the entry in the Attributes bar is left with work in it (his
        /// principle 2026-11-11, never delete without asking): add it or apply the changes
        /// and go on; discard and go on; or Cancel, which leaves everything as it stands.
        /// True when the caller may go on. An add or apply that is refused (a name taken,
        /// a symbol missing) says why, and the entry stays.
        /// </summary>
        private bool ConfirmLeavingEntry(string next)
        {
            if (!AttributeDefiner.HoldsUnsavedWork(_editingAttribute)) return true;

            bool editing = _editingAttribute != null;
            string text = editing
                ? $"The changes to \"{_editingAttribute!.DisplayName}\" in the {CompositionAttributeEditTitle} bar have not been applied."
                : $"The attribute being entered in the {CompositionAttributeCreateTitle} bar has not been added to the composition.";
            string[] choices = editing
                ? new[] { $"Apply the changes, then {next}", $"Discard the changes, then {next}" }
                : new[] { $"Add it to the composition, then {next}", $"Discard it, then {next}" };
            int pick = LeaveEntryAskOverride != null
                ? LeaveEntryAskOverride(text)
                : MessageBoxLite.ShowChoices(text, "Attribute Not Saved", this, choices);
            switch (pick)
            {
                case 0:
                    return AttributeDefiner.Submit();
                case 1:
                    AttributeDefiner.ClearEntry();
                    if (_editingAttribute != null) EndEditing();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Ends a change (D545): the bar goes back to making a new attribute and
        /// the list's selection is taken off.</summary>
        private void EndEditing()
        {
            _editingAttribute = null;
            AttributeDefiner.SubmitCaptionOverride = null;
            AttributeDefiner.ShowsScopeChoice = true;
            if (AttributeDefiner.DestinationName == CompositionDestination)
                AttributesBar.Title = CompositionAttributeCreateTitle;
            CompositionAttributesList.SelectedItem = null;
        }
    }
}
