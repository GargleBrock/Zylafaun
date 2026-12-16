using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls;

/// <summary>
/// The "Profile" tab of the Mode &amp; Mode Framework pane (D294 hundredth amendment,
/// 2026-11-27): the word profile's switches that act on the whole suite, beside the Walker
/// tab. Edits the suite's <see cref="ChantSuiteNode.WordMorphology"/>, which is captured into
/// the recipe on Save Asset. Three switches off at start: each antiphon's range from a real
/// antiphon, (enabled only while the first is on) its highest note as often as in that
/// antiphon, and (D462 third and fourth amendments) every word made with its syllables; one
/// slider (D462 fifth amendment), at 0 at start: how often a closing word takes its closing figure
/// from the user's cells; and one switch on at start (D574): an F and a B a tritone apart as seldom
/// as in the antiphons.
/// </summary>
public sealed class ProfileSettingsEditorControl : UserControl
{
    public const string RangeTitle = "Range from a real antiphon";
    public const string TopTitle = "Highest note as often as in that antiphon";
    public const string SyllablesTitle = "Syllables with the melody";

    public const string RangeHelp =
        "When ticked, each antiphon the Profile makes takes its lowest and highest notes from a real antiphon of its mode.\n\n" +
        "Before the antiphon is made, one antiphon is chosen from the Cantus Database's antiphons of the same mode that have about as many words as this antiphon's plan: within a tenth of its number of words, the band widened a word at a time until twenty antiphons are in it. " +
        "The antiphon is then made with the register tables counted in the antiphons of that lowest and highest note: how far a word goes below and above its first note, the move into each word, each move inside a word, and each word's first and last notes. " +
        "When the made antiphon does not sound exactly that lowest note and that highest note (the lowest never above the final, the highest never below the reciting tone), it is made again with new notes, keeping its phrases and words, up to 16 times; when none sounds them, the last making is kept.\n\n" +
        "Measured on 720 antiphons a mode (2,160 in modes 1, 2, 3 and 8): each note's share of the antiphon comes closer to the real antiphons' than without this switch in all eight modes, in mode 1 only a little; an antiphon is made 2 to 4 times on average, and 93 to 100 in 100 sound the chosen notes. " +
        "Faults left: the highest note is sounded too often in modes 1, 3, 5 and 7, 20 to 42% more often than in the real antiphons; the lowest note too, most in modes 3 and 7 (3.9 times an antiphon against 2.4, and 4.6 against 3.2).\n\n" +
        "A word or phrase given a seed of its own keeps its notes in every making. The Walker does not read this switch. Saved in the melody's recipe. Unticked: the antiphons are made as before.";

    public const string TopHelp =
        "Enabled only while \"Range from a real antiphon\" is ticked, and acts only then.\n\n" +
        "When ticked, the antiphon also sounds its highest note exactly as many times as the real antiphon its range was taken from: a word that would sound that note more often is not kept and is made again, and the antiphon is made again until the count is exact (up to 16 makings in all; when none is exact, the last is kept).\n\n" +
        "Measured on 720 antiphons a mode: the highest note's soundings come within 17% below and 4% above the real antiphons' (with the range alone, 11% below to 42% above); each note's share of the antiphon is still closer to the real antiphons' than without the range in six modes of eight (not modes 3 and 5), though less close than with the range alone; an antiphon is made 5 to 7.6 times on average, and 9 to 25 in 100 miss the exact count after 16 makings.\n\n" +
        "Saved in the melody's recipe. Unticked: as with the range alone.";

    public const string SyllablesHelp =
        "When on, every word of the piece is made with syllables and an accented syllable, as the real antiphons' words have them.\n\n" +
        "With Breathing places on (the rhythm page), a long word can then hold a note at a syllable's end.\n\n" +
        "Acts at the next Generate. Saved in the melody's recipe.";

    public const string CellsTitle = "Closing figures from user cells";

    public const string CellsHelp =
        "How often a closing word ends with one of the user's cells of its mode (Cells tab) instead of a closing figure of the real chants: 0 never, 100 always.\n\n" +
        "Acts at the next Generate. Saved in the melody's recipe.";

    public const string FAndBTitle = "F and B as in the antiphons";

    public const string FAndBHelp =
        "In modes 3, 4, 7 and 8, an F and a B a tritone apart with one note between them (F A B, B G F) are kept rare, as in the real antiphons.\n\n" +
        "Acts at the next Generate. Saved in the melody's recipe.";

    private static readonly Brush HeaderBrush = new SolidColorBrush(Color.FromRgb(0x5E, 0xFC, 0xFF));

    private readonly CheckBox _range;
    private readonly CheckBox _top;
    private readonly System.Windows.Controls.Primitives.ToggleButton _syllables;
    private readonly ZySlider _cells;
    private readonly CheckBox _fAndB;
    private readonly TextBlock _cellsReadout;
    private ChantSuiteNode? _target;
    private bool _refreshing;

    public ProfileSettingsEditorControl()
    {
        var stack = new StackPanel { Margin = new Thickness(10, 6, 10, 10) };
        stack.Children.Add(new TextBlock
        {
            Text = "Each antiphon's range",
            Foreground = HeaderBrush,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 10, 0, 4),
        });

        _range = Box(RangeTitle, RangeHelp);
        stack.Children.Add(_range);

        _top = Box(TopTitle, TopHelp);
        _top.Margin = new Thickness(18, 8, 0, 0);
        stack.Children.Add(_top);

        // D462 third and fourth amendments: the words made with their syllables.
        stack.Children.Add(new TextBlock
        {
            Text = "Each word's syllables",
            Foreground = HeaderBrush,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 14, 0, 4),
        });
        _syllables = new System.Windows.Controls.Primitives.ToggleButton
        {
            Content = SyllablesTitle,
            FontSize = 11,
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 4, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        if (TryFindResource("OnOffTextToggle") is Style onOff) _syllables.Style = onOff;
        HelpCard.SetTitle(_syllables, SyllablesTitle);
        HelpCard.SetText(_syllables, SyllablesHelp);
        ElementExplanation.SetLabel(_syllables, SyllablesTitle);
        ElementExplanation.SetText(_syllables, SyllablesHelp);
        stack.Children.Add(_syllables);

        // D462 fifth amendment: the slider D294's ninety-third amendment ruled (the chance that
        // a closing word takes its closing figure from the user's cells) gets its control, the
        // suite's setting for every word kind (WordMorphologySettings.AllKinds.UserCellProbability).
        stack.Children.Add(new TextBlock
        {
            Text = "Closing words",
            Foreground = HeaderBrush,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 14, 0, 4),
        });
        var cellsRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        var cellsLabel = new TextBlock
        {
            Text = CellsTitle + ":",
            Foreground = Brushes.White,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        _cells = new ZySlider
        {
            Minimum = 0,
            Maximum = 100,
            TickFrequency = 5,
            IsSnapToTickEnabled = true,
            Width = 200,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        _cellsReadout = new TextBlock
        {
            Text = "0%",
            Foreground = Brushes.White,
            FontSize = 11,
            Width = 40,
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (FrameworkElement part in new FrameworkElement[] { cellsLabel, _cells })
        {
            HelpCard.SetTitle(part, CellsTitle);
            HelpCard.SetText(part, CellsHelp);
        }
        ElementExplanation.SetLabel(cellsRow, CellsTitle);
        ElementExplanation.SetText(cellsRow, CellsHelp);
        cellsRow.Children.Add(cellsLabel);
        cellsRow.Children.Add(_cells);
        cellsRow.Children.Add(_cellsReadout);
        stack.Children.Add(cellsRow);
        _cells.ValueChanged += (_, e) =>
        {
            _cellsReadout.Text = $"{(int)Math.Round(e.NewValue)}%";
            Write();
        };

        // D574: the weights of the F-and-B figures, on at start.
        stack.Children.Add(new TextBlock
        {
            Text = "The notes F and B",
            Foreground = HeaderBrush,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 14, 0, 4),
        });
        _fAndB = Box(FAndBTitle, FAndBHelp);
        stack.Children.Add(_fAndB);

        _range.Checked += (_, _) => Write();
        _range.Unchecked += (_, _) => Write();
        _top.Checked += (_, _) => Write();
        _top.Unchecked += (_, _) => Write();
        _syllables.Checked += (_, _) => Write();
        _syllables.Unchecked += (_, _) => Write();
        _fAndB.Checked += (_, _) => Write();
        _fAndB.Unchecked += (_, _) => Write();

        // D554: the house dark scroll bars.
        if (TryFindResource("DarkHalfWidthScrollBar") is Style darkScrollBar)
            Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] =
                new Style(typeof(System.Windows.Controls.Primitives.ScrollBar), darkScrollBar);
        Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 420 };
        Loaded += (_, _) => RefreshFromTarget();
        RefreshFromTarget();
    }

    private static CheckBox Box(string title, string help)
    {
        var box = new CheckBox
        {
            Content = title,
            Foreground = Brushes.White,
            FontSize = 11,
            Margin = new Thickness(0, 4, 0, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        HelpCard.SetTitle(box, title);
        HelpCard.SetText(box, help);
        ElementExplanation.SetLabel(box, title);
        ElementExplanation.SetText(box, help);
        return box;
    }

    /// <summary>The suite root whose Profile settings this tab edits; null leaves the tab inert.</summary>
    public ChantSuiteNode? Target
    {
        get => _target;
        set
        {
            if (_target is not null) _target.PropertyChanged -= OnTargetPropertyChanged;
            _target = value;
            if (_target is not null) _target.PropertyChanged += OnTargetPropertyChanged;
            RefreshFromTarget();
        }
    }

    /// <summary>The range box (tests).</summary>
    public CheckBox RangeBox => _range;

    /// <summary>The highest-note box (tests).</summary>
    public CheckBox TopBox => _top;

    /// <summary>The syllables switch (tests).</summary>
    public System.Windows.Controls.Primitives.ToggleButton SyllablesSwitch => _syllables;

    /// <summary>The user-cells slider, 0 to 100 (tests).</summary>
    public ZySlider CellsSlider => _cells;

    /// <summary>The F-and-B box (tests).</summary>
    public CheckBox FAndBBox => _fAndB;

    private void OnTargetPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChantSuiteNode.WordMorphology)) RefreshFromTarget();
    }

    private void RefreshFromTarget()
    {
        _refreshing = true;
        try
        {
            var s = _target?.WordMorphology;
            bool range = s?.RangeFromARealAntiphon == true;
            _range.IsChecked = range;
            _top.IsChecked = s?.HighestNoteAsOftenAsThatAntiphon == true;
            _range.IsEnabled = _target is not null;
            _top.IsEnabled = _target is not null && range;
            _syllables.IsChecked = s?.SyllablesWithTheMelody == true;
            _syllables.IsEnabled = _target is not null;
            double cells = Math.Round(Math.Clamp(s?.AllKinds?.UserCellProbability ?? 0.0, 0.0, 1.0) * 100);
            _cells.Value = cells;
            _cellsReadout.Text = $"{(int)cells}%";
            _cells.IsEnabled = _target is not null;
            _fAndB.IsChecked = s?.FAndBAsInTheAntiphons != false;
            _fAndB.IsEnabled = _target is not null;
        }
        finally { _refreshing = false; }
    }

    private void Write()
    {
        if (_refreshing || _target is null) return;
        var s = _target.WordMorphology ?? new WordMorphologySettings();
        // the slider is the suite's setting for every word kind; at 0 it is not set, and a set
        // of knobs left holding nothing is not kept
        int cells = (int)Math.Round(_cells.Value);
        var knobs = (s.AllKinds ?? new WordKindKnobs()) with { UserCellProbability = cells > 0 ? cells / 100.0 : null };
        _target.WordMorphology = s with
        {
            RangeFromARealAntiphon = _range.IsChecked == true ? true : null,
            HighestNoteAsOftenAsThatAntiphon = _top.IsChecked == true ? true : null,
            SyllablesWithTheMelody = _syllables.IsChecked == true ? true : null,
            FAndBAsInTheAntiphons = _fAndB.IsChecked == true ? null : false,
            AllKinds = knobs == new WordKindKnobs() ? null : knobs,
        };
        RefreshFromTarget();
        Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("WordProfile",
            $"{RangeTitle}: {(_range.IsChecked == true ? "on" : "off")}; {TopTitle}: {(_top.IsChecked == true ? "on" : "off")}; {SyllablesTitle}: {(_syllables.IsChecked == true ? "on" : "off")}; {CellsTitle}: {cells}%; {FAndBTitle}: {(_fAndB.IsChecked == true ? "on" : "off")} (takes effect at the next Generate).");
    }
}
