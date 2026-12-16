using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;

namespace Zylafaun.Tests;

/// <summary>
/// D508 (his words 2026-11-15: "What I want to do is see the contents of the node"): the
/// text that says what one node of a Navigator tree holds.
/// </summary>
public class TreeNodeContentsTests
{
    [Fact]
    public void A_node_is_described_by_its_voice_its_place_counted_through_its_parents_and_its_branches()
    {
        ulong bar = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var root = new DeepStructureNode { Name = "Counterpoint root", Role = "Foundation", Length = 8 * bar };
        var voice = new DeepStructureNode { Name = "Free voice 1 (above)", Role = "Structural", Length = 8 * bar, BranchIndex = 1 };
        // Offsets are counted from the parent's start: the phrase starts at bar 3,
        // its second branch a bar and a half after that.
        var phrase = new DeepStructureNode { Name = "Phrase 2", Role = "Phrase", Offset = 2 * bar, Length = 3 * bar, BranchIndex = 1 };
        var first = new DeepStructureNode { Name = "a", Offset = 0, Length = bar + bar / 2, BranchIndex = 1 };
        var second = new DeepStructureNode { Name = "b", Offset = bar + bar / 2, Length = bar + bar / 2, BranchIndex = 1 };
        root.Children.Add(voice);
        voice.Children.Add(phrase);
        phrase.Children.Add(first);
        phrase.Children.Add(second);

        var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: 8);
        string text = TreeNodeContents.Describe(root, phrase, score);

        Assert.Contains("Name: Phrase 2", text);
        Assert.Contains("Role: Phrase", text);
        Assert.Contains("Voice: Free voice 1 (above)", text);
        Assert.Contains("Level: 2 above the root", text);
        // D508 second amendment: the count of branches is the last line; no start, end,
        // length, branch list or notes.
        Assert.EndsWith("Number of branches: 2", text);
        Assert.DoesNotContain("Starts:", text);
        Assert.DoesNotContain("Length:", text);
        Assert.DoesNotContain("bar 4", text);

        // A node with nothing growing from it says so; the root has no voice line.
        Assert.Contains("Number of branches: 0", TreeNodeContents.Describe(root, second, score));
        Assert.DoesNotContain("Voice:", TreeNodeContents.Describe(root, root, score));
    }
}
