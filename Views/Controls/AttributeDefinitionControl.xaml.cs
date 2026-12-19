using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The attribute a submit hands to the host, and the host's answer back.
    /// The host sets Accepted to false when it will not take the attribute — a
    /// name the destination already holds, say. That keeps the entry exactly as
    /// it stands, so what was wrong can be corrected and submitted again rather
    /// than typed out from the beginning.
    /// </summary>
    public sealed class AttributeDefinedEventArgs : EventArgs
    {
        public AttributeDefinedEventArgs(ZyAttribute attribute) => Attribute = attribute;

        /// <summary>The attribute as entered. The host owns it — its atoms are clones.</summary>
        public ZyAttribute Attribute { get; }

        /// <summary>True unless the host refuses the attribute. Set it false to refuse.</summary>
        public bool Accepted { get; set; } = true;
    }

    /// <summary>
    /// Reusable attribute definition control (2026-07-12 rework): builds ONE
    /// attribute — its name and its fixed time shape, picked from a glyph list,
    /// plus a LIST of atoms added one atom at a time — then raises
    /// <see cref="AttributeDefined"/> when the submit button hands it over. Each
    /// atom is a ZySymbol from the closed vocabulary, bare or carrying one typed
    /// value. The time shape is NOT an atom: it is a fixed property of every
    /// attribute (like its name and attribute type). The symbol list filters
    /// live as you type; values are entered inline; a bare Enter never submits
    /// anything — the labeled buttons are the only submits (standing ergonomics
    /// rule).
    /// <para>
    /// The control does not know where a finished attribute goes. Its host names
    /// the destination in <see cref="DestinationName"/> — "Composition", "Idiom",
    /// "Palette" — which finishes the submit button's caption, and the host is
    /// what puts the attribute there.
    /// </para>
    /// </summary>
    public partial class AttributeDefinitionControl : UserControl
    {
        /// <summary>
        /// Raised when the submit button hands over a complete attribute, for the
        /// host to put in the place the host named.
        /// </summary>
        public event EventHandler<AttributeDefinedEventArgs>? AttributeDefined;

        /// <summary>
        /// Raised when the control asks its host to put it away: after OK's submit
        /// was accepted, or when Cancel discards the entry. The host decides what
        /// "away" is — the Composition Initialization dialog rolls the Attributes
        /// drop bar shut; the sketch hides the control.
        /// </summary>
        public event EventHandler? CloseRequested;

        private string _destinationName = "";

        /// <summary>
        /// The name of the place a submitted attribute goes — "Composition",
        /// "Idiom", "Palette". The host sets it. It finishes the submit button's
        /// caption ("Add attribute to Composition") and says nothing to this
        /// control about what that place is: acting on it is the host's business.
        /// </summary>
        public string DestinationName
        {
            get => _destinationName;
            set
            {
                _destinationName = value ?? "";
                UpdateSubmitCaption();
            }
        }

        private string? _submitCaptionOverride;

        /// <summary>
        /// A caption that replaces the whole submit caption, destination and all.
        /// A host that opens the control on an attribute that already exists sets
        /// it, because such a submit changes that attribute rather than adding
        /// one anywhere: the sketch opens a placed attribute with "Apply the
        /// changes". Null (the default) keeps "Add attribute to &lt;destination&gt;".
        /// </summary>
        public string? SubmitCaptionOverride
        {
            get => _submitCaptionOverride;
            set
            {
                _submitCaptionOverride = value;
                UpdateSubmitCaption();
            }
        }

        private void UpdateSubmitCaption()
        {
            if (!string.IsNullOrEmpty(_submitCaptionOverride))
            {
                AddAttributeToButton.Content = _submitCaptionOverride;
                AddAttributeToButton.ToolTip = null;
                return;
            }

            // Global alone (D469): the library is the only place it goes. "Library" is
            // shorter than "Composition", so the caption still fits the column.
            bool libraryOnly = GoesGlobal && !GoesLocal;
            string place = libraryOnly ? "Library" : _destinationName;
            string placeLower = _destinationName.ToLowerInvariant();

            AddAttributeToButton.Content = SubmitCaption + (place.Length > 0 ? " " + place : "");
            AddAttributeToButton.ToolTip =
                libraryOnly ? "Add the attribute to the system attribute library, kept for every composition"
                : _destinationName.Length == 0 ? null
                : GoesGlobal ? $"Add the attribute to the {placeLower} and the system attribute library"
                : $"Add the attribute defined here to the {placeLower}";
            // Local's own words are on its help card in the XAML (2026-12-06), which
            // names the places a host may give; a tooltip set here would never show.
        }

        /// <summary>The submit caption before the host's destination name finishes it.</summary>
        private const string SubmitCaption = "Add attribute to";

        // Closed vocabulary, in ALPHABETIC order (D476, his order 2026-11-09: "When
        // symbols are added to the list box, they should be put in alphabetic order";
        // it was the enum's declaration order, which groups the symbols by kind).
        // Letter case is ignored in the ordering. TimeShape is excluded: it is a
        // fixed property of every attribute, set by its own picker, never an atom.
        // Range sentinels (MODES, ModesRangeEnd) are section boundaries, not
        // choosable symbols; ZySymbolGroups knows them (2026-11-17: told by name
        // ending before, which let the capital MODES into the list).
        internal static readonly string[] AllSymbolNames =
            Enum.GetNames(typeof(ZySymbol))
                .Where(n => n != nameof(ZySymbol.TimeShape))
                .Where(n => !ZySymbolGroups.IsSentinel(n))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToArray();

        /// <summary>
        /// How the Symbol box and the Value box read their text (his order 2026-11-17):
        /// Alphabetic, as part of a symbol's name; or Groups, as the name of a symbol
        /// group, "modes" showing all and only the mode symbols. The Alphabetic /
        /// Groups button sets it; a host or a test may set it here.
        /// </summary>
        public ZySymbolSearchMode SymbolSearchMode
        {
            get => _symbolSearchMode;
            set
            {
                if (_symbolSearchMode == value) return;
                _symbolSearchMode = value;
                bool groups = value == ZySymbolSearchMode.Groups;
                SplitBorderToggle.SetState(SearchModeToggle,
                    groups ? SplitBorderToggleState.Alternate : SplitBorderToggleState.Initial);
                SearchModeToggle.Content = groups ? "Groups" : "Alphabetic";
                // The list follows the setting whether or not a box is tied (D444
                // fifth amendment): with none tied nothing is typed, and the list
                // shows the whole of what the setting offers.
                ApplyFilter(TiedBox?.Text ?? "");
            }
        }

        /// <summary>
        /// The Alphabetic / Groups button (D521 first amendment). It switches the
        /// setting and leaves the tie as it stands; with no box tied, the list is tied
        /// to the Symbol box and the keyboard put there, so the next thing typed is
        /// searched for.
        /// </summary>
        private void SearchModeToggle_Click(object sender, RoutedEventArgs e)
        {
            SymbolSearchMode = _symbolSearchMode == ZySymbolSearchMode.Alphabetic
                ? ZySymbolSearchMode.Groups
                : ZySymbolSearchMode.Alphabetic;
            if (_symbolListTarget == SymbolListTarget.None) TieList(SymbolListTarget.SymbolBox);
            FocusTiedBox();
        }
        private ZySymbolSearchMode _symbolSearchMode = ZySymbolSearchMode.Alphabetic;

        // ── No Find box (D531 ninth amendment, his order 2026-12-14) ───────────
        //
        // His words: "The "Find:" search box controls are no longer needed. Remove
        // that Lane and increase the height of the list box that was below it to fill
        // the space above that's just been cleared." From 2026-11-28 (D531 fourth
        // amendment) to then a Find box under Search by held the same text as the box
        // the list was tied to. The tied box is framed in blue, as the list is, so what
        // is searched for is seen there.

        /// <summary>
        /// A letter typed while the symbol list has the keyboard goes into the box the
        /// list is tied to (the attribute's Sememe box when none is), and the keyboard
        /// with it, so the letters typed are seen and searched for there. The list's
        /// own jump to the first entry beginning with the letter showed nothing of what
        /// was typed. Until D531 ninth amendment the letter went into the Find box.
        /// </summary>
        private void SymbolList_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Text) || e.Text.Any(char.IsControl)) return;
            e.Handled = true;
            if (_symbolListTarget == SymbolListTarget.None) TieList(SymbolListTarget.SymbolBox);
            if (TiedBox is not { } box) return;
            box.Text += e.Text;
            FocusTiedBox();
        }

        /// <summary>Puts the keyboard in the box the list is tied to, the caret at the end of its text.</summary>
        private void FocusTiedBox()
        {
            if (TiedBox is not { } box) return;
            box.Focus();
            box.CaretIndex = box.Text.Length;
        }

        /// <summary>True while the list holds group names (the Groups setting, before a
        /// whole group name is in the box): a click on one asks for that group's
        /// symbols and chooses nothing.</summary>
        private bool _listShowsGroupNames;

        private readonly ObservableCollection<string> _filteredSymbols = new();
        private readonly ObservableCollection<Atom> _pendingAtoms = new();

        public AttributeDefinitionControl()
        {
            InitializeComponent();
            SymbolList.ItemsSource = _filteredSymbols;
            PendingList.ItemsSource = _pendingAtoms;
            // The list starts full (D444 fifth amendment, his words 2026-12-03:
            // "Whenever the Search by toggle is set to Alphabetic, it should show all
            // the elements in the list in alphabetic order"). Under D444 first
            // amendment it started empty and showed symbols only while tied to a box.
            ApplyFilter("");
            PopulateShapeCombo();
            foreach (var box in new[] { ValueBox, RangeLowBox, RangeHighBox })
            {
                box.PreviewTextInput += BoundedBox_PreviewTextInput;
                box.PreviewKeyDown += BoundedBox_PreviewKeyDown;
                DataObject.AddPastingHandler(box, BoundedBox_Pasting);
            }
            // Global / Local (D469): the submit's caption follows the pair.
            foreach (var box in new[] { GlobalAttributeCheck, LocalAttributeCheck })
            {
                box.Checked += (_, _) => UpdateSubmitCaption();
                box.Unchecked += (_, _) => UpdateSubmitCaption();
            }
            UpdateSubmitCaption();

            // The Attribute column, with the attribute's own value in it (D531 eleventh
            // amendment), is taller than the Atom column: the Atom column, which the
            // Symbol Search list and the atom list take their height from, is made at
            // least as tall, so the two lists reach the foot of the Attribute column.
            AttributeColumn.SizeChanged += (_, _) =>
                CentreColumn.MinHeight = Math.Max(AtomColumnFloor, AttributeColumn.ActualHeight);

            // The editor's own history (D444 sixth amendment) starts from the entry as it
            // opens; a pick in the attribute's Shape list or Global / Local is one step
            // each (and a pick in the Type list, until D394 fifth amendment took it away).
            // A Shape pick may tick the attribute's Carries a value or fix its value (D456
            // seventh amendment): that is part of the same step.
            _entryNow = CaptureEntry();
            ShapeCombo.SelectionChanged += (_, _) =>
                NoteListChange("Shape", s => s with { Shape = _entryNow.Shape, LoadedCurve = _entryNow.LoadedCurve, Value = _entryNow.Value });
            foreach (var box in new[] { GlobalAttributeCheck, LocalAttributeCheck })
            {
                box.Checked += (_, _) => NoteScopeChange();
                box.Unchecked += (_, _) => NoteScopeChange();
            }
        }

        private void NoteScopeChange() =>
            NoteListChange("Global / Local", s => s with { Global = _entryNow.Global, Local = _entryNow.Local });

        /// <summary>The Atom column's least height, which it had alone until the Attribute
        /// column grew taller (D531 eleventh amendment).</summary>
        private const double AtomColumnFloor = 240;

        // ── Undo and Redo in the editor (D444 sixth amendment) ─────────────────
        //
        // His words 2026-12-04, after changing an atom in the Palette Creation Studio:
        // "No undo, however, fix that". Until then Ctrl+Z in the editor reached only the
        // host (the studio's palette, the sketch's edits) and took back nothing entered
        // here. The editor now keeps its own history of the attribute being entered:
        // each change is a step — the attribute's symbol (the Sememe) chosen, Domain(s),
        // Shape, Global / Local, an atom added, an atom's edits applied, atoms removed or moved,
        // Clear — and Ctrl+Z takes the last one back, Ctrl+Shift+Z brings it forward. A
        // text box keeps its own typing undo. The name typed and not yet followed by
        // another change counts as one step of its own when Ctrl+Z is pressed outside the
        // Name box. A submit, Cancel, or an attribute opened here ends the history.

        /// <summary>The attribute being entered, as it stood at one moment.</summary>
        private sealed record EntryState(
            string Name, string? Primary,
            TimeShapeTarget Target, BasicCurveShape Shape, TimeCurve? LoadedCurve,
            IReadOnlyList<Atom> Atoms, bool Global, bool Local,
            AttributeValueEntry Value);

        /// <summary>
        /// The attribute's own value as its fields in the Attribute column stand (D533
        /// second amendment): Carries a value, the value type, the text of the Value box
        /// and the two range boxes, True or False, and the asset picked.
        /// </summary>
        private sealed record AttributeValueEntry(
            bool Carries, string? Type, string Text, string? Bool, string Low, string High,
            string? AssetName, string? AssetKind, string? AssetData);

        /// <summary>One change to the entry: what it was, in words, and the entry before and after it.</summary>
        private sealed record EntryStep(string What, EntryState Before, EntryState After);

        private readonly List<EntryStep> _entryUndo = new();
        private readonly List<EntryStep> _entryRedo = new();

        /// <summary>The entry as the last step left it (or the last undo, redo or reset).</summary>
        private EntryState _entryNow;

        /// <summary>Above zero while the program itself changes several things at once
        /// (a clear, an undo): the lists' own change events are then no steps.</summary>
        private int _noteHold;

        /// <summary>For the tests: what Ctrl+Z in the editor would take back, or null.</summary>
        internal string? NextEntryUndo => _entryUndo.Count > 0 ? _entryUndo[^1].What : null;

        /// <summary>For the tests: what Ctrl+Shift+Z in the editor would bring forward, or null.</summary>
        internal string? NextEntryRedo => _entryRedo.Count > 0 ? _entryRedo[^1].What : null;

        private EntryState CaptureEntry() => new(
            AttributeNameBox.Text, _primarySymbol,
            SelectedTarget(), SelectedShape(), _loadedTimeCurve?.Clone(),
            _pendingAtoms.Select(a => a.Clone()).ToList(),
            GlobalAttributeCheck.IsChecked == true, LocalAttributeCheck.IsChecked == true,
            CaptureAttributeValue());

        private AttributeValueEntry CaptureAttributeValue() => new(
            AttributeHasValueCheck.IsChecked == true, SelectedAttributeValueType(),
            AttributeValueBox.Text, (AttributeBoolValueCombo.SelectedItem as ComboBoxItem)?.Content as string,
            AttributeRangeLowBox.Text, AttributeRangeHighBox.Text,
            _attributeAssetName, _attributeAssetKind, _attributeAssetData);

        private static bool SameEntry(EntryState a, EntryState b) =>
            a.Name == b.Name
            && a.Primary == b.Primary && a.Target == b.Target && a.Shape == b.Shape
            && a.Global == b.Global && a.Local == b.Local
            && a.Value == b.Value
            && new Atom { TimeCurve = a.LoadedCurve }.SameContentAs(new Atom { TimeCurve = b.LoadedCurve })
            && a.Atoms.Count == b.Atoms.Count
            && a.Atoms.Zip(b.Atoms).All(p => p.First.SameContentAs(p.Second));

        private bool NotingSteps => _noteHold == 0 && !_loadingAttribute && !_revertingTarget;

        /// <summary>The entry as it stands becomes the newest step when it differs from
        /// the last; whatever Ctrl+Shift+Z could bring forward goes.</summary>
        private void NoteEntryChange(string what)
        {
            if (!NotingSteps) return;
            var now = CaptureEntry();
            if (SameEntry(now, _entryNow)) return;
            _entryUndo.Add(new EntryStep(what, _entryNow, now));
            _entryRedo.Clear();
            _entryNow = now;
        }

        /// <summary>
        /// A list's pick, already made when its change event arrives: the entry with that
        /// list's own part as the last step left it (<paramref name="asItWas"/>) is
        /// noted first, so a name typed meanwhile is a step of its own, and then the pick.
        /// </summary>
        private void NoteListChange(string what, Func<EntryState, EntryState> asItWas)
        {
            if (!NotingSteps) return;
            var now = CaptureEntry();
            var before = asItWas(now);
            if (!SameEntry(before, _entryNow))
            {
                _entryUndo.Add(new EntryStep("typing", _entryNow, before));
                _entryNow = before;
            }
            if (SameEntry(now, _entryNow)) return;
            _entryUndo.Add(new EntryStep(what, _entryNow, now));
            _entryRedo.Clear();
            _entryNow = now;
        }

        /// <summary>The history ends: the entry as it stands is where the next one starts.</summary>
        private void ResetEntryHistory()
        {
            _entryUndo.Clear();
            _entryRedo.Clear();
            _entryNow = CaptureEntry();
        }

        /// <summary>Takes the last change to the entry back. False when there is none.</summary>
        internal bool UndoEntry()
        {
            NoteEntryChange("typing");
            if (_entryUndo.Count == 0) return false;
            var step = _entryUndo[^1];
            _entryUndo.RemoveAt(_entryUndo.Count - 1);
            _entryRedo.Add(step);
            RestoreEntry(step.Before);
            TraceLogger.LogInspectorEvent("Attribute editor", $"Undo: {step.What}.");
            return true;
        }

        /// <summary>Brings the last change taken back forward again. False when there is
        /// none, or when the entry was changed since the undo.</summary>
        internal bool RedoEntry()
        {
            NoteEntryChange("typing");
            if (_entryRedo.Count == 0) return false;
            var step = _entryRedo[^1];
            _entryRedo.RemoveAt(_entryRedo.Count - 1);
            _entryUndo.Add(step);
            RestoreEntry(step.After);
            TraceLogger.LogInspectorEvent("Attribute editor", $"Redo: {step.What}.");
            return true;
        }

        /// <summary>
        /// Ctrl+Z takes the last change to the entry back and Ctrl+Shift+Z brings it
        /// forward, anywhere in the editor except in a text box, which takes back its own
        /// typing. True when the keys are the editor's: then they reach nothing else, even
        /// with nothing to take back.
        /// </summary>
        internal bool EntryUndoKey(Key key, ModifierKeys modifiers, object? source)
        {
            if (key != Key.Z) return false;
            if ((modifiers & ModifierKeys.Control) == 0) return false;
            if ((modifiers & ModifierKeys.Alt) != 0) return false;
            if (source is TextBox) return false;
            if ((modifiers & ModifierKeys.Shift) != 0) RedoEntry();
            else UndoEntry();
            return true;
        }

        /// <summary>
        /// Puts the entry back as it stood: name, the attribute's symbol (the Sememe),
        /// Domain(s) and Shape, Global / Local, the atoms. The Atom section below is left as
        /// it is, except that an atom open there to be edited stays open only while the
        /// list still holds it, unchanged, in its place and Domain(s) still reads Atoms;
        /// otherwise the section goes back to entering a new atom.
        /// </summary>
        private void RestoreEntry(EntryState state)
        {
            _noteHold++;
            _loadingAttribute = true;
            try
            {
                int editedAt = -1;
                for (int i = 0; i < _pendingAtoms.Count; i++)
                    if (ReferenceEquals(_pendingAtoms[i], _editedAtom)) { editedAt = i; break; }
                var edited = _editedAtom;

                _pendingAtoms.Clear();
                foreach (var atom in state.Atoms) _pendingAtoms.Add(atom.Clone());

                AttributeNameBox.Text = state.Name;
                AttributeNameBox.CaretIndex = state.Name.Length;

                UntieList();
                _primarySymbol = state.Primary;
                WriteChoice(SymbolFilterBox, state.Primary ?? "");

                _loadedTimeCurve = state.LoadedCurve?.Clone();
                SelectTarget(state.Target);
                if (HasOwnShape(state.Target)) SelectShape(state.Shape);
                else ShapeCombo.SelectedItem = null;

                GlobalAttributeCheck.IsChecked = state.Global;
                LocalAttributeCheck.IsChecked = state.Local;

                RestoreAttributeValue(state.Value);

                if (edited != null)
                {
                    if (editedAt >= 0 && editedAt < _pendingAtoms.Count
                        && _pendingAtoms[editedAt].SameContentAs(edited)
                        && HasAtomShapes(state.Target))
                        _editedAtom = _pendingAtoms[editedAt];
                    else
                        ClearAtomEntry();
                }
                if (!HasAtomShapes(state.Target) && _editedAtom == null)
                    SelectAtomShape(BasicCurveShape.None);
            }
            finally
            {
                _loadingAttribute = false;
                _noteHold--;
            }
            ApplyTargetEnabling();
            ApplyValueRules();
            UpdateSubmitCaption();
            _entryNow = CaptureEntry();
        }

        // ── The name is the user's (D538 first amendment) ──────────────────────
        //
        // His note on the Name help card, 2026-12-07: "A symbol should not be placed as
        // a name. Generally they should be be distinct, and a message box warning given
        // if the user makes them identical." Until then the program wrote a name into
        // the Name box from the Sememe and the atoms (D538 (2)). It writes nothing
        // there now: the name is typed by the user, and a name that is the Sememe over
        // again is asked about at the submit.

        /// <summary>True while <see cref="LoadAttribute"/> fills the entry.</summary>
        private bool _loadingAttribute;

        /// <summary>
        /// Answers the question asked when the name is the same as the Sememe, without a
        /// window: true uses the name anyway. For the tests.
        /// </summary>
        internal Func<string, bool>? NameIsSememeAskOverride { get; set; }

        /// <summary>
        /// Whether the name is the Sememe over again: the symbol as the vocabulary writes
        /// it ("TextureDensity") or in separate words ("Texture Density"), letter case and
        /// spaces ignored.
        /// </summary>
        internal static bool NameIsTheSememe(string name, ZySymbol sememe)
        {
            if (sememe == ZySymbol.Undefined) return false;
            static string Bare(string text) =>
                new string(text.Where(c => !char.IsWhiteSpace(c) && c != '_').ToArray());
            return string.Equals(Bare(name), Bare(sememe.ToString()), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The warning his note orders, asked at the submit when the user has made the
        /// name and the Sememe identical: true to use the name anyway. Not asked where
        /// the name cannot be changed (the Name box read-only or greyed out), nor of an
        /// attribute opened here whose name and Sememe were identical already and are
        /// both as they arrived: the user did not make them so in this entry.
        /// </summary>
        private bool MayUseNameThatIsTheSememe(ZyAttribute attribute)
        {
            if (!NameIsTheSememe(attribute.Name, attribute.PrimarySymbol)) return true;
            if (AttributeNameBox.IsReadOnly || !AttributeNameBox.IsEnabled) return true;
            if (_openedAttribute is { } opened
                && opened.PrimarySymbol == attribute.PrimarySymbol
                && string.Equals(opened.Name?.Trim(), attribute.Name, StringComparison.Ordinal))
                return true;

            string text =
                $"The name \"{attribute.Name}\" is the same as the Sememe. " +
                "Searches look for an attribute by its name and by its Sememe, so the two should differ.";
            return NameIsSememeAskOverride?.Invoke(text) ?? MessageBoxLite.ShowConfirmOverride(
                text, "Attribute Entry", Window.GetWindow(this),
                overrideButtonText: "Use It Anyway", cancelButtonText: "Change the Name",
                mode: MessageBoxLiteMode.InvalidOperation);
        }

        // ── Global / Local (D469) ──────────────────────────────────────────────

        private bool _showsScopeChoice = true;

        /// <summary>
        /// Whether the Global / Local pair is offered (D469). True by default. A host
        /// whose submit has a destination rule of its own sets it false — the Palette
        /// Creation Studio, whose System / Local switch decides (D260), and the
        /// sketch's window for changing an attribute already placed — and the submit
        /// then hands the attribute to the host alone, as before the pair was wired.
        /// </summary>
        public bool ShowsScopeChoice
        {
            get => _showsScopeChoice;
            set
            {
                _showsScopeChoice = value;
                ScopeLane.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                UpdateSubmitCaption();
            }
        }

        /// <summary>Local is ticked: the host's own place takes the attribute.</summary>
        private bool GoesLocal => !_showsScopeChoice || LocalAttributeCheck.IsChecked == true;

        /// <summary>Global is ticked: the system attribute library takes it too.</summary>
        private bool GoesGlobal => _showsScopeChoice && GlobalAttributeCheck.IsChecked == true;

        /// <summary>The pair at rest (D469): Local ticked, Global not.</summary>
        private void ResetScopeChoice()
        {
            GlobalAttributeCheck.IsChecked = false;
            LocalAttributeCheck.IsChecked = true;
        }

        /// <summary>
        /// Whether the system attribute library already holds a name. The library
        /// itself unless a test puts a stand-in here, so no test writes into the
        /// user's real library.
        /// </summary>
        internal Func<string, bool> SystemLibraryHolds { get; set; } =
            name => SystemAttributeLibrary.Instance.Contains(name);

        /// <summary>Puts an attribute in the system attribute library (see <see cref="SystemLibraryHolds"/>).</summary>
        internal Func<ZyAttribute, bool> SystemLibraryAdd { get; set; } =
            attribute => SystemAttributeLibrary.Instance.TryAdd(attribute);

        /// <summary>Where a refusal is reported: a dialog unless a test listens here.</summary>
        internal Action<string>? ErrorSink { get; set; }

        /// <summary>
        /// The Type the attribute being entered carries (D394 fifth amendment, his words
        /// 2026-12-06: "We're going to eliminate the type parameter from attributes and
        /// rely on the primary attributes' semantic symbol instead"). The Type drop list
        /// (D394 second amendment) is gone from the editor, its place in the top lane
        /// taken by the Sememe box (D531 sixth amendment); the Type itself stays in the
        /// attribute until the next phase takes it out. Until then an attribute opened
        /// here keeps the Type it arrived with, unseen and unchanged, and a new one is
        /// Undefined. A MIDI attribute so opened keeps its fixed value types (D459).
        /// </summary>
        private AttributeType _attributeType = AttributeType.Undefined;

        /// <summary>For the tests: the Type the entry carries.</summary>
        internal AttributeType CarriedType => _attributeType;

        /// <summary>
        /// Fills the entry with an attribute that already exists, so it can be
        /// read and changed rather than built from nothing. The atoms are cloned
        /// in: nothing here touches the attribute handed in, and a submit hands
        /// back a new attribute for the host to do what it likes with.
        /// </summary>
        public void LoadAttribute(ZyAttribute attribute)
        {
            if (attribute == null) throw new ArgumentNullException(nameof(attribute));

            ClearDefinition();
            ClearAtomEntry();

            _loadingAttribute = true;
            try { FillFrom(attribute); }
            finally { _loadingAttribute = false; }

            // Kept so Cancel can tell whether anything was changed; Clear is not offered
            // while an existing attribute is open (it would empty what the host is
            // changing), and comes back when the entry is emptied.
            _openedAttribute = attribute.Clone();
            ClearEntryButton.Visibility = Visibility.Collapsed;
            // Another attribute: the history of the one before ends (D444 sixth amendment).
            ResetEntryHistory();
        }

        /// <summary>The attribute <see cref="LoadAttribute"/> opened, as it was then; null
        /// while a new attribute is being entered.</summary>
        private ZyAttribute? _openedAttribute;

        /// <summary>
        /// True when the entry holds work that leaving it would lose: changes to the
        /// attribute opened here, or anything entered for a new one
        /// (<see cref="HoldsUnsavedWork"/> against the attribute opened, if any).
        /// </summary>
        public bool HoldsEntryWork => HoldsUnsavedWork(_openedAttribute);

        /// <summary>
        /// Answers the question Clear and Cancel ask, without a window: returns the
        /// index of the choice (0 submit first, 1 discard) or -1 to keep the entry. For
        /// the tests.
        /// </summary>
        internal Func<string, int>? LeaveEntryAskOverride { get; set; }

        /// <summary>
        /// Whether the entry may be emptied (his principle 2026-11-11: nothing is
        /// cleared without asking). With nothing entered that would be lost, true at
        /// once. Otherwise he is asked: submit first and then go on, go on without
        /// submitting, or keep the entry. A submit that fails keeps the entry.
        /// <paramref name="then"/> finishes the choices' wording: "clear", "close". A host
        /// asks it too, before it puts the entry to another use (the Palette Creation
        /// Studio, before opening a palette button's attribute here, D258 fifth amendment).
        /// </summary>
        public bool MayLeaveEntry(string then)
        {
            if (!HoldsUnsavedWork(_openedAttribute)) return true;

            bool editing = _openedAttribute != null;
            string text = editing
                ? $"The changes to \"{_openedAttribute!.DisplayName}\" have not been applied."
                : "The attribute being entered here has not been added anywhere yet.";
            var choices = new[]
            {
                $"{AddAttributeToButton.Content}, then {then}",
                editing ? $"Discard the changes and {then}" : $"Discard it and {then}",
            };
            int pick = LeaveEntryAskOverride != null
                ? LeaveEntryAskOverride(text)
                : MessageBoxLite.ShowChoices(text, "Attribute Not Saved", Window.GetWindow(this),
                    choices, cancelButtonText: "Keep It");
            return pick switch
            {
                0 => SubmitAttribute(),
                1 => true,
                _ => false,
            };
        }

        /// <summary>
        /// True when the entry holds work that leaving it would lose (his principle
        /// 2026-11-11: nothing clears his work without asking first). Given the attribute
        /// the entry was opened on, <paramref name="loaded"/>: true when the entry now
        /// differs from it. Given none: true when anything has been entered — the
        /// attribute's symbol, an atom, a time shape, or a name typed by hand.
        /// An atom whose symbol is chosen in the Atom section but not yet added counts in
        /// both cases.
        /// </summary>
        public bool HoldsUnsavedWork(ZyAttribute? loaded)
        {
            // An atom of the list open to be changed counts only when the section now
            // differs from it (D456 second amendment); an atom being entered, always.
            if (_editedAtom != null ? AtomEntryDiffers() : _chosenSymbol != null) return true;
            if (loaded == null)
                return _primarySymbol != null
                    || _pendingAtoms.Count > 0
                    || SelectedTarget() != TimeShapeTarget.None
                    || AttributeHasValueCheck.IsChecked == true
                    || AttributeNameBox.Text.Trim().Length > 0;

            // An attribute that arrived with no time shape shows as a Curve still to be
            // drawn (FillFrom), so it is compared as one; one on Both that arrived with no
            // value of its own (made before D533 second amendment) shows the value Both
            // fixes, so it is compared with that value.
            var then = loaded.Clone();
            then.TimeShape ??= BasicCurveShape.Curve;
            if (then.ModulatesAtoms && !then.CarriesValue)
            {
                then.ValueType = ZyAttribute.ModulationValueType;
                then.Value = ZyAttribute.ModulationValue;
            }
            return PeekAttribute().ComputeContentHash() != then.ComputeContentHash();
        }

        /// <summary>The entry as it stands, built with no check and no message.</summary>
        private ZyAttribute PeekAttribute()
        {
            BasicCurveShape shape = AttributeShape();
            var value = PeekAttributeValue();
            return new ZyAttribute
            {
                Name = AttributeNameBox.Text.Trim(),
                PrimarySymbol = _primarySymbol is string name && Enum.TryParse<ZySymbol>(name, out var symbol)
                    ? symbol : ZySymbol.Undefined,
                ValueType = value.Type,
                Value = value.Value,
                AssetName = value.AssetName,
                AssetKind = value.AssetKind,
                TimeShape = shape,
                TimeCurve = shape == BasicCurveShape.Curve ? _loadedTimeCurve?.Clone() : null,
                Atoms = TakenAtoms(),
                AttributeType = _attributeType,
            };
        }

        /// <summary>
        /// The atoms of the list as the attribute takes them: cloned, and with no time
        /// shape of their own unless Domain(s) reads Atoms or Both (D456 first and sixth
        /// amendments).
        /// </summary>
        private List<Atom> TakenAtoms()
        {
            bool onAtoms = HasAtomShapes(SelectedTarget());
            return _pendingAtoms.Select(a =>
            {
                var atom = a.Clone();
                if (!onAtoms)
                {
                    atom.TimeShape = BasicCurveShape.None;
                    atom.TimeCurve = null;
                }
                return atom;
            }).ToList();
        }

        /// <summary>
        /// The submit button's work, for a host asking for it (D545: the Composition
        /// Initialization window adds or applies an entry before opening another
        /// attribute). True when the host took the attribute; a refusal or a missing part
        /// is reported as the button reports it, and the entry stays.
        /// </summary>
        public bool Submit() => SubmitAttribute();

        /// <summary>Empties the whole entry, as Cancel does, without asking the host to put
        /// the control away.</summary>
        public void ClearEntry()
        {
            ClearDefinition();
            ClearAtomEntry();
            ResetEntryHistory();
        }

        /// <summary>The body of <see cref="LoadAttribute"/>: every field from the attribute.</summary>
        private void FillFrom(ZyAttribute attribute)
        {
            AttributeNameBox.Text = attribute.Name;
            // Carried, not shown (D394 fifth amendment); its value rules follow at the end.
            _attributeType = attribute.AttributeType;
            // The attribute's own symbol (D533 first amendment). One saved before it
            // existed arrives without: the box stays empty, to be chosen before a submit.
            if (attribute.PrimarySymbol != ZySymbol.Undefined)
            {
                _primarySymbol = attribute.PrimarySymbol.ToString();
                WriteChoice(SymbolFilterBox, _primarySymbol);
            }
            foreach (var atom in attribute.Atoms) _pendingAtoms.Add(atom.Clone());

            // What carries the time shapes (D456 first amendment), read from the
            // attribute. Under Attribute, a drawn curve (D450) is kept as it came and
            // handed back while Curve stays picked (D456); picking Constant drops it. An
            // attribute with no shape given reads as a Curve still to be drawn.
            var target = attribute.TimeShapeTarget;
            _loadedTimeCurve = HasOwnShape(target) ? attribute.TimeCurve?.Clone() : null;
            SelectTarget(target);
            if (target == TimeShapeTarget.Both)
                SelectShape(BasicCurveShape.Curve);
            else if (target == TimeShapeTarget.Attribute)
                SelectShape(_loadedTimeCurve != null || attribute.ShapeDefinedWhenApplied
                    ? BasicCurveShape.Curve
                    : attribute.TimeShape ?? BasicCurveShape.Curve);
            else
                ShapeCombo.SelectedItem = null;
            ApplyTargetEnabling();
            // The attribute's own value (D533 second amendment), after its shape, so the
            // shape's rules below meet the value as it came.
            FillAttributeValue(attribute);
            // The carried Type's value rules (D459), which the Type list's own change
            // applied until D394 fifth amendment; and the shape's rules for the
            // attribute's own value (D456 seventh amendment).
            ApplyValueRules();
        }

        /// <summary>The drawn curve of the attribute this control was opened on, kept to
        /// be handed back while Curve stays picked (D450, D456).</summary>
        private TimeCurve? _loadedTimeCurve;

        // ── Symbol side ────────────────────────────────────────────────────────

        // The symbol list serves two boxes (D444, 2026-11-05): the Symbol box, whose
        // choice is the atom's symbol, and — while the value type is Symbol — the Value
        // box, whose choice is the atom's value.
        //
        // D444 FIRST AMENDMENT (his order, 2026-11-05, after the list lost its box and
        // the app hung while he made an asset in the sketch): the list is TIED to one
        // box at a time, by a click in that box or by typing in it — never by where the
        // keyboard happens to be. While tied, the box and the list are framed in bright
        // blue and the list shows the symbols containing the box's text; while untied
        // the list is empty ("symbols are only shown in that list while the border is
        // highlighted"). A click in the list writes the symbol into the tied box and
        // chooses it; a whole name typed chooses it as well. The tie ends at the first
        // button pressed after a choice ("the highlighting turns off after the first
        // button click after making a selection"). Nothing here moves or clears the
        // keyboard focus any more: the press handler that cleared it, and the choices
        // made on losing it, are gone.
        //
        // D444 FIFTH AMENDMENT (his order 2026-12-03: "When any attribute create
        // control is opened, it opens with the Search by Type set to Alphabetic, but the
        // list is empty. Whenever the Search by toggle is set to Alphabetic, it should
        // show all the elements in the list in alphabetic order"): the list is no longer
        // empty while untied. With no box tied it shows the whole of what the Search by
        // setting offers — every symbol in alphabetic order on Alphabetic, the group
        // names on Groups — and a click on an entry ties the list to the attribute's
        // Symbol box first (see SymbolList_SelectionChanged). The blue frames still say
        // which box the list serves.

        // D533 first amendment (2026-11-19): a third box. The Sememe box in the top lane
        // (SymbolBox; under the caption Attribute Primary Semantic until D531 sixth
        // amendment) chooses the ATTRIBUTE's own symbol, its primary semantic; the Atom
        // section's Symbol box (AtomSymbolBox) chooses an ATOM's symbol; the Value box
        // chooses a Symbol value. The list is tied to one of them at a time.
        // D533 second amendment (2026-12-15): a fourth, the Attribute column's own Value
        // box (AttributeValueBox), which chooses the attribute's Symbol value.
        private enum SymbolListTarget { None, SymbolBox, AtomSymbolBox, ValueBox, AttributeValueBox }

        /// <summary>Which box the symbol list is tied to; None while it serves neither.</summary>
        private SymbolListTarget _symbolListTarget = SymbolListTarget.None;

        /// <summary>True while the tied box holds a chosen symbol: one chosen since the
        /// tie began, or one it held already when it was clicked (D444 seventh
        /// amendment). The next button pressed then ends the tie. Setting it applies the
        /// lock (D444 second amendment): nothing is greyed while it is true.</summary>
        private bool _tiedBoxHoldsChoice
        {
            get => _tiedBoxHoldsChoiceValue;
            set { _tiedBoxHoldsChoiceValue = value; ApplyTieLock(); }
        }
        private bool _tiedBoxHoldsChoiceValue;

        /// <summary>
        /// D444 SECOND AMENDMENT (his order 2026-11-18: "all other controls should be
        /// disabled at this point, so there's no confusion about which text box is
        /// associated with the symbol list box"). While the list is tied to a box and
        /// nothing has been chosen in it yet, every other control of the bar is greyed
        /// out: only the tied box, the list and the Alphabetic / Groups button (part of
        /// the search) stay live. A choice wakes the rest, the frames staying until the
        /// next button press as D444 first amendment has it; Escape ends the tie with no
        /// choice. Since D444 fourth amendment (2026-11-29) the lane across the top —
        /// Name, the Domain(s) and Shape, Global / Local — stays live through the lock, as Clear
        /// and Cancel do since the third. Whole lanes are greyed, never a control whose own IsEnabled the code
        /// sets (Carries a value, Add Atom) or binds (the value lanes), so the lock and
        /// those rules never overwrite each other: a lane re-enabled hands each control
        /// inside it back its own state.
        /// D444 SEVENTH AMENDMENT (his "Yes", 2026-12-19): a box that already holds a
        /// symbol when it is clicked greys nothing. Until then a click in the Sememe box
        /// of an attribute opened again greyed its Value box and Apply the changes.
        /// </summary>
        private void ApplyTieLock()
        {
            if (NameLane is null || OkCancelColumn is null || AtomSymbolLane is null) return;
            bool locked = _symbolListTarget != SymbolListTarget.None && !_tiedBoxHoldsChoiceValue;

            // Any tie: every lane goes but the tied box's own (the list and the Search
            // type button are outside every lane and stay live): the atom list, and
            // the finishing buttons at the foot. The attribute's own lane across the
            // top — Name, the Domain(s) and Shape, Global / Local — is never greyed (D444
            // fourth amendment, his words 2026-11-29: "The controls in the top lane
            // become disabled inappropriately"): none of them is served by the symbol
            // list, so none can be taken for the box it serves. The Sememe box, in that
            // lane since D531 sixth amendment, IS served by the list, so it keeps the
            // rule of the symbol boxes below.
            AtomListColumn.IsEnabled = !locked;
            // The two submits go grey; Clear and Cancel never do (D444 third amendment,
            // his words 2026-11-28: "The process cannot be abandoned once you get beyond
            // a certain point ... there's no way to reset and clear the data you've
            // entered to start over"). Until then the whole strip went grey here.
            AddAttributeToButton.IsEnabled = !locked;
            OkButton.IsEnabled = !locked;
            HasValueLane.IsEnabled = !locked;
            AtomShapeLane.IsEnabled = !locked;
            ValueTypeLane.IsEnabled = !locked;
            AddAtomLane.IsEnabled = !locked;

            // The four boxes the list serves: the tied one stays live, the others go. The
            // attribute's own Value box is one of them (D533 second amendment); its Carries
            // a value and Value type, which the list never serves, stay live with the rest
            // of the Attribute column (D444 fourth amendment).
            SymbolLane.IsEnabled = !locked || _symbolListTarget == SymbolListTarget.SymbolBox;
            AtomSymbolLane.IsEnabled = !locked || _symbolListTarget == SymbolListTarget.AtomSymbolBox;
            ValueLane.IsEnabled = !locked || _symbolListTarget == SymbolListTarget.ValueBox;
            AttributeValueLane.IsEnabled = !locked || _symbolListTarget == SymbolListTarget.AttributeValueBox;
        }

        /// <summary>Escape ends the tie without a choice (D444 second amendment): the
        /// frames come off, the list empties and the rest of the bar becomes enabled; whatever is
        /// typed in the box stays. Handled here, so it closes nothing else.</summary>
        private void Control_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Ctrl+Z and Ctrl+Shift+Z: the editor's own history (D444 sixth amendment).
            if (EntryUndoKey(e.Key, Keyboard.Modifiers, e.OriginalSource))
            {
                e.Handled = true;
                return;
            }
            if (e.Key != Key.Escape || _symbolListTarget == SymbolListTarget.None) return;
            UntieList();
            e.Handled = true;
        }

        /// <summary>The atom's chosen symbol, by name; null while none is chosen.</summary>
        private string? _chosenSymbol;

        /// <summary>The attribute's own symbol, its primary semantic, by name; null while
        /// none is chosen (D533 first amendment).</summary>
        private string? _primarySymbol;

        /// <summary>True while a choice is writing a box's text itself, so the
        /// box's own TextChanged does not read it as typing.</summary>
        private bool _writingChoice;

        /// <summary>The tie's frame color: bright blue (his words), distinct from the
        /// house highlight teal the drop lists carry on hover.</summary>
        private static readonly System.Windows.Media.Brush TieBrush = Frozen(0x1E, 0x90, 0xFF);

        /// <summary>The list border's color while untied, as authored.</summary>
        private static readonly System.Windows.Media.Brush ListRestBrush = Frozen(0x5A, 0x5A, 0x5A);

        private static System.Windows.Media.Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        /// <summary>The box the list is tied to, or null.</summary>
        private TextBox? TiedBox => _symbolListTarget switch
        {
            SymbolListTarget.SymbolBox => SymbolFilterBox,
            SymbolListTarget.AtomSymbolBox => AtomSymbolBox,
            SymbolListTarget.ValueBox => ValueBox,
            SymbolListTarget.AttributeValueBox => AttributeValueBox,
            _ => null,
        };

        /// <summary>
        /// Ties the list to a box: both framed in bright blue, the list showing the
        /// symbols containing the box's text. The Value box is tied only while the
        /// value type is Symbol. Tying the box already tied changes nothing. A box that
        /// holds a symbol already counts as chosen in, so the tie greys nothing (D444
        /// seventh amendment).
        /// <paramref name="refill"/> false leaves the list's entries as they stand:
        /// for a tie made by a click on one of them, inside the list's own selection
        /// event.
        /// </summary>
        private void TieList(SymbolListTarget target, bool refill = true)
        {
            if (target == SymbolListTarget.ValueBox && SelectedValueType() != "Symbol") return;
            if (target == SymbolListTarget.AttributeValueBox && SelectedAttributeValueType() != "Symbol") return;
            if (target == SymbolListTarget.None) { UntieList(); return; }
            if (_symbolListTarget == target) return;

            _symbolListTarget = target;
            _tiedBoxHoldsChoice = HoldsSymbol(target);
            ShowTie();
            if (refill) ApplyFilter(TiedBox!.Text);
        }

        /// <summary>True when the box holds a chosen symbol: the attribute's or the atom's,
        /// or, in a Value box, the whole name of one.</summary>
        private bool HoldsSymbol(SymbolListTarget target) => target switch
        {
            SymbolListTarget.SymbolBox or SymbolListTarget.AtomSymbolBox => ChoiceOf(target) != null,
            SymbolListTarget.ValueBox => ExactSymbol(ValueBox.Text) != null,
            SymbolListTarget.AttributeValueBox => ExactSymbol(AttributeValueBox.Text) != null,
            _ => false,
        };

        /// <summary>Ends the tie: the frames come off and the
        /// list goes back to the whole of what the Search by setting offers (D444
        /// fifth amendment; before it the list emptied); the box that was tied keeps
        /// its text.</summary>
        private void UntieList()
        {
            _symbolListTarget = SymbolListTarget.None;
            _tiedBoxHoldsChoice = false;
            ShowTie();
            ShowUntiedList();
        }

        /// <summary>The list's border while untied, and while tied (D476: "another pixel
        /// wider", the width of the boxes' frames). The padding takes up the difference,
        /// so the list's entries do not move when the tie begins or ends.</summary>
        private static readonly Thickness ListRestBorder = new(1), ListTiedBorder = new(2);
        private static readonly Thickness ListRestPadding = new(1), ListTiedPadding = new(0);

        private void ShowTie()
        {
            SymbolBoxHighlight.Visibility = _symbolListTarget == SymbolListTarget.SymbolBox
                ? Visibility.Visible : Visibility.Collapsed;
            AtomSymbolBoxHighlight.Visibility = _symbolListTarget == SymbolListTarget.AtomSymbolBox
                ? Visibility.Visible : Visibility.Collapsed;
            ValueBoxHighlight.Visibility = _symbolListTarget == SymbolListTarget.ValueBox
                ? Visibility.Visible : Visibility.Collapsed;
            AttributeValueBoxHighlight.Visibility = _symbolListTarget == SymbolListTarget.AttributeValueBox
                ? Visibility.Visible : Visibility.Collapsed;
            bool tied = _symbolListTarget != SymbolListTarget.None;
            SymbolListBorder.BorderBrush = tied ? TieBrush : ListRestBrush;
            SymbolListBorder.BorderThickness = tied ? ListTiedBorder : ListRestBorder;
            SymbolListBorder.Padding = tied ? ListTiedPadding : ListRestPadding;
            // D531 eighth amendment (his order 2026-12-07): the line between the list
            // and the column whose box it serves is hidden while the tie lasts, so the
            // two read as one. Hidden, not collapsed: the columns do not move.
            AttributeSearchLine.Visibility = _symbolListTarget is SymbolListTarget.SymbolBox or SymbolListTarget.AttributeValueBox
                ? Visibility.Hidden : Visibility.Visible;
            SearchAtomLine.Visibility = _symbolListTarget is SymbolListTarget.AtomSymbolBox or SymbolListTarget.ValueBox
                ? Visibility.Hidden : Visibility.Visible;
            ApplyTieLock();
        }

        private void SymbolFilterBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
            => TieList(SymbolListTarget.SymbolBox);

        private void ValueBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
            => TieList(SymbolListTarget.ValueBox);

        private void AtomSymbolBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
            => TieList(SymbolListTarget.AtomSymbolBox);

        private void AttributeValueBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
            => TieList(SymbolListTarget.AttributeValueBox);

        /// <summary>Typing in the attribute's own Value box while its value type is Symbol
        /// ties the list to it and searches, as the Atom section's Value box does.</summary>
        private void AttributeValueBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_writingChoice || SelectedAttributeValueType() != "Symbol") return;
            TieList(SymbolListTarget.AttributeValueBox);
            _tiedBoxHoldsChoice = ExactSymbol(AttributeValueBox.Text) != null;
            ApplyFilter(AttributeValueBox.Text);
        }

        private void SymbolFilterBox_TextChanged(object sender, TextChangedEventArgs e)
            => SymbolChoiceBoxTextChanged(SymbolFilterBox, SymbolListTarget.SymbolBox);

        private void AtomSymbolBox_TextChanged(object sender, TextChangedEventArgs e)
            => SymbolChoiceBoxTextChanged(AtomSymbolBox, SymbolListTarget.AtomSymbolBox);

        /// <summary>Typing in one of the two boxes whose choice is a symbol: the
        /// attribute's (the Sememe box) or the atom's (in the Atom
        /// section below it).</summary>
        private void SymbolChoiceBoxTextChanged(TextBox box, SymbolListTarget target)
        {
            if (_writingChoice) return;
            TieList(target);
            // Typing moves the text away from a chosen symbol's name: the choice is
            // dropped until a name is chosen again. Emptying the box drops it too (his
            // fault report 2026-10-23).
            if (ChoiceOf(target) is { } chosen && box.Text != chosen)
            {
                SetChoice(target, null);
                _tiedBoxHoldsChoice = false;
            }
            ApplyFilter(box.Text);
            // A whole name typed is a choice, with no click in the list needed. Not in
            // the Groups setting: there the text names a group ("tempo" on the way to
            // "tempo markings" is not the Tempo symbol), and a symbol is chosen only
            // by a click in the list.
            if (_symbolSearchMode == ZySymbolSearchMode.Alphabetic
                && ChoiceOf(target) == null && ExactSymbol(box.Text) is { } exact)
                Choose(target, exact, writeText: false);
        }

        /// <summary>The ATOM's symbol chosen, as by a click in the list while the Atom
        /// section's Symbol box is tied.</summary>
        private void ChooseSymbol(string symbol, bool writeText)
            => Choose(SymbolListTarget.AtomSymbolBox, symbol, writeText);

        /// <summary>The symbol chosen through a box: the attribute's or the atom's.</summary>
        private string? ChoiceOf(SymbolListTarget target) =>
            target == SymbolListTarget.SymbolBox ? _primarySymbol : _chosenSymbol;

        /// <summary>Makes, or drops, the choice a box stands for.</summary>
        private void SetChoice(SymbolListTarget target, string? symbol)
        {
            if (target == SymbolListTarget.SymbolBox) _primarySymbol = symbol;
            else SetChosenSymbol(symbol);
        }

        /// <summary>A symbol chosen in one of the two symbol boxes, by the list or by
        /// its whole name typed; the box shows the name when <paramref name="writeText"/>.</summary>
        private void Choose(SymbolListTarget target, string symbol, bool writeText)
        {
            if (target == SymbolListTarget.ValueBox) { WriteValueSymbol(symbol); return; }
            if (target == SymbolListTarget.AttributeValueBox)
            {
                WriteChoice(AttributeValueBox, symbol);
                _tiedBoxHoldsChoice = true;
                return;
            }
            if (writeText) WriteChoice(target == SymbolListTarget.SymbolBox ? SymbolFilterBox : AtomSymbolBox, symbol);
            SetChoice(target, symbol);
            _tiedBoxHoldsChoice = true;
            // The attribute's symbol chosen is a step (D444 sixth amendment).
            if (target == SymbolListTarget.SymbolBox)
                NoteListChange("the attribute's symbol", s => s with { Primary = _entryNow.Primary });
        }

        private void ValueBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_writingChoice || SelectedValueType() != "Symbol") return;
            TieList(SymbolListTarget.ValueBox);
            _tiedBoxHoldsChoice = ExactSymbol(ValueBox.Text) != null;
            ApplyFilter(ValueBox.Text);
        }

        /// <summary>
        /// The first button pressed after a choice ends the tie. A press on a button
        /// before any choice keeps it — except that a box holding the start of exactly
        /// one symbol's name has that symbol chosen first, as D444 chose on moving on.
        /// Presses inside the list itself (its entries, its scroll bar) never end it.
        /// </summary>
        private void Control_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_symbolListTarget == SymbolListTarget.None) return;
            if (e.OriginalSource is not DependencyObject origin) return;
            if (IsWithin(origin, SymbolList)) return;
            // The Alphabetic / Groups button changes how the list is searched: it is
            // part of the search, and a press on it neither chooses nor ends the tie.
            if (IsWithin(origin, SearchModeToggle)) return;
            if (!PressIsOnAButton(origin)) return;

            if (!_tiedBoxHoldsChoice && _symbolSearchMode == ZySymbolSearchMode.Alphabetic
                && TiedBox is { } box && ResolveTypedSymbol(box.Text) is { } match)
            {
                Choose(_symbolListTarget, match, writeText: true);
            }
            if (_tiedBoxHoldsChoice) UntieList();
        }

        /// <summary>True when the press lands on a button, check box, radio button or
        /// a drop list's toggle — not on a scroll bar's arrows.</summary>
        private bool PressIsOnAButton(DependencyObject origin)
        {
            for (var node = origin; node != null && !ReferenceEquals(node, this); node = ParentOf(node))
            {
                if (node is System.Windows.Controls.Primitives.RepeatButton) return false;
                if (node is System.Windows.Controls.Primitives.ButtonBase) return true;
            }
            return false;
        }

        private static bool IsWithin(DependencyObject? node, DependencyObject ancestor)
        {
            for (; node != null; node = ParentOf(node))
                if (ReferenceEquals(node, ancestor)) return true;
            return false;
        }

        private static DependencyObject? ParentOf(DependencyObject node)
            => node is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);

        /// <summary>The symbol a box's text names exactly (letter case ignored), or null.</summary>
        internal static string? ExactSymbol(string text)
        {
            text = text.Trim();
            return text.Length == 0
                ? null
                : AllSymbolNames.FirstOrDefault(n => n.Equals(text, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The symbol a box's text names: exactly, or as the one name
        /// containing it; null when it names none or several.</summary>
        internal static string? ResolveTypedSymbol(string text)
        {
            text = text.Trim();
            if (text.Length == 0) return null;
            var exact = ExactSymbol(text);
            if (exact != null) return exact;
            var matches = AllSymbolNames
                .Where(n => n.Contains(text, StringComparison.OrdinalIgnoreCase))
                .Take(2).ToList();
            return matches.Count == 1 ? matches[0] : null;
        }

        /// <summary>
        /// Clicking a symbol in the list writes it into the box the list is tied to and
        /// makes the choice at once. The tie stays until the next button is pressed.
        /// </summary>
        private void SymbolList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SymbolList.SelectedItem is not string symbol) return;
            // No box tied (the list is full all the same since D444 fifth amendment):
            // the click ties the list to the attribute's Symbol box first, as the
            // Search by button does, and then counts as a click
            // in the tied list. The entries stay as they stand: this is the list's
            // own selection event.
            if (_symbolListTarget == SymbolListTarget.None)
                TieList(SymbolListTarget.SymbolBox, refill: false);
            if (_listShowsGroupNames)
            {
                // A group name clicked: it goes into the tied box as if typed, and the
                // list then shows that group's symbols. Deferred, since the list is
                // refilled and this is its own selection event.
                string typeName = symbol;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (TiedBox is not { } box) return;
                    box.Text = typeName;
                    box.CaretIndex = typeName.Length;
                }));
                return;
            }
            if (_symbolListTarget != SymbolListTarget.None) Choose(_symbolListTarget, symbol, writeText: true);
        }

        /// <summary>
        /// Makes, or drops, the atom's symbol choice. The atom-entry controls (the value
        /// choice and the Add Atom submit) act on the chosen symbol, so they are active
        /// only while one is chosen.
        /// </summary>
        private void SetChosenSymbol(string? symbol)
        {
            _chosenSymbol = symbol;
            bool hasSymbol = _chosenSymbol != null;
            ValueChoicePanel.IsEnabled = hasSymbol;
            AddAtomToAttributeButton.IsEnabled = hasSymbol;
        }

        /// <summary>A Symbol value chosen: the Value box shows the name. The value is
        /// read from the box at Add Atom, as every value is.</summary>
        private void WriteValueSymbol(string symbol)
        {
            WriteChoice(ValueBox, symbol);
            _tiedBoxHoldsChoice = true;
        }

        private void WriteChoice(TextBox box, string text)
        {
            if (box.Text == text) return;
            _writingChoice = true;
            try
            {
                box.Text = text;
                box.CaretIndex = text.Length;
            }
            finally { _writingChoice = false; }
        }

        /// <summary>
        /// The list with no box tied (D444 fifth amendment, his words 2026-12-03:
        /// "Whenever the Search by toggle is set to Alphabetic, it should show all the
        /// elements in the list in alphabetic order"): the whole of what the Search by
        /// setting offers with nothing typed — on Alphabetic every symbol in
        /// alphabetic order, on Groups the names of the symbol groups. Until then the
        /// list was emptied here (D444 first amendment). Deferred, since a press
        /// arriving from inside the list's own selection event may be what ends the
        /// tie.
        /// </summary>
        private void ShowUntiedList()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_symbolListTarget != SymbolListTarget.None) return;
                ApplyFilter("");
            }));
        }

        /// <summary>Fills the list with what the text asks for (ZySymbolSearch): in the
        /// Alphabetic setting the names starting with it, then those holding it
        /// elsewhere, all of them for an empty text; in the Groups setting a group's
        /// symbols, or the group names until one is named whole. Nothing is left
        /// selected in it: the choice lives in the box the list serves, not in the
        /// list.</summary>
        private void ApplyFilter(string filter)
        {
            var found = ZySymbolSearch.Find(filter, _symbolSearchMode, AllSymbolNames);
            SymbolList.SelectedItem = null;
            _listShowsGroupNames = found.AreGroupNames;
            _filteredSymbols.Clear();
            foreach (var name in found.Names) _filteredSymbols.Add(name);
            // The first entry found stands at the top of the box, wherever the list
            // was scrolled to before.
            if (_filteredSymbols.Count > 0) SymbolList.ScrollIntoView(_filteredSymbols[0]);
        }

        // ── Value / shape side ─────────────────────────────────────────────────

        /// <summary>
        /// The time shape lists (D456 and its first amendment, his words 2026-11-29: "An
        /// attribute either has no time shapes at all, or a global time shape or one or
        /// more of its atoms have time shapes. The 3 are mutually exclusive. Options for
        /// applying time shapes are None, Attribute, Atoms"): Time shape reads None,
        /// Attribute or Atoms, None to start; Shape, the attribute's own, Constant or
        /// Curve, lit only under Attribute; the Atom section's Time shape, None,
        /// Constant or Curve, lit only under Atoms.
        /// </summary>
        private void PopulateShapeCombo()
        {
            foreach (var target in Enum.GetValues<TimeShapeTarget>())
                TimeShapeTargetList.Items.Add(new ComboBoxItem { Content = target.ToString(), Tag = target });
            foreach (var shape in new[] { BasicCurveShape.Constant, BasicCurveShape.Curve })
                ShapeCombo.Items.Add(new ComboBoxItem { Content = BasicCurveShapeGlyphs.DisplayNameFor(shape), Tag = shape });
            foreach (var shape in Enum.GetValues<BasicCurveShape>())
                AtomShapeCombo.Items.Add(new ComboBoxItem { Content = BasicCurveShapeGlyphs.DisplayNameFor(shape), Tag = shape });

            TimeShapeTargetList.SelectionChanged += (_, _) => TargetPicked();
            ShapeCombo.SelectionChanged += (_, _) => ApplyValueRules(attributeShapePicked: true);
            AtomShapeCombo.SelectionChanged += (_, _) => ApplyValueRules(atomShapePicked: true);
            SelectTarget(TimeShapeTarget.None);
            SelectAtomShape(BasicCurveShape.None);
            ApplyTargetEnabling();
        }

        /// <summary>Shows the attribute's own shape; None shows nothing picked.</summary>
        private void SelectShape(BasicCurveShape shape) =>
            ShapeCombo.SelectedItem = ShapeCombo.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(item => (item.Tag as BasicCurveShape?) == shape);

        /// <summary>The attribute's own shape as its list shows it; None when nothing is picked.</summary>
        private BasicCurveShape SelectedShape() =>
            (ShapeCombo.SelectedItem as ComboBoxItem)?.Tag as BasicCurveShape? ?? BasicCurveShape.None;

        /// <summary>The attribute's own shape as it counts: its list's pick under Attribute or Both, None otherwise.</summary>
        private BasicCurveShape AttributeShape() =>
            HasOwnShape(SelectedTarget()) ? SelectedShape() : BasicCurveShape.None;

        /// <summary>Whether the attribute has a shape of its own under this Domain(s) pick: Attribute, or Both (D456 sixth amendment).</summary>
        private static bool HasOwnShape(TimeShapeTarget target) =>
            target is TimeShapeTarget.Attribute or TimeShapeTarget.Both;

        /// <summary>Whether its atoms have shapes of their own under this Domain(s) pick: Atoms, or Both (D456 sixth amendment).</summary>
        private static bool HasAtomShapes(TimeShapeTarget target) =>
            target is TimeShapeTarget.Atoms or TimeShapeTarget.Both;

        private void SelectTarget(TimeShapeTarget target) =>
            TimeShapeTargetList.SelectedItem = TimeShapeTargetList.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(item => (item.Tag as TimeShapeTarget?) == target);

        private TimeShapeTarget SelectedTarget() =>
            (TimeShapeTargetList.SelectedItem as ComboBoxItem)?.Tag as TimeShapeTarget? ?? TimeShapeTarget.None;

        private void SelectAtomShape(BasicCurveShape shape) =>
            AtomShapeCombo.SelectedItem = AtomShapeCombo.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(item => (item.Tag as BasicCurveShape?) == shape);

        /// <summary>The atom's shape as its list shows it; None when nothing is picked.</summary>
        private BasicCurveShape SelectedAtomShape() =>
            (AtomShapeCombo.SelectedItem as ComboBoxItem)?.Tag as BasicCurveShape? ?? BasicCurveShape.None;

        /// <summary>The atom's shape as it counts: its list's pick under Atoms or Both, None otherwise.</summary>
        private BasicCurveShape EnteredAtomShape() =>
            HasAtomShapes(SelectedTarget()) ? SelectedAtomShape() : BasicCurveShape.None;

        /// <summary>The Time shape the list showed last: what a kept question puts it back to.</summary>
        private TimeShapeTarget _shownTarget = TimeShapeTarget.None;

        /// <summary>True while the Time shape list is being put back after a kept question.</summary>
        private bool _revertingTarget;

        /// <summary>
        /// Answers the yes-or-no questions of the time shapes and of the atom changes,
        /// without a window: true goes ahead. For the tests.
        /// </summary>
        internal Func<string, bool>? ConfirmAskOverride { get; set; }

        /// <summary>Asks a yes-or-no question before work is removed: true goes ahead.</summary>
        private bool Confirm(string text, string goAhead, string keep)
            => ConfirmAskOverride?.Invoke(text) ?? MessageBoxLite.ShowConfirmOverride(
                text, "Attribute Entry", Window.GetWindow(this),
                overrideButtonText: goAhead, cancelButtonText: keep,
                mode: MessageBoxLiteMode.DeletionWarning);

        /// <summary>
        /// Time shape picked (D456 first amendment; sixth amendment for Both). A pick
        /// that leaves the atoms without shapes (Atoms or Both to None or Attribute)
        /// removes the time shapes of the atoms in the list, and one that leaves the
        /// attribute without its own (Attribute or Both to None or Atoms) its drawn
        /// curve: each is asked first (his principle 2026-11-11), and kept, the list goes
        /// back. Attribute picks Constant for the attribute's own shape when none is
        /// shown; Both picks Curve, its only shape there (a curve drawn under Attribute
        /// is kept, now read from 0.0 to 1.0); None and Atoms clear it; None and
        /// Attribute put the atom being entered back at None.
        /// </summary>
        private void TargetPicked()
        {
            if (_revertingTarget) return;
            var now = SelectedTarget();

            if (_loadingAttribute)
            {
                _shownTarget = now;
                ApplyTargetEnabling();
                return;
            }
            if (now == _shownTarget) return;

            if (HasAtomShapes(_shownTarget) && !HasAtomShapes(now))
            {
                int shaped = _pendingAtoms.Count(a => a.TimeShape != BasicCurveShape.None || a.TimeCurve != null);
                if (shaped > 0 && !Confirm(
                        $"{shaped} atom{(shaped == 1 ? "" : "s")} in the list {(shaped == 1 ? "has a time shape" : "have time shapes")} of {(shaped == 1 ? "its" : "their")} own. " +
                        $"With Domain(s) set to {now}, no atom has one, so {(shaped == 1 ? "it" : "they")} would be removed.",
                        "Remove the Atoms' Time Shapes", "Keep Them"))
                {
                    PutTargetBack();
                    return;
                }
                for (int i = 0; i < _pendingAtoms.Count; i++)
                {
                    if (_pendingAtoms[i].TimeShape == BasicCurveShape.None && _pendingAtoms[i].TimeCurve == null) continue;
                    var plain = _pendingAtoms[i].Clone();
                    plain.TimeShape = BasicCurveShape.None;
                    plain.TimeCurve = null;
                    // Replaced, not changed in place, so the list shows it at once.
                    if (ReferenceEquals(_pendingAtoms[i], _editedAtom)) _editedAtom = plain;
                    _pendingAtoms[i] = plain;
                }
            }

            if (HasOwnShape(_shownTarget) && !HasOwnShape(now) && _loadedTimeCurve != null)
            {
                if (!Confirm(
                        $"The attribute's time shape is a curve that has been drawn. With Domain(s) set to {now}, " +
                        "the attribute has no time shape of its own, so the drawn curve would be removed.",
                        "Remove the Drawn Curve", "Keep It"))
                {
                    PutTargetBack();
                    return;
                }
                _loadedTimeCurve = null;
            }

            _shownTarget = now;
            // The Shape list follows the pick: one step with it (D444 sixth amendment).
            _noteHold++;
            try
            {
                if (now == TimeShapeTarget.Both)
                {
                    SelectShape(BasicCurveShape.Curve);
                }
                else if (now == TimeShapeTarget.Attribute)
                {
                    if (ShapeCombo.SelectedItem == null) SelectShape(BasicCurveShape.Constant);
                }
                else
                {
                    ShapeCombo.SelectedItem = null;
                }
                if (!HasAtomShapes(now)) SelectAtomShape(BasicCurveShape.None);
                ApplyTargetEnabling();
                ApplyValueRules(attributeShapePicked: true);
            }
            finally { _noteHold--; }
            NoteListChange("Domain(s)", s => s with
            {
                Target = _entryNow.Target, Shape = _entryNow.Shape,
                LoadedCurve = _entryNow.LoadedCurve, Atoms = _entryNow.Atoms,
                Value = _entryNow.Value,
            });
        }

        /// <summary>The Time shape list back at what it showed, after a kept question.</summary>
        private void PutTargetBack()
        {
            _revertingTarget = true;
            try { SelectTarget(_shownTarget); }
            finally { _revertingTarget = false; }
        }

        /// <summary>
        /// Lights the attribute's Shape list under Attribute and Both, and the atom's
        /// under Atoms and Both. Under Both the attribute's list offers Curve alone (D456
        /// sixth amendment: its shape there is a curve from 0.0 to 1.0 that modulates the
        /// atoms; a fixed factor is a level line drawn in its lane).
        /// </summary>
        private void ApplyTargetEnabling()
        {
            var target = SelectedTarget();
            ShapeCombo.IsEnabled = HasOwnShape(target);
            AtomShapeCombo.IsEnabled = HasAtomShapes(target);
            foreach (var item in ShapeCombo.Items.OfType<ComboBoxItem>())
                item.Visibility = target == TimeShapeTarget.Both && (item.Tag as BasicCurveShape?) == BasicCurveShape.Constant
                    ? Visibility.Collapsed
                    : Visibility.Visible;
        }

        /// <summary>The value types a Curve's atoms are entered in (D456): the ranges the
        /// curve's height is scaled into, the lane's bottom the range's low end and its
        /// top the high end.</summary>
        private static readonly string[] CurveValueTypes = { "int64Range", "doubleRange" };

        /// <summary>
        /// The two value entries — the attribute's own in the Attribute column and the
        /// atom's in the Atom section — as their time shapes allow them (D456 seventh
        /// amendment: each shape governs its own entry). <paramref name="attributeShapePicked"/>
        /// is true when the attribute's own shape (or Domain(s)) was just picked,
        /// <paramref name="atomShapePicked"/> when the atom's was.
        /// </summary>
        private void ApplyValueRules(bool attributeShapePicked = false, bool atomShapePicked = false)
        {
            ApplyAtomValueRules(atomShapePicked);
            ApplyAttributeValueRules(attributeShapePicked);
        }

        /// <summary>
        /// The atom's value entry as its time shape and the attribute's type allow it.
        /// <para>
        /// Picking Constant or Curve checks "Carries a value" (D456 fifth amendment, his
        /// order 2026-12-14: "When the time shape is other than none, the appropriate
        /// "Carries a value" checkbox is checked"; until then Curve only); Curve (D456)
        /// shortens the value-type list to the two ranges; picking None or Constant
        /// brings the list back, and None leaves the check box as it stands. The check
        /// box stays free to untick. Since D456 seventh amendment only the atom's own
        /// shape does this here: the attribute's shape governs the attribute's own value
        /// (<see cref="ApplyAttributeValueRules"/>).
        /// </para>
        /// <para>
        /// A type with fixed value types (D459, MIDI) LOCKS the check box in the checked
        /// position and lists only its own value types; under Curve as well, only the
        /// types both allow (MIDI with Curve: int64Range). Every other type leaves the
        /// check box free. When the value type shown is not allowed, the first allowed one
        /// is picked; a number already typed outside the type's bounds is cleared.
        /// </para>
        /// </summary>
        private void ApplyAtomValueRules(bool shapeJustPicked)
        {
            bool curve = EnteredAtomShape() == BasicCurveShape.Curve;
            bool shaped = EnteredAtomShape() != BasicCurveShape.None;
            var rule = AttributeValueRules.For(_attributeType);

            IReadOnlyList<string>? allowed = curve ? CurveValueTypes : null;
            if (rule != null)
            {
                var both = allowed == null ? rule.ValueTypes : allowed.Intersect(rule.ValueTypes).ToList();
                allowed = both.Count > 0 ? both : rule.ValueTypes;
            }
            foreach (var item in ValueTypeCombo.Items.OfType<ComboBoxItem>())
                item.Visibility = allowed == null || allowed.Contains(item.Content as string)
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            if (rule != null)
            {
                HasValueCheck.IsChecked = true;
                HasValueCheck.IsEnabled = false;
            }
            else
            {
                HasValueCheck.IsEnabled = true;
                if (shaped && shapeJustPicked) HasValueCheck.IsChecked = true;
            }

            if (allowed != null && !allowed.Contains(SelectedValueType()))
                ValueTypeCombo.SelectedItem = ValueTypeCombo.Items.OfType<ComboBoxItem>()
                    .First(item => (item.Content as string) == allowed[0]);
            ClearEntriesOutOfBounds();
        }

        /// <summary>
        /// The attribute's own value entry as its time shape allows it (D456 seventh
        /// amendment, his words 2026-12-15: "Again, if t-delta domain is set to Both, the
        /// attribute values are constrained as described").
        /// <para>
        /// Under Attribute the rules the atom's shape has for the atom's value hold for
        /// the attribute's: picking Constant or Curve ticks its Carries a value, which
        /// stays free to untick; Curve shortens its value types to the two ranges, the
        /// first of them picked if another type stood.
        /// </para>
        /// <para>
        /// Under Both the attribute's value is the extent of its curve, a doubleRange from
        /// 0.0 to 1.0 (the sixth amendment's "floating point domain extent of 0.0 to
        /// 1.0"): Carries a value is ticked and cannot be unticked, the value type is
        /// doubleRange alone and cannot be changed, and the two ends read 0.0 and 1.0 and
        /// cannot be typed over. Leaving Both frees them, the value standing as it was.
        /// </para>
        /// <para>
        /// A drawn curve the control was opened with goes when the attribute's shape is
        /// no longer Curve. The type's fixed value types (D459, MIDI) are the atom's
        /// business, not the attribute's.
        /// </para>
        /// </summary>
        private void ApplyAttributeValueRules(bool shapeJustPicked)
        {
            var shape = AttributeShape();
            if (shape != BasicCurveShape.Curve && !_loadingAttribute) _loadedTimeCurve = null;
            bool modulates = SelectedTarget() == TimeShapeTarget.Both;

            // The program's own changes here are part of whatever step made them.
            _noteHold++;
            try
            {
                IReadOnlyList<string>? allowed =
                    modulates ? new[] { ZyAttribute.ModulationValueType }
                    : shape == BasicCurveShape.Curve ? CurveValueTypes
                    : null;
                foreach (var item in AttributeValueTypeCombo.Items.OfType<ComboBoxItem>())
                    item.Visibility = allowed == null || allowed.Contains(item.Content as string)
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                if (allowed != null && !allowed.Contains(SelectedAttributeValueType()))
                    SelectAttributeValueType(allowed[0]);

                AttributeHasValueCheck.IsEnabled = !modulates;
                AttributeValueTypeCombo.IsEnabled = !modulates;
                AttributeRangeLowBox.IsReadOnly = modulates;
                AttributeRangeHighBox.IsReadOnly = modulates;
                if (modulates)
                {
                    AttributeHasValueCheck.IsChecked = true;
                    AttributeRangeLowBox.Text = ModulationLowText;
                    AttributeRangeHighBox.Text = ModulationHighText;
                }
                else if (shape != BasicCurveShape.None && shapeJustPicked && !_loadingAttribute)
                {
                    AttributeHasValueCheck.IsChecked = true;
                }
            }
            finally { _noteHold--; }
        }

        /// <summary>The two ends of the attribute's range under Both, as the boxes show them.</summary>
        internal const string ModulationLowText = "0.0", ModulationHighText = "1.0";

        // ── The bounds a type holds its whole numbers to (D459) ────────────────

        /// <summary>The bounds the number boxes hold their typing to: the attribute
        /// type's, while the value type is a whole number or a whole-number range;
        /// otherwise none.</summary>
        private AttributeValueRules.Rule? ActiveBounds()
        {
            var rule = AttributeValueRules.For(_attributeType);
            if (rule == null || (rule.Min == null && rule.Max == null)) return null;
            return SelectedValueType() is "int64" or "int64Range" ? rule : null;
        }

        /// <summary>
        /// True when a box may hold <paramref name="text"/> under the bounds in force: an
        /// empty box, a lone minus sign when the bounds reach below zero, or a whole number
        /// written in digits within the bounds. Nothing else is let in.
        /// </summary>
        private bool BoundsAccept(string text)
        {
            if (ActiveBounds() is not { } rule) return true;
            if (text.Length == 0) return true;
            if (text == "-") return rule.Min is not long min || min < 0;
            return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value)
                && AttributeValueRules.InBounds(rule, value);
        }

        private void BoundedBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (sender is not TextBox box) return;
            string proposed = box.Text.Remove(box.SelectionStart, box.SelectionLength)
                .Insert(box.SelectionStart, e.Text);
            if (!BoundsAccept(proposed)) e.Handled = true;
        }

        /// <summary>The space bar raises no text input in a text box; under bounds it
        /// would put a space in a number, so it is refused here.</summary>
        private void BoundedBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Space && ActiveBounds() != null) e.Handled = true;
        }

        private void BoundedBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (sender is not TextBox box || ActiveBounds() == null) return;
            string pasted = e.DataObject.GetDataPresent(DataFormats.UnicodeText)
                ? e.DataObject.GetData(DataFormats.UnicodeText) as string ?? string.Empty
                : string.Empty;
            string proposed = box.Text.Remove(box.SelectionStart, box.SelectionLength)
                .Insert(box.SelectionStart, pasted);
            if (!BoundsAccept(proposed)) e.CancelCommand();
        }

        /// <summary>Empties a number box holding text the bounds in force refuse — after
        /// the type or the value type changes under it.</summary>
        private void ClearEntriesOutOfBounds()
        {
            if (ActiveBounds() == null) return;
            if (!BoundsAccept(ValueBox.Text)) WriteChoice(ValueBox, "");
            if (!BoundsAccept(RangeLowBox.Text)) RangeLowBox.Text = "";
            if (!BoundsAccept(RangeHighBox.Text)) RangeHighBox.Text = "";
        }

        // The value entry never appears or disappears — it is always in place and
        // is enabled by the checkbox (bound in XAML), so checking the box cannot
        // shift the button below it.
        private void HasValueCheck_Changed(object sender, RoutedEventArgs e)
        {
        }

        /// <summary>
        /// Shows the one entry the chosen type is entered through and hides the rest.
        /// Before a type is chosen the plain text box shows, which is what the entry
        /// looks like at rest.
        /// </summary>
        private void ValueTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string? type = SelectedValueType();
            ValueBox.Visibility = Shown(type is null or "int64" or "double" or "Symbol" or "String");
            BoolValueCombo.Visibility = Shown(type == "boolean");
            RangePanel.Visibility = Shown(type is "int64Range" or "doubleRange");
            AssetPanel.Visibility = Shown(type == "Asset");
            // The picked asset's name lives in its own lane below the Select Asset
            // lane; it shows and hides with the Asset entry.
            AssetNameLane.Visibility = Shown(type == "Asset");

            // A type other than Symbol ends the Value box's tie to the list (D444
            // first amendment): the frames come off and the list empties.
            if (type != "Symbol" && _symbolListTarget == SymbolListTarget.ValueBox)
                UntieList();

            // A whole-number type under a type's bounds (D459) empties a box holding
            // text the bounds refuse.
            ClearEntriesOutOfBounds();

            static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
        }

        private string? SelectedValueType() =>
            (ValueTypeCombo.SelectedItem as ComboBoxItem)?.Content as string;

        // ── The attribute's own value (D533 second amendment) ──────────────────
        //
        // His words 2026-12-15: "The attribute column needs a "Carries a value" checkbox,
        // a value type dropdown list, and the value fields that the atom has." The
        // Attribute column's fields work as the Atom section's do, and are read when the
        // attribute is taken (TryTakeAttribute), not added like an atom.

        /// <summary>The asset the attribute's own value is a copy of: picked here, or as
        /// the attribute arrived; null while none is.</summary>
        private string? _attributeAssetName, _attributeAssetKind, _attributeAssetData;

        /// <summary>The attribute's value type as its list shows it; null when none is picked.</summary>
        private string? SelectedAttributeValueType() =>
            (AttributeValueTypeCombo.SelectedItem as ComboBoxItem)?.Content as string;

        private void SelectAttributeValueType(string? type) =>
            AttributeValueTypeCombo.SelectedItem = type == null ? null
                : AttributeValueTypeCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (i.Content as string) == type);

        private void AttributeHasValueCheck_Changed(object sender, RoutedEventArgs e) =>
            NoteListChange("Carries a value", s => s with { Value = s.Value with { Carries = _entryNow.Value.Carries } });

        /// <summary>Shows the one entry the attribute's value type is entered through, as
        /// the Atom section's list does for the atom's.</summary>
        private void AttributeValueTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string? type = SelectedAttributeValueType();
            AttributeValueBox.Visibility = Shown(type is null or "int64" or "double" or "Symbol" or "String");
            AttributeBoolValueCombo.Visibility = Shown(type == "boolean");
            AttributeRangePanel.Visibility = Shown(type is "int64Range" or "doubleRange");
            AttributeAssetPanel.Visibility = Shown(type == "Asset");
            AttributeAssetNameLane.Visibility = Shown(type == "Asset");
            if (type != "Symbol" && _symbolListTarget == SymbolListTarget.AttributeValueBox)
                UntieList();
            NoteListChange("the attribute's value type", s => s with { Value = s.Value with { Type = _entryNow.Value.Type } });

            static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AttributeBoolValueCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
            NoteListChange("the attribute's value", s => s with { Value = s.Value with { Bool = _entryNow.Value.Bool } });

        /// <summary>Picks the asset the attribute's value is a copy of, through the Assets
        /// panel, as the Atom section's Select Asset does for an atom.</summary>
        private void AttributeSelectAssetButton_Click(object sender, RoutedEventArgs e)
        {
            string name = AttributeNameBox.Text.Trim();
            string purpose = name.Length > 0 ? $"the attribute {name}" : "the attribute being entered";
            AssetPickRequest.Begin(this, purpose, chosen =>
            {
                if (!TryCopyAssetData(chosen, out string data))
                {
                    ShowError($"'{chosen.DisplayName}' could not be copied. The Inspector log says why.");
                    return;
                }
                NoteEntryChange("typing");
                _attributeAssetName = chosen.DisplayName;
                _attributeAssetKind = chosen.Category.ToString();
                _attributeAssetData = data;
                AttributeChosenAssetText.Text = chosen.DisplayName;
                NoteEntryChange("the attribute's asset");
            });
            (Application.Current?.MainWindow as MainWindow)?.BringAssetsPanelForward();
        }

        /// <summary>The Attribute column's value fields filled from an attribute's own value.</summary>
        private void FillAttributeValue(ZyAttribute attribute) => RestoreAttributeValue(new AttributeValueEntry(
            attribute.CarriesValue, attribute.ValueType,
            attribute.ValueType is "int64" or "double" or "Symbol" or "String" ? attribute.Value ?? "" : "",
            attribute.ValueType == "boolean" ? attribute.Value : null,
            RangeEnd(attribute, 0), RangeEnd(attribute, 1),
            attribute.ValueType == "Asset" ? attribute.AssetName : null,
            attribute.ValueType == "Asset" ? attribute.AssetKind : null,
            attribute.ValueType == "Asset" ? attribute.Value : null));

        /// <summary>One end of an attribute's range value ("[low, high]"); empty for any other value.</summary>
        private static string RangeEnd(ZyAttribute attribute, int end)
        {
            if (attribute.ValueType is not ("int64Range" or "doubleRange")) return "";
            var ends = (attribute.Value ?? "").Trim('[', ']', ' ').Split(',');
            return ends.Length > end ? ends[end].Trim() : "";
        }

        /// <summary>The Attribute column's value fields as they stood (an undo, a redo, an attribute opened).</summary>
        private void RestoreAttributeValue(AttributeValueEntry value)
        {
            _noteHold++;
            try
            {
                if (_symbolListTarget == SymbolListTarget.AttributeValueBox) UntieList();
                AttributeHasValueCheck.IsChecked = value.Carries;
                SelectAttributeValueType(value.Type);
                WriteChoice(AttributeValueBox, value.Text);
                AttributeBoolValueCombo.SelectedItem = AttributeBoolValueCombo.Items.OfType<ComboBoxItem>()
                    .FirstOrDefault(i => string.Equals(i.Content as string, value.Bool, StringComparison.OrdinalIgnoreCase));
                AttributeRangeLowBox.Text = value.Low;
                AttributeRangeHighBox.Text = value.High;
                _attributeAssetName = value.AssetName;
                _attributeAssetKind = value.AssetKind;
                _attributeAssetData = value.AssetData;
                AttributeChosenAssetText.Text = value.AssetName ?? "None chosen";
            }
            finally { _noteHold--; }
        }

        /// <summary>The Attribute column's value fields emptied, for a new attribute.</summary>
        private void ClearAttributeValueEntry() =>
            RestoreAttributeValue(new AttributeValueEntry(false, null, "", null, "", "", null, null, null));

        /// <summary>The attribute's own value as taken: its type, the value, and an Asset's name and category.</summary>
        private sealed record TakenValue(string? Type, string? Value, string? AssetName, string? AssetKind)
        {
            public static readonly TakenValue None = new(null, null, null, null);
        }

        /// <summary>
        /// The attribute's own value as the Attribute column holds it, or the reason it
        /// cannot be taken, shown when <paramref name="report"/>, and false.
        /// <para>
        /// Under Both the value is the doubleRange from 0.0 to 1.0 (D456 seventh
        /// amendment), whatever the boxes hold. Otherwise an unticked Carries a value is
        /// no value, under a Curve too: unlike an atom's Curve (D456 first amendment), the
        /// attribute's is not refused without a range, since every attribute with a Curve
        /// made before 2026-12-15 has none (the session's choice, named in the ruling). A
        /// ticked box under Curve takes a range.
        /// </para>
        /// </summary>
        private bool TryTakeAttributeValue(BasicCurveShape shape, bool report, out TakenValue value)
        {
            value = TakenValue.None;
            void Fail(string message) { if (report) ShowError(message); }

            if (SelectedTarget() == TimeShapeTarget.Both)
            {
                value = new TakenValue(ZyAttribute.ModulationValueType, ZyAttribute.ModulationValue, null, null);
                return true;
            }
            if (AttributeHasValueCheck.IsChecked != true) return true;
            string? type = SelectedAttributeValueType();
            if (type == null)
            {
                Fail("Choose the type of the attribute's value, in the Attribute column.");
                return false;
            }
            if (shape == BasicCurveShape.Curve && !CurveValueTypes.Contains(type))
            {
                Fail("An attribute whose 𝜏Δ Shape is Curve carries a range, the range its curve is scaled into: " +
                     "pick int64Range or doubleRange as the attribute's value type.");
                return false;
            }
            if (type == "Asset")
            {
                if (_attributeAssetData == null)
                {
                    Fail("Choose the attribute's asset first, with the Select Asset button in the Attribute column.");
                    return false;
                }
                value = new TakenValue(type, _attributeAssetData, _attributeAssetName, _attributeAssetKind);
                return true;
            }
            if (!TryReadValueFrom(type, AttributeValueBox, AttributeBoolValueCombo, AttributeRangeLowBox, AttributeRangeHighBox,
                    checkBounds: false, out string canonical, out string? error))
            {
                Fail("The attribute's value: " + error);
                return false;
            }
            value = new TakenValue(type, canonical, null, null);
            return true;
        }

        /// <summary>The attribute's own value for <see cref="PeekAttribute"/>: as it would be
        /// taken, or, while it cannot be read, its type and the text typed, so the entry
        /// still differs from the attribute it was opened on.</summary>
        private TakenValue PeekAttributeValue()
        {
            if (TryTakeAttributeValue(AttributeShape(), report: false, out var value)) return value;
            if (AttributeHasValueCheck.IsChecked != true) return TakenValue.None;
            var typed = CaptureAttributeValue();
            return new TakenValue(typed.Type ?? "", $"{typed.Text}|{typed.Bool}|{typed.Low}|{typed.High}", typed.AssetName, typed.AssetKind);
        }

        // ── The asset an Asset-valued atom carries a copy of ───────────────────

        /// <summary>The asset picked for the atom being entered, or null if none is.</summary>
        private AssetListItem? _chosenAsset;

        /// <summary>The picked asset's data, serialized at the moment it was picked.</summary>
        private string? _chosenAssetData;

        /// <summary>
        /// An asset is copied, not linked: its data is serialized here and now, so what
        /// the atom carries is a copy of the asset as it stands at this moment. Later
        /// edits to the asset it came from do not reach the atom.
        /// </summary>
        private static readonly JsonSerializerOptions AssetCopyOptions = new()
        {
            Converters = { new JsonStringEnumConverter() },
            ReferenceHandler = ReferenceHandler.IgnoreCycles,
        };

        /// <summary>
        /// Select Asset does not open anything of its own: it raises a request and
        /// brings the real Assets panel forward. Double-clicking an asset there
        /// answers the request — the same gesture that otherwise opens the asset's
        /// editor, routed here instead because this atom asked. The strip on the
        /// panel shows the request and carries its Cancel. The picked asset's name
        /// shows in the lane below the button.
        /// </summary>
        private void SelectAssetButton_Click(object sender, RoutedEventArgs e)
        {
            string purpose = _chosenSymbol is string symbol
                ? $"the {symbol} atom"
                : "the atom being entered";

            AssetPickRequest.Begin(this, purpose, chosen =>
            {
                if (!TryCopyAssetData(chosen, out string data))
                {
                    ShowError($"'{chosen.DisplayName}' could not be copied. The Inspector log says why.");
                    return;
                }

                _chosenAsset = chosen;
                _chosenAssetData = data;
                ChosenAssetText.Text = chosen.DisplayName;
            });

            (Application.Current?.MainWindow as MainWindow)?.BringAssetsPanelForward();
        }

        /// <summary>
        /// Serializes the asset behind a picked row. The Tag is declared as object, so
        /// its runtime type has to be handed to the serializer — serializing it as
        /// object writes an empty record instead of the asset.
        /// </summary>
        private static bool TryCopyAssetData(AssetListItem item, out string data)
        {
            data = "";
            if (item.Tag == null)
            {
                TraceLogger.LogInspectorEvent("Attributes",
                    $"Asset '{item.DisplayName}' carries no data to copy into an atom.");
                return false;
            }

            try
            {
                // A rhythm is written as the palettes' attributes hold one, the form that is
                // read back for its button (D252 sixteenth amendment); every other asset in
                // the general form, which nothing reads yet.
                data = AssetAttributes.Write(item.Tag)
                    ?? JsonSerializer.Serialize(item.Tag, item.Tag.GetType(), AssetCopyOptions);
                return true;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Attributes",
                    $"Could not copy asset '{item.DisplayName}' into an atom: {ex.Message}");
                return false;
            }
        }

        private void ClearChosenAsset()
        {
            _chosenAsset = null;
            _chosenAssetData = null;
            ChosenAssetText.Text = "None chosen";
        }

        // ── Add the entered atom to the attribute being built ──────────────────

        /// <summary>
        /// Adds the entered atom to the list — or, while an atom of the list is open to
        /// be changed (D456 second amendment), puts the changed atom in its place.
        /// </summary>
        private void AddAtomToAttributeButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryBuildEnteredAtom(out Atom? atom)) return;
            NoteEntryChange("typing");
            bool editing = _editedAtom != null;
            if (editing) ApplyAtomEdits(atom!);
            else AppendToList(atom!);
            NoteEntryChange(editing ? $"the {atom!.SymbolName} atom's edits" : $"the {atom!.SymbolName} atom added");
        }

        /// <summary>
        /// The atom now entered — the symbol chosen in the Atom section's Symbol box, bare
        /// or with the value entered for it, and its time shape under Atoms — or the
        /// reason none can be made yet, shown when <paramref name="report"/>, and false.
        /// Add Atom appends it to the list; Apply Edits puts it in the edited atom's place.
        /// </summary>
        private bool TryBuildEnteredAtom(out Atom? atom, bool report = true)
        {
            atom = null;
            void Fail(string message) { if (report) ShowError(message); }

            // The list holds the vocabulary's NAMES, which is what a person reads
            // and filters by; the atom holds the enum value itself (ruling A17).
            if (_chosenSymbol is not string symbolName ||
                !Enum.TryParse<ZySymbol>(symbolName, out var symbol))
            {
                Fail("Choose the atom's symbol first, in the Atom section's Symbol box.");
                return false;
            }

            // The atom's own time shape (D456 first amendment), under Atoms only. A Curve
            // keeps the curve the changed atom was drawn with, if it had one.
            var shape = EnteredAtomShape();
            TimeCurve? curve = shape == BasicCurveShape.Curve ? _editedAtomCurve?.Clone() : null;

            if (HasValueCheck.IsChecked != true)
            {
                if (shape == BasicCurveShape.Curve)
                {
                    Fail("An atom whose time shape is Curve carries a range, the range its curve is scaled into: " +
                         "tick Carries a value and enter an int64Range or doubleRange.");
                    return false;
                }
                atom = new Atom { Symbol = symbol, TimeShape = shape };
                return true;
            }

            string? valueType = SelectedValueType();
            if (valueType == null)
            {
                Fail("Choose the value's type.");
                return false;
            }
            if (shape == BasicCurveShape.Curve && !CurveValueTypes.Contains(valueType))
            {
                Fail("An atom whose time shape is Curve carries a range, the range its curve is scaled into: " +
                     "pick int64Range or doubleRange.");
                return false;
            }

            // An asset is picked rather than entered, so it is not read from the entry:
            // the copy was made when it was picked and is carried alongside its name. An
            // atom open to be changed keeps its own asset unless another is picked.
            if (valueType == "Asset")
            {
                if (_chosenAsset != null)
                {
                    atom = new Atom
                    {
                        Symbol = symbol,
                        ValueType = valueType,
                        Value = _chosenAssetData,
                        AssetName = _chosenAsset.DisplayName,
                        AssetKind = _chosenAsset.Category.ToString(),
                        TimeShape = shape,
                    };
                    return true;
                }
                if (_editedAtom is { ValueType: "Asset" } held)
                {
                    atom = new Atom
                    {
                        Symbol = symbol,
                        ValueType = valueType,
                        Value = held.Value,
                        AssetName = held.AssetName,
                        AssetKind = held.AssetKind,
                        TimeShape = shape,
                    };
                    return true;
                }
                Fail("Choose an asset first.");
                return false;
            }

            if (!TryReadValue(valueType, out string canonical, out string? error))
            {
                Fail(error!);
                return false;
            }

            atom = new Atom { Symbol = symbol, ValueType = valueType, Value = canonical, TimeShape = shape, TimeCurve = curve };
            return true;
        }

        // ── Editing an atom of the list (D456 second and third amendments) ─────
        //
        // His words 2026-11-29: "Make their time shape and value editable." A
        // double-click on an atom of the list opens it in the Atom section: its symbol
        // stands there, fixed, and its value and time shape are entered as for a new
        // atom; Apply Edits puts the edited atom in its place in the list, and
        // Discard Edits leaves it as it was. The words on screen are his of
        // 2026-11-30: "Edit Atom:", "Apply Edits", "Discard Edits".

        /// <summary>The atom of the list open in the Atom section to be edited, or null.</summary>
        private Atom? _editedAtom;

        /// <summary>The drawn curve of the atom being edited, kept while its shape stays Curve.</summary>
        private TimeCurve? _editedAtomCurve;

        /// <summary>For the tests: the atom of the list open to be edited, or null.</summary>
        internal Atom? EditedAtom => _editedAtom;

        private void PendingList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if ((ItemsControl.ContainerFromElement(PendingList, e.OriginalSource as DependencyObject) as ListBoxItem)
                    ?.Content is not Atom atom) return;
            e.Handled = true;
            OpenAtomForEditing(atom);
        }

        /// <summary>
        /// Opens an atom of the list in the Atom section to be changed. An atom being
        /// entered there, or changes not applied to another, are asked about first.
        /// Returns true when the atom is open.
        /// </summary>
        internal bool OpenAtomForEditing(Atom atom)
        {
            if (ReferenceEquals(atom, _editedAtom)) return true;
            if (!_pendingAtoms.Any(a => ReferenceEquals(a, atom))) return false;

            bool work = _editedAtom != null ? AtomEntryDiffers() : _chosenSymbol != null;
            if (work && !Confirm(
                    _editedAtom != null
                        ? $"The edits to the {_editedAtom.SymbolName} atom have not been applied. Opening another atom discards them."
                        : "The atom being entered in the Atom section has not been added. Opening an atom of the list discards it.",
                    "Discard It and Open", "Keep It"))
                return false;

            ClearAtomEntry();
            _editedAtom = atom;
            _editedAtomCurve = atom.TimeCurve?.Clone();
            FillAtomEntry(atom);
            AtomSymbolBox.IsEnabled = false;
            // The button's help card, in the XAML, says what it does under both captions.
            AddAtomToAttributeButton.Content = "Apply Edits";
            DiscardEditsButton.Visibility = Visibility.Visible;
            ShowEditAtomTitle(atom.SymbolName);
            return true;
        }

        /// <summary>
        /// The Atom section's heading while an atom of the list is open there: "Edit
        /// Atom: " and the atom's name, the name in the house highlight color (D456
        /// third amendment, his words 2026-11-30: "It should just say 'Edit Atom:' and
        /// then the name of the atom being edited, with that name highlighted").
        /// </summary>
        private void ShowEditAtomTitle(string atomName)
        {
            AtomSectionTitle.Inlines.Clear();
            AtomSectionTitle.Inlines.Add(new System.Windows.Documents.Run(EditAtomTitleLead));
            AtomSectionTitle.Inlines.Add(new System.Windows.Documents.Run(atomName)
            {
                Foreground = TryFindResource("ZySplitBorderHighlight") as System.Windows.Media.Brush
                             ?? EditedAtomNameFallbackBrush,
            });
        }

        /// <summary>What the Atom section's heading reads before the edited atom's name.</summary>
        internal const string EditAtomTitleLead = "Edit Atom: ";

        /// <summary>The house highlight color, for a host whose resources do not hold it.</summary>
        private static readonly System.Windows.Media.Brush EditedAtomNameFallbackBrush = MakeEditedAtomNameFallbackBrush();

        private static System.Windows.Media.Brush MakeEditedAtomNameFallbackBrush()
        {
            var brush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x02, 0xD1, 0xD4));
            brush.Freeze();
            return brush;
        }

        /// <summary>The Atom section filled from an atom of the list: its symbol, time shape and value.</summary>
        private void FillAtomEntry(Atom atom)
        {
            WriteChoice(AtomSymbolBox, atom.SymbolName);
            SetChosenSymbol(atom.SymbolName);
            // The shape first: a Curve narrows the value types to the ranges.
            SelectAtomShape(atom.TimeShape);
            HasValueCheck.IsChecked = atom.ValueType != null;
            if (atom.ValueType == null) return;

            var item = ValueTypeCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (i.Content as string) == atom.ValueType);
            if (item != null) ValueTypeCombo.SelectedItem = item;
            string value = atom.Value ?? "";
            switch (atom.ValueType)
            {
                case "boolean":
                    BoolValueCombo.SelectedItem = BoolValueCombo.Items.OfType<ComboBoxItem>()
                        .FirstOrDefault(i => string.Equals(i.Content as string, value, StringComparison.OrdinalIgnoreCase));
                    break;
                case "int64Range":
                case "doubleRange":
                    var ends = value.Trim('[', ']', ' ').Split(',');
                    RangeLowBox.Text = ends.Length > 0 ? ends[0].Trim() : "";
                    RangeHighBox.Text = ends.Length > 1 ? ends[1].Trim() : "";
                    break;
                case "Asset":
                    ChosenAssetText.Text = atom.AssetName ?? "None chosen";
                    break;
                default:
                    WriteChoice(ValueBox, value);
                    break;
            }
        }

        /// <summary>The changed atom in its place in the list, selected there; the section empties.</summary>
        private void ApplyAtomEdits(Atom changed)
        {
            int index = -1;
            for (int i = 0; i < _pendingAtoms.Count; i++)
                if (ReferenceEquals(_pendingAtoms[i], _editedAtom)) { index = i; break; }

            ClearAtomEntry();
            if (index < 0) return;
            _pendingAtoms[index] = changed;
            PendingList.SelectedIndex = index;
        }

        /// <summary>True when the Atom section no longer holds the atom open to be changed as it is in the list.</summary>
        private bool AtomEntryDiffers() =>
            _editedAtom != null
            && (!TryBuildEnteredAtom(out var entered, report: false) || !entered!.SameContentAs(_editedAtom));

        private void DiscardEditsButton_Click(object sender, RoutedEventArgs e) => ClearAtomEntry();

        /// <summary>The Atom section back to entering a new atom.</summary>
        private void EndAtomEditing()
        {
            _editedAtom = null;
            _editedAtomCurve = null;
            AtomSymbolBox.IsEnabled = true;
            AddAtomToAttributeButton.Content = "Add Atom to Attribute";
            DiscardEditsButton.Visibility = Visibility.Collapsed;
            AtomSectionTitle.Text = "Atom";
        }

        // ── Reorder the atoms ──────────────────────────────────────────────────

        private void MoveAtomUpButton_Click(object sender, RoutedEventArgs e) => MoveSelectedAtom(-1);

        private void MoveAtomDownButton_Click(object sender, RoutedEventArgs e) => MoveSelectedAtom(1);

        /// <summary>
        /// Moves the selected atom one place up (offset -1) or down (offset +1),
        /// keeping it selected. Does nothing at the end it is already against.
        /// <para>
        /// Reordering acts on ONE atom, so with several selected it does nothing:
        /// which of several a single step should move, and where the others should
        /// land, is not something the arrows can answer. The minus button beside
        /// them is the one that takes a whole selection.
        /// </para>
        /// </summary>
        private void MoveSelectedAtom(int offset)
        {
            if (PendingList.SelectedItems.Count != 1) return;

            int from = PendingList.SelectedIndex;
            if (from < 0) return;

            int to = from + offset;
            if (to < 0 || to >= _pendingAtoms.Count) return;

            NoteEntryChange("typing");
            _pendingAtoms.Move(from, to);
            PendingList.SelectedIndex = to;
            NoteEntryChange("an atom moved");
        }

        /// <summary>
        /// Deletes every selected atom from the attribute being built, on the click,
        /// with nothing asked first. Several atoms are selected with Shift (a run)
        /// or Ctrl (one at a time) and go together. Does nothing when none is
        /// selected, as the two arrows beside it do.
        /// <para>
        /// Nothing is left selected afterwards: the button is not to stay armed over
        /// a list whose contents have just moved up under the cursor.
        /// </para>
        /// </summary>
        private void DeleteAtomButton_Click(object sender, RoutedEventArgs e)
        {
            if (PendingList.SelectedItems.Count == 0) return;

            // Taken as a list first: removing from the collection empties
            // SelectedItems as it goes, so enumerating it while deleting would
            // read a list being rewritten underneath.
            var doomed = PendingList.SelectedItems.Cast<Atom>().ToList();
            NoteEntryChange("typing");

            // Removed by POSITION, matching on object identity, so that two atoms
            // carrying the same symbol and value cannot be mistaken for each other
            // — which is what Remove(atom) would risk if Atom ever compared by
            // value. Backwards, so each removal leaves the earlier indices intact.
            for (int i = _pendingAtoms.Count - 1; i >= 0; i--)
            {
                if (doomed.Any(d => ReferenceEquals(d, _pendingAtoms[i])))
                    _pendingAtoms.RemoveAt(i);
            }

            // An atom deleted while open to be changed has nothing left to change.
            if (_editedAtom != null && doomed.Any(d => ReferenceEquals(d, _editedAtom)))
                ClearAtomEntry();

            PendingList.UnselectAll();
            NoteEntryChange(doomed.Count == 1 ? "an atom removed" : "atoms removed");
        }

        private void AppendToList(Atom atom)
        {
            _pendingAtoms.Add(atom);
            ClearAtomEntry();
            // No confirmation message: the atom appearing in the list says it.
        }

        /// <summary>Empties the atom being entered: its symbol and the fields its value is
        /// entered through. The attribute's own symbol, above it, stands.</summary>
        private void ClearAtomEntry()
        {
            // An atom entered or cleared ends any tie (D444 first amendment).
            UntieList();
            // The atom's symbol goes, so the next atom starts from nothing (D533 first
            // amendment: the atom's symbol has a box of its own).
            SetChosenSymbol(null);
            WriteChoice(AtomSymbolBox, "");
            WriteChoice(ValueBox, "");
            BoolValueCombo.SelectedItem = null;
            RangeLowBox.Text = "";
            RangeHighBox.Text = "";
            ClearChosenAsset();
            // The next atom starts with no time shape of its own (D456 first amendment),
            // and an atom open to be changed is left (second amendment).
            SelectAtomShape(BasicCurveShape.None);
            EndAtomEditing();
        }

        /// <summary>
        /// Validates the entered value against the chosen type and returns its
        /// invariant-culture canonical text.
        /// </summary>
        private bool TryReadValue(string valueType, out string canonical, out string? error)
            => TryReadValueFrom(valueType, ValueBox, BoolValueCombo, RangeLowBox, RangeHighBox,
                checkBounds: true, out canonical, out error);

        /// <summary>
        /// Validates a value entered through one set of value fields — the Atom section's
        /// or the Attribute column's own (D533 second amendment) — and returns its
        /// invariant-culture canonical text. <paramref name="checkBounds"/>: hold whole
        /// numbers to the attribute type's bounds (D459), which only the atom's value is.
        /// </summary>
        private bool TryReadValueFrom(string valueType, TextBox valueBox, ComboBox boolCombo,
            TextBox rangeLowBox, TextBox rangeHighBox, bool checkBounds, out string canonical, out string? error)
        {
            canonical = "";
            error = null;
            switch (valueType)
            {
                // int64: the whole 64-bit range, the name saying so (D442).
                case "int64":
                    if (long.TryParse(valueBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long i))
                    {
                        if (checkBounds && OutOfBounds(i, out error)) return false;
                        canonical = i.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                    error = "The value must be a whole number.";
                    return false;

                // Symbol: the name of a ZySymbol in the vocabulary, written back in
                // the vocabulary's own spelling (D442; session's choice).
                case "Symbol":
                    if (Enum.TryParse<ZySymbol>(valueBox.Text.Trim(), ignoreCase: true, out var symbol)
                        && symbol != ZySymbol.Undefined
                        // A range sentinel (MODES, ModesRangeEnd) is a group's boundary,
                        // not a symbol: a group name left in the box is no value.
                        && !ZySymbolGroups.IsSentinel(symbol))
                    {
                        canonical = symbol.ToString();
                        return true;
                    }
                    error = "The value must be the name of a symbol in the vocabulary.";
                    return false;

                case "double":
                    if (double.TryParse(valueBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    {
                        canonical = d.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                    error = "The value must be a number.";
                    return false;

                case "boolean":
                    if ((boolCombo.SelectedItem as ComboBoxItem)?.Content is string b)
                    {
                        canonical = b;
                        return true;
                    }
                    error = "Pick True or False.";
                    return false;

                // Both ends are written into the one value, as "[low, high]".
                case "int64Range":
                    if (!long.TryParse(rangeLowBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long low) ||
                        !long.TryParse(rangeHighBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long high))
                    {
                        error = "Both ends of the range must be whole numbers.";
                        return false;
                    }
                    if (low > high)
                    {
                        error = "The range's low end must not be above its high end.";
                        return false;
                    }
                    if (checkBounds && (OutOfBounds(low, out error) || OutOfBounds(high, out error))) return false;
                    canonical = string.Create(CultureInfo.InvariantCulture, $"[{low}, {high}]");
                    return true;

                case "doubleRange":
                    if (!double.TryParse(rangeLowBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double dLow) ||
                        !double.TryParse(rangeHighBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double dHigh) ||
                        !double.IsFinite(dLow) || !double.IsFinite(dHigh))
                    {
                        error = "Both ends of the range must be numbers.";
                        return false;
                    }
                    if (dLow > dHigh)
                    {
                        error = "The range's low end must not be above its high end.";
                        return false;
                    }
                    canonical = string.Create(CultureInfo.InvariantCulture, $"[{dLow}, {dHigh}]");
                    return true;

                default: // String — any text, taken as-is.
                    canonical = valueBox.Text;
                    return true;
            }
        }

        /// <summary>True, with the reason, when a whole number lies outside the bounds of
        /// the attribute's type (D459); the typing guard keeps such a number out of the
        /// boxes, and this keeps it out of an atom whatever reached them.</summary>
        private bool OutOfBounds(long value, out string? error)
        {
            error = null;
            if (ActiveBounds() is not { } rule || AttributeValueRules.InBounds(rule, value)) return false;
            error = $"A {AttributeTypeNames.DisplayName(_attributeType)} value runs from {rule.Min} to {rule.Max}.";
            return true;
        }

        // ── Submitting the whole attribute ─────────────────────────────────────

        /// <summary>
        /// Hands the entered attribute to the host, which puts it in the place it
        /// named in <see cref="DestinationName"/>. The entry empties for the next
        /// attribute only if the host took it: a refused attribute stays on screen
        /// to be corrected.
        /// </summary>
        private void AddAttributeToButton_Click(object sender, RoutedEventArgs e)
        {
            SubmitAttribute();
        }

        /// <summary>
        /// OK is the same submit as "Add attribute to …", and when the host takes
        /// the attribute it also asks the host to put the control away. A refused
        /// or incomplete entry stays on screen and the control stays open.
        /// </summary>
        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (SubmitAttribute())
                CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Discards the whole entry in progress — the attribute's fixed properties,
        /// its pending atoms, and the atom value being entered — and asks the host
        /// to put the control away. Nothing is added anywhere. Live at every point,
        /// the symbol list's tie included (D444 third amendment); when the entry holds
        /// work it asks first (his principle 2026-11-11).
        /// </summary>
        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (!MayLeaveEntry("close")) return;
            ClearDefinition();
            ClearAtomEntry();
            ResetEntryHistory();
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Clear (D444 third amendment, his words 2026-11-28: "there's no way to reset
        /// and clear the data you've entered to start over"): empties the whole entry —
        /// name, Type, time shape, the attribute's symbol, the atoms in the list and the
        /// atom being entered, the symbol list's tie — and leaves the editor open for a
        /// fresh start. Live at every point. When the entry holds work it asks first.
        /// </summary>
        private void ClearEntryButton_Click(object sender, RoutedEventArgs e)
        {
            if (!MayLeaveEntry("clear")) return;
            NoteEntryChange("typing");
            ClearDefinition();
            ClearAtomEntry();
            // Clear is a step: Ctrl+Z brings the whole entry back (D444 sixth amendment).
            NoteEntryChange("Clear");
        }

        /// <summary>
        /// Builds and hands over the entered attribute. True only when every place
        /// ticked took it; the entry then empties for the next attribute. A refused
        /// attribute stays on screen to be corrected.
        /// <para>
        /// Global / Local (D469): Local hands it to the host, as every submit did
        /// before; Global puts it in the system attribute library; both do both. The
        /// library's name check comes FIRST, before the host is asked, so a refusal
        /// leaves nothing half done — the attribute is in both places or in neither.
        /// The library gets its own copy, so nothing the host does to its attribute
        /// reaches the library's.
        /// </para>
        /// </summary>
        private bool SubmitAttribute()
        {
            if (!TryTakeAttribute(out ZyAttribute? attribute)) return false;
            // The name the Sememe over again: asked first (D538 first amendment).
            if (!MayUseNameThatIsTheSememe(attribute!)) return false;

            bool local = GoesLocal, global = GoesGlobal;
            if (!local && !global)
            {
                ShowError("Tick Local, Global or both, to say where the attribute goes.");
                return false;
            }
            if (global && SystemLibraryHolds(attribute!.Name))
            {
                ShowError(
                    $"The system attribute library already has an attribute named \"{attribute.Name}\". " +
                    "Give this one a different name to distinguish it, or untick Global.");
                return false;
            }

            if (local)
            {
                var handover = new AttributeDefinedEventArgs(attribute!);
                AttributeDefined?.Invoke(this, handover);
                if (!handover.Accepted) return false;
            }
            if (global && !SystemLibraryAdd(attribute!.Clone()))
            {
                // Checked a moment ago, so only a failure to write lands here; the
                // host has already taken its copy, so say so rather than refuse.
                ShowError("The attribute could not be put in the system attribute library.");
            }

            ClearDefinition();
            // The attribute is handed over: its history ends (D444 sixth amendment).
            ResetEntryHistory();
            return true;
        }

        /// <summary>
        /// Builds the attribute now entered, or reports what is still missing and
        /// returns false. The atoms are cloned, so the caller owns what it gets.
        /// </summary>
        private bool TryTakeAttribute(out ZyAttribute? attribute)
        {
            attribute = null;

            string name = AttributeNameBox.Text.Trim();
            if (name.Length == 0)
            {
                ShowError("Give the attribute a name.");
                return false;
            }
            // D533 and its first amendment (his words 2026-11-19: "An attribute can
            // simply be its name and its symbol. The symbol may be its entire semantic
            // content." — and of the atoms: "It may be a modifier, a parameter or
            // contextualization of the primary semantic which is the attribute symbol").
            // The symbol chosen in the Sememe box is the attribute's own,
            // and it is required; the atoms in the list, none or many, go with it. An atom
            // entered in the Atom section but not added is not taken.
            if (_primarySymbol is not string primaryName ||
                !Enum.TryParse<ZySymbol>(primaryName, out var primary))
            {
                ShowError("Choose the attribute's symbol in the Sememe box, in the lane at the top.");
                return false;
            }
            List<Atom> atoms = TakenAtoms();
            // Under Atoms and Both, at least one atom carries a time shape (D456 first
            // amendment: "one or more of its atoms have time shapes"; sixth amendment).
            if (HasAtomShapes(SelectedTarget()) && !atoms.Any(a => a.TimeShape != BasicCurveShape.None))
            {
                ShowError($"Domain(s) reads {SelectedTarget()}, but no atom in the list has a time shape. Give one a time shape " +
                          "(double-click it in the list to change it), or set Domain(s) to None.");
                return false;
            }
            // The attribute's own shape, Constant or Curve under Attribute, None otherwise
            // (D456 and its first amendment). A Curve hands back the curve the attribute
            // arrived with, or none: it is then drawn when the attribute is applied in the
            // sketch (D450).
            BasicCurveShape shape = AttributeShape();
            TimeCurve? curve = shape == BasicCurveShape.Curve ? _loadedTimeCurve?.Clone() : null;
            // The attribute's own value (D533 second amendment), under its shape's rules
            // (D456 seventh amendment).
            if (!TryTakeAttributeValue(shape, report: true, out var value)) return false;

            attribute = new ZyAttribute
            {
                Name = name,
                PrimarySymbol = primary,
                ValueType = value.Type,
                Value = value.Value,
                AssetName = value.AssetName,
                AssetKind = value.AssetKind,
                TimeShape = shape,
                TimeCurve = curve,
                Atoms = atoms,
                // The carried Type (D394 fifth amendment): the one an attribute opened
                // here arrived with, Undefined for a new one.
                AttributeType = _attributeType,
            };
            return true;
        }

        /// <summary>
        /// Empties the entry, ready for the next attribute — the symbol side too: the
        /// chosen symbol is dropped from the list and the Symbol box emptied, so the
        /// atom-entry controls go inactive (his fault report 2026-10-23: after a
        /// submit the symbol stayed selected, Add Atom stayed live, and nothing typed
        /// in the box would clear it).
        /// </summary>
        private void ClearDefinition()
        {
            // Many lists change here at once: none of them is a step of its own.
            _noteHold++;
            try { ClearDefinitionBody(); }
            finally { _noteHold--; }
        }

        private void ClearDefinitionBody()
        {
            _pendingAtoms.Clear();
            // The atom being entered goes too: it is not carried into the next attribute.
            ClearAtomEntry();
            AttributeNameBox.Text = "";
            // The choices first, so that the filter re-run by emptying the boxes
            // finds nothing to keep.
            _primarySymbol = null;
            WriteChoice(SymbolFilterBox, "");
            UntieList();
            // The next attribute is a new one: it does not inherit the type
            // of an attribute the control had been opened on. Its value rules are
            // applied by the Domain(s) pick below or at the end of this method.
            _attributeType = AttributeType.Undefined;
            // The next attribute starts with Time shape None (D456 and its first
            // amendment) — no carry-over, and no drawn curve from the attribute last
            // opened here (D450). The atoms are gone already, so nothing is asked.
            _loadedTimeCurve = null;
            SelectTarget(TimeShapeTarget.None);
            ShapeCombo.SelectedItem = null;
            SelectAtomShape(BasicCurveShape.None);
            ApplyTargetEnabling();
            ApplyValueRules();
            // The attribute's own value goes too (D533 second amendment), after the
            // rules, which free its fields now Domain(s) reads None.
            ClearAttributeValueEntry();
            // Global / Local back at rest (D469): a Global tick is never carried
            // into the next attribute unseen.
            ResetScopeChoice();
            // A new attribute is entered next: Clear is offered again.
            _openedAttribute = null;
            ClearEntryButton.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Reports what the entry still needs. There is no message line under the
        /// buttons any more, so a problem the user must act on is a dialog instead.
        /// </summary>
        private void ShowError(string message)
        {
            if (ErrorSink != null) { ErrorSink(message); return; }
            MessageBoxLite.Show(message, "Attribute Entry", Window.GetWindow(this));
        }
    }
}
