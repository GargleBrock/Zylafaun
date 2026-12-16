using Xunit;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Texture is an inherited+overrideable parameter on <see cref="ChantTimelineNode"/>,
/// mirroring <c>Mode</c>: null means "inherit", a non-null value is an explicit
/// override, and <see cref="ChantTimelineNode.PropagateTexture"/> pushes an explicit
/// texture downward, stopping at any descendant that carries its own override.
/// </summary>
public class TextureInheritanceTests
{
    [Fact]
    public void NewNode_DefaultsToInherit()
    {
        var word = new WordNode(MelodicSegmentKind.Tenor);
        Assert.Null(word.TextureState);
    }

    [Fact]
    public void PropagateTexture_FillsInheritors_AndStopsAtOverrides()
    {
        var root = new PhraseNode(PhraseComponentKind.Intonation);
        var inheritingPhrase = new PhraseNode(PhraseComponentKind.Intonation);
        var overridingPhrase = new PhraseNode(PhraseComponentKind.Intonation)
        {
            TextureState = TextureState.Recitative
        };
        var wordUnderInheritor = new WordNode(MelodicSegmentKind.Tenor);
        var wordUnderOverride = new WordNode(MelodicSegmentKind.Tenor);

        root.Children.Add(inheritingPhrase);
        root.Children.Add(overridingPhrase);
        inheritingPhrase.Children.Add(wordUnderInheritor);
        overridingPhrase.Children.Add(wordUnderOverride);

        // A suite/unit-level texture flows down.
        root.PropagateTexture(TextureState.Ornate);

        // The inheriting branch picks up the propagated texture all the way down.
        Assert.Equal(TextureState.Ornate, inheritingPhrase.TextureState);
        Assert.Equal(TextureState.Ornate, wordUnderInheritor.TextureState);

        // The overriding phrase keeps its own value and shields its subtree from
        // the ancestor's propagation.
        Assert.Equal(TextureState.Recitative, overridingPhrase.TextureState);
        Assert.Null(wordUnderOverride.TextureState);

        // The phrase-level pass (as generation runs it) then fills the override's
        // own subtree with the override's texture.
        overridingPhrase.PropagateTexture(overridingPhrase.TextureState!.Value);
        Assert.Equal(TextureState.Recitative, wordUnderOverride.TextureState);
    }

    [Fact]
    public void PropagateTexture_DoesNotOverwriteExplicitChild()
    {
        var root = new PhraseNode(PhraseComponentKind.Intonation);
        var word = new WordNode(MelodicSegmentKind.Tenor) { TextureState = TextureState.Ornate };
        root.Children.Add(word);

        root.PropagateTexture(TextureState.Recitative);

        Assert.Equal(TextureState.Ornate, word.TextureState);
    }
}
