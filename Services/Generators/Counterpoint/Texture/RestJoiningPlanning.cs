using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Texture
{
    /// <summary>
    /// Ruling C184 (2026-12-13): a correction to the technique By length pitch together. Four
    /// plans silence a voice without reading one another: the rest before an entry, the rest at
    /// a seam, the rest of the voice that leads the next point at a full cadence, and the minim
    /// of rest after a cadence's arrival. Where two of them fell close together the voice sang
    /// one note, or two, between two rests. Measured: 293 phrases shorter than two semibreves
    /// in 94 pieces; in Palestrina's 499 four-voice movements at most seven inside the music.
    /// <para>This pass reads all the planned rests of a voice together, after the plans that
    /// make them. Where fewer than <see cref="LeastPhraseMinims"/> minims would be sung between
    /// two of them, the two become ONE LONGER REST, when no plan holds the notes between and
    /// enough other voices sound there; otherwise one of the two is TAKEN AWAY and the voice
    /// sings on. (Palestrina's rests of four semibreves or more hold 44 in 100 of a voice's
    /// silent time, the program's 22.)</para>
    /// <para>A pure function of the plans and the seed (ruling D78).</para>
    /// </summary>
    public static class RestJoiningPlanner
    {
        /// <summary>The shortest phrase left between two planned rests, in minims. Palestrina's
        /// phrases of two semibreves or less are 0.4 in 100, nearly all at a movement's first
        /// bar; those of two and a half are the first he sings often.</summary>
        public const int LeastPhraseMinims = 5;

        /// <summary>Under this length, in minims, and from <see cref="LeastPhraseMinims"/> up,
        /// a phrase between two planned rests is repaired at
        /// <see cref="ShortPhraseRepairedShare"/> of its places: Palestrina sings phrases of
        /// two and a half to three and a half semibreves, but half as often as the plans
        /// left them.</summary>
        public const int ShortPhraseMinims = 8;

        /// <summary>The share of those places where the two rests are joined, or one taken
        /// away (fitted 2026-12-13, 96 pieces a set).</summary>
        public const double ShortPhraseRepairedShare = 0.55;

        /// <summary><paramref name="TooClose"/>: the places where two rests of a voice stood
        /// too close together; <paramref name="Joined"/> made one rest;
        /// <paramref name="TakenAway"/> one of the two taken away; <paramref name="LeftStanding"/>
        /// neither could be done.</summary>
        public sealed record Tally(int TooClose, int Joined, int TakenAway, int LeftStanding);

        public sealed record Result(
            IReadOnlyList<CadencePlanEntry>? CadencePlans,
            IReadOnlyList<Imitation.ImitationPlanEntry>? ImitationPlans,
            IReadOnlyList<SeamPlanEntry>? SeamPlans,
            Tally Tally);

        /// <summary>What made a planned rest, in the order in which one of two is taken away
        /// (the first named goes first).</summary>
        private enum Maker
        {
            MinimAfterAnArrival = 0,
            EntryWithNoStatement = 1,
            Seam = 2,
            LeadingEntryAtACadence = 3,
            EntryWithAStatement = 4,
            /// <summary>The user's own notes, a cadence plan's own silence, a silent bar of the
            /// plan's line, the piece's end: never taken away.</summary>
            Standing = 5,
        }

        private sealed record Rest(long From, long To, Maker Maker, object? Owner, bool MayJoin = true);

        private sealed class Group
        {
            public long From, To;
            public List<Rest> Rests = new();
        }

        public static Result Plan(
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            int voices,
            IReadOnlyList<CadencePlanEntry>? cadencePlans,
            IReadOnlyList<Imitation.ImitationPlanEntry>? imitationPlans,
            IReadOnlyList<SeamPlanEntry>? seamPlans,
            IReadOnlyList<Suspensions.SuspensionFigurePlan>? suspensionFigures,
            IReadOnlyList<ChordalBlockPlan>? chordalBlocks,
            IReadOnlyList<IReadOnlyCollection<int>?>? userRestGiven,
            long seed)
        {
            int n = cf.Count;
            if (n == 0 || voices <= 0 || ProbeForm == Form.AsBefore)
                return new Result(cadencePlans, imitationPlans, seamPlans, new Tally(0, 0, 0, 0));
            long minim = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE) / 2;
            int least = ProbeLeastPhraseMinims > 0 ? ProbeLeastPhraseMinims : LeastPhraseMinims;
            double shortShare = ProbeShortPhraseRepairedShare ?? ShortPhraseRepairedShare;
            bool TooClose(int slot, Group before, Group after)
            {
                long sung = after.From - before.To;
                if (sung < least * minim) return true;
                return sung < ShortPhraseMinims * minim && LineEndingClosePlanner.Roll(seed, (int)(before.To / minim), slot, 0x18D) < shortShare;
            }
            var cadences = cadencePlans?.ToList();
            var points = imitationPlans?.ToList();
            var seams = seamPlans?.ToList();
            long StartOf(int g) => cf[g].StartChronons;
            long EndOf(int g) => cf[g].StartChronons + cf[g].LengthChronons;
            long pieceEnd = EndOf(n - 1);
            int PhraseOf(long time)
            {
                for (int p = 0; p < phrases.Count; p++)
                    if ((ulong)time >= phrases[p].Start && (ulong)time < phrases[p].End) return p;
                return Math.Max(0, phrases.Count - 1);
            }

            int tooClose = 0, joined = 0, takenAway = 0;
            var leftStanding = new HashSet<(int Slot, long Place)>();
            // One place at a time, the earliest first, the plans read anew after each change;
            // every change takes one place away, so the loop ends (the bound is a guard).
            for (int round = 0; round < 4 * n * voices; round++)
            {
                var groups = new List<Group>[voices];
                for (int v = 0; v < voices; v++) groups[v] = RestsOf(v);
                (int Slot, Group Before, Group After)? found = null;
                for (int v = 0; v < voices; v++)
                    for (int i = 1; i < groups[v].Count; i++)
                    {
                        var (a, b) = (groups[v][i - 1], groups[v][i]);
                        if (!TooClose(v, a, b) || leftStanding.Contains((v, a.To))) continue;
                        if (found is null || a.To < found.Value.Before.To) found = (v, a, b);
                        break;
                    }
                if (found is not { } place) break;
                tooClose++;
                if (ProbeForm != Form.TakeAwayOnly && Join(place.Slot, place.Before, place.After, groups)) joined++;
                else if (TakeOneAway(place.Slot, place.Before, place.After)) takenAway++;
                else leftStanding.Add((place.Slot, place.Before.To));
            }
            return new Result(cadences, points, seams, new Tally(tooClose, joined, takenAway, leftStanding.Count));

            // The voice's planned rests, those that touch or overlap made one group.
            List<Group> RestsOf(int slot)
            {
                var rests = new List<Rest>();
                void Bars(IEnumerable<int> given, Maker maker, object? owner, bool mayJoin = true)
                {
                    foreach (int g in given)
                        if (g >= 0 && g < n) rests.Add(new Rest(StartOf(g), EndOf(g), maker, owner, mayJoin));
                }
                if (points is not null)
                    foreach (var point in points)
                        foreach (var entry in point.Entries)
                        {
                            if (entry.Slot != slot) continue;
                            var maker = entry.Pins.Count == 0 ? Maker.EntryWithNoStatement : Maker.EntryWithAStatement;
                            int from = entry.RestFromGivenIndex(point.FirstGivenIndex);
                            // The piece's opening: a voice silent until it enters.
                            if (from == 0) maker = Maker.Standing;
                            if (entry.EntryGivenIndex > from)
                                Bars(Enumerable.Range(from, entry.EntryGivenIndex - from), maker, entry);
                            int half = entry.HalfRestGivenIndex(point.FirstGivenIndex);
                            if (half >= 0 && half < n)
                                rests.Add(new Rest(StartOf(half) + cf[half].LengthChronons / 2, EndOf(half), Maker.Standing, entry, false));
                            foreach (var sh in entry.Shapes)
                                if (Imitation.ImitationPlanner.BeginsWithARest(entry, sh) && sh.GivenIndex >= 0 && sh.GivenIndex < n)
                                    rests.Add(new Rest(StartOf(sh.GivenIndex), StartOf(sh.GivenIndex) + minim, maker, entry));
                        }
                if (seams is not null)
                    foreach (var seam in seams)
                    {
                        if (!seam.RestingSlots.Contains(slot)) continue;
                        int last = seam.RestEntryGivenIndex - 1;
                        int whole = seam.RestEndsAtBarMiddle ? last : last + 1;
                        int from = Math.Max(0, seam.RestFromGivenIndex);
                        if (whole > from) Bars(Enumerable.Range(from, whole - from), Maker.Seam, seam);
                        if (seam.RestEndsAtBarMiddle && last >= from && last < n)
                            rests.Add(new Rest(StartOf(last), StartOf(last) + minim, Maker.Seam, seam));
                    }
                if (cadences is not null)
                    foreach (var cadence in cadences)
                        foreach (var vp in cadence.Voices)
                        {
                            if (vp.Slot != slot) continue;
                            bool pass = cadence.LineEnding && vp.Pins.Count == 0;
                            // C204 thirty-first amendment: a voice silent from the piece's beginning stays so until its place.
                            bool opens = pass && (vp.RestGiven?.Contains(0) == true || vp.Shapes.Any(sh => sh.GivenIndex == 0));
                            if (opens) pass = false;
                            if (vp.RestGiven is { } silent)
                                Bars(silent, pass ? Maker.LeadingEntryAtACadence : Maker.Standing, cadence, mayJoin: !opens);
                            foreach (var sh in vp.Shapes)
                                if (sh.Shape == GivenNoteRhythm.RestThenNote && sh.GivenIndex >= 0 && sh.GivenIndex < n)
                                    rests.Add(new Rest(StartOf(sh.GivenIndex), StartOf(sh.GivenIndex) + minim,
                                        pass ? Maker.MinimAfterAnArrival : Maker.Standing, cadence, !opens));
                        }
                if (userRestGiven is not null && slot < userRestGiven.Count && userRestGiven[slot] is { } owned)
                    Bars(owned, Maker.Standing, null, mayJoin: false);
                // A silent bar of the plan's line (a full stop, a breath), and the piece's end.
                for (int g = 1; g < n; g++)
                    if (StartOf(g) - EndOf(g - 1) >= minim)
                        rests.Add(new Rest(EndOf(g - 1), StartOf(g), Maker.Standing, null, false));
                rests.Add(new Rest(pieceEnd, pieceEnd + minim, Maker.Standing, null, false));

                var made = new List<Group>();
                foreach (var rest in rests.OrderBy(r => r.From).ThenBy(r => r.To))
                {
                    if (made.Count > 0 && rest.From <= made[^1].To)
                    {
                        made[^1].To = Math.Max(made[^1].To, rest.To);
                        made[^1].Rests.Add(rest);
                    }
                    else made.Add(new Group { From = rest.From, To = rest.To, Rests = { rest } });
                }
                return made;
            }

            // The given notes between the two rests, the one whose first half is rested among them.
            List<int> Between(Group before, Group after) => Enumerable.Range(0, n)
                .Where(g => StartOf(g) < after.From && EndOf(g) > before.To).ToList();

            // Whether a plan fixes a tone or a rhythm for the voice there. The rhythm a resting
            // pass gave a bar (a minim of rest, the arrival's one note) is part of that rest.
            bool Held(int slot, int g)
            {
                if (cadences is not null)
                    foreach (var cadence in cadences)
                        foreach (var vp in cadence.Voices)
                        {
                            if (vp.Slot != slot || (cadence.LineEnding && vp.Pins.Count == 0)) continue;
                            if (vp.Pins.Any(pin => pin.GivenIndex == g) || vp.Shapes.Any(sh => sh.GivenIndex == g)) return true;
                        }
                if (points is not null)
                    foreach (var point in points)
                        foreach (var entry in point.Entries)
                        {
                            if (entry.Slot != slot) continue;
                            if (entry.BreathTones.Any(b => b.StartChronons < EndOf(g) && b.StartChronons + b.LengthChronons > StartOf(g))) return true;
                            if (entry.Pins.Count == 0) continue;
                            if (entry.Pins.Any(pin => pin.GivenIndex == g) || entry.Shapes.Any(sh => sh.GivenIndex == g)) return true;
                        }
                if (suspensionFigures is not null)
                    foreach (var figure in suspensionFigures)
                        if ((figure.HeldSlot == slot || figure.StrikerSlot == slot) && (figure.GivenIndex == g || figure.GivenIndex - 1 == g)) return true;
                if (chordalBlocks is not null)
                    foreach (var block in chordalBlocks)
                        if (g >= block.FirstGivenIndex && g < block.EndGivenIndex) return true;
                return false;
            }

            bool Join(int slot, Group before, Group after, List<Group>[] groups)
            {
                if (before.Rests.Any(r => !r.MayJoin) || after.Rests.Any(r => !r.MayJoin)) return false;
                var bars = Between(before, after);
                if (bars.Count == 0 || bars.Any(g => Held(slot, g))) return false;
                // At least two other voices sing in every bar of the new silence (in a piece of
                // two voices, the other one).
                int needed = Math.Min(2, voices - 1);
                foreach (int g in bars)
                {
                    int singing = 0;
                    for (int v = 0; v < voices; v++)
                        if (v != slot && !groups[v].Any(r => r.From < EndOf(g) && r.To > StartOf(g))) singing++;
                    if (singing < needed) return false;
                }
                var silent = new HashSet<int>(bars);
                // What the first rest's plan gave the bars between goes: its minim of rest, and
                // an entry that states nothing, whose whole bars of rest stay.
                if (seams is not null)
                    for (int i = 0; i < seams.Count; i++)
                        if (seams[i].RestingSlots.Contains(slot) && seams[i].RestEndsAtBarMiddle && silent.Contains(seams[i].RestEntryGivenIndex - 1))
                            seams[i] = seams[i] with { RestEndsAtBarMiddle = false };
                if (points is not null)
                    for (int i = 0; i < points.Count; i++)
                    {
                        var point = points[i];
                        var gone = point.Entries.Where(e => e.Slot == slot && e.Pins.Count == 0 && e.BreathTones.Count == 0
                            && silent.Contains(e.EntryGivenIndex)).ToList();
                        if (gone.Count == 0) continue;
                        foreach (var entry in gone)
                            for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex; g++)
                                if (g >= 0) silent.Add(g);
                        points[i] = point with { Entries = point.Entries.Where(e => !gone.Contains(e)).ToList() };
                    }
                points?.RemoveAll(point => point.Entries.Count == 0);
                cadences ??= new();
                cadences.RemoveAll(c => c.LineEnding && c.Voices.All(vp => vp.Slot == slot && vp.Pins.Count == 0 && vp.RestGiven is null
                    && vp.Shapes.Count > 0 && vp.Shapes.All(sh => silent.Contains(sh.GivenIndex))));
                int first = silent.Min();
                cadences.Add(new CadencePlanEntry(PhraseOf(StartOf(first)), CadenceGrade.Weakened, cf[first].Pitch,
                    new[]
                    {
                        new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                            Array.Empty<PlannedShape>(), Array.Empty<PlannedPitch>(), RestGiven: silent.OrderBy(g => g).ToList()),
                    },
                    LineEnding: true));
                return true;
            }

            // The rest whose makers may be taken away most readily goes; of two alike the shorter.
            bool TakeOneAway(int slot, Group before, Group after)
            {
                var goes = new[] { before, after }
                    .Where(group => group.Rests.All(r => r.Maker != Maker.Standing))
                    .OrderBy(group => group.Rests.Max(r => (int)r.Maker)).ThenBy(group => group.To - group.From)
                    .FirstOrDefault();
                if (goes is null) return false;
                foreach (var owner in goes.Rests.Select(r => r.Owner!).Distinct().ToList())
                    switch (owner)
                    {
                        case SeamPlanEntry seam:
                            seams![seams.IndexOf(seam)] = seam with
                            {
                                RestingSlots = seam.RestingSlots.Where(s => s != slot).ToArray(),
                                RestEndsAtBarMiddle = false,
                            };
                            break;
                        case CadencePlanEntry cadence:
                            cadences!.Remove(cadence);
                            break;
                        case Imitation.ImitationEntry entry:
                            int at = points!.FindIndex(point => point.Entries.Contains(entry));
                            if (at < 0) break;
                            points[at] = points[at] with
                            {
                                Entries = entry.Pins.Count == 0
                                    ? points[at].Entries.Where(e => !ReferenceEquals(e, entry)).ToList()
                                    : points[at].Entries.Select(e => ReferenceEquals(e, entry) ? WithNoRest(entry) : e).ToList(),
                            };
                            if (points[at].Entries.Count == 0) points.RemoveAt(at);
                            break;
                    }
                return true;
            }
        }

        /// <summary>The entry sung into with no rest before it: a first tone that stood after a
        /// minim of rest is the second minim of its bar.</summary>
        private static Imitation.ImitationEntry WithNoRest(Imitation.ImitationEntry entry)
        {
            var late = entry.Shapes.Where(sh => Imitation.ImitationPlanner.BeginsWithARest(entry, sh)).Select(sh => sh.GivenIndex).ToHashSet();
            return entry with
            {
                RestMinims = 0,
                EntryAtBarMiddle = false,
                Shapes = entry.Shapes.Select(sh => !late.Contains(sh.GivenIndex) ? sh
                    : sh with { Shape = sh.Shape == GivenNoteRhythm.SuspensionAttack ? GivenNoteRhythm.TwoNotesTied : GivenNoteRhythm.TwoNotes }).ToList(),
                Pins = entry.Pins.Select(pin => late.Contains(pin.GivenIndex) ? pin with { AttackOrdinal = 1 } : pin).ToList(),
            };
        }

        internal enum Form { Program = 0, AsBefore = 1, TakeAwayOnly = 2 }

        /// <summary>Test switch, per thread; <see cref="Form.Program"/> in the app: the plans
        /// left as they were drawn, or one of two close rests always taken away.</summary>
        [ThreadStatic] internal static Form ProbeForm;

        /// <summary>Test switch, per thread; 0 in the app: another least phrase, in minims.</summary>
        [ThreadStatic] internal static int ProbeLeastPhraseMinims;

        /// <summary>Test switch, per thread; null in the app: another
        /// <see cref="ShortPhraseRepairedShare"/>.</summary>
        [ThreadStatic] internal static double? ProbeShortPhraseRepairedShare;
    }
}
