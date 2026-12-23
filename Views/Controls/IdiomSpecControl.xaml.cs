using System.Collections.Immutable;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Views.Controls.StyleTimeline;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Idiom creation control (formerly the modal IdiomEditorDialog, then the inline
    /// IdiomSpecBorder panel). Hosted by CompositionDialog in its own "Idiom" drop bar,
    /// shown when the Idiom button is clicked. One block of controls, centred in the
    /// control's width (D9 first amendment, 2026-12-03): left to right the idiom's own lanes, the
    /// Attributes button column, then the idiom's attribute list. Under the block, a
    /// bottom lane on a background of its own, holding Install and Cancel with their
    /// right end at the attribute list's right edge (D9 second amendment, 2026-12-12).
    /// <para>
    /// The lanes, top to bottom: Name (the user's own name for the definition); Idiom
    /// ID (slot buttons α β γ, enabled while their slot is unassigned); Load Installed
    /// Idiom or Define New Idiom (radio buttons, D576 second amendment); Idiom (a drop
    /// list, empty until chosen); Style (styles and style categories, D546 second
    /// amendment); Weight (slider + value, bounded by
    /// the Name text box's extent). Install raises <see cref="Committed"/> after
    /// validation; Cancel raises <see cref="Cancelled"/>; the drop bar's chevron also
    /// abandons the edit. The style-status text ("Style: Create New" / "Style: Accept
    /// Edits") was taken out by D9 first amendment.
    /// </para>
    /// The host reads Result, StyleName, AlephWeight, ResultSlot, StagedAttributes.
    /// </summary>
    public partial class IdiomSpecControl : UserControl
    {
        /// <summary>The Idiom built when the user commits. Null until a successful commit.</summary>
        public Idiom? Result { get; private set; }

        /// <summary>
        /// Raised when the user clicks Place and the idiom validates successfully. The
        /// host commits the result into its slot and rolls the drop bar shut (or, if it
        /// refuses — a duplicate style name — reports why and leaves the bar open).
        /// </summary>
        public event EventHandler? Committed;

        /// <summary>
        /// Raised when the user clicks Cancel: the create or edit is abandoned and the
        /// host rolls the drop bar shut, exactly as its chevron would.
        /// </summary>
        public event EventHandler? Cancelled;

        /// <summary>
        /// Raised when the user clicks Add in the attribute column. The host opens the
        /// Attributes drop bar for an idiom attribute; this control does not know about
        /// that bar.
        /// </summary>
        public event EventHandler? AttributeAddRequested;

        // No Mode attribute is asked for or required here (D476 first amendment, his word
        // 2026-11-18): a Diatonic Modal idiom is defined without its mode, which is given in
        // the Sketch, where channels and their key-mode signatures are assigned.

        /// <summary>
        /// System-defined idioms the user can specify for a composition. Each maps to the
        /// pitch <see cref="Syntax"/> used to build the underlying Idiom. The detailed
        /// configuration for an idiom lives in its own dedicated dialog, not here.
        /// </summary>
        private record IdiomItem(string DisplayName, Syntax Syntax)
        {
            public override string ToString() => DisplayName;
        }

        private static readonly IdiomItem[] Idioms =
        [
            new IdiomItem("Diatonic Modal", Syntax.DiatonicModalTempered),
            new IdiomItem("12-Tone Row", Syntax.ToneRow),

            // Free Chromaticism (his order 2026-08-29): all twelve pitch classes
            // available, governed by nothing. It is NOT a style under atonality —
            // atonality is one point on ITS continuum (chromatic tonality →
            // floating tonality → centric chromaticism → free atonality), so it
            // is a base idiom of its own. It carries no valuation and no
            // treatment operators, deliberately: what free chromaticism asserts
            // is the ABSENCE of a predetermined restriction on chromatic pitch
            // choice, leaving centers, regions and syntax to the composer.
            // Reuses the Syntax member Chromaticism, which was already declared
            // and used by nothing — so no enum member is added and no save alias
            // is needed (SystemKind round-trips by name).
            new IdiomItem("Free Chromaticism", Syntax.Chromaticism),
        ];

        /// <summary>
        /// The base idiom's name as the Idiom list shows it ("Diatonic Modal"), for a
        /// caller that holds only the idiom: the record of an installed idiom in System
        /// Assets carries it (D576). A syntax the list does not offer answers by its
        /// own name.
        /// </summary>
        internal static string BaseIdiomNameFor(Syntax syntax) =>
            Array.Find(Idioms, i => i.Syntax == syntax)?.DisplayName ?? syntax.ToString();

        /// <summary>One style available under a base idiom, in the Style lane's
        /// picker (his order 2026-08-11: "a real registered style list"). Built =
        /// false greys the entry out — a stub with no surface yet, the same
        /// convention the Atonalities menu (D114's Chromatic Atonality) uses.</summary>
        private sealed record IdiomStyleChoice(string Name, bool Built);

        private static readonly IdiomStyleChoice[] ToneRowStyles =
        {
            new("Motivic", Built: true),
            new("Serial", Built: false),
        };

        /// <summary>
        /// Diatonic Modal's registered styles are NOT re-typed here — they are
        /// read straight from <see cref="DiatonicModalityStyleCatalog"/>, the
        /// same 19-name vocabulary the Contrapuntal Styles window already uses
        /// (his order 2026-08-11, after finding that catalog already existed:
        /// "be sure it's wired into this registry"), so the two lists cannot
        /// drift apart. Composer entries (StyleSpanKind.Composer), if any are
        /// ever added there, are excluded — a composer is not a style name.
        /// </summary>
        private static readonly Lazy<IdiomStyleChoice[]> DiatonicModalStyles = new(() =>
            DiatonicModalityStyleCatalog.All
                .Where(span => span.Kind == StyleSpanKind.Style)
                .Select(span => span.Label)
                .Distinct()
                .Select(name => new IdiomStyleChoice(name, Built: true))
                .ToArray());

        /// <summary>
        /// Free Chromaticism's one style, itself (his words 2026-12-23: "eventually, we will assign
        /// styles to free chromaticism. For now, the idiom, free chromaticism can also be its
        /// singular style"; D599 first amendment, which ends D586's reading that it has none).
        /// </summary>
        private static readonly IdiomStyleChoice[] FreeChromaticStyles =
        {
            new(BaseIdiomNameFor(Syntax.Chromaticism), Built: true),
        };

        /// <summary>The registered styles for a base idiom's Syntax. Empty for an
        /// idiom (like every OTHER Syntax value, still pitch-organization kinds
        /// with no idiom entry yet) that has none registered.</summary>
        private static IReadOnlyList<IdiomStyleChoice> StylesFor(Syntax syntax) => syntax switch
        {
            Syntax.DiatonicModalTempered => DiatonicModalStyles.Value,
            Syntax.ToneRow => ToneRowStyles,
            Syntax.Chromaticism => FreeChromaticStyles,

            _ => Array.Empty<IdiomStyleChoice>(),
        };

        /// <summary>
        /// The styles of a style CATEGORY; empty for a name that is no category (D546 second
        /// amendment, his order 2026-12-12: "We should not have a category of substyle, only
        /// styles. The style drop list includes both fundamental styles and style categories,
        /// such as late Renaissance polyphony"). A category is shown in the Style list as an
        /// entry that opens a second list beside it with these styles, and is never itself the
        /// idiom's style. The style library names them, as it does for the Counterpoint Agent
        /// Studio's Style list, and a style with no values there yet is greyed (D599 second
        /// amendment, 2026-12-23: Lassus can be picked; Byrd is grey).
        /// </summary>
        private static IReadOnlyList<IdiomStyleChoice> StylesInCategory(string? category) =>
            category is null ? Array.Empty<IdiomStyleChoice>()
            : Services.Styles.StyleLibrary.Current.Index.Where(e => e.HeldBy == category)
                .Select(e => new IdiomStyleChoice(e.Name, Built: e.HasSettings)).ToArray();

        /// <summary>True for the name of a style category, a collection of styles: it names no
        /// style (his words 2026-12-23: "Late Renaissance polyphony is a collection of styles").</summary>
        internal static bool IsStyleCategory(string? name) => StylesInCategory(name).Count > 0;

        /// <summary>
        /// The category whose list holds the style <paramref name="name"/>, or null when
        /// the style stands in the Style list itself.
        /// </summary>
        internal static string? CategoryHoldingStyle(string? name) =>
            Services.Styles.StyleLibrary.Current.Entry(name)?.HeldBy;

        /// <summary>
        /// Gets the user-specified weight (0.0–1.0). Order is not set here — it is calculated
        /// automatically from weight. The highest weight gets Order 1; ties break by creation time.
        /// </summary>
        public double AlephWeight => WeightSlider?.Value ?? IdiomOrdering.DefaultWeight;

        /// <summary>
        /// One entry of the Idiom list while Load Installed Idiom is selected: an idiom
        /// recorded in System Assets, shown by its name (D576 third amendment), with the
        /// base idiom it is built on.
        /// </summary>
        private sealed record InstalledIdiomItem(Services.IdiomAsset Asset, IdiomItem Base)
        {
            public override string ToString() => Asset.Name;
        }

        /// <summary>
        /// The base idiom picked: the Idiom list's entry itself, or, while the list holds
        /// the installed idioms, the base idiom of the one loaded (not of an entry just
        /// picked there and not yet loaded). Null when none.
        /// </summary>
        private IdiomItem? SelectedBaseIdiom =>
            _listsInstalledIdioms ? _loadedItem?.Base : IdiomComboBox?.SelectedItem as IdiomItem;

        /// <summary>
        /// Gets the display name of the selected base idiom (e.g., "Diatonic Modal").
        /// </summary>
        public string IdiomName => SelectedBaseIdiom?.DisplayName ?? string.Empty;

        /// <summary>
        /// True when the base idiom offers a style that can be picked: a built style of its
        /// list, or a category holding one (D586).
        /// </summary>
        internal static bool OffersStyles(Syntax syntax) =>
            StylesFor(syntax).Any(s => StylesInCategory(s.Name) is { Count: > 0 } inCategory
                ? inCategory.Any(c => c.Built)
                : s.Built);

        /// <summary>
        /// D586 (his order 2026-12-16): an idiom is fully specified when it has its base
        /// idiom and, where the base idiom offers styles, a style (<see cref="StyleOf"/>).
        /// </summary>
        internal static bool IsFullySpecified(Models.IdiomIdRecord record) =>
            record.Idiom is { } idiom && (!OffersStyles(idiom.SystemKind) || StyleOf(record) is not null);

        /// <summary>
        /// The style an idiom ID holds, by its name; null when it has none. An idiom installed
        /// with no style carries its base idiom's name as its style (see <see cref="StyleName"/>),
        /// which is no style, except where the base idiom is its own style: Free Chromaticism.
        /// The name of a style category, in a piece made before 2026-11-24, is no style either.
        /// </summary>
        internal static string? StyleOf(Models.IdiomIdRecord record)
        {
            if (record.Idiom is not { } idiom) return null;
            string baseIdiom = BaseIdiomNameFor(idiom.SystemKind), style = record.StyleName?.Trim() ?? string.Empty;
            if (style.Length > 0 && style != baseIdiom && !IsStyleCategory(style)) return style;
            return IsItsOwnStyle(idiom.SystemKind) ? baseIdiom : null;
        }

        /// <summary>True for a base idiom that stands in its own style list: Free Chromaticism.</summary>
        private static bool IsItsOwnStyle(Syntax syntax) =>
            StylesFor(syntax).Any(s => s.Name == BaseIdiomNameFor(syntax));

        /// <summary>True when a style is picked in the Style list.</summary>
        private bool StyleIsPicked => !string.IsNullOrWhiteSpace(StyleComboBox?.PickedEntry as string);

        /// <summary>
        /// The style picked in the Style lane, falling back to the base idiom's
        /// display name when nothing is picked. Distinct style names are what
        /// allow two idioms built on the same base idiom to coexist in a
        /// composition. Was free-typed text; now a real pick from
        /// <see cref="StylesFor"/> (his order 2026-08-11). The lane moved under
        /// the Idiom lane and took the label "Style" on 2026-08-12; the label
        /// "Name" now belongs to <see cref="DefinitionName"/>.
        /// <para>
        /// D546 second amendment (2026-12-12): there are only styles. The style is what
        /// the Style box shows, the list's <see cref="DropList.PickedEntry"/>: a style
        /// picked in the list itself, or one picked in the list a style category opens
        /// beside it (Palestrina, reached through Late Renaissance polyphony). A
        /// category is never the idiom's style.
        /// </para>
        /// </summary>
        public string StyleName
        {
            get
            {
                string? picked = StyleComboBox?.PickedEntry as string;
                return !string.IsNullOrWhiteSpace(picked) ? picked! : IdiomName;
            }
        }

        /// <summary>
        /// The user's own name for this idiom-and-style definition, typed into the
        /// Name lane at the top of the idiom lanes (his order 2026-08-12). A style
        /// can be tweaked, so one base idiom with one style name can stand for
        /// several definitions that differ; this text is what tells them apart.
        /// <para>
        /// It is settable as well as readable so a caller with no window can drive
        /// the lane. The host stores it on the idiom ID's record at the commit and
        /// puts it back when that ID is opened again. It identifies nothing: the ID
        /// — α, β or γ — identifies the record, and this is the readable field
        /// inside it (his statement of 2026-08-12).
        /// </para>
        /// </summary>
        public string DefinitionName
        {
            get => DefinitionNameTextBox?.Text ?? string.Empty;
            set
            {
                if (DefinitionNameTextBox is not null) DefinitionNameTextBox.Text = value ?? string.Empty;
            }
        }

        // The Origin/Sequence lanes (and their locks) are not present in this panel.
        // These stable defaults keep the composition-level bookkeeping in CompositionDialog
        // compiling without reintroducing the removed UI.
        public bool IsOriginConstant => false;
        public bool IsSequenceLocked => false;
        public string SequenceText => string.Empty;
        public string OriginText => DefaultOriginBySyntax.GetValueOrDefault(
            SelectedBaseIdiom?.Syntax ?? Syntax.DiatonicModalTempered, "C");

        /// <summary>
        /// The attributes of the idiom currently being edited: REFERENCES to the
        /// attributes themselves, indexed by name, so an attribute's atoms, time shape
        /// and category membership travel with it. The list box shows them; the index is
        /// what refuses a name this idiom already has.
        /// <para>
        /// This control does NOT own the store. The host hands it one per idiom slot
        /// (see <see cref="UseAttributeStore"/>), so what is added here is still there
        /// when that idiom is opened again. Until it is handed one, it works on a
        /// scratch store of its own — that is the state during a create, before the
        /// commit resolves which slot the idiom lands in.
        /// </para>
        /// </summary>
        private AttributeIndex _attributes = new();

        /// <summary>
        /// Points this control at the store belonging to the idiom it is editing. The
        /// list box shows that store and every add lands in it, so the host's copy IS
        /// this control's copy — there is nothing to keep in step.
        /// </summary>
        public void UseAttributeStore(AttributeIndex store)
        {
            if (store is null || ReferenceEquals(store, _attributes)) return;

            _attributes = store;
            IdiomAttributesList.ItemsSource = _attributes;
        }

        /// <summary>
        /// The attributes currently staged on this idiom, in list order. During a
        /// create these sit on the control's own scratch store until the commit
        /// resolves which slot the idiom lands in; the host then carries them into
        /// that slot's store.
        /// </summary>
        public IReadOnlyList<ZyAttribute> StagedAttributes => _attributes;

        /// <summary>
        /// Puts an attribute on the idiom being edited. Refuses — returning false — a
        /// name this idiom already holds: a name is an attribute's identity, so the same
        /// name twice would be the same attribute twice.
        /// </summary>
        public bool TryAddAttribute(ZyAttribute attribute) => _attributes.TryAdd(attribute);

        /// <summary>Gets the count of attributes on this idiom.</summary>
        public int AttributesCount => _attributes.Count;

        /// <summary>
        /// Default origin (mode/tonic) used when building the Idiom for an idiom's syntax.
        /// </summary>
        private static readonly Dictionary<Syntax, string> DefaultOriginBySyntax = new()
        {
            [Syntax.DiatonicModalTempered] = "D",
            [Syntax.ToneRow] = "C",

            // Free Chromaticism has no center by definition, so this origin is
            // only the point the interval sequence below is counted from, not a
            // tonic the idiom asserts. C is the neutral choice.
            [Syntax.Chromaticism] = "C",
        };

        // Default diatonic interval sequence per syntax (1 = whole step, ½ = half step).
        private static readonly Dictionary<Syntax, string> DefaultSequenceBySyntax = new()
        {
            [Syntax.DiatonicModalTempered] = "1 ½ 1 1 1 ½ 1",  // Dorian (D)

            // Eleven consecutive half-steps from the origin visits every OTHER
            // pitch class exactly once and returns to the origin on a twelfth
            // (excluded, since TryConvertIntervalsToPitchClasses stops adding
            // once it lands back on the origin) — so this is the full chromatic
            // aggregate, all 12 pitch classes. The idiom's pitch-class set is
            // just "every pitch class is in play"; a specific row's ORDER is
            // separate content, held in Musica Semina > Rows.
            [Syntax.ToneRow] = "½ ½ ½ ½ ½ ½ ½ ½ ½ ½ ½",

            // Free Chromaticism takes the same full aggregate, and here it is
            // the whole of what the idiom says: every pitch class is available
            // and nothing orders or restricts them. Where the tone-row idiom
            // holds the row's ORDER as separate content, this idiom holds no
            // such content at all.
            [Syntax.Chromaticism] = "½ ½ ½ ½ ½ ½ ½ ½ ½ ½ ½",
        };

        // Mode/tonic letter to pitch class.
        private static readonly Dictionary<string, int> NoteToPitchClass = new()
        {
            ["C"] = 0, ["D"] = 2, ["E"] = 4, ["F"] = 5, ["G"] = 7, ["A"] = 9, ["B"] = 11
        };

        // Idiom ID button colors: white while the slot is unassigned (button enabled),
        // grey once an idiom is assigned to the slot (button disabled), highlight
        // border on the chosen ID (create) or the current ID (edit).
        private static readonly Brush UnassignedSlotBrush = FrozenBrush(0xFF, 0xFF, 0xFF);
        private static readonly Brush AssignedSlotBrush = FrozenBrush(0x55, 0x55, 0x55);
        private static readonly Brush ChosenSlotBorder = FrozenBrush(0x1D, 0xDD, 0xE0);

        // Frozen, as every brush shared across instances should be: an unfrozen static
        // brush belongs to the first thread that made it, and a control on any other
        // thread (each off-screen test runs on its own) cannot draw with it.
        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        // Per-slot assignment flags passed in at Open (true = that ID is taken).
        private readonly bool[] _slotAssigned = new bool[3];
        // The free ID the user clicked for the idiom being created; -1 = none chosen.
        private int _chosenSlot = -1;
        // Slot of the idiom being edited; -1 = create mode. An idiom's ID is fixed
        // once created (ruling 2026-07-13), so in edit mode every ID button is
        // disabled and the edited idiom's own button carries the highlight border.
        private int _editSlot = -1;

        public IdiomSpecControl()
        {
            InitializeComponent();

            IdiomComboBox.ItemsSource = Idioms;
            // Empty until the user picks an idiom.
            IdiomComboBox.SelectedIndex = -1;

            WeightSlider.ValueChanged += (_, __) => UpdateWeightDisplay();

            IdiomAttributesList.ItemsSource = _attributes;

            UpdateWeightDisplay();
        }

        /// <summary>
        /// The Style picker follows the chosen base idiom (his order
        /// 2026-08-11): picking a different idiom here refills it from
        /// <see cref="StylesFor"/> and clears any prior pick, since a style
        /// belongs to exactly one base idiom.
        /// <para>
        /// While the list holds the installed idioms (Load Installed Idiom, D576 third
        /// amendment), a pick there loads a copy of that idiom into the bar instead
        /// (<see cref="TryFillFromAsset"/>); a load refused puts the list back on the
        /// idiom loaded before, or on none.
        /// </para>
        /// </summary>
        private void IdiomComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_settingIdiomList) return;

            if (_listsInstalledIdioms)
            {
                if (IdiomComboBox.SelectedItem is InstalledIdiomItem picked
                    && !ReferenceEquals(picked, _loadedItem)
                    && !TryFillFromAsset(picked.Asset))
                {
                    // Refused: back on the idiom loaded before, once this pick has settled.
                    var before = _loadedItem;
                    Dispatcher.BeginInvoke(new Action(() => SelectInIdiomList(before)));
                }
                return;
            }

            RefreshStyleChoices();
            CommandManager.InvalidateRequerySuggested();
        }

        /// <summary>True while this control itself fills or selects in the Idiom list, so
        /// <see cref="IdiomComboBox_SelectionChanged"/> leaves the list as the code set it.</summary>
        private bool _settingIdiomList;

        /// <summary>Selects an entry of the Idiom list (null: none) without its being taken
        /// as the user's pick.</summary>
        private void SelectInIdiomList(object? entry)
        {
            _settingIdiomList = true;
            try { IdiomComboBox.SelectedItem = entry; }
            finally { _settingIdiomList = false; }
        }

        /// <summary>
        /// Refills the Style picker for the currently selected base idiom. An
        /// entry not yet built (Serial, for now) is added but disabled, so it
        /// shows without being pickable — the DropList honors a plain
        /// ComboBoxItem.IsEnabled the same way stock WPF does, and dims it
        /// (the disabled-entry trigger on the DropList style in Generic.xaml).
        ///
        /// <paramref name="preselect"/> restores a specific name (used by
        /// <see cref="Open"/> when reopening an existing idiom for editing). A
        /// name that no longer matches anything registered — a composition
        /// saved before this became a real list, holding a hand-typed name —
        /// is kept rather than silently dropped: it is added as its own entry
        /// and selected, so an old composition's style is never blanked out
        /// from under it.
        /// </summary>
        /// <remarks>
        /// D546 second amendment: a name of the list that is a style CATEGORY is added
        /// as a <see cref="DropListSubmenu"/> holding the category's styles, the ones
        /// not built as <see cref="DropListGreyedEntry"/>. A <paramref name="preselect"/>
        /// that is a style of a category is shown in the box and nothing is added to
        /// the list; one that names a category itself (an idiom saved while the
        /// category could be picked as a style) picks nothing, a category being no
        /// style (D599 second amendment). Free Chromaticism's one style is picked as the
        /// idiom is (D599 first amendment).
        /// </remarks>
        private void RefreshStyleChoices(string? preselect = null)
        {
            _settingStyle = true;
            try
            {
                StyleComboBox.Items.Clear();
                StyleComboBox.PickedEntry = null;

                if (SelectedBaseIdiom is not { } selected) return;

                if (IsItsOwnStyle(selected.Syntax)) preselect ??= selected.DisplayName;

                foreach (var style in StylesFor(selected.Syntax))
                {
                    var inCategory = StylesInCategory(style.Name);
                    if (inCategory.Count > 0)
                    {
                        StyleComboBox.Items.Add(new DropListSubmenu(
                            style.Name,
                            inCategory.Select(s => s.Built ? (object)s.Name : new DropListGreyedEntry(s.Name)).ToList()));
                        continue;
                    }

                    var item = new ComboBoxItem { Content = style.Name, IsEnabled = style.Built };
                    StyleComboBox.Items.Add(item);
                    if (style.Name == preselect)
                    {
                        StyleComboBox.SelectedItem = item;
                        StyleComboBox.PickedEntry = style.Name;
                    }
                }

                // A category named where a style is wanted names none: the box stays empty.
                if (preselect == null || StyleComboBox.PickedEntry != null || IsStyleCategory(preselect)) return;

                // A style of a category shown in this list: the box shows it.
                if (CategoryHoldingStyle(preselect) is { } category
                    && StyleComboBox.Items.OfType<DropListSubmenu>().Any(s => s.Label == category))
                {
                    StyleComboBox.PickedEntry = preselect;
                    return;
                }

                // A name typed by hand before this became a list: kept as an entry of its own.
                var legacyItem = new ComboBoxItem { Content = preselect };
                StyleComboBox.Items.Add(legacyItem);
                StyleComboBox.SelectedItem = legacyItem;
                StyleComboBox.PickedEntry = preselect;
            }
            finally { _settingStyle = false; }
        }

        /// <summary>True while this control itself is changing the Style list's entries
        /// or selection, so <see cref="StyleComboBox_SelectionChanged"/> leaves the box
        /// as the code set it.</summary>
        private bool _settingStyle;

        /// <summary>
        /// A style picked in the Style list itself becomes what the box shows (D546
        /// second amendment: the box shows <see cref="DropList.PickedEntry"/>, for a
        /// style of the list as for one of a category). A category can be selected only
        /// by code, a click on it opening its list instead; being no style, it then
        /// picks none and is not left selected.
        /// </summary>
        private void StyleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_settingStyle) return;

            switch (StyleComboBox.SelectedItem)
            {
                case ComboBoxItem { Content: string name }:
                    StyleComboBox.PickedEntry = name;
                    break;
                case DropListSubmenu:
                    ClearStyleListSelection();
                    StyleComboBox.PickedEntry = null;
                    break;
                default:
                    StyleComboBox.PickedEntry = null;
                    break;
            }
        }

        /// <summary>
        /// A style picked in a category's list: the house list has already put it in the
        /// box. The selection in the Style list itself is taken off, so the style that
        /// stood selected there can be picked again afterwards.
        /// </summary>
        private void StyleComboBox_SubmenuEntryPicked(object? sender, DropListSubmenuPickedEventArgs e)
            => ClearStyleListSelection();

        private void ClearStyleListSelection()
        {
            _settingStyle = true;
            try { StyleComboBox.SelectedIndex = -1; }
            finally { _settingStyle = false; }
        }

        /// <summary>
        /// Place: the commit. Validates the idiom, then raises <see cref="Committed"/>
        /// so the host can put it into its slot and roll the drop bar shut. A
        /// validation problem is reported here and leaves the editor open; a host
        /// refusal (duplicate style name) is reported by the host, likewise leaving
        /// the editor open.
        /// </summary>
        private void PlaceButton_Click(object sender, RoutedEventArgs e)
        {
            if (TryBuildResult()) Committed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Puts the cursor in the Name box with its text selected, so a name the host
        /// refused can be changed at once (D576 fourth amendment: Change the Name).
        /// </summary>
        internal void FocusNameBox()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                DefinitionNameTextBox.Focus();
                DefinitionNameTextBox.SelectAll();
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        /// <summary>
        /// Builds the idiom from the lanes into <see cref="Result"/>; a problem is reported
        /// and false returned. What Install does before the host installs the idiom; the
        /// host calls it itself when Save and Continue installs an idiom loaded unchanged
        /// (D586).
        /// </summary>
        internal bool TryBuildResult()
        {
            if (!TryBuildIdiom(out var idiom, out var error))
            {
                if (NoticeSink is { } sink) sink(error);
                else MessageBoxLite.Show(error, "Idiom Entry", Window.GetWindow(this));
                return false;
            }

            Result = idiom;
            return true;
        }

        /// <summary>
        /// Cancel: abandons the create or edit. The host rolls the drop bar shut,
        /// exactly as its chevron would.
        /// </summary>
        private void CancelIdiomButton_Click(object sender, RoutedEventArgs e)
        {
            Result = null;
            Cancelled?.Invoke(this, EventArgs.Empty);
        }

        private void AddAttributeButton_Click(object sender, RoutedEventArgs e)
        {
            AttributeAddRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Select: shows the attribute-selection placeholder above the editor (a second
        /// click hides it again). The placeholder is a container only — the selection
        /// dialog that will live there is not built yet. Its height is set to the
        /// editor area's own height at the moment it is shown, so the placeholder is
        /// the same size as the control it sits above; the drop bar's drawer sizes to
        /// its content while open, so the drawer grows with it.
        /// </summary>
        private void SelectAttributeButton_Click(object sender, RoutedEventArgs e)
        {
            if (AttributeSelectionPlaceholder.Visibility == Visibility.Visible)
            {
                AttributeSelectionPlaceholder.Visibility = Visibility.Collapsed;
                return;
            }

            // RootGrid currently holds only the block of controls and the bottom lane
            // (the placeholder is collapsed), so its ActualHeight IS the editor
            // area's height.
            AttributeSelectionPlaceholder.Height = RootGrid.ActualHeight;
            AttributeSelectionPlaceholder.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Answers Clear's question without a window: true clears. For the tests.
        /// </summary>
        internal Func<string, bool>? ClearAskOverride { get; set; }

        /// <summary>
        /// True when Clear would lose something: on an idiom opened for changing, always
        /// (its attributes leave the composition at once); on a new idiom, when anything
        /// has been entered: an attribute, a name, an ID chosen, an idiom picked, or a
        /// weight moved from where it starts.
        /// </summary>
        internal bool ClearWouldLoseWork =>
            _editSlot >= 0
            || _attributes.Count > 0
            || !string.IsNullOrWhiteSpace(DefinitionNameTextBox.Text)
            || _chosenSlot >= 0
            || SelectedBaseIdiom is not null
            || WeightSlider.Value != IdiomOrdering.DefaultWeight;

        /// <summary>
        /// The question Clear asks, naming what goes. On an idiom opened for changing the
        /// list IS that idiom's own store, so its attributes leave the composition at once
        /// and Cancel does not bring them back; the question says so.
        /// </summary>
        private string ClearQuestion()
        {
            int count = _attributes.Count;
            string attributes = count == 1 ? "the 1 attribute" : $"the {count} attributes";
            if (_editSlot >= 0)
            {
                string name = string.IsNullOrWhiteSpace(DefinitionNameTextBox.Text)
                    ? "this idiom"
                    : $"the idiom \"{DefinitionNameTextBox.Text.Trim()}\"";
                return count == 0
                    ? $"Clear empties this bar: the name, the idiom, the style and the weight. "
                      + $"Cancel afterwards leaves {name} as it was installed."
                    : $"Clear empties this bar and removes {attributes} of {name} from the "
                      + "composition now. Cancel afterwards does not bring them back.";
            }
            return count == 0
                ? "Clear empties this bar: the name, the ID chosen, the idiom, the style and the weight."
                : $"Clear empties this bar: the name, the ID chosen, the idiom, the style, the weight "
                  + $"and {attributes} in the list.";
        }

        /// <summary>
        /// Clear: empties this idiom's attributes and clears the idiom's own lanes
        /// (the typed name, chosen ID, idiom, style and weight) so the style can be
        /// started over. It asks first whenever something would be lost (ISS-265, under
        /// his rule of 2026-11-11, D212 fifth amendment: nothing is cleared without
        /// asking); with nothing entered it clears without a question. On an idiom opened
        /// for changing the list IS that idiom's own store, so its attributes go at once;
        /// whether they should wait for Install is ISS-265's open point, his.
        /// </summary>
        private void ClearAttributesButton_Click(object sender, RoutedEventArgs e)
        {
            if (ClearWouldLoseWork)
            {
                string question = ClearQuestion();
                bool clear = ClearAskOverride?.Invoke(question)
                    ?? MessageBoxLite.ShowConfirmOverride(
                        question, "Clear the Idiom", Window.GetWindow(this),
                        overrideButtonText: "Clear", cancelButtonText: "Keep It",
                        mode: MessageBoxLiteMode.DeletionWarning);
                if (!clear) return;
            }

            EmptyLanes();
            _chosenSlot = -1;
            UpdateIdiomIdButtons();
            ShowIdiomSource();
        }

        /// <summary>
        /// Empties the attributes, the name, the idiom, the style and the weight. The ID
        /// chosen is kept. Asks nothing: whoever calls it has asked.
        /// </summary>
        private void EmptyLanes()
        {
            _attributes.Clear();

            DefinitionNameTextBox.Clear();
            SelectInIdiomList(null);
            RefreshStyleChoices();
            WeightSlider.Value = IdiomOrdering.DefaultWeight;
            UpdateWeightDisplay();
            Result = null;
            _loadedContent = null;
            _loadedItem = null;
            CommandManager.InvalidateRequerySuggested();
        }

        // ── Load Installed Idiom / Define New Idiom (D576 second and third amendments) ──

        /// <summary>
        /// True while the Idiom list holds the idioms installed in System Assets in place
        /// of the base idioms: Load Installed Idiom is selected (D576 third amendment, his
        /// word 2026-12-16 to "should the Idiom drop-down list the installed idioms?":
        /// "Good idea. Do that.").
        /// </summary>
        private bool _listsInstalledIdioms;

        /// <summary>The entry of the Idiom list whose idiom stands loaded in the bar, or
        /// null.</summary>
        private InstalledIdiomItem? _loadedItem;

        /// <summary>Answers the question Load Installed Idiom asks before it empties the bar,
        /// without a window: true empties it. For the tests.</summary>
        internal Func<string, bool>? LoadAskOverride { get; set; }

        /// <summary>Takes a notice in place of the notification window. For the tests.</summary>
        internal Action<string>? NoticeSink { get; set; }

        /// <summary>Answers the question <see cref="TryFillFromAsset"/> asks without a
        /// window: true replaces what is entered. For the tests.</summary>
        internal Func<string, bool>? FillAskOverride { get; set; }

        /// <summary>Answers the question Define New Idiom asks without a window: true
        /// empties the bar. For the tests.</summary>
        internal Func<string, bool>? DefineNewAskOverride { get; set; }

        /// <summary>
        /// The content of the bar as it stood when an installed idiom was loaded into it,
        /// or null when none is loaded. While the bar still holds exactly this, nothing
        /// of the user's is in it: the idiom stands whole in System Assets.
        /// </summary>
        private string? _loadedContent;

        /// <summary>What the bar holds now, as the text <see cref="_loadedContent"/>
        /// is compared with. The ID chosen is not part of it.</summary>
        private string EditorContent() =>
            Services.IdiomAssetRegistry.ContentText(new Services.IdiomAsset
            {
                Name = DefinitionName,
                IdiomName = IdiomName,
                StyleName = StyleName,
                Weight = AlephWeight,
                Attributes = [.. _attributes.Select(Services.Serialization.CompositionMapper.ToDto)],
            });

        /// <summary>True while the bar holds a loaded idiom that has not been changed here.</summary>
        private bool HoldsLoadedIdiomUnchanged =>
            _loadedContent is not null && EditorContent() == _loadedContent;

        /// <summary>
        /// D586 (his order 2026-12-16: "until an idiom + style is fully specified (and
        /// installed if not pre-existing)"): true while the bar, creating a new idiom,
        /// holds an installed idiom loaded from System Assets, unchanged here, fully
        /// specified, with a free ID for it. Such an idiom already stands installed in
        /// System Assets, so Save and Continue installs it in the composition itself.
        /// </summary>
        internal bool HoldsLoadedIdiomReadyToInstall =>
            !_readOnly && _editSlot < 0
            && _loadedItem is not null && HoldsLoadedIdiomUnchanged
            && SelectedBaseIdiom is { } baseIdiom && (!OffersStyles(baseIdiom.Syntax) || StyleIsPicked)
            && ResultSlot >= 0;

        /// <summary>
        /// Checks the radio button that tells the truth: Load Installed Idiom while the
        /// Idiom list holds the installed idioms, Define New Idiom otherwise, and neither
        /// while an installed idiom of this composition is open for changing.
        /// </summary>
        private void ShowIdiomSource()
        {
            bool creating = _editSlot < 0;
            bool load = creating && _listsInstalledIdioms;
            LoadInstalledIdiomRadio.IsChecked = load;
            DefineNewIdiomRadio.IsChecked = creating && !load;
        }

        /// <summary>
        /// Load Installed Idiom (D576 second amendment, his order 2026-12-12: "Add a lane
        /// between the Idiom ID lane and the Idiom Droplet lane, and place two radio
        /// buttons in that lane"). By the third amendment (2026-12-16) the Idiom list under
        /// it then holds the idioms installed in System Assets, by name, in place of the
        /// base idioms, and drops open; a pick there loads a copy of that idiom into the
        /// bar (<see cref="TryFillFromAsset"/>). The bar is emptied for it, after asking
        /// when something is entered (D212); the ID chosen stays. A click on it while it is
        /// selected drops the list open again, to load another.
        /// </summary>
        private void LoadInstalledIdiomRadio_Click(object sender, RoutedEventArgs e)
        {
            if (!_readOnly && _editSlot < 0)
            {
                if (_listsInstalledIdioms)
                {
                    IdiomComboBox.OpenAndHoldUntilPointerArrives();
                }
                else if (Services.IdiomAssetRegistry.Instance.GetAll().Count == 0)
                {
                    Notice("System Assets holds no idiom yet. An idiom is recorded there when it is installed.");
                }
                else if (!FillWouldLoseWork || AskToEmpty(LoadAskOverride, "Load Installed Idiom",
                             "Load Installed Idiom empties this bar: " + WhatIsEntered() + "."))
                {
                    EmptyLanes();
                    ShowInstalledIdiomList();
                    IdiomComboBox.OpenAndHoldUntilPointerArrives();
                }
            }

            ShowIdiomSource();
        }

        /// <summary>
        /// Define New Idiom: the Idiom list holds the base idioms again, and a loaded idiom
        /// is taken out of the bar so a new one is defined from the beginning. A loaded
        /// idiom that was not changed here goes without a question, since it stands whole
        /// in System Assets; one changed here goes only after asking (D212). What was
        /// entered with no idiom loaded is left as it is, and so is the ID chosen.
        /// </summary>
        private void DefineNewIdiomRadio_Click(object sender, RoutedEventArgs e)
        {
            if (!_readOnly && _editSlot < 0 && _listsInstalledIdioms)
            {
                bool empty = _loadedContent is not null
                    && (HoldsLoadedIdiomUnchanged
                        || AskToEmpty(DefineNewAskOverride, "Define New Idiom",
                            "The idiom loaded into this bar has been changed here. Define New Idiom empties " +
                            "the bar: the name, the idiom, the style, the weight and the attributes.\n\n" +
                            "The idiom in System Assets stays as it is."));

                if (empty || _loadedContent is null)
                {
                    if (empty) EmptyLanes();
                    ShowBaseIdiomList();
                }
            }

            ShowIdiomSource();
        }

        /// <summary>Asks before the bar is emptied: Empty the Bar / Keep It. True empties.</summary>
        private bool AskToEmpty(Func<string, bool>? answer, string title, string question) =>
            answer?.Invoke(question)
            ?? MessageBoxLite.ShowConfirmOverride(
                question, title, Window.GetWindow(this),
                overrideButtonText: "Empty the Bar", cancelButtonText: "Keep It",
                mode: MessageBoxLiteMode.DeletionWarning);

        /// <summary>Names what is entered in the bar, for a question before it goes.</summary>
        private string WhatIsEntered()
        {
            int count = _attributes.Count;
            string attributes = count == 0 ? string.Empty
                : count == 1 ? " and the 1 attribute in the list"
                : $" and the {count} attributes in the list";
            return $"the name, the idiom, the style, the weight{attributes}";
        }

        /// <summary>The entries of the Idiom list while it holds the installed idioms.</summary>
        private readonly System.Collections.ObjectModel.ObservableCollection<InstalledIdiomItem> _installedEntries = new();

        /// <summary>
        /// Fills the Idiom list with the idioms installed in System Assets, in order of
        /// name, none selected. A record whose base idiom the list does not offer is left
        /// out.
        /// </summary>
        private void ShowInstalledIdiomList()
        {
            _installedEntries.Clear();
            foreach (var asset in Services.IdiomAssetRegistry.Instance.GetAll()
                         .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                if (Array.Find(Idioms, i => i.DisplayName == asset.IdiomName) is { } baseIdiom)
                    _installedEntries.Add(new InstalledIdiomItem(asset, baseIdiom));
            }

            ShowInIdiomList(_installedEntries, installed: true);
        }

        /// <summary>Puts the base idioms back in the Idiom list, none selected.</summary>
        private void ShowBaseIdiomList() => ShowInIdiomList(Idioms, installed: false);

        private void ShowInIdiomList(System.Collections.IEnumerable entries, bool installed)
        {
            _settingIdiomList = true;
            try
            {
                if (!ReferenceEquals(IdiomComboBox.ItemsSource, entries)) IdiomComboBox.ItemsSource = entries;
                IdiomComboBox.SelectedIndex = -1;
            }
            finally { _settingIdiomList = false; }

            _listsInstalledIdioms = installed;
            _loadedItem = null;
            RefreshStyleChoices();
        }

        private void Notice(string text)
        {
            if (NoticeSink is { } sink) sink(text);
            else NotificationWindow.Show(text, owner: Window.GetWindow(this));
        }

        /// <summary>
        /// True when loading an idiom into the editor would replace something entered: a
        /// name, an idiom picked, a weight moved from where it starts, or an attribute.
        /// The ID chosen is kept, so it does not count; nor does an idiom loaded before
        /// and not changed here, which stands whole in System Assets.
        /// </summary>
        internal bool FillWouldLoseWork =>
            !HoldsLoadedIdiomUnchanged
            && (_attributes.Count > 0
                || !string.IsNullOrWhiteSpace(DefinitionNameTextBox.Text)
                || SelectedBaseIdiom is not null
                || WeightSlider.Value != IdiomOrdering.DefaultWeight);

        /// <summary>
        /// Copies a recorded idiom into the editor: its name, base idiom, style, weight
        /// and attributes. A COPY, not a link: the attributes are made anew from the
        /// record, and nothing done here afterwards reaches the record until Install
        /// (which asks before it replaces a record that differs, D576). The ID chosen
        /// with α, β or γ is kept. Only while a new idiom is being created: an idiom
        /// opened for changing is not replaced this way. Asks first when something
        /// entered would be replaced (D212). False when nothing was copied.
        /// </summary>
        internal bool TryFillFromAsset(Services.IdiomAsset asset)
        {
            ArgumentNullException.ThrowIfNull(asset);
            if (_readOnly || _editSlot >= 0) return false;

            Idiom recorded;
            try { recorded = Services.Serialization.CompositionMapper.FromDto(asset.Idiom); }
            catch (Exception ex)
            {
                Notice($"The idiom \"{asset.Name}\" could not be read from System Assets: {ex.Message}");
                return false;
            }

            var baseIdiom = Array.Find(Idioms, i => i.Syntax == recorded.SystemKind);
            if (baseIdiom is null)
            {
                Notice($"The idiom \"{asset.Name}\" is built on \"{asset.IdiomName}\", which the Idiom list does not offer.");
                return false;
            }

            if (FillWouldLoseWork)
            {
                string question =
                    $"Load the idiom \"{asset.Name}\" from System Assets into this bar?\n\n" +
                    $"It replaces what is entered here: {WhatIsEntered()}.";
                bool replace = FillAskOverride?.Invoke(question)
                    ?? MessageBoxLite.ShowConfirmOverride(
                        question, "Load Installed Idiom", Window.GetWindow(this),
                        overrideButtonText: "Replace", cancelButtonText: "Keep It");
                if (!replace) return false;
            }

            // The Idiom list holds the installed idioms, and the one loaded is selected
            // there (D576 third amendment).
            if (!_listsInstalledIdioms) ShowInstalledIdiomList();
            var entry = _installedEntries.FirstOrDefault(i => i.Asset.Name == asset.Name);
            if (entry is null)
            {
                entry = new InstalledIdiomItem(asset, baseIdiom);
                _installedEntries.Add(entry);
            }
            SelectInIdiomList(entry);
            _loadedItem = entry;

            DefinitionNameTextBox.Text = asset.Name;
            // An idiom installed with no style picked carries its base idiom's name as
            // its style (see StyleName): nothing is picked for it here either.
            bool noStyle = string.IsNullOrWhiteSpace(asset.StyleName)
                || (asset.StyleName == baseIdiom.DisplayName && !IsItsOwnStyle(baseIdiom.Syntax));
            RefreshStyleChoices(noStyle ? null : asset.StyleName);
            WeightSlider.Value = Math.Clamp(asset.Weight, IdiomOrdering.MinWeight, IdiomOrdering.MaxWeight);

            _attributes.Clear();
            foreach (var attribute in asset.Attributes)
                _attributes.TryAdd(Services.Serialization.CompositionMapper.FromDto(attribute));

            UpdateWeightDisplay();
            Result = null;
            _loadedContent = EditorContent();
            ShowIdiomSource();
            CommandManager.InvalidateRequerySuggested();
            return true;
        }

        /// <summary>
        /// Prepares the panel for a create (initial == null) or edit, mirroring the former
        /// IdiomEditorDialog constructor parameters. Call before making the panel visible.
        /// </summary>
        public void Open(
            Idiom? initial = null,
            string? existingName = null,
            double? existingWeight = null,
            IReadOnlyList<bool>? slotAssigned = null,
            int editSlot = -1,
            AttributeIndex? attributes = null,
            string? existingDefinitionName = null)
        {
            Result = null;

            // Every open starts with the attribute-selection placeholder hidden.
            AttributeSelectionPlaceholder.Visibility = Visibility.Collapsed;

            // Every open starts on Define New Idiom: the Idiom list holds the base idioms
            // and no idiom is loaded.
            ShowBaseIdiomList();
            _loadedContent = null;

            _editSlot = editSlot;
            _chosenSlot = -1;

            // The Delete Idiom button acts on an installed idiom loaded back for
            // editing, so it is grayed (disabled, dimmed) during a create and enabled
            // at full opacity in edit mode (editSlot >= 0).
            DeleteIdiomButton.IsEnabled = editSlot >= 0;
            DeleteIdiomButton.Opacity = editSlot >= 0 ? 1.0 : 0.5;

            SetSlotAssignments(slotAssigned ?? new bool[3]);

            // An EDIT is handed the store of the idiom being edited, so its attributes
            // are shown again rather than lost. A CREATE has no store yet — which slot
            // the idiom lands in is not decided until the commit resolves it — so it
            // starts on an empty scratch store, and the host hands over the real one at
            // that commit.
            if (attributes is not null) UseAttributeStore(attributes);
            else UseAttributeStore(new AttributeIndex());

            // A fresh idiom starts with an empty selection (user must pick one) and
            // an empty style pick; an edit restores the prior values below.
            // The typed Name lane takes the name saved on the ID being edited, and is
            // empty for a create — so a previous ID's name is never left sitting on
            // the one now loaded.
            DefinitionNameTextBox.Text = existingDefinitionName ?? string.Empty;
            IdiomComboBox.SelectedIndex = -1;
            WeightSlider.Value = IdiomOrdering.DefaultWeight;

            if (initial != null)
            {
                var match = Array.Find(Idioms, i => i.Syntax == initial.SystemKind);
                if (match != null)
                {
                    IdiomComboBox.SelectedItem = match;
                }

                if (existingWeight is { } w)
                {
                    WeightSlider.Value = Math.Clamp(w, IdiomOrdering.MinWeight, IdiomOrdering.MaxWeight);
                }
            }

            // Refilled explicitly (not just left to the SelectionChanged handler
            // above) so the EXISTING name is restored as the pick, not left empty.
            // A style of a category (Palestrina) is shown in the Style box as any
            // other style is (D546 second amendment).
            RefreshStyleChoices(existingName);

            UpdateWeightDisplay();

            // Last: this open has just set the lanes and the ID buttons, so a
            // read-only editor re-imposes itself over what they decided.
            ApplyReadOnlyState();
        }

        /// <summary>
        /// Puts the editor into READ-ONLY mode, or takes it out again. Read-only is
        /// what D76 asks of the Composition Initialization window once a composition
        /// exists: it "shows what was set and takes no edits". So every lane and every
        /// button that would CHANGE something is disabled, while the lanes' values and
        /// the attribute list stay on screen and readable, and Cancel stays live so
        /// the editor can be closed again.
        /// <para>
        /// Deliberately NOT disabling the whole control: disabling a container grays
        /// its contents to the point of being hard to read, and the point of reopening
        /// this window is to LOOK at what was set.
        /// </para>
        /// </summary>
        public void SetReadOnly(bool readOnly)
        {
            _readOnly = readOnly;
            ApplyReadOnlyState();
        }

        /// <summary>
        /// Whether this editor is showing an idiom that may not be changed. It is
        /// sticky: <see cref="Open"/> and <see cref="UpdateIdiomIdButtons"/> both set
        /// button states of their own, so the mode is re-applied after them rather
        /// than being set once and quietly undone.
        /// </summary>
        private bool _readOnly;

        private void ApplyReadOnlyState()
        {
            bool live = !_readOnly;

            DefinitionNameTextBox.IsReadOnly = _readOnly;
            IdiomComboBox.IsEnabled = live;
            StyleComboBox.IsEnabled = live;
            WeightSlider.IsEnabled = live;

            SelectAttributeButton.IsEnabled = live;
            AddAttributeButton.IsEnabled = live;
            DeleteAttributeButton.IsEnabled = live;
            EditAttributeButton.IsEnabled = live;
            ClearAttributesButton.IsEnabled = live;

            // Load Installed Idiom / Define New Idiom are for a NEW idiom only (D576):
            // both greyed, neither checked, while an installed idiom is open for changing.
            LoadInstalledIdiomRadio.IsEnabled = live && _editSlot < 0;
            DefineNewIdiomRadio.IsEnabled = live && _editSlot < 0;
            ShowIdiomSource();

            // Install is the commit; with nothing editable there is nothing to commit.
            // Cancel stays live — it is the way out of the editor.
            PlaceButton.IsEnabled = live;

            // The ID buttons and Delete Idiom are driven by Open/UpdateIdiomIdButtons.
            // Read-only only ever takes them AWAY, never hands them back, so a taken
            // or create-mode state decided there still holds.
            if (_readOnly)
            {
                IdiomIdButton1.IsEnabled = false;
                IdiomIdButton2.IsEnabled = false;
                IdiomIdButton3.IsEnabled = false;
                DeleteIdiomButton.IsEnabled = false;
            }
        }

        /// <summary>
        /// Sets the host's per-slot assignment flags (true = that ID is taken) and
        /// refreshes the three Idiom ID buttons (α β γ).
        /// </summary>
        public void SetSlotAssignments(IReadOnlyList<bool> slotAssigned)
        {
            for (int i = 0; i < _slotAssigned.Length; i++)
            {
                _slotAssigned[i] = i < slotAssigned.Count && slotAssigned[i];
            }

            UpdateIdiomIdButtons();
        }

        /// <summary>
        /// The slot (ID) the committed idiom occupies: the edited idiom's own slot in
        /// edit mode; otherwise the free ID the user clicked, or — when the user chose
        /// none — the first free ID in the order α, β, γ. -1 when no ID is free.
        /// </summary>
        public int ResultSlot
        {
            get
            {
                if (_editSlot >= 0) return _editSlot;
                if (_chosenSlot >= 0) return _chosenSlot;
                for (int i = 0; i < _slotAssigned.Length; i++)
                {
                    if (!_slotAssigned[i]) return i;
                }

                return -1;
            }
        }

        /// <summary>
        /// Click on an Idiom ID button (create mode only — in edit mode the buttons
        /// are disabled because an idiom's ID is fixed once created): chooses that
        /// free ID for the idiom being created. A later click on a different free ID
        /// moves the choice.
        /// <para>If NO base idiom has been picked yet, the Idiom list below drops open
        /// (ruling D267, 2026-08-29): choosing the ID is the first step and picking the
        /// idiom is the next one, so the next step is put in front of the user instead
        /// of waiting to be found. It is held open until the pointer reaches it — see
        /// <see cref="DropList.OpenAndHoldUntilPointerArrives"/>. With an idiom already
        /// picked, nothing opens.</para>
        /// </summary>
        private void IdiomIdButton_Click(object sender, RoutedEventArgs e)
        {
            if (_editSlot >= 0) return;

            int slot = ReferenceEquals(sender, IdiomIdButton1) ? 0
                     : ReferenceEquals(sender, IdiomIdButton2) ? 1
                     : 2;
            if (_slotAssigned[slot]) return;

            _chosenSlot = slot;
            UpdateIdiomIdButtons();

            // Under Load Installed Idiom the list holds the installed idioms, and it drops
            // open the same way while none is loaded (D576 third amendment).
            if (!_readOnly && SelectedBaseIdiom is null)
                IdiomComboBox.OpenAndHoldUntilPointerArrives();
        }

        private void UpdateIdiomIdButtons()
        {
            ApplyIdiomIdButtonState(IdiomIdButton1, 0);
            ApplyIdiomIdButtonState(IdiomIdButton2, 1);
            ApplyIdiomIdButtonState(IdiomIdButton3, 2);

            // The colors above stay: they are what shows WHICH ID this is. Read-only
            // only takes the buttons' enabled state away again.
            if (_readOnly) ApplyReadOnlyState();
        }

        private void ApplyIdiomIdButtonState(Button button, int slot)
        {
            if (_editSlot >= 0)
            {
                // Edit mode: the ID cannot change, so every button is disabled. The
                // edited idiom's own button keeps a white character and the highlight
                // border so the current ID stays visible.
                bool current = slot == _editSlot;
                button.IsEnabled = false;
                button.Foreground = current ? UnassignedSlotBrush : AssignedSlotBrush;
                button.BorderBrush = current ? ChosenSlotBorder : AssignedSlotBrush;
                return;
            }

            if (_slotAssigned[slot])
            {
                button.IsEnabled = false;
                button.Foreground = AssignedSlotBrush;
                button.BorderBrush = AssignedSlotBrush;
            }
            else
            {
                button.IsEnabled = true;
                button.Foreground = UnassignedSlotBrush;
                button.BorderBrush = slot == _chosenSlot ? ChosenSlotBorder : UnassignedSlotBrush;
            }
        }

        private void UpdateWeightDisplay()
        {
            if (WeightValueDisplay != null && WeightSlider != null)
            {
                WeightValueDisplay.Text = WeightSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Parses an interval token to half-step count. "1" = whole step (2), "½"/"1/2"/"0.5" = half step (1).
        /// </summary>
        private static bool TryParseInterval(string token, out int halfSteps)
        {
            halfSteps = 0;
            var trimmed = token.Trim();

            if (trimmed is "½" or "1/2" or "0.5")
            {
                halfSteps = 1;
                return true;
            }

            if (trimmed == "1")
            {
                halfSteps = 2;
                return true;
            }

            if (trimmed is "1½" or "1.5" or "3/2")
            {
                halfSteps = 3;
                return true;
            }

            if (trimmed == "2")
            {
                halfSteps = 4;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Converts an interval sequence and origin to a pitch class set
        /// (origin + cumulative intervals mod 12).
        /// </summary>
        private static bool TryConvertIntervalsToPitchClasses(
            string sequenceText,
            string? originNote,
            out ImmutableArray<int> pitchClasses,
            out string error)
        {
            pitchClasses = ImmutableArray<int>.Empty;
            error = "";

            int originPc = 0;
            if (!string.IsNullOrEmpty(originNote) && NoteToPitchClass.TryGetValue(originNote.ToUpperInvariant(), out var pc))
            {
                originPc = pc;
            }

            var parts = sequenceText.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                error = "Sequence is empty.";
                return false;
            }

            var result = new List<int> { originPc };
            int current = originPc;

            foreach (var part in parts)
            {
                if (!TryParseInterval(part, out var halfSteps))
                {
                    error = $"'{part}' is not a valid interval.";
                    return false;
                }

                current = (current + halfSteps) % 12;
                if (current != originPc)
                {
                    result.Add(current);
                }
            }

            pitchClasses = [.. result];
            return true;
        }

        private bool TryBuildIdiom(out Idiom? idiom, out string error)
        {
            idiom = null;
            error = "";

            if (SelectedBaseIdiom is not { } selectedItem)
            {
                error = "Please select an idiom.";
                return false;
            }

            var syntax = selectedItem.Syntax;

            // D586 (his order 2026-12-16): an idiom is installed only fully specified, its
            // style picked where its base idiom offers styles.
            if (OffersStyles(syntax) && !StyleIsPicked)
            {
                error = "Please pick a style in the Style list.";
                return false;
            }

            // The idiom's pitch material is realized from its syntax defaults. Detailed
            // per-idiom configuration is performed in the idiom's own dedicated dialog.
            var origin = DefaultOriginBySyntax.GetValueOrDefault(syntax, "C");
            var sequence = DefaultSequenceBySyntax.GetValueOrDefault(syntax, "1 1 ½ 1 1 1 ½");

            if (!TryConvertIntervalsToPitchClasses(sequence, origin, out var pcs, out error))
            {
                return false;
            }

            if (!Idiom.ValidatePitchClassSet(pcs, out var validationMsg))
            {
                error = validationMsg ?? "Invalid pitch class set.";
                return false;
            }

            var idiomOrigin = IdiomOrigin.UserSpecified(origin);
            idiom = new Idiom(pcs, idiomOrigin, syntax);
            return true;
        }
    }
}
