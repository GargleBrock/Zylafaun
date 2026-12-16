using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Controls;

/// <summary>
/// Editor for the ISS-073 graded rest lengths — the four-level breathing hierarchy
/// (Chant Unit / Phrase Final Cadence / Phrase Medial Cadence / Phrase Subordinate).
/// Hosted in the Chant Suite Properties dialog's "Rest Lengths" drop bar (suite mode)
/// and in <see cref="Dialogs.RestLengthDialog"/> (unit-override mode).
/// Two modes:
/// <list type="bullet">
///   <item><b>Suite</b> (<see cref="InitializeForSuite"/>): edits the concrete
///   <see cref="ChantSuiteNode.RestLengths"/> directly.</item>
///   <item><b>Unit</b> (<see cref="InitializeForUnit"/>): each row has an "override"
///   checkbox; checked levels become a sparse <see cref="RestLengthOverrides"/> bag,
///   unchecked levels show the inherited suite value.</item>
/// </list>
/// Nothing is written until the host calls <see cref="ApplyToNode"/>.
/// </summary>
public partial class RestLengthEditorControl : UserControl
{
    /// <summary>One entry of a rest-length drop list: the note glyph shown, its length,
    /// and its name (the entry's tooltip).</summary>
    public sealed record RestChoice(string Glyph, ulong Chronons, string Name);

    // The selectable note values (chronons), all eighth-grid multiples so emission never
    // slices a rest off the eighth grid.
    private static readonly RestChoice[] RestOptions =
    {
        new("\U0001D15D",            ChrononTime.CHRONONS_PER_WHOLE_NOTE, "Whole"),
        new("\U0001D15E.",           ChrononTime.CHRONONS_PER_HALF_NOTE + ChrononTime.CHRONONS_PER_QUARTER_NOTE, "Dotted half"),
        new("\U0001D15E",            ChrononTime.CHRONONS_PER_HALF_NOTE, "Half"),
        new("♩.",               ChrononTime.CHRONONS_PER_QUARTER_NOTE + ChrononTime.CHRONONS_PER_EIGHTH_NOTE, "Dotted quarter"),
        new("♩",                ChrononTime.CHRONONS_PER_QUARTER_NOTE, "Quarter"),
        new("♪",                ChrononTime.CHRONONS_PER_EIGHTH_NOTE, "Eighth"),
    };

    // D468: the Phrase Subordinate row sets the breath mark's length, taken out of the note it
    // follows — shorter values than the rests, a sixteenth at start.
    private static readonly RestChoice[] BreathOptions =
    {
        new("♩",                ChrononTime.CHRONONS_PER_QUARTER_NOTE, "Quarter"),
        new("♪",                ChrononTime.CHRONONS_PER_EIGHTH_NOTE, "Eighth"),
        new("\U0001D161",            ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE, "Sixteenth"),
    };

    private ChantSuiteNode? _suite;
    private ChantUnitNode? _unit;
    private bool _unitMode;

    private (CheckBox Over, DropList Combo, RestLevel Level)[] _rows = Array.Empty<(CheckBox, DropList, RestLevel)>();

    public RestLengthEditorControl()
    {
        InitializeComponent();
        WireRows();
    }

    /// <summary>Suite mode: edit the concrete suite-default rest lengths.</summary>
    public void InitializeForSuite(ChantSuiteNode suite)
    {
        _suite = suite ?? throw new ArgumentNullException(nameof(suite));
        _unit = null;
        _unitMode = false;

        // Suite mode has no per-level inheritance — hide the override checkboxes.
        foreach (var (over, combo, level) in _rows)
        {
            over.Visibility = Visibility.Collapsed;
            combo.IsEnabled = true;
            SelectChronons(combo, suite.RestLengths[level]);
        }
    }

    /// <summary>Unit mode: edit this unit's sparse override of the suite defaults.</summary>
    public void InitializeForUnit(ChantUnitNode unit, ChantSuiteNode suite)
    {
        _unit = unit ?? throw new ArgumentNullException(nameof(unit));
        _suite = suite ?? throw new ArgumentNullException(nameof(suite));
        _unitMode = true;

        var inherited = suite.RestLengths;
        var ov = unit.RestLengthOverrides;
        foreach (var (over, combo, level) in _rows)
        {
            over.Visibility = Visibility.Visible;
            ulong? overridden = ov?[level];
            bool isOverridden = overridden.HasValue;
            over.IsChecked = isOverridden;
            SelectChronons(combo, overridden ?? inherited[level]);
            combo.IsEnabled = isOverridden; // inherited rows are read-only until overridden
        }
    }

    private void WireRows()
    {
        foreach (var combo in new[] { ChantUnitCombo, FinalCombo, MedialCombo })
            combo.ItemsSource = RestOptions;
        SubordinateCombo.ItemsSource = BreathOptions;

        _rows = new[]
        {
            (ChantUnitOverride, ChantUnitCombo, RestLevel.ChantUnit),
            (FinalOverride, FinalCombo, RestLevel.PhraseFinalCadence),
            (MedialOverride, MedialCombo, RestLevel.PhraseMedialCadence),
            (SubordinateOverride, SubordinateCombo, RestLevel.PhraseSubordinate),
        };
    }

    /// <summary>The value an unknown length or an empty box reads as: a sixteenth for the
    /// breath mark's row, a quarter for the rests.</summary>
    private static ulong FallbackFor(DropList combo) => ReferenceEquals(combo.ItemsSource, BreathOptions)
        ? ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE
        : ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static void SelectChronons(DropList combo, ulong chronons)
    {
        // Unknown value (e.g. an authored custom duration): the row's fallback entry.
        var options = (RestChoice[])combo.ItemsSource;
        combo.SelectedItem = options.FirstOrDefault(o => o.Chronons == chronons)
            ?? options.First(o => o.Chronons == FallbackFor(combo));
    }

    private static ulong ReadChronons(DropList combo) =>
        combo.SelectedItem is RestChoice choice ? choice.Chronons : FallbackFor(combo);

    private void OverrideCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_rows.Length == 0) return; // pre-WireRows InitializeComponent firing
        foreach (var (over, combo, _) in _rows)
        {
            if (ReferenceEquals(sender, over))
                combo.IsEnabled = over.IsChecked == true;
        }
    }

    /// <summary>Writes the edited values to the node given at initialization.</summary>
    public void ApplyToNode()
    {
        if (_unitMode)
        {
            ulong? Lvl(CheckBox over, DropList combo) => over.IsChecked == true ? ReadChronons(combo) : (ulong?)null;
            var bag = new RestLengthOverrides
            {
                ChantUnit = Lvl(ChantUnitOverride, ChantUnitCombo),
                PhraseFinalCadence = Lvl(FinalOverride, FinalCombo),
                PhraseMedialCadence = Lvl(MedialOverride, MedialCombo),
                PhraseSubordinate = Lvl(SubordinateOverride, SubordinateCombo),
            };
            _unit!.RestLengthOverrides = bag.IsEmpty ? null : bag;
        }
        else if (_suite != null)
        {
            _suite.RestLengths = new RestLengthControls(
                ChantUnit: ReadChronons(ChantUnitCombo),
                PhraseFinalCadence: ReadChronons(FinalCombo),
                PhraseMedialCadence: ReadChronons(MedialCombo),
                PhraseSubordinate: ReadChronons(SubordinateCombo));

            // Remember the user's choice at the system level so a new or reset chant
            // suite starts from these rest lengths. Only the concrete suite-level set is
            // a "setting"; per-unit overrides (the _unitMode branch) are local to a unit.
            ChantRestLengthDefaults.Save(_suite.RestLengths);
        }
    }
}
