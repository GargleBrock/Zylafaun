using System;
using System.Windows;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Standalone editor for a chant unit's ten <see cref="MelodicMorphologyProfile"/>
/// dimensions. Seeded from the unit's current profile; "Defaults" resets to the supplied
/// baseline (the selected preset). On OK, <see cref="Result"/> is the baseline
/// unchanged when nothing diverged, otherwise a Custom (Free) profile with
/// CorpusGenre reset to Undefined (Free = no preset bias).
/// </summary>
public partial class DimensionEditorDialog : DialogLiteWindow
{
    private readonly MelodicMorphologyProfile _baseline;

    /// <summary>The edited profile. Valid only after OK; equals the input current
    /// profile until then.</summary>
    public MelodicMorphologyProfile Result { get; private set; }

    /// <param name="current">The unit's current profile (seeds the combos).</param>
    /// <param name="baseline">The preset to diff against and restore on "Defaults".</param>
    public DimensionEditorDialog(MelodicMorphologyProfile current, MelodicMorphologyProfile baseline)
    {
        _baseline = baseline;
        Result = current;
        InitializeComponent();

        DimensionModeCombo.ItemsSource       = Enum.GetValues<ModeBehavior>();
        DimensionDensityCombo.ItemsSource    = Enum.GetValues<MelodicDensity>();
        DimensionAmbitusCombo.ItemsSource    = Enum.GetValues<AmbitusClass>();
        DimensionContourCombo.ItemsSource    = Enum.GetValues<ContourClass>();
        DimensionRecitationCombo.ItemsSource = Enum.GetValues<RecitationDependence>();
        DimensionCadenceCombo.ItemsSource    = Enum.GetValues<CadentialGoal>();
        DimensionOrnamentCombo.ItemsSource   = Enum.GetValues<OrnamentLoad>();
        DimensionFormulaCombo.ItemsSource    = Enum.GetValues<FormulaDependence>();
        DimensionBoundaryCombo.ItemsSource   = Enum.GetValues<BoundaryScale>();
        DimensionRepetitionCombo.ItemsSource = Enum.GetValues<RepetitionBehavior>();

        SeedDimensionsFrom(current);
    }

    private void SeedDimensionsFrom(MelodicMorphologyProfile p)
    {
        DimensionModeCombo.SelectedItem       = p.Mode;
        DimensionDensityCombo.SelectedItem    = p.Density;
        DimensionAmbitusCombo.SelectedItem    = p.Ambitus;
        DimensionContourCombo.SelectedItem    = p.Contour;
        DimensionRecitationCombo.SelectedItem = p.Recitation;
        DimensionCadenceCombo.SelectedItem    = p.Cadence;
        DimensionOrnamentCombo.SelectedItem   = p.Ornament;
        DimensionFormulaCombo.SelectedItem    = p.Formula;
        DimensionBoundaryCombo.SelectedItem   = p.Boundary;
        DimensionRepetitionCombo.SelectedItem = p.Repetition;
    }

    private MelodicMorphologyProfile BuildProfileFromUi()
    {
        var edited = _baseline with
        {
            Mode       = (ModeBehavior)DimensionModeCombo.SelectedItem,
            Density    = (MelodicDensity)DimensionDensityCombo.SelectedItem,
            Ambitus    = (AmbitusClass)DimensionAmbitusCombo.SelectedItem,
            Contour    = (ContourClass)DimensionContourCombo.SelectedItem,
            Recitation = (RecitationDependence)DimensionRecitationCombo.SelectedItem,
            Cadence    = (CadentialGoal)DimensionCadenceCombo.SelectedItem,
            Ornament   = (OrnamentLoad)DimensionOrnamentCombo.SelectedItem,
            Formula    = (FormulaDependence)DimensionFormulaCombo.SelectedItem,
            Boundary   = (BoundaryScale)DimensionBoundaryCombo.SelectedItem,
            Repetition = (RepetitionBehavior)DimensionRepetitionCombo.SelectedItem,
        };

        if (edited.HasSameDimensions(_baseline))
            return _baseline;

        // Diverged → Custom. Free means "no preset bias", so drop the template's
        // corpus key (mode-only corpus search), matching the dialog's prior rule.
        return edited with
        {
            Preset = MorphologyPresetKind.Free,
            DisplayName = "Custom",
            CorpusGenre = CorpusGenreTag.Undefined
        };
    }

    private void Defaults_Click(object sender, RoutedEventArgs e) => SeedDimensionsFrom(_baseline);

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Result = BuildProfileFromUi();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    /// <summary>The chrome "?" opens this dialog's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("dimension-editor", this);
}
