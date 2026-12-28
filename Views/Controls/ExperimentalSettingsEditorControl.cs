using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls;

/// <summary>
/// The "Experimental" tab of the Mode &amp; Mode Framework pane (D572, his order 2026-12-11):
/// two check boxes. "Vary mode between chant units" edits the suite's
/// <see cref="ChantSuiteNode.VaryModeBetweenUnits"/>; "Some antiphons without B-flat" (D575,
/// 2026-12-12) edits <see cref="ChantSuiteNode.SomeAntiphonsWithoutBFlat"/>. Both are captured
/// into the recipe on Save Asset.
/// </summary>
public sealed class ExperimentalSettingsEditorControl : UserControl
{
    public const string VaryModeTitle = "Vary mode between chant units";

    public const string WithoutBFlatTitle = "Some antiphons without B-flat";

    /// <summary>The page the tab's cards are written in.</summary>
    internal const string CardPage = "mode-features-settings-cards.md";

    private readonly CheckBox _varyMode;
    private readonly CheckBox _withoutBFlat;
    private ChantSuiteNode? _target;
    private bool _refreshing;

    public ExperimentalSettingsEditorControl()
    {
        var stack = new StackPanel { Margin = new Thickness(10, 6, 10, 10) };
        _varyMode = Box(VaryModeTitle, "VaryMode");
        stack.Children.Add(_varyMode);
        _withoutBFlat = Box(WithoutBFlatTitle, "WithoutBFlat");
        stack.Children.Add(_withoutBFlat);

        Content = stack;
        Loaded += (_, _) => RefreshFromTarget();
        RefreshFromTarget();
    }

    private CheckBox Box(string title, string cardKey)
    {
        var box = new CheckBox
        {
            Content = title,
            Foreground = Brushes.White,
            FontSize = 11,
            Margin = new Thickness(0, 10, 0, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        HelpPageCardWords.GiveCard(box, title, CardPage, cardKey);
        ElementExplanation.SetLabel(box, title);
        ElementExplanation.SetText(box, HelpCard.GetText(box));
        box.Checked += (_, _) => Write();
        box.Unchecked += (_, _) => Write();
        return box;
    }

    /// <summary>The suite root whose switches this tab edits; null leaves the tab inert.</summary>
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

    /// <summary>The "Vary mode between chant units" check box (tests).</summary>
    public CheckBox VaryModeBox => _varyMode;

    /// <summary>The "Some antiphons without B-flat" check box (tests).</summary>
    public CheckBox WithoutBFlatBox => _withoutBFlat;

    private void OnTargetPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChantSuiteNode.VaryModeBetweenUnits) or nameof(ChantSuiteNode.SomeAntiphonsWithoutBFlat))
            RefreshFromTarget();
    }

    private void RefreshFromTarget()
    {
        _refreshing = true;
        try
        {
            _varyMode.IsChecked = _target?.VaryModeBetweenUnits == true;
            _varyMode.IsEnabled = _target is not null;
            _withoutBFlat.IsChecked = _target?.SomeAntiphonsWithoutBFlat == true;
            _withoutBFlat.IsEnabled = _target is not null;
        }
        finally { _refreshing = false; }
    }

    private void Write()
    {
        if (_refreshing || _target is null) return;
        bool vary = _varyMode.IsChecked == true, withoutBFlat = _withoutBFlat.IsChecked == true;
        if (_target.VaryModeBetweenUnits != vary)
        {
            _target.VaryModeBetweenUnits = vary;
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("ChantMode",
                $"{VaryModeTitle}: {(vary ? "on" : "off")} (takes effect at the next Generate All).");
        }
        if (_target.SomeAntiphonsWithoutBFlat != withoutBFlat)
        {
            _target.SomeAntiphonsWithoutBFlat = withoutBFlat;
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("ChantMode",
                $"{WithoutBFlatTitle}: {(withoutBFlat ? "on" : "off")} (takes effect at the next Generate).");
        }
    }
}
