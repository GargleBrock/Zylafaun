using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>One word asked of the profile: its tables and fill context, and what the caller
/// already knows about it. Degrees from the final.</summary>
public sealed record ProfileWordRequest
{
    public required WordMorphologyRowTables Tables { get; init; }
    public required HeldFillContext Context { get; init; }

    /// <summary>The word's note count when the caller decides it; null draws it from the
    /// note-count table.</summary>
    public int? NoteCount { get; init; }

    /// <summary>The note just before the word in its melody; null where none is known (the
    /// melody's first word), and the join table then does not act.</summary>
    public int? PreviousNote { get; init; }

    /// <summary>D512: the move into <see cref="PreviousNote"/> as the phrase sounded it; null
    /// where none (the phrase's first note).</summary>
    public int? MoveBefore { get; init; }

    /// <summary>D512: true inside a phrase — the join move from <see cref="PreviousNote"/> is
    /// drawn first (<see cref="ProfileWordGenerator.JoinWeight"/>) and the word is made from the
    /// first note it gives. False keeps the older weighing (entry table times join table).</summary>
    public bool JoinFromCorpus { get; init; }

    /// <summary>A last note the caller fixes (a cell's join); null draws it from the exit table.</summary>
    public int? EndNote { get; init; }

    /// <summary>The note an exit table counted from ANOTHER word is counted from (the
    /// antiphon's opening note, for the psalm-tone ending); null leaves such an exit free.</summary>
    public int? ExitAnchorNote { get; init; }

    /// <summary>The user's cells for this word's kind and mode, as figures
    /// (<see cref="ClosingFigures.UserCellsFor"/>); a cadence word draws from them with the
    /// chance its tables' slider gives. Empty: none.</summary>
    public ImmutableArray<WordMorphologyFigure> UserCells { get; init; } = [];

    /// <summary>The word's last notes, given whole; empty lets a cadence word draw its own
    /// closing figure (ninety-third amendment).</summary>
    public ImmutableArray<int> FixedEnding { get; init; } = [];

    /// <summary>Ninety-seventh amendment: the mode's register as the antiphons sing it — how far
    /// a word reaches from its first note, and the move into it from the previous note; null
    /// leaves both to the other tables, as before.</summary>
    public WordRegister? Register { get; init; }

    /// <summary>D294 hundred-and-third amendment: the kind of the word after this one in its
    /// melody; null where none is known. An ordinary word (Body) followed by the closing word
    /// draws its last note first by it (<see cref="ProfileWordGenerator.Generate"/>).</summary>
    public Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind? NextWordKind { get; init; }

    /// <summary>D512 second amendment: for a word opening a phrase (not the antiphon's first), the
    /// kind of the word sounded just before it; null for any other word, or with the switch
    /// <see cref="WordRegisterOptions.JoinAfterCadenceWords"/> off. After a closing or medial
    /// cadence word the join move is weighed by <see cref="CadenceWordJoinMoves"/>.</summary>
    public Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind? OpensPhraseAfter { get; init; }

    /// <summary>D462 third and fourth amendments: the syllable model, when the suite makes its words
    /// with their syllables and the library holds syllable tables; null makes the word without
    /// syllables, as before (<see cref="HeldWordFill"/>).</summary>
    public WordSyllableModel? Syllables { get; init; }

    /// <summary>The word's syllable plan when the caller has drawn it (a closing word draws it
    /// before its figure); null draws it from <see cref="Syllables"/> once the note count is known.</summary>
    public SyllablePlan? SyllablePlan { get; init; }

    /// <summary>What each note of <see cref="FixedEnding"/> begins, when given (a Gregorian
    /// figure's layout on the last syllables, or a user's cell that says its syllables, whose notes inside
    /// a syllable are given as <see cref="NeumeContext.InsideSyllable"/>); empty: drawn with the fill.</summary>
    public ImmutableArray<int> FixedEndingBegins { get; init; } = [];

    /// <summary>D574: whether the join into the word is weighed, and the word made again, by the
    /// weights of its F-and-B figures (<see cref="FAndBFigures"/>; modes 3, 4, 7 and 8 only). Set from
    /// the suite's switch (<see cref="WordMorphologySettings.FAndBAsInTheAntiphons"/>); false in a bare
    /// request.</summary>
    public bool FAndBAsInTheAntiphons { get; init; }
}

/// <summary>A word made from the profile, with the outline it was drawn to.</summary>
public sealed record ProfileWord(ImmutableArray<int> Degrees, DrawnWordOutline Outline)
{
    /// <summary>The closing figure the word ends with, as drawn (its last notes, or for a
    /// word shorter than the figure the figure's last notes); empty for a word with none.</summary>
    public ImmutableArray<int> ClosingFigure { get; init; } = [];

    /// <summary>Whether the closing figure came from the user's cells rather than the
    /// Gregorian figures.</summary>
    public bool FigureFromUserCells { get; init; }

    /// <summary>D462 third and fourth amendments: what each note begins
    /// (<see cref="NeumeContext.BeginsSyllable"/>, <see cref="NeumeContext.BeginsNeume"/>,
    /// <see cref="NeumeContext.BeginsNothing"/>), for a word made with its syllables; empty otherwise.</summary>
    public ImmutableArray<int> Begins { get; init; } = [];

    /// <summary>The word's syllable plan (its syllable count and accent), for a word made with its
    /// syllables; null otherwise.</summary>
    public SyllablePlan? Syllables { get; init; }
}

/// <summary>
/// A WORD FROM THE PROFILE (D294 seventy-second to eighty-first amendments; the plan's
/// "THE RECORD AS RULED" (2)–(4)): the note count, then the range from its length band's
/// table, then the contour from its range group's table, then the apex third from its
/// contour class's table; then the first and last notes placed together from the entry
/// and exit tables, the pairs that clash with the drawn shape removed and the rest weighted
/// by the join from the previous word's last note (seventy-fifth); then the held fill
/// (<see cref="HeldWordFill"/>). An outline no line can fill is not kept: its first and
/// last notes are drawn again from the pairs left, then the whole shape again.
/// <para>D294 hundred-and-fourth amendment: an ORDINARY word (the Body row) is made in another
/// order — first note, note count, then its reach below and above the first note as the
/// antiphons' ordinary words from that note reach, then contour, apex third and last note inside
/// it (<see cref="MakeReachFirst"/>); the order above stays for every other word, for an ordinary
/// word that cannot be made so, and behind the switch
/// <see cref="WordRegisterOptions.OrdinaryWordReachFirst"/>.</para>
/// </summary>
public static class ProfileWordGenerator
{
    /// <summary>How many shapes are drawn before the word is given up; [DESIGNER].</summary>
    public const int ShapeRedraws = 12;

    /// <summary>How many first-and-last-note pairs one shape tries before it is drawn
    /// again; [DESIGNER].</summary>
    public const int PlacementTries = 8;

    /// <summary>The entry and exit anchors the library names (<see cref="WordMorphologyLibraryRow"/>).</summary>
    public const string AnchorFinal = "final";
    public const string AnchorTenorAxis = "tenor axis";
    public const string AnchorOwnLanding = "own landing";
    public const string AnchorPsalmToneTenor = "psalm-tone tenor";
    public const string AnchorAntiphonOpening = "antiphon's opening note";

    /// <summary>The word, or null when no outline drawn could be filled. The join weighs the
    /// first note while any drawn shape allows it; when none does — a thin kind's join table
    /// holds no value reaching from the previous note — the shapes are drawn again without
    /// it, the seam's fifth and tritone limits kept.</summary>
    public static ProfileWord? Generate(ProfileWordRequest request, Random rng)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(rng);
        if (request.FixedEnding.IsDefaultOrEmpty && ClosingFigures.IsCadenceRow(request.Tables.Kind)
            && (request.Tables.ClosingFigures.Length > 0 || request.UserCells.Length > 0))
            return GenerateCadence(request, rng);
        // D294 hundred-and-third amendment: an ordinary word followed by the closing word draws
        // its last note first, from the antiphons' ordinary words before a closing word
        // (Grammar.BodyWordLastNotes, D532, as the walker's), and is made to end on it; a word
        // that cannot end there is made as before.
        if (LastNoteBeforeTheClosingWord(request, rng) is int drawnLast
            && GenerateHeld(request with { EndNote = drawnLast }, rng) is { } aimed)
            return aimed;
        return GenerateHeld(request, rng);
    }

    /// <summary>D294 hundred-and-third amendment: for an ordinary word (Body) followed by the
    /// closing word (Termination), whose last note the caller has not fixed, a last note drawn by
    /// the antiphons' ordinary words before a closing word, in its mode; null for any other word,
    /// and then nothing is drawn from <paramref name="rng"/>.</summary>
    internal static int? LastNoteBeforeTheClosingWord(ProfileWordRequest request, Random rng)
    {
        if (request.NextWordKind != Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Termination
            || request.Tables.Kind != nameof(Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Body)
            || request.EndNote is not null || !request.FixedEnding.IsDefaultOrEmpty)
            return null;
        return BodyWordLastNotes.DrawBefore(request.Context.Contract.Mode,
            Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Termination, rng);
    }

    /// <summary>The held word: shape, first and last notes, fill — its last notes held to
    /// <see cref="ProfileWordRequest.FixedEnding"/> when one is given.</summary>
    private static ProfileWord? GenerateHeld(ProfileWordRequest request, Random rng)
    {
        var ending = request.FixedEnding.IsDefaultOrEmpty ? ImmutableArray<int>.Empty : request.FixedEnding;

        // D512: inside a phrase the join move is drawn first — the row's own join table,
        // re-weighted by the move into the note before as the whole corpus re-weights it — among
        // the first notes the entry and exit tables allow; the word is then made from that first
        // note. A move no shape can be made from is set aside and another drawn; when none can,
        // the older weighing below makes the word.
        if (request.JoinFromCorpus && request.PreviousNote is int prev)
        {
            var all = Ends(request, useJoin: false);
            var moves = all.Select(p => p.Start - prev).Distinct().ToList();
            while (moves.Count > 0)
            {
                // Ninety-seventh amendment: the move as the antiphons move on from this note.
                // D512 second amendment: a word opening a phrase after a cadence word moves as the
                // antiphons' words move on from that kind of cadence word, from that note.
                // D574: any other join is also weighed by the F-and-B figure it would sing with the
                // two notes before it.
                if (WordJoinMoves.Draw(moves, request.MoveBefore, rng,
                        m => CadenceWordJoinMoves.Weight(request.Context.Contract.Mode, request.OpensPhraseAfter, prev, m)
                            ?? JoinWeight(request.Tables, request.MoveBefore, m) * (request.Register?.JoinFactor(prev, m) ?? 1)
                                * (request.FAndBAsInTheAntiphons
                                    ? FAndBFigures.Weight(request.Context.Contract.Mode, prev - request.MoveBefore, prev, prev + m)
                                    : 1)) is not int move)
                    break;
                moves.Remove(move);
                var ends = all.Where(p => p.Start == prev + move).ToList();
                if (MakeFrom(request, rng, ends, ending) is { } word) return word;
            }
        }

        foreach (bool useJoin in new[] { true, false })
        {
            if (!useJoin && request.PreviousNote is null) break;
            var ends = Ends(request, useJoin);
            if (ends.Count == 0) continue;
            if (MakeFrom(request, rng, ends, ending) is { } word) return word;
        }
        return null;
    }

    /// <summary>A word from the first-and-last-note pairs <paramref name="ends"/>
    /// (<see cref="MakeOnce"/>). D574: while <see cref="ProfileWordRequest.FAndBAsInTheAntiphons"/> is on,
    /// a word holding F-and-B figures is made again by the chance their weights give
    /// (<see cref="FAndBFigures.Keeps"/>), at most <see cref="FAndBFigures.Makings"/> makings in all, the
    /// last one kept.</summary>
    private static ProfileWord? MakeFrom(ProfileWordRequest request, Random rng,
        List<(int Start, int End, double Weight)> ends, ImmutableArray<int> ending)
    {
        if (!request.FAndBAsInTheAntiphons) return MakeOnce(request, rng, ends, ending);
        ProfileWord? last = null;
        for (int making = 0; making < FAndBFigures.Makings; making++)
        {
            last = MakeOnce(request, rng, ends, ending);
            if (last is null || FAndBFigures.Keeps(request.Context.Contract.Mode, request.PreviousNote, last.Degrees, rng))
                return last;
        }
        return last;
    }

    /// <summary>One making of a word from the first-and-last-note pairs <paramref name="ends"/>: a
    /// shape drawn, the pairs that fit it tried in proportion to their weights, the shape drawn again
    /// up to <see cref="ShapeRedraws"/> times.</summary>
    private static ProfileWord? MakeOnce(ProfileWordRequest request, Random rng,
        List<(int Start, int End, double Weight)> ends, ImmutableArray<int> ending)
    {
        // D294 hundred-and-fourth amendment: an ordinary word draws its reach from its first note;
        // a word that cannot be made so is made in the seventy-second amendment's order.
        if (DrawsReachFirst(request) && MakeReachFirst(request, rng, ends, ending) is { } reached) return reached;
        for (int attempt = 0; attempt < ShapeRedraws; attempt++)
        {
            if (DrawShape(request, rng, ends) is not { } shape) continue;
            var pairs = ends.Where(p => Fits(p.Start, p.End, shape, request.Context, ending)).ToList();
            for (int tries = 0; tries < PlacementTries && pairs.Count > 0; tries++)
            {
                int pick = DrawIndex(pairs.Select(p => p.Weight).ToList(), rng);
                var (start, end, _) = pairs[pick];
                pairs.RemoveAt(pick);
                var outline = shape with { Start = start, End = end };
                // D512: the word's first move follows the join into it, as the corpus's does
                var context = request.JoinFromCorpus && request.PreviousNote is int prev
                    ? request.Context with { JoinMove = start - prev }
                    : request.Context;
                if (FillWord(request, outline, context, rng, ending) is { } word)
                {
                    // Ninety-seventh amendment: a word reaching further below or above its first
                    // note than the antiphons' words from that note is, by that chance, made again.
                    if (request.Register is { } register && !register.Keeps(word.Degrees, rng)) continue;
                    return word;
                }
            }
        }
        return null;
    }

    /// <summary>How many syllable plans a word tries under one outline before the outline is given
    /// up; [DESIGNER].</summary>
    public const int SyllablePlanRedraws = 4;

    /// <summary>
    /// The word's notes under <paramref name="outline"/>: the held fill (<see cref="HeldWordFill"/>);
    /// or, with the syllable model (D462 third and fourth amendments), the fill with syllables
    /// (<see cref="SyllabicWordFill"/>) — its syllable plan the request's when given, else drawn for
    /// the row's kind and the note count (<see cref="WordSyllableModel.PlansFor"/>), a plan no fill
    /// can hold set aside and another drawn, up to <see cref="SyllablePlanRedraws"/>. Null when
    /// nothing could be filled.
    /// </summary>
    private static ProfileWord? FillWord(ProfileWordRequest request, DrawnWordOutline outline, HeldFillContext context,
        Random rng, ImmutableArray<int> ending)
    {
        if (request.Syllables is not { } model)
            return HeldWordFill.Fill(outline, request.Tables, context, rng, ending) is { } notes
                ? new ProfileWord(notes, outline) { ClosingFigure = ending }
                : null;
        ProfileWord? Made(SyllabicFill fill, SyllablePlan plan)
            => new(fill.Notes, outline) { ClosingFigure = ending, Begins = fill.Begins, Syllables = plan };
        if (request.SyllablePlan is { } given)
            return SyllabicWordFill.Fill(outline, request.Tables, context, model, given, rng, ending, request.FixedEndingBegins) is { } f
                ? Made(f, given)
                : null;
        // The unit's text layout first (its text words, each with its syllables), as the antiphons'
        // units of the kind and note count have it. A unit of one text word then takes its accent
        // among those the word may take, each weighed by its own weight times the ways the word
        // can be made under it (SyllabicWordFill.Count) — the outline was drawn before the accent,
        // so an accent that fits it (where its highest note lies, how it ends) is drawn more often,
        // as the antiphons' accents lie with their words' shapes. A unit of several text words
        // (the opening, a recitation) draws each word's accent by its weights.
        string row = request.Tables.Kind;
        var layouts = model.LayoutsFor(row, outline.NoteCount).ToList();
        for (int attempt = 0; attempt < SyllablePlanRedraws && layouts.Count > 0; attempt++)
        {
            int at = DrawIndex(layouts.Select(l => l.Weight).ToList(), rng);
            var words = layouts[at].WordSyllables;
            layouts.RemoveAt(at);
            var candidates = words.Length == 1
                ? model.AccentsFor(row, words[0])
                : [(model.DrawAccents(row, words, rng), 1.0)];
            var counted = candidates
                .Select(p => (p.Weight, Counted: SyllabicWordFill.Count(outline, request.Tables, context, model, p.Plan, ending, request.FixedEndingBegins)))
                .Where(x => x.Counted is not null && x.Weight * x.Counted.Ways > 0).ToList();
            if (counted.Count == 0) continue;
            var pick = counted[DrawIndex(counted.Select(x => x.Weight * x.Counted!.Ways).ToList(), rng)].Counted!;
            if (SyllabicWordFill.Draw(pick, rng) is { } fill) return Made(fill, pick.Plan);
        }
        return null;
    }

    /// <summary>D294 hundred-and-fourth amendment: whether this word draws its reach first — an
    /// ordinary word (the Body row) with no ending given, under a register whose switch is on and
    /// whose library holds the ordinary words' reach table (version 10 on).</summary>
    internal static bool DrawsReachFirst(ProfileWordRequest request)
        => request.Register is { OrdinaryWordReachFirst: true }
            && request.Tables.Kind == nameof(Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Body)
            && request.FixedEnding.IsDefaultOrEmpty;

    /// <summary>
    /// AN ORDINARY WORD, REACH FIRST (D294 hundred-and-fourth amendment, his "1, build it"
    /// 2026-11-29): the first note placed first — inside a phrase the join move has already given
    /// it, otherwise drawn by the weights of the first-and-last-note pairs from it; then the note
    /// count from the row's table, cut to the counts some reach and last note can carry; then how
    /// far the word reaches below and above its first note, drawn together as the antiphons'
    /// ordinary words from that note of that length reach (<see cref="WordRegister.ReachesFrom"/>),
    /// in place of the range from the length band's table; then the contour from its range group's
    /// table and the apex third from its contour's, as before, among those some last note inside
    /// the reach gives; then the last note among the pairs that fit, by their weights; the fill held
    /// to exactly that reach. The ninety-seventh amendment's keep-or-remake check by reach is not
    /// made on such a word: its reach is already the antiphons'; the hundredth amendment's second
    /// switch (no word sounding the drawn highest note more often than the drawn antiphon) still
    /// refuses it. Null when the word cannot be made so (no
    /// antiphon word starts on the note placed, or no outline drawn could be filled); the caller
    /// then makes it in the seventy-second amendment's order.
    /// </summary>
    private static ProfileWord? MakeReachFirst(ProfileWordRequest request, Random rng,
        List<(int Start, int End, double Weight)> ends, ImmutableArray<int> ending)
    {
        var t = request.Tables;
        var c = request.Context;
        var register = request.Register!;
        var starts = ends.Where(p => p.Weight > 0).GroupBy(p => p.Start)
            .Select(g => new KeyValuePair<int, double>(g.Key, g.Sum(p => p.Weight))).ToList();
        if (starts.Count == 0) return null;
        for (int attempt = 0; attempt < ShapeRedraws; attempt++)
        {
            if (Draw(starts, rng) is not int s) return null;
            if (!register.HasReachFrom(s)) return null;
            var pairs = ends.Where(p => p.Start == s && p.Weight > 0).ToList();

            // Hundred-and-fifth amendment: the note count as the antiphons' ordinary words from
            // this first note have it, in place of the row's table.
            IEnumerable<KeyValuePair<int, double>> countTable = register.NoteCountByFirstNote ? register.NoteCountsFrom(s) : t.NoteCount;
            int n;
            if (request.NoteCount is int given) n = given;
            else if (Draw(countTable.Where(kv => kv.Key >= 1
                         && (kv.Key == 1 ? pairs.Any(p => p.End == s) : ReachOptions(request, s, kv.Key, pairs).Count > 0)), rng)
                     is int drawnCount) n = drawnCount;
            else continue;
            if (n < 1) return null;
            if (n == 1)
            {
                var one = new DrawnWordOutline(1, 0, 0, null, s, s);
                if (FillWord(request, one, c, rng, ending) is { } single) return single;
                continue;
            }

            var options = ReachOptions(request, s, n, pairs);
            if (options.Count == 0) continue;
            var (below, above) = options[DrawIndex(options.Select(o => o.Weight).ToList(), rng)].Reach;
            int r = below + above, m = s - below;

            // Hundred-and-fifth amendment: the last note by the first note, reach and note count.
            if (LastNoteByReach(request))
            {
                if (MakeWithLastNoteByReach(request, rng, ending, s, n, below, above) is { } byReach) return byReach;
                continue;
            }

            int group = WordShapeTableAccumulator.RangeGroupOf(r, c.LevelAmbitusMax);
            var contourRow = group < t.ContourByRangeGroup.Length ? t.ContourByRangeGroup[group] : [];
            var inside = pairs.Where(p => p.End >= m && p.End <= m + r).ToList();
            int? drawnContour = Draw(
                Enumerable.Range(0, contourRow.Length)
                    .Where(k => ContourPossible(k, n, r, c)
                        && inside.Any(p => HeldWordFill.ContourOf(s, p.End, m, r, c.LevelAmbitusMax, c.ContourMinRise) == k))
                    .Select(k => new KeyValuePair<int, double>(k, contourRow[k])),
                rng);
            if (drawnContour is not int contour) continue;

            int? apex = null;
            if (n >= 3 && r > c.LevelAmbitusMax && contour < t.ApexByContour.Length)
            {
                var apexRow = t.ApexByContour[contour];
                apex = Draw(Enumerable.Range(0, apexRow.Length).Select(k => new KeyValuePair<int, double>(k, apexRow[k])), rng);
            }

            var fitting = inside.Where(p => HeldWordFill.ContourOf(s, p.End, m, r, c.LevelAmbitusMax, c.ContourMinRise) == contour).ToList();
            // the fill held to exactly the drawn reach
            var held = c with { LowestNote = m, HighestNote = m + r };
            if (request.JoinFromCorpus && request.PreviousNote is int prev) held = held with { JoinMove = s - prev };
            for (int tries = 0; tries < PlacementTries && fitting.Count > 0; tries++)
            {
                int pick = DrawIndex(fitting.Select(p => p.Weight).ToList(), rng);
                int e = fitting[pick].End;
                fitting.RemoveAt(pick);
                var outline = new DrawnWordOutline(n, r, contour, apex, s, e);
                if (FillWord(request, outline, held, rng, ending) is { } word)
                {
                    // the hundredth amendment's second switch still holds: a word that would sound
                    // the drawn highest note more often than the drawn antiphon is made again
                    if (register.WouldExceedTheDrawnTop(word.Degrees)) continue;
                    return word;
                }
            }
        }
        return null;
    }

    /// <summary>Hundred-and-fifth amendment: whether this reach-first word weighs its last note by
    /// its first note, reach and note count — the register's switch is on, its library holds the
    /// table (version 13 on), and nothing fixes the word's last note.</summary>
    private static bool LastNoteByReach(ProfileWordRequest request)
        => request.Register is { LastNoteByReach: true } && request.EndNote is null;

    /// <summary>Hundred-and-fifth amendment: the last notes a reach-first word from
    /// <paramref name="s"/> of <paramref name="n"/> notes with that reach can take — every note
    /// inside the reach, weighed by the antiphons' ordinary words of that first note, reach and
    /// note count (<see cref="WordRegister.LastNoteShare"/>) times the hundredth amendment's range
    /// factor; those of no weight left out; ascending.</summary>
    private static List<(int Start, int End, double Weight)> LastNotesByReach(ProfileWordRequest request, int s, int below, int above, int n)
    {
        var register = request.Register!;
        var list = new List<(int, int, double)>();
        for (int e = s - below; e <= s + above; e++)
        {
            double w = register.LastNoteShare(s, below, above, n, e) * register.EndsFactor(s, e);
            if (w > 0) list.Add((s, e, w));
        }
        return list;
    }

    /// <summary>
    /// D294 HUNDRED-AND-FIFTH AMENDMENT (his "1, build it" 2026-12-02): an ordinary word made reach
    /// first, its reach drawn, takes its contour from its range group's table among the contours
    /// some last note inside the reach gives, then its apex third, as before; then its last note
    /// among those giving that contour, weighed by the antiphons' ordinary words of the same first
    /// note, reach and note count (<see cref="LastNotesByReach"/>) in place of the Body row's
    /// last-note table; the fill held to exactly that reach. Null when no outline could be filled.
    /// </summary>
    private static ProfileWord? MakeWithLastNoteByReach(ProfileWordRequest request, Random rng, ImmutableArray<int> ending,
        int s, int n, int below, int above)
    {
        var t = request.Tables;
        var c = request.Context;
        var register = request.Register!;
        int r = below + above, m = s - below;
        int ContourAt(int e) => HeldWordFill.ContourOf(s, e, m, r, c.LevelAmbitusMax, c.ContourMinRise);
        var candidates = LastNotesByReach(request, s, below, above, n)
            .Where(p => ContourPossible(ContourAt(p.End), n, r, c)).ToList();
        var held = c with { LowestNote = m, HighestNote = m + r };
        if (request.JoinFromCorpus && request.PreviousNote is int prev) held = held with { JoinMove = s - prev };

        int group = WordShapeTableAccumulator.RangeGroupOf(r, c.LevelAmbitusMax);
        var contourRow = group < t.ContourByRangeGroup.Length ? t.ContourByRangeGroup[group] : [];
        if (Draw(Enumerable.Range(0, contourRow.Length)
                    .Where(k => ContourPossible(k, n, r, c) && candidates.Any(p => ContourAt(p.End) == k))
                    .Select(k => new KeyValuePair<int, double>(k, contourRow[k])),
                rng) is not int contour)
            return null;
        int? apex = null;
        if (n >= 3 && r > c.LevelAmbitusMax && contour < t.ApexByContour.Length)
        {
            var apexRow = t.ApexByContour[contour];
            apex = Draw(Enumerable.Range(0, apexRow.Length).Select(k => new KeyValuePair<int, double>(k, apexRow[k])), rng);
        }
        candidates = candidates.Where(p => ContourAt(p.End) == contour).ToList();
        for (int tries = 0; tries < PlacementTries && candidates.Count > 0; tries++)
        {
            int pick = DrawIndex(candidates.Select(p => p.Weight).ToList(), rng);
            int e = candidates[pick].End;
            candidates.RemoveAt(pick);
            var outline = new DrawnWordOutline(n, r, contour, apex, s, e);
            if (FillWord(request, outline, held, rng, ending) is { } word)
            {
                if (register.WouldExceedTheDrawnTop(word.Degrees)) continue;
                return word;
            }
        }
        return null;
    }

    /// <summary>Hundred-and-fourth amendment: the reaches a word of <paramref name="n"/> notes from
    /// <paramref name="s"/> can take — no wider than its moves allow, inside the notes it may use,
    /// and with some last note among <paramref name="pairs"/> inside it giving a contour the row's
    /// table holds for that range — with their weights, in ascending order.</summary>
    private static List<((int Below, int Above) Reach, double Weight)> ReachOptions(
        ProfileWordRequest request, int s, int n, List<(int Start, int End, double Weight)> pairs)
    {
        var t = request.Tables;
        var c = request.Context;
        var list = new List<((int, int), double)>();
        foreach (var (x, w) in request.Register!.ReachesFrom(s, n))
        {
            var (b, a) = x;
            int r = b + a, m = s - b;
            if (w <= 0 || r > HeldWordFill.MaxMove * (n - 1) || m < c.LowestNote || s + a > c.HighestNote) continue;
            int group = WordShapeTableAccumulator.RangeGroupOf(r, c.LevelAmbitusMax);
            var contourRow = group < t.ContourByRangeGroup.Length ? t.ContourByRangeGroup[group] : [];
            // Hundred-and-fifth amendment: the last notes are those the antiphons' words of that
            // first note, reach and length give, not the row's pairs.
            bool any = LastNoteByReach(request)
                ? LastNotesByReach(request, s, b, a, n).Any(p =>
                    HeldWordFill.ContourOf(s, p.End, m, r, c.LevelAmbitusMax, c.ContourMinRise) is int k
                    && ContourPossible(k, n, r, c) && k < contourRow.Length && contourRow[k] > 0)
                : pairs.Any(p => p.Weight > 0 && p.End >= m && p.End <= m + r
                    && HeldWordFill.ContourOf(s, p.End, m, r, c.LevelAmbitusMax, c.ContourMinRise) is int k
                    && k < contourRow.Length && contourRow[k] > 0 && ContourPossible(k, n, r, c));
            if (any) list.Add((x, w));
        }
        return list;
    }

    /// <summary>
    /// D512: the weight of the join move <paramref name="move"/> into a word of this row after
    /// the move <paramref name="moveBefore"/>: the row's own join table times the corpus's share
    /// of the move after that move before over its share after any move (<see cref="WordJoinMoves"/>).
    /// A row with no join table takes the corpus's share after that move before.
    /// </summary>
    internal static double JoinWeight(WordMorphologyRowTables t, int? moveBefore, int move)
    {
        double after = WordJoinMoves.Share(moveBefore, move);
        if (t.Join.Count == 0) return after;
        double overall = WordJoinMoves.ShareOverall(move);
        return overall > 0 ? t.Join.GetValueOrDefault(move) * after / overall : 0;
    }

    /// <summary>How many closing figures a cadence word tries before it is given up; [DESIGNER].</summary>
    public const int FigureRedraws = 12;

    /// <summary>
    /// A CADENCE WORD, FIGURE FIRST (D294 ninety-third amendment): its note count drawn
    /// (ninetieth); its closing figure drawn from the user's cells with the slider's chance,
    /// else from the Gregorian figures of its kind and mode, each by its weight; then the
    /// notes before the figure made as any word's, its last note held to the figure's first.
    /// A word of fewer notes than its figure is the figure's last notes: for a Gregorian
    /// figure (read across word boundaries) the figure's note just before the word must be
    /// the previous word's last note where one is known and any figure allows it; a user's
    /// cell longer than the word is not drawn. The figure is taken whole, and the hard rules
    /// hold inside it as everywhere (ninety-fourth amendment): a figure — the user's or the
    /// chants' — with a move wider than a fifth, a tritone between neighbours, or a framed
    /// tritone in the word is never drawn.
    /// </summary>
    private static ProfileWord? GenerateCadence(ProfileWordRequest request, Random rng)
    {
        var t = request.Tables;
        var c = request.Context;
        for (int attempt = 0; attempt < FigureRedraws; attempt++)
        {
            int? drawn = request.NoteCount ?? Draw(t.NoteCount.Where(kv => kv.Key >= 1), rng);
            if (drawn is not int n || n < 1) continue;

            bool fromUser = request.UserCells.Length > 0
                && (t.ClosingFigures.IsEmpty || rng.NextDouble() < t.UserCellProbability);
            var candidates = Candidates(fromUser ? request.UserCells : t.ClosingFigures, n, fromUser, request);
            if (candidates.Count == 0 && fromUser)
            {
                // no cell of the user's fits this word: the Gregorian figures
                fromUser = false;
                candidates = Candidates(t.ClosingFigures, n, fromUser: false, request);
            }
            if (candidates.Count == 0) continue;

            // D462 fourth amendment: with the syllable model the word's syllables and accent are drawn
            // before its figure; a Gregorian figure is then weighed by how often the antiphons close a
            // word of that accent with it, and laid on the last syllables as they lay it after that
            // accent. A user's cell is drawn as before; one that says its syllables then fixes the plan (below).
            SyllablePlan? plan = null;
            if (request.Syllables is { } model)
            {
                plan = WordSyllableModel.Draw(model.PlansFor(t.Kind, n, rng), rng);
                if (plan is null) continue;
                if (!fromUser)
                    candidates = [.. candidates.Select(x => (x.Ending, x.Weight * model.FigureAccentFactor(x.Ending, plan), x.Syllables))];
            }
            var picked = candidates[DrawIndex(candidates.Select(x => x.Weight).ToList(), rng)];
            var ending = picked.Ending;
            var held = request;
            // D462 fifth amendment (his "yes, 3F"): a user's cell that says its syllables is laid
            // as its author wrote it — the word's plan is drawn among those the cell allows (its
            // syllables the word's last, the accent where the cell says), and the cell's notes
            // begin their syllables as written.
            var said = fromUser ? picked.Syllables : null;
            if (plan is not null && said is not null)
            {
                plan = WordSyllableModel.Draw(request.Syllables!.PlansForCell(t.Kind, n, ending.Length, said), rng);
                if (plan is null) continue;
            }
            if (plan is not null)
                held = request with
                {
                    SyllablePlan = plan,
                    FixedEndingBegins = said is not null ? said.Begins
                        : !fromUser && request.Syllables!.DrawLayout(ending, n, plan, rng) is { } layout ? layout : [],
                };
            if (ending.Length == n)
            {
                if (WholeWord(ending, c) is { } outline)
                {
                    if (plan is null)
                        return new ProfileWord(ending, outline) { ClosingFigure = ending, FigureFromUserCells = fromUser };
                    if (FillWord(held, outline, c, rng, ending) is { } whole) return whole with { FigureFromUserCells = fromUser };
                }
                continue;
            }
            var word = GenerateHeld(held with { NoteCount = n, EndNote = ending[^1], FixedEnding = ending }, rng);
            if (word is not null) return word with { FigureFromUserCells = fromUser };
        }
        return null;
    }

    /// <summary>The endings a word of <paramref name="n"/> notes can take from these figures,
    /// with their weights.</summary>
    private static List<(ImmutableArray<int> Ending, double Weight, CellSyllables? Syllables)> Candidates(
        ImmutableArray<WordMorphologyFigure> figures, int n, bool fromUser, ProfileWordRequest request)
    {
        var c = request.Context;
        var all = new List<(ImmutableArray<int> Ending, double Weight, bool Joined, CellSyllables? Syllables)>();
        foreach (var f in figures)
        {
            if (f.Weight <= 0 || f.Degrees.IsDefaultOrEmpty) continue;
            int len = f.Degrees.Length;
            ImmutableArray<int> ending;
            bool joined = false;
            if (n >= len) ending = f.Degrees;
            else if (fromUser) continue;
            else
            {
                ending = [.. f.Degrees.Skip(len - n)];
                joined = request.PreviousNote is int prev && f.Degrees[len - n - 1] == prev;
            }
            if (ending.Any(d => d < c.LowestNote || d > c.HighestNote)) continue;
            // the hard rules hold inside the figure (ninety-fourth amendment): a figure that
            // breaks one is never drawn; a word that is its figure whole is checked for the
            // framed tritone here, a longer word by the fill
            if (HeldWordFill.BreaksNeighbourRule(ending, c.Contract)) continue;
            if (ending.Length == n && MelodicGrammarAnalyzer.ContainsFramedTritone(ending, c.Contract)) continue;
            if (ending.Length == n && request.PreviousNote is int p
                && (Math.Abs(ending[0] - p) > HeldWordFill.MaxMove || c.Contract.IsTritone(p, ending[0]))) continue;
            all.Add((ending, f.Weight, joined, ending.Length == f.Degrees.Length ? f.Syllables : null));
        }
        // a word shorter than its figure: the figures that join the previous note, where any does
        if (all.Any(x => x.Joined)) all = [.. all.Where(x => x.Joined)];
        return [.. all.OrderBy(x => string.Join(",", x.Ending), StringComparer.Ordinal).Select(x => (x.Ending, x.Weight, x.Syllables))];
    }

    /// <summary>The outline of a word that is its figure whole.</summary>
    private static DrawnWordOutline? WholeWord(ImmutableArray<int> notes, HeldFillContext c)
    {
        int n = notes.Length, lo = notes.Min(), hi = notes.Max(), r = hi - lo;
        int contour = n == 1 ? 0 : HeldWordFill.ContourOf(notes[0], notes[^1], lo, r, c.LevelAmbitusMax, c.ContourMinRise);
        int? apex = n >= 3 && r > c.LevelAmbitusMax ? HeldWordFill.ThirdOf(notes.IndexOf(hi), n) : null;
        return new DrawnWordOutline(n, r, contour, apex, notes[0], notes[^1]);
    }

    /// <summary>The note count, range, contour and apex third, drawn in that order (seventy-
    /// second, seventy-fourth amendments), each table cut to the values the earlier draws
    /// leave possible — and, when <paramref name="ends"/> is given, to the values some pair of
    /// first and last notes there can carry (ninety-second amendment (v)); the first and last
    /// notes are not yet placed. Null when a table leaves nothing possible.</summary>
    internal static DrawnWordOutline? DrawShape(
        ProfileWordRequest request, Random rng, IReadOnlyList<(int Start, int End, double Weight)>? ends = null)
    {
        var t = request.Tables;
        var c = request.Context;
        int span = c.HighestNote - c.LowestNote;

        // which range and contour some pair can carry (Fits reads the note count only for a
        // one-note word, handled apart)
        bool[,]? carried = null;
        if (ends is not null && span >= 0)
        {
            carried = new bool[span + 1, 6];
            for (int rr = 0; rr <= span; rr++)
                for (int k = 0; k < 6; k++)
                {
                    var probe = new DrawnWordOutline(2, rr, k, null, 0, 0);
                    carried[rr, k] = ends.Any(p => Fits(p.Start, p.End, probe, c, request.FixedEnding));
                }
        }
        bool Carried(int r, int k) => carried is null || (r <= span && carried[r, k]);
        bool RangeCarried(int n, int r)
            => ends is null || Enumerable.Range(0, 6).Any(k => ContourPossible(k, n, r, c) && Carried(r, k));
        bool CountCarried(int n)
            => ends is null || (n == 1
                ? ends.Any(p => p.Start == p.End)
                : Enumerable.Range(0, Math.Min(span, HeldWordFill.MaxMove * (n - 1)) + 1).Any(r => RangeCarried(n, r)));

        int n;
        if (request.NoteCount is int given) n = given;
        else if (Draw(t.NoteCount.Where(kv => kv.Key >= 1 && CountCarried(kv.Key)), rng) is int drawnCount) n = drawnCount;
        else return null;
        if (n < 1) return null;

        int band = WordShapeTableAccumulator.LengthBandOf(n);
        var ambitusTable = band < t.AmbitusByLengthBand.Length ? t.AmbitusByLengthBand[band] : ImmutableDictionary<int, double>.Empty;
        int? drawnAmbitus = n == 1
            ? 0
            : Draw(ambitusTable.Where(kv => kv.Key >= 0 && kv.Key <= span && kv.Key <= HeldWordFill.MaxMove * (n - 1)
                && RangeCarried(n, kv.Key)), rng);
        if (drawnAmbitus is not int r) return null;
        if (n == 1) return new DrawnWordOutline(1, 0, 0, null, 0, 0);

        int group = WordShapeTableAccumulator.RangeGroupOf(r, c.LevelAmbitusMax);
        var contourRow = group < t.ContourByRangeGroup.Length ? t.ContourByRangeGroup[group] : [];
        int? drawnContour = Draw(
            Enumerable.Range(0, contourRow.Length)
                .Where(k => ContourPossible(k, n, r, c) && Carried(r, k))
                .Select(k => new KeyValuePair<int, double>(k, contourRow[k])),
            rng);
        if (drawnContour is not int contour) return null;

        int? apex = null;
        if (n >= 3 && r > c.LevelAmbitusMax && contour < t.ApexByContour.Length)
        {
            var apexRow = t.ApexByContour[contour];
            apex = Draw(Enumerable.Range(0, apexRow.Length).Select(k => new KeyValuePair<int, double>(k, apexRow[k])), rng);
        }
        return new DrawnWordOutline(n, r, contour, apex, 0, 0);
    }

    /// <summary>Whether a contour class can be drawn for a word of this length and range.</summary>
    internal static bool ContourPossible(int contour, int noteCount, int ambitus, HeldFillContext context)
    {
        bool level = ambitus <= context.LevelAmbitusMax;
        if (level) return contour == 0;
        return contour switch
        {
            1 or 2 => true,
            3 or 4 => noteCount >= 3 && ambitus >= context.ContourMinRise,
            5 => noteCount >= 3,
            _ => false,
        };
    }

    /// <summary>
    /// Every first-and-last-note pair the entry and exit tables allow (each counted from its
    /// anchor), before any shape is drawn, weighted by the join from the previous note; the
    /// pairs that clash with a drawn shape are removed by the caller (<see cref="Fits"/>). A
    /// join wider than a fifth, or a tritone, is refused, as the walker refuses it at a seam.
    /// </summary>
    internal static List<(int Start, int End, double Weight)> Ends(ProfileWordRequest request, bool useJoin = true)
    {
        var t = request.Tables;
        var c = request.Context;
        int tenor = c.Contract.TenorDegree;
        var result = new List<(int, int, double)>();

        for (int e = c.LowestNote; e <= c.HighestNote; e++)
        {
            double we;
            if (request.EndNote is int fixedEnd) we = e == fixedEnd ? 1 : 0;
            else
            {
                int? exitAnchor = t.ExitAnchor switch
                {
                    AnchorTenorAxis => tenor,
                    AnchorAntiphonOpening => request.ExitAnchorNote,
                    _ => 0,
                };
                we = exitAnchor is int xa ? t.Exit.GetValueOrDefault(e - xa) : 1;
            }
            if (we <= 0) continue;

            for (int s = c.LowestNote; s <= c.HighestNote; s++)
            {
                int entryAnchor = t.EntryAnchor switch
                {
                    AnchorTenorAxis or AnchorPsalmToneTenor => tenor,
                    AnchorOwnLanding => e,
                    _ => 0,
                };
                double w = we * t.Entry.GetValueOrDefault(s - entryAnchor);
                if (w <= 0) continue;
                if (request.PreviousNote is int prev)
                {
                    if (Math.Abs(s - prev) > HeldWordFill.MaxMove || c.Contract.IsTritone(prev, s)) continue;
                    if (useJoin && t.Join.Count > 0) w *= t.Join.GetValueOrDefault(s - prev);
                    if (w <= 0) continue;
                }
                // Hundredth amendment: inside an antiphon whose range was drawn, the first and
                // last notes as the words of the antiphons of that range have them.
                if (request.Register is { } register) w *= register.EndsFactor(s, e);
                result.Add((s, e, w));
            }
        }
        return result;
    }

    /// <summary>Whether a word from <paramref name="start"/> to <paramref name="end"/> can
    /// carry the shape's range and contour inside the allowed notes (the clash rule of the
    /// first P2-5, (b)).</summary>
    internal static bool Fits(int start, int end, DrawnWordOutline shape, HeldFillContext c,
        ImmutableArray<int> ending = default)
    {
        int r = shape.Ambitus;
        if (shape.NoteCount == 1) return start == end;
        if (Math.Abs(end - start) > r) return false;
        bool held = !ending.IsDefaultOrEmpty;
        int endingLow = held ? ending.Min() : 0, endingHigh = held ? ending.Max() : 0;
        for (int m = Math.Max(start, end) - r; m <= Math.Min(start, end); m++)
        {
            if (m < c.LowestNote || m + r > c.HighestNote) continue;
            if (held && (endingLow < m || endingHigh > m + r)) continue;
            if (HeldWordFill.ContourOf(start, end, m, r, c.LevelAmbitusMax, c.ContourMinRise) == shape.Contour) return true;
        }
        return false;
    }

    /// <summary>One value drawn in proportion to its weight, the values taken in ascending
    /// order so a seed draws the same value however the table was built; null when no
    /// weight is positive.</summary>
    private static int? Draw(IEnumerable<KeyValuePair<int, double>> weighted, Random rng)
    {
        var list = weighted.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key).ToList();
        if (list.Count == 0) return null;
        return list[DrawIndex(list.Select(kv => kv.Value).ToList(), rng)].Key;
    }

    private static int DrawIndex(IReadOnlyList<double> weights, Random rng)
    {
        double total = weights.Sum(), u = rng.NextDouble() * total, c = 0;
        for (int i = 0; i < weights.Count; i++)
        {
            c += weights[i];
            if (u < c) return i;
        }
        return weights.Count - 1;
    }
}
