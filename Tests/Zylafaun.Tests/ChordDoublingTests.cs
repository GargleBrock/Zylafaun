using Xunit;
using Zylafaun.Services.Chords;

namespace Zylafaun.Tests;

/// <summary>
/// D178, the doubling direction — his staff-fit rule of 2026-08-15: the + key's added
/// note goes above the top or below the bottom, whichever seats the enlarged chord best
/// on the staff its pitches fit — fewest ledger lines, balanced above and below, closest
/// to center. These pin the rule's behavior on the plain cases so a rework of the scoring
/// cannot silently flip directions.
/// </summary>
public class ChordDoublingTests
{
    [Fact]
    public void ATrebleSeatedTriadDoublesUpward()
    {
        // C4 E4 G4 sits on the treble staff; the C above (C5) costs no ledger lines,
        // while a G3 below would cost two. New soprano note.
        Assert.Equal(72, ChordDoubling.Choose(new[] { 60, 64, 67 }));
    }

    [Fact]
    public void ABassSeatedTriadDoublesDownward()
    {
        // C3 E3 G3 sits wholly on the bass staff; the G below (G2) is the staff's own
        // bottom line and costs nothing, while a C4 above costs a ledger line. New bass
        // note.
        Assert.Equal(43, ChordDoubling.Choose(new[] { 48, 52, 55 }));
    }

    [Fact]
    public void AChordBetweenTheStavesGoesWhereTheLedgersAreFewest()
    {
        // E3 G3 C4 straddles: on the bass staff a C3 below completes it with one ledger
        // line in total, where an E4 above would need three on its best staff.
        Assert.Equal(48, ChordDoubling.Choose(new[] { 52, 55, 60 }));
    }

    [Fact]
    public void SuccessivePressesWalkTheChordsOwnTonesUpTheTrebleStaff()
    {
        // C4 E4 G4 + C5 already added: the next doubling is the E5 within the staff,
        // not a plunge to G3.
        Assert.Equal(76, ChordDoubling.Choose(new[] { 60, 64, 67, 72 }));
    }

    [Fact]
    public void AnEmptyChordHasNoDoubling()
    {
        Assert.Null(ChordDoubling.Choose(System.Array.Empty<int>()));
    }

    [Fact]
    public void TheChosenPitchClassIsAlwaysOneTheChordHolds()
    {
        int? chosen = ChordDoubling.Choose(new[] { 61, 65, 68 }); // C#4 F4 G#4
        Assert.NotNull(chosen);
        Assert.Contains(((chosen!.Value % 12) + 12) % 12, new[] { 1, 5, 8 });
    }
}
