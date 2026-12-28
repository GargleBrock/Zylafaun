using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views.Controls.UniversalTimeline;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls.ContrapuntalStyleSelector;

/// <summary>
/// Font size for a note-length option label: notation glyphs render LARGE —
/// they are notation, not text (user, 2026-07-09) — while the parenthesized
/// prose options ("(none)", "(the C.F.'s whole rest)") keep the field-label
/// size. The leading "(" is the discriminator.
/// </summary>
public sealed class NoteLengthFontSizeConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        => value is string s && s.StartsWith('(') ? 12.0 : 18.0;

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// The contrapuntal-texture configuration frame (ISS-088): a palette of the ten
/// texture units above the universal timeline they are arranged on, in one frame.
/// Extracted from <see cref="ContrapuntalStylesWindow"/> so it can be hosted in a
/// <see cref="DropdownBar"/> drawer. Click a palette unit to append it to the
/// timeline; drag one in to drop it at a boundary.
/// </summary>
public partial class ContrapuntalTexturePanel : UserControl
{
    private static readonly SolidColorBrush HoverBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly SolidColorBrush NormalBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));

    private const double PaletteDragThreshold = 3.0;
    private Point _paletteDragStart;
    private bool _paletteIsDragging;
    private FrameworkElement? _paletteCapturedElement;

    static ContrapuntalTexturePanel()
    {
        HoverBrush.Freeze();
        NormalBrush.Freeze();
    }

    // Per-unit parameters set in the unit's parameter dialog, keyed by the
    // TimelineUnit's Id. The unit's Payload stays the shared immutable catalog
    // Entry (texture identity); the parameters live here so palette prototypes
    // and clones never share mutable state. Entries for removed units are
    // harmless orphans; GetTextureSection reads only live units.
    private sealed record UnitParameters(
        string? IdiomId,
        string? DissonanceMethodId,
        IReadOnlyDictionary<string, double>? RuleWeightValues,
        int? FreeVoicesAbove,
        int? FreeVoicesBelow,
        string? DroneExtent,
        int? DronePercent,
        int? DroneOctave,
        bool? DroneRestsAtStructuralBreaks,
        ulong? DroneHeadStartChronons,
        ulong? DroneInternalRestChronons,
        string? DroneSegmentBreakLevel,
        int? DroneSegmentBreakCount,
        int? DroneSegmentBreakPercent,
        string? DroneSoloBreakLevel,
        int? DroneSoloBreakCount,
        int? DroneSoloBreakPercent,
        ulong? DroneReintroChronons,
        double? DroneReintroPercent,
        bool? DroneEndWithDrone,
        // The Fux species per free voice (RULINGS C10-11/13): index =
        // stack − 1 per side; null elements = never-touched picks.
        IReadOnlyList<string?>? FuxSpeciesAbove = null,
        IReadOnlyList<string?>? FuxSpeciesBelow = null);

    // The one texture whose dialog offers the structural-rest option (user,
    // 2026-07-08: an option on the Cantus-Firmus-with-Drone dialog).
    private const string CfDroneTextureKey = "cf-drone";

    // The texture whose dialog replaces the generic "Drone runs:" extent with
    // the segment-termination + solo-length controls (user, 2026-07-10).
    private const string CfIntermittentDroneTextureKey = "cf-intermittent-drone";

    // The structural levels an intermittent drone's segments/solos can break
    // on (user, 2026-07-10) — the chant breathing hierarchy (RestLevel,
    // ISS-073), deepest first. The phrase-final cadence is the default level
    // and stores as null.
    private static readonly (string Label, string? Key)[] BreakLevelOptions =
    {
        ("Chant unit (verse end)", TextureUnitEntry.BreakLevelChantUnit),
        ("Phrase-final cadence", null),
        ("Medial cadence (mediatio)", TextureUnitEntry.BreakLevelPhraseMedial),
        ("Subordinate breath (incisio)", TextureUnitEntry.BreakLevelPhraseSubordinate),
    };

    // How a segment/solo bound is reached: count that many breaks of the
    // level, or take the such break nearest a percent point (index 1).
    private static readonly string[] BreakBoundModes = { "after counting", "nearest to" };

    private static int BreakLevelIndex(string? key)
    {
        // The default level may arrive spelled out or as null — same meaning.
        if (key == TextureUnitEntry.BreakLevelPhraseFinal) key = null;
        for (int i = 0; i < BreakLevelOptions.Length; i++)
            if (BreakLevelOptions[i].Key == key) return i;
        return 1; // unknown key (a newer build's file) → the default level
    }

    private static string? BreakLevelKey(int index)
        => index >= 0 && index < BreakLevelOptions.Length ? BreakLevelOptions[index].Key : null;

    // Note-length choices for the drone's rest values (user, 2026-07-09):
    // head start = the drone sounds alone this long before the chant begins;
    // break rest = how long the drone rests from each structural seam.
    // Lengths display as NOTATION (user, 2026-07-09): note glyphs, and any
    // length beyond a whole note shown as TIED whole notes, not breve/long.
    private const string QuarterGlyph = "\U0001D15F";
    private const string HalfGlyph = "\U0001D15E";
    private const string WholeGlyph = "\U0001D15D";
    private const string TieGlyph = "‿"; // undertie — reads as the tie

    private static readonly (string Label, ulong? Chronons)[] HeadStartOptions =
        BuildLengthOptions("(none)");
    // Short enough to fit the closed box — "(the C.F.'s whole rest)" overflowed
    // and rendered clipped (user, 2026-07-09). Meaning unchanged: unset = the
    // drone rests for the C.F.'s own full rest.
    private static readonly (string Label, ulong? Chronons)[] InternalRestOptions =
        BuildLengthOptions("(the C.F.'s rest)");

    // Re-intro choices (user, 2026-07-10): the note lengths plus a percent-of-
    // the-seam's-rest option at the LAST index. "(none)" and the percent row
    // both carry null chronons; the index tells them apart.
    private static readonly (string Label, ulong? Chronons)[] ReintroOptions =
        BuildLengthOptions("(none)")
            .Append(("(percent of the rest)", (ulong?)null))
            .ToArray();

    private static int ReintroPercentIndex => ReintroOptions.Length - 1;

    private static (string Label, ulong? Chronons)[] BuildLengthOptions(string noneLabel)
    {
        ulong w = Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        return new (string, ulong?)[]
        {
            (noneLabel, null),
            (QuarterGlyph, w / 4),
            (HalfGlyph, w / 2),
            (WholeGlyph, w),
            (WholeGlyph + TieGlyph + WholeGlyph, 2 * w),
            (WholeGlyph + TieGlyph + WholeGlyph + TieGlyph
                + WholeGlyph + TieGlyph + WholeGlyph, 4 * w),
        };
    }

    private static int LengthOptionIndex((string Label, ulong? Chronons)[] options, ulong? chronons)
    {
        for (int i = 0; i < options.Length; i++)
            if (options[i].Chronons == chronons) return i;
        return 0;
    }

    private static ulong? LengthOptionChronons((string Label, ulong? Chronons)[] options, int index)
        => index >= 0 && index < options.Length ? options[index].Chronons : null;

    private readonly Dictionary<Guid, UnitParameters> _unitParameters = new();

    // The unit currently shown in the inline detail control (null = collapsed).
    private TimelineUnit? _detailUnit;
    private OrganumTextureCatalog.Entry? _detailTexture;
    // Guards the live-apply handlers while the control is being populated.
    private bool _populatingDetail;

    public ContrapuntalTexturePanel()
    {
        InitializeComponent();

        BuildPalette();

        // Empty-state prompt shown in the timeline before any texture is added.
        TextureTimeline.EmptyPlaceholderText = "Add one or more textures";

        // Time-domain percentages render as one row of cumulative boundary
        // numbers in the timeline itself (0 at the left, the running total at
        // each seam, 100 at the right). At call time the agent's duration /
        // seconds-list parameters resolve these percents to seconds.

        // Double-click rolls the inline texture-detail control open for that unit,
        // below the timeline; its settings apply live (no save/cancel).
        TextureTimeline.UnitActivated += OnUnitActivated;

        // Single-click selects a placed texture; the host scrubs the style-period
        // wheel to that texture's own era (user, 2026-07-09). Forward the
        // selection up as the texture's catalog key (null = selection cleared).
        TextureTimeline.SelectionChanged += (_, unit) =>
            TextureSelected?.Invoke(this,
                unit?.Payload is OrganumTextureCatalog.Entry entry ? entry.Key : null);

        // Every mutation path (palette click-append, drag-drop insert, Delete
        // key, Clear, agent load) goes through the Units collection, so this one
        // subscription is the live "the section changed" signal the host gates
        // the Idiom/Style bar on (user, 2026-07-08).
        TextureTimeline.Units.CollectionChanged += (_, _) =>
        {
            Touched = true;
            SectionChanged?.Invoke(this, EventArgs.Empty);
        };
    }

    /// <summary>Raised whenever the set of textures on the timeline changes.</summary>
    public event EventHandler? SectionChanged;

    /// <summary>Raised when a placed texture unit is clicked/selected, carrying its
    /// catalog key (null = selection cleared). The host scrubs the style-period
    /// wheel to that texture's era.</summary>
    public event EventHandler<string?>? TextureSelected;

    /// <summary>
    /// True once the user has edited the timeline or any unit's parameters since
    /// the last agent load. Compose uses this the way it uses the refinement
    /// drawer's flag: live texture edits override a SAVED agent's stored section
    /// only when actually touched (2026-07-08 fix — before this, composing with
    /// a named agent silently ignored every live texture edit, including the
    /// drone settings).
    /// </summary>
    public bool Touched { get; private set; }

    /// <summary>
    /// Re-asserts <see cref="Touched"/> when the studio restores its retained
    /// session (user ruling 2026-07-09): a restored-but-unsaved edit is still a
    /// user edit — it must keep overriding a saved agent at Compose exactly as
    /// it did before the restart.
    /// </summary>
    public void MarkTouched() => Touched = true;

    /// <summary>Whether at least one texture is placed on the timeline.</summary>
    public bool HasTextures => TextureTimeline.Units.Count > 0;

    // ───────────────────── Palette roll-up (user, 2026-07-10) ─────────────────────
    // Opening the Idiom/Style bar compresses this section to JUST the timeline:
    // the palette, the clear lane, and any open detail control roll away. The
    // palette comes back when the Auditing Textures bar is closed and reopened, or on a
    // double-click on any spot not occupied by a control; while rolled up,
    // hovering the section shows a help card saying exactly that.

    /// <summary>True while the palette (and clear lane) are hidden and only the
    /// timeline shows.</summary>
    public bool IsPaletteRolledUp { get; private set; }

    /// <summary>Compresses the section to just the timeline (palette, clear
    /// lane, and any open detail control hidden) and gives the frame the card on
    /// how to bring it back.</summary>
    public void RollUpPalette()
    {
        if (IsPaletteRolledUp) return;
        IsPaletteRolledUp = true;

        // Pin the frame's width BEFORE hiding the palette: the palette grid is
        // what holds the panel wide, and without the pin the timeline collapses
        // to its minimum width — the chips compress horizontally and a scrollbar
        // appears under the strip (user report, 2026-07-10).
        if (FrameBorder.ActualWidth > 0)
            FrameBorder.MinWidth = FrameBorder.ActualWidth;

        PaletteGrid.Visibility = Visibility.Collapsed;
        ClearLane.Visibility = Visibility.Collapsed;
        CollapseDetail();
        // 6px above and below the timeline strip in the compressed presentation
        // (user, 2026-07-10).
        TimelineScroller.Margin = new Thickness(6, 6, 6, 6);
        HelpPageCardWords.GiveCard(FrameBorder, "The textures", OrganumTextureCatalog.CardPage, "PicturesRolledUp");
    }

    /// <summary>Brings the palette (and clear lane) back and takes the frame's card away.</summary>
    public void ReopenPalette()
    {
        if (!IsPaletteRolledUp) return;
        IsPaletteRolledUp = false;
        FrameBorder.MinWidth = 0;
        PaletteGrid.Visibility = Visibility.Visible;
        ClearLane.Visibility = Visibility.Visible;
        TimelineScroller.Margin = new Thickness(6, 8, 6, 8);
        FrameBorder.ClearValue(HelpCard.PartsProperty);
    }

    private void Frame_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Only a double-click, and only while rolled up. Clicks on occupied
        // spots never arrive here: timeline chips, palette chips, and the
        // detail controls all mark their downs handled (or swallow them, as
        // buttons/combos/text boxes do) — an unhandled down that bubbles to
        // the frame is on empty background by definition.
        if (!IsPaletteRolledUp || e.ClickCount != 2) return;
        ReopenPalette();
        e.Handled = true;
    }

    // ───────────────────── Inline texture-detail control ─────────────────────

    private void OnUnitActivated(object? sender, TimelineUnit unit)
    {
        if (unit.Payload is not OrganumTextureCatalog.Entry entry)
        {
            CollapseDetail();
            return;
        }
        PopulateDetail(unit, entry);
    }

    private void PopulateDetail(TimelineUnit unit, OrganumTextureCatalog.Entry entry)
    {
        _populatingDetail = true;
        try
        {
            _detailUnit = unit;
            _detailTexture = entry;
            _unitParameters.TryGetValue(unit.Id, out var p);

            DetailTextureName.Text = entry.DisplayName;

            // Free-voice counts: variable-voice textures only, seeded from the
            // unit's stored counts or the texture's natural configuration.
            bool variable = entry.VariableVoices;
            DetailFreeVoicesRow.Visibility = variable ? Visibility.Visible : Visibility.Collapsed;
            var (texAbove, texBelow) = FreeVoiceLimits.Clamp(entry.DefaultAbove, entry.DefaultBelow);
            int above0 = p?.FreeVoicesAbove ?? texAbove;
            int below0 = p?.FreeVoicesBelow ?? texBelow;
            SetCountRange(AboveCountPicker, allowed: FreeVoiceLimits.TotalFreeMax - below0, selected: above0);
            SetCountRange(BelowCountPicker, allowed: FreeVoiceLimits.TotalFreeMax - above0, selected: below0);

            // Fux species per free voice (C10-11/13): one row per composed
            // voice, seeded from the unit's stored picks or the style default.
            RebuildFuxSpeciesRows(entry, p);

            // Drone extent + octave: drone textures only. The intermittent
            // texture replaces the generic extent row with its own
            // segment-termination + solo-length rows (user, 2026-07-10).
            bool hasDrone = entry.HasDrone;
            bool cfIntermittent = hasDrone && entry.Key == CfIntermittentDroneTextureKey;
            DetailDroneRow.Visibility = hasDrone && !cfIntermittent
                ? Visibility.Visible : Visibility.Collapsed;
            DetailDroneOctaveRow.Visibility = hasDrone ? Visibility.Visible : Visibility.Collapsed;

            DetailSegmentTerminationRow.Visibility = cfIntermittent
                ? Visibility.Visible : Visibility.Collapsed;
            DetailSoloLengthRow.Visibility = cfIntermittent
                ? Visibility.Visible : Visibility.Collapsed;
            PopulateBreakBound(SegmentBreakLevelPicker, SegmentBreakModePicker, SegmentBreakValueBox,
                p?.DroneSegmentBreakLevel, p?.DroneSegmentBreakCount, p?.DroneSegmentBreakPercent);
            PopulateBreakBound(SoloBreakLevelPicker, SoloBreakModePicker, SoloBreakValueBox,
                p?.DroneSoloBreakLevel, p?.DroneSoloBreakCount, p?.DroneSoloBreakPercent);
            UpdateBreakBoundVisibility();

            // Re-intro (user, 2026-07-10): intermittent only. A stored percent
            // means the percent option; else the stored fixed length (null = none).
            DetailReintroRow.Visibility = cfIntermittent ? Visibility.Visible : Visibility.Collapsed;
            DroneReintroPicker.ItemsSource = ReintroOptions.Select(o => o.Label).ToList();
            DroneReintroPicker.SelectedIndex = p?.DroneReintroPercent != null
                ? ReintroPercentIndex
                : LengthOptionIndex(ReintroOptions, p?.DroneReintroChronons);
            ReintroPercentBox.Text = (p?.DroneReintroPercent ?? 50.0).ToString("0.###");
            UpdateReintroPercentVisibility();

            // End with drone (user, 2026-07-10): intermittent only. Checked = a
            // pattern that would end drone-less instead holds its last drone
            // segment to the end of the cantus firmus.
            DetailEndWithDroneRow.Visibility = cfIntermittent ? Visibility.Visible : Visibility.Collapsed;
            DroneEndWithDroneCheck.IsChecked = cfIntermittent && (p?.DroneEndWithDrone ?? false);
            DroneExtentPicker.ItemsSource = new[] { "Entire length", "First phrase", "Percent of segment" };
            DroneExtentPicker.SelectedIndex = p?.DroneExtent switch
            {
                TextureUnitEntry.DroneExtentFirstPhrase => 1,
                TextureUnitEntry.DroneExtentPercent => 2,
                _ => 0,
            };
            DronePercentBox.Text = (p?.DronePercent ?? 50).ToString();
            UpdateDronePercentVisibility();

            // The drone sounds the mode's FINAL; the picker chooses its octave —
            // index = octaves below the final's own register (0 = at the final,
            // the sustained-tenor placement; 3–4 = organ pedal register).
            DroneOctavePicker.ItemsSource = new[]
            {
                "At the final (in range)",
                "1 octave below (default)",
                "2 octaves below",
                "3 octaves below (pedal)",
                "4 octaves below (deep pedal)",
            };
            DroneOctavePicker.SelectedIndex = Math.Clamp(
                p?.DroneOctave ?? TextureUnitEntry.DefaultDroneOctave,
                TextureUnitEntry.DroneOctaveMin, TextureUnitEntry.DroneOctaveMax);

            // Structural rests + break rests: the C.F.-with-CONTINUOUS-drone
            // dialog only (a kind of continuous drone — rests during the C.F.'s
            // longest structural rests; the values pin how long, user 2026-07-09).
            bool cfDrone = hasDrone && entry.Key == CfDroneTextureKey;
            DetailDroneStructuralRow.Visibility = cfDrone ? Visibility.Visible : Visibility.Collapsed;
            DroneStructuralRestCheck.IsChecked = cfDrone && (p?.DroneRestsAtStructuralBreaks ?? false);

            // DroneIntro: BOTH C.F. drone dialogs, continuous and intermittent
            // (user, 2026-07-10).
            DetailDroneIntroRow.Visibility = cfDrone || cfIntermittent
                ? Visibility.Visible : Visibility.Collapsed;
            DetailDroneBreakRestsRow.Visibility = cfDrone ? Visibility.Visible : Visibility.Collapsed;
            DroneHeadStartPicker.ItemsSource = HeadStartOptions.Select(o => o.Label).ToList();
            DroneHeadStartPicker.SelectedIndex =
                LengthOptionIndex(HeadStartOptions, p?.DroneHeadStartChronons);
            DroneInternalRestPicker.ItemsSource = InternalRestOptions.Select(o => o.Label).ToList();
            DroneInternalRestPicker.SelectedIndex =
                LengthOptionIndex(InternalRestOptions, p?.DroneInternalRestChronons);

            bool wasCollapsed = DetailPanel.Visibility != Visibility.Visible;
            DetailPanel.Visibility = Visibility.Visible;
            // The DropdownBar twirl (180ms), run when the detail rolls open.
            if (wasCollapsed)
            {
                DetailChevronRotate.BeginAnimation(RotateTransform.AngleProperty,
                    new DoubleAnimation(0, 180, TimeSpan.FromMilliseconds(180)));
            }
        }
        finally
        {
            _populatingDetail = false;
        }
    }

    private void CollapseDetail()
    {
        DetailPanel.Visibility = Visibility.Collapsed;
        _detailUnit = null;
        _detailTexture = null;
        TextureTimeline.ClearActivated();
    }

    private void DetailChevron_Click(object sender, MouseButtonEventArgs e) => CollapseDetail();

    /// <summary>Writes the detail control's current state to the active unit's parameters.</summary>
    private void ApplyDetailToActiveUnit()
    {
        if (_populatingDetail || _detailUnit is null || _detailTexture is null)
            return;

        int above, below;
        if (_detailTexture.VariableVoices)
        {
            above = AboveCountPicker.SelectedItem as int? ?? FreeVoiceLimits.DefaultAbove;
            below = BelowCountPicker.SelectedItem as int? ?? FreeVoiceLimits.DefaultBelow;
        }
        else
        {
            (above, below) = FreeVoiceLimits.Clamp(_detailTexture.DefaultAbove, _detailTexture.DefaultBelow);
        }
        var (clampedAbove, clampedBelow) = FreeVoiceLimits.Clamp(above, below);

        string? droneExtent = null;
        int? dronePercent = null;
        int? droneOctave = null;
        if (_detailTexture.HasDrone)
        {
            droneExtent = DroneExtentPicker.SelectedIndex switch
            {
                1 => TextureUnitEntry.DroneExtentFirstPhrase,
                2 => TextureUnitEntry.DroneExtentPercent,
                _ => null,
            };
            if (droneExtent == TextureUnitEntry.DroneExtentPercent
                && int.TryParse(DronePercentBox.Text, out int pct))
                dronePercent = Math.Clamp(pct, 1, 100);

            // Picker index = octaves below the final; the default stores as null.
            int octave = DroneOctavePicker.SelectedIndex;
            if (octave >= TextureUnitEntry.DroneOctaveMin
                && octave != TextureUnitEntry.DefaultDroneOctave)
                droneOctave = octave;
        }

        // Structural rests + break rests: only settable on the C.F.-with-
        // continuous-drone dialog; the DroneIntro on both C.F. drone dialogs
        // (user, 2026-07-10); defaults store as null.
        bool cfDrone = _detailTexture.HasDrone && _detailTexture.Key == CfDroneTextureKey;
        bool cfIntermittent = _detailTexture.HasDrone
            && _detailTexture.Key == CfIntermittentDroneTextureKey;

        bool? droneStructuralRests = null;
        ulong? droneHeadStart = null, droneInternalRest = null;
        if (cfDrone)
        {
            if (DroneStructuralRestCheck.IsChecked == true)
                droneStructuralRests = true;
            droneInternalRest = LengthOptionChronons(
                InternalRestOptions, DroneInternalRestPicker.SelectedIndex);
        }
        if (cfDrone || cfIntermittent)
            droneHeadStart = LengthOptionChronons(
                HeadStartOptions, DroneHeadStartPicker.SelectedIndex);

        // Segment termination + solo length + re-intro: the intermittent
        // dialog only.
        (string? segLevel, int? segCount, int? segPercent) = cfIntermittent
            ? ReadBreakBound(SegmentBreakLevelPicker, SegmentBreakModePicker, SegmentBreakValueBox)
            : (null, null, null);
        (string? soloLevel, int? soloCount, int? soloPercent) = cfIntermittent
            ? ReadBreakBound(SoloBreakLevelPicker, SoloBreakModePicker, SoloBreakValueBox)
            : (null, null, null);
        ulong? reintroChronons = null;
        double? reintroPercent = null;
        bool? endWithDrone = null;
        if (cfIntermittent)
        {
            if (DroneReintroPicker.SelectedIndex == ReintroPercentIndex)
                reintroPercent = double.TryParse(ReintroPercentBox.Text, out double rp)
                    ? Math.Clamp(rp, 0.0, 1000.0)
                    : 50.0;
            else
                reintroChronons = LengthOptionChronons(ReintroOptions, DroneReintroPicker.SelectedIndex);

            // The default (unchecked) stores as null, matching the other flags.
            if (DroneEndWithDroneCheck.IsChecked == true)
                endWithDrone = true;
        }

        Touched = true; // a parameter edit counts, not just timeline add/remove

        // Preserve any per-unit idiom/judge/weights already on the unit.
        _unitParameters.TryGetValue(_detailUnit.Id, out var existing);
        // Variable-voice textures store the picked counts EXPLICITLY (2026-07-27
        // fix): the old collapse-to-null-when-equal-to-the-generic-default (1/0)
        // dropped exactly those picks, and the read side then fell back to the
        // TEXTURE'S natural counts — the user's setting never deployed. A
        // fixed-voice texture still stores null: its counts are the texture's
        // own, not a user pick.
        _unitParameters[_detailUnit.Id] = new UnitParameters(
            existing?.IdiomId, existing?.DissonanceMethodId, existing?.RuleWeightValues,
            _detailTexture.VariableVoices ? clampedAbove : null,
            _detailTexture.VariableVoices ? clampedBelow : null,
            droneExtent, dronePercent, droneOctave, droneStructuralRests,
            droneHeadStart, droneInternalRest,
            segLevel, segCount, segPercent,
            soloLevel, soloCount, soloPercent,
            reintroChronons, reintroPercent, endWithDrone,
            ReadFuxSpeciesSide(above: true), ReadFuxSpeciesSide(above: false));
    }

    private void UpdateDronePercentVisibility()
    {
        bool percent = DroneExtentPicker.SelectedIndex == 2;
        DronePercentBox.Visibility = percent ? Visibility.Visible : Visibility.Collapsed;
        DronePercentLabel.Visibility = percent ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DronePercent_Changed(object sender, TextChangedEventArgs e) => ApplyDetailToActiveUnit();

    // ── Segment-termination / solo-length bounds (the intermittent dialog) ──

    /// <summary>Seeds one break-bound control group (level + mode + value)
    /// from a unit's stored values. A stored percent means percent mode; else
    /// count mode with the stored count (null = 1).</summary>
    private static void PopulateBreakBound(
        ComboBox levelPicker, ComboBox modePicker, TextBox valueBox,
        string? level, int? count, int? percent)
    {
        levelPicker.ItemsSource = BreakLevelOptions.Select(o => o.Label).ToList();
        levelPicker.SelectedIndex = BreakLevelIndex(level);
        modePicker.ItemsSource = BreakBoundModes;
        modePicker.SelectedIndex = percent is null ? 0 : 1;
        valueBox.Text = (percent ?? count ?? TextureUnitEntry.DefaultBreakCount).ToString();
    }

    /// <summary>One break-bound group's stored form: the default level and a
    /// count of 1 store as null; the percent value is kept only in percent
    /// mode — its presence IS the mode flag (the DroneExtent/DronePercent
    /// pattern). An unparseable value falls back to the mode's default rather
    /// than silently flipping the mode.</summary>
    private static (string? Level, int? Count, int? Percent) ReadBreakBound(
        ComboBox levelPicker, ComboBox modePicker, TextBox valueBox)
    {
        string? level = BreakLevelKey(levelPicker.SelectedIndex);
        bool parsed = int.TryParse(valueBox.Text, out int value);

        if (modePicker.SelectedIndex == 1)
            return (level, null, parsed ? Math.Clamp(value, 1, 100) : 50);

        int count = parsed ? Math.Max(1, value) : TextureUnitEntry.DefaultBreakCount;
        return (level, count == TextureUnitEntry.DefaultBreakCount ? null : count, null);
    }

    private void UpdateBreakBoundVisibility()
    {
        SegmentBreakPercentLabel.Visibility = SegmentBreakModePicker.SelectedIndex == 1
            ? Visibility.Visible : Visibility.Collapsed;
        SoloBreakPercentLabel.Visibility = SoloBreakModePicker.SelectedIndex == 1
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BreakBoundPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => ApplyDetailToActiveUnit();

    private void BreakBoundModePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateBreakBoundVisibility();
        ApplyDetailToActiveUnit();
    }

    private void BreakBoundValue_Changed(object sender, TextChangedEventArgs e)
        => ApplyDetailToActiveUnit();

    private void UpdateReintroPercentVisibility()
    {
        bool percent = DroneReintroPicker.SelectedIndex == ReintroPercentIndex;
        ReintroPercentBox.Visibility = percent ? Visibility.Visible : Visibility.Collapsed;
        ReintroPercentLabel.Visibility = percent ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DroneReintroPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateReintroPercentVisibility();
        ApplyDetailToActiveUnit();
    }

    private void ReintroPercent_Changed(object sender, TextChangedEventArgs e)
        => ApplyDetailToActiveUnit();

    private void DroneEndWithDrone_Changed(object sender, RoutedEventArgs e)
        => ApplyDetailToActiveUnit();

    private void ClearTimeline_Click(object sender, RoutedEventArgs e)
    {
        TextureTimeline.Units.Clear();
        _unitParameters.Clear();
        CollapseDetail();
    }

    /// <summary>One unit's engine-side entry: texture key + weight + its stored parameters.</summary>
    private TextureUnitEntry ToEntry(TimelineUnit unit, OrganumTextureCatalog.Entry entry)
    {
        _unitParameters.TryGetValue(unit.Id, out var p);
        return new TextureUnitEntry(
            entry.Key, unit.Weight, p?.IdiomId, p?.DissonanceMethodId, p?.RuleWeightValues,
            p?.FreeVoicesAbove, p?.FreeVoicesBelow,
            p?.DroneExtent, p?.DronePercent, p?.DroneOctave,
            p?.DroneRestsAtStructuralBreaks,
            p?.DroneHeadStartChronons, p?.DroneInternalRestChronons,
            p?.DroneSegmentBreakLevel, p?.DroneSegmentBreakCount, p?.DroneSegmentBreakPercent,
            p?.DroneSoloBreakLevel, p?.DroneSoloBreakCount, p?.DroneSoloBreakPercent,
            p?.DroneReintroChronons, p?.DroneReintroPercent, p?.DroneEndWithDrone,
            p?.FuxSpeciesAbove, p?.FuxSpeciesBelow);
    }

    // ── Free-voice count pickers (shared ISS-089 budget of four) ──

    private bool _syncingCounts;

    private static void SetCountRange(ComboBox picker, int allowed, int selected)
    {
        int max = Math.Clamp(allowed, 0, FreeVoiceLimits.AbsoluteMax);
        picker.ItemsSource = Enumerable.Range(0, max + 1).ToList();
        picker.SelectedItem = Math.Clamp(selected, 0, max);
    }

    // ── Fux species per free voice (RULINGS C10-11/13) ──

    /// <summary>The five classical species a voice can be asked to write. The
    /// 3:1 triple division exists in the machinery but is not offered — it is
    /// not one of the five canonical species, and offering it is the user's
    /// call, not a default.</summary>
    private static readonly (string Display, SpeciesLevel Species)[] SpeciesEntries =
    {
        ("First species (1:1)", SpeciesLevel.OneToOne),
        ("Second species (2:1)", SpeciesLevel.TwoToOne),
        ("Third species (4:1)", SpeciesLevel.FourToOne),
        ("Fourth species (syncopated)", SpeciesLevel.Syncopated),
        ("Fifth species (florid)", SpeciesLevel.Florid),
    };

    /// <summary>One built species row: which voice it serves, its combo, and
    /// whether its value must persist — a pick the user made now (Touched) or
    /// one already stored on the unit (Persisted). A row that is neither
    /// stores null, so the voice keeps following the style's assignment.</summary>
    private sealed class FuxSpeciesRow
    {
        public bool Above;
        public int Stack;
        public ComboBox Combo = null!;
        public TextBlock Label = null!;
        public TextBlock NotApplicable = null!;
        public bool Touched;
        public bool Persisted;
    }

    private readonly List<FuxSpeciesRow> _fuxSpeciesRows = new();

    // Pushed in by the studio window: the style's assigned species (each
    // picker's starting value, C10-11) and whether the realization manner is
    // Fux — the rows are live only under it (gray otherwise, never hidden).
    private SpeciesLevel _fuxSpeciesDefault = SpeciesLevel.OneToOne;
    private bool _realizationMannerIsFux;

    /// <summary>The studio window sets the style's assigned species whenever
    /// the style changes; open-detail rows that carry no pick follow it.</summary>
    public void SetFuxSpeciesDefault(SpeciesLevel assigned)
    {
        if (_fuxSpeciesDefault == assigned) return;
        _fuxSpeciesDefault = assigned;
        foreach (var row in _fuxSpeciesRows)
        {
            if (row.Touched || row.Persisted) continue;
            _populatingDetail = true;
            try { row.Combo.SelectedIndex = SpeciesIndex(assigned); }
            finally { _populatingDetail = false; }
        }
    }

    /// <summary>The studio window forwards the refinement drawer's manner: the
    /// species rows bite only under Fux (pedagogical), so under the other
    /// manner they gray — the slider pattern, gray never hidden.</summary>
    public void SetRealizationMannerIsFux(bool isFux)
    {
        _realizationMannerIsFux = isFux;
        foreach (var row in _fuxSpeciesRows) ApplyRowEnabledState(row);
    }

    private void ApplyRowEnabledState(FuxSpeciesRow row)
    {
        // Under Style approximation the pick is not in effect, and showing a
        // species the audit ignores read as available (his order 2026-08-01,
        // C10-13 amendment): the combo yields its place to an explicit N/A.
        // Hidden, not Collapsed — the line keeps its width, nothing moves;
        // the stored pick stays intact and returns with the Fux manner.
        row.Combo.IsEnabled = _realizationMannerIsFux;
        row.Combo.Visibility = _realizationMannerIsFux ? Visibility.Visible : Visibility.Hidden;
        row.NotApplicable.Visibility = _realizationMannerIsFux ? Visibility.Collapsed : Visibility.Visible;
        row.Label.Foreground = _realizationMannerIsFux ? DetailLabelBrush : DetailDisabledBrush;
    }

    private static readonly SolidColorBrush DetailLabelBrush =
        new(Color.FromRgb(0xB0, 0xB0, 0xB0));
    private static readonly SolidColorBrush DetailDisabledBrush =
        new(Color.FromRgb(0x70, 0x70, 0x70));

    private static int SpeciesIndex(SpeciesLevel species)
    {
        for (int i = 0; i < SpeciesEntries.Length; i++)
            if (SpeciesEntries[i].Species == species) return i;
        return 0;
    }

    /// <summary>Builds one species row per COMPOSED voice of the open unit —
    /// above stacks first, then below, skipping a drone's stack (the drone is
    /// placed, not composed; it has no species). Counts follow the pickers for
    /// variable-voice textures and the texture's nature otherwise.</summary>
    private void RebuildFuxSpeciesRows(
        OrganumTextureCatalog.Entry entry, UnitParameters? p)
    {
        _fuxSpeciesRows.Clear();
        DetailFuxSpeciesRows.Children.Clear();

        int above, below;
        if (entry.VariableVoices)
        {
            above = AboveCountPicker.SelectedItem as int? ?? FreeVoiceLimits.DefaultAbove;
            below = BelowCountPicker.SelectedItem as int? ?? FreeVoiceLimits.DefaultBelow;
        }
        else
        {
            (above, below) = FreeVoiceLimits.Clamp(entry.DefaultAbove, entry.DefaultBelow);
        }
        int firstBelow = entry.HasDrone ? 2 : 1;

        for (int i = 1; i <= above; i++)
            AddFuxSpeciesRow(above: true, stack: i, stored: PickAt(p?.FuxSpeciesAbove, i));
        for (int j = firstBelow; j <= below; j++)
            AddFuxSpeciesRow(above: false, stack: j, stored: PickAt(p?.FuxSpeciesBelow, j));

        // An empty host would still hold its margin as a blank lane — collapse it.
        DetailFuxSpeciesRows.Visibility = _fuxSpeciesRows.Count > 0
            ? Visibility.Visible : Visibility.Collapsed;

        static string? PickAt(IReadOnlyList<string?>? list, int stack)
            => list is not null && stack - 1 < list.Count ? list[stack - 1] : null;
    }

    private void AddFuxSpeciesRow(bool above, int stack, string? stored)
    {
        var row = new FuxSpeciesRow { Above = above, Stack = stack, Persisted = stored is not null };

        row.Label = new TextBlock
        {
            Text = $"Voice {stack} {(above ? "above" : "below")}:",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        row.Combo = new DropList
        {
            Width = 210,
            Height = 22,
            VerticalAlignment = VerticalAlignment.Center,
            ItemsSource = SpeciesEntries.Select(e => e.Display).ToList(),
        };
        var species = stored is not null
            && Enum.TryParse<SpeciesLevel>(stored, out var parsed) ? parsed : _fuxSpeciesDefault;
        row.Combo.SelectedIndex = SpeciesIndex(species);
        row.Combo.SelectionChanged += (_, _) =>
        {
            if (_populatingDetail) return;
            row.Touched = true;
            ApplyDetailToActiveUnit();
        };
        row.NotApplicable = new TextBlock
        {
            Text = "N/A",
            Foreground = DetailDisabledBrush,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(5, 0, 0, 0),
            Visibility = Visibility.Collapsed,
        };
        HelpPageCardWords.GiveCard(row.NotApplicable, "Not applicable", OrganumTextureCatalog.CardPage, "SpeciesNotApplicable");
        var comboHost = new Grid();
        comboHost.Children.Add(row.Combo);
        comboHost.Children.Add(row.NotApplicable);
        ApplyRowEnabledState(row);

        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        line.Children.Add(row.Label);
        line.Children.Add(comboHost);
        DetailFuxSpeciesRows.Children.Add(line);
        _fuxSpeciesRows.Add(row);
    }

    /// <summary>One side's rows read back into the stored form: a touched or
    /// already-persisted row writes its shown species; every other position is
    /// null — that voice keeps following the style's assignment. An all-null
    /// side stores no list at all.</summary>
    private IReadOnlyList<string?>? ReadFuxSpeciesSide(bool above)
    {
        var side = _fuxSpeciesRows.Where(r => r.Above == above).ToList();
        if (side.Count == 0) return null;

        int maxStack = side.Max(r => r.Stack);
        var list = new string?[maxStack];
        foreach (var row in side)
        {
            if (!row.Touched && !row.Persisted) continue;
            list[row.Stack - 1] = SpeciesEntries[Math.Max(0, row.Combo.SelectedIndex)].Species.ToString();
        }
        return list.All(s => s is null) ? null : list;
    }

    private void AboveCountPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_populatingDetail || _syncingCounts) return;
        _syncingCounts = true;
        try
        {
            int above = AboveCountPicker.SelectedItem as int? ?? FreeVoiceLimits.DefaultAbove;
            int below = BelowCountPicker.SelectedItem as int? ?? FreeVoiceLimits.DefaultBelow;
            SetCountRange(BelowCountPicker, allowed: FreeVoiceLimits.TotalFreeMax - above, selected: below);
        }
        finally { _syncingCounts = false; }
        RebuildFuxSpeciesRowsForOpenUnit(); // the voice list changed with the count
        ApplyDetailToActiveUnit();
    }

    private void BelowCountPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_populatingDetail || _syncingCounts) return;
        _syncingCounts = true;
        try
        {
            int above = AboveCountPicker.SelectedItem as int? ?? FreeVoiceLimits.DefaultAbove;
            int below = BelowCountPicker.SelectedItem as int? ?? FreeVoiceLimits.DefaultBelow;
            SetCountRange(AboveCountPicker, allowed: FreeVoiceLimits.TotalFreeMax - below, selected: above);
        }
        finally { _syncingCounts = false; }
        RebuildFuxSpeciesRowsForOpenUnit(); // the voice list changed with the count
        ApplyDetailToActiveUnit();
    }

    /// <summary>Rebuilds the species rows for the open unit outside
    /// PopulateDetail — the combos' programmatic seeding must not read as
    /// user touches.</summary>
    private void RebuildFuxSpeciesRowsForOpenUnit()
    {
        if (_detailUnit is null || _detailTexture is null) return;
        _unitParameters.TryGetValue(_detailUnit.Id, out var p);
        _populatingDetail = true;
        try { RebuildFuxSpeciesRows(_detailTexture, p); }
        finally { _populatingDetail = false; }
    }

    private void DroneExtentPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateDronePercentVisibility();
        ApplyDetailToActiveUnit();
    }

    private void DroneOctavePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => ApplyDetailToActiveUnit();

    private void DroneStructuralRest_Changed(object sender, RoutedEventArgs e)
        => ApplyDetailToActiveUnit();

    private void DroneLengthPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => ApplyDetailToActiveUnit();

    /// <summary>
    /// The timeline's current configuration as engine-side texture entries
    /// (catalog key + relative weight), in temporal order — the form the agent
    /// definition stores. Units without a catalog payload are skipped.
    /// </summary>
    public IReadOnlyList<TextureUnitEntry> GetTextureSection()
    {
        var section = new List<TextureUnitEntry>();
        foreach (var unit in TextureTimeline.Units)
        {
            if (unit.Payload is OrganumTextureCatalog.Entry entry)
                section.Add(ToEntry(unit, entry));
        }
        return section;
    }

    /// <summary>
    /// Replaces the timeline's configuration with a saved texture section.
    /// Entries whose catalog key is unknown are skipped (a library written by a
    /// newer build stays loadable).
    /// </summary>
    public void LoadTextureSection(IReadOnlyList<TextureUnitEntry> section)
    {
        TextureTimeline.Units.Clear();
        _unitParameters.Clear();
        foreach (var stored in section)
        {
            var entry = OrganumTextureCatalog.Entries.FirstOrDefault(e => e.Key == stored.TextureKey);
            if (entry is null) continue;

            var unit = new TimelineUnit
            {
                Label = entry.DisplayName,
                Image = OrganumTextureCatalog.LoadImage(entry),
                Payload = entry,
                HelpParts = () => CardOnTheTimeline(entry),
                Weight = stored.Weight,
            };
            TextureTimeline.Units.Add(unit);

            if (stored.IdiomId != null || stored.DissonanceMethodId != null
                || stored.RuleWeightValues != null
                || stored.FreeVoicesAbove != null || stored.FreeVoicesBelow != null
                || stored.DroneExtent != null || stored.DronePercent != null
                || stored.DroneOctave != null || stored.DroneRestsAtStructuralBreaks != null
                || stored.DroneHeadStartChronons != null || stored.DroneInternalRestChronons != null
                || stored.DroneSegmentBreakLevel != null || stored.DroneSegmentBreakCount != null
                || stored.DroneSegmentBreakPercent != null
                || stored.DroneSoloBreakLevel != null || stored.DroneSoloBreakCount != null
                || stored.DroneSoloBreakPercent != null
                || stored.DroneReintroChronons != null || stored.DroneReintroPercent != null
                || stored.DroneEndWithDrone != null
                || stored.FuxSpeciesAbove != null || stored.FuxSpeciesBelow != null)
            {
                _unitParameters[unit.Id] = new UnitParameters(
                    stored.IdiomId, stored.DissonanceMethodId, stored.RuleWeightValues,
                    stored.FreeVoicesAbove, stored.FreeVoicesBelow,
                    stored.DroneExtent, stored.DronePercent, stored.DroneOctave,
                    stored.DroneRestsAtStructuralBreaks,
                    stored.DroneHeadStartChronons, stored.DroneInternalRestChronons,
                    stored.DroneSegmentBreakLevel, stored.DroneSegmentBreakCount,
                    stored.DroneSegmentBreakPercent,
                    stored.DroneSoloBreakLevel, stored.DroneSoloBreakCount,
                    stored.DroneSoloBreakPercent,
                    stored.DroneReintroChronons, stored.DroneReintroPercent,
                    stored.DroneEndWithDrone,
                    stored.FuxSpeciesAbove, stored.FuxSpeciesBelow);
            }
        }

        // A load mirrors the stored agent — it is not a user edit.
        Touched = false;
    }

    /// <summary>The card of a texture that stands on the timeline: its words, then what holds for
    /// every texture there, that the deployment reads the first unit alone
    /// (CounterpointPieceAbstraction.FreeVoiceCountsOf).</summary>
    private static IReadOnlyList<HelpCardPart> CardOnTheTimeline(OrganumTextureCatalog.Entry entry) => new[]
    {
        OrganumTextureCatalog.CardWords(entry),
        HelpPageCardWords.Part(OrganumTextureCatalog.CardPage, "OnTheTimeline"),
    };

    private void BuildPalette()
    {
        foreach (var entry in OrganumTextureCatalog.Entries)
        {
            var prototype = new TimelineUnit
            {
                Label = entry.DisplayName,
                Image = OrganumTextureCatalog.LoadImage(entry),
                Payload = entry,
                HelpParts = () => CardOnTheTimeline(entry),
            };

            var panel = new StackPanel { Orientation = Orientation.Vertical };
            if (prototype.Image != null)
            {
                var thumbnail = new Image
                {
                    Source = prototype.Image,
                    Stretch = Stretch.Uniform,
                    Height = 20,
                    Margin = new Thickness(1, 1.75, 1, 1),
                    IsHitTestVisible = false,
                };
                RenderOptions.SetBitmapScalingMode(thumbnail, BitmapScalingMode.HighQuality);
                panel.Children.Add(thumbnail);
            }

            var item = new Border
            {
                BorderBrush = NormalBrush,
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Colors.Black),
                Margin = new Thickness(2),
                Padding = new Thickness(1),
                // Fixed footprint so the button size no longer depends on whether a text
                // label is present — restores the size the buttons had before the label
                // was removed.
                Width = 104,
                Height = 35,
                Child = panel,
                DataContext = prototype,
                // DialogLiteWindow starts a window DragMove on any press that is not
                // on a recognized interactive element; this Tag is its opt-out.
                Tag = "Interactive",
                Cursor = Cursors.Hand,
            };
            HelpCard.SetTitle(item, entry.DisplayName);
            HelpCard.SetParts(item, () => new[] { OrganumTextureCatalog.CardWords(entry) });
            item.MouseEnter += (s, _) => ((Border)s).BorderBrush = HoverBrush;
            item.MouseLeave += (s, _) => ((Border)s).BorderBrush = NormalBrush;
            item.MouseLeftButtonDown += PaletteItem_MouseDown;
            item.MouseMove += PaletteItem_MouseMove;
            item.MouseLeftButtonUp += PaletteItem_MouseUp;

            PaletteGrid.Children.Add(item);
        }
    }

    private void PaletteItem_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element) return;
        _paletteDragStart = e.GetPosition(element);
        _paletteIsDragging = false;
        _paletteCapturedElement = element;
        element.CaptureMouse();
        e.Handled = true;
    }

    private void PaletteItem_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _paletteIsDragging) return;
        if (sender is not FrameworkElement element || element != _paletteCapturedElement) return;

        var delta = e.GetPosition(element) - _paletteDragStart;
        if (Math.Abs(delta.X) <= PaletteDragThreshold && Math.Abs(delta.Y) <= PaletteDragThreshold) return;

        _paletteIsDragging = true;
        element.ReleaseMouseCapture();
        _paletteCapturedElement = null;

        if (element.DataContext is TimelineUnit prototype)
        {
            var data = new DataObject();
            data.SetData(UniversalTimelineControl.DragDataFormat, prototype);
            DragDrop.DoDragDrop(element, data, DragDropEffects.Copy);
        }
        _paletteIsDragging = false;
    }

    private void PaletteItem_MouseUp(object sender, MouseButtonEventArgs e)
    {
        bool wasDragging = _paletteIsDragging;
        bool wasOurCapture = sender is FrameworkElement el && el == _paletteCapturedElement;

        if (wasOurCapture)
            ((FrameworkElement)sender).ReleaseMouseCapture();
        _paletteCapturedElement = null;
        _paletteIsDragging = false;

        // A plain click (no drag) appends the texture at the end of the timeline.
        if (!wasDragging && wasOurCapture && sender is FrameworkElement { DataContext: TimelineUnit prototype })
        {
            var unit = prototype.Clone();
            var weights = new double[TextureTimeline.Units.Count];
            for (int i = 0; i < TextureTimeline.Units.Count; i++)
                weights[i] = TextureTimeline.Units[i].Weight;
            unit.Weight = TimelineRedistribution.DefaultInsertWeight(weights);
            TextureTimeline.Units.Add(unit);
        }
    }
}
