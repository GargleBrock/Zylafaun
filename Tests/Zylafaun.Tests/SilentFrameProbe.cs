using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (SILENT_FRAME_AGENT a stored agent's name, _SEEDS how many,
/// _OUT the report, _SAVE a folder for the pieces), 2026-11-14, his "let's do B first": the
/// engine's existing silent whole-note frame (the Chant paraphrase source) carrying the clock,
/// with a commissioned chant sounding against it in its written rhythm as standing material
/// (the Apply-over-a-span path). Measures whether voices are written and how far their rhythm
/// is their own.
/// </summary>
public class SilentFrameProbe
{

    /// <summary>The values the program is built with, read once before any test switch
    /// changes them (ruling C188 ninth amendment's four values).</summary>
    private static class BuiltC188
    {
        internal static readonly double LowPriced = JointVoiceSearchEngine.SecondOverTheLowestVoicesSecondPricedShare;
        internal static readonly double LowPrice = JointVoiceSearchEngine.SecondOverTheLowestVoicesSecondPrice;
        internal static readonly double Sixth = JointVoiceSearchEngine.SixthAtTheCadenceArrivalRefusedShare;
        internal static readonly double Third = JointVoiceSearchEngine.ThirdDoubledAtTheCadenceArrivalRefusedShare;
        internal static readonly double Fifth = JointVoiceSearchEngine.FifthDoubledAtTheCadenceArrivalRefusedShare;
        internal static readonly double NoFifth = JointVoiceSearchEngine.NoFifthAtTheCadenceArrivalRefusedShare;
        internal static readonly double HeldOn = Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.HeldOnOverTheArrivalShare;
        internal static readonly double HeldOnBar = Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.HeldOnThroughTheArrivalBarShare;
        internal static readonly double HeldFourthWeight = Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.HeldFourthWeightFactor;
        internal static readonly double FifthStays = Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.FifthStaysWeightFactor;
        internal static readonly int HoldAlone = JointVoiceSearchEngine.HeldOverTheArrivalTriedAloneTimes;
        internal static readonly double FifthAfter = JointVoiceSearchEngine.FifthHeldAfterTheSearchShare;
        internal static readonly double FourthAfter = JointVoiceSearchEngine.FourthHeldAfterTheSearchShare;
        internal static readonly double NextNote = JointVoiceSearchEngine.FourthInTheNextNotesPlaceShare;
        internal static readonly double SixthBeside = JointVoiceSearchEngine.SixthBesideTheHeldFourthShare;
        internal static readonly double FifthKept = JointVoiceSearchEngine.FifthKeptAfterTheSearchShare;
        internal static readonly double Places = JointVoiceSearchEngine.PlacesChangedAtTheCadenceArrivalRefusedShare;
    }
    // Ruling C130, first stage: Palestrina's bar rhythms with their counts in the census
    // stand in the app since ruling C154 (ByLengthPitchTogetherWritingSettings.BarRhythms), where the
    // ByLengthPitchTogether writing technique reads them; the test program reads the same table.

    // ByLengthPitchTogether (2026-11-15): how long a note is in Palestrina by the crotchet place
    // of the bar where it is struck (BarRhythmCensusProbe.NoteLengthByPlace; shares in
    // percent). Lengths in crotchets. Quavers are not on the test program's lattice, so
    // a note on the second or fourth crotchet is a crotchet.
    private static readonly (int Crotchets, double Weight)[][] NoteLengthsByPlace =
    {
        new[] { (1, 6.1), (2, 35.0), (3, 8.5), (4, 37.8), (6, 3.7), (8, 8.8) },
        new[] { (1, 100.0) },
        new[] { (1, 10.9), (2, 63.1), (3, 7.8), (4, 18.0) },
        new[] { (1, 100.0) },
    };

    // SILENT_FRAME_CHANT_REFUSALS_OUT (2026-11-30, later evening): the chant notes refused under
    // a held note on the app's path, counted over every piece of a run.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> ChantRefusals = new();
    // SILENT_FRAME_LINE_CLOSES_OUT (2026-12-07, ruling C179): what the planner made of the line
    // endings of every piece's first attempt, and each planned tone the search gave up, by the
    // gates that refused it; written to that file. With SILENT_FRAME_DUMP set, seed 1 of each
    // mode also gets 'line closes seed 01.txt' in its dump folder: the planner's account of
    // every line ending.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> LineCloseCounts = new();

    /// <summary>The rests one request's plans hand the search (2026-12-10), each counted by the
    /// plan it comes from, where it ends (a bar's start, or its middle where the voice's next
    /// bar is a minim of rest and a note) and its length in minims. A voice's silence from
    /// the piece's first given note on is counted apart (no rest inside a voice).</summary>
    private static void CountPlannedRests(JointVoiceSearchRequest req, Action<string, long> count)
    {
        var cf = req.FixedVoices[0].Events;
        int n = cf.Count, voices = req.FreeSlots.Count;
        long minim = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
        const int Entry = 1, Seam = 2, Cadence = 4, Leader = 8, User = 16, Delay = 32;
        var source = new Dictionary<int, int>[voices];
        var middle = new Dictionary<int, int>[voices];
        var halfStart = new HashSet<int>[voices];
        for (int s = 0; s < voices; s++) { source[s] = new(); middle[s] = new(); halfStart[s] = new(); }
        void Rest(int s, int g, int flag)
        {
            if (s < 0 || s >= voices || g < 0 || g >= n) return;
            source[s][g] = source[s].GetValueOrDefault(g) | flag;
        }
        void Middle(int s, int g, int flag)
        {
            if (s < 0 || s >= voices || g < 0 || g >= n) return;
            middle[s][g] = middle[s].GetValueOrDefault(g) | flag;
        }
        if (req.ImitationPlans is { } points)
            foreach (var point in points)
                foreach (var entry in point.Entries)
                {
                    for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex; g++)
                        Rest(entry.Slot, g, entry.RestMinims < 0 ? Delay : Entry);
                    int half = entry.HalfRestGivenIndex(point.FirstGivenIndex);
                    if (half >= 0 && entry.Slot >= 0 && entry.Slot < voices) halfStart[entry.Slot].Add(half);
                    foreach (var sh in entry.Shapes)
                        if (sh.Shape == GivenNoteRhythm.RestThenNote)
                            Middle(entry.Slot, sh.GivenIndex, entry.EntryAtBarMiddle ? Entry : Leader);
                }
        if (req.SeamPlans is { } seams)
            foreach (var seam in seams)
                foreach (int slot in seam.RestingSlots)
                {
                    // A rest marked to end at a bar's middle keeps its last given note where
                    // no entry's rest holds it (the search's own reading).
                    int last = seam.RestEntryGivenIndex - 1;
                    bool atMiddle = seam.RestEndsAtBarMiddle && last >= Math.Max(0, seam.RestFromGivenIndex)
                        && slot >= 0 && slot < voices && (source[slot].GetValueOrDefault(last) & (Entry | Delay)) == 0;
                    for (int g = Math.Max(0, seam.RestFromGivenIndex); g < (atMiddle ? last : seam.RestEntryGivenIndex); g++)
                        Rest(slot, g, Seam);
                    if (atMiddle) Middle(slot, last, Seam);
                }
        if (req.CadencePlans is { } cadences)
            foreach (var cadence in cadences)
                foreach (var vp in cadence.Voices)
                {
                    if (vp.RestGiven is { } silent)
                        foreach (int g in silent)
                            Rest(vp.Slot, g, cadence.LineEnding && vp.Pins.Count == 0 ? Leader : Cadence);
                    foreach (var sh in vp.Shapes)
                        if (sh.Shape == GivenNoteRhythm.RestThenNote) Middle(vp.Slot, sh.GivenIndex, Cadence);
                }
        if (req.UserRestGiven is { } user)
            for (int s = 0; s < voices && s < user.Count; s++)
                if (user[s] is { } owned)
                    foreach (int g in owned) Rest(s, g, User);

        static string Names(int flags)
        {
            var parts = new List<string>();
            if ((flags & Entry) != 0) parts.Add("before an entry");
            if ((flags & Delay) != 0) parts.Add("an entry's whole delay");
            if ((flags & Seam) != 0) parts.Add("at a seam");
            if ((flags & Leader) != 0) parts.Add("the leading voice at a full cadence");
            if ((flags & Cadence) != 0) parts.Add("a cadence plan's own");
            if ((flags & User) != 0) parts.Add("the user's notes");
            return string.Join(" + ", parts);
        }
        void Counted(int flags, bool opening, bool endsAtMiddle, long minims)
        {
            string length = minims >= 9 ? "9 minims or more" : $"{minims} minim(s)";
            string place = endsAtMiddle ? "middle" : "start";
            if (opening) { count($"7 planned rests: from the piece's start ({Names(flags)})", 1); return; }
            count("7 planned rests: all", 1);
            count($"7 planned rests: ends at a bar's {place}", 1);
            count($"7 planned rests, by plan: {Names(flags)}", 1);
            count($"7 planned rests, by plan: {Names(flags)}; ends at a bar's {place}", 1);
            count($"7 planned rests, by plan and length: {Names(flags)}; ends at a bar's {place}; {length}", 1);
        }
        for (int s = 0; s < voices; s++)
        {
            var used = new HashSet<int>();
            foreach (int a in source[s].Keys.OrderBy(g => g))
            {
                if (source[s].ContainsKey(a - 1)) continue;
                int b = a, flags = 0;
                while (source[s].ContainsKey(b)) { flags |= source[s][b]; b++; }
                // [a, b) rested whole; the bar after it may begin with a minim of rest.
                long length = (b < n ? cf[b].StartChronons : cf[n - 1].StartChronons + cf[n - 1].LengthChronons) - cf[a].StartChronons;
                bool endsAtMiddle = middle[s].TryGetValue(b, out int middleFlags);
                if (endsAtMiddle) { length += minim; flags |= middleFlags; used.Add(b); }
                if (halfStart[s].Contains(a - 1)) length += minim;
                if (b >= n) continue;
                Counted(flags, a == 0, endsAtMiddle, length / minim);
            }
            foreach (var (g, flags) in middle[s])
                if (!used.Contains(g)) Counted(flags, false, true, 1);
        }
    }

    /// <summary>The plans of the last request built, for the dump (2026-12-13): which plan
    /// silences a voice and which holds its bars. <c>R|voice|from|to|plan</c> a planned rest,
    /// <c>H|voice|from|to|plan|rhythm</c> a bar whose rhythm or tone a plan fixes; from and to
    /// in chronons.</summary>
    private static void WritePlanLines(StringBuilder into, JointVoiceSearchRequest req)
    {
        var cf = req.FixedVoices[0].Events;
        int n = cf.Count, voices = req.FreeSlots.Count;
        long minim = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;
        void Rest(int s, int g, string plan, bool firstMinimOnly = false, bool secondHalf = false)
        {
            if (s < 0 || s >= voices || g < 0 || g >= n) return;
            long from = cf[g].StartChronons + (secondHalf ? cf[g].LengthChronons / 2 : 0);
            long to = firstMinimOnly ? cf[g].StartChronons + minim : cf[g].StartChronons + cf[g].LengthChronons;
            into.AppendLine($"R|{req.FreeSlots[s].Name}|{from}|{to}|{plan}");
        }
        void Hold(int s, int g, string plan, string rhythm)
        {
            if (s < 0 || s >= voices || g < 0 || g >= n) return;
            into.AppendLine($"H|{req.FreeSlots[s].Name}|{cf[g].StartChronons}|{cf[g].StartChronons + cf[g].LengthChronons}|{plan}|{rhythm}");
        }
        if (req.ImitationPlans is { } points)
            foreach (var point in points)
                foreach (var entry in point.Entries)
                {
                    for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex; g++)
                        Rest(entry.Slot, g, "before an entry");
                    Rest(entry.Slot, entry.HalfRestGivenIndex(point.FirstGivenIndex), "before an entry", secondHalf: true);
                    foreach (var sh in entry.Shapes)
                        if (sh.Shape == GivenNoteRhythm.RestThenNote)
                            Rest(entry.Slot, sh.GivenIndex, entry.EntryAtBarMiddle ? "before an entry" : "before the leading entry at a cadence", firstMinimOnly: true);
                    foreach (int g in entry.Pins.Select(pin => pin.GivenIndex).Concat(entry.Shapes.Select(sh => sh.GivenIndex)).Distinct().OrderBy(g => g))
                        Hold(entry.Slot, g, entry.Pins.Count == 0 ? "an entry with no statement" : "an entry's statement",
                            entry.Shapes.Where(sh => sh.GivenIndex == g).Select(sh => sh.Shape.ToString()).FirstOrDefault() ?? "-");
                }
        if (req.SeamPlans is { } seams)
            foreach (var seam in seams)
                foreach (int slot in seam.RestingSlots)
                    for (int g = Math.Max(0, seam.RestFromGivenIndex); g < seam.RestEntryGivenIndex; g++)
                        Rest(slot, g, "at a seam", firstMinimOnly: seam.RestEndsAtBarMiddle && g == seam.RestEntryGivenIndex - 1);
        if (req.CadencePlans is { } cadences)
            foreach (var cadence in cadences)
                foreach (var vp in cadence.Voices)
                {
                    string plan = !cadence.LineEnding ? $"a cadence ({cadence.Grade}, {vp.Role})"
                        : vp.Pins.Count > 0 ? "a close at a line ending" : "the pass at a full cadence";
                    if (vp.RestGiven is { } silent)
                        foreach (int g in silent)
                            Rest(vp.Slot, g, cadence.LineEnding && vp.Pins.Count == 0 ? "before the leading entry at a cadence" : "a cadence plan's own");
                    foreach (var sh in vp.Shapes)
                        if (sh.Shape == GivenNoteRhythm.RestThenNote)
                            Rest(vp.Slot, sh.GivenIndex, cadence.LineEnding && vp.Pins.Count == 0 ? "a minim after an arrival" : "a cadence plan's own", firstMinimOnly: true);
                    foreach (int g in vp.Pins.Select(pin => pin.GivenIndex).Concat(vp.Shapes.Select(sh => sh.GivenIndex)).Distinct().OrderBy(g => g))
                        Hold(vp.Slot, g, plan + (vp.Pins.Any(pin => pin.GivenIndex == g && pin.ClosingTone) ? ", the arrival" : ""),
                            vp.Shapes.Where(sh => sh.GivenIndex == g).Select(sh => sh.Shape.ToString()).FirstOrDefault() ?? "-");
                }
        if (req.ChordalBlocks is { } blocks)
            foreach (var block in blocks)
                for (int g = block.FirstGivenIndex; g < block.EndGivenIndex; g++)
                    for (int s = 0; s < voices; s++) Hold(s, g, "a chordal block", "-");
    }

    internal static void ReadC187Switches()
    {
        // SILENT_FRAME_C188=stay (ruling C188): the voice that rises stays the one the cadence's plan names.
        // "four": no formula for three voices. "yield=N": the give-up limit of a formula's parts. Several, separated by commas.
        string[] c188 = (Environment.GetEnvironmentVariable("SILENT_FRAME_C188") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.ProbeFourVoicesOnly = c188.Contains("four");
        // "noentry": a cadence at which a point's entry fixes a voice's notes takes no formula.
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.ProbeNoEntryAgreement = c188.Contains("noentry");
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.ProbeLowestVoiceAsPlanned = c188.Contains("lowest");
        JointVoiceSearchEngine.YieldingPinFailureLimit = c188.Where(x => x.StartsWith("yield=")).Select(x => int.Parse(x[6..])).DefaultIfEmpty(2).First();
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.ProbeRisingVoiceStays = c188.Contains("stay");
        // "req=N": the count of decisions left with no note at which a voice's required tones are given up.
        JointVoiceSearchEngine.RequiredToneFailureLimit = c188.Where(x => x.StartsWith("req=")).Select(x => int.Parse(x[4..])).DefaultIfEmpty(24).First();
        // "unr=N": the count of arrivals at the note before a fixed note of a formula cadence that found no note leading to it, at which that voice's part is given up.
        JointVoiceSearchEngine.FormulaToneUnreachableLimit = c188.Where(x => x.StartsWith("unr=")).Select(x => int.Parse(x[4..])).DefaultIfEmpty(48).First();
        // "dbl=X": the share of the bars with a sharpened note in which a free voice is refused the doubled second.
        JointVoiceSearchEngine.SecondDoubledUnderSharpenedNoteRefusedShare = c188.Where(x => x.StartsWith("dbl="))
            .Select(x => double.Parse(x[4..], System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(0.93).First();
        // "low=X": the same share where the voice that has the second is the lowest voice.
        JointVoiceSearchEngine.SecondOverTheLowestVoicesSecondRefusedShare = c188.Where(x => x.StartsWith("low="))
            .Select(x => double.Parse(x[4..], System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(0.0).First();
        // "oth=X": the share of the bars, lowest voice on the fifth, in which a free voice is refused every name but the second and the fifth.
        JointVoiceSearchEngine.OtherNamesOverTheFifthRefusedShare = c188.Where(x => x.StartsWith("oth="))
            .Select(x => double.Parse(x[4..], System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(0.9).First();
        // "two=X": the share of the bars at which four voices on two note names are refused.
        JointVoiceSearchEngine.TwoNamesUnderSharpenedNoteRefusedShare = c188.Where(x => x.StartsWith("two="))
            .Select(x => double.Parse(x[4..], System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(0.97).First();
        // "w2=X": the factor on the weight of a formula whose lowest voice comes from the second.
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.LowestOnTheSecondWeightFactor = c188.Where(x => x.StartsWith("w2="))
            .Select(x => double.Parse(x[3..], System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(6.0).First();
        // 2026-12-14, afternoon: "lowp=X" the share of the bars at which a free voice pays for the second over the
        // lowest voice's second, "lowprice=N" the price; "a6=X" the share of the cadences at which a free voice is
        // refused the sixth at the arrival, "a3=X" the share at which it is refused the doubled third there.
        // Without a switch each keeps the value the program is built with.
        double C188Value(string key, double built) => c188.Where(x => x.StartsWith(key + "="))
            .Select(x => double.Parse(x[(key.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty(built).First();
        JointVoiceSearchEngine.SecondOverTheLowestVoicesSecondPricedShare = C188Value("lowp", BuiltC188.LowPriced);
        JointVoiceSearchEngine.SecondOverTheLowestVoicesSecondPrice = C188Value("lowprice", BuiltC188.LowPrice);
        JointVoiceSearchEngine.SixthAtTheCadenceArrivalRefusedShare = C188Value("a6", BuiltC188.Sixth);
        JointVoiceSearchEngine.ThirdDoubledAtTheCadenceArrivalRefusedShare = C188Value("a3", BuiltC188.Third);
        // "a5=X" the share at which a free voice is refused the doubled fifth at the arrival, "a1=X" the share at
        // which it is refused the note that leaves the arrival's chord without a fifth.
        JointVoiceSearchEngine.FifthDoubledAtTheCadenceArrivalRefusedShare = C188Value("a5", BuiltC188.Fifth);
        JointVoiceSearchEngine.NoFifthAtTheCadenceArrivalRefusedShare = C188Value("a1", BuiltC188.NoFifth);
        // "nochord": a piece's formulas do not put the two chord rules under a sharpened note in force.
        JointVoiceSearchEngine.ProbeFormulaChordRulesOff = c188.Contains("nochord");
        // Ruling C188 tenth amendment: "nohold" no note is held into the bar of a cadence's arrival; "hold5=X" the
        // share of the lines staying on one note that hold it over the arrival, "hold5bar=X" the share of those held
        // to the end of the arrival's bar.
        JointVoiceSearchEngine.HeldOverTheArrivalAllowed = !c188.Contains("nohold");
        // "noexit": the note before a formula's tone is not judged by the exit rule (as before the tenth amendment).
        JointVoiceSearchEngine.ProbeFormulaExitLookAheadOff = c188.Contains("noexit");
        JointVoiceSearchEngine.ProbeHeldFourthAboveOff = c188.Contains("nofourth");
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.HeldOnOverTheArrivalShare = C188Value("hold5", BuiltC188.HeldOn);
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.HeldOnThroughTheArrivalBarShare = C188Value("hold5bar", BuiltC188.HeldOnBar);
        // "w4=X": the factor on the weight of a formula that holds the fourth; "holdalone=N": the visits at which the holding length is offered alone.
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.HeldFourthWeightFactor = C188Value("w4", BuiltC188.HeldFourthWeight);
        // "w55=X": the factor on the weight of a formula in which a voice stays on the fifth over the lowest voice's fifth.
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceFormulaPlanner.FifthStaysWeightFactor = C188Value("w55", BuiltC188.FifthStays);
        JointVoiceSearchEngine.HeldOverTheArrivalTriedAloneTimes = (int)C188Value("holdalone", BuiltC188.HoldAlone);
        // Eleventh amendment: "after5=X" the share of the fifths struck again at an arrival that the finished music holds,
        // "after4=X" the share of the fourths falling to the third there that it holds a minim longer.
        JointVoiceSearchEngine.FifthHeldAfterTheSearchShare = C188Value("after5", BuiltC188.FifthAfter);
        JointVoiceSearchEngine.FourthHeldAfterTheSearchShare = C188Value("after4", BuiltC188.FourthAfter);
        // Twelfth amendment: "afternext=X" the same where the third takes the next note's place, "after6=X" the share of the held
        // fourths beside which a sixth is struck.
        JointVoiceSearchEngine.FourthInTheNextNotesPlaceShare = C188Value("afternext", BuiltC188.NextNote);
        JointVoiceSearchEngine.SixthBesideTheHeldFourthShare = C188Value("after6", BuiltC188.SixthBeside);
        // "places=X" the share at which a voice is refused to change places, or octave, on the fifth.
        JointVoiceSearchEngine.PlacesChangedAtTheCadenceArrivalRefusedShare = C188Value("places", BuiltC188.Places);
        // "kept5=X" the share of the fifths left at an arrival that the finished music strikes again.
        JointVoiceSearchEngine.FifthKeptAfterTheSearchShare = C188Value("kept5", BuiltC188.FifthKept);
        // Ruling C190: "forms", "silent5", "openroot" (1 or 0), "opencons=N" crotchets, "opensixth", "openpass" shares,
        // "openlow=N" the price with "openlow5" and "openlow4" its parts. Without one the style's value stands.
        JointVoiceSearchEngine.ProbeOpeningAndForms.Clear();
        foreach (var (key, name) in new[] { ("forms", "OtherFormStraightAfterRefused"), ("silent5", "DiminishedFifthSilentUnderItsRootRefused"), ("openroot", "OpeningChordOnItsRoot"),
            ("opencons", "OpeningConsonantMinimsForCrotchets"), ("opensixth", "OpeningSixthRefusedShare"), ("openpass", "OpeningPassingDissonanceRefusedShare"),
            ("openlow", "OpeningLowestVoiceOtherDegreePrice"), ("openlow5", "OpeningLowestVoiceFifthPriceShare"), ("openlow4", "OpeningLowestVoiceFourthPriceShare"),
            // Ruling C191: "heldname", "heldback", "onename" (1 or 0), "heldpitch" a share, "heldleast=N" voices sounding; "helddouble" (1 or 0), its first amendment.
            ("heldname", "HeldDissonanceAgainstOneNoteNameRefused"), ("heldpitch", "HeldDissonanceOthersOnOnePitchRefusedShare"),
            ("heldback", "HeldDissonanceStraightBackRefused"), ("onename", "EveryVoiceOnOneNoteNameRefused"), ("helddouble", "HeldDissonanceDoubledRefused"),
            // Its second amendment: "againres", "againmin" (1 or 0).
            ("againres", "RestruckDissonanceResolutionSoundingRefused"), ("againmin", "RestruckDissonanceUnderAMinimRefused"),
            // Ruling C192: "returnheld", "qqminim" (1 or 0).
            ("returnheld", "ReturnToAPitchAnotherVoiceHoldsRefused"), ("qqminim", "CrotchetPairAtBarStartBetweenMinimsRefused"),
            // Ruling C193: "cluster4" (1 or 0).
            ("cluster4", "FourPitchesStepByStepNotStruckInParallelRefused"),
            // Ruling C196: "triadstep" (1 or 0).
            ("triadstep", "RootPositionTriadsByStepAsHeardRefused"),
            // Ruling C197: "allmove" (1 or 0).
            ("allmove", "EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused"),
            // Ruling C193 first amendment: "names4" (1 or 0).
            ("names4", "FourNoteNamesStepByStepStruckByThreeVoicesRefused") })
            if (C188Value(key, double.NaN) is var given && !double.IsNaN(given)) JointVoiceSearchEngine.ProbeOpeningAndForms[name] = given;
        JointVoiceSearchEngine.HeldDissonanceLeastVoices = (int)C188Value("heldleast", 3);
        // "againbeat3=0": a dissonance struck again is judged on the bar's first crotchet only, not on its third.
        JointVoiceSearchEngine.ProbeRestruckDissonanceOnTheFirstMinimOnly = C188Value("againbeat3", 1) <= 0;
        // "heldplanned=1": a note a plan fixes is judged as well.
        JointVoiceSearchEngine.ProbeHeldDissonanceJudgesPlannedNotes = C188Value("heldplanned", 0) > 0;
        JointVoiceSearchEngine.ProbeOpeningOfPlannedNotesToo = c188.Contains("openplanned");
        // "nolook": the note before a formula's note is not judged by whether that note can follow it.
        JointVoiceSearchEngine.ProbeFormulaLookAheadOff = c188.Contains("nolook");
        LineRefusalRules.ProbeTwoLeapsOneWayAllowed =
            Environment.GetEnvironmentVariable("SILENT_FRAME_TWO_LEAPS") == "allowed";
        if (Environment.GetEnvironmentVariable("SILENT_FRAME_C187") is not { Length: > 0 } prices) return;
        double[] p = prices.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        (JointVoiceSearchEngine.SecondLeapOneWayPrice, JointVoiceSearchEngine.ThirdVoiceOnOnePitchPrice, JointVoiceSearchEngine.CadenceChordTwoNamesPrice) = (p[0], p[1], p[2]);
        JointVoiceSearchEngine.ThirdVoiceUnderSharpenedNoteRefused = p.Length > 3 && p[3] > 0;
        JointVoiceSearchEngine.TwoNamesUnderSharpenedNoteRefused = p.Length > 4 && p[4] > 0;
        if (p.Length > 6) (JointVoiceSearchEngine.SecondLeapRefusedShare, JointVoiceSearchEngine.SecondLeapToFifthOrOctaveRefusedShare) = (p[5], p[6]);
    }

    [Fact]
    public void Measure()
    {
        string? agentName = Environment.GetEnvironmentVariable("SILENT_FRAME_AGENT");
        if (string.IsNullOrEmpty(agentName)) return;
        int seeds = int.Parse(Environment.GetEnvironmentVariable("SILENT_FRAME_SEEDS") ?? "8");
        string outPath = Environment.GetEnvironmentVariable("SILENT_FRAME_OUT") ?? "silent-frame.md";
        // SILENT_FRAME_MODES='Dorian;Hypodorian;...' (2026-11-27, his "I don't see much activity
        // on the CPU"): several modes in ONE run, every mode's seeds in one pool of 30, so that
        // a core freed by a finished piece takes the next piece at once. Run mode by mode, each
        // mode waited out its two or three slowest seeds with the other cores idle (about 3
        // cores busy on average). The text {mode} in SILENT_FRAME_DUMP names each mode's own
        // folder (made here), a saved piece's file name carries the mode, and each report line
        // begins with it. Unset = one mode, SILENT_FRAME_MODE, as before.
        string[]? modeList = Environment.GetEnvironmentVariable("SILENT_FRAME_MODES") is { Length: > 0 } modesText
            ? modesText.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : null;
        int modeCount = modeList?.Length ?? 1;
        if (modeList is not null && Environment.GetEnvironmentVariable("SILENT_FRAME_DUMP") is { Length: > 0 } dumpPattern)
            foreach (string modeName in modeList) Directory.CreateDirectory(dumpPattern.Replace("{mode}", modeName));
        // C156 eighth amendment: what became of every close the leading-note-tritone planner read
        // (planned, or why not), counted over the run and written beside the report.
        var tritoneCloses = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLeadingNoteTritoneTrace =
            why => tritoneCloses.AddOrUpdate(why, 1, (_, n) => n + 1);
        // C156 twelfth amendment: what became of every close the planner of the cadence
        // between two written voices read (planned and in which case, or why not). The
        // planner is asked several times a piece (each plan is made more than once), so the
        // counts are compared with each other, not read as closes a piece.
        var betweenCloses = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceBetweenWrittenVoices.ProbeTrace =
            why => betweenCloses.AddOrUpdate(why, 1, (_, n) => n + 1);
        // ... and, where the search gives up a voice's planned tones at such a close, which
        // voice's, at which of the chant's notes, and the rules that refused the tone.
        JointVoiceSearchEngine.ProbeBetweenWrittenPinRefusals =
            why => betweenCloses.AddOrUpdate("GIVEN UP BY THE SEARCH: " + why, 1, (_, n) => n + 1);
        // SILENT_FRAME_STYLE_SET (C156 fourth amendment, 2026-11-25): path=value;path=value,
        // values of the style Palestrina changed for this run THROUGH THE STYLE LIBRARY, as a
        // change made in the Style Library window is (the test run reads and writes no library
        // file), e.g. TextureProfile/ChordalBlocksPlanned=yes;TextureProfile/BlockTriadPrice=300.
        foreach (string pair in (Environment.GetEnvironmentVariable("SILENT_FRAME_STYLE_SET") ?? "")
                     .Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = pair.Split('=', 2);
            if (Zylafaun.Services.Styles.StyleLibrary.Current.Change(
                    Zylafaun.Services.Styles.StyleLibrary.Palestrina, kv[0].Trim(), kv[1].Trim()) is string refusal)
                throw new InvalidOperationException($"SILENT_FRAME_STYLE_SET '{pair}': {refusal}");
        }
        JointVoiceSearchEngine.ProbeFigureBreakdown = new System.Collections.Concurrent.ConcurrentDictionary<string, int[]>();
        // The diminished triad's rules and amounts are values of the style since ruling C156's
        // seventh amendment (2026-11-26): set them with SILENT_FRAME_STYLE_SET, for instance
        // SonorityProfile/DiminishedTriadsAdmitted=no, or
        // SonorityProfile/TritoneLeftTogetherOntoAFourth=no;SonorityProfile/DiminishedOverStandingLowestPrice=0
        // (the switch SILENT_FRAME_TRITONE_PARALLEL=fourth of the fifth amendment is that value).
        // SILENT_FRAME_DIMINISHED_ROOT=unbound (C156 sixth amendment): the diminished triad's
        // root is not bound, as the fifth amendment stood alone.
        JointVoiceSearchEngine.ProbeDiminishedRootUnbound =
            Environment.GetEnvironmentVariable("SILENT_FRAME_DIMINISHED_ROOT") == "unbound";
        string? saveTo = Environment.GetEnvironmentVariable("SILENT_FRAME_SAVE");
        // SILENT_FRAME_BUDGET a number: the search's allowance of work per phrase, times this
        // (note-by-note decisions hold several lengths for each pitch, so they take more tries).
        JointVoiceSearchEngine.ProbePhraseBudgetScale =
            double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_BUDGET"), out double budgetScale) ? budgetScale : 1.0;
        // SILENT_FRAME_PARALLEL (ruling C157, 2026-11-28): how a note in parallel fifths,
        // octaves or unisons is treated where the style refuses those rules. "refused" =
        // never a candidate; "last" = a candidate behind every other; unset or "forced" =
        // the built policy (a candidate only where no other note survives).
        JointVoiceSearchEngine.ProbeParallelPerfectPolicy = Environment.GetEnvironmentVariable("SILENT_FRAME_PARALLEL") switch
        {
            "refused" => JointVoiceSearchEngine.ParallelPerfectPolicy.Refused,
            "last" => JointVoiceSearchEngine.ParallelPerfectPolicy.LastInTheRanking,
            _ => null,
        };
        // SILENT_FRAME_PARALLEL_SENDBACKS a whole number: how many times a place where only
        // such notes survive is first treated as a dead end (unset = the built count).
        JointVoiceSearchEngine.ProbeParallelPerfectSendBacks =
            int.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_PARALLEL_SENDBACKS"), out int sendBacks) ? sendBacks : -1;
        // SILENT_FRAME_PARALLEL_PINS: "cadence-taken", "entry-taken" or "both-taken" = a tone
        // that a cadence plan / an imitation entry fixes is taken though it stands in such
        // motion (unset = refused, the built values).
        string parallelPins = Environment.GetEnvironmentVariable("SILENT_FRAME_PARALLEL_PINS") ?? "";
        JointVoiceSearchEngine.ProbeParallelCadencePinsRefused = parallelPins is "cadence-taken" or "both-taken" ? false : null;
        JointVoiceSearchEngine.ProbeParallelEntryPinsRefused = parallelPins is "entry-taken" or "both-taken" ? false : null;
        // The run's totals of the parallel-motion counts and of the plans and entries given
        // up, written to "<report>-parallel-totals.txt".
        var parallelTotals = new System.Collections.Concurrent.ConcurrentDictionary<string, long>(StringComparer.Ordinal);
        JointVoiceSearchEngine.ProbeRefusalTotals = parallelTotals;
        // SILENT_FRAME_PHASES (2026-11-23, his "develop the soprano line first and then go back
        // and create the remaining lines on an actual note-by-note basis: one voice chooses a
        // note and duration, the context is considered, the next voice to choose is selected"):
        // the order the voices are written in. Unset or 0 = the app's order (the top voice
        // whole, the bottom voice whole, then the inner voices in one pass); 3 = the top voice
        // whole, then every other voice in one pass; 2 = every voice in one pass. Within a
        // pass the next note goes to the voice whose last note ends first, and among voices
        // due at the same moment to the one with the fewest pitches left by the rules.
        JointVoiceSearchEngine.ProbePhaseShape =
            int.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_PHASES"), out int phaseShape) ? phaseShape : 0;
        // SILENT_FRAME_BAR_MIDDLE_FORMS (2026-12-08, C180 fifth amendment's measurement): which
        // forms of an entry at the middle of a bar are planned: 1 = the head on the second
        // minim of the arrival's bar, 2 = the entry in the bar after the arrival; unset = both.
        Zylafaun.Services.Generators.Counterpoint.Cadences.EntryAfterCadencePlanner.ProbeBarMiddleForms =
            int.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_BAR_MIDDLE_FORMS"), out int barMiddleForms) ? barMiddleForms : 3;
        // SILENT_FRAME_TABLE_NOTES_ONLY=on (2026-11-30, ruling C160's measurement of what stops
        // the search; acts only with the style value "Outer voices found together under note
        // by note" on): in the bars the table of completable notes covers, a voice is offered
        // only the notes the table itself allows, so it writes no dissonance of its own there.
        JointVoiceSearchEngine.ProbeCompletableTableNotesOnly =
            Environment.GetEnvironmentVariable("SILENT_FRAME_TABLE_NOTES_ONLY") == "on";
        // SILENT_FRAME_CHANT_UNDER_HOLD=free (2026-11-30, the same measurement): the chant's
        // notes that pass under a written voice's held note ask no resolution of the held
        // voice (the pair rule reads the chant's note at the held note's own strike, in place
        // of the chant's last note under the hold).
        JointVoiceSearchEngine.ProbeGivenVoiceUnderAHoldOwesNoExit =
            Environment.GetEnvironmentVariable("SILENT_FRAME_CHANT_UNDER_HOLD") == "free";
        // SILENT_FRAME_CHANT_MIDDLE=refused (2026-11-30, later evening; ruling C162 first
        // amendment): the chant's step figures on the bar's middle under a held note are
        // refused again, as before the amendment, so its effect is measured from one build.
        JointVoiceSearchEngine.ProbeChantMiddleStepFiguresRefused =
            Environment.GetEnvironmentVariable("SILENT_FRAME_CHANT_MIDDLE") == "refused";
        // SILENT_FRAME_CHANT_FACTOR a whole number (2026-11-29, his question whether the chant
        // should be measured at twice its lengths): on the app's path, the chant sounding as the
        // cantus firmus has every note this many times as long, its phrases kept (2 = the
        // ordinary crotchet read as a minim). Unset = 1, as written.
        CounterpointAgentDeployment.ProbeCantusLengthFactor =
            long.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_CHANT_FACTOR"), out long chantFactor) && chantFactor > 1
                ? chantFactor : 1;
        // SILENT_FRAME_SOUNDING_PASSING=off (ruling C159's measurement): where the chant sounds
        // under Note by note, the chant-passing rule is not put in force.
        ByLengthPitchTogetherWriting.ProbeSoundingChantPassingRuleOff =
            Environment.GetEnvironmentVariable("SILENT_FRAME_SOUNDING_PASSING") == "off";
        // SILENT_FRAME_RAISED_NOTES=in-mode (ruling C167's measurement, 2026-12-03): a raised
        // note the given melody sings (C sharp, F sharp, G sharp) is joined to the mode for
        // every voice again, as before the ruling, so its effect is measured from one build.
        CounterpointAssetAdapter.ProbeRaisedNotesJoinTheMode =
            Environment.GetEnvironmentVariable("SILENT_FRAME_RAISED_NOTES") == "in-mode";
        // SILENT_FRAME_AUGMENTED_SECOND=allowed (ruling C141 first amendment's measurement,
        // 2026-12-03): a raised tone may sound with the tone an augmented second below it
        // (G sharp with F), as before the amendment.
        JointVoiceSearchEngine.ProbeAugmentedSecondAllowed =
            Environment.GetEnvironmentVariable("SILENT_FRAME_AUGMENTED_SECOND") == "allowed";
        // SILENT_FRAME_RAISED_TO_E=allowed (ruling C170's measurement, 2026-12-04): a raised
        // leading tone is allowed also to a tone the mode closes on by the semitone from above
        // (D sharp to E), as before the ruling.
        LineRefusalRules.ProbeRaisedToneToASemitoneCloseAllowed =
            Environment.GetEnvironmentVariable("SILENT_FRAME_RAISED_TO_E") == "allowed";
        // SILENT_FRAME_SHARPENED_LEAPS=allowed (ruling C185's measurement, 2026-12-13): a voice
        // may leap to and from a sharpened tone by an interval Palestrina never uses there (C
        // up to G sharp), as before the ruling.
        LineRefusalRules.ProbeSharpenedToneLeapsAllowed =
            Environment.GetEnvironmentVariable("SILENT_FRAME_SHARPENED_LEAPS") == "allowed";
        // SILENT_FRAME_TWO_LEAPS=allowed (ruling C187's measurement, 2026-12-13): a voice may
        // make any two leaps in a row the same way, as before the ruling. SILENT_FRAME_C187
        // 'second leap,third voice on one pitch,cadence chord': the ruling's three prices.
        ReadC187Switches();
        ulong w = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        long q = (long)(w / 8);

        // SILENT_FRAME_AGENT='(preset)' (ruling C154): no stored agent, but a new agent on the
        // Late Renaissance polyphony preset with two voices above the Cantus voice and one below, as
        // the app's own measuring program builds it (GeneratedConsonantFourthProbe.MakeAgent).
        var stored = agentName == "(preset)"
            ? GeneratedConsonantFourthProbe.MakeAgent(2, 1) with { PlanSettings = CounterpointPlanSettings.Values.PracticeDefault }
            : CounterpointAgentLibrary.Instance.All.First(a => a.Name == agentName);
        var agent = stored with
        {
            PlanSettings = (stored.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault)
                with { SubjectSource = SubjectSourceApproach.ChantParaphrase },
        };
        // SILENT_FRAME_RULE_WEIGHTS='rule-id=value;rule-id=value' (ruling C153 first amendment,
        // 2026-11-22): the agent's own weights for the rules named, for fitting a rule of the
        // style's grammar by measurement. These are the style's parameters (the rows of the
        // Weights tab), not switches of the test program.
        if (Environment.GetEnvironmentVariable("SILENT_FRAME_RULE_WEIGHTS") is { Length: > 0 } ruleWeights)
        {
            var values = new Dictionary<string, double>(agent.RuleWeightValues, StringComparer.Ordinal);
            foreach (string part in ruleWeights.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] kv = part.Split('=');
                if (kv.Length != 2 || !ModalRuleCatalogue.All.Any(r => r.RuleId == kv[0]))
                    throw new InvalidOperationException($"SILENT_FRAME_RULE_WEIGHTS: '{part}' names no rule of the catalogue.");
                values[kv[0]] = double.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
            }
            agent = agent with { RuleWeightValues = values };
        }
        // SILENT_FRAME_ENTRY_REST=on (2026-11-16, his "measure the rests and bring them to his
        // rate"): a voice whose entry in a section is delayed rests until it enters, instead of
        // singing freely through the delay (C107's SingThroughEntryDelay off).
        if (Environment.GetEnvironmentVariable("SILENT_FRAME_ENTRY_REST") == "on")
            agent = agent with { PlanSettings = agent.PlanSettings! with { Imitation = agent.PlanSettings!.Imitation with { SingThroughEntryDelay = false } } };
        // SILENT_FRAME_SOURCE=melody (2026-11-22, his "yes, build the melody-as-source test"):
        // the chant is the source of the points' subjects and of the plan only. It is not heard
        // and judges no voice: it leaves the standing material, the C107 test that makes the
        // sounding chant an entry is off, it is taken out of the finished piece and of the note
        // file, and the agent writes its own count of voices (SILENT_FRAME_VOICES=minus1 does
        // not apply, since the chant takes no voice's place). Unset = the chant sounds as before.
        bool melodySource = Environment.GetEnvironmentVariable("SILENT_FRAME_SOURCE") == "melody";
        // SILENT_FRAME_VOICES=minus1: one free voice fewer, so the chant, the voice the
        // engine composes in the cantus's place and the rest make the agent's own count.
        string voicesLine = "texture: " + string.Join(", ", agent.TextureSection.Select(t => $"{t.TextureKey} above {t.FreeVoicesAbove} below {t.FreeVoicesBelow}"))
            + (melodySource ? "; source: melody (the chant is not heard)" : "; source: the chant sounds");
        if (Environment.GetEnvironmentVariable("SILENT_FRAME_VOICES") == "minus1" && !melodySource)
        {
            agent = agent with
            {
                // This agent leaves its counts to the style (two above, one below, seen in
                // the runs' voice names); one above and one below is that less one.
                TextureSection = agent.TextureSection.Select(t =>
                    t with { FreeVoicesAbove = (t.FreeVoicesAbove ?? 2) - 1, FreeVoicesBelow = t.FreeVoicesBelow ?? 1 }).ToList(),
            };
            voicesLine += " -> " + string.Join(", ", agent.TextureSection.Select(t => $"above {t.FreeVoicesAbove} below {t.FreeVoicesBelow}"));
        }
        var lines = new string[seeds * modeCount];
        // 2026-11-22, the melody-as-source grind: SILENT_FRAME_SUSPENSION_PREF a number = the
        // style's preference for a pitch that makes a held note a suspension (ruling C102; 30 in
        // the style); SILENT_FRAME_HELD_STEPDOWN_PREF='top,inner,bottom' = the style's preference
        // for the step down after a note held over the bar line (ruling C103). Unset = the style's.
        // (Not per thread in the engine: set once for the run, put back after it.)
        JointVoiceSearchEngine.ProbeHeldSuspensionPreference =
            double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_SUSPENSION_PREF"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double suspensionPref) ? suspensionPref : null;
        JointVoiceSearchEngine.ProbeHeldStepDownPreference =
            (Environment.GetEnvironmentVariable("SILENT_FRAME_HELD_STEPDOWN_PREF") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries) is { Length: 3 } stepDownPref
                ? stepDownPref.Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : null;
        // 2026-12-03 (ruling C165 eleventh amendment, the scouting pass built; the app's path
        // only). SILENT_FRAME_SCOUTING=off = the passage is not scouted, the melody read as
        // before (its shortest note a crotchet). SILENT_FRAME_LEAST_NOTES=12, 16 or 24 = the
        // least number of given notes a stretch needs for a limit of its own (the temporary
        // drop-down list's value; unset = the program's, 16). SILENT_FRAME_REST=left or through
        // = the answer given at every rest of a whole note's equivalent or longer, never to be
        // asked each time (unset = no one is asked: the melody sounds through).
        ByLengthPitchTogetherWriting.ProbeScoutingOff = Environment.GetEnvironmentVariable("SILENT_FRAME_SCOUTING") == "off";
        int leastNotesBefore = ByLengthPitchTogetherWriting.LeastGivenNotesOfAStretch;
        if (int.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_LEAST_NOTES"), out int leastNotes))
            ByLengthPitchTogetherWriting.LeastGivenNotesOfAStretch = leastNotes;
        var askAboutRestBefore = ByLengthPitchTogetherWriting.AskAboutRest;
        ByLengthPitchTogetherWriting.AskAboutRest = Environment.GetEnvironmentVariable("SILENT_FRAME_REST") switch
        {
            "left" => _ => new GivenMelodyRestAnswer(GivenMelodyRestChoice.HasLeft, AskEachTime: false),
            "through" => _ => new GivenMelodyRestAnswer(GivenMelodyRestChoice.SoundsThrough, AskEachTime: false),
            _ => null,
        };
        // The pieces are handed out ONE AT A TIME (no buffering): Parallel.For gives each
        // worker a range of pieces, and a worker held by a piece that runs to its time limit
        // kept the rest of its range waiting while other workers stood idle (2026-11-27: 240
        // pieces took 2 minutes 54 seconds with ranges).
        Parallel.ForEach(
            System.Collections.Concurrent.Partitioner.Create(Enumerable.Range(0, seeds * modeCount),
                System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering),
            new ParallelOptions { MaxDegreeOfParallelism = 30 }, i =>
        {
            // SILENT_FRAME_MODES: the modes in turn, each with the seeds 1 to the count.
            long seed = i % seeds + 1;
            // SILENT_FRAME_TRACE='seed,first bar,last bar' (2026-11-19): only that seed is
            // written, and every decision in those bars goes to 'trace seed NN.txt' in the
            // dump folder.
            List<string>? traceLines = null;
            if (Environment.GetEnvironmentVariable("SILENT_FRAME_TRACE") is { Length: > 0 } traceSpec)
            {
                string[] tr = traceSpec.Split(',');
                if (seed != long.Parse(tr[0])) { lines[i] = $"seed {seed}: not run (trace of seed {tr[0]})"; return; }
                traceLines = new List<string>();
                long wholeNote = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                JointVoiceSearchEngine.ProbeDecisionTraceFrom = (long.Parse(tr[1]) - 1) * wholeNote;
                JointVoiceSearchEngine.ProbeDecisionTraceTo = long.Parse(tr[2]) * wholeNote;
                var sink = traceLines;
                JointVoiceSearchEngine.ProbeDecisionTrace = line => sink.Add(line);
            }
            try
            {
                // SILENT_FRAME_MODE (ruling C152, 2026-11-22, his "never run tests on one mode only.
                // Every mode, both authentic and plagal"): Dorian, Hypodorian, Phrygian,
                // Hypophrygian, Lydian, Hypolydian, Mixolydian or Hypomixolydian. The chant is
                // commissioned in exactly that mode on its untransposed final (the plagal mode
                // is the church mode one above its authentic mode); unset = the agent's
                // default, Dorian on D. A name that is none of the eight stops the run.
                string? modeText = modeList is not null ? modeList[i / seeds] : Environment.GetEnvironmentVariable("SILENT_FRAME_MODE");
                string? dumpFolder = Environment.GetEnvironmentVariable("SILENT_FRAME_DUMP")?.Replace("{mode}", modeText ?? "");
                bool plagalAsked = modeText?.StartsWith("Hypo", StringComparison.OrdinalIgnoreCase) == true;
                var ambitusAsked = plagalAsked ? ModeAmbitus.Plagal : ModeAmbitus.Authentic;
                // Ruling C170 (2026-12-04): Aeolian (on A) and Ionian (on C) and their plagal
                // modes too; the chant is then the Dorian or Lydian chant recast degree for
                // degree (GregorianCantusFirmusCommissioner).
                PolyphonyModeSignature? askedMode = (plagalAsked ? modeText![4..] : modeText)?.ToLowerInvariant() switch
                {
                    "dorian" => new(1, 0, PolyphonyMode.Dorian, ambitusAsked),
                    "phrygian" => new(2, 0, PolyphonyMode.Phrygian, ambitusAsked),
                    "lydian" => new(3, 0, PolyphonyMode.Lydian, ambitusAsked),
                    "mixolydian" => new(4, 0, PolyphonyMode.Mixolydian, ambitusAsked),
                    "aeolian" => new(5, 0, PolyphonyMode.Aeolian, ambitusAsked),
                    "ionian" => new(0, 0, PolyphonyMode.Ionian, ambitusAsked),
                    null or "" => null,
                    _ => throw new InvalidOperationException($"SILENT_FRAME_MODE '{modeText}' is not one of the twelve modes."),
                };
                // SILENT_FRAME_APP=on (ruling C154, 2026-11-23): the piece is composed by THE
                // APP'S OWN PATH: the stored agent with its Writing technique at ByLengthPitchTogether,
                // deployed as the Studio's Audit deploys it, no switch of this test program
                // set. Its notes are dumped in this program's form, so a trial run both ways
                // on the same seeds can be compared note for note.
                if (Environment.GetEnvironmentVariable("SILENT_FRAME_APP") == "on")
                {
                    // SILENT_FRAME_SECTION_TO_END=on (2026-12-12, ruling C154 second amendment):
                    // the sections cut from the melody as before the correction, for comparison.
                    ChantLedPlanBuilder.ProbeSectionMayRunToTheMelodysEnd = Environment.GetEnvironmentVariable("SILENT_FRAME_SECTION_TO_END") == "on";
                    // SILENT_FRAME_CADENCE_TONES_AS_BEFORE=on and SILENT_FRAME_RANGES_AS_BEFORE=on
                    // (2026-12-12, ruling C183): the lowest voice's cadence tones an octave under
                    // the plan's line whatever its range, and the voices' ranges drawn with no
                    // regard to Palestrina's lowest and highest note, each as before the ruling.
                    Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeCadenceTonesOutsideTheRange =
                        Environment.GetEnvironmentVariable("SILENT_FRAME_CADENCE_TONES_AS_BEFORE") == "on";
                    MultiVoiceComposer.ProbePartRangesAsBefore = Environment.GetEnvironmentVariable("SILENT_FRAME_RANGES_AS_BEFORE") == "on";
                    // SILENT_FRAME_RESTS (2026-12-13, ruling C184): "as-before" = two rests of a
                    // voice may stand as close together as the plans drew them; "take-away" =
                    // one of two close rests is always taken away, none are joined.
                    // SILENT_FRAME_LEAST_PHRASE a number of minims: the least phrase between them.
                    string restsForm = Environment.GetEnvironmentVariable("SILENT_FRAME_RESTS") ?? "";
                    Zylafaun.Services.Generators.Counterpoint.Texture.RestJoiningPlanner.ProbeForm = restsForm switch
                    {
                        "as-before" => Zylafaun.Services.Generators.Counterpoint.Texture.RestJoiningPlanner.Form.AsBefore,
                        "take-away" => Zylafaun.Services.Generators.Counterpoint.Texture.RestJoiningPlanner.Form.TakeAwayOnly,
                        _ => Zylafaun.Services.Generators.Counterpoint.Texture.RestJoiningPlanner.Form.Program,
                    };
                    JointVoiceSearchEngine.ProbeRestsNearRestsAllowed = restsForm == "as-before";
                    Zylafaun.Services.Generators.Counterpoint.Texture.RestJoiningPlanner.ProbeLeastPhraseMinims =
                        int.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_LEAST_PHRASE"), out int leastPhrase) ? leastPhrase : 0;
                    // SILENT_FRAME_SHORT_PHRASE_SHARE 0 to 1: the share of the phrases of five to
                    // seven minims between two planned rests that are repaired the same way.
                    Zylafaun.Services.Generators.Counterpoint.Texture.RestJoiningPlanner.ProbeShortPhraseRepairedShare =
                        double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_SHORT_PHRASE_SHARE"), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out double shortPhraseShare) ? shortPhraseShare : null;
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                        MultiVoiceComposer.ProbeRestsJoined = j =>
                        {
                            void CountJoin(string key, long by) => LineCloseCounts.AddOrUpdate(key, by, (_, v) => v + by);
                            CountJoin("10 rests too close together: places", j.TooClose);
                            CountJoin("10 rests too close together: made one longer rest", j.Joined);
                            CountJoin("10 rests too close together: one of the two taken away", j.TakenAway);
                            CountJoin("10 rests too close together: left as planned", j.LeftStanding);
                        };
                    // SILENT_FRAME_APP_TECHNIQUE (ruling C156, 2026-11-25, the measurement of the
                    // texture and triad plan): ByRhythmFigureFirst writes by the first technique,
                    // the one his stored agents use; unset or ByLengthPitchTogether keeps the
                    // second, as before.
                    var appTechnique = Environment.GetEnvironmentVariable("SILENT_FRAME_APP_TECHNIQUE") == "ByRhythmFigureFirst"
                        ? WritingTechnique.ByRhythmFigureFirst : WritingTechnique.ByLengthPitchTogether;
                    var appAgent = stored with
                    {
                        PlanSettings = (stored.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault)
                            with { WritingTechnique = appTechnique },
                    };
                    // SILENT_FRAME_APP_PLANS (ruling C159's measurement, 2026-11-29): "no-cadences",
                    // "no-imitation" or "none" = the agent plans no cadences, no points of
                    // imitation, or neither (its own plan settings PlanCadences / PlanImitation).
                    string appPlans = Environment.GetEnvironmentVariable("SILENT_FRAME_APP_PLANS") ?? "";
                    if (appPlans is "no-cadences" or "none")
                        appAgent = appAgent with { PlanSettings = appAgent.PlanSettings! with { Cadence = appAgent.PlanSettings!.Cadence with { PlanCadences = false } } };
                    if (appPlans is "no-imitation" or "none")
                        appAgent = appAgent with { PlanSettings = appAgent.PlanSettings! with { Imitation = appAgent.PlanSettings!.Imitation with { PlanImitation = false } } };
                    // SILENT_FRAME_CHANT_REFUSALS_OUT (2026-11-30, later evening; ruling C162 first
                    // amendment's measurement): every chant note the chant-passing rule refuses
                    // under a held note, by its place in the bar, its length and its shape.
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_CHANT_REFUSALS_OUT") is { Length: > 0 })
                        JointVoiceSearchEngine.ProbeChantStrikeRefused = (hs, hl, hp, cs, cl, cp, en, ex) =>
                        {
                            long wn = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                            string place = cs % wn == 0 ? "on the bar's start" : cs % wn == wn / 2 ? "on the bar's middle"
                                : cs % (wn / 4) == 0 ? "on a weak crotchet" : "between crotchets";
                            string length = cl < 0 ? "the chant's last note" : cl <= wn / 4 ? "a crotchet or shorter"
                                : cl < wn / 2 ? "shorter than a minim" : cl == wn / 2 ? "a minim" : "longer than a minim";
                            bool inStep = Math.Abs(en) is 1 or 2, outStep = Math.Abs(ex) is 1 or 2;
                            string shape = en == 0 ? "after a rest or a repeat" : ex == 0 ? "before a rest, a repeat or the end"
                                : !inStep && !outStep ? "reached and left by leap" : !inStep ? "reached by leap"
                                : !outStep ? "left by leap" : Math.Sign(en) == Math.Sign(ex) ? (en < 0 ? "passing downward" : "passing upward")
                                : en < 0 ? "lower neighbour" : "upper neighbour";
                            ChantRefusals.AddOrUpdate($"{place}; {length}; {shape}", 1, (_, v) => v + 1);
                        };
                    // SILENT_FRAME_SUBJECT_SOURCE=cantus-firmus (2026-12-03): the agent's Subject
                    // source is Cantus firmus, which the style value "Chant sounds under note by
                    // note" needs for the melody to sound (C159).
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_SUBJECT_SOURCE") == "cantus-firmus")
                        appAgent = appAgent with { PlanSettings = appAgent.PlanSettings! with { SubjectSource = SubjectSourceApproach.CantusFirmus } };
                    // SILENT_FRAME_GIVEN (2026-12-03): a melody GIVEN to the agent in the place of a
                    // commissioned chant: the name of a melody of the user's melody store, or the
                    // path of a text file of lines 'start|length|pitch', start and length in
                    // crotchets (decimals allowed), pitch a MIDI number; a line starting with # is
                    // a comment.
                    Zylafaun.Models.Resources.Melodies.MelodyAsset? givenMelody = null;
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_GIVEN") is { Length: > 0 } givenText)
                    {
                        if (File.Exists(givenText))
                        {
                            long crotchetChronons = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
                            var givenNotes = File.ReadAllLines(givenText)
                                .Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#'))
                                .Select(l => l.Split('|'))
                                .Select(p => new VoiceEvent(
                                    (long)Math.Round(double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture) * crotchetChronons),
                                    (long)Math.Round(double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) * crotchetChronons),
                                    int.Parse(p[2])))
                                .ToList();
                            givenMelody = CounterpointAgentApplication.MelodyAssetOf(givenNotes,
                                (ulong)givenNotes.Max(e => e.StartChronons + e.LengthChronons),
                                askedMode ?? new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic),
                                Path.GetFileNameWithoutExtension(givenText));
                        }
                        else
                            givenMelody = Zylafaun.Services.MelodyAssetManager.Instance.Get(givenText)
                                ?? throw new InvalidOperationException($"SILENT_FRAME_GIVEN '{givenText}' is neither a file nor a melody of the melody store.");
                    }
                    List<string>? lineCloseTrace = null;
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                    {
                        void CountLineClose(string key, long by) => LineCloseCounts.AddOrUpdate(key, by, (_, v) => v + by);
                        MultiVoiceComposer.ProbeLineEndingCloses = t =>
                        {
                            CountLineClose("1 planner: line endings", t.LineEndings);
                            CountLineClose("1 planner: closes planned", t.Planned);
                            CountLineClose("1 planner: closes planned, the rising voice suspended", t.Suspended);
                            CountLineClose("1 planner: closes that close two lines ending together", t.TwoLinesEndTogether);
                            CountLineClose("1 planner: closes planned, one voice answering a step of the phrase's own cadence plan", t.AnsweringThePhrasesClose);
                            CountLineClose("1 planner: the phrase's own cadence plan holds both steps already", t.AlreadyClosed);
                            CountLineClose("1 planner: not drawn at the share", t.NotDrawn);
                            CountLineClose("1 planner: the ending voice's bars are another plan's", t.VoiceHeldByAnotherPlan);
                            CountLineClose("1 planner: no second voice free", t.NoPartnerFree);
                            CountLineClose("1 planner: no arrival tone fits", t.NoToneFits);
                        };
                        if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSE_REFUSALS") == "on")
                            JointVoiceSearchEngine.ProbeLineClosePinRefusals = why => CountLineClose((why.StartsWith("PAIR", StringComparison.Ordinal) || why.StartsWith("EXIT", StringComparison.Ordinal) ? "3 a planned tone refused once: " : "2 search gave up a planned tone: ") + why, 1);
                        if (seed == 1 && dumpFolder is { Length: > 0 })
                        {
                            lineCloseTrace = new List<string>();
                            var closeLines = lineCloseTrace;
                            Zylafaun.Services.Generators.Counterpoint.Cadences.LineEndingClosePlanner.ProbeTrace = line => closeLines.Add(line);
                        }
                    }
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                        MultiVoiceComposer.ProbeEntryRests = r =>
                        {
                            void CountRest(string key, long by) => LineCloseCounts.AddOrUpdate(key, by, (_, v) => v + by);
                            CountRest("6 leading entries: full cadences inside the pieces", r.FullCadences);
                            CountRest("6 leading entries: a rest planned before the entry", r.Planned);
                            CountRest("6 leading entries: a rest of two bars", r.TwoBars);
                            CountRest("6 leading entries: not drawn at the share", r.NotDrawn);
                            CountRest("6 leading entries: no entry after the cadence", r.NoPointAfter);
                            CountRest("6 leading entries: the voice sings in the cadence", r.LeaderInTheCadence);
                            CountRest("6 leading entries: the voice is held by another plan or rests already", r.LeaderHeldOrResting);
                            CountRest("6 leading entries: no room", r.NoRoom);
                            CountRest("6 voices of full cadences: given the arrival's tone as the bar's one note", r.CadenceVoices);
                            CountRest("6 voices of full cadences: a minim of rest after the arrival's note", r.RestAfterTheArrival);
                            CountRest("6 voices of full cadences: a minim of rest, then the voice's own entry", r.RestAfterTheArrivalThenAnEntry);
                        };
                    // Ruling C181 (2026-12-11): the sharpened-note pass, and what became of the
                    // approaches it planned in the search.
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                    {
                        void CountSharp(string key, long by) => LineCloseCounts.AddOrUpdate(key, by, (_, v) => v + by);
                        MultiVoiceComposer.ProbeSharpenedNoteApproaches = a =>
                        {
                            CountSharp("8 sharpened notes: rising voices' sharpened notes in the plans", a.SharpenedNotes);
                            CountSharp("8 sharpened notes: with a suspension", a.WithASuspension);
                            CountSharp("8 sharpened notes: approach planned", a.Planned);
                            CountSharp("8 sharpened notes: approach planned, the whole tone below first", a.FromBelowFirst);
                            CountSharp("8 sharpened notes: approach planned, one tone only in range", a.OneApproachOnly);
                            CountSharp("8 sharpened notes: not drawn at the share", a.NotDrawn);
                            CountSharp("8 sharpened notes: bar held by another plan", a.BarHeldByAnotherPlan);
                            CountSharp("8 sharpened notes: bar shorter than a semibreve", a.BarTooShort);
                            CountSharp("8 sharpened notes: neither approach in range", a.NoApproachInRange);
                            CountSharp("8 sharpened notes: planned in another form", a.OtherForm);
                            CountSharp("8 sharpened notes: another voice of the cadence given two minims", a.OtherVoicesSplit);
                            CountSharp("8 sharpened notes: approach planned, the sharpened note the whole bar", a.FillingTheBar);
                            CountSharp("8 sharpened notes: drawn for the whole bar, the bar before held by a plan", a.BarBeforeNotFree);
                            CountSharp("8 sharpened notes: another voice of the cadence given one note the whole bar", a.OtherVoicesHeld);
                        };
                        JointVoiceSearchEngine.ProbeSharpenedApproachMoved = (sharpened, leftFree, why) =>
                        {
                            if (!sharpened) return;
                            CountSharp(leftFree ? "8 sharpened notes: approach refused twice, left free"
                                : "8 sharpened notes: approach refused, the other tone tried", 1);
                            CountSharp("8 sharpened notes: an approach tone refused by: " + why, 1);
                        };
                    }
                    // Ruling C182 (2026-12-12): the full-stop pass over the plans.
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                    {
                        void CountStop(string key, long by) => LineCloseCounts.AddOrUpdate(key, by, (_, v) => v + by);
                        MultiVoiceComposer.ProbeFullStops = f =>
                        {
                            CountStop("9 full stops: planned", f.FullStops);
                            CountStop("9 full stops: voices of their cadences given the arrival as one note", f.CadenceVoices);
                            CountStop("9 full stops: other voices given one note", f.OtherVoices);
                            CountStop("9 full stops: other voices given a tone of the arrival's triad", f.OtherVoicesGivenATone);
                            CountStop("9 full stops: other planned tones in that place taken away", f.TonesTakenAway);
                            CountStop("9 full stops: voices left resting through it", f.VoicesResting);
                            CountStop("9 full stops: with no cadence plan", f.NoCadencePlan);
                            CountStop("9 full stops: one voice begins the next section alone", f.OneVoiceBeginsAlone);
                            CountStop("9 full stops: voices held back a bar or two after it", f.VoicesHeldBackAfter);
                        };
                    }
                    // Ruling C188 (2026-12-13): the cadence-formula pass over the plans.
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                    {
                        void CountFormula(string key, long by) => LineCloseCounts.AddOrUpdate(key, by, (_, v) => v + by);
                        JointVoiceSearchEngine.ProbeFormulaPinRefusals = why => CountFormula("11 a formula's part given up " + why, 1);
                        JointVoiceSearchEngine.ProbeFormulaPinDetail = why => CountFormula("12 a formula's note refused " + why, 1);
                        JointVoiceSearchEngine.ProbeHeldOverTheArrival = why => CountFormula("16 the length that holds a note over the arrival: " + why, 1);
                        MultiVoiceComposer.ProbeCadenceFormulas = c =>
                        {
                            CountFormula("10 cadence formulas: cadence plans with a rising voice", c.Cadences);
                            CountFormula("10 cadence formulas: given a formula", c.Planned);
                            CountFormula("10 cadence formulas: parts given to the other voices", c.PartsForOtherVoices);
                            CountFormula("10 cadence formulas: given a formula for three voices (one rests)", c.PlannedWithThreeVoices);
                            CountFormula("10 cadence formulas: given a formula for three voices, the fourth entering at the arrival", c.PlannedWithAVoiceEntering);
                            CountFormula("10 cadence formulas: given a formula that agrees with an entry's notes", c.PlannedAgreeingWithAnEntry);
                            if (c.ByFormulaThreeVoices is { } byThree)
                                for (int k = 0; k < byThree.Count; k++)
                                    CountFormula($"10 cadence formulas: three-voice formula {k + 1:00} of the library", byThree[k]);
                            CountFormula("10 cadence formulas: of another kind", c.OtherKind);
                            CountFormula("10 cadence formulas: the piece's last cadence", c.PieceEnd);
                            CountFormula("10 cadence formulas: the lowest voice has no arrival on the goal's note", c.LowestVoiceNotOnTheGoal);
                            CountFormula("10 cadence formulas: not drawn at the style's share", c.NotDrawn);
                            CountFormula("10 cadence formulas: another plan holds a voice's bars, or it rests", c.AVoiceHeld);
                            CountFormula("10 cadence formulas: no formula lies in the voices' ranges", c.NoFormulaFits);
                            CountFormula("10 cadence formulas: the third raised to major", c.ThirdsRaised);
                            CountFormula("10 cadence formulas: the rising voice's notes given to another voice", c.RisingVoiceMoved);
                            CountFormula("10 cadence formulas: held voices: resting", c.HeldVoicesResting);
                            CountFormula("10 cadence formulas: held voices: a point's entry fixes a tone or rhythm", c.HeldVoicesSingingAnEntry);
                            CountFormula("10 cadence formulas: held voices: another cadence plan", c.HeldVoicesInAnotherCadencePlan);
                            if (c.CadencesByVoicesHeld is { } byHeld)
                                for (int k = 0; k < byHeld.Count; k++)
                                    CountFormula($"10 cadence formulas: cadences with {k} of the three lower voices held", byHeld[k]);
                            for (int k = 0; k < c.ByFormula.Count; k++)
                                CountFormula($"10 cadence formulas: formula {k + 1:00} of the library", c.ByFormula[k]);
                            string[] places = { "the highest", "between the two others", "below the two others" };
                            for (int k = 0; k < c.ByPlace.Count; k++)
                                CountFormula("10 cadence formulas: the rising voice " + places[k], c.ByPlace[k]);
                        };
                    }
                    // What became of each phrase's cadence plan in the finished search (2026-12-08,
                    // his finding that the pieces hold no full cadence): counted into the same file.
                    List<JointVoiceSearchEngine.CadencePlanOutcome>? planOutcomes = null;
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                    {
                        planOutcomes = new List<JointVoiceSearchEngine.CadencePlanOutcome>();
                        var outcomes = planOutcomes;
                        JointVoiceSearchEngine.ProbeCadencePlanOutcome = o => outcomes.Add(o);
                    }
                    // The rests the plans hand the search (2026-12-10): the last request built,
                    // counted into the same file where the piece is written.
                    JointVoiceSearchRequest? lastRequest = null;
                    // Always kept since 2026-12-12: the dump names each voice's range (its W lines).
                    MultiVoiceComposer.ProbeRequestBuilt = req => lastRequest = req;
                    var appFrame = new List<VoiceEvent>();
                    MultiVoiceComposer.ProbeScaffoldEmitted = frame => { if (appFrame.Count == 0) appFrame.AddRange(frame); };
                    var appClock = System.Diagnostics.Stopwatch.StartNew();
                    var appResult = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
                        new CounterpointRequest(appAgent, seed, Mode: askedMode,
                            GivenMelody: givenMelody,
                            Commissioner: new GregorianCantusFirmusCommissioner(),
                            TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(
                                double.Parse(Environment.GetEnvironmentVariable("SILENT_FRAME_SECONDS") ?? "90")), _ => false),
                            CaptureAnnotations: true));
                    MultiVoiceComposer.ProbeScaffoldEmitted = null;
                    MultiVoiceComposer.ProbeLineEndingCloses = null;
                    MultiVoiceComposer.ProbeEntryRests = null;
                    MultiVoiceComposer.ProbeSharpenedNoteApproaches = null;
                    JointVoiceSearchEngine.ProbeSharpenedApproachMoved = null;
                    MultiVoiceComposer.ProbeFullStops = null;
                    MultiVoiceComposer.ProbeCadenceFormulas = null;
                    JointVoiceSearchEngine.ProbeFormulaPinRefusals = null;
                    JointVoiceSearchEngine.ProbeFormulaPinDetail = null;
                    JointVoiceSearchEngine.ProbeHeldOverTheArrival = null;
                    MultiVoiceComposer.ProbeRestsJoined = null;
                    JointVoiceSearchEngine.ProbeLineClosePinRefusals = null;
                    JointVoiceSearchEngine.ProbeCadencePlanOutcome = null;
                    if (lastRequest is not null)
                    {
                        MultiVoiceComposer.ProbeRequestBuilt = null;
                        if (appResult.Success && appResult.Piece is not null
                            && Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                            CountPlannedRests(lastRequest, (key, by) => LineCloseCounts.AddOrUpdate(key, by, (_, v) => v + by));
                    }
                    if (planOutcomes is { Count: > 0 })
                    {
                        void CountOutcome(string key, long by) => LineCloseCounts.AddOrUpdate(key, by, (_, v) => v + by);
                        // The last finished search's account: a new search begins where the
                        // phrase number goes back.
                        int from = 0, searches = 1;
                        for (int at = 1; at < planOutcomes.Count; at++)
                            if (planOutcomes[at].Phrase < planOutcomes[at - 1].Phrase) { from = at; searches++; }
                        var lastSearch = planOutcomes.Skip(from).ToList();
                        if (seed <= 2 && dumpFolder is { Length: > 0 } plansTo)
                        {
                            // (Seeds 1 and 2 since 2026-12-14: the listening pieces are those two.)
                            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                            string At(long chronons) => $"m{chronons / whole + 1}" + (chronons % whole == 0 ? "" : chronons % whole == whole / 2 ? " middle" : $" +{(chronons % whole) * 4 / whole} crotchets");
                            // Seed 1's plans, part by part, with the bar of each fixed tone.
                            var frameNow = appFrame.OrderBy(e => e.StartChronons).ToList();
                            int BarOf(int given) => given >= 0 && given < frameNow.Count
                                ? (int)((ulong)frameNow[given].StartChronons / (ulong)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE) + 1 : -1;
                            var planLines = new List<string>();
                            foreach (var o in lastSearch)
                                planLines.Add($"phrase {o.Phrase + 1} of {o.PhraseCount}, {o.Grade}, closes on {o.ClosingTone}: {o.Role} {o.Device} slot {o.Part.Slot}"
                                    + (o.GivenUp ? " GIVEN UP" : "")
                                    + "; rhythms " + string.Join(", ", o.Part.Shapes.Select(sh => $"m{BarOf(sh.GivenIndex)} {sh.Shape}"))
                                    + "; tones " + string.Join(", ", o.Part.Pins.Select(pin => $"m{BarOf(pin.GivenIndex)}/{pin.AttackOrdinal}={pin.Pitch}{(pin.ClosingTone ? " (arrival)" : "")}"))
                                    + (o.Part.RequiredTones is { Count: > 0 } required
                                        ? "; required " + string.Join(", ", required.Select(t => $"{t.Pitch} from {At(t.StartChronons)} to {At(t.EndChronons)}")) : "")
                                    + (o.Part.RestGiven is { Count: > 0 } rests ? "; rests " + string.Join(", ", rests.Select(r => $"m{BarOf(r)}")) : ""));
                            Directory.CreateDirectory(plansTo);
                            File.WriteAllLines(Path.Combine(plansTo, $"cadence plans seed {seed:00}.txt"), planLines);
                        }
                        CountOutcome("4 cadence plans: pieces counted", 1);
                        CountOutcome("4 cadence plans: finished searches in those pieces", searches);
                        foreach (var phrase in lastSearch.GroupBy(o => o.Phrase))
                        {
                            var first = phrase.First();
                            bool full = first.Grade == Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceGrade.Full;
                            bool lastPhrase = first.Phrase == first.PhraseCount - 1;
                            var rising = phrase.FirstOrDefault(o => o.Role == Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceRole.Cantizans);
                            bool staged = rising is { Device: Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceDevice.Suspension };
                            var lowest = phrase.FirstOrDefault(o => o.Role is Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceRole.Basizans
                                or Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceRole.StepClose);
                            if (staged && lowest is { Role: Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceRole.StepClose })
                            {
                                CountOutcome("4 cadence plans: suspension staged, the lowest voice stepping down", 1);
                                if (!rising!.GivenUp && !lowest.GivenUp) CountOutcome("4 cadence plans: suspension staged, the lowest voice stepping down, both parts kept", 1);
                            }
                            CountOutcome("4 cadence plans: phrases with a plan", 1);
                            CountOutcome(full ? "4 cadence plans: grade Full" : "4 cadence plans: grade Weakened", 1);
                            if (rising is null) CountOutcome("4 cadence plans: no rising voice planned", 1);
                            if (full && !staged) CountOutcome("4 cadence plans: grade Full, no suspension staged", 1);
                            if (staged)
                            {
                                CountOutcome("4 cadence plans: suspension staged", 1);
                                if (!rising!.GivenUp) CountOutcome("4 cadence plans: suspension staged, the rising voice's part kept", 1);
                                else CountOutcome("4 cadence plans: suspension staged, the rising voice's part GIVEN UP", 1);
                                if (lowest is null) CountOutcome("4 cadence plans: suspension staged, no part planned for the lowest voice", 1);
                                else if (lowest.GivenUp) CountOutcome("4 cadence plans: suspension staged, the lowest voice's part GIVEN UP", 1);
                                if (!rising.GivenUp && lowest is { GivenUp: false }) CountOutcome("4 cadence plans: suspension staged, rising and lowest parts both kept", 1);
                                if (phrase.All(o => !o.GivenUp)) CountOutcome("4 cadence plans: suspension staged, every part kept", 1);
                            }
                            if (lastPhrase)
                            {
                                CountOutcome("4 cadence plans: the piece's last phrase", 1);
                                if (staged) CountOutcome("4 cadence plans: the piece's last phrase, suspension staged", 1);
                                if (staged && !rising!.GivenUp && lowest is { GivenUp: false }) CountOutcome("4 cadence plans: the piece's last phrase, suspension staged, rising and lowest parts kept", 1);
                            }
                            foreach (var o in phrase)
                            {
                                CountOutcome("5 parts of cadence plans: planned", 1);
                                if (o.GivenUp) CountOutcome($"5 parts of cadence plans: GIVEN UP ({o.Role}, {(full ? "Full" : "Weakened")})", 1);
                            }
                            // Ruling C188: the cadences that hold a formula (some voice has tones
                            // required of it), and what was kept of them in the finished search.
                            var formulaParts = phrase.Where(o => o.Part.RequiredTones is { Count: > 0 }).ToList();
                            if (formulaParts.Count > 0)
                            {
                                CountOutcome("13 formula cadences in the finished pieces", 1);
                                CountOutcome("13 formula cadences: parts of the other voices planned", formulaParts.Count);
                                CountOutcome("13 formula cadences: parts of the other voices kept", formulaParts.Count(o => !o.GivenUp));
                                bool risingKept = rising is { GivenUp: false }, lowestKept = lowest is { GivenUp: false };
                                if (risingKept) CountOutcome("13 formula cadences: the rising voice's part kept", 1);
                                // By the rising voice's place among the generated voices (by the middle of its range).
                                if (rising is not null && lastRequest is not null)
                                {
                                    double Middle(int s) => (lastRequest.FreeSlots[s].Window.Lowest + lastRequest.FreeSlots[s].Window.Highest) / 2.0;
                                    int above = Enumerable.Range(0, lastRequest.FreeSlots.Count).Count(s => Middle(s) > Middle(rising.Part.Slot));
                                    string place = above == 0 ? "the highest voice" : above == lastRequest.FreeSlots.Count - 1 ? "the lowest voice" : "an inner voice";
                                    CountOutcome($"13 formula cadences: the rising voice is {place}", 1);
                                    if (risingKept) CountOutcome($"13 formula cadences: the rising voice is {place}, its part kept", 1);
                                    if (risingKept && lowestKept && formulaParts.All(o => !o.GivenUp)) CountOutcome($"13 formula cadences: the rising voice is {place}, WHOLE", 1);
                                }
                                if (lowestKept) CountOutcome("13 formula cadences: the lowest voice's part kept", 1);
                                if (formulaParts.All(o => !o.GivenUp)) CountOutcome("13 formula cadences: every part of the other voices kept", 1);
                                if (risingKept && lowestKept && formulaParts.All(o => !o.GivenUp)) CountOutcome("13 formula cadences: WHOLE (rising, lowest and the other voices' parts all kept)", 1);
                            }
                            // 2026-12-14: the chord just before the arrival, beside what the formula
                            // asked of the two other voices (degrees counted from the goal's note).
                            if (first.ChordBeforeArrival is { } chordBefore && rising is not null)
                            {
                                string[] names = { "1", "b2", "2", "b3", "3", "4", "#4", "5", "b6", "6", "b7", "7" };
                                string Degree(int pitch) => names[(((pitch - first.ClosingTone) % 12) + 12) % 12];
                                var sounding = chordBefore.Select((p, s) => (Pitch: p, Slot: s)).Where(x => x.Pitch is not null).ToList();
                                int risingSlot = sounding.Where(x => Degree(x.Pitch!.Value) == "7").Select(x => x.Slot).DefaultIfEmpty(-1).First();
                                if (sounding.Count == 4 && risingSlot >= 0)
                                {
                                    int low = sounding.Where(x => x.Slot != risingSlot).Min(x => x.Pitch!.Value);
                                    int lowSlot = sounding.First(x => x.Slot != risingSlot && x.Pitch == low).Slot;
                                    var sungOthers = sounding.Where(x => x.Slot != risingSlot && x.Slot != lowSlot)
                                        .Select(x => Degree(x.Pitch!.Value)).OrderBy(d => d, StringComparer.Ordinal).ToList();
                                    string asked = formulaParts.Count == 0 ? "no formula"
                                        : "formula asked " + string.Join(", ", formulaParts
                                            .Select(o => Degree(o.Part.RequiredTones![0].Pitch) + (o.Part.RequiredTones.Count > 1 && o.Part.RequiredTones[1].MayBeHeldInto ? " may hold" : "") + (o.GivenUp ? " (given up)" : ""))
                                            .OrderBy(d => d, StringComparer.Ordinal))
                                          + (lowest is { GivenUp: true } ? "; lowest voice's part given up" : "")
                                          + (rising.GivenUp ? "; rising voice's part given up" : "");
                                    CountOutcome($"14 chord before the arrival: {Degree(low)} + {string.Join(", ", sungOthers)} | {asked}", 1);
                                    // The same at the arrival, for the two voices that are neither the
                                    // rising voice nor the lowest before it.
                                    if (first.ChordAtArrival is { } chordAt)
                                    {
                                        var sungAt = sounding.Select(x => x.Slot).Where(s => s != risingSlot && s != lowSlot)
                                            .Select(s => chordAt[s] is int p ? Degree(p) : "rest").OrderBy(d => d, StringComparer.Ordinal).ToList();
                                        string askedAt = formulaParts.Count == 0 ? "no formula"
                                            : "formula asked " + string.Join(", ", formulaParts
                                                .Select(o => (o.Part.RequiredTones!.Count > 1 ? Degree(o.Part.RequiredTones[1].Pitch) + (o.Part.RequiredTones[1].MayBeHeldInto ? " or " + Degree(o.Part.RequiredTones[0].Pitch) + " held" : "") : "none") + (o.GivenUp ? " (given up)" : ""))
                                                .OrderBy(d => d, StringComparer.Ordinal));
                                        string lowAt = chordAt[lowSlot] is int lp ? Degree(lp) : "rest";
                                        CountOutcome($"15 chord at the arrival: lowest {lowAt}; {string.Join(", ", sungAt)} | {askedAt}", 1);
                                    }
                                }
                                else CountOutcome($"14 chord before the arrival: not counted ({sounding.Count} sounding of {chordBefore.Count}: {string.Join(", ", sounding.Select(x => Degree(x.Pitch!.Value)))}; closing tone {first.ClosingTone})", 1);
                            }
                        }
                    }
                    Zylafaun.Services.Generators.Counterpoint.Cadences.LineEndingClosePlanner.ProbeTrace = null;
                    if (lineCloseTrace is not null && dumpFolder is { Length: > 0 } closesTo)
                    {
                        Directory.CreateDirectory(closesTo);
                        File.WriteAllLines(Path.Combine(closesTo, $"line closes seed {seed:00}.txt"), lineCloseTrace);
                    }
                    // The trace of the app's own path (2026-11-28), written whether the piece
                    // was written or not: the first 3,000 decisions and the last 400.
                    if (traceLines is not null && dumpFolder is { Length: > 0 } traceTo)
                    {
                        var tracedShown = traceLines.Count <= 3400 ? traceLines
                            : traceLines.Take(3000).Append($"... {traceLines.Count - 3400} decisions left out ...")
                                .Concat(traceLines.Skip(traceLines.Count - 400)).ToList();
                        File.WriteAllLines(Path.Combine(traceTo, $"trace seed {seed:00}.txt"),
                            tracedShown.Prepend($"{traceLines.Count} decisions traced"));
                    }
                    // What the scouting pass found for this piece (C165), on the report's line.
                    string scouted = ByLengthPitchTogetherWriting.LastScouting is { } found
                        ? (found.AsNow ? "; scouted: as before" : $"; scouted, the new route: {found.Report()}") : "";
                    if (!appResult.Success || appResult.Piece is null)
                    {
                        lines[i] = $"seed {seed}: NOT written in {appClock.Elapsed.TotalSeconds:0.0} s; {appResult.Message.Split('\n')[0]}{scouted}";
                        // SILENT_FRAME_SAVE_INCOMPLETE=on (2026-12-03): the incomplete piece of a
                        // dead end is saved too, its name saying so.
                        if (!string.IsNullOrEmpty(saveTo) && appResult.Assembled is not null
                            && Environment.GetEnvironmentVariable("SILENT_FRAME_SAVE_INCOMPLETE") == "on")
                            CompositionFileService.Save(appResult.Assembled.Composition,
                                Path.Combine(saveTo, $"{appTechnique} seed {seed} (incomplete).zycomp"),
                                storeDerivedAnnotations: true, storeGenerativeTree: true);
                        return;
                    }
                    // 2026-12-12: a piece that took the first relief (written again with every
                    // seam plan dropped) says so on its line and is counted.
                    string relief = appResult.Piece.SeamPlansDropped ? "; SEAM PLANS DROPPED" : "";
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 })
                    {
                        LineCloseCounts.AddOrUpdate("8 pieces written", 1, (_, v) => v + 1);
                        if (appResult.Piece.SeamPlansDropped)
                            LineCloseCounts.AddOrUpdate("8 pieces written with every seam plan dropped (the first relief)", 1, (_, v) => v + 1);
                    }
                    lines[i] = $"seed {seed}: WRITTEN in {appClock.Elapsed.TotalSeconds:0.0} s{relief}; the app's own path (Writing technique: {appTechnique}){scouted}";
                    if (dumpFolder is { Length: > 0 } appDumpTo)
                    {
                        var appDump = new StringBuilder();
                        appDump.AppendLine($"P|seed {seed}|{w / 4}");
                        // Each generated voice's range as the search was handed it (the last
                        // request built), 2026-12-12: W|name|lowest|highest.
                        if (lastRequest is not null)
                            foreach (var slot in lastRequest.FreeSlots)
                                appDump.AppendLine($"W|{slot.Name}|{slot.Window.Lowest}|{slot.Window.Highest}");
                        if (lastRequest is not null) WritePlanLines(appDump, lastRequest);
                        foreach (var e in appFrame.OrderBy(e => e.StartChronons))
                            appDump.AppendLine($"F|{e.StartChronons}|{e.LengthChronons}|{e.Pitch}");
                        var appVoices = appResult.Piece.Voices
                            .Select(v => (Name: v.Name, Events: (IReadOnlyList<VoiceEvent>)v.Events)).ToList();
                        if (appResult.Piece.CantusFirmus.Count > 0)
                            appVoices.Insert(0, ("Cantus voice", appResult.Piece.CantusFirmus));
                        foreach (var (voiceName, voiceEvents) in appVoices)
                        {
                            appDump.AppendLine($"V|written|{voiceName}");
                            foreach (var e in voiceEvents.OrderBy(e => e.StartChronons))
                                appDump.AppendLine($"N|{e.StartChronons}|{e.LengthChronons}|{e.Pitch}");
                        }
                        File.WriteAllText(Path.Combine(appDumpTo, $"seed {seed:00}.txt"), appDump.ToString());
                    }
                    if (!string.IsNullOrEmpty(saveTo) && appResult.Assembled is not null)
                    {
                        // 2026-12-03 (C167): the saved piece spells its notes outside the mode as
                        // the app spells an agent's notes over a span (C126 ninth amendment), so a
                        // given melody's C sharp, read here from MIDI numbers, is not shown as D flat.
                        CounterpointAgentApplication.SpellAlteredNotes(appResult.Assembled.Composition,
                            Enumerable.Range(0, 64).ToList(), new ChrononSpan(0, ulong.MaxValue / 2),
                            askedMode ?? new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic));
                        // SILENT_FRAME_SAVE_NAME (2026-12-03, his "all have the same composition
                        // name ... that is confusing"): the saved file's name without its ending,
                        // which is the composition's name too; "{seed}" stands for the seed.
                        string saveName = Environment.GetEnvironmentVariable("SILENT_FRAME_SAVE_NAME") is { Length: > 0 } asked
                            ? asked.Replace("{seed}", seed.ToString()).Replace("{mode}", modeText)
                            : modeList is not null ? $"{appTechnique} {modeText} seed {seed}" : $"{appTechnique} seed {seed}";
                        appResult.Assembled.Composition.Title = saveName;
                        // The stored initialization snapshot holds the title a second time.
                        if (appResult.Assembled.Composition.Definition is { } savedDefinition)
                            appResult.Assembled.Composition.RestoreDefinition(savedDefinition with { Title = saveName });
                        CompositionFileService.Save(appResult.Assembled.Composition,
                            Path.Combine(saveTo, saveName + ".zycomp"),
                            storeDerivedAnnotations: true, storeGenerativeTree: true);
                    }
                    return;
                }
                var chant = new GregorianCantusFirmusCommissioner().Commission(
                    new CounterpointRequest(agent, seed, Mode: askedMode).ModeContextOrDefault,
                    ambitusAsked, ContrapuntalCapabilities.ModalTwoVoice, seed)!;
                var kept = CantusFirmusAsWritten.Keep(chant,
                    CantusFirmusAsWritten.ShortNoteCount(chant) > 0 ? ShortCantusNoteTreatment.LengthenWholeMelody : null).Melody;
                var events = MultiVoiceComposer.ReadCfEvents(kept);
                // His 2026-11-14 "yes": the chant's shortest note read as a crotchet,
                // every note lengthened by the same whole-number factor (the piece longer).
                // 2026-11-17 (his "yes, run the trial with the minim"): =minim reads it as a minim.
                if (Environment.GetEnvironmentVariable("SILENT_FRAME_SHORTEST") is "crotchet" or "minim")
                {
                    long crotchet = Environment.GetEnvironmentVariable("SILENT_FRAME_SHORTEST") == "minim" ? (long)(w / 2) : (long)(w / 4);
                    long shortest = events.Min(e => e.LengthChronons);
                    long factor = Math.Max(1, (crotchet + shortest - 1) / shortest);
                    events = events.Select(e => e with
                    {
                        StartChronons = e.StartChronons * factor,
                        LengthChronons = e.LengthChronons * factor,
                    }).ToList();
                    kept = kept with { TotalChronons = kept.TotalChronons * (ulong)factor };
                }
                JointVoiceSearchEngine.ProbeChantPassingRule =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_PASSING") == "on";
                // His 2026-11-14 "yes": each run of repeated chant notes joined into one longer note.
                if (Environment.GetEnvironmentVariable("SILENT_FRAME_JOIN") == "on")
                {
                    var joined = new List<VoiceEvent>();
                    foreach (var e in events.OrderBy(e => e.StartChronons))
                    {
                        if (joined.Count > 0 && joined[^1].Pitch == e.Pitch
                            && joined[^1].StartChronons + joined[^1].LengthChronons == e.StartChronons)
                            joined[^1] = joined[^1] with { LengthChronons = joined[^1].LengthChronons + e.LengthChronons };
                        else joined.Add(e);
                    }
                    events = joined;
                }
                // SILENT_FRAME_DIVISION=on (C139 first amendment): the chant's middle phrase rest
                // is lengthened by two whole bars, so it ends a larger division.
                string divisionLine = "";
                if (Environment.GetEnvironmentVariable("SILENT_FRAME_DIVISION") == "on")
                {
                    var rests = Enumerable.Range(1, events.Count - 1)
                        .Where(k => events[k].StartChronons - (events[k - 1].StartChronons + events[k - 1].LengthChronons)
                            >= (long)CounterpointAgentApplication.PhraseBreath)
                        .ToList();
                    if (rests.Count > 0)
                    {
                        int at = rests[rests.Count / 2];
                        long by = 2 * (long)w;
                        events = events.Select((e, k) => k >= at ? e with { StartChronons = e.StartChronons + by } : e).ToList();
                        kept = kept with { TotalChronons = kept.TotalChronons + (ulong)by };
                        divisionLine = $"DIVISION ends before chant note {at + 1} (bar {events[at].StartChronons / (long)w + 1}); {rests.Count} phrase rests";
                    }
                    else divisionLine = "DIVISION: the chant has no phrase rest";
                }
                // SILENT_FRAME_CHANT_ONLY=1: only how the chant's crotchets are reached, by beat.
                if (Environment.GetEnvironmentVariable("SILENT_FRAME_CHANT_ONLY") == "1")
                {
                    long c4 = (long)(w / 4);
                    var parts = new List<string>();
                    for (int k = 1; k < events.Count; k++)
                    {
                        var e = events[k];
                        if (e.LengthChronons != c4 || events[k - 1].StartChronons + events[k - 1].LengthChronons != e.StartChronons) continue;
                        string beat = e.StartChronons % (2 * c4) == 0 ? "strong" : "weak";
                        int by = Math.Abs(e.Pitch - events[k - 1].Pitch);
                        parts.Add(beat + (by == 0 ? " repeat" : by <= 2 ? " step" : " leap"));
                    }
                    lines[i] = string.Join(";", parts);
                    return;
                }
                // How the refused holds divide: by the hold's length in crotchets, and by
                // what failed in the chant note (too long / on the bar's start or middle / not by step).
                var refusedBy = new Dictionary<string, long>();
                long cr = (long)(w / 4);
                JointVoiceSearchEngine.ProbeChantStrikeRefused = (hs, hl, hp, cs, cl, cp, en, ex) =>
                {
                    bool quick = cl >= 0 && cl <= cr, weak = cs % (2 * cr) != 0;
                    bool steps = Math.Abs(en) is 1 or 2 && Math.Abs(ex) is 1 or 2;
                    string key = $"hold {hl / (double)cr:0.#} cr: chant note "
                        + (!quick ? $"long ({(cl < 0 ? "last" : (cl / (double)cr).ToString("0.#"))} cr)"
                            : !weak ? "a crotchet on the bar's start or middle"
                            : !steps ? "a weak crotchet not by step" : "a weak crotchet, upper neighbour");
                    refusedBy[key] = refusedBy.TryGetValue(key, out long c) ? c + 1 : 1;
                };
                // The frame against the chant: at each frame note's start, the chant note sounding.
                string frameLine = "";
                var frameNotes = new List<VoiceEvent>();
                MultiVoiceComposer.ProbeScaffoldEmitted = frame =>
                {
                    if (frameLine.Length > 0) return;
                    frameNotes.AddRange(frame);
                    int same = 0, consonant = 0, clash = 0, silent = 0;
                    foreach (var fn in frame)
                    {
                        int idx = events.ToList().FindIndex(e => e.StartChronons <= fn.StartChronons && fn.StartChronons < e.StartChronons + e.LengthChronons);
                        if (idx < 0) { silent++; continue; }
                        var at = events[idx];
                        int ic = Math.Abs(fn.Pitch - at.Pitch) % 12;
                        if (ic == 0) same++; else if (ic is 3 or 4 or 7 or 8 or 9) consonant++; else clash++;
                    }
                    frameLine = $"FRAME {frame.Count} notes, ends bar {(frame[^1].StartChronons + frame[^1].LengthChronons) / (long)w}: same note as the chant {same}, consonant {consonant}, clash {clash}, chant silent {silent}; opens "
                        + string.Join(" ", frame.Take(8).Select(e => $"{e.Pitch}+{e.LengthChronons / (double)cr:0.#}"));
                };
                // SILENT_FRAME_PLAN=strict|loose: the piece plan cut from the chant itself.
                string planLine = "";
                // The closes as the search was given them: each close's voices with their
                // parts, and the voices singing through it (the last request built).
                MultiVoiceComposer.ProbeRequestBuilt = req =>
                {
                    // With the detail on, the FIRST request stands (a later one is a relief
                    // attempt whose plans have been thinned).
                    int requestNumber = Directory.GetFiles(dumpFolder ?? ".", $"req-{seed:00}-*.json").Length + 1;
                    if (Environment.GetEnvironmentVariable("SILENT_FRAME_CLOSE_DETAIL") == "on"
                        && dumpFolder is { Length: > 0 } reqTo)
                    {
                        var json = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
                        string Part(string name, object? o) { try { return name + "\n" + System.Text.Json.JsonSerializer.Serialize(o, json) + "\n"; } catch (Exception ex) { return name + " FAILED " + ex.Message + "\n"; } }
                        File.WriteAllText(Path.Combine(reqTo, $"req-{seed:00}-{requestNumber:00}.json"),
                            Part("IMITATION", req.ImitationPlans) + Part("SEAMS", req.SeamPlans)
                            + Part("SUSPENSIONS", req.SuspensionFigures) + Part("THROUGH", req.VoicesSingingThroughClose)
                            + Part("CADENCES", req.CadencePlans) + Part("RUNS", req.RunIntents) + Part("FLOOR", req.BottomFloorReliefByPhrase) + Part("SIDE", req.CantusSideFree) + Part("PHRASES", req.Phrases.Select(p => new[] { p.Start, p.End })) + Part("FIXED", req.FixedVoices.Select(v => v.Events.Select(e => new[] { e.StartChronons, e.LengthChronons, e.Pitch }))) + Part("SLOTS", req.FreeSlots.Select(s => $"{s.Name} {s.Above} {s.StackIndex} {s.Window.Lowest}-{s.Window.Highest} {s.Species}")));
                    }
                    var through = req.VoicesSingingThroughClose;
                    string closes = req.CadencePlans is null ? "none" : string.Join("; ", req.CadencePlans.Select(c =>
                        $"phrase {c.Phrase + 1}: " + string.Join(",", c.Voices.Select(v => $"{v.Slot}={v.Role}"
                            + (Environment.GetEnvironmentVariable("SILENT_FRAME_CLOSE_DETAIL") == "on"
                                ? $"/{v.Device}/{c.Grade} pins " + string.Join(" ", v.Pins.Select(p => $"g{p.GivenIndex}.{p.AttackOrdinal}:{p.Pitch}"))
                                  + " shapes " + string.Join(" ", v.Shapes.Select(s => $"g{s.GivenIndex}:{s.Shape}"))
                                : "")))
                        + " through [" + (through is not null && c.Phrase < through.Count ? string.Join(",", through[c.Phrase]) : "") + "]"));
                    planLine = planLine.Split("\n    CLOSES ")[0] + "\n    CLOSES " + closes;
                };
                DeepStructureNode? generativeTree = null;
                string? planKind = Environment.GetEnvironmentVariable("SILENT_FRAME_PLAN");
                // The plan builder stands in the app since ruling C154; its two comparison
                // switches are set here from the test program's variables, per thread.
                ChantLedPlanBuilder.ProbeSubjectKeepsMelodyLength = Environment.GetEnvironmentVariable("SILENT_FRAME_SUBJECT_END") == "asis";
                ChantLedPlanBuilder.ProbeFrameStepsOnFinal = Environment.GetEnvironmentVariable("SILENT_FRAME_FRAME_PITCH") == "final";
                MultiVoiceComposer.ProbeChantLedPlan = planKind is "strict" or "loose"
                    ? (melody, modeContext, spanLength) =>
                    {
                        // SILENT_FRAME_CLOCK=bars (ruling C130, first stage): an even clock of
                        // whole bars in the frame's place; the sections are the free cuts'.
                        if (Environment.GetEnvironmentVariable("SILENT_FRAME_CLOCK") == "bars")
                        {
                            var even = ChantLedPlanBuilder.BuildBars(melody, modeContext, planKind == "strict");
                            planLine = "PLAN " + even.Report;
                            MultiVoiceComposer.ProbeScaffoldReplace = _ => (even.Events, even.Phrases);
                            return (even.Plan, even.Source);
                        }
                        // SILENT_FRAME_CUTS=free: cuts at any note, the test's own frame.
                        if (Environment.GetEnvironmentVariable("SILENT_FRAME_CUTS") == "free")
                        {
                            var free = ChantLedPlanBuilder.BuildFree(melody, modeContext, planKind == "strict");
                            planLine = "PLAN " + free.Report;
                            generativeTree = ChantLedPlanBuilder.Tree($"Chant test seed {seed} {planKind}", free.Plan, free.Phrases, planKind == "strict", free.Events);
                            MultiVoiceComposer.ProbeScaffoldReplace = _ => (free.Events, free.Phrases);
                            return (free.Plan, free.Source);
                        }
                        var built = ChantLedPlanBuilder.Build(melody, modeContext, spanLength, planKind == "strict");
                        planLine = "PLAN " + built.Report;
                        return (built.Plan, built.Source);
                    }
                    : null;
                // SILENT_FRAME_FILLER=chant: every frame note but a point's close (the note
                // before a gap, and the last) takes the chant's note sounding at its start.
                MultiVoiceComposer.ProbeScaffoldRewrite = Environment.GetEnvironmentVariable("SILENT_FRAME_FILLER") == "chant"
                    ? frame =>
                    {
                        var chantNotes = events.ToList();
                        var result = frame.ToList();
                        for (int k = 0; k < result.Count; k++)
                        {
                            bool close = k == result.Count - 1
                                || result[k + 1].StartChronons > result[k].StartChronons + result[k].LengthChronons;
                            if (close) continue;
                            long t = result[k].StartChronons;
                            int idx = chantNotes.FindIndex(e => e.StartChronons <= t && t < e.StartChronons + e.LengthChronons);
                            if (idx < 0) idx = chantNotes.FindLastIndex(e => e.StartChronons <= t);
                            if (idx >= 0) result[k] = result[k] with { Pitch = chantNotes[idx].Pitch };
                        }
                        return result;
                    }
                    : null;
                Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanner.ProbeChantIsAnEntry =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_CHANT_ENTRY") == "on" && !melodySource;
                // SILENT_FRAME_SHAPE_DISCOUNT a number: the engine's discount on a rhythm
                // that states part of a subject's rhythm (7.5 a tone in the app).
                JointVoiceSearchEngine.ProbeFigureShapeStatementDiscount =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_SHAPE_DISCOUNT"), out double shapeDiscount) ? shapeDiscount : null;
                // SILENT_FRAME_RHYTHMS=bars (ruling C130, first stage): each voice's rhythm
                // chosen bar by bar from Palestrina's bar rhythms at their measured rates
                // (BarRhythmCensusProbe; counts in hundreds of bars).
                JointVoiceSearchEngine.ProbeBarRhythms = Environment.GetEnvironmentVariable("SILENT_FRAME_RHYTHMS") == "bars"
                    ? ByLengthPitchTogetherWritingSettings.BarRhythms : null;
                // SILENT_FRAME_NOTES=on (2026-11-15, his "rhythm ... needs to be as plastic as
                // the choice of pitches"): in the freely written bars each note chooses its
                // length and pitch together, the lengths at Palestrina's rates by place in
                // the bar (BarRhythmCensusProbe.NoteLengthByPlace). SILENT_FRAME_NOTE_SCALE:
                // ranking points per unit of the length draw. SILENT_FRAME_NOTE_AHEAD: the
                // preference for a length whose next note can pass.
                if (Environment.GetEnvironmentVariable("SILENT_FRAME_NOTES") == "on")
                {
                    // SILENT_FRAME_NOTE_WEIGHTS "place:crotchets=weight;...": weights put in
                    // place of the table's, to fit the written lengths to Palestrina's.
                    var lengthTable = NoteLengthsByPlace.Select(row => row.ToArray()).ToArray();
                    foreach (string part in (Environment.GetEnvironmentVariable("SILENT_FRAME_NOTE_WEIGHTS") ?? "")
                                 .Split(';', StringSplitOptions.RemoveEmptyEntries))
                    {
                        string[] kv = part.Split('='); string[] pl = kv[0].Split(':');
                        int placeIndex = int.Parse(pl[0]), crotchets = int.Parse(pl[1]);
                        double weight = double.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
                        int at = Array.FindIndex(lengthTable[placeIndex], x => x.Crotchets == crotchets);
                        if (at >= 0) lengthTable[placeIndex][at] = (crotchets, weight);
                        else lengthTable[placeIndex] = lengthTable[placeIndex].Append((crotchets, weight)).ToArray();
                    }
                    JointVoiceSearchEngine.ProbeNoteLengths = place => lengthTable[place];
                    JointVoiceSearchEngine.ProbeNoteRhythmScale =
                        double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_NOTE_SCALE"), out double noteScale) ? noteScale : 100;
                    JointVoiceSearchEngine.ProbeNoteNoPassPrice =
                        double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_NOTE_NOPASS"), out double noPass) ? noPass : 0;
                    JointVoiceSearchEngine.ProbeNotePassingAhead =
                        double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_NOTE_AHEAD"), out double noteAhead) ? noteAhead : 0;
                }
                // The crotchet trace (2026-11-15): on whole-bar frame notes, what the chooser
                // weighs, what stands first to be tried, and what the solved search wrote.
                var choice = new SortedDictionary<string, double>(StringComparer.Ordinal);
                void Tally(string key, double by = 1) => choice[key] = choice.GetValueOrDefault(key) + by;
                JointVoiceSearchEngine.ProbeFigureChoice = (len, weighted, ranked) =>
                {
                    if (len != (long)w) return;
                    Tally("A decisions");
                    double total = weighted.Sum(x => (double)Math.Max(0, x.Weight));
                    foreach (var (shape, weight) in weighted)
                        if (weight > 0) Tally($"B weight share {shape}", weight / Math.Max(1, total));
                    Tally(ranked.Count == 0 ? "C first to be tried: nothing" : $"C first to be tried {ranked[0].Shape}");
                    foreach (var (shape, weight) in weighted)
                        if (weight > 0 && !ranked.Any(r => r.Shape == shape)) Tally($"D weighed but not admitted {shape}");
                };
                // SILENT_FRAME_OPENING=note: only a voice's first note in a phrase's first bar
                // is the phrase's opening for the pair rule. SILENT_FRAME_PREVREF=end: a
                // voice's previous note is judged against what its partner sounded when
                // that note ended.
                JointVoiceSearchEngine.ProbeOpeningIsFirstNoteOnly = Environment.GetEnvironmentVariable("SILENT_FRAME_OPENING") == "note";
                JointVoiceSearchEngine.ProbePrevReferenceAtNoteEnd = Environment.GetEnvironmentVariable("SILENT_FRAME_PREVREF") == "end";
                // SILENT_FRAME_UPPER_NEIGHBOUR=refused: a short dissonant upper neighbour has no licence.
                Zylafaun.Services.Generators.Counterpoint.GrammarParser.ProbeUpperNeighbourRefused =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_UPPER_NEIGHBOUR") == "refused";
                // ... or a number: the price on the upper neighbour's return instead.
                JointVoiceSearchEngine.ProbeUpperNeighbourPrice =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_UPPER_NEIGHBOUR"), out double upperPrice) ? upperPrice : 0;
                Zylafaun.Services.Generators.Counterpoint.GrammarParser.ProbeUpperNeighbourExitRefused =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_UPPER_NEIGHBOUR_HELD") == "refused";
                {
                    string[] wm = (Environment.GetEnvironmentVariable("SILENT_FRAME_WEAK_MOVE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
                    JointVoiceSearchEngine.ProbeWeakCrotchetMovePrices = wm.Length == 2
                        ? (double.Parse(wm[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(wm[1], System.Globalization.CultureInfo.InvariantCulture)) : null;
                }
                Zylafaun.Services.Generators.Counterpoint.GrammarParser.ProbeLowerNeighbourExitFourthOnly = Environment.GetEnvironmentVariable("SILENT_FRAME_LOWER_NEIGHBOUR_HELD") == "fourth";
                Zylafaun.Services.Generators.Counterpoint.GrammarParser.ProbeLowerNeighbourExitRefused =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_LOWER_NEIGHBOUR_HELD") is "refused" or "fourth";
                JointVoiceSearchEngine.ProbeHeldLowerNeighbourPrice =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_HELD_LOWER"), out double heldLower) ? heldLower : 0;
                // Rulings C131, C132: SILENT_FRAME_INFLECTION_CLASH=refused, SILENT_FRAME_LOW_PAIR=refused.
                { string loosen = Environment.GetEnvironmentVariable("SILENT_FRAME_CHANT_LOOSEN") ?? ""; JointVoiceSearchEngine.ProbeChantPassingMinimAllowed = loosen.Contains("minim"); JointVoiceSearchEngine.ProbeChantPassingMiddleCrotchetAllowed = loosen.Contains("middle"); }                JointVoiceSearchEngine.ProbeInflectionClashRefused = Environment.GetEnvironmentVariable("SILENT_FRAME_INFLECTION_CLASH") == "refused";
                JointVoiceSearchEngine.ProbeLowPairRefused = Environment.GetEnvironmentVariable("SILENT_FRAME_LOW_PAIR") == "refused";
                Zylafaun.Services.Composing.MultiVoiceComposer.ProbeCloseSingThroughShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_CLOSE_THROUGH"), out double closeThrough) ? closeThrough : 0;
                Zylafaun.Services.Composing.MultiVoiceComposer.ProbeCloseSingThroughKernelToo = Environment.GetEnvironmentVariable("SILENT_FRAME_CLOSE_THROUGH_KERNEL") == "on";
                Zylafaun.Services.Composing.MultiVoiceComposer.ProbeCloseOpensKernel = Environment.GetEnvironmentVariable("SILENT_FRAME_CLOSE_OPEN") == "on";
                JointVoiceSearchEngine.ProbeLeaveCrotchetNotByStepPrice =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_LEAVE_CROTCHET"), out double leaveCrotchet) ? leaveCrotchet : 0;
                JointVoiceSearchEngine.ProbeCrotchetNoOnwardStepPrice =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_ONWARD"), out double onward) ? onward : 0;
                JointVoiceSearchEngine.ProbeStepsOnlyShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_STEPS_ONLY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double stepsOnly) ? stepsOnly : 0;
                JointVoiceSearchEngine.ProbeStepsOnlySameShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_STEPS_SAME"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double stepsSame) ? stepsSame : 0;
                JointVoiceSearchEngine.ProbePassingOnlyShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_PASSING_ONLY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double passingOnly) ? passingOnly : 0;
                JointVoiceSearchEngine.ProbeStrongCrotchetWithheldShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_NO_STRONG_CROTCHET"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double noStrong) ? noStrong : 0;
                JointVoiceSearchEngine.ProbeNeighbourWithheldShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_NEIGHBOUR_WITHHELD"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double nbWithheld) ? nbWithheld : 0;
                JointVoiceSearchEngine.ProbeOnwardOnlyShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_ONWARD_ONLY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double onwardOnly) ? onwardOnly : 0;
                JointVoiceSearchEngine.ProbeRockingWithheldShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_ROCKING_WITHHELD"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double rockWithheld) ? rockWithheld : 0;
                JointVoiceSearchEngine.ProbeLeapWithheldShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_LEAP_WITHHELD"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double leapWithheld) ? leapWithheld : 0;
                // SILENT_FRAME_TOP_GIVEN='under,on' (2026-11-18): the highest written voice's
                // price for singing below the given melody, and for singing its note.
                {
                    string[] tg = (Environment.GetEnvironmentVariable("SILENT_FRAME_TOP_GIVEN") ?? "").Split(',');
                    JointVoiceSearchEngine.ProbeTopUnderGivenPrice = tg.Length == 2 && double.TryParse(tg[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tgUnder) ? tgUnder : 0;
                    // SILENT_FRAME_TOP_RANGE=7: the top voice's range that many semitones above the chant's.
                    MultiVoiceComposer.ProbeTopRangeAboveGiven = Environment.GetEnvironmentVariable("SILENT_FRAME_TOP_RANGE") == "drawn" ? -1 : int.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_TOP_RANGE"), out int topRange) ? topRange : 0;
                    JointVoiceSearchEngine.ProbeTopGivenWholeNote =Environment.GetEnvironmentVariable("SILENT_FRAME_TOP_GIVEN_NOTE") switch { "share" => 1, "any" => 2, _ => 0 };
                    JointVoiceSearchEngine.ProbeTopOnGivenPrice = tg.Length == 2 &&double.TryParse(tg[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tgOn) ? tgOn : 0;
                }
                // SILENT_FRAME_STRUCK_DOWN='semitone,whole tone,fourth,tritone,minor seventh,major seventh'
                // (2026-11-19): the price for leaving a dissonance struck over the held lowest
                // note, on the bar's start or middle, other than by the step down.
                {
                    string[] sd = (Environment.GetEnvironmentVariable("SILENT_FRAME_STRUCK_DOWN") ?? "").Split(',');
                    double[]? prices = null;
                    if (sd.Length == 6)
                    {
                        prices = new double[12];
                        int[] at = { 1, 2, 5, 6, 10, 11 };
                        for (int sdAt = 0; sdAt < 6; sdAt++)
                            prices[at[sdAt]] = double.TryParse(sd[sdAt],System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sdPrice) ? sdPrice : 0;
                    }
                    JointVoiceSearchEngine.ProbeStruckOverHeldNotDownPrice = prices;
                    // SILENT_FRAME_STEPS_CONSONANT=on (2026-11-19): in the steps-only test, on the
                    // bar's start, a step onto a dissonance over the held lowest note is no surviving step.
                    // SILENT_FRAME_SUSPENDER_UPPER=on (2026-11-19): the suspender-only test counts only
                    // a note that makes a held UPPER voice the suspension, not one over the held lowest.
                    JointVoiceSearchEngine.ProbeSuspenderUpperOnly = Environment.GetEnvironmentVariable("SILENT_FRAME_SUSPENDER_UPPER") == "on";
                    JointVoiceSearchEngine.ProbeStepsOnlyConsonantOverHeld =Environment.GetEnvironmentVariable("SILENT_FRAME_STEPS_CONSONANT") == "on";
                }
                JointVoiceSearchEngine.ProbeMiddleCrotchetWeakShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_MIDDLE_CROTCHET"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double middleCrotchet) ? middleCrotchet : 0;
                JointVoiceSearchEngine.ProbeSuspenderOnlyShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_SUSPENDER_ONLY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double suspenderOnly) ? suspenderOnly : 0;
                JointVoiceSearchEngine.ProbeHeldStepDownOnlyShare =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_HELD_DOWN_ONLY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double heldDownOnly) ? heldDownOnly : 0;
                // SILENT_FRAME_FULL_ON_FINAL (C139): off = Full at the piece's end only, as before;
                // evade = Full where the chant lands on the final, but still open to an evasion.
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeNoFullOnFinal =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_FULL_ON_FINAL") == "off";
                Zylafaun.Services.Generators.Counterpoint.Texture.SeamPlanner.ProbeEvadeFullCloses =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_FULL_ON_FINAL") == "evade";
                MultiVoiceComposer.ProbeNoSuspensionFigures = Environment.GetEnvironmentVariable("SILENT_FRAME_NO_FIGURES") == "on";
                // 2026-11-22, the melody-as-source grind (each unset = as before):
                // SILENT_FRAME_HELD_DOWN_ONLY_LOWEST a share: HELD_DOWN_ONLY for the lowest voice alone.
                // SILENT_FRAME_OVER_LOW_WITHHELD='start,middle': the shares of bar starts and bar
                //   middles where a strong note dissonant over the held lowest note is not offered.
                // SILENT_FRAME_MIDDLE_SUSPENDER_WITHHELD a share: of bar middles where a strong note
                //   that makes a held note a suspension is not offered.
                // SILENT_FRAME_SUSPENDER_ONLY_MINIM a share: SUSPENDER_ONLY for a note of exactly a minim.
                // SILENT_FRAME_CROSSING='lowest,upper': the factor on the weight of a length that
                //   carries a note over the bar line, for the lowest voice and for the others.
                {
                    static double? Share(string name) => double.TryParse(Environment.GetEnvironmentVariable(name),
                        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : null;
                    static double[] Pair(string name)
                    {
                        string[] p = (Environment.GetEnvironmentVariable(name) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
                        return p.Length == 2 ? p.Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : new double[] { 0, 0 };
                    }
                    // SILENT_FRAME_VOICE_LENGTHS='t=f1,f2,f3,f4,f6,f8;i=...;b=...': the factor on each
                    //   length's weight (1, 2, 3, 4, 6, 8 crotchets) for the top, inner and bottom voices.
                    // SILENT_FRAME_VOICE_MOVES='t=same,step,third,leap;i=...;b=...': added to MOVE's prices
                    //   for the top, inner and bottom voices.
                    static double[][]? ByVoice(string name, int count)
                    {
                        string text = Environment.GetEnvironmentVariable(name) ?? "";
                        if (text.Length == 0) return null;
                        var table = new double[3][];
                        foreach (string part in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
                        {
                            string[] kv = part.Split('=');
                            int at = kv[0].Trim() switch { "t" => 0, "i" => 1, "b" => 2, _ => -1 };
                            double[] values = kv[1].Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                            if (at >= 0 && values.Length == count) table[at] = values;
                        }
                        return table;
                    }
                    JointVoiceSearchEngine.ProbeNoteLengthFactorByVoice = ByVoice("SILENT_FRAME_VOICE_LENGTHS", 6);
                    JointVoiceSearchEngine.ProbeMovePriceByVoice = ByVoice("SILENT_FRAME_VOICE_MOVES", 4);
                    // SILENT_FRAME_HELD_SUSPENDER_ONLY a share: SUSPENDER_ONLY from the held voice's side
                    //   (only pitches that will be a suspension against a voice already written).
                    JointVoiceSearchEngine.ProbeHeldSuspenderOnlyShare = Share("SILENT_FRAME_HELD_SUSPENDER_ONLY") ?? 0;
                    // SILENT_FRAME_NOTE_HELD_SIDE=on: in note-by-note writing a note carried over the bar
                    //   line to the next bar's middle is seen from the held side as a coming suspension.
                    JointVoiceSearchEngine.ProbeNoteModeHeldSideSuspends = Environment.GetEnvironmentVariable("SILENT_FRAME_NOTE_HELD_SIDE") == "on";
                    JointVoiceSearchEngine.ProbeHeldStepDownOnlyShareLowest = Share("SILENT_FRAME_HELD_DOWN_ONLY_LOWEST");
                    JointVoiceSearchEngine.ProbeSuspenderOnlyMinimShare = Share("SILENT_FRAME_SUSPENDER_ONLY_MINIM");
                    JointVoiceSearchEngine.ProbeMiddleSuspenderWithheldShare = Share("SILENT_FRAME_MIDDLE_SUSPENDER_WITHHELD") ?? 0;
                    // SILENT_FRAME_MIDDLE_DISSONANT_WITHHELD a share: of bar middles where a note of a
                    //   minim or longer that is dissonant with a held note is not offered.
                    JointVoiceSearchEngine.ProbeMiddleLongDissonantWithheldShare = Share("SILENT_FRAME_MIDDLE_DISSONANT_WITHHELD") ?? 0;
                    // The same two from the held note's side: SILENT_FRAME_HELD_LOW_WITHHELD a share (a
                    //   note that would be the lowest, held over a bar's start under a dissonance already
                    //   written) and SILENT_FRAME_HELD_MIDDLE_WITHHELD a share (a note that would be held
                    //   through a bar's middle against a dissonant minim already written).
                    JointVoiceSearchEngine.ProbeHeldLowestUnderStrikeWithheldShare = Share("SILENT_FRAME_HELD_LOW_WITHHELD") ?? 0;
                    // SILENT_FRAME_STRUCK_DOWN_ONLY a share: after a dissonance struck over the held lowest
                    //   note on the bar's start or middle, only the step down is offered where it survives.
                    JointVoiceSearchEngine.ProbeStruckOverHeldStepDownOnlyShare = Share("SILENT_FRAME_STRUCK_DOWN_ONLY") ?? 0;
                    // SILENT_FRAME_HELD_NOT_DOWN_WITHHELD a share: the same from the held note's side (a
                    //   lowest note held under a written dissonance that does not leave by the step down).
                    JointVoiceSearchEngine.ProbeHeldUnderStrikeNotDownWithheldShare = Share("SILENT_FRAME_HELD_NOT_DOWN_WITHHELD") ?? 0;
                    JointVoiceSearchEngine.ProbeHeldThroughMiddleStrikeWithheldShare = Share("SILENT_FRAME_HELD_MIDDLE_WITHHELD") ?? 0;
                    double[] overLow = Pair("SILENT_FRAME_OVER_LOW_WITHHELD");
                    JointVoiceSearchEngine.ProbeOverHeldLowestWithheldStart = overLow[0];
                    JointVoiceSearchEngine.ProbeOverHeldLowestWithheldMiddle = overLow[1];
                    double[] crossing = Pair("SILENT_FRAME_CROSSING");
                    JointVoiceSearchEngine.ProbeCrossingLengthFactorLowest = crossing[0];
                    JointVoiceSearchEngine.ProbeCrossingLengthFactorUpper = crossing[1];
                    // SILENT_FRAME_INFLECTED_RETURN=refused: B natural, C, B flat (a step out and a
                    // step back a semitone off where the voice started) is not written.
                    JointVoiceSearchEngine.ProbeInflectedReturnRefused = Environment.GetEnvironmentVariable("SILENT_FRAME_INFLECTED_RETURN") == "refused";
                }
                // C139 second amendment: SILENT_FRAME_SUSPENSIONS_UNTESTED=on = as before it;
                // the STAGED line counts the staged suspensions that stand and that do not.
                // The planned suspension figures' fate (C105 trace, 2026-11-17): at each solved
                // search, the figures requested, accepted by the grid, given up, written as planned.
                JointVoiceSearchEngine.ProbeFiguresSettled = (requested, accepted, givenUp, asPlanned) =>
                {
                    if (givenUp < 0) return;
                    planLine = planLine.Split("\n    FIGURES ")[0]
                        + $"\n    FIGURES requested {requested}, accepted {accepted}, given up {givenUp}, written as planned {asPlanned}";
                };
                // SILENT_FRAME_FIGURE_MODE 1 = the held voice's rhythm only; 2 = the rhythm and the
                // striker's attack on the bar line, with no requirement on the pitches (C105's switch).
                JointVoiceSearchEngine.ProbeFigureMode = int.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_FIGURE_MODE"), out int figureMode) ? figureMode : 0;
                MultiVoiceComposer.ProbeFiguresUntested = Environment.GetEnvironmentVariable("SILENT_FRAME_FIGURES_UNTESTED") == "on";
                MultiVoiceComposer.ProbeSuspensionsUntested =Environment.GetEnvironmentVariable("SILENT_FRAME_SUSPENSIONS_UNTESTED") == "on";
                MultiVoiceComposer.ProbeSuspensionsFitted = (keptCount, droppedCount) =>
                    planLine += $"\n    STAGED suspensions: {keptCount} fit and stand, {droppedCount} do not fit and are not staged";
                // C140 sixth amendment: SILENT_FRAME_MISFIT = 'ignore' (the planner as it stood:
                // the next pair, then the next place) or the list's options in order, by name,
                // comma-separated; unset = a new agent's list. The MISFIT line tallies the figures.
                {
                    string misfit = Environment.GetEnvironmentVariable("SILENT_FRAME_MISFIT") ?? "";
                    MultiVoiceComposer.ProbeMisfitListIgnored = misfit == "ignore";
                    MultiVoiceComposer.ProbeMisfitOrder = misfit is "" or "ignore" ? null
                        : misfit.Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => Enum.Parse<Zylafaun.Services.Generators.Counterpoint.FigureMisfitOption>(s.Trim())).ToList();
                }
                MultiVoiceComposer.ProbeMisfitTally = t =>
                    planLine += $"\n    MISFIT drawn {t.FitAsDrawn + t.Misfits}, fit as drawn {t.FitAsDrawn}, moved {t.Moved}, "
                        + $"other pair {t.OtherPair}, shortened {t.Shortened}, substituted {t.Substituted}, "
                        + $"left out {t.LeftOut}, awaiting the user {t.AwaitingUser.Count}";
                Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanner.ProbeSuspendedCantizansMayElide =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_SUSPENDED_MAY_ELIDE") == "on";
                { string[] seamRest = (Environment.GetEnvironmentVariable("SILENT_FRAME_SEAM_REST") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
                  MultiVoiceComposer.ProbeSeamOptions = seamRest.Length == 2 ? Zylafaun.Services.Generators.Counterpoint.Texture.SeamPlannerOptions.PracticeDefault with { RestRate = double.Parse(seamRest[0], System.Globalization.CultureInfo.InvariantCulture), RestExtensionGivenNotes = int.Parse(seamRest[1]) } : null; }
                JointVoiceSearchEngine.ProbeRockingPrice =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_ROCKING"), out double rocking) ? rocking : 0;
                JointVoiceSearchEngine.ProbeHeldPassingPreference =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_HELD_PASSING"), out double heldPassing) ? heldPassing : 0;
                JointVoiceSearchEngine.ProbeLowerNeighbourPrice =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_LOWER_NEIGHBOUR"), out double lowerPrice) ? lowerPrice : 0;
                // SILENT_FRAME_MOVE "same,step,third,leap,turn": prices by kind of move.
                {
                    string[] mv = (Environment.GetEnvironmentVariable("SILENT_FRAME_MOVE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
                    double Mv(int k) => double.Parse(mv[k], System.Globalization.CultureInfo.InvariantCulture);
                    JointVoiceSearchEngine.ProbeMovePrices = mv.Length == 5 ? (Mv(0), Mv(1), Mv(2), Mv(3), Mv(4)) : null;
                }
                // SILENT_FRAME_REST_DISSONANCE=refused: no short dissonant note before a rest.
                JointVoiceSearchEngine.ProbeDissonanceBeforeRestRefused =
                    Environment.GetEnvironmentVariable("SILENT_FRAME_REST_DISSONANCE") == "refused";
                JointVoiceSearchEngine.ProbeBarKind = kind => Tally("G bar " + kind);
                var pairExamples = new Dictionary<string, string>();
                JointVoiceSearchEngine.ProbePairRefusal = (key, text) =>
                {
                    Tally("H pair " + key.Replace("; ", " / ").Replace("=", " is "));
                    string rule = key.Split(';')[0];
                    if (!pairExamples.ContainsKey(rule) && text.Length > 0)
                    {
                        pairExamples[rule] = text;
                        Tally("I example " + rule + " :: " + text.Replace("; ", ", ").Replace("=", " is "));
                    }
                };
                JointVoiceSearchEngine.ProbeShapeWritten = (len, shape) =>
                {
                    if (len != (long)w) return;
                    Tally("E written");
                    Tally($"F written {shape}");
                };
                // The step trace (2026-11-15): at each voice's first arrival at a place where
                // it has a note before, what survives the rules, what stands first, and
                // which rules refused the pitches a step away.
                var move = new SortedDictionary<string, double>(StringComparer.Ordinal);
                void MoveTally(string key, double by = 1) => move[key] = move.GetValueOrDefault(key) + by;
                var moveSeen = new HashSet<(int, int)>();
                static string MoveClass(int d) { int a = Math.Abs(d); return a == 0 ? "same" : a <= 2 ? "step" : a <= 4 ? "third" : "leap"; }
                // What each candidate at the present place was charged, by rule.
                (int Slot, int Col) scoredAt = (-1, -1);
                var scored = new Dictionary<int, List<(double Amount, string Rules)>>();
                JointVoiceSearchEngine.ProbeCandidateScored = (slot, col, pitch, rank, parts) =>
                {
                    if (scoredAt != (slot, col)) { scoredAt = (slot, col); scored.Clear(); }
                    scored[pitch] = parts.Where(p => p.Amount != 0).ToList();
                };
                JointVoiceSearchEngine.ProbeMoveChoice = e =>
                {
                    if (!moveSeen.Add((e.Slot, e.Col))) return;
                    if (e.CadencePin || e.ImitationPin)
                    {
                        MoveTally("A places with a planned note (cadence or entry)");
                        if (e.Ranked.Count > 0) MoveTally($"B planned note: {MoveClass(e.Ranked[0].Pitch - e.Peak)}");
                        return;
                    }
                    MoveTally("C places freely chosen");
                    if (e.Ranked.Count == 0) { MoveTally("D nothing survives"); return; }
                    var best = e.Ranked.OrderBy(r => r.Rank).First();
                    MoveTally($"E first choice: {MoveClass(best.Pitch - e.Peak)}");
                    MoveTally("F surviving pitches", e.Ranked.Count);
                    MoveTally("G surviving pitches a step away", e.Ranked.Count(r => MoveClass(r.Pitch - e.Peak) == "step"));
                    bool stepSurvives = e.Ranked.Any(r => MoveClass(r.Pitch - e.Peak) == "step");
                    MoveTally(stepSurvives ? "H a step survives" : "H no step survives");
                    if (stepSurvives && MoveClass(best.Pitch - e.Peak) != "step")
                    {
                        MoveTally("I a step survives but is not first");
                        double bestStep = e.Ranked.Where(r => MoveClass(r.Pitch - e.Peak) == "step").Min(r => r.Rank);
                        MoveTally("J rank gap, step behind the first choice (sum)", bestStep - best.Rank);
                        MoveTally($"L the first choice in its place is a {MoveClass(best.Pitch - e.Peak)}");
                        int stepPitch = e.Ranked.Where(r => MoveClass(r.Pitch - e.Peak) == "step").OrderBy(r => r.Rank).First().Pitch;
                        if (scoredAt == (e.Slot, e.Col))
                        {
                            if (scored.TryGetValue(stepPitch, out var stepParts))
                                foreach (var (amount, rules) in stepParts) MoveTally($"M charged to the best step: {rules.Replace(";", ",").Replace("=", ":")}", amount);
                            if (scored.TryGetValue(best.Pitch, out var bestParts))
                                foreach (var (amount, rules) in bestParts) MoveTally($"N charged to the first choice: {rules.Replace(";", ",").Replace("=", ":")}", amount);
                        }
                    }
                    foreach (var r in e.Refused)
                        if (MoveClass(r.Pitch - e.Peak) == "step") MoveTally($"K step refused by {r.Reason}");
                };
                // SILENT_FRAME_PASSING_PREF a number: the preference for the passing crotchet.
                JointVoiceSearchEngine.ProbeOffCrotchetPassingPreference =
                    double.TryParse(Environment.GetEnvironmentVariable("SILENT_FRAME_PASSING_PREF"), out double passingPref) ? passingPref : null;
                JointVoiceSearchEngine.ProbeOffCrotchetStep = key => MoveTally("P off-crotchet step, " + key);
                // SILENT_FRAME_TAPS=off: the measuring taps above are not set, so the search runs
                // at the speed it has without them (they gather every decision's candidates).
                if (Environment.GetEnvironmentVariable("SILENT_FRAME_TAPS") == "off")
                {
                    JointVoiceSearchEngine.ProbeFigureChoice = null; JointVoiceSearchEngine.ProbePairRefusal = null;
                    JointVoiceSearchEngine.ProbeShapeWritten = null; JointVoiceSearchEngine.ProbeCandidateScored = null;
                    JointVoiceSearchEngine.ProbeMoveChoice = null; JointVoiceSearchEngine.ProbeOffCrotchetStep = null;
                    JointVoiceSearchEngine.ProbeChantStrikeRefused = null;
                }
                // SILENT_FRAME_PASSING_CHORD=on: a passing crotchet is not put to the whole-chord test.
                JointVoiceSearchEngine.ProbePassingCrotchetPassesChordTest = Environment.GetEnvironmentVariable("SILENT_FRAME_PASSING_CHORD") == "on";
                var deadEnds = new List<string>();
                JointVoiceSearchEngine.ProbeDeadEnd = d => deadEnds.Add(
                    $"{d.VoiceName} bar {d.OnsetChronons / (long)w + 1}: "
                    + string.Join(", ", d.Diagnostics.RefusalCounts.OrderByDescending(kv => kv.Value).Take(6)
                        .Select(kv => $"{kv.Key} {kv.Value:N0}"))
                    + (d.HotSpot is { } hs ? " | hot spot: " + hs.Describe() : ""));
                int bars = (int)((kept.TotalChronons + w - 1) / w) + 1;
                var score = new Composition(surfaceChannelCount: 1, initialMeasureCount: bars);
                int church = kept.Mode ?? 1;
                string mode = ((church + 1) / 2) switch { 1 => "Dorian", 2 => "Phrygian", 3 => "Lydian", _ => "Mixolydian" };
                if (church % 2 == 0) mode = "Hypo" + mode.ToLowerInvariant();
                var record = score.Idioms[0];
                record.Name = "Modal";
                record.Idiom = IdiomDefaults.DefaultCMajorLike();
                record.StyleName = "Late Renaissance polyphony";
                var attribute = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
                attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = mode });
                attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = (kept.FinalisMidi ?? events[^1].Pitch).ToString() });
                record.Attributes.TryAdd(attribute);
                var chantChannels = PieceAssembler.PlaceInto(score, new[] { ("Chant", (IReadOnlyList<VoiceEvent>)events) }, 0UL);

                var clock = System.Diagnostics.Stopwatch.StartNew();
                var span = new ChrononSpan(0, (ulong)bars * w);
                var prepared = CounterpointAgentApplication.Prepare(score, span, agent, seed,
                    timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(
                        double.Parse(Environment.GetEnvironmentVariable("SILENT_FRAME_SECONDS") ?? "90")), _ => false),
                    captureAnnotations: true);
                if (Environment.GetEnvironmentVariable("SILENT_FRAME_PAIRWISE") == "off" && prepared.Request is not null)
                    prepared = prepared with
                    {
                        Request = prepared.Request with
                        {
                            StandingMaterial = prepared.Request.StandingMaterial!
                                .Select(s => s with { JudgePairwise = false }).ToList(),
                        },
                    };
                // Melody as source: the chant stays the source of the subjects (the melody
                // Prepare read) and is no longer standing material, so no voice hears it.
                if (melodySource && prepared.Request is not null)
                    prepared = prepared with
                    {
                        Request = prepared.Request with { StandingMaterial = null },
                        StandingChannels = null,
                    };
                var outcome = prepared.Request is null
                    ? new CounterpointAgentApplication.Outcome(false, prepared.Message)
                    : CounterpointAgentApplication.Place(score, span, prepared,
                        CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request));
                if (!outcome.Success)
                {
                    lines[i] = $"seed {seed}: {mode}, chant {events.Count} notes, {bars} bars: NOT written in {clock.Elapsed.TotalSeconds:0.0} s; {outcome.Message.Split('\n')[0]}"
                        + $"\n    {deadEnds.Count} dead end(s); last: " + (deadEnds.Count > 0 ? deadEnds[^1] : "none")
                        + "\n    " + planLine
                        + "\n    " + frameLine
                        + "\n    FIRST dead end: " + (deadEnds.Count > 0 ? deadEnds[0] : "none")
                        + "\n    CHANT opens: " + string.Join(" ", events.Take(10).Select(e => $"{e.Pitch}@{e.StartChronons / (double)cr:0.#}+{e.LengthChronons / (double)cr:0.#}"))
                        + "\n    RULE: " + string.Join("; ", refusedBy.OrderByDescending(kv => kv.Value).Take(12).Select(kv => $"{kv.Key} {kv.Value:N0}"))
                        + "\n    CHANT lengths in crotchets: " + string.Join(" ", events.GroupBy(e => e.LengthChronons / (double)cr).OrderBy(g => g.Key).Select(g => $"{g.Key:0.#}×{g.Count()}"));
                    return;
                }
                // Melody as source: the chant is taken out of the finished piece (it was placed
                // in the score only so that Prepare reads it as the melody).
                if (melodySource)
                    foreach (var measure in score.Measures)
                        if (measure.GetChannelBar(chantChannels[0]) is { } chantBar)
                            foreach (var note in chantBar.Events.OfType<ZyNote>().ToList())
                                chantBar.RemoveEvent(note);
                // The written voices' rhythm against the chant's.
                var chantStarts = events.Select(e => e.StartChronons).ToHashSet();
                var sb = new StringBuilder();
                sb.Append($"seed {seed}: {mode}, chant {events.Count} notes, {bars} bars: WRITTEN in {clock.Elapsed.TotalSeconds:0.0} s;");
                foreach (int ch in outcome.ChannelsWritten!)
                {
                    var notes = CounterpointAgentApplication.EventsIn(score, ch, new ChrononSpan(0, (ulong)bars * w));
                    int withChant = notes.Count(n => chantStarts.Contains(n.StartChronons));
                    sb.Append($" [{score.GetChannelMetadata(ch)?.Name}: {notes.Count} notes, {100.0 * withChant / Math.Max(1, notes.Count):0}% struck with a chant note; quavers "
                        + string.Join(" ", notes.GroupBy(n => n.LengthChronons / (double)q).OrderBy(g => g.Key).Select(g => $"{g.Key:0.##}×{g.Count()}")) + "]");
                }
                sb.Append($"\n    {deadEnds.Count} dead end(s) on the way\n    {planLine}\n    {frameLine}");
                if (divisionLine.Length > 0) sb.Append("\n    " + divisionLine);
                sb.Append("\n    CHOICE " + string.Join("; ", choice.Select(kv => $"{kv.Key}={kv.Value:0.##}")));
                sb.Append("\n    MOVE " + string.Join("; ", move.Select(kv => $"{kv.Key}={kv.Value:0.##}")));
                lines[i] = sb.ToString();
                // SILENT_FRAME_DUMP a folder: the piece's notes as plain text, one file a
                // seed, in MelodyLineDumpProbe's form (for MelodyLineMeasureProbe).
                if (dumpFolder is { Length: > 0 } dumpTo)
                {
                    var dump = new StringBuilder();
                    dump.AppendLine($"P|seed {seed}|{w / 4}");
                    foreach (var e in frameNotes.OrderBy(e => e.StartChronons))
                        dump.AppendLine($"F|{e.StartChronons}|{e.LengthChronons}|{e.Pitch}");
                    // Melody as source: the chant is not heard, so it is no voice of the file.
                    if (!melodySource)
                    {
                        dump.AppendLine("V|given|Chant");
                        foreach (var e in events.OrderBy(e => e.StartChronons))
                            dump.AppendLine($"N|{e.StartChronons}|{e.LengthChronons}|{e.Pitch}");
                    }
                    foreach (int ch in outcome.ChannelsWritten!)
                    {
                        dump.AppendLine($"V|written|{score.GetChannelMetadata(ch)?.Name}");
                        foreach (var e in CounterpointAgentApplication.EventsIn(score, ch, new ChrononSpan(0, (ulong)bars * w)).OrderBy(e => e.StartChronons))
                            dump.AppendLine($"N|{e.StartChronons}|{e.LengthChronons}|{e.Pitch}");
                    }
                    File.WriteAllText(Path.Combine(dumpTo, $"seed {seed:00}.txt"), dump.ToString());
                    if (traceLines is not null) File.WriteAllLines(Path.Combine(dumpTo, $"trace seed {seed:00}.txt"), traceLines);
                }
                _ = generativeTree;   // the test's own plan tree is no longer stored: the piece keeps the composer's tree (Place)
                if (!string.IsNullOrEmpty(saveTo))
                    CompositionFileService.Save(score, Path.Combine(saveTo, $"Silent frame seed {seed}.zycomp"),
                        storeDerivedAnnotations: true, storeGenerativeTree: true);
                if (!string.IsNullOrEmpty(saveTo))
                    File.WriteAllText(Path.Combine(saveTo, $"Silent frame seed {seed} plan.txt"), (planLine + Environment.NewLine + frameLine)
                            .Replace("; ", Environment.NewLine + "  ").Replace(": bar", ":" + Environment.NewLine + "  bar"));
            }
            catch (Exception ex)
            {
                lines[i] = $"seed {seed}: THREW {ex.GetType().Name}: {ex.Message.Split('\n')[0]}";
            }
            finally { Zylafaun.Services.Generators.Counterpoint.GrammarParser.ProbeLowerNeighbourExitRefused = false; JointVoiceSearchEngine.ProbeHeldLowerNeighbourPrice = 0; JointVoiceSearchEngine.ProbeChantPassingMinimAllowed = false; JointVoiceSearchEngine.ProbeChantPassingMiddleCrotchetAllowed = false; JointVoiceSearchEngine.ProbeInflectionClashRefused = false; JointVoiceSearchEngine.ProbeLowPairRefused = false; JointVoiceSearchEngine.ProbeRockingPrice = 0; JointVoiceSearchEngine.ProbeWeakCrotchetMovePrices = null; JointVoiceSearchEngine.ProbeHeldPassingPreference = 0; JointVoiceSearchEngine.ProbeNoteNoPassPrice = 0; Zylafaun.Services.Generators.Counterpoint.GrammarParser.ProbeUpperNeighbourExitRefused = false; JointVoiceSearchEngine.ProbeMovePrices = null; JointVoiceSearchEngine.ProbeLowerNeighbourPrice = 0; JointVoiceSearchEngine.ProbeUpperNeighbourPrice = 0; JointVoiceSearchEngine.ProbeDissonanceBeforeRestRefused = false; Zylafaun.Services.Generators.Counterpoint.GrammarParser.ProbeUpperNeighbourRefused = false; JointVoiceSearchEngine.ProbeOpeningIsFirstNoteOnly = false; JointVoiceSearchEngine.ProbePrevReferenceAtNoteEnd = false; JointVoiceSearchEngine.ProbePairRefusal = null; JointVoiceSearchEngine.ProbeBarKind = null; JointVoiceSearchEngine.ProbeNoteLengths = null; JointVoiceSearchEngine.ProbeNoteRhythmScale = 0; JointVoiceSearchEngine.ProbeNotePassingAhead = 0; JointVoiceSearchEngine.ProbePassingCrotchetPassesChordTest = false; JointVoiceSearchEngine.ProbeOffCrotchetStep = null; JointVoiceSearchEngine.ProbeOffCrotchetPassingPreference = null; JointVoiceSearchEngine.ProbeCandidateScored = null; JointVoiceSearchEngine.ProbeMoveChoice = null; JointVoiceSearchEngine.ProbeBarRhythms = null; JointVoiceSearchEngine.ProbeFigureChoice = null; JointVoiceSearchEngine.ProbeShapeWritten = null; JointVoiceSearchEngine.ProbeFigureShapeStatementDiscount = null; MultiVoiceComposer.ProbeScaffoldReplace = null; Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanner.ProbeChantIsAnEntry = false; MultiVoiceComposer.ProbeScaffoldRewrite = null; MultiVoiceComposer.ProbeChantLedPlan = null; MultiVoiceComposer.ProbeScaffoldEmitted = null; JointVoiceSearchEngine.ProbeChantStrikeRefused = null; JointVoiceSearchEngine.ProbeDeadEnd = null; JointVoiceSearchEngine.ProbeChantPassingRule = false; }
        });
        if (Environment.GetEnvironmentVariable("SILENT_FRAME_LINE_CLOSES_OUT") is { Length: > 0 } lineClosesOut)
        {
            File.WriteAllLines(lineClosesOut, LineCloseCounts.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => $"{kv.Value,10:N0}  {kv.Key}"));
            LineCloseCounts.Clear();
        }
        if (Environment.GetEnvironmentVariable("SILENT_FRAME_CHANT_REFUSALS_OUT") is { Length: > 0 } chantRefusalsOut)
        {
            long allRefused = ChantRefusals.Values.Sum();
            File.WriteAllLines(chantRefusalsOut, new[] { $"refused chant notes under a held note: {allRefused:N0}" }
                .Concat(ChantRefusals.OrderByDescending(kv => kv.Value)
                    .Select(kv => $"{100.0 * kv.Value / Math.Max(1, allRefused),5:0.0}%  {kv.Value,12:N0}  {kv.Key}")));
            ChantRefusals.Clear();
        }
        JointVoiceSearchEngine.ProbePhraseBudgetScale = 1.0;
        JointVoiceSearchEngine.ProbePhaseShape = 0;
        JointVoiceSearchEngine.ProbeCompletableTableNotesOnly = false;
        JointVoiceSearchEngine.ProbeGivenVoiceUnderAHoldOwesNoExit = false;
        JointVoiceSearchEngine.ProbeChantMiddleStepFiguresRefused = false;
        JointVoiceSearchEngine.ProbeHeldSuspensionPreference = null;
        JointVoiceSearchEngine.ProbeHeldStepDownPreference = null;
        CounterpointAgentDeployment.ProbeCantusLengthFactor = 1;
        ByLengthPitchTogetherWriting.ProbeSoundingChantPassingRuleOff = false;
        ByLengthPitchTogetherWriting.ProbeScoutingOff = false;
        ByLengthPitchTogetherWriting.LeastGivenNotesOfAStretch = leastNotesBefore;
        ByLengthPitchTogetherWriting.AskAboutRest = askAboutRestBefore;
        if (modeList is not null)
            for (int k = 0; k < lines.Length; k++) lines[k] = modeList[k / seeds] + " " + lines[k];
        File.WriteAllLines(outPath, lines.Prepend(voicesLine));
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLeadingNoteTritoneTrace = null;
        File.WriteAllLines(Path.ChangeExtension(outPath, null) + "-tritone-closes.txt",
            tritoneCloses.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Value}\t{kv.Key}"));
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceBetweenWrittenVoices.ProbeTrace = null;
        JointVoiceSearchEngine.ProbeBetweenWrittenPinRefusals = null;
        JointVoiceSearchEngine.ProbeParallelPerfectPolicy = null;
        JointVoiceSearchEngine.ProbeParallelPerfectSendBacks = -1;
        JointVoiceSearchEngine.ProbeRefusalTotals = null;
        JointVoiceSearchEngine.ProbeParallelCadencePinsRefused = null;
        JointVoiceSearchEngine.ProbeParallelEntryPinsRefused = null;
        File.WriteAllLines(Path.ChangeExtension(outPath, null) + "-parallel-totals.txt",
            parallelTotals.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Value}\t{kv.Key}"));
        File.WriteAllLines(Path.ChangeExtension(outPath, null) + "-between-closes.txt",
            betweenCloses.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Value}\t{kv.Key}"));
        // The planned figures' fate over every written piece (C105 trace, 2026-11-17).
        if (JointVoiceSearchEngine.ProbeFigureBreakdown is { } breakdown)
        {
            File.WriteAllLines(Path.ChangeExtension(outPath, null) + "-figures.md",
                breakdown.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => $"{kv.Key} | {kv.Value[0]} | {kv.Value[1]} | {kv.Value[2]}"));
            JointVoiceSearchEngine.ProbeFigureBreakdown = null;
        }
    }
}
