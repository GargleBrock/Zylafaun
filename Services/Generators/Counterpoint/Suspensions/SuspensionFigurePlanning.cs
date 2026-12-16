using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Services.Generators.Counterpoint.Suspensions
{
    // ─────────────────────────────────────────────────────────────────────────
    // The suspension figure planner (ruling C105, stage one, 2026-11-02).
    //
    // The measured failure it corrects: the search composes the voices in
    // phases (soprano, then bass, then the inner voices), so a held note's
    // striker and its resolution are fitted by voices that never heard each
    // other — preferences for the suspension (C102) and for the step down
    // after a held note (C103) lifted held notes graded a suspension only from
    // 0.6% to 13.8% against the corpus's 43.8%, and suspensions to 6.5 per 100
    // semibreves against 25.5.
    //
    // The corpus's figure (SuspensionProfileProbe, four-voice movements): a
    // voice prepares a note on the weak minim, holds it over the bar line, a
    // second voice strikes against it there, and the held note steps down a
    // minim later. The planner places that figure ahead, as the cadence
    // planner places cadences: which given note, which two voices, which
    // dissonance — drawn from the corpus's tables. The engine realizes it as
    // the held voice's prescribed rhythm (the sung preparation tied over, the
    // resolution on the weak half), a striking voice that must attack at the
    // bar line, and three requirements on the pitches the search chooses (the
    // drawn dissonance at the strike, the step down at the resolution), with
    // a per-figure abandonment valve like the cadence pins'.
    //
    // Pure function of (given notes, phrases, free slots, the other plans,
    // tables, seed) — no search state, no UI (ruling D78).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The dissonance the striking voice makes against the held
    /// tone, as an interval class (compound intervals reduced).</summary>
    public enum SuspensionInterval
    {
        /// <summary>Five semitones.</summary>
        Fourth,
        /// <summary>Ten or eleven semitones — the mode decides which.</summary>
        Seventh,
        /// <summary>One or two semitones — the mode decides which.</summary>
        SecondOrNinth,
        /// <summary>Six semitones.</summary>
        Tritone,
    }

    /// <summary>Ruling C113: what the striking voice does at the moment the
    /// held note resolves — the corpus's agent of a suspension struck on the
    /// semibreve line (the planned figure's form) holds its note through the
    /// resolution 87.7% of the time, moves by step (two semitones or fewer, a
    /// repetition included) 7.6%, leaps 4.8%.</summary>
    public enum StrikerMotion
    {
        /// <summary>No attack of its own at the resolution.</summary>
        Hold,
        /// <summary>An attack at the resolution within two semitones of its strike note.</summary>
        Step,
        /// <summary>An attack at the resolution more than two semitones from its strike note.</summary>
        Leap,
    }

    /// <summary>One planned suspension: at the start of given note
    /// <paramref name="GivenIndex"/> the striking voice strikes against the
    /// held voice's note, prepared on the weak half of the given note before
    /// and held over the bar line; the held note steps down on the weak half
    /// of <paramref name="GivenIndex"/>. <paramref name="HeldAbove"/> says
    /// which voice is the higher (the held voice lies above the striker in
    /// register order). <paramref name="StrikerAtResolution"/> (ruling C113)
    /// says what the striking voice does when the held note resolves.</summary>
    public sealed record SuspensionFigurePlan(
        int GivenIndex,
        int HeldSlot,
        int StrikerSlot,
        bool HeldAbove,
        SuspensionInterval Interval,
        StrikerMotion StrikerAtResolution = StrikerMotion.Hold);

    /// <summary>The corpus's figures for one voice count: the gap from one
    /// suspension's strike to the next in whole semibreves (0 = struck
    /// together), the held and striking voices by register rank (0 = top),
    /// the dissonance struck, held above the striker and held below, and
    /// (ruling C113) the striking voice's motion at the resolution. Weights
    /// are measured counts, normalized at draw time.</summary>
    public sealed record SuspensionFigureTable(
        IReadOnlyList<(int Semibreves, double Weight)> Gaps,
        IReadOnlyList<(int HeldRank, int StrikerRank, double Weight)> Pairs,
        IReadOnlyList<(SuspensionInterval Interval, double Weight)> HeldAbove,
        IReadOnlyList<(SuspensionInterval Interval, double Weight)> HeldBelow,
        IReadOnlyList<(StrikerMotion Motion, double Weight)>? StrikerAtResolution = null)
    {
        /// <summary>The striker-motion table in force: the record's own, or the
        /// corpus's one table (<see cref="SuspensionFigureTables.StrikerMotionCounts"/>).</summary>
        public IReadOnlyList<(StrikerMotion Motion, double Weight)> StrikerMotions
            => StrikerAtResolution ?? SuspensionFigureTables.StrikerMotionCounts;
    }

    /// <summary>The planner's user-facing values (C20.6: values are data).
    /// Ruling C104: the defaults are the corpus's figures.</summary>
    public sealed record SuspensionFigurePlannerOptions(bool PlanFigures = true)
    {
        public static SuspensionFigurePlannerOptions PracticeDefault { get; } = new();
    }

    /// <summary>
    /// The corpus's tables, measured 2026-11-02 over the Palestrina corpus
    /// (`SuspensionProfileProbe.ProfileTheFigurePlanTables`, the §4 grammar's
    /// held suspensions, 1,319 movements). Voices by their number in the
    /// score, read as register order (0 = the top voice). A voice count the
    /// corpus barely has (2, 7, 8) takes the nearest measured count's table,
    /// its ranks folded onto the texture's.
    /// </summary>
    public static class SuspensionFigureTables
    {
        private static readonly (SuspensionInterval, double)[] Above3 =
            { (SuspensionInterval.Fourth, 554), (SuspensionInterval.Seventh, 358), (SuspensionInterval.Tritone, 72), (SuspensionInterval.SecondOrNinth, 52) };
        private static readonly (SuspensionInterval, double)[] Below3 =
            { (SuspensionInterval.SecondOrNinth, 213), (SuspensionInterval.Fourth, 1), (SuspensionInterval.Seventh, 1) };
        private static readonly (SuspensionInterval, double)[] Above4 =
            { (SuspensionInterval.Fourth, 5765), (SuspensionInterval.Seventh, 4257), (SuspensionInterval.SecondOrNinth, 799), (SuspensionInterval.Tritone, 514) };
        private static readonly (SuspensionInterval, double)[] Below4 =
            { (SuspensionInterval.SecondOrNinth, 1261), (SuspensionInterval.Seventh, 33), (SuspensionInterval.Fourth, 7), (SuspensionInterval.Tritone, 2) };
        private static readonly (SuspensionInterval, double)[] Above5 =
            { (SuspensionInterval.Fourth, 4750), (SuspensionInterval.Seventh, 3474), (SuspensionInterval.SecondOrNinth, 717), (SuspensionInterval.Tritone, 352) };
        private static readonly (SuspensionInterval, double)[] Below5 =
            { (SuspensionInterval.SecondOrNinth, 1091), (SuspensionInterval.Seventh, 54), (SuspensionInterval.Fourth, 10), (SuspensionInterval.Tritone, 1) };
        private static readonly (SuspensionInterval, double)[] Above6 =
            { (SuspensionInterval.Fourth, 2484), (SuspensionInterval.Seventh, 1973), (SuspensionInterval.SecondOrNinth, 395), (SuspensionInterval.Tritone, 144) };
        private static readonly (SuspensionInterval, double)[] Below6 =
            { (SuspensionInterval.SecondOrNinth, 506), (SuspensionInterval.Seventh, 26), (SuspensionInterval.Fourth, 3), (SuspensionInterval.Tritone, 1) };

        private static readonly (int, double)[] Gaps3 =
        {
            (0, 50), (1, 292), (2, 172), (3, 171), (4, 117), (5, 68), (6, 64), (7, 56), (8, 52), (9, 38),
            (10, 26), (11, 15), (12, 18), (13, 9), (14, 9), (15, 4), (16, 6), (17, 4), (18, 3), (19, 2), (21, 1),
        };
        private static readonly (int, double)[] Gaps4 =
        {
            (0, 781), (1, 3624), (2, 1937), (3, 1376), (4, 1069), (5, 767), (6, 736), (7, 472), (8, 384), (9, 261),
            (10, 182), (11, 132), (12, 103), (13, 56), (14, 78), (15, 35), (16, 35), (17, 25), (18, 21), (19, 16),
            (20, 11), (21, 10), (22, 9), (23, 5), (24, 6), (25, 6), (26, 5), (27, 5), (28, 1), (29, 1), (31, 2),
            (32, 1), (33, 1), (36, 1), (37, 1), (44, 1),
        };
        private static readonly (int, double)[] Gaps5 =
        {
            (0, 823), (1, 2972), (2, 1686), (3, 1162), (4, 922), (5, 670), (6, 575), (7, 325), (8, 208), (9, 162),
            (10, 110), (11, 76), (12, 70), (13, 31), (14, 43), (15, 36), (16, 22), (17, 18), (18, 15), (19, 9),
            (20, 12), (21, 11), (22, 7), (23, 5), (24, 2), (26, 4), (27, 2), (28, 1), (29, 3),
        };
        private static readonly (int, double)[] Gaps6 =
        {
            (0, 534), (1, 1456), (2, 821), (3, 579), (4, 493), (5, 344), (6, 269), (7, 190), (8, 184), (9, 94),
            (10, 76), (11, 60), (12, 43), (13, 43), (14, 31), (15, 21), (16, 20), (17, 12), (18, 9), (19, 9),
            (20, 8), (21, 5), (22, 5), (23, 4), (25, 4), (26, 4), (27, 3), (30, 2), (34, 2), (44, 1), (46, 1),
        };

        /// <summary>Ruling C113: the striking voice at the resolution of a
        /// suspension STRUCK ON THE SEMIBREVE LINE — the planned figure's own
        /// form — measured 2026-11-04 over every movement
        /// (`obj\suspension-agent-by-place.ps1`, the analyzer's
        /// agent-of-suspension events against the held note's resolution
        /// onset; 19,507 of the corpus's 26,964 agents strike on the line):
        /// holds 87.7%, moves by step 7.6%, leaps 4.8%. (Struck off the line,
        /// the other 27.7%, the striker is a moving crotchet or minim: it holds
        /// 4.9%, steps 88.6%, leaps 6.5% — not this figure.) One table for
        /// every voice count (the session's choice: not measured by voice
        /// count or voice).</summary>
        public static readonly IReadOnlyList<(StrikerMotion Motion, double Weight)> StrikerMotionCounts =
            new (StrikerMotion, double)[]
            {
                (StrikerMotion.Hold, 17106), (StrikerMotion.Step, 1473), (StrikerMotion.Leap, 928),
            };

        private static readonly (int, int, double)[] Pairs3 =
            { (1, 2, 478), (0, 2, 414), (2, 1, 120), (1, 0, 97), (0, 1, 94), (2, 0, 48) };
        private static readonly (int, int, double)[] Pairs4 =
        {
            (0, 3, 2900), (2, 3, 2479), (1, 3, 2364), (0, 2, 1331), (1, 2, 1189), (3, 2, 615),
            (0, 1, 499), (2, 1, 438), (1, 0, 383), (2, 0, 185), (3, 1, 181), (3, 0, 74),
        };
        private static readonly (int, int, double)[] Pairs5 =
        {
            (1, 4, 1503), (0, 4, 1491), (2, 4, 1248), (3, 4, 1193), (0, 3, 822), (1, 3, 744), (0, 2, 566),
            (2, 3, 558), (1, 2, 498), (3, 2, 328), (4, 3, 247), (0, 1, 226), (2, 1, 212), (1, 0, 210),
            (4, 2, 166), (3, 1, 148), (3, 0, 121), (2, 0, 121), (4, 1, 32), (4, 0, 15),
        };
        private static readonly (int, int, double)[] Pairs6 =
        {
            (2, 5, 618), (0, 5, 547), (1, 5, 501), (3, 5, 472), (0, 4, 399), (4, 5, 386), (1, 4, 314),
            (2, 4, 294), (0, 3, 256), (1, 3, 211), (3, 4, 211), (2, 3, 209), (0, 2, 143), (1, 2, 127),
            (4, 3, 109), (5, 4, 97), (2, 1, 93), (3, 2, 70), (2, 0, 67), (0, 1, 65), (1, 0, 63), (3, 1, 57),
            (5, 3, 52), (4, 2, 41), (4, 0, 38), (3, 0, 37), (4, 1, 28), (5, 2, 13), (5, 1, 9), (5, 0, 5),
        };

        /// <summary>The table for a texture of <paramref name="voiceCount"/>
        /// voices. Two voices take the three-voice table's top and bottom
        /// pairs; seven or more take the six-voice table, its bottom rank
        /// moved to the texture's bottom voice.</summary>
        public static SuspensionFigureTable For(int voiceCount)
        {
            switch (voiceCount)
            {
                case <= 2:
                    return new SuspensionFigureTable(Gaps3,
                        Pairs3.Where(p => p.Item1 != 1 && p.Item2 != 1)
                            .Select(p => (p.Item1 == 2 ? 1 : 0, p.Item2 == 2 ? 1 : 0, p.Item3)).ToArray(),
                        Above3, Below3);
                case 3: return new SuspensionFigureTable(Gaps3, Pairs3, Above3, Below3);
                case 4: return new SuspensionFigureTable(Gaps4, Pairs4, Above4, Below4);
                case 5: return new SuspensionFigureTable(Gaps5, Pairs5, Above5, Below5);
                case 6: return new SuspensionFigureTable(Gaps6, Pairs6, Above6, Below6);
                default:
                    int bottom = voiceCount - 1;
                    return new SuspensionFigureTable(Gaps6,
                        Pairs6.Select(p => (p.Item1 == 5 ? bottom : p.Item1, p.Item2 == 5 ? bottom : p.Item2, p.Item3)).ToArray(),
                        Above6, Below6);
            }
        }
    }

    /// <summary>Ruling C140 sixth amendment: what became of the drawn figures
    /// that did not fit the standing notes, by the option of the agent's list
    /// that settled each. Filled by <see cref="SuspensionFigurePlanner.Plan"/>
    /// when the caller passes one; read for the report to the user.</summary>
    public sealed class FigureMisfitTally
    {
        /// <summary>Drawn figures that fit as drawn.</summary>
        public int FitAsDrawn { get; set; }
        /// <summary>Placed one given note (a bar) earlier or later.</summary>
        public int Moved { get; set; }
        /// <summary>Given to a different pair of voices at the same place.</summary>
        public int OtherPair { get; set; }
        /// <summary>The striking voice sings a minim, not the whole bar.</summary>
        public int Shortened { get; set; }
        /// <summary>A different dissonance of the same figure.</summary>
        public int Substituted { get; set; }
        /// <summary>Left out: the list said so, or nothing on it fitted.</summary>
        public int LeftOut { get; set; }
        /// <summary>The given notes where the list said to stop and ask; the
        /// amanuensis mode is not built, so the figure is left out there.</summary>
        public List<int> AwaitingUser { get; } = new();

        /// <summary>Drawn figures that did not fit as drawn.</summary>
        public int Misfits => Moved + OtherPair + Shortened + Substituted + LeftOut + AwaitingUser.Count;
    }

    /// <summary>Builds the piece's suspension figures (deterministic).</summary>
    public static class SuspensionFigurePlanner
    {
        private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <summary>Test tap (C105 first amendment): the drawn figures refused because no
        /// pitches could carry them against the standing voices, counted over this thread's
        /// calls; a probe sets it to zero before a piece.</summary>
        [ThreadStatic] internal static int NotFitted;

        /// <summary>A planned figure's role for one voice at one given note.</summary>
        private enum Role : byte { None, Preparation, Held, Strike }

        /// <param name="soundingFixedCenters">The mean pitch of each fixed
        /// voice that SOUNDS (a retained cantus); they take register ranks but
        /// are never planned. Empty when the cantus is a silent scaffold.</param>
        /// <param name="table">Null = the corpus's table for the texture's
        /// voice count.</param>
        public static IReadOnlyList<SuspensionFigurePlan> Plan(
            IReadOnlyList<VoiceEvent> given,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            IReadOnlyList<double> soundingFixedCenters,
            IReadOnlyList<CadencePlanEntry>? cadencePlans,
            IReadOnlyList<ImitationPlanEntry>? imitationPlans,
            IReadOnlyList<SeamPlanEntry>? seamPlans,
            SuspensionFigurePlannerOptions options,
            long seed,
            SuspensionFigureTable? table = null,
            // Ruling C105 first amendment (2026-11-17): the standing voices the
            // figure must fit (the chant where the plans are made on a silent
            // frame, any other standing material) and the mode's pitch classes.
            // Null or empty = no test, the planner as it stood.
            IReadOnlyList<IReadOnlyList<VoiceEvent>>? standingVoices = null,
            IReadOnlyList<int>? scalePitchClasses = null,
            // Ruling C140 sixth amendment (2026-11-18): the agent's list "When a
            // Figure Does Not Fit", the options to try in order where a drawn
            // figure does not fit the standing notes. Null = the planner as it
            // stood (the next voice pair, then the next place, until one fits).
            IReadOnlyList<FigureMisfitOption>? misfitOrder = null,
            FigureMisfitTally? tally = null)
        {
            if (given is null) throw new ArgumentNullException(nameof(given));
            if (phrases is null) throw new ArgumentNullException(nameof(phrases));
            if (freeSlots is null) throw new ArgumentNullException(nameof(freeSlots));
            soundingFixedCenters ??= Array.Empty<double>();
            int voiceCount = freeSlots.Count + soundingFixedCenters.Count;
            if (!options.PlanFigures || given.Count < 2 || freeSlots.Count < 2)
                return Array.Empty<SuspensionFigurePlan>();
            table ??= SuspensionFigureTables.For(voiceCount);

            // Register ranks over every sounding voice, 0 = top; a rank held by
            // a fixed voice maps to no slot.
            var centers = new List<(double Center, int Slot)>();
            for (int s = 0; s < freeSlots.Count; s++)
                centers.Add(((freeSlots[s].Window.Lowest + freeSlots[s].Window.Highest) / 2.0, s));
            foreach (double c in soundingFixedCenters) centers.Add((c, -1));
            var slotOfRank = centers.OrderByDescending(c => c.Center).Select(c => c.Slot).ToArray();

            // Phrase membership, by the same start arithmetic the engine uses.
            var phraseOf = new int[given.Count];
            for (int g = 0; g < given.Count; g++)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)given[g].StartChronons) p = i; else break;
                phraseOf[g] = p;
            }

            // What the other plans hold, per voice and given note: a voice is
            // free for a figure where no plan prescribes its rhythm, pins its
            // pitch or silences it.
            var blocked = new bool[freeSlots.Count, given.Count];
            var tiesOverForced = new bool[freeSlots.Count, given.Count];
            void Block(int slot, int g)
            {
                if (slot >= 0 && slot < freeSlots.Count && g >= 0 && g < given.Count) blocked[slot, g] = true;
            }
            if (cadencePlans is not null)
                foreach (var entry in cadencePlans)
                    foreach (var vp in entry.Voices)
                    {
                        foreach (var s in vp.Shapes)
                        {
                            Block(vp.Slot, s.GivenIndex);
                            if (vp.Slot >= 0 && vp.Slot < freeSlots.Count && s.GivenIndex >= 0 && s.GivenIndex < given.Count
                                && VoiceRhythmGrid.ShapeTiesOver(s.Shape))
                                tiesOverForced[vp.Slot, s.GivenIndex] = true;
                        }
                        foreach (var pin in vp.Pins) Block(vp.Slot, pin.GivenIndex);
                    }
            if (imitationPlans is not null)
                foreach (var point in imitationPlans)
                    foreach (var entry in point.Entries)
                    {
                        foreach (var s in entry.Shapes)
                        {
                            Block(entry.Slot, s.GivenIndex);
                            if (entry.Slot >= 0 && entry.Slot < freeSlots.Count && s.GivenIndex >= 0 && s.GivenIndex < given.Count
                                && VoiceRhythmGrid.ShapeTiesOver(s.Shape))
                                tiesOverForced[entry.Slot, s.GivenIndex] = true;
                        }
                        foreach (var pin in entry.Pins) Block(entry.Slot, pin.GivenIndex);
                        for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex; g++) Block(entry.Slot, g);
                        if (entry.HalfRestGivenIndex(point.FirstGivenIndex) is int half and >= 0) Block(entry.Slot, half);
                    }
            if (seamPlans is not null)
                foreach (var seam in seamPlans)
                    foreach (int slot in seam.RestingSlots)
                        for (int g = Math.Max(0, seam.RestFromGivenIndex); g < seam.RestEntryGivenIndex; g++)
                            Block(slot, g);

            bool OneSemibreve(int g) => given[g].LengthChronons == Semibreve && given[g].StartChronons % Semibreve == 0;
            bool LastOfPhrase(int g) => g + 1 >= given.Count || phraseOf[g + 1] != phraseOf[g];
            // A figure's strike stands at the start of g: the preparation in g − 1
            // of the same phrase, the two abutting, both one semibreve long, and
            // g not the phrase's closing given note (the cadence's own place).
            bool PlaceFits(int g)
                => g >= 1 && phraseOf[g - 1] == phraseOf[g] && !LastOfPhrase(g)
                   && OneSemibreve(g - 1) && OneSemibreve(g)
                   && given[g - 1].StartChronons + given[g - 1].LengthChronons == given[g].StartChronons;

            var role = new Role[freeSlots.Count, given.Count];
            bool Florid(int slot) => freeSlots[slot].Species == SpeciesLevel.Florid;
            bool HeldFits(int slot, int g)
                => Florid(slot)
                   && !blocked[slot, g - 1] && !blocked[slot, g]
                   && role[slot, g - 1] == Role.None && role[slot, g] == Role.None;
            bool StrikerFits(int slot, int g)
                => Florid(slot)
                   && !blocked[slot, g] && role[slot, g] == Role.None
                   // the striker must not be tied into the bar line it strikes on
                   && !tiesOverForced[slot, g - 1] && role[slot, g - 1] != Role.Held;

            // Ruling C105 first amendment: can ANY pitches carry the figure at g
            // against the standing voices? Tested by pitch class (the registers
            // are the search's to choose, so a fourth and a fifth both pass):
            // some striking tone of the mode, and a held tone the drawn
            // dissonance away from it, such that (a) the held tone is consonant
            // with every standing note sounding when it is prepared (the middle
            // of g − 1) or struck before the bar line, (b) the striking tone is
            // consonant with every standing note sounding at the bar line or
            // struck while it sounds (the whole of g when the striker holds,
            // its first half otherwise), and (c) the tone the held note steps
            // down to is consonant with every standing note sounding at the
            // middle of g. No standing voices = every place fits.
            int[] scale = scalePitchClasses is { Count: > 0 }
                ? scalePitchClasses.Select(pc => ((pc % 12) + 12) % 12).Distinct().OrderBy(x => x).ToArray()
                : Array.Empty<int>();
            bool testStanding = standingVoices is { Count: > 0 } && scale.Length >= 5;
            static bool ClassConsonant(int a, int b)
            {
                int iv = (((a - b) % 12) + 12) % 12;
                return iv is 0 or 3 or 4 or 5 or 7 or 8 or 9;
            }
            bool StandingClear(long from, long to, int pitchClass)
            {
                foreach (var voice in standingVoices!)
                    foreach (var e in voice)
                    {
                        long s = e.StartChronons, en = s + e.LengthChronons;
                        if (((s <= from && from < en) || (s > from && s < to)) && !ClassConsonant(pitchClass, e.Pitch))
                            return false;
                    }
                return true;
            }
            bool FigureFitsStanding(int g, bool heldAbove, SuspensionInterval interval, StrikerMotion motion)
            {
                if (!testStanding) return true;
                long barLine = given[g].StartChronons;
                long prepStart = given[g - 1].StartChronons + given[g - 1].LengthChronons / 2;
                long middle = barLine + given[g].LengthChronons / 2;
                long strikerEnd = motion == StrikerMotion.Hold ? barLine + given[g].LengthChronons : middle;
                int[] sizes = interval switch
                {
                    SuspensionInterval.Fourth => new[] { 5 },
                    SuspensionInterval.Seventh => new[] { 10, 11 },
                    SuspensionInterval.SecondOrNinth => new[] { 1, 2 },
                    _ => new[] { 6 },
                };
                foreach (int strikerClass in scale)
                {
                    if (!StandingClear(barLine, strikerEnd, strikerClass)) continue;
                    foreach (int size in sizes)
                    {
                        int heldClass = (((heldAbove ? strikerClass + size : strikerClass - size) % 12) + 12) % 12;
                        int at = Array.IndexOf(scale, heldClass);
                        if (at < 0) continue;
                        int resolutionClass = scale[(at + scale.Length - 1) % scale.Length];
                        if (StandingClear(prepStart, barLine, heldClass)
                            && StandingClear(middle, middle + 1, resolutionClass))
                            return true;
                    }
                }
                return false;
            }

            var draw = new Random(unchecked((int)(seed ^ (seed >> 32)) ^ 0xC105));
            double totalGap = table.Gaps.Sum(x => x.Weight);
            int DrawGap()
            {
                double r = draw.NextDouble() * totalGap;
                foreach (var (semibreves, weight) in table.Gaps)
                {
                    r -= weight;
                    if (r < 0) return semibreves;
                }
                return table.Gaps[^1].Semibreves;
            }
            SuspensionInterval DrawInterval(bool heldAbove)
            {
                var list = heldAbove ? table.HeldAbove : table.HeldBelow;
                double r = draw.NextDouble() * list.Sum(x => x.Weight);
                foreach (var (interval, weight) in list)
                {
                    r -= weight;
                    if (r < 0) return interval;
                }
                return list[^1].Interval;
            }
            // Ruling C113: what the striker does at the resolution, one draw
            // per figure from the corpus's counts.
            StrikerMotion DrawStrikerMotion()
            {
                var list = table.StrikerMotions;
                double r = draw.NextDouble() * list.Sum(x => x.Weight);
                foreach (var (motion, weight) in list)
                {
                    r -= weight;
                    if (r < 0) return motion;
                }
                return list[^1].Motion;
            }

            // The voice pairs in a drawn order: weighted, without replacement.
            // Null when the pool is spent; otherwise a pair whose voices can take
            // the figure at g by the other plans (the standing notes not asked).
            (int Held, int Striker, bool HeldAbove)? NextPair(List<(int HeldRank, int StrikerRank, double Weight)> pool, int g)
            {
                while (pool.Count > 0)
                {
                    double r = draw.NextDouble() * pool.Sum(x => x.Weight);
                    int k = 0;
                    for (; k < pool.Count - 1; k++)
                    {
                        r -= pool[k].Weight;
                        if (r < 0) break;
                    }
                    var (heldRank, strikerRank, _) = pool[k];
                    pool.RemoveAt(k);
                    if (heldRank >= slotOfRank.Length || strikerRank >= slotOfRank.Length) continue;
                    int held = slotOfRank[heldRank], striker = slotOfRank[strikerRank];
                    if (held < 0 || striker < 0 || held == striker) continue;
                    if (!HeldFits(held, g) || !StrikerFits(striker, g)) continue;
                    return (held, striker, heldRank < strikerRank);
                }
                return null;
            }

            // Ruling C140 sixth amendment: a drawn figure that does not fit the
            // standing notes goes down the agent's list, one option at a time;
            // the first option that gives a figure fitting the standing notes
            // takes it. Leave it out, or stop and ask (not built: the place is
            // marked for the user and the figure left out), ends the list; so
            // does its end. Each option changes ONE thing of the drawn figure.
            SuspensionFigurePlan? Resolve(int g, int held, int striker, bool heldAbove,
                SuspensionInterval interval, StrikerMotion motion,
                List<(int HeldRank, int StrikerRank, double Weight)> pool)
            {
                foreach (var option in misfitOrder!)
                {
                    switch (option)
                    {
                        case FigureMisfitOption.ForgoFigure:
                            if (tally is not null) tally.LeftOut++;
                            return null;
                        case FigureMisfitOption.AskInAmanuensisMode:
                            tally?.AwaitingUser.Add(g);
                            return null;
                        case FigureMisfitOption.MoveFigure:
                            // One given note (a bar) earlier, then later; the
                            // same voices, dissonance and striker.
                            foreach (int moved in new[] { g - 1, g + 1 })
                                if (moved >= 1 && moved < given.Count && PlaceFits(moved)
                                    && HeldFits(held, moved) && StrikerFits(striker, moved)
                                    && FigureFitsStanding(moved, heldAbove, interval, motion))
                                {
                                    if (tally is not null) tally.Moved++;
                                    return new SuspensionFigurePlan(moved, held, striker, heldAbove, interval, motion);
                                }
                            break;
                        case FigureMisfitOption.OtherVoicePair:
                            // The pairs not yet drawn at this place, each with its
                            // own dissonance drawn; the same striker motion.
                            while (NextPair(pool, g) is { } next)
                            {
                                var (h2, s2, above2) = next;
                                var interval2 = DrawInterval(above2);
                                if (FigureFitsStanding(g, above2, interval2, motion))
                                {
                                    if (tally is not null) tally.OtherPair++;
                                    return new SuspensionFigurePlan(g, h2, s2, above2, interval2, motion);
                                }
                            }
                            break;
                        case FigureMisfitOption.ShortenStrikingNote:
                            // A striker drawn to hold the bar sings a minim and
                            // steps at the resolution instead.
                            if (motion == StrikerMotion.Hold
                                && FigureFitsStanding(g, heldAbove, interval, StrikerMotion.Step))
                            {
                                if (tally is not null) tally.Shortened++;
                                return new SuspensionFigurePlan(g, held, striker, heldAbove, interval, StrikerMotion.Step);
                            }
                            break;
                        case FigureMisfitOption.SubstituteFigure:
                            // The other dissonances the corpus has for this
                            // pair's position, most frequent first.
                            foreach (var (other, weight) in (heldAbove ? table.HeldAbove : table.HeldBelow)
                                         .Where(x => x.Interval != interval && x.Weight > 0)
                                         .OrderByDescending(x => x.Weight))
                                if (FigureFitsStanding(g, heldAbove, other, motion))
                                {
                                    if (tally is not null) tally.Substituted++;
                                    return new SuspensionFigurePlan(g, held, striker, heldAbove, other, motion);
                                }
                            break;
                    }
                }
                if (tally is not null) tally.LeftOut++;
                return null;
            }

            var plans = new List<SuspensionFigurePlan>();
            long cursor = given[0].StartChronons;
            int leftOutAt = 0;   // the last place the list left a figure out: not drawn at again
            int gap = DrawGap();
            while (true)
            {
                long target = cursor + gap * Semibreve;
                int g = 1;
                while (g < given.Count && (given[g].StartChronons < target || g <= leftOutAt)) g++;
                SuspensionFigurePlan? placed = null;
                bool settled = false;   // the list left the figure out: draw the next one
                for (; g < given.Count && placed is null && !settled; g++)
                {
                    if (!PlaceFits(g)) continue;
                    var pool = table.Pairs.ToList();
                    while (placed is null && !settled && NextPair(pool, g) is { } pair)
                    {
                        var (held, striker, heldAbove) = pair;
                        var interval = DrawInterval(heldAbove);
                        var motion = DrawStrikerMotion();
                        if (FigureFitsStanding(g, heldAbove, interval, motion))
                        {
                            placed = new SuspensionFigurePlan(g, held, striker, heldAbove, interval, motion);
                            if (tally is not null) tally.FitAsDrawn++;
                            break;
                        }
                        NotFitted++;
                        // As it stood: the next pair, then the next place.
                        if (misfitOrder is null) continue;
                        placed = Resolve(g, held, striker, heldAbove, interval, motion, pool);
                        if (placed is null)
                        {
                            settled = true;
                            leftOutAt = g;
                            cursor = given[g].StartChronons;
                        }
                    }
                }
                if (placed is not null)
                {
                    int at = placed.GivenIndex;
                    role[placed.HeldSlot, at - 1] = Role.Preparation;
                    role[placed.HeldSlot, at] = Role.Held;
                    role[placed.StrikerSlot, at] = Role.Strike;
                    plans.Add(placed);
                    cursor = Math.Max(cursor, given[at].StartChronons);
                }
                else if (!settled) break;
                gap = DrawGap();
            }
            // A figure moved a bar earlier can stand before the one placed
            // last; the plans are read in order of their given notes.
            return plans.OrderBy(p => p.GivenIndex).ToList();
        }
    }
}
