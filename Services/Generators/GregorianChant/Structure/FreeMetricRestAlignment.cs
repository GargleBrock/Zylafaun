using Zylafaun.Models;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Where a Free Metric rest ends. D441 (his order 2026-11-04) began it: "whenever it gets to a
/// rest, the rest should try to end on a beat line and if ever possible, the bar line"; its
/// first amendment (2026-11-08) let every rest grow by at most one beat. D486 (his order
/// 2026-11-10, at measure 16 of a generated piece) replaces both:
/// <list type="number">
/// <item>Every Free Metric rest ENDS ON A CROTCHET LINE; a bar line counts as one. (A "crotchet
/// line" is a beat line of the time signature: a crotchet in 4/4 and 3/4; in 6/8, 9/8 and 12/8
/// the dotted crotchet the beat has been since D441.)</item>
/// <item>Normally the rest is LENGTHENED to the nearest such line ahead of its end (always less
/// than a beat away). A rest already ending on one is left as it is.</item>
/// <item>If a crotchet line lies BEHIND the rest's end by a sixteenth or less, and the note the
/// rest follows is a crotchet or longer, the rest keeps its length and MOVES BACK onto that
/// line: the note before it ends that much sooner (his "(b)").</item>
/// <item>A rest set as a CROTCHET whose end stands LESS THAN A QUAVER before the bar line is
/// lengthened to the bar line, never moved back (his correction of the same morning: "If the
/// rest is a crochet and it's less than a quaver from the barline, it should extend to the
/// barline"). Where the beat is a crotchet or longer this is what point 2 does anyway; it
/// decides only where the beat is a quaver (5/8, 3/8), where it wins over moving back.</item>
/// </list>
/// The piece's LAST note is lengthened to the end of its bar (D441 first amendment,
/// <see cref="ToBarLine"/>, applied by <c>ChantMelodyGenerator.ProcessAndEmitAll</c>). Breath
/// marks — the time a note gives up inside its own length — are not rests in this sense and
/// are never moved (ruling 2026-08-13).
/// </summary>
public static class FreeMetricRestAlignment
{
    private const ulong Crotchet = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
    private const ulong Sixteenth = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
    private const ulong Quaver = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

    /// <summary>Where a rest goes: <see cref="PullBack"/> chronons earlier than it was to begin
    /// (taken from the end of the note before it; 0 when it does not move), and its
    /// <see cref="Length"/> from there.</summary>
    public readonly record struct RestPlacement(ulong PullBack, ulong Length);

    /// <summary>
    /// The placement of a rest of <paramref name="length"/> chronons that would begin at
    /// <paramref name="startChronon"/> on the piece's timeline (bar lines at every multiple of
    /// <paramref name="barChronons"/> from 0, crotchet lines at every multiple of
    /// <paramref name="beatChronons"/>), after a note of <paramref name="precedingNoteLength"/>
    /// chronons (the whole note, a tie chain counted whole; 0 when the note cannot be
    /// shortened, which rules out moving back).
    /// </summary>
    public static RestPlacement Place(
        ulong startChronon, ulong length, ulong precedingNoteLength, ulong barChronons, ulong beatChronons)
    {
        if (barChronons == 0 || beatChronons == 0)
            return new RestPlacement(0, length);

        ulong end = startChronon + length;

        // Point 4: a crotchet rest less than a quaver before the bar line runs to it.
        if (length == Crotchet)
        {
            ulong toBar = ToBarLine(end, barChronons);
            if (toBar > 0 && toBar < Quaver)
                return new RestPlacement(0, length + toBar);
        }

        ulong past = end % beatChronons;
        if (past == 0)
            return new RestPlacement(0, length);                       // point 2: on a line, stays
        if (past <= Sixteenth && precedingNoteLength >= Crotchet && precedingNoteLength > past
            && startChronon >= past)
            return new RestPlacement(past, length);                    // point 3: moves back
        return new RestPlacement(0, length + beatChronons - past);     // point 2: to the next line
    }

    /// <summary>Chronons from <paramref name="chronon"/> to the next bar line (0 when it is on
    /// one) — how far the piece's last note is lengthened (D441 first amendment).</summary>
    public static ulong ToBarLine(ulong chronon, ulong barChronons) =>
        barChronons == 0 ? 0 : (barChronons - chronon % barChronons) % barChronons;
}
