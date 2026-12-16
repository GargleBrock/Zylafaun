using System;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// The fully-resolved control surface handed to the generator as INPUT
/// (ArsisThesis_DimensionalDials.md §5): exactly one <see cref="Dial"/> per
/// dimension, all present (never null). Immutable and value-equal.
///
/// <para>The seven dials are held as named fields rather than a dictionary so the
/// serialization order is fixed and unambiguous — a deliberate refinement of the
/// note's §6 sketch, made for the seed-reproducibility invariant (a dictionary's
/// key order is not guaranteed stable across serialisers).</para>
/// </summary>
/// <param name="ApexPosition">
/// The breath layer's shared landmark (ArsisThesis_DimensionalDials.md §12): where the
/// gestalt <i>culmen</i> sits in the phrase, as a fraction in <c>[0,1]</c>. Each
/// dimension's <see cref="Dial.Phase"/> offsets its own apex relative to this point — the
/// segue. <c>null</c> = <b>auto</b>: the apex is computed as today (pinned from the pitch
/// apex / the legacy symmetric arch), so a null value is byte-identical to pre-feature
/// behaviour. An explicit value overrides that computed default.
/// </param>
/// <param name="ThesisRitardando">
/// The rhythmic dimension's lean toward THESIS in <c>[0,1]</c> (D443, his order 2026-11-05:
/// the Rhythmic Bias replaced by two sliders): how much the notes approaching each cadence
/// slow, before the <see cref="Rhythmic"/> dial's weight scales it. Suite-wide; the unit and
/// phrase override bags do not carry it. <c>null</c> = a breath saved before the two sliders
/// existed: its lean is read from the Rhythmic dial's bias toward thesis, so such a melody
/// regenerates as it was (<see cref="ThesisRitardandoLean"/>).
/// </param>
/// <param name="ArsisUrgency">
/// The ARSIS URGENCY in <c>[0,1]</c> (D443 second amendment: "Greater urgency should actually
/// cause an increase in the length of the very early notes and a sharper rise [to] later ones
/// ..."; the fourth amendment set the most quickening, at 1, to twice as fast: "Just set the dial maximum to 100%, to twice as fast"; the third had made it a fifth, his "the maximum extent
/// shouldn't be 50%. It should be much less."), before the Rhythmic dial's weight scales it.
/// <c>null</c> = 0 (no arsis).
/// </param>
/// <param name="ArsisMelodicOpening">
/// How strongly the arsis acts, in <c>[0,1]</c>, in a phrase that opens MELODICALLY — not
/// into a recitation (D443 fifth amendment, his words 2026-11-06: "It should be somewhat
/// weaker In phrases that begin more melodically"). A phrase opening on a recitation, or with
/// an initium rising into one, takes the arsis at full strength. <c>null</c> =
/// <see cref="DefaultArsisMelodicOpening"/>. Not scaled by the Rhythmic dial's weight.
/// </param>
/// <param name="ArsisMelisma">
/// How strongly the arsis acts on a MELISMA, in <c>[0,1]</c> (D443 fifth amendment: "in
/// melismas, there should be a general application of the quickening of the notes as they
/// rise, with a bit of easing at the top when a voice rises over several notes and then slows
/// back down as it descends"). <c>null</c> = <see cref="DefaultArsisMelisma"/>. Not scaled by
/// the Rhythmic dial's weight.
/// </param>
/// <param name="ArsisShape">
/// The arsis's shape — its top speed, its slow opening, and how many notes each of its changes
/// takes and how far it goes (D443 sixth amendment: "make the rate changes greater and over
/// fewer notes"). <c>null</c> = <see cref="ArsisShapeSettings.Default"/>, the fifth amendment's
/// values. Not scaled by the Rhythmic dial's weight.
/// </param>
/// <remarks>The ARSIS EXTENT (the share of each phrase's time the arsis covered, D443 second
/// amendment) was removed by the fifth amendment, his words: "perhaps % is not the way to
/// decide its extent. We may need to look at the configuration of notes." A breath saved with
/// it loads; the value is ignored.</remarks>
public sealed record ArsisThesisControls(
    Dial Rhythmic,
    Dial Registral,
    Dial ModalCentric,
    Dial Prosodic,
    Dial Syntactic,
    Dial Textural,
    Dial Dynamic,
    double? ApexPosition = null,
    double? ThesisRitardando = null,
    double? ArsisUrgency = null,
    double? ArsisMelodicOpening = null,
    double? ArsisMelisma = null,
    ArsisShapeSettings? ArsisShape = null,
    double? RitardandoDepth = null)
{
    /// <summary>
    /// D443 seventh amendment (his words 2026-11-11: "the accelerandos and ritardandos are not
    /// extreme enough. We need to be able to set them so that they are rather extreme"): the
    /// most the ritardando slows, as sounded — at full Thesis Ritardando and Rhythmic Weight the
    /// cadence note is this many times the length of the slowing's first note, ×1 to
    /// ×<see cref="MaxRitardandoDepth"/>. <c>null</c> = <see cref="DefaultRitardandoDepth"/>.
    /// </summary>
    public const double DefaultRitardandoDepth = 2.0;

    /// <summary>The deepest ritardando the Ritardando Depth slider sets: four times the length.</summary>
    public const double MaxRitardandoDepth = 4.0;

    /// <summary>The ritardando depth held to ×1–×4: <see cref="RitardandoDepth"/>, else ×2.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double RitardandoDepthValue => RitardandoDepth is double d && double.IsFinite(d)
        ? Math.Clamp(d, 1.0, MaxRitardandoDepth)
        : DefaultRitardandoDepth;

    /// <summary>The arsis's shape, held to its ranges: <see cref="ArsisShape"/>, else the default.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ArsisShapeSettings Shape => (ArsisShape ?? ArsisShapeSettings.Default).Clamped();

    /// <summary>
    /// The strength a breath with no <see cref="ArsisMelodicOpening"/> takes: half (D443 fifth
    /// amendment, choice: "somewhat weaker").
    /// </summary>
    public const double DefaultArsisMelodicOpening = 0.5;

    /// <summary>
    /// The strength a breath with no <see cref="ArsisMelisma"/> takes: half (D443 fifth
    /// amendment, choice).
    /// </summary>
    public const double DefaultArsisMelisma = 0.5;

    /// <summary>
    /// The Thesis Ritardando lean in <c>[0,1]</c>: <see cref="ThesisRitardando"/> when set,
    /// otherwise (a breath saved before D443) the Rhythmic dial's lean toward thesis.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double ThesisRitardandoLean => ThesisRitardando is double t
        ? (double.IsFinite(t) ? Math.Clamp(t, 0.0, 1.0) : 0.0)
        : Math.Clamp(-Rhythmic.Bias, 0.0, 1.0);

    /// <summary>
    /// The melodic-opening strength in <c>[0,1]</c>: <see cref="ArsisMelodicOpening"/> when set,
    /// otherwise <see cref="DefaultArsisMelodicOpening"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double MelodicOpeningStrength => ArsisMelodicOpening is double m && double.IsFinite(m)
        ? Math.Clamp(m, 0.0, 1.0)
        : DefaultArsisMelodicOpening;

    /// <summary>
    /// The melisma strength in <c>[0,1]</c>: <see cref="ArsisMelisma"/> when set, otherwise
    /// <see cref="DefaultArsisMelisma"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double MelismaStrength => ArsisMelisma is double m && double.IsFinite(m)
        ? Math.Clamp(m, 0.0, 1.0)
        : DefaultArsisMelisma;

    /// <summary>
    /// The arsis urgency in <c>[0,1]</c>: <see cref="ArsisUrgency"/> when set, otherwise 0.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double ArsisUrgencyLean => ArsisUrgency is double u && double.IsFinite(u)
        ? Math.Clamp(u, 0.0, 1.0)
        : 0.0;

    /// <summary>All dimensions neutral, apex auto — the inert baseline.</summary>
    public static readonly ArsisThesisControls Neutral = new(
        Dial.Neutral, Dial.Neutral, Dial.Neutral,
        Dial.Neutral, Dial.Neutral, Dial.Neutral, Dial.Neutral);

    /// <summary>The Rhythmic Weight a new suite starts with (D443 ninth amendment): full, so the
    /// Thesis Ritardando and Arsis Urgency act at the values they show.</summary>
    public const double StartingRhythmicWeight = 1.0;

    /// <summary>The Registral Weight a new suite starts with (D443 twentieth amendment, his words
    /// 2026-12-12: "I don't think zero is correct", then "Yes, set the registral weight at 1"):
    /// full, so the Registral Bias acts at the value it shows the moment it is moved. The lean is
    /// Bias × Weight and the Bias starts at 0, so the start itself changes no note.</summary>
    public const double StartingRegistralWeight = 1.0;

    /// <summary>The Thesis Ritardando a new suite starts with (D443 ninth amendment): half.</summary>
    public const double StartingThesisRitardando = 0.5;

    /// <summary>The Arsis Urgency a new suite starts with (D443 ninth amendment): half.</summary>
    public const double StartingArsisUrgency = 0.5;

    /// <summary>
    /// The breath a new or reset chant suite starts with (D443 ninth amendment, his words
    /// 2026-11-12: "The default weights have some of these effects set to zero ... see if you can
    /// come up with reasonable default values"): Rhythmic Weight 1, Thesis Ritardando 0.5 at
    /// Ritardando Depth ×2, Arsis Urgency 0.5 at Top Speed ×2, Melodic Opening and Melisma 0.5,
    /// the Arsis Shape at its defaults. The Registral Bias stays 0 (the phrase types' own
    /// contour) with the Registral Weight at <see cref="StartingRegistralWeight"/> (twentieth
    /// amendment), and the five dimensions not in the drawer stay at 0. Measured on
    /// ytrewq's recipe, 40 seeds, Free Metric: the phrase-final note 2.8 → 3.9 crotchets
    /// (median), an opening's first notes 1.17 → 1.33 times its quickest, the piece 15% longer.
    /// <see cref="Neutral"/> stays the inert baseline that a missing value reads as.
    /// </summary>
    public static readonly ArsisThesisControls Starting =
        Neutral.With(ObligationDimension.Rhythmic, new Dial(StartingRhythmicWeight, 0.0))
               .With(ObligationDimension.Registral, new Dial(StartingRegistralWeight, 0.0)) with
        {
            ThesisRitardando = StartingThesisRitardando,
            ArsisUrgency = StartingArsisUrgency,
            ArsisMelodicOpening = DefaultArsisMelodicOpening,
            ArsisMelisma = DefaultArsisMelisma,
            ArsisShape = ArsisShapeSettings.Default,
            RitardandoDepth = DefaultRitardandoDepth,
        };

    /// <summary>The dial for one dimension.</summary>
    public Dial this[ObligationDimension dimension] => dimension switch
    {
        ObligationDimension.Rhythmic => Rhythmic,
        ObligationDimension.Registral => Registral,
        ObligationDimension.ModalCentric => ModalCentric,
        ObligationDimension.Prosodic => Prosodic,
        ObligationDimension.Syntactic => Syntactic,
        ObligationDimension.Textural => Textural,
        ObligationDimension.Dynamic => Dynamic,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, "Unknown dimension"),
    };

    /// <summary>A copy with one dimension's dial replaced.</summary>
    public ArsisThesisControls With(ObligationDimension dimension, Dial dial) => dimension switch
    {
        ObligationDimension.Rhythmic => this with { Rhythmic = dial },
        ObligationDimension.Registral => this with { Registral = dial },
        ObligationDimension.ModalCentric => this with { ModalCentric = dial },
        ObligationDimension.Prosodic => this with { Prosodic = dial },
        ObligationDimension.Syntactic => this with { Syntactic = dial },
        ObligationDimension.Textural => this with { Textural = dial },
        ObligationDimension.Dynamic => this with { Dynamic = dial },
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, "Unknown dimension"),
    };

    /// <summary>
    /// Applies a sparse override bag: each dimension the bag specifies replaces this
    /// dial; unspecified dimensions pass through unchanged. A null or empty bag returns
    /// this instance unchanged (the byte-identical inherit contract). This is one step
    /// of the suite→unit→phrase cascade.
    /// </summary>
    public ArsisThesisControls Resolve(ArsisThesisOverrides? overrides)
    {
        if (overrides is null || overrides.IsEmpty)
            return this;

        var result = this;
        foreach (var dimension in ObligationDimensions.All)
        {
            if (overrides[dimension] is Dial dial)
                result = result.With(dimension, dial);
        }
        // The breath-layer apex is part of the cascade too (§12): a non-null override
        // replaces it; null inherits. (IsEmpty already accounts for ApexPosition, so an
        // apex-only override bag is not short-circuited above.)
        if (overrides.ApexPosition is double apex)
            result = result with { ApexPosition = apex };
        return result;
    }

    /// <summary>
    /// Resolves the full root→phrase cascade, nearest-ancestor-wins
    /// (ArsisThesis_DimensionalDials.md §9): the suite's concrete controls, then the
    /// unit override bag, then the phrase override bag. The phrase, applied last, wins.
    /// </summary>
    public static ArsisThesisControls Cascade(
        ArsisThesisControls suite,
        ArsisThesisOverrides? unit,
        ArsisThesisOverrides? phrase)
        => suite.Resolve(unit).Resolve(phrase);

    /// <summary>A copy with every dial clamped to valid ranges and the apex (if set) to [0,1].</summary>
    public ArsisThesisControls Clamped() => new(
        Rhythmic.Clamped(), Registral.Clamped(), ModalCentric.Clamped(),
        Prosodic.Clamped(), Syntactic.Clamped(), Textural.Clamped(), Dynamic.Clamped(),
        ApexPosition is double a ? Math.Clamp(a, 0.0, 1.0) : null,
        ThesisRitardando is null ? null : ThesisRitardandoLean,
        ArsisUrgency is null ? null : ArsisUrgencyLean,
        ArsisMelodicOpening is null ? null : MelodicOpeningStrength,
        ArsisMelisma is null ? null : MelismaStrength,
        ArsisShape?.Clamped(),
        RitardandoDepth is null ? null : RitardandoDepthValue);
}
