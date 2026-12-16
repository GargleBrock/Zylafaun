using System;
using System.Linq;
using Xunit;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Tests;

/// <summary>
/// D394 second amendment (2026-10-23): the attribute editor's Type drop list shows
/// each AttributeType member by a display name — one per member, no two alike.
/// </summary>
public class AttributeTypeNamesTests
{
    [Fact]
    public void EveryMemberHasItsOwnDisplayName()
    {
        var names = Enum.GetValues<AttributeType>().Select(AttributeTypeNames.DisplayName).ToList();

        Assert.All(names, name => Assert.False(string.IsNullOrWhiteSpace(name)));
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TheNamesAnIdentifierCannotCarryAreSpelledOut()
    {
        Assert.Equal("Idée Fixe", AttributeTypeNames.DisplayName(AttributeType.IdeeFixe));
        Assert.Equal("Counterpoint Agents", AttributeTypeNames.DisplayName(AttributeType.CounterpointAgents));
        Assert.Equal("Rhythmic Cells", AttributeTypeNames.DisplayName(AttributeType.RhythmicCells));
        Assert.Equal("Undefined", AttributeTypeNames.DisplayName(AttributeType.Undefined));
        Assert.Equal("Meters", AttributeTypeNames.DisplayName(AttributeType.Meters));
    }
}
