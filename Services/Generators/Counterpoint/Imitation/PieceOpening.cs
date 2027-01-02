using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Suspensions;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Services.Generators.Counterpoint.Imitation;

/// <summary>
/// Ruling C204 thirty-first amendment (2027-01-01): how many voices begin a piece, at the style's
/// shares. Counted in Gesualdo's 107 madrigals of five voices, read as four: one voice alone begins
/// 50 in 100, two 6, three 17, all four 27. The program had 15, 35, 37 and 14, because only the
/// voices that state the first soggetto waited for their entries, and because a voice's rest before
/// its entry in the second section could reach back to the first bar.
/// <para>The number of voices that begin, the voice that leads them and the distances of the others are
/// drawn from the style's weights (<see cref="Drawn"/>); the planner of the points states
/// the first soggetto at those places where it can be sung there, and a voice that does not state it is
/// silent until the place left for it. A piece that ALL VOICES begin has no point of imitation
/// in its first section, and every voice sings from the first bar. A piece that none of the shares takes
/// opens as planned.</para>
/// <para>C204 thirty-second amendment: the degree each voice's first note stands on is drawn with them
/// (<see cref="FirstNotes"/>). Gesualdo's lowest voice begins on the final in 61 of 100 madrigals, the
/// program's in 22: the highest voice, written first, began on any degree, and the final had no place under it.</para>
/// <para>A pure function of the plans, the line and the seed (ruling D78). Places and waits are in
/// minims of the composed bar, two to a given note.</para>
/// </summary>
public static class PieceOpening
{
    public enum Manner { AsPlanned, OneVoiceAlone, TwoVoices, ThreeVoices, AllVoices }

    /// <summary>[DESIGNER] The bars a voice sings at the least, once it has come in, before a rest of a later plan.</summary>
    private const int LeastBarsSung = 3;

    /// <summary>What the style drew for the piece. <paramref name="Together"/>: how many voices begin.
    /// <paramref name="FirstVoice"/>: the voice that leads them, where it can. <paramref name="Minims"/>: when
    /// each of the others comes in, counted from the piece's beginning.</summary>
    public sealed record Places(Manner Manner, int Together, int FirstVoice, IReadOnlyList<int> Minims, FirstNotes? FirstNotes = null);

    /// <summary>C204 thirty-second amendment: the pitch class drawn for each voice's first note, by its slot:
    /// where the voice begins the piece, and where it comes in later; null = none drawn. Those of
    /// voices that begin together belong to one triad with its root in the lowest.</summary>
    public sealed record FirstNotes(IReadOnlyList<int?> Beginning, IReadOnlyList<int?> Later)
    {
        public int? Of(int slot, bool begins) => slot >= 0 && slot < Beginning.Count ? (begins ? Beginning : Later)[slot] : null;
    }

    /// <param name="Manner">How the piece was drawn to open.</param>
    /// <param name="Waits">Per voice, the minims it is silent; 0 for a voice that begins.</param>
    /// <param name="LedByThePoint">A voice that begins leads the first point.</param>
    /// <param name="NotKept">Voices that another plan holds in the first bar, so that they could not be kept silent.</param>
    /// <param name="RestsShortened">Rests of later plans made shorter so that a voice sings in the opening.</param>
    /// <param name="FirstNotes">Per voice, the pitch class drawn for its first note; null where the style names none.</param>
    /// <param name="Stated">Per voice, the pitch class its statement of the first soggetto is planned to begin on; null where it has none.</param>
    public sealed record Tally(Manner Manner, IReadOnlyList<int> Waits, bool LedByThePoint = false, int NotKept = 0, int RestsShortened = 0,
        IReadOnlyList<int?>? FirstNotes = null, IReadOnlyList<int?>? Stated = null);

    public sealed record Result(IReadOnlyList<CadencePlanEntry>? CadencePlans, IReadOnlyList<ImitationPlanEntry>? ImitationPlans,
        IReadOnlyList<SuspensionFigurePlan>? SuspensionFigures, Tally Tally);

    /// <summary>How the seed's piece is to open; null = as planned. <paramref name="slow"/>: the
    /// first section is sung as composed, so that the style's unit (two crotchets as sung) is a minim of
    /// the composed bar; a section sung at half the note values has it as a whole bar.</summary>
    public static Places? Drawn(long seed, ImitationProfile style, IReadOnlyList<FreeVoiceSlotSpec> voices, bool slow, ModeContext? mode = null)
    {
        var shares = new[] { style.OneVoiceBeginsThePieceShare, style.TwoVoicesBeginThePieceShare, style.ThreeVoicesBeginThePieceShare, style.AllVoicesBeginThePieceShare };
        double draw = LineEndingClosePlanner.Roll(seed, 0, 0, 0x2050);
        int manner = 0;
        while (manner < shares.Length && draw >= Math.Max(0, shares[manner])) draw -= Math.Max(0, shares[manner++]);
        if (manner == shares.Length || voices.Count < 2) return null;
        int together = manner == 3 ? voices.Count : Math.Min(manner + 1, voices.Count);
        var downward = Enumerable.Range(0, voices.Count).OrderByDescending(s => voices[s].Window.Lowest + voices[s].Window.Highest).ToList();
        var firstNotes = FirstNotesDrawn(seed, style.VoicesFirstNoteWeights, downward, mode, together);
        if (together == voices.Count) return new Places(Manner.AllVoices, together, -1, Array.Empty<int>(), firstNotes);
        var place = style.VoiceThatBeginsAloneWeights;
        int at = together > 1 ? -1 : DrawnFrom(downward.Select((_, i) => i == 0 ? Math.Max(0, place.HighestVoice)
            : i == downward.Count - 1 ? Math.Max(0, place.LowestVoice)
            : Math.Max(0, place.InnerVoice) / (double)Math.Max(1, downward.Count - 2)).ToArray(), LineEndingClosePlanner.Roll(seed, 0, 1, 0x2050));
        var distances = style.OpeningDistances;
        var minims = new List<int>();
        int time = 0;
        for (int i = together; i < voices.Count; i++)
        {
            var table = i == 1 ? distances.SecondVoice : i == together ? distances.AfterSeveralTogether : i == 2 ? distances.ThirdVoice : distances.LaterVoices;
            int distance = DrawnFrom(table.Select(w => (double)Math.Max(0, w)).ToArray(), LineEndingClosePlanner.Roll(seed, i, 2, 0x2050));
            time += Math.Max(i == together ? 1 : 0, distance < 0 ? 1 : distance) * (slow ? 1 : 2);
            minims.Add(time);
        }
        return new Places((Manner)(manner + 1), together, at < 0 ? -1 : downward[at], minims, firstNotes);
    }

    /// <summary>The degree of each voice's first note, drawn from the style's weights for its place. Where
    /// several voices begin <paramref name="together"/>, they draw from the notes of the triad on the lowest
    /// voice's note, which has a perfect fifth, and where there are enough of them they sing all three of its
    /// notes: so 47 of Gesualdo's 48 madrigals begin that three voices or more begin. Null where the
    /// style has no weights.</summary>
    private static FirstNotes? FirstNotesDrawn(long seed, FirstNoteWeights weights, IReadOnlyList<int> downward, ModeContext? of, int together)
    {
        var lists = new[] { weights.HighestVoice, weights.InnerVoice, weights.LowestVoiceBeginningThePiece, weights.LowestVoiceComingInLater };
        if (of is not { } mode || lists.All(l => l.All(w => w <= 0))) return null;
        // The seven degrees from the final up; of a degree with two forms the higher (B natural).
        var scale = Enumerable.Range(0, 12).Where(k => mode.IsInMode(mode.Finalis + k)
            && !(mode.IsInMode(mode.Finalis + k + 1) && mode.IsInMode(mode.Finalis + k - 1) && mode.IsInMode(mode.Finalis + k + 2))).ToArray();
        if (scale.Length != 7) return null;
        int Above(int a, int b) => (scale[a] - scale[b] + 12) % 12;
        int? PitchClass(int step) => step < 0 ? null : ((mode.Finalis + scale[step]) % 12 + 12) % 12;
        int Step(IReadOnlyList<int> list, int slot, int which, Func<int, bool> may) =>
            DrawnFrom(scale.Select((_, i) => i < list.Count && may(i) ? (double)Math.Max(0, list[i]) : 0).ToArray(), LineEndingClosePlanner.Roll(seed, slot, which, 0x2051));

        var beginning = new int?[downward.Count];
        var later = new int?[downward.Count];
        int lowest = downward[^1], root = -1;
        var unsung = new HashSet<int>();   // the third and the fifth, until a voice has them
        // The lowest voice, the highest, then those between.
        var inTurn = new[] { lowest, downward[0] }.Concat(downward.Skip(1).Take(downward.Count - 2)).Distinct().ToList();
        for (int n = 0; n < inTurn.Count; n++)
        {
            int slot = inTurn[n];
            bool isLowest = slot == lowest;
            var list = slot == downward[0] ? weights.HighestVoice : weights.InnerVoice;
            later[slot] = PitchClass(Step(isLowest ? weights.LowestVoiceComingInLater : list, slot, 1, _ => true));
            int step;
            if (isLowest)
            {
                step = Step(weights.LowestVoiceBeginningThePiece, slot, 0, i => together < 2 || Above((i + 4) % 7, i) == 7);
                root = step;
                if (root >= 0) { unsung.Add((root + 2) % 7); unsung.Add((root + 4) % 7); }
            }
            else
            {
                bool takesWhatIsLeft = together - n <= unsung.Count;
                step = Step(list, slot, 0, i => together < 2 || root < 0 || (takesWhatIsLeft ? unsung.Contains(i) : (i - root + 7) % 7 is 0 or 2 or 4));
                unsung.Remove(step);
            }
            beginning[slot] = PitchClass(step);
        }
        return new FirstNotes(beginning, later);
    }

    /// <summary>The points as the opening leaves them: without the one that would open the piece, where all voices begin it.</summary>
    public static IReadOnlyList<ImitationPlanEntry> PointsFor(Places places, IReadOnlyList<ImitationPlanEntry> points) =>
        places.Manner == Manner.AllVoices && points.Any(p => p.FirstGivenIndex == 0) ? points.Where(p => p.FirstGivenIndex != 0).ToList() : points;

    /// <summary>The plans of the piece with the silences of the voices that come in later.</summary>
    public static Result WithItsSilences(
        IReadOnlyList<VoiceEvent> given,
        IReadOnlyList<(ulong Start, ulong End)> phrases,
        IReadOnlyList<FreeVoiceSlotSpec> voices,
        IReadOnlyList<CadencePlanEntry>? cadencePlans,
        IReadOnlyList<ImitationPlanEntry>? imitationPlans,
        IReadOnlyList<SuspensionFigurePlan>? suspensionFigures,
        IReadOnlyList<ChordalBlockPlan>? chordalBlocks,
        Places places, long seed)
    {
        if (places.Manner == Manner.AllVoices)
        {
            // No voice's rest before a later entry reaches back into its first bars.
            var (all, cut) = RestsAfter(imitationPlans, _ => LeastBarsSung);
            return new(cadencePlans, all, suspensionFigures, new Tally(places.Manner, new int[voices.Count], RestsShortened: cut, FirstNotes: places.FirstNotes?.Beginning));
        }

        // The first given note at which another plan fixes a note or a rhythm of each voice. A voice sings
        // a bar at the least before it; a voice no plan holds in the first section may be silent through it.
        int last = LastOfTheFirstSection(given, phrases);
        var heldFrom = Enumerable.Repeat(last + 2, voices.Count).ToArray();
        void Held(int slot, int g) { if (slot >= 0 && slot < heldFrom.Length && g >= 0) heldFrom[slot] = Math.Min(heldFrom[slot], g); }
        foreach (var vp in (cadencePlans ?? Array.Empty<CadencePlanEntry>()).SelectMany(c => c.Voices))
        {
            foreach (var shape in vp.Shapes) Held(vp.Slot, shape.GivenIndex);
            foreach (var pin in vp.Pins) Held(vp.Slot, pin.GivenIndex);
        }
        foreach (var block in chordalBlocks ?? Array.Empty<ChordalBlockPlan>())
            for (int slot = 0; slot < voices.Count; slot++) Held(slot, block.FirstGivenIndex);
        foreach (var entry in (imitationPlans ?? Array.Empty<ImitationPlanEntry>()).Where(p => p.FirstGivenIndex > 0).SelectMany(p => p.Entries))
        {
            foreach (var shape in entry.Shapes) Held(entry.Slot, shape.GivenIndex);
            foreach (var pin in entry.Pins) Held(entry.Slot, pin.GivenIndex);
        }
        int LongestOf(int slot) => voices[slot].Species != SpeciesLevel.Florid ? 0 : Math.Max(0, 2 * (heldFrom[slot] - 1));

        // A voice with an entry in the point is silent until it enters, as the planner left it, and has the place nearest to it.
        var entryOf = new Dictionary<int, ImitationEntry>();
        foreach (var entry in imitationPlans?.FirstOrDefault(p => p.FirstGivenIndex == 0)?.Entries ?? Array.Empty<ImitationEntry>()) entryOf.TryAdd(entry.Slot, entry);
        static int PlaceOf(ImitationEntry e) => 2 * e.EntryGivenIndex + (e.EntryAtBarMiddle ? 1 : 0);
        var waits = new int[voices.Count];
        var left = places.Minims.ToList();
        foreach (var entry in entryOf.Values.Where(e => PlaceOf(e) > 0).OrderBy(PlaceOf))
        {
            waits[entry.Slot] = PlaceOf(entry);
            if (left.Count > 0) left.Remove(left.OrderBy(t => Math.Abs(t - PlaceOf(entry))).ThenBy(t => t).First());
        }
        bool led = entryOf.Values.Any(e => PlaceOf(e) == 0);

        // The places left are dealt out by lot, the longest first, each to a voice that can be silent so
        // long; the voices that get none begin the piece.
        var open = Enumerable.Range(0, voices.Count).Where(s => !entryOf.ContainsKey(s))
            .OrderBy(s => !led && s == places.FirstVoice ? 2 : LineEndingClosePlanner.Roll(seed, 0, s + 3, 0x2050)).ToList();
        var rests = new List<CadenceVoicePlan>();
        int notKept = 0;
        foreach (int place in left.OrderByDescending(t => t))
        {
            var able = open.Where(s => led || s != places.FirstVoice).ToList();
            if (able.Count == 0) { notKept++; continue; }
            int slot = able.Where(s => LongestOf(s) >= place).DefaultIfEmpty(-1).First();
            if (slot < 0) slot = able.OrderByDescending(LongestOf).First();
            open.Remove(slot);
            int wait = Math.Min(place, LongestOf(slot));
            if (wait < 1) { notKept++; continue; }
            waits[slot] = wait;
            // Whole bars of silence, and where the voice comes in at the middle of a bar, that bar's first half.
            rests.Add(new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                wait % 2 == 1 ? new[] { new PlannedShape(wait / 2, GivenNoteRhythm.RestThenNote) } : Array.Empty<PlannedShape>(),
                Array.Empty<PlannedPitch>(), RestGiven: wait < 2 ? null : Enumerable.Range(0, wait / 2).ToList()));
        }

        var (points, shortened) = RestsAfter(imitationPlans, slot => waits[slot] == 0 ? LeastBarsSung : (waits[slot] + 1) / 2 + LeastBarsSung);
        var cadences = (cadencePlans ?? Array.Empty<CadencePlanEntry>()).ToList();
        if (rests.Count > 0)
            cadences.Add(new CadencePlanEntry(0, CadenceGrade.Weakened, given[last].Pitch, rests, LineEnding: true));
        // No suspension is planned with a voice that is silent there.
        bool Silent(int slot, int g) => slot >= 0 && slot < waits.Length && 2 * g < waits[slot];
        var figures = suspensionFigures?.Where(f => !Silent(f.HeldSlot, f.GivenIndex - 1) && !Silent(f.StrikerSlot, f.GivenIndex - 1)).ToList();
        return new Result(cadences, points, figures, new Tally(places.Manner, waits, led, notKept, shortened,
            places.FirstNotes is { } notes ? Enumerable.Range(0, voices.Count).Select(s => notes.Of(s, waits[s] == 0)).ToArray() : null,
            Enumerable.Range(0, voices.Count).Select(s => entryOf.TryGetValue(s, out var e) && e.Pins.Count > 0
                ? (int?)(e.Pins.OrderBy(pin => pin.GivenIndex).ThenBy(pin => pin.AttackOrdinal).First().Pitch % 12) : null).ToArray()));
    }

    /// <summary>The rests before the entries of the later points, none of them beginning before the given
    /// note named for its voice; a rest that has no bar left after that stands as it is.</summary>
    private static (IReadOnlyList<ImitationPlanEntry>? Points, int Shortened) RestsAfter(IReadOnlyList<ImitationPlanEntry>? points, Func<int, int> earliest)
    {
        if (points is null) return (null, 0);
        int shortened = 0;
        var seen = new HashSet<int>();
        var result = points.OrderBy(p => p.FirstGivenIndex).Select(p => p.FirstGivenIndex == 0 ? p : p with
        {
            Entries = p.Entries.Select(e =>
            {
                // Only the first of a voice's entries after the opening can reach back into it.
                if (!seen.Add(e.Slot) || e.RestMinims < 0) return e;
                int from = e.RestFromGivenIndex(p.FirstGivenIndex), least = earliest(e.Slot);
                if (from >= least || e.EntryGivenIndex <= least) return e;
                shortened++;
                return e with { RestMinims = 2 * (e.EntryGivenIndex - least) + (e.EntryAtBarMiddle ? 1 : 0) };
            }).ToList(),
        }).ToList();
        return shortened == 0 ? (points, 0) : (result, shortened);
    }

    private static int LastOfTheFirstSection(IReadOnlyList<VoiceEvent> given, IReadOnlyList<(ulong Start, ulong End)> phrases)
    {
        int last = -1;
        for (int g = 0; g < given.Count; g++)
            if (phrases.Count < 2 || given[g].StartChronons < (long)phrases[1].Start) last = g;
        return last;
    }

    /// <summary>The place of a draw in a list of weights; -1 where every weight is 0.</summary>
    private static int DrawnFrom(IReadOnlyList<double> weights, double draw)
    {
        double sum = weights.Sum();
        if (sum <= 0) return -1;
        double at = draw * sum;
        for (int i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0) continue;
            if (at < weights[i]) return i;
            at -= weights[i];
        }
        return weights.Count - 1;
    }
}
