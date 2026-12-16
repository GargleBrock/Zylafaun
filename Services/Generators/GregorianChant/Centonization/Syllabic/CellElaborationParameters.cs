using System;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Suite-level cell-elaboration dials, set ambiently for the duration of a chant
/// suite's generation (mirroring <see cref="Stochastic.TenorOrnamentationParameters"/>).
/// The feature ornaments the INTERIOR of an authored functional cell — ornament
/// notes are inserted between consecutive authored tones; the authored tones
/// themselves (including the cell's opening, which is the splice-join target, and
/// its final cadential landing) are never altered or reordered.
///
/// <para>D280 second amendment (2026-09-04): the master dial names the TARGET
/// SHARE of cadential cell words carrying a neighbor figure — the measure the
/// corpus probes report (54.8% of cadential words) — not a per-site probability.
/// The engine solves the per-word firing probability from it: a word whose plain
/// assembly already carries a figure counts toward the share by itself and is
/// never elaborated; an unfigured word fires with probability
/// (share − <see cref="AuthoredFigureFloor"/>) / (1 − <see cref="AuthoredFigureFloor"/>).
/// The dial therefore cannot push the share BELOW the floor the authored material
/// imposes (~48.3%); 0 keeps the feature inert (no rng drawn), 1 means every cell
/// word carries a figure, knowingly.</para>
///
/// <list type="bullet">
///   <item><b><see cref="TargetFigureShare"/></b> [0,1] — master dial, the target
///         share of cadential cell words carrying a figure. Corpus: 0.548.</item>
///   <item><b><see cref="Extent"/></b> [2,5] — the maximum ornament notes inserted
///         at the chosen site. The figure length is drawn corpus-shaped within
///         [2, Extent] (<see cref="CellElaborator.DrawFigureLength"/>). Corpus
///         default 4 (admits the corpus's rare depth-5 alternation).</item>
///   <item><b><see cref="Degree"/></b> [1,3] — how many scale steps an ornament
///         note may stray from the target (the authored tone it decorates).
///         Corpus figures stray one step; default 1.</item>
///   <item><b><see cref="LowerNeighborPreference"/></b> [0,1] — probability the
///         figure terminates one step BELOW the decorated tone. Corpus: 0.56.</item>
///   <item><b><see cref="QuickDeliveryShare"/></b> [0,1] — probability a fired
///         figure is delivered QUICK: its inserted tones keep the short value and
///         hand their surplus time to the tone they decorate
///         (<c>SchematicProcessor</c>). Corpus proxy: 39.4% of cadential figures
///         sit wholly inside one syllable (melisma delivery).</item>
/// </list>
///
/// <para>Plain statics (generation is single-threaded); <see cref="BeginScope"/>
/// save/restores them per run. Defaults are behavior-preserving: share 0.</para>
/// </summary>
public static class CellElaborationParameters
{
    public const int ExtentMin = 2;
    public const int ExtentMax = 5;
    public const int DegreeMin = 1;
    public const int DegreeMax = 3;

    /// <summary>The share of cadential cell words whose PLAIN assembly (authored
    /// cell + drawn approach, no elaboration) already carries a neighbor figure:
    /// 0.483, measured over the full cell catalog (modes 1–8 × 40 seeds, 1,440
    /// words, 2026-09-03). The target-share dial cannot go below this floor —
    /// authored figures are never removed. Re-measure if the cell catalog
    /// changes. RE-MEASURED 2026-11-18 for D527 (the closing cell's approach walked,
    /// the fixed descent retired): 0.597 — ABOVE the corpus's 0.548, so at the corpus
    /// default the dial inserts nothing and the share stands at the floor (+9.0%); the
    /// walked approaches carry the extra figures (closing words 40.3% figured plain,
    /// medial ones about 81%) until the cadence-approach region (D294 27th) shapes them.
    /// RE-MEASURED 2026-11-19 for D529 (a closing word's note count drawn from the corpus,
    /// so its walked approach is shorter or absent): 0.518 — BELOW the corpus's 0.548
    /// again, so at the corpus default the dial inserts a figure into about one unfigured
    /// word in sixteen (closing words 25.3% figured plain, medial ones 81.5%).
    /// RE-MEASURED 2026-11-19 for D530 (a medial cadence word's note count drawn from the
    /// corpus too): 0.469, so at the corpus default the dial inserts a figure into about one
    /// unfigured word in seven (closing words 25.3% figured plain, medial ones 71.2%).
    /// RE-MEASURED 2026-11-21 for D529's first amendment (a closing word drawn from the corpus's
    /// closing words by the note before: a short one as written, a longer one walked from its
    /// drawn first note): 0.576 — ABOVE the corpus's 0.548, so at the corpus default the dial
    /// inserts nothing (closing words 45.4% figured plain, of which the corpus-written ones 7.5%
    /// and the cadence-figure ones 63.8%; medial ones 71.2%). The measurement puts the reciting
    /// tone before every word, and the corpus's closing words after the reciting tone are long,
    /// so their walked approaches carry figures; in generated antiphons the closing words' share
    /// barely moved (36.1% to 36.8% at the old floor).</summary>
    public const double AuthoredFigureFloor = 0.576;

    private static double _targetFigureShare;   // default 0.0 — feature inert
    private static int _extent = ExtentMin;
    private static int _degree = 1;
    private static double _lowerNeighborPreference = 0.56; // corpus: cadential figures 56% lower
    private static double _quickDeliveryShare = 0.394;     // corpus: 39.4% within one syllable

    /// <summary>Master elaboration dial for the suite currently generating, [0,1]:
    /// the target share of cadential cell words carrying a neighbor figure.</summary>
    public static double TargetFigureShare
    {
        get => _targetFigureShare;
        set => _targetFigureShare = Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>Maximum ornament notes inserted at the chosen site, [2,5]. The
    /// figure length is drawn corpus-shaped within [2, Extent].</summary>
    public static int Extent
    {
        get => _extent;
        set => _extent = Math.Clamp(value, ExtentMin, ExtentMax);
    }

    /// <summary>Maximum scale-step stray of an ornament note from its target tone, [1,3].</summary>
    public static int Degree
    {
        get => _degree;
        set => _degree = Math.Clamp(value, DegreeMin, DegreeMax);
    }

    /// <summary>Probability that an ornament figure terminates one step BELOW the note it
    /// decorates — the lower-neighbor character — rather than above, [0,1]. Default 0.56
    /// (corpus: 56% of cadential-word neighbor figures decorate from below). 0.5 = no
    /// preference.</summary>
    public static double LowerNeighborPreference
    {
        get => _lowerNeighborPreference;
        set => _lowerNeighborPreference = Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>Probability that a fired figure is delivered QUICK — its inserted
    /// tones keep the short value and hand their surplus time to the tone they
    /// decorate — rather than syllable-paced (full values), [0,1]. Default 0.394
    /// (corpus proxy: the share of cadential figures lying wholly inside one
    /// syllable). 0 = every figure syllable-paced (the pre-knob durations);
    /// 1 = every figure quick.</summary>
    public static double QuickDeliveryShare
    {
        get => _quickDeliveryShare;
        set => _quickDeliveryShare = Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>
    /// Sets the active cell-elaboration values and returns a disposable that restores
    /// the prior values on dispose. Wrap a suite's generation in
    /// <c>using (CellElaborationParameters.BeginScope(targetFigureShare, extent, degree, lowerNeighborPreference, quickDeliveryShare)) { ... }</c>.
    /// </summary>
    public static IDisposable BeginScope(
        double targetFigureShare, int extent, int degree,
        double lowerNeighborPreference, double quickDeliveryShare)
        => new Scope(targetFigureShare, extent, degree, lowerNeighborPreference, quickDeliveryShare);

    private sealed class Scope : IDisposable
    {
        private readonly double _savedShare;
        private readonly int _savedExtent;
        private readonly int _savedDegree;
        private readonly double _savedLowerPreference;
        private readonly double _savedQuickShare;
        private bool _disposed;

        public Scope(double targetFigureShare, int extent, int degree,
            double lowerNeighborPreference, double quickDeliveryShare)
        {
            _savedShare = _targetFigureShare;
            _savedExtent = _extent;
            _savedDegree = _degree;
            _savedLowerPreference = _lowerNeighborPreference;
            _savedQuickShare = _quickDeliveryShare;
            TargetFigureShare = targetFigureShare;
            Extent = extent;
            Degree = degree;
            LowerNeighborPreference = lowerNeighborPreference;
            QuickDeliveryShare = quickDeliveryShare;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _targetFigureShare = _savedShare;
            _extent = _savedExtent;
            _degree = _savedDegree;
            _lowerNeighborPreference = _savedLowerPreference;
            _quickDeliveryShare = _savedQuickShare;
        }
    }
}
