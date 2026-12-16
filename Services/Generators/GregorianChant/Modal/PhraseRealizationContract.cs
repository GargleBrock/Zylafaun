using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Where a word sits inside its phrase — the position that decides which part of the
/// phrase contour contract binds it (ISS-071 Stage 1). Entry binds the FIRST word's
/// opening note, target the LAST word's closing note; interior words carry only the
/// behavior (trajectory) of the span.
/// </summary>
public enum PhraseWordPosition
{
    /// <summary>The only word in the phrase — both entry and target bind it.</summary>
    Sole,
    /// <summary>The phrase's first word — its opening note binds to the entry window.</summary>
    First,
    /// <summary>A word with siblings on both sides — neither boundary binds.</summary>
    Interior,
    /// <summary>The phrase's last word — its closing note binds to the target window.</summary>
    Last,
}

/// <summary>
/// The fine phrase type's contour contract, RESOLVED to concrete modal degrees for one
/// word's realization (ISS-071). This is the value that carries the manner/register
/// distinctions the coarse <see cref="Views.Controls.StructuralTimeline.PhraseComponentKind"/>
/// throws away — the missing link between the phrase-type registry and the generator.
///
/// <para><b>Stage 1 is inert plumbing:</b> this is threaded from
/// <c>ProjectorPipelineUnitStrategy</c> through <see cref="ChantWordProjectionRequest"/> into
/// <see cref="MelodicSegmentRequest"/>, but nothing consumes it yet, so realization stays
/// byte-identical. Stage 2 reads <see cref="Entry"/>/<see cref="Target"/> at the
/// <see cref="PhraseWordPosition.First"/>/<see cref="PhraseWordPosition.Last"/> words; Stage 3
/// reads <see cref="Behavior"/> as a contour/texture/source bias (see
/// <c>Analysis_for_Implementation_docs/PhraseType_FunctionAndManner_Plan.md</c>).</para>
///
/// <para><b>Analyzer parity (ISS-040):</b> <see cref="Entry"/> and <see cref="Target"/> are
/// resolved through the same <see cref="PhrasePitchWindowResolver"/> the
/// <c>PhraseConformanceAnalyzer</c> uses, so the generator aims at exactly the window the
/// detector grades against.</para>
/// </summary>
/// <param name="PhraseType">The fine phrase type this word's phrase carries.</param>
/// <param name="Behavior">The phrase's internal behavior (the manner axis — Stage 3).</param>
/// <param name="Entry">The resolved entry window (concrete degrees) the first word should open in.</param>
/// <param name="Target">The resolved target/exit window the last word should land in.</param>
/// <param name="WordPosition">This word's position within the phrase.</param>
public sealed record PhraseRealizationContract(
    PhraseTypeKind PhraseType,
    PhraseBehavior Behavior,
    PitchConstraint Entry,
    PitchConstraint Target,
    PhraseWordPosition WordPosition)
{
    /// <summary>
    /// Builds the resolved contract for a word, or <c>null</c> when the phrase carries no
    /// type (null ⇒ no constraint, the byte-identical default). The entry/target windows are
    /// resolved against <paramref name="contract"/> exactly as the conformance analyzer does.
    /// </summary>
    public static PhraseRealizationContract? For(
        PhraseTypeKind? phraseType, ModalContract contract, PhraseWordPosition wordPosition)
    {
        if (phraseType is not { } kind)
            return null;

        var profile = PhraseTypeRegistry.GetPitchProfile(kind);
        return new PhraseRealizationContract(
            kind,
            profile.Behavior,
            PhrasePitchWindowResolver.Resolve(profile.EntryConstraint, contract),
            PhrasePitchWindowResolver.Resolve(profile.ExitConstraint, contract),
            wordPosition);
    }

    /// <summary>True when this word's opening note is bound by the entry window.</summary>
    public bool BindsEntry => WordPosition is PhraseWordPosition.First or PhraseWordPosition.Sole;

    /// <summary>True when this word's closing note is bound by the target window.</summary>
    public bool BindsTarget => WordPosition is PhraseWordPosition.Last or PhraseWordPosition.Sole;
}
