using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Small chant trees for tests that need a generated unit with several phrases. Before
/// D375 such tests set the suite's corpus-fitting share to 1 on a bare unit and took a
/// whole corpus melody; corpus fitting is gone, so they build the phrases and words the
/// projector walks, as the timeline does.
/// </summary>
internal static class ChantTestTrees
{
    /// <summary>
    /// Three phrases (intonation, recitation, cadence), three words each (Initium, Tenor,
    /// Termination), so phrase-final notes come at two mediatio cadences and the final.
    /// </summary>
    public static ChantUnitNode MultiPhraseUnit(ChantLevelKind genre, int mode)
    {
        var unit = new ChantUnitNode(genre) { Mode = mode };
        foreach (var component in new[] { PhraseComponentKind.Intonation, PhraseComponentKind.StableRecitation, PhraseComponentKind.Cadential })
        {
            var phrase = new PhraseNode(component);
            phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));
            phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
            phrase.Children.Add(new WordNode(MelodicSegmentKind.Termination));
            unit.Children.Add(phrase);
        }
        return unit;
    }
}
