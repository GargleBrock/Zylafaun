using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// 2026-11-28, for the design of suspension cadences between two written voices inside the
/// chant's phrases (the question ruling C156's eleventh amendment ends on). Two measurements.
///
/// <see cref="Measure"/>: what the OTHER voices do at each of Palestrina's suspension cadences
/// (the voices that are neither the voice with the leading note nor the voice that steps down
/// to the arrival tone): whether they hold, move or rest through the semibreve before the
/// arrival, what they do at the arrival and after it, which tone they sound against the
/// arrival tone, which two voices make the cadence, and how far apart the cadences lie. The
/// same code reads the program's pieces. CADENCE_OTHERS_OUT = the report (the probe runs only
/// when it is set); CADENCE_OTHERS_CORPUS = the corpus folder (MEASURE_CORPUS_MODE and
/// MEASURE_CORPUS_AMBITUS keep one mode); CADENCE_OTHERS_HIS_VOICES = 4 (default) or "all";
/// CADENCE_OTHERS_SETS = label=path;label=path, pieces as SilentFrameProbe's SILENT_FRAME_DUMP
/// writes them.
///
/// <see cref="ChantPlaces"/>: how many places inside the phrases of the program's chants could
/// carry such a cadence, by three forms (the chant itself steps down; the chant holds another
/// tone of the cadence while two written voices make it; the chant left as it stands, the
/// written voices holding across its crotchets). CADENCE_PLACES_OUT = the report;
/// CADENCE_PLACES_SETS = mode=path;mode=path (the mode's name gives the final);
/// CADENCE_PLACES_PAIRS = the tones the chant may hold just before the arrival and at it, as
/// degrees above the arrival tone, e.g. "5>1;5>5;5>3" (the fifth, then the arrival tone, and so
/// on).
/// </summary>
public class CadenceOtherVoicesProbe
{
    private const long S = NoteValue.Semibreve;
    private const long M = NoteValue.Minim;
    private const long C = NoteValue.Semiminim;

    private static int Mod12(int v) => ((v % 12) + 12) % 12;

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("CADENCE_OTHERS_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("CADENCE_OTHERS_CORPUS") ?? "";
        string sets = Environment.GetEnvironmentVariable("CADENCE_OTHERS_SETS") ?? "";
        bool allVoiceCounts = Environment.GetEnvironmentVariable("CADENCE_OTHERS_HIS_VOICES") == "all";

        var columns = new List<(string Label, CadentialTritoneProbe.Column Figures)>();
        if (corpus.Length > 0)
        {
            var his = MeasuredCorpusByMode.Load(corpus)
                .Where(m => allVoiceCounts || m.Voices.Count(v => v.Notes.Count > 0) == 4).ToList();
            columns.Add(("Palestrina", Figures(his)));
        }
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            columns.Add((part[..eq].Trim(), Figures(TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim()))));
        }
        const string heading =
            "# The other voices at the suspension cadence: Palestrina's and the program's\n\n"
            + "Written by `CadenceOtherVoicesProbe`. The two cadencing voices are the voice with the leading\n"
            + "note and the voice that steps down to the arrival tone; every other voice of the movement is\n"
            + "an \"other voice\". The arrival is the moment the two reach the arrival tone. Each deviation is\n"
            + "the column's figure against the first column's, in percent of the first column's.";
        File.WriteAllText(outPath, CadentialTritoneProbe.Report(columns, heading));
    }

    /// <summary>The tone a voice sounds, named by its place above the cadence's arrival tone.</summary>
    private static string DegreeName(int semitonesAbove) => semitonesAbove switch
    {
        0 => "the arrival tone itself",
        1 or 2 => "the second above the arrival tone (the stepping voice's tone)",
        3 or 4 => "the third above the arrival tone",
        5 => "the fourth above the arrival tone",
        6 => "the tritone above the arrival tone",
        7 => "the fifth above the arrival tone",
        8 or 9 => "the sixth above the arrival tone",
        10 => "the whole tone below the arrival tone",
        _ => "the semitone below the arrival tone (the leading note)",
    };

    private static string ShortDegree(int semitonesAbove) => semitonesAbove switch
    {
        0 => "arrival tone", 1 or 2 => "second", 3 or 4 => "third", 5 => "fourth", 6 => "tritone",
        7 => "fifth", 8 or 9 => "sixth", 10 => "tone below", _ => "leading note",
    };

    private static string RankName(int place, int of) => of == 4
        ? place switch { 0 => "the top voice", 1 => "the second voice", 2 => "the third voice", _ => "the lowest voice" }
        : place == 0 ? "the top voice" : place == of - 1 ? "the lowest voice" : "an inner voice";

    /// <summary>Whether the note of <paramref name="v"/> sounding at <paramref name="t"/> ends a
    /// phrase: a rest of a minim or more follows it, or it is the voice's last note. Null where
    /// the voice is silent at <paramref name="t"/>.</summary>
    private static bool? EndsPhraseAt(VoicePart v, long t)
    {
        int i = CadentialTritoneProbe.IndexAt(v, t);
        if (i < 0) return null;
        while (i + 1 < v.Notes.Count && v.Notes[i + 1].OnTick - v.Notes[i].OffTick < NoteValue.Fusa
               && v.Notes[i + 1].Pitch == v.Notes[i].Pitch) i++;
        return i + 1 >= v.Notes.Count || v.Notes[i + 1].OnTick - v.Notes[i].OffTick >= M;
    }

    /// <summary>Whether <paramref name="v"/> strikes, at <paramref name="t"/>, a note of the
    /// arrival tone's pitch class a semitone or a tone below the note it sounded just before.</summary>
    private static bool StepsDownOnto(VoicePart v, long t, int arrivalPc)
    {
        int before = CadentialTritoneProbe.IndexAt(v, t - 1), at = CadentialTritoneProbe.IndexAt(v, t);
        return before >= 0 && at >= 0 && v.Notes[at].OnTick == t
            && v.Notes[before].Pitch - v.Notes[at].Pitch is 1 or 2
            && Mod12(v.Notes[at].Pitch - arrivalPc) == 0;
    }

    /// <summary>Two voices that both strike a new note at <paramref name="t"/>, each having
    /// sounded another pitch just before (<paramref name="bothMoved"/>): 0 where they move the
    /// same way and stand an octave or a unison apart before and after, 7 where a perfect fifth
    /// apart before and after, -1 otherwise.</summary>
    private static int ParallelPerfectAt(VoicePart a, VoicePart b, long t, out bool bothMoved)
        => ParallelPerfectAt(a, b, t, out bothMoved, contrary: false);

    /// <summary>The same; with <paramref name="contrary"/> the two voices move in opposite
    /// directions onto the same perfect interval class (an octave to an octave or a unison,
    /// a fifth to a twelfth).</summary>
    private static int ParallelPerfectAt(VoicePart a, VoicePart b, long t, out bool bothMoved, bool contrary)
    {
        bothMoved = false;
        int pa = CadentialTritoneProbe.IndexAt(a, t - 1), qa = CadentialTritoneProbe.IndexAt(a, t);
        int pb = CadentialTritoneProbe.IndexAt(b, t - 1), qb = CadentialTritoneProbe.IndexAt(b, t);
        if (pa < 0 || qa < 0 || pb < 0 || qb < 0 || a.Notes[qa].OnTick != t || b.Notes[qb].OnTick != t) return -1;
        int a0 = a.Notes[pa].Pitch, a1 = a.Notes[qa].Pitch, b0 = b.Notes[pb].Pitch, b1 = b.Notes[qb].Pitch;
        if (a1 == a0 || b1 == b0) return -1;
        bothMoved = true;
        if ((Math.Sign(a1 - a0) != Math.Sign(b1 - b0)) != contrary) return -1;
        int before = Mod12(Math.Abs(a0 - b0)), after = Mod12(Math.Abs(a1 - b1));
        return (before == 0 || before == 7) && before == after ? before : -1;
    }

    private static CadentialTritoneProbe.Column Figures(List<Movement> movements)
    {
        static void Count(Dictionary<string, int> d, string k) => CadentialTritoneProbe.Count(d, k);
        Dictionary<string, int> New() => new(StringComparer.Ordinal);
        int sameOctaves = 0, sameFifths = 0, sameEither = 0, allOctaves = 0, allFifths = 0, allNearCadence = 0;
        int contraryOctaves = 0, contraryFifths = 0;
        long movedTogether = 0;
        int pieces = 0, cadences = 0, withStepper = 0, otherVoices = 0, otherBefore = 0, otherAt = 0, otherBoth = 0;
        int inFabric = 0, inFabricOnFinal = 0, onFinal = 0, fullStop = 0;
        int anyHolds = 0, anyQuick = 0, lowestIsOther = 0, lowestBoth = 0, doubledStep = 0;
        var activity = New(); var atArrival = New(); var afterArrival = New(); var twoAfter = New();
        var penDegree = New(); var penDegreeLowest = New(); var penDegreeUpper = New();
        var arrDegree = New(); var joint = New(); var jointLowest = New(); var motionLowest = New(); var motionUpper = New();
        var pairs = New(); var gapBuckets = New(); var place = New(); var soundingOthers = New();
        var chantRole = New(); var holdsWhat = New();
        var gaps = new List<double>();
        int upperBoth = 0;

        foreach (var mov in movements)
        {
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
            if (voices.Count == 0) continue;
            pieces++;
            long endTick = voices.Max(v => v.Notes[^1].OffTick) - 1;
            int lowestLast = voices.Select(v => CadentialTritoneProbe.IndexAt(v, endTick) is int k && k >= 0 ? v.Notes[k].Pitch : int.MaxValue).Min();
            int finalPc = lowestLast == int.MaxValue ? -1 : lowestLast % 12;
            var byRank = voices.OrderBy(v => v.Rank).ThenByDescending(v => v.Notes.Average(n => (double)n.Pitch)).ToList();
            var chant = voices.FirstOrDefault(v => v.Name == "Cantus voice");
            var seen = new HashSet<long>();
            var cadenceTimes = new List<long>();
            long lastT = -1;
            foreach (var e in CadenceAnalyzer.Analyze(mov).OrderBy(x => x.T))
            {
                if (e.Evaded || e.Susp == SuspensionKind.None || e.Cantizans is null || !seen.Add(e.T)) continue;
                long T = e.T;
                if (CadentialTritoneProbe.IndexAt(e.Cantizans, T - 1) < 0) continue;
                cadences++;
                cadenceTimes.Add(T);
                // Two voices going into the arrival the same way, a perfect interval apart
                // before it and at it (the stepping voice's doubled step is one case of it).
                bool inOctaves = false, inFifths = false;
                for (int a = 0; a < voices.Count; a++)
                    for (int b = a + 1; b < voices.Count; b++)
                    {
                        int kind = ParallelPerfectAt(voices[a], voices[b], T, out _);
                        if (kind == 0) inOctaves = true; else if (kind == 7) inFifths = true;
                    }
                if (inOctaves) sameOctaves++;
                if (inFifths) sameFifths++;
                if (inOctaves || inFifths) sameEither++;
                if (lastT >= 0)
                {
                    double gap = (T - lastT) / (double)S;
                    gaps.Add(gap);
                    Count(gapBuckets, gap < 2 ? "1. under 2 semibreves" : gap < 4 ? "2. 2 to under 4" : gap < 8 ? "3. 4 to under 8"
                        : gap < 12 ? "4. 8 to under 12" : gap < 16 ? "5. 12 to under 16" : gap < 24 ? "6. 16 to under 24" : "7. 24 or more");
                }
                lastT = T;
                Count(place, T % S == 0 ? "the arrival falls at the start of a semibreve"
                    : T % S == M ? "the arrival falls at a semibreve's second minim" : "the arrival falls off the minim beat");
                bool final = finalPc >= 0 && Mod12(e.ResolutionPc - finalPc) == 0;
                if (final) onFinal++;
                if (e.FullStop) fullStop++;
                if (chant is not null)
                    Count(chantRole, ReferenceEquals(chant, e.Tenorizans) ? "the chant is the voice that steps down to the arrival tone"
                        : ReferenceEquals(chant, e.Cantizans) ? "the chant is the voice with the leading note"
                        : StepsDownOnto(chant, T, e.ResolutionPc) ? "the chant steps down onto the arrival tone as well as the voice named (the same step in octaves or unisons)"
                        : "the chant is another voice");

                var ten = e.Tenorizans;
                if (ten is not null)
                {
                    withStepper++;
                    Count(pairs, $"leading note in {RankName(byRank.IndexOf(e.Cantizans), byRank.Count)}, stepping down in {RankName(byRank.IndexOf(ten), byRank.Count)}");
                    bool canEnds = EndsPhraseAt(e.Cantizans, T) ?? true, tenEnds = EndsPhraseAt(ten, T) ?? true;
                    Count(twoAfter, canEnds && tenEnds ? "both end a phrase on the arrival's note (a rest of a minim or more follows)"
                        : canEnds ? "the voice with the leading note ends a phrase there, the stepping voice sings on"
                        : tenEnds ? "the stepping voice ends a phrase there, the voice with the leading note sings on"
                        : "both sing on");
                }

                var others = voices.Where(v => !ReferenceEquals(v, e.Cantizans) && !ReferenceEquals(v, ten)).ToList();
                int lowestBefore = voices.Select(v => CadentialTritoneProbe.IndexAt(v, T - 1) is int k && k >= 0 ? v.Notes[k].Pitch : int.MaxValue).Min();
                int holds = 0, quick = 0, singsOn = 0, sounding = 0;
                bool doubled = false;
                foreach (var v in others)
                {
                    otherVoices++;
                    // An other voice that steps down onto the arrival tone at the arrival,
                    // with the stepping voice: the same step in octaves or unisons.
                    if (ten is not null && StepsDownOnto(v, T, e.ResolutionPc)) doubled = true;
                    // Through the semibreve before the arrival.
                    long w0 = T - S;
                    var inWindow = v.Notes.Where(n => n.OffTick > w0 && n.OnTick < T).ToList();
                    string act;
                    if (inWindow.Count == 0) act = "rests through all of it";
                    else if (inWindow.Count == 1 && inWindow[0].OnTick <= w0 && inWindow[0].OffTick >= T)
                    {
                        act = "holds one note through all of it";
                        holds++;
                        Count(holdsWhat, DegreeName(Mod12(inWindow[0].Pitch - e.ResolutionPc)));
                    }
                    else
                    {
                        long covered = inWindow.Sum(n => Math.Min(n.OffTick, T) - Math.Max(n.OnTick, w0));
                        if (inWindow.Any(n => n.Dur <= C)) { act = "sings crotchets or quicker notes in it"; quick++; }
                        else if (covered < S - NoteValue.Fusa) act = "rests for part of it, with no note shorter than a minim";
                        else act = "sings two or more notes in it, none shorter than a minim, with no rest";
                    }
                    Count(activity, act);

                    int ip = CadentialTritoneProbe.IndexAt(v, T - 1), ia = CadentialTritoneProbe.IndexAt(v, T);
                    if (ip >= 0) sounding++;
                    Count(atArrival, ia < 0 ? (ip >= 0 ? "stops sounding at the arrival" : "is silent before the arrival and at it")
                        : v.Notes[ia].OnTick < T ? "holds its note over the arrival"
                        : ip >= 0 ? "strikes a new note at the arrival" : "enters at the arrival after a rest");
                    if (ia >= 0)
                    {
                        otherAt++;
                        bool ends = EndsPhraseAt(v, T) ?? true;
                        Count(afterArrival, ends ? "its note at the arrival ends a phrase (a rest of a minim or more follows)"
                            : "it sings on after its note at the arrival");
                        if (!ends) singsOn++;
                        Count(arrDegree, DegreeName(Mod12(v.Notes[ia].Pitch - e.ResolutionPc)));
                    }
                    if (ip >= 0)
                    {
                        otherBefore++;
                        int pitch = v.Notes[ip].Pitch;
                        bool lowest = pitch <= lowestBefore;
                        string deg = DegreeName(Mod12(pitch - e.ResolutionPc));
                        Count(penDegree, deg);
                        if (lowest) { lowestIsOther++; Count(penDegreeLowest, deg); } else Count(penDegreeUpper, deg);
                        if (ia >= 0)
                        {
                            otherBoth++;
                            string to = ShortDegree(Mod12(pitch - e.ResolutionPc)) + " to " + ShortDegree(Mod12(v.Notes[ia].Pitch - e.ResolutionPc));
                            Count(joint, to);
                            string how = v.Notes[ia].OnTick < T ? "sounds on" : CadentialTritoneProbe.Into(v, ip, T);
                            if (lowest) { lowestBoth++; Count(jointLowest, to); Count(motionLowest, how); }
                            else { upperBoth++; Count(motionUpper, how); }
                        }
                    }
                }
                Count(soundingOthers, sounding switch { 0 => "no other voice sounds just before the arrival", 1 => "one other voice sounds", 2 => "two other voices sound", _ => "three or more other voices sound" });
                if (holds > 0) anyHolds++;
                if (quick > 0) anyQuick++;
                if (doubled) doubledStep++;
                if (singsOn > 0) { inFabric++; if (final) inFabricOnFinal++; }
            }
            // The same motion anywhere in the piece, and how much of it lies at a suspension
            // cadence's arrival or in the semibreve before it.
            for (int a = 0; a < voices.Count; a++)
                for (int b = a + 1; b < voices.Count; b++)
                    foreach (var n in voices[a].Notes)
                    {
                        int kind = ParallelPerfectAt(voices[a], voices[b], n.OnTick, out bool moved);
                        if (moved) movedTogether++;
                        int opposite = ParallelPerfectAt(voices[a], voices[b], n.OnTick, out _, contrary: true);
                        if (opposite == 0) contraryOctaves++; else if (opposite == 7) contraryFifths++;
                        if (kind < 0) continue;
                        if (kind == 0) allOctaves++; else allFifths++;
                        if (cadenceTimes.Any(T => n.OnTick > T - S && n.OnTick <= T)) allNearCadence++;
                    }
        }

        var c = new CadentialTritoneProbe.Column();
        double Per(int n) => pieces == 0 ? double.NaN : (double)n / pieces;
        const string s1 = "The suspension cadences";
        c.Set(s1, "Movements (the program: pieces)", pieces, "");
        c.Set(s1, "Suspension cadences read", cadences, "");
        c.Set(s1, "Suspension cadences a movement (the program: a piece)", Per(cadences), "");
        c.Set(s1, "... on the final", Per(onFinal), "");
        c.Set(s1, "... on another degree", Per(cadences - onFinal), "");
        c.Set(s1, "Cadences after which all voices fall silent within two semibreves (share)", CadentialTritoneProbe.Share(fullStop, cadences), "%");
        const string sx = "Cadences where another voice steps down onto the arrival tone together with the stepping voice (the same step in octaves or unisons)";
        c.Set(sx, "Share of the cadences with a stepping voice", CadentialTritoneProbe.Share(doubledStep, withStepper), "%");
        c.Set(sx, "Such cadences a movement (the program: a piece)", Per(doubledStep), "");
        const string sy = "Two voices move together the same way, an octave, a unison or a perfect fifth apart before and after";
        c.Set(sy, "Into a suspension cadence's arrival, in octaves or at the unison (share of the cadences)", CadentialTritoneProbe.Share(sameOctaves, cadences), "%");
        c.Set(sy, "Into a suspension cadence's arrival, in fifths (share of the cadences)", CadentialTritoneProbe.Share(sameFifths, cadences), "%");
        c.Set(sy, "Into a suspension cadence's arrival, either (share of the cadences)", CadentialTritoneProbe.Share(sameEither, cadences), "%");
        c.Set(sy, "Such cadences a movement (the program: a piece)", Per(sameEither), "");
        c.Set(sy, "Anywhere in the piece, in octaves or at the unison, a movement (the program: a piece)", Per(allOctaves), "");
        c.Set(sy, "Anywhere in the piece, in fifths, a movement (the program: a piece)", Per(allFifths), "");
        c.Set(sy, "Anywhere in the piece, either, in 1,000 moments where two voices both move", movedTogether == 0 ? double.NaN : 1000.0 * (allOctaves + allFifths) / movedTogether, "");
        c.Set(sy, "Of these, at a suspension cadence's arrival or in the semibreve before it (share)", CadentialTritoneProbe.Share(allNearCadence, allOctaves + allFifths), "%");
        c.Set(sy, "In OPPOSITE directions, an octave or a unison apart before and after, a movement (the program: a piece)", Per(contraryOctaves), "");
        c.Set(sy, "In OPPOSITE directions, a fifth or a twelfth apart before and after, a movement (the program: a piece)", Per(contraryFifths), "");
        c.Set(sy, "In OPPOSITE directions, either, in 1,000 moments where two voices both move", movedTogether == 0 ? double.NaN : 1000.0 * (contraryOctaves + contraryFifths) / movedTogether, "");
        const string s2 = "Cadences where another voice sings on through the arrival (no rest of a minim after its note there)";
        c.Set(s2, "Share of the suspension cadences", CadentialTritoneProbe.Share(inFabric, cadences), "%");
        c.Set(s2, "Such cadences a movement (the program: a piece)", Per(inFabric), "");
        c.Set(s2, "... on the final", Per(inFabricOnFinal), "");
        c.Set(s2, "... on another degree", Per(inFabric - inFabricOnFinal), "");
        c.Set(s2, "Cadences where every other voice ends a phrase or is silent, a movement", Per(cadences - inFabric), "");
        c.Shares("How many other voices sound just before the arrival (share of the cadences)", soundingOthers, cadences);
        c.Shares("The two cadencing voices after the arrival (share of the cadences with a stepping voice)", twoAfter, withStepper);
        c.Shares("An other voice through the semibreve before the arrival (share of the other voices)", activity, otherVoices);
        const string s5 = "The semibreve before the arrival, by cadence (share of the cadences)";
        c.Set(s5, "At least one other voice holds one note through all of it", CadentialTritoneProbe.Share(anyHolds, cadences), "%");
        c.Set(s5, "At least one other voice sings crotchets or quicker notes in it", CadentialTritoneProbe.Share(anyQuick, cadences), "%");
        c.Shares("The note an other voice holds through that whole semibreve (share of the voices that hold one)", holdsWhat, holdsWhat.Values.Sum());
        c.Shares("An other voice at the arrival (share of the other voices)", atArrival, otherVoices);
        c.Shares("An other voice after its note at the arrival (share of the other voices sounding at the arrival)", afterArrival, otherAt);
        c.Shares("The tone an other voice sounds just before the arrival (share of the other voices sounding there)", penDegree, otherBefore);
        c.Shares("... where it is the lowest note sounding (share of those)", penDegreeLowest, lowestIsOther);
        c.Shares("... where a note lies below it (share of those)", penDegreeUpper, otherBefore - lowestIsOther);
        c.Shares("The tone an other voice sounds at the arrival (share of the other voices sounding there)", arrDegree, otherAt);
        c.Shares("An other voice from just before the arrival to the arrival (share of the other voices sounding at both)", joint, otherBoth);
        c.Shares("... where it is the lowest note just before the arrival (share of those)", jointLowest, lowestBoth);
        c.Shares("How an other voice that is lowest goes into the arrival (share of those sounding at both)", motionLowest, lowestBoth);
        c.Shares("How an other voice with a note below it goes into the arrival (share of those sounding at both)", motionUpper, upperBoth);
        c.Shares("Which voices make the cadence (share of the cadences with a stepping voice)", pairs, withStepper);
        const string s9 = "The gap from one suspension cadence's arrival to the next, in semibreves";
        gaps.Sort();
        double Quantile(double q) => gaps.Count == 0 ? double.NaN : gaps[(int)Math.Min(gaps.Count - 1, Math.Floor(q * gaps.Count))];
        c.Set(s9, "Lower quartile", Quantile(0.25), "");
        c.Set(s9, "Median", Quantile(0.5), "");
        c.Set(s9, "Upper quartile", Quantile(0.75), "");
        foreach (var kv in gapBuckets.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            c.Set(s9, kv.Key[3..] + " (share of the gaps)", CadentialTritoneProbe.Share(kv.Value, gaps.Count), "%");
        c.Shares("Where in the semibreve the arrival falls (share of the cadences)", place, cadences);
        if (chantRole.Count > 0) c.Shares("The program's chant at its suspension cadences (share of the cadences)", chantRole, cadences);
        return c;
    }

    /// <summary>
    /// The suspension cadences of each piece of a set, one line a cadence, for an audition
    /// guide: the bar of the arrival (a bar is one semibreve), the arrival tone, which voice
    /// has the leading note, which steps down, and what the chant does. CADENCE_LIST_OUT = the
    /// list (the probe runs only when it is set); CADENCE_LIST_SET = one set's file.
    /// </summary>
    [Fact]
    public void ListCadences()
    {
        string outPath = Environment.GetEnvironmentVariable("CADENCE_LIST_OUT") ?? "";
        if (outPath.Length == 0) return;
        string set = Environment.GetEnvironmentVariable("CADENCE_LIST_SET") ?? "";
        string[] names = { "C", "C sharp", "D", "E flat", "E", "F", "F sharp", "G", "G sharp", "A", "B flat", "B" };
        var sb = new StringBuilder();
        foreach (var mov in TextureAndTriadMeasureProbe.ReadSet(set))
        {
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
            var chant = voices.FirstOrDefault(v => v.Name == "Cantus voice");
            var seen = new HashSet<long>();
            var lines = new List<string>();
            int between = 0;
            foreach (var e in CadenceAnalyzer.Analyze(mov).OrderBy(x => x.T))
            {
                if (e.Evaded || e.Susp == SuspensionKind.None || e.Cantizans is null || !seen.Add(e.T)) continue;
                bool chantSteps = ReferenceEquals(chant, e.Tenorizans), chantLeads = ReferenceEquals(chant, e.Cantizans);
                // The analyzer names one stepping voice; where the chant steps down onto the
                // arrival tone as well, the cadence is the older kind with that step doubled.
                bool chantStepsToo = !chantSteps && chant is not null && StepsDownOnto(chant, e.T, e.ResolutionPc);
                string chantDoes = chantSteps ? "the chant steps down"
                    : chantStepsToo ? "THE CHANT STEPS DOWN AS WELL (the same step in octaves: the older kind of cadence)"
                    : chantLeads ? "the chant has the leading note"
                    : chant is not null && CadentialTritoneProbe.IndexAt(chant, e.T - 1) is int k && k >= 0
                        ? "the chant holds " + ShortDegree(Mod12(chant.Notes[k].Pitch - e.ResolutionPc)) + " (" + names[Mod12(chant.Notes[k].Pitch)] + ")"
                        : "the chant is silent";
                if (!chantSteps && !chantLeads && !chantStepsToo) between++;
                lines.Add($"  bar {e.T / S + 1}: arrival on {names[e.ResolutionPc]}; leading note in {e.Cantizans.Name}; "
                    + (e.Tenorizans is null ? "no voice steps down (the lowest voice leaps from the fifth)" : $"stepping down in {e.Tenorizans.Name}")
                    + $"; {chantDoes}");
            }
            sb.AppendLine($"{mov.Name}: {lines.Count} suspension cadence(s), {between} with the chant as an other voice");
            foreach (string line in lines) sb.AppendLine(line);
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    // ── The places in the program's chants ──────────────────────────────────────────

    private static readonly int[] White = { 0, 2, 4, 5, 7, 9, 11 };

    /// <summary>The degree number (1 = the arrival tone ... 7) of a pitch class above the
    /// arrival tone's; 0 for the tritone.</summary>
    private static int DegreeNumber(int semitonesAbove) => semitonesAbove switch
    {
        0 => 1, 1 or 2 => 2, 3 or 4 => 3, 5 => 4, 7 => 5, 8 or 9 => 6, 10 or 11 => 7, _ => 0,
    };

    private static bool Consonant(int a, int b) => (Math.Abs(a - b) % 12) is 0 or 3 or 4 or 7 or 8 or 9;

    private sealed class PlaceTally
    {
        public int Pieces, Phrases, Notes;
        public double Semibreves;
        public readonly Dictionary<string, double> Sum = new(StringComparer.Ordinal);
        public void Add(string key, double n = 1) => Sum[key] = Sum.GetValueOrDefault(key) + n;
    }

    [Fact]
    public void ChantPlaces()
    {
        string outPath = Environment.GetEnvironmentVariable("CADENCE_PLACES_OUT") ?? "";
        if (outPath.Length == 0) return;
        string sets = Environment.GetEnvironmentVariable("CADENCE_PLACES_SETS") ?? "";
        string pairsText = Environment.GetEnvironmentVariable("CADENCE_PLACES_PAIRS") ?? "5>1;5>5;5>3;2>3;4>3;4>5";
        var pairs = pairsText.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.Split('>')).Select(p => (Before: int.Parse(p[0], CultureInfo.InvariantCulture), At: int.Parse(p[1], CultureInfo.InvariantCulture)))
            .ToHashSet();

        var keys = new List<string>();
        var byMode = new List<(string Mode, PlaceTally Tally)>();
        var all = new PlaceTally();
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            string mode = part[..eq].Trim();
            string name = mode.StartsWith("Hypo", StringComparison.OrdinalIgnoreCase) ? mode[4..] : mode;
            int finalPc = name.ToLowerInvariant() switch { "dorian" => 2, "phrygian" => 4, "lydian" => 5, "mixolydian" => 7, _ => throw new InvalidOperationException(mode) };
            var tally = new PlaceTally();
            foreach (var mov in TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim()))
            {
                var chant = mov.Voices.FirstOrDefault(v => v.Name == "Cantus voice");
                if (chant is null || chant.Notes.Count < 4) continue;
                foreach (var t in new[] { tally, all }) MeasureChant(chant.Notes, finalPc, pairs, t, keys);
            }
            byMode.Add((mode, tally));
        }
        byMode.Add(("all", all));

        var sb = new StringBuilder();
        sb.AppendLine("# Places for a suspension cadence inside the phrases of the program's chants");
        sb.AppendLine();
        sb.AppendLine("Written by `CadenceOtherVoicesProbe.ChantPlaces`. Every figure is a count A PIECE. A place is three");
        sb.AppendLine("chant notes in a row inside one phrase (the note before, the note held, the note at the arrival),");
        sb.AppendLine("the arrival not on the phrase's last note. Admitted tones of the chant, as degrees above the");
        sb.AppendLine($"arrival tone, just before the arrival and at it: {pairsText} (form 2).");
        sb.AppendLine();
        sb.Append("| Figure |");
        foreach (var (mode, _) in byMode) sb.Append(' ').Append(mode).Append(" |");
        sb.AppendLine();
        sb.Append("|---|");
        foreach (var _ in byMode) sb.Append("---|");
        sb.AppendLine();
        void Row(string label, Func<PlaceTally, double> f, string format = "0.00")
        {
            sb.Append("| ").Append(label).Append(" |");
            foreach (var (_, t) in byMode) sb.Append(' ').Append(t.Pieces == 0 ? "n/a" : f(t).ToString(format, CultureInfo.InvariantCulture)).Append(" |");
            sb.AppendLine();
        }
        Row("Pieces", t => t.Pieces, "0");
        Row("Semibreves a piece", t => t.Semibreves / t.Pieces, "0.0");
        Row("Phrases a piece", t => (double)t.Phrases / t.Pieces, "0.0");
        Row("Chant notes a piece", t => (double)t.Notes / t.Pieces, "0.0");
        foreach (string key in keys) Row(key, t => t.Sum.GetValueOrDefault(key) / t.Pieces);
        File.WriteAllText(outPath, sb.ToString());
    }

    private static void MeasureChant(List<CorpusNote> notes, int finalPc, HashSet<(int Before, int At)> pairs, PlaceTally tally, List<string> keys)
    {
        void Add(string key, double n = 1)
        {
            if (!keys.Contains(key)) keys.Add(key);
            tally.Add(key, n);
        }
        tally.Pieces++;
        tally.Notes += notes.Count;
        tally.Semibreves += (notes[^1].OffTick - notes[0].OnTick) / (double)S;

        // Phrases: a rest of a minim or more ends one (CounterpointAgentApplication.PhraseBreath).
        var phraseOf = new int[notes.Count];
        int phrase = 0;
        for (int i = 1; i < notes.Count; i++)
        {
            if (notes[i].OnTick - notes[i - 1].OffTick >= M) phrase++;
            phraseOf[i] = phrase;
        }
        tally.Phrases += phrase + 1;
        var lastOfPhrase = new int[phrase + 1];
        for (int i = 0; i < notes.Count; i++) lastOfPhrase[phraseOf[i]] = i;
        var firstOfPhrase = new int[phrase + 1];
        for (int i = notes.Count - 1; i >= 0; i--) firstOfPhrase[phraseOf[i]] = i;

        int Up(int pc) => White[(Array.IndexOf(White, pc) + 1) % 7];

        // The closes at the phrase ends, as arrival times already taken.
        var closes = lastOfPhrase.Select(i => notes[i].OnTick).ToList();
        var form1 = new List<long>(); var form2 = new List<long>(); var either = new List<long>();
        var form1Timed = new List<long>(); var form2Timed = new List<long>(); var eitherTimed = new List<long>();

        for (int i = 1; i + 1 < notes.Count; i++)
        {
            var w = notes[i - 1]; var x = notes[i]; var y = notes[i + 1];
            if (phraseOf[i - 1] != phraseOf[i] || phraseOf[i + 1] != phraseOf[i]) continue;
            if (i + 1 == lastOfPhrase[phraseOf[i]]) continue;            // the phrase's own close
            if (w.OffTick != x.OnTick || x.OffTick != y.OnTick) continue;
            // Timing: as it stands (the ninth amendment's rule: the held note begins a semibreve,
            // the note before is one or more whole minims), or with the note before lengthened to
            // a minim or a semibreve so that the held note begins a semibreve (the tenth's rule).
            bool asItStands = x.OnTick % S == 0 && w.Dur >= M && w.Dur % M == 0;
            long shift = (S - x.OnTick % S) % S;
            bool tenthRule = asItStands || (shift > 0 && (w.Dur + shift == M || w.Dur + shift == S));

            bool f1 = false, f2 = false;
            string f1Degree = "", f2Degree = "";
            foreach (int d in White)
            {
                int u = Up(d);
                // The suspended tone (the arrival tone, held by the voice with the leading note)
                // is prepared against the chant's note before: consonant with it.
                if (!Consonant(d, w.Pitch)) continue;
                int before = DegreeNumber(Mod12(x.Pitch - d)), at = DegreeNumber(Mod12(y.Pitch - d));
                string degree = DegreeNumber(Mod12(d - finalPc)) switch
                {
                    1 => "on the final", 5 => "on the fifth", 4 => "on the fourth", 3 => "on the third",
                    2 => "on the second", 6 => "on the sixth", 7 => "on the seventh", _ => "on the tritone",
                };
                // Form 1: the chant itself steps down onto the arrival tone.
                if (Mod12(x.Pitch) == u && Mod12(y.Pitch) == d && x.Pitch - y.Pitch is 1 or 2)
                {
                    if (!f1) f1Degree = degree;
                    f1 = true;
                }
                // Form 2: the chant holds another tone of the cadence; two written voices make it.
                else if (pairs.Contains((before, at)))
                {
                    if (!f2 || degree == "on the final") f2Degree = degree;
                    f2 = true;
                }
            }
            if (f1) { Add("Form 1 (the chant steps down onto the arrival tone): places where the pitches allow it"); form1.Add(y.OnTick); }
            if (f1 && tenthRule) { Add("Form 1: ... and the timing fits, the note before lengthened at most as the tenth amendment does"); form1Timed.Add(y.OnTick); }
            if (f1 && asItStands) Add("Form 1: ... and the timing fits as the chant stands");
            if (f1 && tenthRule) Add("Form 1, timing fits, " + f1Degree);
            if (f2) { Add("Form 2 (the chant holds another tone; two written voices make the cadence): places where the pitches allow it"); form2.Add(y.OnTick); }
            if (f2 && tenthRule) { Add("Form 2: ... and the timing fits, the note before lengthened at most as the tenth amendment does"); form2Timed.Add(y.OnTick); }
            if (f2 && asItStands) Add("Form 2: ... and the timing fits as the chant stands");
            if (f2 && tenthRule) Add("Form 2, timing fits, " + f2Degree);
            if (f1 || f2) either.Add(y.OnTick);
            if ((f1 || f2) && tenthRule) eitherTimed.Add(y.OnTick);
        }

        // The phrases' own closes inside the piece (the chant's last three notes of each phrase
        // but the piece's last): which form each admits. Form 1 there is what the program builds
        // now (with the eleventh amendment's two experiments on: any degree, the semitone too).
        for (int p = 0; p < phrase; p++)
        {
            int last = lastOfPhrase[p];
            Add("Phrase ends inside the piece");
            if (last - firstOfPhrase[p] < 2) { Add("Phrase ends: fewer than three notes in the phrase"); continue; }
            var w = notes[last - 2]; var x = notes[last - 1]; var y = notes[last];
            bool abut = w.OffTick == x.OnTick && x.OffTick == y.OnTick;
            bool asItStands = abut && x.OnTick % S == 0 && w.Dur >= M && w.Dur % M == 0;
            long shift = (S - x.OnTick % S) % S;
            bool tenthRule = asItStands || (abut && shift > 0 && (w.Dur + shift == M || w.Dur + shift == S));
            bool f1 = false, f1Final = false, f2 = false;
            var degrees = new List<string>();
            foreach (int d in White)
            {
                if (!Consonant(d, w.Pitch)) continue;
                int before = DegreeNumber(Mod12(x.Pitch - d)), at = DegreeNumber(Mod12(y.Pitch - d));
                if (Mod12(x.Pitch) == Up(d) && Mod12(y.Pitch) == d && x.Pitch - y.Pitch is 1 or 2)
                {
                    f1 = true;
                    f1Final = d == finalPc;
                }
                else if (pairs.Contains((before, at)))
                {
                    f2 = true;
                    degrees.Add(DegreeNumber(Mod12(d - finalPc)) switch
                    {
                        1 => "on the final", 5 => "on the fifth", 4 => "on the fourth", 3 => "on the third",
                        2 => "on the second", 6 => "on the sixth", 7 => "on the seventh", _ => "on the tritone",
                    });
                }
            }
            if (f1) Add("Phrase ends: form 1 fits by pitch (the chant steps down onto its last note; built now)");
            if (f1 && f1Final) Add("Phrase ends: form 1 fits by pitch, on the final");
            if (f1 && tenthRule) Add("Phrase ends: form 1 fits by pitch and timing (the tenth amendment's lengthening at most)");
            if (f2) Add("Phrase ends: form 2 fits by pitch (the chant holds another tone; two written voices make the cadence)");
            if (f2 && !f1) Add("Phrase ends: form 1 does not fit, form 2 fits by pitch");
            if (f2 && !f1 && tenthRule) Add("Phrase ends: form 1 does not fit, form 2 fits by pitch and timing (the tenth amendment's lengthening at most)");
            if (f2 && !f1 && asItStands) Add("Phrase ends: form 1 does not fit, form 2 fits by pitch and timing as the chant stands");
            if (!f1 && !f2) Add("Phrase ends: neither form fits by pitch");
            if (f2 && !f1 && tenthRule)
                foreach (string degree in degrees.Distinct())
                    Add("Phrase ends where only form 2 fits (pitch and timing): an arrival " + degree + " is possible");
        }

        // Taken greedily in time order, each at least so many semibreves from the phrases' own
        // closes and from the place taken before it.
        int Greedy(List<long> places, int semibreves, bool fromCloses = true)
        {
            var taken = fromCloses ? new List<long>(closes) : new List<long>();
            int n = 0;
            foreach (long t in places.OrderBy(t => t))
                if (taken.All(c => Math.Abs(c - t) >= semibreves * S)) { taken.Add(t); n++; }
            return n;
        }
        foreach (int gap in new[] { 3, 4, 6 })
        {
            Add($"Form 1, pitches only, taken at least {gap} semibreves apart and from the phrase ends", Greedy(form1, gap));
            Add($"Form 1, timing fits, taken at least {gap} semibreves apart and from the phrase ends", Greedy(form1Timed, gap));
            Add($"Form 2, pitches only, taken at least {gap} semibreves apart and from the phrase ends", Greedy(form2, gap));
            Add($"Form 2, timing fits, taken at least {gap} semibreves apart and from the phrase ends", Greedy(form2Timed, gap));
            Add($"Either form, pitches only, taken at least {gap} semibreves apart and from the phrase ends", Greedy(either, gap));
            Add($"Either form, timing fits, taken at least {gap} semibreves apart and from the phrase ends", Greedy(eitherTimed, gap));
        }

        foreach (int gap in new[] { 4, 6, 8 })
        {
            Add($"Form 1 inside the phrases, timing fits, taken at least {gap} semibreves from each other (phrase ends not counted)", Greedy(form1Timed, gap, fromCloses: false));
            Add($"Either form inside the phrases, timing fits, taken at least {gap} semibreves from each other (phrase ends not counted)", Greedy(eitherTimed, gap, fromCloses: false));
        }

        // Form 3: the chant left as it stands; two written voices hold their notes across its
        // crotchets. At each start of a semibreve inside a phrase: the chant's notes in the minim
        // of the preparation consonant with the arrival tone, its notes in the semibreve before the
        // arrival consonant with the stepping voice's tone, those in that semibreve's second minim
        // consonant with the leading note too, and its note at the arrival consonant with the
        // arrival tone. Strict: every chant note; loose: a crotchet off the minim beat reached and
        // left by step may be dissonant.
        var strict = new List<long>(); var loose = new List<long>();
        long first = notes[0].OnTick - notes[0].OnTick % S;
        for (long T = first + 2 * S; T < notes[^1].OnTick; T += S)
        {
            int ia = notes.FindIndex(n => n.OnTick <= T && T < n.OffTick);
            if (ia < 0) continue;
            int p = phraseOf[ia];
            if (notes[firstOfPhrase[p]].OnTick > T - 3 * M) continue;      // the whole figure inside the phrase
            if (T >= notes[lastOfPhrase[p]].OnTick) continue;              // not the phrase's own close
            bool okStrict = false, okLoose = false;
            foreach (int d in White)
            {
                int u = Up(d);
                int l = Mod12(u - d) == 2 ? Mod12(d - 1) : Mod12(d - 2);
                bool s = true, lo = true;
                void Test(long from, long to, int tone)
                {
                    for (int k = firstOfPhrase[p]; k <= lastOfPhrase[p]; k++)
                    {
                        var n = notes[k];
                        if (n.OffTick <= from || n.OnTick >= to) continue;
                        if (Consonant(tone, n.Pitch)) continue;
                        s = false;
                        bool passing = n.Dur <= C && n.OnTick % M != 0 && k > firstOfPhrase[p] && k < lastOfPhrase[p]
                            && Math.Abs(n.Pitch - notes[k - 1].Pitch) is 1 or 2 && Math.Abs(notes[k + 1].Pitch - n.Pitch) is 1 or 2;
                        if (!passing) lo = false;
                    }
                }
                Test(T - 3 * M, T - S, d);
                Test(T - S, T, u);
                Test(T - M, T, l);
                Test(T, T + 1, d);
                okStrict |= s;
                okLoose |= lo;
            }
            if (okStrict) strict.Add(T);
            if (okLoose) loose.Add(T);
        }
        Add("Form 3 (the chant as it stands, written notes held across it): semibreve starts where every chant note is consonant", strict.Count);
        Add("Form 3: ... or the dissonant ones are passing crotchets off the minim beat", loose.Count);
        foreach (int gap in new[] { 3, 4, 6 })
        {
            Add($"Form 3, every note consonant, taken at least {gap} semibreves apart and from the phrase ends", Greedy(strict, gap));
            Add($"Form 3, passing crotchets allowed, taken at least {gap} semibreves apart and from the phrase ends", Greedy(loose, gap));
        }
    }
}
