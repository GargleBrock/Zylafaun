using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Controls;

/// <summary>
/// D375 (2026-10-17): the realization method is ONE slider running from the walker
/// (Stochastic, constrained random) to full word centonization, in place of the
/// three-point mixer whose third corner, corpus fitting, is retired. The value is the
/// centonization share, 0 to 1; the stochastic share is the rest.
///
/// <para>A node still stores its realization as the three numbers α, β, γ. The slider
/// writes α = the stochastic share, β = the centonization share, γ = 0. It reads a stored
/// triple by D375 item 4: β + γ (both "use corpus material") over the sum is the
/// centonization share. An unset node (0, 0, 0) shows the middle (D375 first amendment).
/// The slider never writes (0, 0, 0), which the studio reads as "not yet configured".</para>
/// </summary>
public partial class RealizationMixSlider : UserControl
{
    /// <summary>The share a node with no realization set shows: the middle (D375 first amendment).</summary>
    public const double DefaultCentonizationShare = 0.5;

    public static readonly DependencyProperty CentonizationShareProperty =
        DependencyProperty.Register(nameof(CentonizationShare), typeof(double), typeof(RealizationMixSlider),
            new FrameworkPropertyMetadata(DefaultCentonizationShare,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnShareChanged, CoerceShare));

    private bool _syncing;

    public RealizationMixSlider()
    {
        InitializeComponent();
        Sync(CentonizationShare);
    }

    /// <summary>The share of words drawn by centonization, 0 (all walker) to 1 (all centonization).</summary>
    public double CentonizationShare
    {
        get => (double)GetValue(CentonizationShareProperty);
        set => SetValue(CentonizationShareProperty, value);
    }

    /// <summary>The share of words made by the walker: 1 − <see cref="CentonizationShare"/>.</summary>
    public double StochasticShare => 1.0 - CentonizationShare;

    /// <summary>
    /// The centonization share of a stored (α, β, γ): (β + γ) / (α + β + γ), negatives read
    /// as 0 (D375 item 4); the middle when nothing is set.
    /// </summary>
    public static double ShareFromVector(double alpha, double beta, double gamma)
    {
        double a = Math.Max(0.0, alpha), b = Math.Max(0.0, beta), g = Math.Max(0.0, gamma);
        double sum = a + b + g;
        return sum <= 0.0 ? DefaultCentonizationShare : (b + g) / sum;
    }

    /// <summary>The (α, β, γ) a centonization share is stored as: (1 − share, share, 0).</summary>
    public static (double Alpha, double Beta, double Gamma) VectorFromShare(double share)
    {
        double s = Math.Clamp(share, 0.0, 1.0);
        return (1.0 - s, s, 0.0);
    }

    /// <summary>Shows the node's stored realization.</summary>
    public void LoadFrom(ChantTimelineNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        CentonizationShare = ShareFromVector(node.RealizationAlpha, node.RealizationBeta, node.RealizationGamma);
    }

    /// <summary>Writes the slider to the node as (1 − share, share, 0).</summary>
    public void WriteTo(ChantTimelineNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        var (a, b, g) = VectorFromShare(CentonizationShare);
        node.RealizationAlpha = a;
        node.RealizationBeta = b;
        node.RealizationGamma = g;
    }

    private static object CoerceShare(DependencyObject d, object value)
        => value is double v && !double.IsNaN(v) ? Math.Clamp(v, 0.0, 1.0) : DefaultCentonizationShare;

    private static void OnShareChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((RealizationMixSlider)d).Sync((double)e.NewValue);

    private void ShareSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing) return;
        CentonizationShare = e.NewValue / 100.0;
    }

    private void Sync(double share)
    {
        if (ShareSlider is null || ReadoutText is null) return;
        _syncing = true;
        try { ShareSlider.Value = Math.Round(share * 100.0); }
        finally { _syncing = false; }
        int centonization = (int)Math.Round(share * 100.0);
        ReadoutText.Text = string.Create(CultureInfo.InvariantCulture,
            $"Stochastic {100 - centonization}% · Centonization {centonization}%");
    }
}
