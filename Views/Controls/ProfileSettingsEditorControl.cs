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
    public const string CellsTitle = "Closing figures from user cells";
    public const string FAndBTitle = "F and B as in the antiphons";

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

        _range = Box(RangeTitle, "Range");
        stack.Children.Add(_range);

        _top = Box(TopTitle, "HighestNote");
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
        HelpPageCardWords.GiveCard(_syllables, SyllablesTitle, ExperimentalSettingsEditorControl.CardPage, "Syllables");
        ElementExplanation.SetLabel(_syllables, SyllablesTitle);
        ElementExplanation.SetText(_syllables, HelpCard.GetText(_syllables));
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
            HelpPageCardWords.GiveCard(part, CellsTitle, ExperimentalSettingsEditorControl.CardPage, "ClosingFigures");
        ElementExplanation.SetLabel(cellsRow, CellsTitle);
        ElementExplanation.SetText(cellsRow, HelpCard.GetText(cellsLabel));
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
        _fAndB = Box(FAndBTitle, "FAndB");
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

    private static CheckBox Box(string title, string cardKey)
    {
        var box = new CheckBox
        {
            Content = title,
            Foreground = Brushes.White,
            FontSize = 11,
            Margin = new Thickness(0, 4, 0, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        HelpPageCardWords.GiveCard(box, title, ExperimentalSettingsEditorControl.CardPage, cardKey);
        ElementExplanation.SetLabel(box, title);
        ElementExplanation.SetText(box, HelpCard.GetText(box));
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
