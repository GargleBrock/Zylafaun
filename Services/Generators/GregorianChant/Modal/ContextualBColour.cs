using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// D236 first amendment (his rule 2026-11-23: "it has to be decided based on context. If there's
/// an E natural nearby, you wouldn't want to have a flat, but if there's an F nearby, you
/// would"; built at his "1. Build it as trialed"): a B's colour decided by what stands near it,
/// across word boundaries. <see cref="ModalColorPass"/> colours a word's B's one word at a time;
/// after a unit's words are all generated this pass reads every B again with
/// <see cref="ModalColorOptions.NearbyNotes"/> notes on each side in view, across words and rests:
/// <list type="bullet">
///   <item>the E a tritone from B-flat (a fifth below or a fourth above) near: natural;</item>
///   <item>the F a tritone from B natural (a fourth below or a fifth above) near: flat;</item>
///   <item>both: the nearer decides; equally near, or neither: the colour the word's own pass
///         gave (the mode's own B unless one of that pass's rules reached it);</item>
///   <item>B's on one pitch that follow one another directly are decided together, from what
///         stands around the whole run, so they always agree — a B-flat never stands beside a B
///         natural; with neither near, the run takes its first B's colour.</item>
/// </list>
/// In every church mode, the B-flat modes (1, 2, 5, 6) included: there a B beside an E is now
/// natural.
/// <para>D236 second amendment (his "1, build it" 2026-11-24, trial (d)), modes 1 and 2 only:</para>
/// <list type="bullet">
///   <item>a B below the final is natural (<see cref="ModalColorOptions.LowBNatural"/>), unless
///         the F a tritone from it is the nearer partner within reach (then flat, as above);</item>
///   <item>a B above the final with neither partner within reach: the E or F up to
///         <see cref="ModalColorOptions.LineNotes"/> notes away decides; with neither there,
///         the shape of the line does — a higher note within those notes makes it natural, the
///         B the highest makes it flat (<see cref="ModalColorOptions.BWithNeitherNearByLine"/>);</item>
///   <item>B's on one pitch with one note between them are decided together like a run
///         (<see cref="ModalColorOptions.BsOneNoteApartAgree"/>).</item>
/// </list>
/// <para>D236 fourth amendment (his "1, build it" 2026-12-11), every mode: B's on one pitch with
/// one or two notes between them are decided together like a run
/// (<see cref="ModalColorOptions.BsTwoNotesApartAgree"/>), so a B-flat and a B natural are never
/// sung within three notes of each other.</para>
/// <para>D236 third amendment (2026-11-25): in modes 1 and 2 the scale itself gives the B below
/// the final as natural (<see cref="ModalColorOptions.LowBNaturalInScale"/>), so an adjustment is
/// read against the scale's colour at each B's own register: 0 is natural below the final and
/// flat above it.</para>
/// <para>D575 (his "1, build it" 2026-12-12), modes 1, 5 and 6, antiphons only, when
/// <see cref="ModalColorOptions.SomeAntiphonsWithoutBFlat"/> is on: a share of the antiphons
/// sing no B-flat of their own — a B with neither partner within reach is natural there.</para>
/// Writes each changed word's <see cref="Models.ChantSchematic.SemitoneAdjustments"/>;
/// never touches a degree. Off when <see cref="ModalColorOptions.DecideBByNearbyEOrF"/> is false.
/// </summary>
public static class ContextualBColour
{
    /// <summary>The B's degree above the final (0 to 6) for a church mode, or -1.</summary>
    private static int BDegree(int mode) => mode switch
    {
        1 or 2 => 5,   // final D: D E F G A B
        3 or 4 => 4,   // final E: E F G A B
        5 or 6 => 3,   // final F: F G A B
        7 or 8 => 2,   // final G: G A B
        9 => 1,        // final A: A B
        _ => -1
    };

    /// <summary>Semitones from the final up to B natural.</summary>
    private static int NaturalBSemitones(int mode) => mode switch
    {
        1 or 2 => 9, 3 or 4 => 7, 5 or 6 => 6, 7 or 8 => 4, 9 => 2, _ => 0
    };

    /// <summary>Decides every B of every unit again (see the class summary), in place, under
    /// <see cref="ModalColorOptions.Current"/>.</summary>
    public static void Apply(List<ChantMelodyGenerator.ChantUnitResult> units)
        => Apply(units, ModalColorOptions.Current);

    /// <summary>Decides every B of every unit again (see the class summary), in place.</summary>
    public static void Apply(List<ChantMelodyGenerator.ChantUnitResult> units, ModalColorOptions options)
    {
        if (units is null) throw new ArgumentNullException(nameof(units));
        options ??= ModalColorOptions.Default;
        if (!options.DecideBByNearbyEOrF) return;
        foreach (var u in units) ApplyToUnit(u, options);
    }

    /// <summary>
    /// D575: whether an antiphon of <paramref name="mode"/> with these notes is one of the share
    /// (<paramref name="shareByMode"/>) that sing no B-flat of their own. Read off the notes
    /// themselves (a hash of the degrees in order), so the same notes always answer the same and
    /// no number is taken from any random stream.
    /// </summary>
    internal static bool SingsNoBFlatOfItsOwn(
        int mode, IReadOnlyList<(int W, int N, int Deg)> notes, ImmutableArray<double> shareByMode)
    {
        if (shareByMode.IsDefaultOrEmpty || mode < 0 || mode >= shareByMode.Length) return false;
        double share = shareByMode[mode];
        if (!(share > 0)) return false;
        uint h = 2166136261;
        foreach (var x in notes) { h ^= (uint)(x.Deg + 64); h *= 16777619; }
        h ^= h >> 15; h *= 2246822519; h ^= h >> 13;
        return (h % 100000) / 100000.0 < share;
    }

    private static void ApplyToUnit(ChantMelodyGenerator.ChantUnitResult u, ModalColorOptions options)
    {
        int bDeg = BDegree(u.Mode);
        if (bDeg < 0) return;
        var contract = ModalContract.Get(u.Mode);
        // The scale's own colour at a B's register (D236 third amendment: in modes 1 and 2 the B
        // below the final is natural in the scale, the B above it flat).
        bool BakedFlatAt(int deg) => ((contract.DegreeToSemitone(deg) % 12) + 12) % 12 == NaturalBSemitones(u.Mode) - 1;
        int reach = Math.Max(1, options.NearbyNotes);
        // D236 second amendment: modes 1 and 2 only (the modes its trial measured).
        bool modes12 = u.Mode is 1 or 2;
        bool lowBNatural = modes12 && options.LowBNatural;
        bool byLine = modes12 && options.BWithNeitherNearByLine;
        // D236 fourth amendment: in every mode, B's one or two notes apart are decided together.
        bool twoApart = options.BsTwoNotesApartAgree;
        bool oneApart = (modes12 && options.BsOneNoteApartAgree) || twoApart;
        int line = Math.Max(reach, options.LineNotes);

        // Every sung note of the unit, in order: (word, note in word, degree).
        var notes = new List<(int W, int N, int Deg)>();
        var adj = new Dictionary<int, int[]>();
        for (int w = 0; w < u.Words.Count; w++)
        {
            var word = u.Words[w];
            if (word.IsRest) continue;
            var d = word.Schematic.Degrees;
            if (d.IsDefaultOrEmpty) continue;
            var a = word.Schematic.SemitoneAdjustments;
            adj[w] = !a.IsDefaultOrEmpty && a.Length == d.Length ? a.ToArray() : new int[d.Length];
            for (int n = 0; n < d.Length; n++) notes.Add((w, n, d[n]));
        }

        // D575: a share of the antiphons of modes 1, 5 and 6 sing no B-flat of their own.
        bool noFlatOfItsOwn = options.SomeAntiphonsWithoutBFlat
            && u.Genre == Structure.ChantLevelKind.Antiphon
            && SingsNoBFlatOfItsOwn(u.Mode, notes, options.AntiphonsWithoutBFlatShareByMode);

        bool IsB(int deg) => (((deg - bDeg) % 7) + 7) % 7 == 0;
        bool FlatNow((int W, int N, int Deg) x) => BakedFlatAt(x.Deg) ? adj[x.W][x.N] == 0 : adj[x.W][x.N] < 0;

        var changed = new HashSet<int>();
        int k = 0;
        while (k < notes.Count)
        {
            if (!IsB(notes[k].Deg)) { k++; continue; }
            int deg = notes[k].Deg;
            // The B's decided together: those that follow one another directly, (second
            // amendment) those with one note between them, and (fourth amendment) two.
            int first = k, last = k;
            while (true)
            {
                if (last + 1 < notes.Count && notes[last + 1].Deg == deg) { last++; continue; }
                if (oneApart && last + 2 < notes.Count && notes[last + 2].Deg == deg) { last += 2; continue; }
                if (twoApart && last + 3 < notes.Count && notes[last + 3].Deg == deg) { last += 3; continue; }
                break;
            }
            var members = new List<int>();
            for (int j = first; j <= last; j++) if (notes[j].Deg == deg) members.Add(j);
            int Dist(int j)
            {
                int best = int.MaxValue;
                foreach (int m in members) best = Math.Min(best, Math.Abs(m - j));
                return best;
            }

            // The nearest E and F a tritone from this B, within `limit` notes of the group.
            (int F, int E) Nearest(int limit)
            {
                int f = int.MaxValue, e = int.MaxValue;
                for (int j = Math.Max(0, first - limit); j <= Math.Min(notes.Count - 1, last + limit); j++)
                {
                    if (notes[j].Deg == deg && j >= first && j <= last) continue;
                    int dist = Dist(j);
                    if (dist > limit) continue;
                    int dd = notes[j].Deg - deg;
                    if (dd == -3 || dd == 4) f = Math.Min(f, dist);   // F: a tritone from B natural
                    if (dd == -4 || dd == 3) e = Math.Min(e, dist);   // E: a tritone from B-flat
                }
                return (f, e);
            }

            var (nearF, nearE) = Nearest(reach);
            bool flat;
            if (nearF < nearE) flat = true;
            else if (nearE < nearF) flat = false;
            else if (lowBNatural && deg < 0) flat = false;               // below the final
            else if (noFlatOfItsOwn && nearF == int.MaxValue) flat = false; // D575: neither near
            else if (byLine && nearF == int.MaxValue)
            {
                var (farF, farE) = Nearest(line);
                if (farF < farE) flat = true;
                else if (farE < farF) flat = false;
                else
                {
                    bool higher = false;
                    for (int j = Math.Max(0, first - line); j <= Math.Min(notes.Count - 1, last + line); j++)
                        if (notes[j].Deg > deg && Dist(j) <= line) higher = true;
                    flat = !higher;                                       // the top of the line: flat
                }
            }
            else flat = FlatNow(notes[first]);

            int want = BakedFlatAt(deg) ? (flat ? 0 : 1) : (flat ? -1 : 0);
            foreach (int j in members)
            {
                var x = notes[j];
                if (adj[x.W][x.N] != want) { adj[x.W][x.N] = want; changed.Add(x.W); }
            }
            k = last + 1;
        }

        foreach (int w in changed)
        {
            var word = u.Words[w];
            var arr = adj[w];
            var schematic = word.Schematic with
            {
                SemitoneAdjustments = arr.All(v => v == 0) ? ImmutableArray<int>.Empty : ImmutableArray.Create(arr)
            };
            u.Words[w] = word with { Schematic = schematic };
        }
    }
}
