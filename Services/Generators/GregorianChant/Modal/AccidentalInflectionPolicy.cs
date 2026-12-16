namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Selects which raising rules the <see cref="ModalColorPass"/> applies when
/// computing per-note semitone adjustments — and, as <see cref="None"/>, the
/// plain-scale escape hatch that disables the whole pass.
/// (Named for the retired AccidentalInflectionPass it once configured; the
/// name is kept because it rides the projection request API.)
/// </summary>
public enum AccidentalInflectionPolicy
{
    /// <summary>
    /// No contextual color at all — neither raising nor flattening. The mode's
    /// standard scale is rendered as-is.
    /// </summary>
    None,

    /// <summary>
    /// Raising side: only the cadential leading-tone rule (an ascending
    /// <c>…A – B – C…</c> figure into a structural cadence raises the B).
    /// The flattening side runs per <see cref="ModalColorOptions"/>.
    /// </summary>
    CadentialOnly,

    /// <summary>
    /// Raising side: the cadential rule and the upper-neighbor rule
    /// (<c>…C – B – C…</c> raises the intermediate B). The flattening side
    /// runs per <see cref="ModalColorOptions"/>. This is the default for
    /// every church mode (D236).
    /// </summary>
    Contextual,
}
