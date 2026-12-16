using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Resources;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Assets;
using Zylafaun.Views.Dialogs;
using HarmonyAnalysis = Zylafaun.Services.Analysis.Harmony;

namespace Zylafaun.Views
{
    /// <summary>
    /// Asset type categories for grouping in the explorer.
    /// Assets may serve as both resources and constraints on the blackboard.
    /// </summary>
    public enum AssetCategory
    {
        Meters,
        Cadences,
        Melodies,
        Rhythms,
        HarmonicAnalyzers,
        CounterpointAgents,
        Palettes,
        AssetTesting,

        /// <summary>
        /// The user's Musica Semina folder (his ruling 2026-08-04). Unlike every
        /// other category it holds no assets of its own — only its four fixed
        /// sub-folders, defined in <see cref="Services.SententiaeMusicae"/>.
        ///
        /// APPENDED to the enum rather than inserted: the registry keys a category's
        /// folders by the member's name and the member's position drives the
        /// explorer's top-level ordering, so inserting would move every category
        /// below it.
        /// </summary>
        SententiaeMusicae,

        /// <summary>
        /// The library of preferred tunings (ruling D135 part 3, 2026-08-10): Scala
        /// scale files with their keyboard mapping files, kept here and picked from
        /// here during composition initialization.
        ///
        /// APPENDED to the enum for the reason given above: the registry keys a
        /// category's folders by the member's name and the member's position drives the
        /// explorer's top-level ordering, so inserting would move every category below
        /// it.
        /// </summary>
        Tunings,

        /// <summary>
        /// The idioms installed in the Composition Initialization window, recorded
        /// under their names (ruling D576, his order 2026-12-12). A SYSTEM asset type
        /// only: the composition's pane never shows this lane, a composition keeping
        /// its installed idioms in its own idiom set.
        ///
        /// APPENDED to the enum for the reason given above.
        /// </summary>
        Idioms
    }

    /// <summary>
    /// View model for a single asset item displayed in either the
    /// composition or system asset list.
    /// </summary>
    public sealed class AssetListItem
    {
        public required string Id { get; init; }
        public required string DisplayName { get; init; }
        public string Detail { get; init; } = string.Empty;
        public required AssetCategory Category { get; init; }

        /// <summary>
        /// The backing object (ZyMeter, MelodyListItem payload, generator action, etc.).
        /// </summary>
        public object? Tag { get; init; }

        /// <summary>
        /// Name of the sub-folder this asset lives in, or empty for "unfiled"
        /// (shown directly under its asset type). Drives the second grouping level.
        /// </summary>
        public string FolderName { get; init; } = AssetFolderRegistry.Unfiled;

        /// <summary>
        /// True for the synthetic "(empty)" row used to keep an empty sub-folder
        /// visible (so it can be seen and used as a drop target). Placeholders are
        /// not real assets and are ignored by selection, editing and deletion.
        /// </summary>
        public bool IsPlaceholder { get; init; }

        /// <summary>
        /// True for an asset that carries a generator — a melody with a Recipe, a
        /// rhythm with a Recipe or a TemplateRecipe. Shown as the gear symbol
        /// before the name.
        /// </summary>
        public bool HasGenerator { get; init; }

        /// <summary>
        /// True when this item's lane holds at least one generator-backed asset.
        /// Every row of such a lane reserves the gear column, so the names stand
        /// aligned whether or not the row itself shows the gear. Set after the
        /// list is assembled, by AlignGeneratorColumns.
        /// </summary>
        public bool AlignGeneratorColumn { get; set; }

        /// <summary>The gear for a generator-backed asset, empty otherwise.</summary>
        public string GeneratorGlyph => HasGenerator ? "⚙️" : string.Empty;

        /// <summary>
        /// String used for the top (asset-type) grouping level.
        /// </summary>
        public string GroupName => GroupNameFor(Category);

        /// <summary>
        /// The heading text of a category's lane — the top-level group's Name in
        /// the list view. Anything that addresses a lane by its group name (the
        /// expanded-state keys, for one) must build the name here, not from the
        /// category's code name: the two differ wherever the heading carries a
        /// space ("Counterpoint Agents" against CounterpointAgents).
        /// </summary>
        public static string GroupNameFor(AssetCategory category) => category switch
        {
            AssetCategory.CounterpointAgents => "Counterpoint Agents",
            AssetCategory.HarmonicAnalyzers => "Harmonic Analyzers",
            AssetCategory.AssetTesting => "Asset Testing",
            AssetCategory.SententiaeMusicae => Services.SententiaeMusicae.DisplayName,
            _ => category.ToString()
        };

        /// <summary>
        /// String used for the second (sub-folder) grouping level.
        /// </summary>
        public string SubGroupName => FolderName;

        /// <summary>
        /// Builds the placeholder row that keeps an otherwise-empty sub-folder visible.
        /// </summary>
        public static AssetListItem Placeholder(AssetCategory category, string folder) => new()
        {
            Id = $"__placeholder__:{category}:{folder}",
            DisplayName = "(empty)",
            Detail = string.Empty,
            Category = category,
            FolderName = folder,
            IsPlaceholder = true,
            Tag = null
        };
    }

    /// <summary>
    /// Counts the real (non-placeholder) assets in a <see cref="System.Windows.Data.CollectionViewGroup"/>,
    /// recursing through sub-folder groups. Used to show a tally on each lane
    /// header: a top-level type lane totals its sub-folders plus unfiled assets,
    /// a sub-folder lane shows only its own.
    /// </summary>
    public sealed class AssetGroupCountConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => CountAssets(value).ToString();

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => System.Windows.Data.Binding.DoNothing;

        private static int CountAssets(object? node)
        {
            switch (node)
            {
                case System.Windows.Data.CollectionViewGroup group:
                    int sum = 0;
                    foreach (var child in group.Items)
                        sum += CountAssets(child);
                    return sum;
                case AssetListItem item:
                    return item.IsPlaceholder ? 0 : 1;
                default:
                    return 0;
            }
        }
    }

    /// <summary>
    /// Event args carrying a melody asset for viewing in the piano roll.
    /// </summary>
    public sealed class MelodyAssetEventArgs : EventArgs
    {
        public MelodyAsset Melody { get; }
        public MelodyAssetEventArgs(MelodyAsset melody) => Melody = melody;
    }

    public sealed class MelodyAssetsDeletedEventArgs : EventArgs
    {
        public IReadOnlyList<string> ResourceNameIds { get; }
        public MelodyAssetsDeletedEventArgs(IReadOnlyList<string> resourceNameIds) => ResourceNameIds = resourceNameIds;
    }

    /// <summary>
    /// Event args carrying an Asset Testing record whose composition the user
    /// asked to view in the piano roll.
    /// </summary>
    public sealed class AssetTestRecordEventArgs : EventArgs
    {
        public AssetTestRecord Record { get; }
        public AssetTestRecordEventArgs(AssetTestRecord record) => Record = record;
    }

    /// <summary>
    /// Event args carrying a saved counterpoint agent the user double-clicked in
    /// the Counterpoint Agents lane to examine — its definition loaded into the
    /// studio and its most recent audit output (if any) into the piano roll.
    /// </summary>
    public sealed class CounterpointAgentEventArgs : EventArgs
    {
        public Services.Generators.Counterpoint.CounterpointStyleAgentDefinition Agent { get; }
        public CounterpointAgentEventArgs(
            Services.Generators.Counterpoint.CounterpointStyleAgentDefinition agent) => Agent = agent;
    }

    /// <summary>
    /// Dual-pane asset explorer.
    /// Left pane: assets linked to the current composition.
    /// Right pane: system-wide assets available for linking.
    /// Double-clicking a system asset links it to the composition.
    /// </summary>
    public partial class AssetExplorer : UserControl
    {
        private Composition? _currentComposition;
        private static readonly MeterRegistry _meterRegistry = MeterRegistry.Instance;
        private static readonly MelodyAssetManager _melodyAssetManager = MelodyAssetManager.Instance;
        private static readonly RhythmAssetRegistry _rhythmAssetRegistry = RhythmAssetRegistry.Instance;
        // The dissonance-profile store IS the Harmonic Analyzer asset store (ruling D21).
        private static readonly HarmonyAnalysis.DissonanceProfileManager _harmonicAnalyzerRegistry =
            HarmonyAnalysis.DissonanceProfileManager.Instance;
        private static readonly Services.Generators.Counterpoint.CounterpointAgentLibrary _agentLibrary =
            Services.Generators.Counterpoint.CounterpointAgentLibrary.Instance;
        private static readonly TuningAssetRegistry _tuningAssetRegistry = TuningAssetRegistry.Instance;
        private static readonly AssetTestingRegistry _assetTestingRegistry = AssetTestingRegistry.Instance;
        private static readonly AssetFolderRegistry _folderRegistry = AssetFolderRegistry.Instance;

        // Raised whenever a new composition is created by any test routine
        public event EventHandler<CompositionEventArgs>? CompositionCreated;

        // Raised when the user double-clicks a melody asset to view it in the piano roll
        public event EventHandler<MelodyAssetEventArgs>? AssetViewRequested;

        // Raised when the user double-clicks an Asset Testing record to view its
        // recorded composition in the piano roll
        public event EventHandler<AssetTestRecordEventArgs>? AssetTestViewRequested;

        // Raised when the user double-clicks a saved counterpoint agent to load it
        // (collapsed in the right-side lane) together with its most recent audit
        public event EventHandler<CounterpointAgentEventArgs>? AgentExamineRequested;

        // Raised after melody assets are deleted so active editors can clear stale views.
        public event EventHandler<MelodyAssetsDeletedEventArgs>? MelodyAssetsDeleted;

        /// <summary>
        /// App-wide hook used by the AssetEditorRegistry's "Melody" factory to ask
        /// any live AssetExplorer to open the given melody in the piano roll.
        /// Each instance subscribes in Loaded and forwards to <see cref="AssetViewRequested"/>.
        /// </summary>
        private static event EventHandler<MelodyAssetEventArgs>? MelodyEditRequested;

        /// <summary>
        /// Static entry point for the AssetEditorRegistry to request a melody edit.
        /// </summary>
        public static void RaiseMelodyEditRequest(MelodyAsset melody)
            => MelodyEditRequested?.Invoke(null, new MelodyAssetEventArgs(melody));

        private StochasticChantGeneratorWindow? _stochasticChantGeneratorInstance;

        private int _toneRowCounter;

        public AssetExplorer()
        {
            InitializeComponent();
            Loaded += AssetExplorer_Loaded;
            Unloaded += AssetExplorer_Unloaded;

            // Hover preview placement: top-left corner pinned to the hovered lane's
            // LEFT edge, bottom edge resting on the lane's top. The stock Top placement
            // let the popup drift to the right; this makes the left position explicit.
            AssetPreviewPopup.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
                new[]
                {
                    new System.Windows.Controls.Primitives.CustomPopupPlacement(
                        new Point(0, -popupSize.Height),
                        System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal)
                };
        }

        private void AssetExplorer_Loaded(object sender, RoutedEventArgs e)
        {
            // AvalonDock fires Unloaded/Loaded when switching anchorable tabs,
            // so we must re-subscribe every time the control becomes visible.
            _meterRegistry.MetersChanged -= MeterRegistry_MetersChanged;
            _melodyAssetManager.AssetsChanged -= MelodyAssetManager_AssetsChanged;
            ToneRowAssetManager.Instance.AssetsChanged -= MelodyAssetManager_AssetsChanged;
            _rhythmAssetRegistry.AssetsChanged -= RhythmAssetRegistry_AssetsChanged;
            _tuningAssetRegistry.AssetsChanged -= TuningAssetRegistry_AssetsChanged;
            _assetTestingRegistry.AssetsChanged -= AssetTestingRegistry_AssetsChanged;
            _agentLibrary.AgentsChanged -= AgentLibrary_AgentsChanged;
            _folderRegistry.Changed -= FolderRegistry_Changed;
            MelodyEditRequested -= OnMelodyEditRequested;
            _meterRegistry.MetersChanged += MeterRegistry_MetersChanged;
            _melodyAssetManager.AssetsChanged += MelodyAssetManager_AssetsChanged;
            // Tone rows refresh the same pane the same way melodies do.
            ToneRowAssetManager.Instance.AssetsChanged += MelodyAssetManager_AssetsChanged;
            _rhythmAssetRegistry.AssetsChanged += RhythmAssetRegistry_AssetsChanged;
            _tuningAssetRegistry.AssetsChanged += TuningAssetRegistry_AssetsChanged;
            _assetTestingRegistry.AssetsChanged += AssetTestingRegistry_AssetsChanged;
            _agentLibrary.AgentsChanged += AgentLibrary_AgentsChanged;
            _folderRegistry.Changed += FolderRegistry_Changed;
            MelodyEditRequested += OnMelodyEditRequested;
            _harmonicAnalyzerRegistry.ProfilesChanged -= HarmonicAnalyzerRegistry_ProfilesChanged;
            _harmonicAnalyzerRegistry.ProfilesChanged += HarmonicAnalyzerRegistry_ProfilesChanged;
            PaletteAssetRegistry.Instance.PalettesChanged -= PaletteAssetRegistry_PalettesChanged;
            PaletteAssetRegistry.Instance.PalettesChanged += PaletteAssetRegistry_PalettesChanged;
            IdiomAssetRegistry.Instance.IdiomsChanged -= IdiomAssetRegistry_IdiomsChanged;
            IdiomAssetRegistry.Instance.IdiomsChanged += IdiomAssetRegistry_IdiomsChanged;
            PaletteCreationStudioDialog.LocalPalettesChanged -= PaletteStudio_LocalPalettesChanged;
            PaletteCreationStudioDialog.LocalPalettesChanged += PaletteStudio_LocalPalettesChanged;
            AssetPickRequest.StateChanged -= PickRequestStateChanged;
            AssetPickRequest.StateChanged += PickRequestStateChanged;
            UpdatePickRequestStrip();

            RefreshSystemAssets();
            RefreshCompositionAssets();
        }

        private void AssetExplorer_Unloaded(object sender, RoutedEventArgs e)
        {
            _meterRegistry.MetersChanged -= MeterRegistry_MetersChanged;
            _melodyAssetManager.AssetsChanged -= MelodyAssetManager_AssetsChanged;
            ToneRowAssetManager.Instance.AssetsChanged -= MelodyAssetManager_AssetsChanged;
            _rhythmAssetRegistry.AssetsChanged -= RhythmAssetRegistry_AssetsChanged;
            _tuningAssetRegistry.AssetsChanged -= TuningAssetRegistry_AssetsChanged;
            _assetTestingRegistry.AssetsChanged -= AssetTestingRegistry_AssetsChanged;
            _agentLibrary.AgentsChanged -= AgentLibrary_AgentsChanged;
            _folderRegistry.Changed -= FolderRegistry_Changed;
            MelodyEditRequested -= OnMelodyEditRequested;
            _harmonicAnalyzerRegistry.ProfilesChanged -= HarmonicAnalyzerRegistry_ProfilesChanged;
            PaletteAssetRegistry.Instance.PalettesChanged -= PaletteAssetRegistry_PalettesChanged;
            IdiomAssetRegistry.Instance.IdiomsChanged -= IdiomAssetRegistry_IdiomsChanged;
            PaletteCreationStudioDialog.LocalPalettesChanged -= PaletteStudio_LocalPalettesChanged;
            AssetPickRequest.StateChanged -= PickRequestStateChanged;
            HideAssetPreview();
        }

        // ── The choose-an-asset strip ──────────────────────────────────────────

        /// <summary>
        /// Half of one pulse — resting color to teal, or back — for both the strip's
        /// background and the tab's text. The one tinkering knob for pulse speed:
        /// the full breathe is twice this.
        /// </summary>
        private static readonly System.TimeSpan PulseHalfTime = System.TimeSpan.FromSeconds(1.0);

        private void PickRequestStateChanged(object? sender, EventArgs e)
        {
            bool announce = AssetPickRequest.IsPending &&
                            PickRequestStrip.Visibility != Visibility.Visible;
            UpdatePickRequestStrip();
            if (announce)
                StartStripPulse();
            else if (!AssetPickRequest.IsPending)
                StopStripPulse();
        }

        private void UpdatePickRequestStrip()
        {
            PickRequestStrip.Visibility =
                AssetPickRequest.IsPending ? Visibility.Visible : Visibility.Collapsed;
            PickRequestText.Text =
                $"Choosing an asset for {AssetPickRequest.Purpose} — double-click one";
        }

        private void PickRequestCancelButton_Click(object sender, RoutedEventArgs e)
            => AssetPickRequest.Cancel();

        /// <summary>
        /// The panel's sign that a request is standing: the strip's background pulses
        /// continuously between teal and its resting dark until the pick or its
        /// Cancel ends the mode. The strip is the whole signal — a tab-text pulse
        /// was tried and ruled unnecessary, and the tab's background is deliberately
        /// not touched (painting it fought AvalonDock's own tab rendering).
        /// </summary>
        private void StartStripPulse()
        {
            var teal = Color.FromRgb(0x0E, 0x6E, 0x70);
            var resting = Color.FromRgb(0x2D, 0x2D, 0x30);

            // Starts AT teal, so the strip's very first appearance is the loud end
            // of the pulse, then breathes teal↔resting until stopped.
            var brush = new SolidColorBrush(teal);
            PickRequestStrip.Background = brush;
            brush.BeginAnimation(SolidColorBrush.ColorProperty,
                new System.Windows.Media.Animation.ColorAnimation(
                    teal, resting, new System.Windows.Duration(PulseHalfTime))
                {
                    AutoReverse = true,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
                });
        }

        /// <summary>
        /// Stops the strip's pulse and leaves it at its resting color. The strip is
        /// collapsing anyway when this runs; stopping the animation keeps a hidden
        /// element from pulsing forever.
        /// </summary>
        private void StopStripPulse()
        {
            if (PickRequestStrip.Background is SolidColorBrush brush)
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            PickRequestStrip.Background = new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30));
        }

        /// <summary>
        /// If a choose-an-asset request is outstanding, answers it with this row and
        /// reports true — the double-click's usual editor-opening then does not
        /// happen. Same list, same gesture; the destination differs because someone
        /// asked. A composition-pane row holds a reference rather than the data, so
        /// it is resolved to its payload here — the requester copies the data.
        /// </summary>
        private bool TryCompletePick(AssetListItem selected)
        {
            if (!AssetPickRequest.IsPending || selected.IsPlaceholder) return false;

            var item = selected;
            if (selected.Tag is ResourceRef reference)
            {
                var composition = GetActiveComposition();
                if (composition == null ||
                    !composition.Resources.TryResolve(reference, out var payload) ||
                    payload == null)
                {
                    TraceLogger.LogInspectorEvent("Attributes",
                        $"Asset pick: '{selected.DisplayName}' has no resolvable data; still choosing.");
                    return true; // the double-click was for the pick — no editor opens
                }

                item = new AssetListItem
                {
                    Id = selected.Id,
                    DisplayName = selected.DisplayName,
                    Detail = selected.Detail,
                    Category = selected.Category,
                    Tag = payload,
                };
            }

            AssetPickRequest.Complete(item);
            return true;
        }

        private void FolderRegistry_Changed(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(RefreshSystemAssets);
        }

        private void OnMelodyEditRequested(object? sender, MelodyAssetEventArgs e)
        {
            // Forward registry-routed melody edits to listeners (e.g., piano roll).
            AssetViewRequested?.Invoke(this, e);
        }

        private void MeterRegistry_MetersChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                // Surface the change: a newly saved/changed meter is unfiled, so
                // open its asset-type lane rather than leave it hidden.
                _systemGroupExpanded[TypeLaneKey(AssetCategory.Meters)] = true;
                RefreshSystemAssets();
            });
        }

        private void MelodyAssetManager_AssetsChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _systemGroupExpanded[TypeLaneKey(AssetCategory.Melodies)] = true;
                RefreshSystemAssets();
                RefreshCompositionAssets();
            });
        }

        private void RhythmAssetRegistry_AssetsChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _systemGroupExpanded[TypeLaneKey(AssetCategory.Rhythms)] = true;
                RefreshSystemAssets();
            });
        }

        private void TuningAssetRegistry_AssetsChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _systemGroupExpanded[TypeLaneKey(AssetCategory.Tunings)] = true;
                RefreshSystemAssets();
            });
        }

        private void AssetTestingRegistry_AssetsChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                // Open the lane so a just-recorded audit result is visible without
                // the user having to hunt for it.
                _systemGroupExpanded[TypeLaneKey(AssetCategory.AssetTesting)] = true;
                RefreshSystemAssets();
            });
        }

        // DissonanceProfileManager.ProfilesChanged is a parameterless Action.
        private void HarmonicAnalyzerRegistry_ProfilesChanged()
        {
            Dispatcher.Invoke(() =>
            {
                _systemGroupExpanded[TypeLaneKey(AssetCategory.HarmonicAnalyzers)] = true;
                RefreshSystemAssets();
            });
        }

        private void AgentLibrary_AgentsChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _systemGroupExpanded[TypeLaneKey(AssetCategory.CounterpointAgents)] = true;
                RefreshSystemAssets();
            });
        }

        private void PaletteAssetRegistry_PalettesChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _systemGroupExpanded[TypeLaneKey(AssetCategory.Palettes)] = true;
                RefreshSystemAssets();
            });
        }

        // An idiom installed in the Composition Initialization window is recorded in
        // System Assets (D576): its lane opens so the new record is seen.
        private void IdiomAssetRegistry_IdiomsChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                _systemGroupExpanded[TypeLaneKey(AssetCategory.Idioms)] = true;
                RefreshSystemAssets();
            });
        }

        // A Local palette is written into the composition, or deleted from it, by the
        // Palette Creation Studio, which announces it through this static event; the
        // composition's own palette list raises nothing.
        private void PaletteStudio_LocalPalettesChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(RefreshCompositionAssets);
        }

        /// <summary>
        /// Expands the Counterpoint Agents lane (used by the Counterpoint Agent
        /// Studio's L/S locus buttons, which bring this pane forward).
        /// </summary>
        public void RevealCounterpointAgents()
        {
            _systemGroupExpanded[TypeLaneKey(AssetCategory.CounterpointAgents)] = true;
            RefreshSystemAssets();
        }

        /// <summary>
        /// Opens the Idioms lane and brings it into view (D576 second amendment: Load
        /// Installed Idiom in the idiom editor). It is the last lane of the panel, so the
        /// panel is scrolled to its end once the lane has been laid out.
        /// </summary>
        public void RevealIdioms()
        {
            _systemGroupExpanded[TypeLaneKey(AssetCategory.Idioms)] = true;
            RefreshSystemAssets();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
                new Action(() => AssetPanesScroller?.ScrollToEnd()));
        }

        // ────────────────────────── Expand / Collapse All ──────────────────────────

        private void BtnCompositionExpandAll_Click(object sender, RoutedEventArgs e)
            => SetAllExpanders(CompositionAssetsList, expanded: true);

        private void BtnCompositionCollapseAll_Click(object sender, RoutedEventArgs e)
            => SetAllExpanders(CompositionAssetsList, expanded: false);

        private void BtnSystemExpandAll_Click(object sender, RoutedEventArgs e)
            => SetAllExpanders(SystemAssetsList, expanded: true);

        private void BtnSystemCollapseAll_Click(object sender, RoutedEventArgs e)
            => SetAllExpanders(SystemAssetsList, expanded: false);

        private static void SetAllExpanders(DependencyObject parent, bool expanded)
        {
            if (parent == null) return;
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is Expander expander)
                    expander.IsExpanded = expanded;
                SetAllExpanders(child, expanded);
            }
        }

        // ────────────────────────── Composition Asset List ──────────────────────────

        /// <summary>
        /// Rebuilds the left pane from the current composition's ResourceRegistry.
        /// </summary>
        public void RefreshCompositionAssets()
        {
            HideAssetPreview();   // the lane rows are about to be replaced
            var items = new List<AssetListItem>();

            var composition = GetActiveComposition();
            if (composition != null)
            {
                // Melody / tone-row assets
                foreach (var entry in composition.Resources.EnumerateAll()
                    .Where(x => x.Kind == ResourceKind.Melody)
                    .OrderBy(x => x.Id, StringComparer.Ordinal)
                    .ThenBy(x => x.Version))
                {
                    bool isParameterized = entry.Payload is MelodyAsset { HasGenerator: true };
                    // A ToneRowResource payload (2026-08-05: the row object
                    // replaced the melody rendering) stands under Semina
                    // Musica; a MelodyAsset payload places as before.
                    var placed = entry.Payload is ToneRowResource
                        ? PlaceToneRow(entry.Id)
                        : PlaceMelody(entry.Payload as MelodyAsset, entry.Id);
                    items.Add(new AssetListItem
                    {
                        Id = entry.Id,
                        DisplayName = entry.Id,
                        HasGenerator = isParameterized,
                        Detail = $"v{entry.Version}",
                        Category = placed.Category,
                        FolderName = placed.Folder,
                        Tag = new ResourceRef(entry.Id, entry.Kind, entry.Version, followLatest: false, label: null)
                    });
                }

                // No cadences here. A cadence ASSET is a LIBRARY of cadences belonging
                // to a style, an idiom, or the user who defined it — so it is a
                // system-wide asset, and its lane is the system pane's. This pane used
                // to list the composition's own resources of kind Cadence under that
                // name, which are single cadences on one composition: the wrong kind of
                // object. Those resources still exist and are still read by
                // ChannelSchematicBuilder; they are simply not cadence assets.
            }

            // Palettes lane: the composition's LOCAL palettes (D252), by name. The
            // row carries the palette itself, which the Edit button and a
            // double-click reopen in the Palette Creation Studio. With none, the
            // placeholder keeps the header visible (an empty CollectionView group
            // does not render on its own).
            bool anyPalette = false;
            if (composition != null)
            {
                foreach (var palette in composition.Palettes.OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    anyPalette = true;
                    items.Add(new AssetListItem
                    {
                        Id = palette.Name,
                        DisplayName = palette.Name,
                        Detail = palette.DescribeBriefly(),
                        Category = AssetCategory.Palettes,
                        FolderName = AssetFolderRegistry.Unfiled,
                        Tag = palette
                    });
                }
            }
            if (!anyPalette)
                items.Add(AssetListItem.Placeholder(AssetCategory.Palettes, AssetFolderRegistry.Unfiled));

            AlignGeneratorColumns(items);
            ApplyGroupedSource(CompositionAssetsList, items);
        }

        /// <summary>
        /// Where a lane holds at least one generator-backed asset, every row of that
        /// lane reserves the gear column, so the names stand aligned whether or not
        /// the row itself shows the gear (his order 2026-08-27). Placeholder rows
        /// are not asset names and keep their plain indent.
        /// </summary>
        private static void AlignGeneratorColumns(List<AssetListItem> items)
        {
            foreach (var lane in items.Where(i => !i.IsPlaceholder).GroupBy(i => i.Category))
            {
                if (!lane.Any(i => i.HasGenerator)) continue;
                foreach (var item in lane)
                    item.AlignGeneratorColumn = true;
            }
        }

        private void CompositionAssetsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (CompositionAssetsList.SelectedItem is not AssetListItem selected) return;
            if (TryCompletePick(selected)) return;

            // A local palette reopens in the Palette Creation Studio (D252).
            if (selected.Category == AssetCategory.Palettes)
            {
                if (!selected.IsPlaceholder)
                    OpenEditorForItem(selected);
                return;
            }

            if (IsMelodyBacked(selected.Category) && selected.Tag is ResourceRef reference)
            {
                var composition = GetActiveComposition();
                if (composition != null && composition.Resources.TryResolve(reference, out var payload))
                {
                    if (payload is MelodyAsset melody)
                    {
                        // Generator-backed melody: route through the editor registry so the
                        // generator's studio opens (alongside the piano-roll view).
                        if (melody.HasGenerator)
                        {
                            OpenEditorForItem(selected);
                            return;
                        }
                        AssetViewRequested?.Invoke(this, new MelodyAssetEventArgs(melody));
                    }
                    else if (payload is ToneRowResource toneRow)
                    {
                        // The row's derived note-event rendering (2026-08-05):
                        // computed for the view and discarded, never stored.
                        AssetViewRequested?.Invoke(this,
                            new MelodyAssetEventArgs(ToneRowMelodyRenderer.Render(toneRow)));
                    }
                }
            }
        }

        private void CompositionAssetsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateCompositionLaneButtons();
        }

        private void UpdateCompositionLaneButtons()
        {
            var sel = GetSameCategorySelection(CompositionAssetsList);
            BtnRemoveCompositionAsset.IsEnabled = sel.Count > 0;
            BtnEditCompositionAsset.IsEnabled = sel.Count == 1 && CanEditItem(sel[0]);
        }

        private void BtnEditCompositionAsset_Click(object sender, RoutedEventArgs e)
        {
            var sel = GetSameCategorySelection(CompositionAssetsList);
            if (sel.Count != 1) return;
            OpenEditorForItem(sel[0]);
        }

        private void BtnRemoveCompositionAsset_Click(object sender, RoutedEventArgs e)
        {
            if (CompositionAssetsList.SelectedItem is not AssetListItem selected) return;

            var composition = GetActiveComposition();
            if (composition == null) return;

            // For now, just refresh the list (full resource removal requires ResourceRegistry support)
            RefreshCompositionAssets();
        }

        // ────────────────────────── System Asset List ──────────────────────────

        /// <summary>
        /// Rebuilds the right pane from system registries (meters, generators, etc.).
        /// </summary>
        public void RefreshSystemAssets()
        {
            HideAssetPreview();   // the lane rows are about to be replaced
            var items = new List<AssetListItem>();

            // ── Meters ──
            foreach (var meter in _meterRegistry.GetAllMeters()
                .Where(m => m.BeatMap.AccentsBySubdivision.Count > 0)
                .OrderBy(m => m.Signature.Numerator)
                .ThenBy(m => m.Signature.Denominator)
                .ThenBy(m => m.Label ?? string.Empty))
            {
                string key = $"{meter.Signature.Numerator}/{meter.Signature.Denominator}";
                string meterType = DetermineMeterType(meter.Signature.Numerator, meter.Signature.Denominator, out string? defaultGrouping);
                string? actualGrouping = ExtractGroupingFromLabel(meter.Label);
                string? grouping = actualGrouping ?? defaultGrouping;
                string structure = BuildMeterStructure(meter.Signature.Numerator, meter.Signature.Denominator, grouping);

                items.Add(new AssetListItem
                {
                    Id = meter.Id,
                    DisplayName = key,
                    Detail = $"{structure,-20} {meterType}",
                    Category = AssetCategory.Meters,
                    FolderName = _folderRegistry.GetAssetFolder(AssetCategory.Meters.ToString(), meter.Id),
                    Tag = meter
                });
            }

            // ── Melodies ──
            foreach (var melody in _melodyAssetManager.GetAll()
                .OrderBy(m => m.ResourceNameId, StringComparer.Ordinal))
            {
                string generated = melody.GeneratedUtc is { } gu
                    ? "  ·  " + gu.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                    : string.Empty;
                string detail = $"{melody.RhythmApproach}  {melody.EventCount} events{generated}";
                var placedMelody = PlaceMelody(melody, melody.ResourceNameId);
                items.Add(new AssetListItem
                {
                    Id = melody.ResourceNameId,
                    DisplayName = melody.ResourceNameId,
                    HasGenerator = melody.HasGenerator,
                    Detail = detail,
                    Category = placedMelody.Category,
                    FolderName = placedMelody.Folder,
                    Tag = melody
                });
            }

            // ── Tone rows (Musica Semina > Rows) ──
            // Row objects from the tone row store (2026-08-05: a row is its
            // own asset, not a melody). Touching the store here also runs its
            // one-time conversion of rows saved in the legacy melody format.
            foreach (var row in ToneRowAssetManager.Instance.GetAll()
                .OrderBy(r => r.ResourceNameId, StringComparer.Ordinal))
            {
                string generated = row.GeneratedUtc is { } rowUtc
                    ? "  ·  " + rowUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                    : string.Empty;
                int points = row.Markers.Count(m => m.Kind == RowMarkerKind.Point);
                int spans = row.Markers.Count(m => m.Kind == RowMarkerKind.Span);
                var placedRow = PlaceToneRow(row.ResourceNameId);
                items.Add(new AssetListItem
                {
                    Id = row.ResourceNameId,
                    DisplayName = row.ResourceNameId,
                    Detail = $"tone row  {points} point(s), {spans} span(s){generated}",
                    Category = placedRow.Category,
                    FolderName = placedRow.Folder,
                    Tag = row
                });
            }

            // ── Rhythms ──
            foreach (var rhythm in _rhythmAssetRegistry.GetAll()
                .OrderBy(r => r.ResourceNameId, StringComparer.Ordinal))
            {
                string created = rhythm.CreatedUtc is { } cu
                    ? "  ·  " + cu.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                    : string.Empty;
                items.Add(new AssetListItem
                {
                    Id = rhythm.ResourceNameId,
                    DisplayName = rhythm.ResourceNameId,
                    HasGenerator = rhythm.Recipe != null || rhythm.TemplateRecipe != null,
                    Detail = $"{rhythm.Signature} × {rhythm.BarCount} bars  {rhythm.Onsets.Length} attacks{created}",
                    Category = AssetCategory.Rhythms,
                    FolderName = _folderRegistry.GetAssetFolder(AssetCategory.Rhythms.ToString(), rhythm.ResourceNameId),
                    Tag = rhythm
                });
            }

            // ── Tunings ──
            // The library of preferred tunings (ruling D135). Each entry holds the
            // text of a Scala scale file and, when it has one, of its keyboard
            // mapping file; the detail line is read from that text rather than
            // stored, so it can never disagree with what the entry actually says.
            foreach (var tuning in _tuningAssetRegistry.GetAll()
                .OrderBy(t => t.ResourceNameId, StringComparer.CurrentCultureIgnoreCase))
            {
                items.Add(new AssetListItem
                {
                    Id = tuning.ResourceNameId,
                    DisplayName = tuning.ResourceNameId,
                    Detail = tuning.DescribeBriefly(),
                    Category = AssetCategory.Tunings,
                    FolderName = _folderRegistry.GetAssetFolder(AssetCategory.Tunings.ToString(), tuning.ResourceNameId),
                    Tag = tuning
                });
            }

            // ── Harmonic Analyzers ──
            // A saved dissonance profile IS a Harmonic Analyzer asset (ruling D21).
            foreach (var analyzer in _harmonicAnalyzerRegistry.GetAllProfiles())
            {
                items.Add(new AssetListItem
                {
                    Id = analyzer.Name,
                    DisplayName = analyzer.Name,
                    Detail = analyzer.IsDefault
                        ? $"{analyzer.AnalyticBias} bias  ·  original tested values"
                        : $"{analyzer.AnalyticBias} bias",
                    Category = AssetCategory.HarmonicAnalyzers,
                    FolderName = _folderRegistry.GetAssetFolder(AssetCategory.HarmonicAnalyzers.ToString(), analyzer.Name),
                    Tag = analyzer
                });
            }

            // ── Counterpoint Agents ──
            foreach (var agent in _agentLibrary.All
                .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase))
            {
                items.Add(new AssetListItem
                {
                    Id = agent.AgentId.ToString(),
                    DisplayName = agent.Name,
                    Detail = $"{agent.TextureSection.Count} texture unit(s)  ·  idiom {agent.IdiomId}",
                    Category = AssetCategory.CounterpointAgents,
                    FolderName = _folderRegistry.GetAssetFolder(AssetCategory.CounterpointAgents.ToString(), agent.AgentId.ToString()),
                    Tag = agent
                });
            }

            // ── Palettes ──
            // The System palette store (D252): every palette saved on System in the
            // Palette Creation Studio, by name. The row carries the palette itself;
            // Edit and a double-click reopen it there, Delete removes it from the store.
            foreach (var palette in PaletteAssetRegistry.Instance.GetAll())
            {
                items.Add(new AssetListItem
                {
                    Id = palette.Name,
                    DisplayName = palette.Name,
                    Detail = palette.DescribeBriefly(),
                    Category = AssetCategory.Palettes,
                    FolderName = _folderRegistry.GetAssetFolder(AssetCategory.Palettes.ToString(), palette.Name),
                    Tag = palette
                });
            }

            // ── Idioms ──
            // The idioms installed in the Composition Initialization window, by name
            // (D576). A system asset type only: RefreshCompositionAssets adds none.
            // Nothing opens one yet; Delete removes its record from the store.
            foreach (var idiom in IdiomAssetRegistry.Instance.GetAll())
            {
                items.Add(new AssetListItem
                {
                    Id = idiom.Name,
                    DisplayName = idiom.Name,
                    Detail = idiom.DescribeBriefly(),
                    Category = AssetCategory.Idioms,
                    FolderName = _folderRegistry.GetAssetFolder(AssetCategory.Idioms.ToString(), idiom.Name),
                    Tag = idiom
                });
            }

            // ── Asset Testing ──
            // Audit results from the Counterpoint Agent Studio, newest first.
            foreach (var test in _assetTestingRegistry.GetAll())
            {
                var when = DateTimeOffset.TryParse(test.RecordedUtc, out var parsed)
                    ? parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                    : test.RecordedUtc;
                int noteCount = test.Composition.Voices.Sum(v => v.Events.Count);
                items.Add(new AssetListItem
                {
                    Id = test.Name,
                    DisplayName = test.Name,
                    Detail = $"{test.Composition.Voices.Count} voice(s)  {noteCount} notes  ·  {when}",
                    Category = AssetCategory.AssetTesting,
                    FolderName = _folderRegistry.GetAssetFolder(AssetCategory.AssetTesting.ToString(), test.Name),
                    Tag = test
                });
            }

            AlignGeneratorColumns(items);
            ApplyGroupedSourceWithFolders(SystemAssetsList, items);
            System.Diagnostics.Debug.WriteLine($"[AssetExplorer] Refreshed system assets: {items.Count} items");
        }

        private void SystemAssetsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var sel = GetSameCategorySelection(SystemAssetsList);
            BtnEditSystemAsset.IsEnabled = sel.Count == 1 && CanEditItem(sel[0]);
            BtnDeleteSystemAsset.IsEnabled = sel.Count > 0 && CanDeleteCategory(sel[0].Category);
        }

        /// <summary>
        /// Double-clicking a system asset links it to the current composition.
        /// For generators, it opens the generator window.
        /// </summary>
        private void SystemAssetsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (SystemAssetsList.SelectedItem is not AssetListItem selected) return;
            if (selected.IsPlaceholder) return;
            if (TryCompletePick(selected)) return;

            switch (selected.Category)
            {
                case AssetCategory.Meters:
                    // Link meter to composition (publish as constraint on the blackboard)
                    LinkMeterToComposition(selected);
                    break;

                case AssetCategory.SententiaeMusicae:
                case AssetCategory.Melodies:
                    if (selected.Tag is MelodyAsset melody)
                    {
                        // Generator-backed melody: open the generator's studio via the
                        // editor registry; plain melody continues to the piano-roll view.
                        if (melody.HasGenerator)
                        {
                            OpenEditorForItem(selected);
                        }
                        else
                        {
                            AssetViewRequested?.Invoke(this, new MelodyAssetEventArgs(melody));
                        }
                    }
                    else if (selected.Tag is ToneRowResource toneRow)
                    {
                        // A tone row opens as its derived note-event rendering
                        // (2026-08-05) — computed for the view, never stored.
                        AssetViewRequested?.Invoke(this,
                            new MelodyAssetEventArgs(ToneRowMelodyRenderer.Render(toneRow)));
                    }
                    break;

                case AssetCategory.Rhythms:
                    // Reopen the rhythm in the Rhythm Studio for re-editing.
                    OpenEditorForItem(selected);
                    break;

                case AssetCategory.HarmonicAnalyzers:
                    // Open the analyzer evaluator in the Harmonic Analyzer Studio.
                    OpenEditorForItem(selected);
                    break;

                case AssetCategory.Palettes:
                    // Reopen the palette in the Palette Creation Studio for editing.
                    OpenEditorForItem(selected);
                    break;

                case AssetCategory.Idioms:
                    // A recorded idiom (D576) opens nothing yet: what a system idiom
                    // is used for after it is recorded is not ordered.
                    break;

                case AssetCategory.Cadences:
                    // Future: a cadence asset is a LIBRARY of cadences carried by a
                    // style or an idiom, or defined by the user. Nothing builds one
                    // yet, so the lane stands empty and this does nothing. The
                    // material to build it from is ModeProfile.CadenceLibrary and
                    // MediationCadencePatterns, which already hang off a mode profile.
                    break;

                case AssetCategory.AssetTesting:
                    // Load the recorded audit composition back into the piano roll
                    // so the result can be examined and compared.
                    if (selected.Tag is AssetTestRecord testRecord)
                        AssetTestViewRequested?.Invoke(this, new AssetTestRecordEventArgs(testRecord));
                    break;

                case AssetCategory.CounterpointAgents:
                    // Load the saved agent (collapsed in the right-side lane) with
                    // its most recent audit output in the piano roll for examination.
                    if (selected.Tag is Services.Generators.Counterpoint.CounterpointStyleAgentDefinition agent)
                        AgentExamineRequested?.Invoke(this, new CounterpointAgentEventArgs(agent));
                    break;
            }
        }

        private void LinkMeterToComposition(AssetListItem meterItem)
        {
            var composition = GetActiveComposition();
            if (composition == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition is loaded.", "Assets", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (meterItem.Tag is not ZyMeter meter) return;

            // Register the meter as a MetricalProfile resource in the composition
            string resourceId = $"Meter:{meter.Id}";
            composition.Resources.Register(ResourceKind.MetricalProfile, resourceId, version: 1, meter);

            RefreshCompositionAssets();
            System.Diagnostics.Debug.WriteLine($"[AssetExplorer] Linked meter {meterItem.DisplayName} to composition as {resourceId}");
        }

        private void LinkMelodyToComposition(AssetListItem melodyItem)
        {
            var composition = GetActiveComposition();
            if (composition == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No composition is loaded.", "Assets", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // System pane: tag is MelodyAsset — register directly into composition
            if (melodyItem.Tag is Models.Resources.Melodies.MelodyAsset melodyResource)
            {
                composition.Resources.Register(
                    ResourceKind.Melody, melodyResource.ResourceNameId, version: 1, melodyResource);
                RefreshCompositionAssets();
                System.Diagnostics.Debug.WriteLine(
                    $"[AssetExplorer] Linked system melody '{melodyResource.ResourceNameId}' to composition");
                return;
            }

            // Composition pane: tag is ResourceRef — import via existing mechanism
            if (melodyItem.Tag is ResourceRef reference)
            {
                composition.ImportResourceFrom(composition.Resources, reference);
                RefreshCompositionAssets();
            }
        }

        // ────────────────────────── Grouping Helper ──────────────────────────

        // ───────────────────────────── Sub-folders (create + assign) ─────────────────────────────

        private const string AssetDragFormat = "ZylafaunAssetItems";
        private Point _dragStartPoint;

        // Remembers which System-pane groups were expanded, so a content refresh
        // (asset add/delete, folder move) does not collapse the user's open lanes.
        // Keyed by "T:<lane heading>" for asset-type lanes and "F:<type>/<folder>" for sub-folders.
        private readonly Dictionary<string, bool> _systemGroupExpanded = new(StringComparer.Ordinal);

        /// <summary>
        /// The expanded-state key of a category's lane. Built from the lane's
        /// HEADING text, because that is the group name the expander reports in
        /// <see cref="GroupExpanderId"/>. Until 2026-11-05 the change handlers
        /// keyed by the category's code name instead, so the Counterpoint Agents,
        /// Harmonic Analyzers, Asset Testing and Musica Semina lanes — whose
        /// headings differ from their code names — never opened themselves after
        /// a save or delete; the user read a lane that stayed shut as "not saved".
        /// </summary>
        private static string TypeLaneKey(AssetCategory category) => "T:" + AssetListItem.GroupNameFor(category);

        private static string? GroupExpanderId(Expander expander)
        {
            if (expander.DataContext is not System.Windows.Data.CollectionViewGroup group)
                return null;

            if (expander.Tag as string == "Type")
                return "T:" + group.Name;

            // Sub-folder lane: qualify the folder name with its asset type.
            var sample = group.Items.OfType<AssetListItem>().FirstOrDefault();
            string category = sample?.Category.ToString() ?? "?";
            return "F:" + category + "/" + group.Name;
        }

        private void GroupExpander_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is not Expander expander) return;
            string? id = GroupExpanderId(expander);
            if (id != null && _systemGroupExpanded.TryGetValue(id, out bool wasExpanded))
                expander.IsExpanded = wasExpanded;
        }

        private void GroupExpander_ExpandChanged(object sender, RoutedEventArgs e)
        {
            if (sender is not Expander expander) return;
            string? id = GroupExpanderId(expander);
            if (id != null)
                _systemGroupExpanded[id] = expander.IsExpanded;
        }

        /// <summary>
        /// "New sub-folder…" on an asset-type header. The MenuItem's Tag carries
        /// the asset-type name (the top-level group's Name).
        /// </summary>
        private void NewSubfolder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menu || menu.Tag is not string categoryKey || string.IsNullOrEmpty(categoryKey))
                return;

            var dialog = new NewSubfolderDialog(categoryKey)
            {
                Owner = Window.GetWindow(this),
                Validator = name =>
                    _folderRegistry.GetFolders(categoryKey)
                        .Any(f => string.Equals(f, name.Trim(), StringComparison.CurrentCultureIgnoreCase))
                        ? "A sub-folder with that name already exists."
                        : null
            };

            if (dialog.ShowDialog() == true && dialog.FolderName is { } folderName)
            {
                _folderRegistry.AddFolder(categoryKey, folderName);
                // Changed event refreshes the list; the new (empty) sub-folder appears.
            }
        }

        /// <summary>
        /// "Delete" on a sub-folder header. Only sub-folders are deletable — the
        /// asset-type headers carry no Delete command. Any assets still inside are
        /// moved back to the top level (un-filed), not deleted.
        /// </summary>
        private void DeleteSubfolder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menu ||
                menu.DataContext is not System.Windows.Data.CollectionViewGroup group ||
                group.Name is not string folder || string.IsNullOrEmpty(folder))
                return;

            // Determine the asset type from any row the folder contains.
            if (group.Items.Count == 0 || group.Items[0] is not AssetListItem sample)
                return;
            string categoryKey = sample.Category.ToString();

            bool hasAssets = group.Items.OfType<AssetListItem>().Any(i => !i.IsPlaceholder);
            if (hasAssets)
            {
                bool confirmed = Dialogs.MessageBoxLite.ShowConfirmOverride(
                    $"Delete sub-folder '{folder}'?\n\nIts assets will be moved back to {categoryKey}; nothing is deleted.",
                    "Delete Sub-folder",
                    Window.GetWindow(this),
                    overrideButtonText: "Delete",
                    cancelButtonText: "Cancel");
                if (!confirmed) return;
            }

            _folderRegistry.RemoveFolder(categoryKey, folder);
            // Changed event refreshes the list.
        }

        private void SystemAssetsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(null);
        }

        private void SystemAssetsList_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                // Not a drag: the move only feeds the symbolic hover preview.
                AssetList_PreviewHover_MouseMove(sender, e);
                return;
            }

            Point pos = e.GetPosition(null);
            if (Math.Abs(pos.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(pos.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;

            // Identify the row under the press; ignore placeholders and group chrome.
            var origin = e.OriginalSource as DependencyObject;
            var container = FindAncestor<ListBoxItem>(origin);
            if (container?.DataContext is not AssetListItem clicked || clicked.IsPlaceholder)
                return;

            // Drag the same-category selection, or just the clicked row if it isn't part of it.
            var selection = GetSameCategorySelection(SystemAssetsList);
            if (!selection.Contains(clicked))
                selection = new List<AssetListItem> { clicked };

            if (selection.Count == 0)
                return;

            var data = new DataObject(AssetDragFormat, selection);
            DragDrop.DoDragDrop(SystemAssetsList, data, DragDropEffects.Move);
        }

        private void AssetHeader_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(AssetDragFormat) ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        }

        /// <summary>
        /// Drop on an asset-type header → unfile the dragged assets of that type.
        /// </summary>
        private void CategoryHeader_Drop(object sender, DragEventArgs e)
        {
            if (sender is not FrameworkElement fe ||
                fe.DataContext is not System.Windows.Data.CollectionViewGroup group ||
                group.Name is not string categoryKey)
                return;

            AssignDraggedTo(e, categoryKey, AssetFolderRegistry.Unfiled);
            e.Handled = true;
        }

        /// <summary>
        /// Drop on a sub-folder header → move the dragged assets into that sub-folder.
        /// </summary>
        private void FolderHeader_Drop(object sender, DragEventArgs e)
        {
            if (sender is not FrameworkElement fe ||
                fe.DataContext is not System.Windows.Data.CollectionViewGroup group ||
                group.Name is not string folderName)
                return;

            // The folder group's category comes from any row it contains.
            if (group.Items.Count == 0 || group.Items[0] is not AssetListItem sample)
                return;

            AssignDraggedTo(e, sample.Category.ToString(), folderName);
            e.Handled = true;
        }

        /// <summary>
        /// Applies a folder assignment to the dragged assets that belong to
        /// <paramref name="categoryKey"/>. Cross-type drops are ignored.
        /// </summary>
        private void AssignDraggedTo(DragEventArgs e, string categoryKey, string folder)
        {
            if (e.Data.GetData(AssetDragFormat) is not List<AssetListItem> dragged)
                return;

            foreach (var item in dragged)
            {
                if (item.IsPlaceholder)
                    continue;
                if (!string.Equals(item.Category.ToString(), categoryKey, StringComparison.Ordinal))
                    continue;

                // Ask before assigning, so a folder that refuses SAYS why rather
                // than looking as though the drop did nothing. Only Semina
                // Musica refuses anything today: an asset may not sit directly
                // under it, and its Idée Fixe holds one asset until the
                // relationship heuristics exist. The count is taken fresh per
                // asset, so a multi-asset drop fills the room left and refuses
                // the rest rather than overfilling.
                if (!_folderRegistry.CanAssign(categoryKey, item.Id, folder, out string refusal))
                {
                    Views.Dialogs.NotificationWindow.Show(refusal, owner: Window.GetWindow(this));
                    continue;
                }

                _folderRegistry.SetAssetFolder(categoryKey, item.Id, folder);
            }
        }

        /// <summary>
        /// Where a saved melody stands in the explorer. A melody the 12 Tone
        /// Studio wrote is a tone ROW, and rows live under Musica Semina >
        /// Rows rather than under Melodies (his order 2026-08-04). It is told
        /// by the asset's own generator provenance, so rows saved before that
        /// order move to the new folder as well; every other melody stays a
        /// Melodies asset exactly as before.
        ///
        /// The storage does not change — a row is still written as a melody
        /// asset into the same store, which is what lets the Atonality tab read
        /// it back by name. Only where the explorer SHOWS it changes.
        ///
        /// A row dragged to another Musica Semina folder stays where it is
        /// put: Rows is where it lands when the registry holds no assignment
        /// for it.
        /// </summary>
        private (AssetCategory Category, string Folder) PlaceMelody(MelodyAsset? melody, string assetId)
        {
            bool isRow = melody != null && string.Equals(
                melody.GeneratorProvenance, MelodyAsset.GeneratorTwelveToneRow, StringComparison.Ordinal);

            string key = AssetCategory.SententiaeMusicae.ToString();
            string assigned = _folderRegistry.GetAssetFolder(key, assetId);

            // An asset filed in one of Musica Semina's folders stands there, whatever
            // made it (ruling D335): a motif, row, idée fixe or leitmotif entered in the
            // piano roll through Create Asset is filed in its folder when it is saved.
            // Like a row, it is still STORED as a melody asset; only where it shows
            // changes.
            if (!isRow && assigned.Length > 0)
                return (AssetCategory.SententiaeMusicae, assigned);

            if (!isRow)
                return (AssetCategory.Melodies,
                    _folderRegistry.GetAssetFolder(AssetCategory.Melodies.ToString(), assetId));

            return (AssetCategory.SententiaeMusicae,
                assigned.Length > 0 ? assigned : Services.SententiaeMusicae.Rows);
        }

        /// <summary>
        /// Where a tone row asset stands: Musica Semina, in its assigned
        /// sub-folder, or in Rows when nothing has been said about it (his
        /// order 2026-08-04; the row OBJECT since 2026-08-05).
        /// </summary>
        private (AssetCategory Category, string Folder) PlaceToneRow(string assetId)
        {
            string key = AssetCategory.SententiaeMusicae.ToString();
            string assigned = _folderRegistry.GetAssetFolder(key, assetId);
            return (AssetCategory.SententiaeMusicae,
                assigned.Length > 0 ? assigned : Services.SententiaeMusicae.Rows);
        }

        // AcceptsAnotherIdeeFixe lived here on wip/row-studio and was dropped at the
        // 2026-08-04 merge: the same decision is now AssetFolderRegistry.CanAssign,
        // which any caller can ask, not only this window (D78). Its wording survives
        // in SententiaeMusicae.CanAcceptOneMore.

        private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T match)
                    return match;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        // ────────────────────────── Symbolic hover preview ──────────────────────────
        // While the pointer rests on a lane holding an asset the panel can display in
        // symbolic form, a small popup floats just above that lane showing the symbol.
        // First (and so far only) symbolic form: a metric melody's FIRST measure as
        // staff notation, black on white. The popup follows the pointer lane to lane
        // and closes on any lane holding nothing displayable.

        // The lane row the open preview belongs to, so pointer movement within one
        // lane does not re-lay-out the preview on every mouse move.
        private ListBoxItem? _previewRow;

        private void AssetList_PreviewHover_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) { HideAssetPreview(); return; }
            var row = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
            if (ReferenceEquals(row, _previewRow)) return;

            var measures = row?.DataContext is AssetListItem item ? PreviewMeasuresFor(item) : null;
            if (measures == null)
            {
                HideAssetPreview();
                return;
            }

            AssetPreviewStaff.SetSource(measures, 0);
            AssetPreviewStaff.DisplayedMeasureIndex = 0;
            AssetPreviewPopup.PlacementTarget = row;
            AssetPreviewPopup.IsOpen = true;
            _previewRow = row;
            HookPreviewKeys();
        }

        // ── Spacebar peek ──
        // While a preview is open, HOLDING the spacebar makes the box mostly
        // transparent so the lanes beneath it can be read; releasing restores it.
        // The keys are caught on the owning window (the panel never holds keyboard
        // focus during a hover) and swallowed so the press reaches nothing else.

        private Window? _previewKeyWindow;

        private void HookPreviewKeys()
        {
            if (_previewKeyWindow != null) return;
            _previewKeyWindow = Window.GetWindow(this);
            if (_previewKeyWindow == null) return;
            _previewKeyWindow.PreviewKeyDown += PreviewWindow_PreviewKeyDown;
            _previewKeyWindow.PreviewKeyUp += PreviewWindow_PreviewKeyUp;
        }

        private void UnhookPreviewKeys()
        {
            if (_previewKeyWindow == null) return;
            _previewKeyWindow.PreviewKeyDown -= PreviewWindow_PreviewKeyDown;
            _previewKeyWindow.PreviewKeyUp -= PreviewWindow_PreviewKeyUp;
            _previewKeyWindow = null;
        }

        private void PreviewWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Space || !AssetPreviewPopup.IsOpen) return;
            AssetPreviewBox.Opacity = 0.2;
            e.Handled = true;
        }

        private void PreviewWindow_PreviewKeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Space || !AssetPreviewPopup.IsOpen) return;
            AssetPreviewBox.Opacity = 1.0;
            e.Handled = true;
        }

        private void AssetList_PreviewHover_MouseLeave(object sender, MouseEventArgs e)
            => HideAssetPreview();

        /// <summary>
        /// D499 (his order 2026-11-13: "the assets in Melodies intercept the scroll wheel to
        /// scroll through the melodies measure by measure. We need to change that to shift
        /// scroll."): SHIFT+wheel over a melody whose preview is showing pages the preview
        /// measure by measure; the plain wheel always scrolls the Assets panel, preview or not.
        /// The wheel is handed to the panel's own scroller, since each list's built-in scroller
        /// would otherwise take it without scrolling anything.
        /// </summary>
        private void AssetList_PreviewHover_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                if (!AssetPreviewPopup.IsOpen) return;
                if (e.Delta < 0) AssetPreviewStaff.DisplayedMeasureIndex += 1;
                else if (e.Delta > 0) AssetPreviewStaff.DisplayedMeasureIndex -= 1;
                e.Handled = true;
                return;
            }

            if (AssetPanesScroller == null) return;
            e.Handled = true;
            AssetPanesScroller.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = sender,
            });
        }

        // Scrolling slides the lanes under a stationary pointer; the popup does not
        // follow its target, so close it rather than let it hang over the wrong lane.
        private void AssetPanes_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.VerticalChange != 0 || e.HorizontalChange != 0)
                HideAssetPreview();
        }

        private void HideAssetPreview()
        {
            UnhookPreviewKeys();
            if (!AssetPreviewPopup.IsOpen && _previewRow == null) return;
            AssetPreviewPopup.IsOpen = false;
            AssetPreviewPopup.PlacementTarget = null;
            AssetPreviewBox.Opacity = 1.0;   // a held spacebar never leaves a stale dim
            _previewRow = null;
        }

        /// <summary>
        /// The one-measure preview content for a lane, or null when the lane's asset has
        /// no symbolic display. Today that means: a melody whose bars are metric voice
        /// bars — its first bar is copied into a free-standing measure of the asset's
        /// time signature. A-metric melodies (Solesmes) return null: the staff control
        /// deliberately does not render a-metric material. A composition-pane lane holds
        /// a ResourceRef and is resolved to its payload first.
        /// </summary>
        private IReadOnlyList<Measure>? PreviewMeasuresFor(AssetListItem item)
        {
            if (item.IsPlaceholder || !IsMelodyBacked(item.Category)) return null;

            var melody = item.Tag as MelodyAsset;
            // A tone row asset previews through its DERIVED melody rendering
            // (2026-08-05): the stored object has no note events, so the 12/4
            // quarter-note form is computed here and discarded after use.
            if (melody == null && item.Tag is ToneRowResource toneRow)
                melody = ToneRowMelodyRenderer.Render(toneRow);
            if (melody == null && item.Tag is ResourceRef reference)
            {
                var composition = GetActiveComposition();
                if (composition != null &&
                    composition.Resources.TryResolve(reference, out var payload))
                {
                    melody = payload as MelodyAsset;
                    if (melody == null && payload is ToneRowResource localRow)
                        melody = ToneRowMelodyRenderer.Render(localRow);
                }
            }

            if (melody == null || melody.Bars.IsDefaultOrEmpty) return null;
            if (melody.BarKind == SurfaceBarKind.Ametric) return null;
            if (melody.Bars[0] is not ChannelBar_Voice) return null;

            try
            {
                int beats = melody.TimeSignature?.Numerator ?? 4;
                int unit = melody.TimeSignature?.Denominator ?? 4;
                ulong barWidth = SchematicSurfaceEmitter.BarWidthForSignature(beats, unit);

                // Free-standing copies of ALL the melody's bars (the wheel pages through
                // them, opening on the first): the stored asset's bars must never be
                // attached to throwaway measures, so events are cloned into fresh bars.
                var measures = new List<Measure>(melody.Bars.Length);
                for (int i = 0; i < melody.Bars.Length; i++)
                {
                    if (melody.Bars[i] is not ChannelBar_Voice sourceBar) continue;
                    var measure = new Measure(i + 1, 1, beats, unit);
                    measure.StartTime = (ulong)i * barWidth;
                    measure.Duration = barWidth;
                    var bar = new ChannelBar_Voice(0, i + 1);
                    foreach (var evt in sourceBar.Events)
                    {
                        if (evt is ZyNote note) bar.AddEvent((ZyNote)note.Clone());
                        else if (evt is ZyRest rest) bar.AddEvent((ZyRest)rest.Clone());
                    }
                    measure.SetChannelBar(0, bar);
                    measures.Add(measure);
                }
                return measures.Count > 0 ? measures : null;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Assets",
                    $"Hover preview failed for '{item.DisplayName}': {ex.Message}");
                return null;
            }
        }

        private static void ApplyGroupedSource(ListBox listBox, List<AssetListItem> items)
        {
            var view = new ListCollectionView(items);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AssetListItem.GroupName)));
            listBox.ItemsSource = view;
        }

        /// <summary>
        /// Two-level grouping: asset type (top) then sub-folder. Known but empty
        /// sub-folders are kept visible via a placeholder row so they can be seen
        /// and used as drop targets. Unfiled assets sort above any sub-folders.
        /// </summary>
        private static void ApplyGroupedSourceWithFolders(ListBox listBox, List<AssetListItem> items)
        {
            var augmented = new List<AssetListItem>(items);

            // Every asset type and every known sub-folder stays visible, empty or
            // not. Placeholders keep an otherwise-itemless group on screen (an
            // empty CollectionView group does not render on its own).
            foreach (AssetCategory category in Enum.GetValues<AssetCategory>())
            {
                string catKey = category.ToString();
                var catItems = items.Where(i => i.Category == category).ToList();
                var presentFolders = catItems
                    .Where(i => i.FolderName.Length > 0)
                    .Select(i => i.FolderName)
                    .ToHashSet(StringComparer.CurrentCultureIgnoreCase);

                // Musica Semina's four sub-folders need no seeding: GetFolders
                // answers for that category from the declaration itself, so they
                // stand whether they hold anything or not and cannot be lost.
                var knownFolders = _folderRegistry.GetFolders(catKey);
                foreach (var folder in knownFolders)
                {
                    if (!presentFolders.Contains(folder))
                        augmented.Add(AssetListItem.Placeholder(category, folder));
                }

                // Keep the asset-type header visible when the type holds nothing
                // at all (no assets and no sub-folders).
                if (catItems.Count == 0 && knownFolders.Count == 0)
                    augmented.Add(AssetListItem.Placeholder(category, AssetFolderRegistry.Unfiled));
            }

            // Group order follows first-encounter order, so sort: by asset type,
            // unfiled before any sub-folder, then folder name. OrderBy is stable,
            // so each folder's items keep their existing relative order.
            // Musica Semina is the exception to the alphabetical folder
            // sort: its four sub-folders stand in the order he set them
            // (Motifs, Rows, Idée Fixe, Leitmotifs), so they sort by position
            // in that list. Every other category sorts by name as before.
            var ordered = augmented
                .OrderBy(i => (int)i.Category)
                .ThenBy(i => i.FolderName.Length == 0 ? 0 : 1)
                .ThenBy(DeclaredFolderRank)
                // A category with a DECLARED folder order must not then be sorted
                // alphabetically, or the declaration is undone — so its folder name
                // is held equal here and DeclaredFolderRank above decides alone.
                .ThenBy(i => i.Category == AssetCategory.SententiaeMusicae
                    ? string.Empty
                    : i.FolderName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            var view = new ListCollectionView(ordered);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AssetListItem.GroupName)));
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(AssetListItem.SubGroupName)));
            listBox.ItemsSource = view;
        }

        /// <summary>
        /// Sub-folder sort rank for a category whose folder ORDER is declared rather
        /// than alphabetical. Only Musica Semina is such a category — its four
        /// stand in the order the user gave them. Everything else answers 0, leaving
        /// the alphabetical sort that follows to decide.
        /// </summary>
        private static int DeclaredFolderRank(AssetListItem item)
        {
            if (item.Category != AssetCategory.SententiaeMusicae) return 0;
            for (int i = 0; i < Services.SententiaeMusicae.Subfolders.Count; i++)
            {
                if (string.Equals(Services.SententiaeMusicae.Subfolders[i], item.FolderName,
                        StringComparison.CurrentCultureIgnoreCase))
                    return i;
            }
            return Services.SententiaeMusicae.Subfolders.Count;
        }

        // ────────────────────────── Meter Management ──────────────────────────

        private void BtnEditSystemAsset_Click(object sender, RoutedEventArgs e)
        {
            var sel = GetSameCategorySelection(SystemAssetsList);
            if (sel.Count != 1) return;
            OpenEditorForItem(sel[0]);
        }

        private void BtnDeleteSystemAsset_Click(object sender, RoutedEventArgs e)
        {
            var sel = GetSameCategorySelection(SystemAssetsList);
            if (sel.Count == 0) return;
            DeleteSelection(sel);
        }

        // ────────────────────────── Same-category selection helpers ──────────────────────────

        /// <summary>
        /// Returns the current selection only if all items share the same
        /// AssetCategory; otherwise returns an empty list.
        /// </summary>
        private static List<AssetListItem> GetSameCategorySelection(ListBox list)
        {
            var picks = list.SelectedItems.Cast<object>()
                .OfType<AssetListItem>()
                .Where(p => !p.IsPlaceholder)
                .ToList();
            if (picks.Count == 0) return picks;
            var first = picks[0].Category;
            return picks.All(p => p.Category == first) ? picks : new List<AssetListItem>();
        }

        /// <summary>
        /// True if an editor is registered in <see cref="AssetEditorRegistry"/>
        /// for the asset under this list item.
        /// </summary>
        private static bool CanEditItem(AssetListItem item)
        {
            // Composition-pane items hold a ResourceRef; resolve to the underlying
            // asset for editor lookup.
            if (item.Tag is IEditableAsset editable)
                return AssetEditorRegistry.CanEdit(editable.EditorKey);

            // Composition melodies arrive as ResourceRef → known editor key "Melody".
            if (item.Tag is ResourceRef refKind)
            {
                return refKind.Kind switch
                {
                    ResourceKind.Melody => AssetEditorRegistry.CanEdit("Melody"),
                    _ => false,
                };
            }
            return false;
        }

        private void OpenEditorForItem(AssetListItem item)
        {
            var owner = Window.GetWindow(this);

            try
            {
                if (item.Tag is IEditableAsset)
                {
                    AssetEditorRegistry.OpenEditor(owner, item.Tag);
                    RefreshSystemAssets();
                    return;
                }

                // Composition pane: resolve ResourceRef → underlying asset.
                if (item.Tag is ResourceRef reference)
                {
                    var composition = GetActiveComposition();
                    if (composition != null &&
                        composition.Resources.TryResolve(reference, out var payload) &&
                        payload is not null)
                    {
                        AssetEditorRegistry.OpenEditor(owner, payload);
                    }
                }
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to edit asset:\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// True for the categories whose assets are MelodyAssets underneath.
        /// Musica Semina joined Melodies here on 2026-08-04, when tone
        /// rows moved into it: a row is still written and stored as a melody
        /// asset, so every path that opens, previews or deletes a melody has to
        /// reach it too. Without this the move would have quietly cost rows
        /// their double-click, their staff preview and their deletion.
        /// </summary>
        private static bool IsMelodyBacked(AssetCategory category)
            => category == AssetCategory.Melodies || category == AssetCategory.SententiaeMusicae;

        private static bool CanDeleteCategory(AssetCategory category) => category switch
        {
            AssetCategory.Meters => true,
            AssetCategory.Melodies => true,
            AssetCategory.SententiaeMusicae => true,
            AssetCategory.Rhythms => true,
            AssetCategory.Tunings => true,
            AssetCategory.HarmonicAnalyzers => true,
            AssetCategory.AssetTesting => true,
            AssetCategory.CounterpointAgents => true,
            AssetCategory.Palettes => true,
            AssetCategory.Idioms => true,
            _ => false,
        };

        /// <summary>
        /// Deletes the same-category selection from the appropriate registry.
        /// </summary>
        private void DeleteSelection(List<AssetListItem> selection)
        {
            if (selection.Count == 0) return;
            var category = selection[0].Category;

            string message = selection.Count == 1
                ? $"Are you sure you want to delete '{selection[0].DisplayName}'?"
                : $"Are you sure you want to delete {selection.Count} selected {category} assets?";

            // Pre-delete binding check: when the Diatonic Modal Monophony Studio is currently
            // editing one of the assets the user is about to delete, append a
            // stronger warning so the user can cancel BEFORE the destructive
            // action. This gates the deletion at the only place we can still
            // back out — once Remove() runs, the asset is gone from disk and
            // we have no clean way to keep an open studio that's editing it.
            if (category == AssetCategory.Melodies)
            {
                var studio = DiatonicModalMonophonyStudioWindow.Instance;
                if (studio != null)
                {
                    bool studioBoundToSelection = selection.Any(item =>
                        string.Equals(studio.LastGeneratedAssetId, item.Id, StringComparison.Ordinal)
                        || string.Equals(studio.CurrentRecipeAssetId, item.Id, StringComparison.Ordinal));
                    if (studioBoundToSelection)
                    {
                        message += "\n\nNote: The Diatonic Modal Monophony Studio is currently editing "
                                 + (selection.Count == 1 ? "this asset" : "one of these assets")
                                 + ". Deleting will close the studio and any unsaved edits there will be lost.";
                    }
                }
            }

            bool confirmed = Dialogs.MessageBoxLite.ShowConfirmOverride(
                message,
                "Confirm Delete",
                Window.GetWindow(this),
                overrideButtonText: "Delete",
                cancelButtonText: "Cancel");
            if (!confirmed) return;

            try
            {
                switch (category)
                {
                    case AssetCategory.Meters:
                        foreach (var item in selection)
                            if (item.Tag is ZyMeter m)
                                _meterRegistry.DeleteMeter(m.Id);
                        break;

                    case AssetCategory.SententiaeMusicae:
                    case AssetCategory.Melodies:
                        var deletedIds = new List<string>();
                        foreach (var id in selection.Select(s => s.Id).Distinct(StringComparer.Ordinal))
                        {
                            // A row lives in the tone row store (2026-08-05);
                            // the melody store is tried second for melodies and
                            // any legacy straggler the conversion left behind.
                            if (ToneRowAssetManager.Instance.Remove(id) || _melodyAssetManager.Remove(id))
                            {
                                deletedIds.Add(id);
                                // A deleted asset gives up its Musica Semina folder, or it
                                // would still count against Idée Fixe's one place and claim
                                // the next asset given its name (D335).
                                _folderRegistry.ForgetAsset(AssetCategory.SententiaeMusicae.ToString(), id);
                            }
                        }

                        if (deletedIds.Count > 0)
                            MelodyAssetsDeleted?.Invoke(this, new MelodyAssetsDeletedEventArgs(deletedIds));
                        break;

                    case AssetCategory.Rhythms:
                        foreach (var id in selection.Select(s => s.Id).Distinct(StringComparer.Ordinal))
                            _rhythmAssetRegistry.Delete(id);
                        break;

                    case AssetCategory.Tunings:
                        // Deleting a tuning from the library cannot reach a composition
                        // already written in it: that composition carries its own frozen
                        // copy (ruling D135 part 2), not a pointer to this entry.
                        foreach (var id in selection.Select(s => s.Id).Distinct(StringComparer.Ordinal))
                            _tuningAssetRegistry.Delete(id);
                        break;

                    case AssetCategory.HarmonicAnalyzers:
                        // RemoveProfile refuses the Default analyzer (its tested values).
                        foreach (var id in selection.Select(s => s.Id).Distinct(StringComparer.Ordinal))
                            _harmonicAnalyzerRegistry.RemoveProfile(id);
                        break;

                    case AssetCategory.AssetTesting:
                        foreach (var id in selection.Select(s => s.Id).Distinct(StringComparer.Ordinal))
                            _assetTestingRegistry.Delete(id);
                        break;

                    case AssetCategory.Palettes:
                        // A palette holds references only (D252), so deleting one
                        // touches none of the assets or attributes its buttons stood for.
                        foreach (var id in selection.Select(s => s.Id).Distinct(StringComparer.Ordinal))
                            PaletteAssetRegistry.Instance.Delete(id);
                        break;

                    case AssetCategory.Idioms:
                        // Deleting the record cannot reach a composition the idiom is
                        // installed in: that composition holds the idiom in its own
                        // idiom set, not a pointer to this record (D576).
                        foreach (var id in selection.Select(s => s.Id).Distinct(StringComparer.Ordinal))
                            IdiomAssetRegistry.Instance.Delete(id);
                        break;

                    case AssetCategory.CounterpointAgents:
                        // The lane item's Id is the agent's stable Guid; delete by it
                        // (falling back to the Tag's id when the string won't parse).
                        foreach (var item in selection)
                        {
                            if (Guid.TryParse(item.Id, out var agentId))
                                _agentLibrary.Delete(agentId);
                            else if (item.Tag is Services.Generators.Counterpoint.CounterpointStyleAgentDefinition def)
                                _agentLibrary.Delete(def.AgentId);
                        }
                        break;
                }

                RefreshSystemAssets();
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Failed to delete asset(s):\n\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ────────────────────────── Meter Description Helpers ──────────────────────────

        private static string? ExtractGroupingFromLabel(string? label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return null;

            int underscoreIndex = label.IndexOf('_');
            if (underscoreIndex < 0)
                return null;

            string groupingPart = label.Substring(underscoreIndex + 1);

            if (groupingPart is "Standard" or "Compound" or "Irregular")
                return null;

            return groupingPart.Replace("plus", "+");
        }

        private static string DetermineMeterType(int numerator, int denominator, out string? grouping)
        {
            grouping = null;

            if (numerator % 3 == 0 && numerator > 3)
                return "Compound";

            if (numerator % 2 == 0)
                return "Simple";

            if (IsIrregularPrime(numerator))
            {
                grouping = GetLikelyGrouping(numerator);
                return "Irregular";
            }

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
                return $"({grouping})";

            if (numerator % 3 == 0 && numerator > 3)
            {
                int dottedBeats = numerator / 3;
                return $"({dottedBeats}×3)";
            }

            if (numerator % 2 == 0)
            {
                if (numerator == 2) return "(2)";
                if (numerator == 4) return "(2×2)";
                if (numerator == 8) return "(2×2×2)";
                if (numerator == 16) return "(2×2×2×2)";
                return $"({numerator})";
            }

            return $"({numerator})";
        }

        private List<AssetListItem> GetSelectedSystemAssets()
        {
            return SystemAssetsList.SelectedItems.Cast<object>()
                .OfType<AssetListItem>()
                .ToList();
        }

        // ────────────────────────── Test Routine Support (used by Inspector) ──────────────────────────

        internal void BtnTestRoutine1_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var testComposition = Composition.CreateTestComposition();
                InjectArtifacts(testComposition);
                _currentComposition = testComposition;
                CompositionCreated?.Invoke(this, new CompositionEventArgs(testComposition));
                RefreshCompositionAssets();
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(Window.GetWindow(this), "Error", ex);
            }
        }

        internal void BtnTestRoutine2_Click(object sender, RoutedEventArgs e)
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
                RefreshCompositionAssets();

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

        internal void BtnTestRoutine3_Click(object sender, RoutedEventArgs e)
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

        internal void BtnTestRoutine7_Click(object sender, RoutedEventArgs e) => CreateTestComposition(2000);
        internal void BtnTestRoutine8_Click(object sender, RoutedEventArgs e) => CreateTestComposition(5000);

        private void CreateTestComposition(int measureCount)
        {
            Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);

            var testComposition = new Composition(surfaceChannelCount: 2, initialMeasureCount: Math.Max(1, measureCount))
            {
                Title = $"Test Composition - {measureCount} Measures",
                Tempo = 120
            };

            InjectArtifacts(testComposition);
            _currentComposition = testComposition;

            CompositionCreated?.Invoke(this, new CompositionEventArgs(testComposition));
            RefreshCompositionAssets();
        }

        // ────────────────────────── Logging Compatibility ──────────────────────────

        public void UpdateDebugInfo() { }

        public void LogPianoRollEvent(string message, PianoRollEventCategory category) { }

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

        // ────────────────────────── Helpers ──────────────────────────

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
            var total = composition.TotalDuration;
            if (total > 0)
                return new Span(0, total);

            return new Span(0, 1);
        }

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

                    if (measure.MeasureNumber % 8 == 0)
                    {
                        ulong restStart = measure.StartTime + quarter;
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

                    if (measure.MeasureNumber % 5 == 0)
                    {
                        ulong gapStart = measure.EndTime - eighth;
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
    }
}
