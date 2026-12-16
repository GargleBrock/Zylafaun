using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Register licensing by phrase type (2026-06-11, tessitura/centricity work).
/// The structure already declares its register dramaturgy — Climactic and
/// melismatic phrase types are where peaks belong — but the walker never read
/// it, so recitation phrases climbed to the modal octave as freely as climactic
/// ones (user obs on Verse 01: an unlicensed scalar ascent to D′ inside a
/// FormulaicMedial recitation phrase). This policy maps a phrase type to a SOFT
/// register ceiling for its words' stochastic walks:
/// <list type="bullet">
///   <item>Climactic / melismatic / high-progressive types — null (unlicensed:
///         they own the high register and stay free);</item>
///   <item>everything else (recitation, intonation, medial, cadential, bridge)
///         — the tenor + 1, so the degree above the reciting tone stays
///         reachable as an INFLECTION while anything higher decays
///         geometrically (see the walker's RegisterTrespassDecay).</item>
/// </list>
/// Soft weights only — never a hard wall — so anchored and obligated walks
/// cannot dead-end. Authored material (cells, corpus, picker fragments) is
/// untouched: the ceiling rides the stochastic path only.
/// </summary>
public static class PhraseTypeRegisterPolicy
{
    /// <summary>
    /// Resolves the soft register ceiling (a scale degree) for words of a
    /// phrase, or null when the phrase type owns the high register — or when
    /// no phrase context exists (callers outside the phrase pipeline).
    /// </summary>
    public static int? CeilingFor(PhraseTypeKind? phraseType, int mode)
    {
        if (phraseType is not { } kind || OwnsTheHighRegister(kind))
            return null;

        return ModalContract.Get(mode).TenorDegree + 1;
    }

    private static bool OwnsTheHighRegister(PhraseTypeKind kind) => kind switch
    {
        PhraseTypeKind.Climactic
        or PhraseTypeKind.Exclamatory
        or PhraseTypeKind.OpenMelisma
        or PhraseTypeKind.FreeMelisma
        or PhraseTypeKind.ExtendedMelisma
        or PhraseTypeKind.MelismaticSummary
        or PhraseTypeKind.MelismaticBridge
        or PhraseTypeKind.MelismaticIntonation
        or PhraseTypeKind.HighProgressive
        or PhraseTypeKind.IterativeExtension
        or PhraseTypeKind.Cauda
        or PhraseTypeKind.DescentMelisma => true,
        _ => false,
    };
}
