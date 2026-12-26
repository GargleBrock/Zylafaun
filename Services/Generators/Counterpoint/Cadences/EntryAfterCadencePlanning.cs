using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Ruling C180 second amendment (2026-12-08; his finding "there's no sense of cadential
    /// structure little or no phrase structure. They just go on and on and on"). Measured: in
    /// Palestrina's four-voice movements a voice BEGINS A PHRASE within two semibreves of the
    /// arrival at 74.6% of his full cadences (in the two semibreves from the arrival on at
    /// 59.2%); in the program at 4.3%, because the voice that leads the next point of
    /// imitation sings on into it without a rest (only the later entries rest before they
    /// enter). An experiment, off as shipped: at a share of the full cadences, the voice
    /// whose entry begins the next point rests through the last bar before its entry, or the
    /// last two, and so enters on a fresh phrase on the cadence's arrival (where the boundary
    /// elides) or in the bar after it. The rest is real planned silence: the voice's bars are
    /// removed as an entry's delay removes them.
    /// <para>A pure function of the plans and the seed (ruling D78). Each rest is handed to
    /// the search as a cadence plan entry of its own holding only the rest (its voice part's
    /// <see cref="CadenceVoicePlan.RestGiven"/>), marked <see cref="CadencePlanEntry.LineEnding"/>
    /// so that it is no part of the phrase's cadence plan.</para>
    /// <para>Ruling C180 fifth amendment (2026-12-08, a second experiment, 0 as shipped):
    /// the entry begins at the middle of a bar. Measured at Palestrina's 2,653 full cadences
    /// inside a movement: a voice begins a phrase ON the arrival at 5 of 100 cadences, half
    /// a semibreve after it at 36 (that voice silent at the arrival), a semibreve and a half
    /// after it at 43 (that voice sings the arrival's note, then rests a minim), a whole
    /// semibreve after it at 5; the program began on the arrival at 47 and a semibreve after
    /// it at 11. At the share given, a leading entry whose head stands on the second minim
    /// of the arrival's bar loses the free note before it (that bar: a minim of rest, then
    /// the head), and a leading entry that begins the bar after the arrival with a tone a
    /// whole bar long sings the arrival's bar as one note and enters at the middle of its
    /// own bar, the tone a minim long. The entries so changed are handed back in
    /// <see cref="Result.ImitationPlans"/>.</para>
    /// <para>Ruling C180 sixth amendment (2026-12-08, a third experiment, 0 as shipped): the
    /// planner of the points may lay the leading entry one bar earlier, its head on the
    /// second minim of the bar BEFORE the arrival
    /// (<see cref="Imitation.ImitationPlannerOptions.ElidingEntryBeginsBeforeTheArrivalShare"/>).
    /// Such an entry is rested here at every cadence where it stands, whatever the share
    /// (<c>entriesBeforeTheArrivalRest</c>), and its bar is moved to the middle like the
    /// first form above.</para>
    /// <para>Ruling C180 seventh amendment (2026-12-10, a fourth experiment, 0 as shipped):
    /// a voice OF THE CADENCE sings the arrival's note, rests a minim and begins again at
    /// the middle of the next bar. Measured at Palestrina's full cadences inside a movement:
    /// a voice begins a phrase a semibreve and a half after the arrival at 43 of 100
    /// cadences (his commonest place), the program at 5; two or more voices end their
    /// phrase on the arrival's note at 40% of his full cadences, the program's at 14%; the
    /// rest after a voice that ends there is a minim at a quarter of them and a semibreve
    /// and a half at the median, the program's two semibreves and three. At the share
    /// given (<c>restAfterTheArrivalShare</c>), each voice to which the cadence's plan
    /// gives the arrival's tone at the start of its bar (the bar's one note, or the first of
    /// two where the close is left at the bar's middle; the search then holds the tone the
    /// whole bar, ruling C175) takes a minim of rest at the start of
    /// the next bar: where no plan holds that bar the search generates the voice's next
    /// note at the bar's middle; where the voice's own entry of the next point begins that
    /// bar with a tone a whole bar long, the tone is struck at the bar's middle, a minim
    /// long. A voice that rests in that bar or in the two after it is left as it is.</para>
    /// </summary>
    public static class EntryAfterCadencePlanner
    {
        /// <summary>What the planner made of the full cadences of one piece.
        /// <paramref name="AtBarMiddle"/>: of the planned, those whose voice is silent at the
        /// arrival and enters at the middle of the arrival's bar;
        /// <paramref name="AfterTheArrivalsNote"/>: those whose voice sings the arrival's bar
        /// as one note and enters at the middle of the bar after it (no bar of rest).
        /// Seventh amendment: <paramref name="CadenceVoices"/> the voices given the
        /// arrival's tone as their bar's one note at those cadences,
        /// <paramref name="RestAfterTheArrival"/> those of them given a minim of rest after
        /// it, <paramref name="RestAfterTheArrivalThenAnEntry"/> those among these whose own
        /// entry follows the rest.</summary>
        public sealed record Tally(int FullCadences, int NotDrawn, int Planned, int TwoBars,
            int NoPointAfter, int LeaderInTheCadence, int LeaderHeldOrResting, int NoRoom,
            int AtBarMiddle = 0, int AfterTheArrivalsNote = 0, int BeforeTheArrival = 0,
            int CadenceVoices = 0, int RestAfterTheArrival = 0, int RestAfterTheArrivalThenAnEntry = 0);

        /// <summary><paramref name="ImitationPlans"/>: the points of imitation with the
        /// entries the planner moved to the middle of a bar; null where it moved none (the
        /// plans it was given stand).</summary>
        public sealed record Result(IReadOnlyList<CadencePlanEntry> Rests, Tally Tally,
            IReadOnlyList<Imitation.ImitationPlanEntry>? ImitationPlans = null);

        /// <summary>The share of his voices' rests after a full cadence that last two
        /// semibreves or more among those of one semibreve or more (his rest there: a quarter
        /// under 0.5 semibreves, median 1.5, three quarters under 3.5): about four in ten.</summary>
        public const double TwoBarShare = 0.4;

        public static Result Plan(
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            int voices,
            IReadOnlyList<CadencePlanEntry>? cadencePlans,
            IReadOnlyList<Imitation.ImitationPlanEntry>? imitationPlans,
            IReadOnlyList<Texture.SeamPlanEntry>? seamPlans,
            IReadOnlyList<Suspensions.SuspensionFigurePlan>? suspensionFigures,
            IReadOnlyList<Texture.ChordalBlockPlan>? chordalBlocks,
            IReadOnlyList<IReadOnlyCollection<int>?>? userRestGiven,
            double share, long seed, double barMiddleShare = 0, bool entriesBeforeTheArrivalRest = false,
            double restAfterTheArrivalShare = 0,
            Func<Imitation.ImitationEntry, int, int, Imitation.ImitationEntry?>? statementAt = null)
        {
            var rests = new List<CadencePlanEntry>();
            int fullCadences = 0, notDrawn = 0, planned = 0, twoBars = 0, noPoint = 0, inCadence = 0, heldOrResting = 0, noRoom = 0;
            int atBarMiddle = 0, afterTheArrivalsNote = 0, beforeTheArrival = 0;
            int cadenceVoices = 0, restAfterTheArrival = 0, restThenAnEntry = 0;
            // (point, entry) → the entry moved to the middle of a bar.
            var moved = new Dictionary<(Imitation.ImitationPlanEntry Point, Imitation.ImitationEntry Entry), Imitation.ImitationEntry>();
            int n = cf.Count;
            if ((share <= 0 && !entriesBeforeTheArrivalRest && restAfterTheArrivalShare <= 0)
                || cadencePlans is null || imitationPlans is null || n == 0)
                return new Result(rests, new Tally(0, 0, 0, 0, 0, 0, 0, 0));
            long semibreve = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

            int PhraseOf(long time)
            {
                for (int p = 0; p < phrases.Count; p++)
                    if ((ulong)time >= phrases[p].Start && (ulong)time < phrases[p].End) return p;
                return phrases.Count - 1;
            }
            var phraseOf = new int[n];
            for (int g = 0; g < n; g++) phraseOf[g] = PhraseOf(cf[g].StartChronons);
            bool WholeBar(int g) => g >= 0 && g < n && cf[g].LengthChronons == semibreve && cf[g].StartChronons % semibreve == 0;
            bool Abuts(int g) => g + 1 < n && cf[g].StartChronons + cf[g].LengthChronons == cf[g + 1].StartChronons;
            int GivenAt(long time)
            {
                int at = 0;
                for (int g = 0; g < n; g++)
                    if (cf[g].StartChronons <= time) at = g; else break;
                return at;
            }

            // Where each voice already rests, and where a plan fixes a tone or a rhythm for it.
            var removed = new HashSet<int>[voices];
            var held = new HashSet<int>[voices];
            for (int v = 0; v < voices; v++) { removed[v] = new(); held[v] = new(); }
            bool In(int slot) => slot >= 0 && slot < voices;
            foreach (var entry in cadencePlans)
                foreach (var vp in entry.Voices)
                {
                    if (!In(vp.Slot)) continue;
                    foreach (var sh in vp.Shapes) held[vp.Slot].Add(sh.GivenIndex);
                    foreach (var pin in vp.Pins) held[vp.Slot].Add(pin.GivenIndex);
                    if (vp.RestGiven is { } silent) foreach (int g in silent) removed[vp.Slot].Add(g);
                }
            foreach (var point in imitationPlans)
                foreach (var entry in point.Entries)
                {
                    if (!In(entry.Slot)) continue;
                    foreach (var sh in entry.Shapes) held[entry.Slot].Add(sh.GivenIndex);
                    foreach (var pin in entry.Pins) held[entry.Slot].Add(pin.GivenIndex);
                    foreach (var b in entry.BreathTones) held[entry.Slot].Add(GivenAt(b.StartChronons));
                    for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex && g < n; g++)
                        if (g >= 0) removed[entry.Slot].Add(g);
                    int half = entry.HalfRestGivenIndex(point.FirstGivenIndex);
                    if (half >= 0 && half < n) held[entry.Slot].Add(half);
                }
            if (seamPlans is not null)
                foreach (var seam in seamPlans)
                {
                    foreach (int slot in seam.RestingSlots)
                        if (In(slot))
                            for (int g = Math.Max(0, seam.RestFromGivenIndex); g < seam.RestEntryGivenIndex && g < n; g++)
                                removed[slot].Add(g);
                    foreach (var bridge in seam.Bridges)
                        if (In(bridge.Slot) && seam.GapEndChronons > seam.GapStartChronons)
                            held[bridge.Slot].Add(GivenAt(seam.GapStartChronons));
                }
            if (suspensionFigures is not null)
                foreach (var figure in suspensionFigures)
                {
                    if (In(figure.HeldSlot)) { held[figure.HeldSlot].Add(figure.GivenIndex); held[figure.HeldSlot].Add(figure.GivenIndex - 1); }
                    if (In(figure.StrikerSlot)) { held[figure.StrikerSlot].Add(figure.GivenIndex); held[figure.StrikerSlot].Add(figure.GivenIndex - 1); }
                }
            if (chordalBlocks is not null)
                foreach (var block in chordalBlocks)
                    for (int g = block.FirstGivenIndex; g < block.EndGivenIndex; g++)
                        for (int v = 0; v < voices; v++) held[v].Add(g);
            if (userRestGiven is not null)
                for (int v = 0; v < voices && v < userRestGiven.Count; v++)
                    if (userRestGiven[v] is { } owned)
                        foreach (int g in owned) removed[v].Add(g);

            foreach (var cadence in cadencePlans.OrderBy(e => e.Phrase))
            {
                if (cadence.LineEnding || cadence.Grade != CadenceGrade.Full || cadence.Phrase >= phrases.Count - 1) continue;
                fullCadences++;
                int p = cadence.Phrase;
                int last = -1;
                for (int g = 0; g < n; g++) if (phraseOf[g] == p) last = g;
                if (last < 2) { noRoom++; continue; }

                // The voice whose entry begins the next point: the earliest tone or rhythm an
                // entry of that point fixes (an eliding leader's lies in this phrase's last bar).
                int FirstFixed(Imitation.ImitationEntry e)
                {
                    int first = e.EntryGivenIndex;
                    foreach (var pin in e.Pins) first = Math.Min(first, pin.GivenIndex);
                    foreach (var sh in e.Shapes) first = Math.Min(first, sh.GivenIndex);
                    foreach (var b in e.BreathTones) first = Math.Min(first, GivenAt(b.StartChronons));
                    return first;
                }
                var point = imitationPlans.FirstOrDefault(pt => pt.Phrase == p + 1);
                var leader = point is null || point.Entries.Count == 0 ? null
                    : point.Entries.OrderBy(FirstFixed).ThenBy(e => e.Slot).First();
                // C180 sixth amendment: an entry laid over the bar before the arrival rests
                // before it at every such cadence, whatever the share.
                bool entersBeforeTheArrival = entriesBeforeTheArrivalRest && leader is not null && FirstFixed(leader) == last - 1;
                if (!entersBeforeTheArrival && LineEndingClosePlanner.Roll(seed, last, 0, 0x181) >= share) { notDrawn++; continue; }
                if (point is null || leader is null) { noPoint++; continue; }
                int slot = leader.Slot;
                int enters = FirstFixed(leader);
                if (!In(slot) || enters < 2 || enters > last + 2) { noPoint++; continue; }
                // The voice takes no part of this cadence.
                if (cadence.Voices.Any(vp => vp.Slot == slot && (vp.Pins.Count > 0 || vp.Shapes.Count > 0)))
                { inCadence++; continue; }

                // One bar of rest before the entry, or two: whole bars of this phrase that
                // abut the entry, free of every plan, with a sung whole bar before them (the
                // voice's last note before the rest is held through it, ruling C175).
                bool Free(int g) => g >= 0 && g < n && !removed[slot].Contains(g) && !held[slot].Contains(g);
                bool RestBar(int g) => Free(g) && WholeBar(g) && Abuts(g) && phraseOf[g] == p;

                // C180 fifth amendment: the entry at the middle of a bar, drawn at its share.
                bool atMiddle = barMiddleShare > 0 && LineEndingClosePlanner.Roll(seed, last, slot, 0x185) < barMiddleShare;
                var pinsAtEntry = leader.Pins.Where(pin => pin.GivenIndex == enters).ToList();
                var shapeAtEntry = leader.Shapes.Where(sh => sh.GivenIndex == enters).Select(sh => (GivenNoteRhythm?)sh.Shape).FirstOrDefault();
                bool noBreath = leader.BreathTones.Count == 0;
                // The head on the second minim of the arrival's bar (or, sixth amendment, of
                // the bar before it), a free note before it.
                bool headOnSecondMinim = atMiddle && (ProbeBarMiddleForms & 1) != 0 && noBreath
                    && (enters == last || enters == last - 1) && WholeBar(enters)
                    && shapeAtEntry is GivenNoteRhythm.TwoNotes or GivenNoteRhythm.TwoNotesTied
                    && pinsAtEntry.Count == 1 && pinsAtEntry[0].AttackOrdinal == 1;
                // The entry in the bar after the arrival, its first tone a whole bar long.
                bool wholeBarHead = atMiddle && (ProbeBarMiddleForms & 2) != 0 && noBreath && enters == last + 1 && WholeBar(enters)
                    && shapeAtEntry == GivenNoteRhythm.SingleNote
                    && pinsAtEntry.Count == 1 && pinsAtEntry[0].AttackOrdinal is 0 or -1
                    && !removed[slot].Contains(enters) && RestBar(last);
                Imitation.ImitationEntry AtTheMiddle() => leader with
                {
                    Shapes = leader.Shapes.Select(sh => sh.GivenIndex == enters
                        ? sh with { Shape = Imitation.ImitationPlanner.AfterAMinimOfRest(sh.Shape) } : sh).ToList(),
                    Pins = leader.Pins.Select(pin => pin.GivenIndex == enters
                        ? pin with { AttackOrdinal = 0 } : pin).ToList(),
                };
                if (wholeBarHead)
                {
                    // The voice sings the arrival's bar as one note, rests a minim, enters.
                    held[slot].Add(last);
                    moved[(point, leader)] = AtTheMiddle();
                    rests.Add(new CadencePlanEntry(p, CadenceGrade.Weakened, cadence.ClosingTone,
                        new[]
                        {
                            new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                                new[] { new PlannedShape(last, GivenNoteRhythm.SingleNote) }, Array.Empty<PlannedPitch>()),
                        },
                        LineEnding: true));
                    planned++;
                    afterTheArrivalsNote++;
                    continue;
                }

                int from = enters - 1;
                if (!RestBar(from) || removed[slot].Contains(enters)) { heldOrResting++; continue; }
                bool two = LineEndingClosePlanner.Roll(seed, last, slot, 0x182) < TwoBarShare && RestBar(from - 1);
                if (two) from--;
                int before = from - 1;
                if (!Free(before) || !WholeBar(before) || !Abuts(before) || phraseOf[before] != p)
                {
                    if (two) { from++; two = false; before = from - 1; }
                    if (!Free(before) || !WholeBar(before) || !Abuts(before) || phraseOf[before] != p) { noRoom++; continue; }
                }
                var bars = Enumerable.Range(from, enters - from).ToList();
                foreach (int g in bars) removed[slot].Add(g);
                rests.Add(new CadencePlanEntry(p, CadenceGrade.Weakened, cadence.ClosingTone,
                    new[]
                    {
                        new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                            Array.Empty<PlannedShape>(), Array.Empty<PlannedPitch>(), RestGiven: bars),
                    },
                    LineEnding: true));
                planned++;
                if (two) twoBars++;
                if (enters == last - 1) beforeTheArrival++;
                if (headOnSecondMinim)
                {
                    // Silent at the bar's start: it holds a minim of rest, then the head.
                    moved[(point, leader)] = AtTheMiddle();
                    if (enters == last) atBarMiddle++;
                }
            }

            // C180 seventh amendment: a voice of the cadence sings the arrival's note, rests
            // a minim and begins again at the middle of the next bar. After the leading
            // entries' rests, so that it keeps clear of them.
            var added = new List<Imitation.ImitationEntry>();
            // The statement nearest in time that begins at a bar's middle, sung by this voice from
            // this bar: null where a plan holds one of its bars, where the voice rests in one, or
            // where another voice begins the soggetto at the same moment.
            Imitation.ImitationEntry? StatementThere(int slot, int bar)
            {
                if (statementAt is null) return null;
                var all = imitationPlans.SelectMany(pt => pt.Entries).Concat(added).ToList();
                if (all.Any(e => e.EntryGivenIndex == bar && e.EntryAtBarMiddle)) return null;
                foreach (var source in all.Where(e => e.EntryAtBarMiddle && e.Pins.Count > 0 && Math.Abs(e.EntryGivenIndex - bar) <= 16)
                    .OrderBy(e => Math.Abs(e.EntryGivenIndex - bar)).ThenBy(e => e.EntryGivenIndex))
                {
                    int end = bar + source.Pins.Max(pin => pin.GivenIndex) - source.EntryGivenIndex;
                    bool clear = end + 1 < n;
                    for (int g = bar; g <= end && clear; g++)
                        clear = !held[slot].Contains(g) && !removed[slot].Contains(g) && WholeBar(g) && Abuts(g);
                    if (clear && statementAt(source, slot, bar) is { } statement) return statement;
                }
                return null;
            }
            if (restAfterTheArrivalShare > 0)
                foreach (var cadence in cadencePlans.OrderBy(e => e.Phrase))
                {
                    if (cadence.LineEnding || cadence.Grade != CadenceGrade.Full || cadence.Phrase >= phrases.Count - 1) continue;
                    int p = cadence.Phrase;
                    int last = -1;
                    for (int g = 0; g < n; g++) if (phraseOf[g] == p) last = g;
                    int next = last + 1;
                    if (last < 1 || next + 2 >= n || !WholeBar(last) || !Abuts(last) || !WholeBar(next) || !Abuts(next)) continue;
                    var point = imitationPlans.FirstOrDefault(pt => pt.Phrase == p + 1);
                    foreach (var vp in cadence.Voices)
                    {
                        int slot = vp.Slot;
                        if (!In(slot)) continue;
                        // The arrival's tone is the one tone the plan fixes in the voice's
                        // bar, struck at the bar's start: the bar's one note, or the first
                        // of two (a close left at the bar's middle; the search holds the
                        // tone the whole bar where the voice rests next, ruling C175).
                        if (vp.Pins.Count(pin => pin.GivenIndex == last) != 1
                            || !vp.Pins.Any(pin => pin.GivenIndex == last && pin.ClosingTone && pin.AttackOrdinal is 0 or -1)
                            || !vp.Shapes.Any(sh => sh.GivenIndex == last
                                && sh.Shape is GivenNoteRhythm.SingleNote or GivenNoteRhythm.TwoNotes)) continue;
                        cadenceVoices++;
                        // A voice that rests there, or within two bars of it, ends its
                        // phrase already (or would sing less than two bars between rests).
                        if (removed[slot].Contains(last) || removed[slot].Contains(next)
                            || removed[slot].Contains(next + 1) || removed[slot].Contains(next + 2)) continue;
                        if (LineEndingClosePlanner.Roll(seed, last, slot, 0x188) >= restAfterTheArrivalShare) continue;
                        if (!held[slot].Contains(next))
                        {
                            // No plan holds the next bar: a minim of rest, then a note of
                            // the search's choosing.
                            // Ruling C203 first amendment: the voice begins again with the
                            // soggetto, where it has the bars for it.
                            if (StatementThere(slot, next) is { } statement)
                            {
                                foreach (var sh in statement.Shapes) held[slot].Add(sh.GivenIndex);
                                foreach (var pin in statement.Pins) held[slot].Add(pin.GivenIndex);
                                added.Add(statement);
                                restAfterTheArrival++;
                                restThenAnEntry++;
                                continue;
                            }
                            held[slot].Add(next);
                            rests.Add(new CadencePlanEntry(p, CadenceGrade.Weakened, cadence.ClosingTone,
                                new[]
                                {
                                    new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                                        new[] { new PlannedShape(next, GivenNoteRhythm.RestThenNote) }, Array.Empty<PlannedPitch>()),
                                },
                                LineEnding: true));
                            restAfterTheArrival++;
                            continue;
                        }
                        // The voice's own entry of the next point begins that bar with a
                        // tone a whole bar long: the tone is struck at the bar's middle.
                        var entry = point?.Entries.FirstOrDefault(e => e.Slot == slot && e.EntryGivenIndex == next);
                        if (point is null || entry is null || moved.ContainsKey((point, entry)) || entry.BreathTones.Count > 0
                            || entry.Pins.Any(pin => pin.GivenIndex < next) || entry.Shapes.Any(sh => sh.GivenIndex < next)) continue;
                        var pinsThere = entry.Pins.Where(pin => pin.GivenIndex == next).ToList();
                        if (pinsThere.Count != 1 || pinsThere[0].AttackOrdinal is not (0 or -1)
                            || entry.Shapes.Count(sh => sh.GivenIndex == next) != 1
                            || entry.Shapes.First(sh => sh.GivenIndex == next).Shape != GivenNoteRhythm.SingleNote) continue;
                        moved[(point, entry)] = entry with
                        {
                            Shapes = entry.Shapes.Select(sh => sh.GivenIndex == next
                                ? sh with { Shape = GivenNoteRhythm.RestThenNote } : sh).ToList(),
                            Pins = entry.Pins.Select(pin => pin.GivenIndex == next
                                ? pin with { AttackOrdinal = 0 } : pin).ToList(),
                            // The bar before it is the voice's last before a rest (C175).
                            EntryAtBarMiddle = true,
                        };
                        restAfterTheArrival++;
                        restThenAnEntry++;
                    }
                }
            IReadOnlyList<Imitation.ImitationPlanEntry>? points = moved.Count == 0 ? null
                : imitationPlans.Select(pt => pt.Entries.Any(e => moved.ContainsKey((pt, e)))
                    ? pt with { Entries = pt.Entries.Select(e => moved.TryGetValue((pt, e), out var m) ? m : e).ToList() }
                    : pt).ToList();
            foreach (var statement in added)
            {
                points = (points ?? imitationPlans).ToList();
                int p = phraseOf[statement.EntryGivenIndex];
                int at = ((List<Imitation.ImitationPlanEntry>)points).FindIndex(pt => pt.Phrase == p);
                if (at < 0)
                {
                    ((List<Imitation.ImitationPlanEntry>)points).Add(new Imitation.ImitationPlanEntry(p, Array.IndexOf(phraseOf, p), new[] { statement }));
                    points = points.OrderBy(pt => pt.Phrase).ToList();
                }
                else
                    ((List<Imitation.ImitationPlanEntry>)points)[at] = points[at] with
                    { Entries = points[at].Entries.Append(statement).OrderBy(e => e.EntryGivenIndex).ToList() };
            }
            return new Result(rests,
                new Tally(fullCadences, notDrawn, planned, twoBars, noPoint, inCadence, heldOrResting, noRoom, atBarMiddle, afterTheArrivalsNote, beforeTheArrival,
                    cadenceVoices, restAfterTheArrival, restThenAnEntry),
                points);
        }

        /// <summary>Test switch (scratch measurement of 2026-12-08): which of the two forms of
        /// an entry at the middle of a bar are planned: 1 = the head on the second minim of
        /// the arrival's bar, 2 = the entry in the bar after the arrival, 3 = both (the
        /// program's value; nothing in the program sets it).</summary>
        internal static int ProbeBarMiddleForms = 3;
    }
}
