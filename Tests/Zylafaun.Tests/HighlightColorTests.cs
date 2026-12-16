using System.Windows.Media;
using Xunit;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D111 (2026-08-07): the piano roll's highlight colour is WHITE, and
/// asset-mode notes move off white so a selected note and an ordinary one can never
/// be the same colour.
///
/// Ruling D265 (2026-08-29) recoloured the two bar patterns: a rest's bars are WHITE
/// and an artifact's GRAY, and the gaps between the bars are completely transparent
/// so a note stacked underneath shows its own channel colour through them.
///
/// These pin the DECISIONS — which colour means what — not the drawing, which needs
/// a window. The spacer rule is the one with real logic in it: a selected rest or
/// artifact keeps its own bars and fills the gaps between them with the highlight.
/// </summary>
public class HighlightColorTests
{
    [Fact]
    public void TheHighlightIsWhite()
    {
        Assert.Equal(Colors.White, NoteChannelColors.HighlightColor);
    }

    [Fact]
    public void ASelectedRestOrArtifactWhitensTheBlackBetweenItsBars()
    {
        // His words: "when a rest or an artifact is highlighted, their black bars
        // turn white." Only the spacer changes; the bars keep their own colour.
        Assert.Equal(Colors.White, NoteChannelLane.RestArtifactSpacerColor(isSelected: true));
    }

    [Fact]
    public void AnUnselectedRestOrArtifactIsCompletelyTransparentBetweenItsBars()
    {
        // D265 (2026-08-29): the gaps were black, which hid whatever was stacked
        // underneath. They are now completely transparent — zero alpha, so a note
        // under a rest shows its own channel colour through them.
        Assert.Equal(Colors.Transparent, NoteChannelLane.RestArtifactSpacerColor(isSelected: false));
        Assert.Equal(0, NoteChannelLane.RestArtifactSpacerColor(isSelected: false).A);
    }

    [Fact]
    public void RestBarsAreWhiteAndArtifactBarsAreGray()
    {
        // D265 (2026-08-29): rest bars were yellow and artifact bars cyan.
        Assert.Equal(Colors.White, NoteChannelLane.RestBarColor);
        Assert.Equal(Colors.Gray, NoteChannelLane.ArtifactBarColor);
        Assert.NotEqual(NoteChannelLane.RestBarColor, NoteChannelLane.ArtifactBarColor);
    }

    [Fact]
    public void RestsAndArtifactsDrawAtFullOpacity()
    {
        // D265: the see-through is carried by the transparent gaps alone, so the
        // bars themselves are no longer tinted by what lies under them.
        Assert.Equal(1.0, NoteChannelLane.RestArtifactOpacity);
    }

    [Fact]
    public void TheAssetModeNoteColorIsNotWhite()
    {
        // The whole point of the change: white is the highlight, so an ordinary
        // asset-mode note must not also be white.
        Assert.NotEqual(NoteChannelColors.HighlightColor, NoteChannelColors.DefaultAssetModeNoteFill);
    }

    [Fact]
    public void TheAssetModeNoteColorDefaultsToChannelZero()
    {
        // "An arbitrary channel color" — channel 0, the one asset mode composes into.
        Assert.Equal(NoteChannelColors.FillColor(0), NoteChannelColors.DefaultAssetModeNoteFill);
    }

    [Fact]
    public void TheAssetModeNoteColorIsDistinctFromRestAndArtifactBars()
    {
        // A note must not be mistakable for the bars of a rest or an artifact.
        Assert.NotEqual(NoteChannelLane.RestBarColor, NoteChannelColors.DefaultAssetModeNoteFill);
        Assert.NotEqual(NoteChannelLane.ArtifactBarColor, NoteChannelColors.DefaultAssetModeNoteFill);
    }

    [Fact]
    public void TheAssetModeNoteColorIsSettableAndRestorable()
    {
        var original = NoteChannelColors.AssetModeNoteFill;
        try
        {
            NoteChannelColors.AssetModeNoteFill = Colors.Magenta;
            Assert.Equal(Colors.Magenta, NoteChannelColors.AssetModeNoteFill);
        }
        finally
        {
            NoteChannelColors.AssetModeNoteFill = original;
        }
    }

    [Fact]
    public void ASettingsFileWithoutTheKeyLeavesTheColorUnset()
    {
        // Every settings.json written before 2026-08-07 lacks the key. It must
        // deserialize to null so the built-in default stands — no migration.
        Assert.Null(new SharedSettings().AssetModeNoteColor);
    }

    [Fact]
    public void ASavedColorStringRoundTripsBackToTheSameColor()
    {
        // What the menu writes, and what startup reads, must agree. Color.ToString()
        // yields "#AARRGGBB", which ColorConverter parses back exactly.
        var chosen = NoteChannelColors.FillColor(3);
        var saved = new SharedSettings { AssetModeNoteColor = chosen.ToString() };

        var restored = (Color)ColorConverter.ConvertFromString(saved.AssetModeNoteColor!)!;

        Assert.Equal(chosen, restored);
    }
}
