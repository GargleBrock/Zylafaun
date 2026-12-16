using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Designs;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// The voice-extrema probe (his order 2026-10-27, "always measure first": before
// choosing where a voice's design gets its high note — the corpus's
// distributions, or a trial line written alone and kept only for its extrema,
// WRITING_THE_VOICES_TOGETHER_PLAN.md §7.2 (a) against (b) — measure what the
// engine's lone voice actually does with its extrema).
//
// THE MEASUREMENT: the Late Renaissance polyphony preset deployed headlessly over a
// run of seeds with ONE free voice (EXTREMA_PROBE_VOICES "1+0" = the soprano
// alone above the cantus, the default; "0+1" = the bass alone below it; any
// other texture is measured by voice position the same way), and every solved
// free voice cut into phrases and measured by the corpus analyzer's rule,
// ported line for line from Tools/PalestrinaCorpus/PalestrinaAnalysis/
// Analyses.cs (ExtremaAnalyzer) and Program.cs §4:
//   - a phrase is a run of notes with no rest of a quarter or longer inside it
//     (CorpusModel.BuildPhrases, Positional.PhraseGap = a semiminim) — NOT the
//     engine's form phrases, which are seams, not rests;
//   - per phrase of >= 4 notes: the maximum's pitch, how many notes touch it,
//     its first touch's position as a share of ELAPSED TIME (first onset to
//     last onset; 0.5 if they coincide), the interval into it and out of it
//     (step <= 2 semitones, third 3–4, leap >= 5, or a phrase edge); the same
//     for the minimum;
//   - per voice per piece ("movement level"): the ceiling's pitch and touches,
//     its first touch's share of the voice's onset span, how many phrases of
//     any length touch it; the floor likewise; the written span and the band
//     holding the middle 80% of sounding time (§3.5's tessitura);
//   - successive phrase maxima (phrases >= 4 notes): next higher / same /
//     lower, the median move, and the highest phrase's position in the
//     voice's phrase sequence (index / (count − 1)).
// The corpus rows quoted beside each figure are PALESTRINA_ANALYSIS.md §4
// (Tools/PalestrinaCorpus/Results), 1,319 movements, and the heuristics §3.5.
//
// Run BY HAND with:
//   dotnet test --filter "FullyQualifiedName~VoiceExtremaProbe"
// with EXTREMA_PROBE_OUT set to the report file path (EXTREMA_PROBE_SEEDS the
// seed count, default 20; _THREADS pieces composed at once, default one per
// core; _SECONDS the allotment per piece, default 60; _VOICES "above+below";
// _DUMP a seed whose voices are written to <report>.seed<N>.txt). The fact
// self-skips without EXTREMA_PROBE_OUT so the ordinary suite never pays for
// these deploys.
//
// THE DESIGN SWITCHES (2026-10-27, his "yes" to measuring the peak goal on the
// lone voice): EXTREMA_PROBE_DESIGN = the strength of the probe-planned goals
// (C94; absent or 0 = none, the baseline); EXTREMA_PROBE_DRAW = "uniform" for
// the first build's draw of the peak's place (absent = the corpus's decile
// row); EXTREMA_PROBE_LATEPEAK = any value prices a later, higher peak after
// the window (the baseline correction under measurement).
//
// THE WINDOW SWITCH (2026-10-29, the work list's first correction):
// EXTREMA_PROBE_WINDOW = "median" or "envelope" gives the TOP voice its window
// from the corpus's register, the chant standing as the tenor
// (MultiVoiceComposer.CorpusTopVoiceWindow; PALESTRINA_ANALYSIS.md §21a);
// absent = the standing window. Every position's compass is reported against
// the chant's beside §21a's rows. (Correction, same day: at adherence 0 the
// piece's Cantus line is the engine's composed Cantus voice, not the chant;
// the commissioned chant is caught at the commissioner and printed apart.)
//
// THE PART WINDOWS (2026-10-29, RULINGS C62 third amendment):
// EXTREMA_PROBE_PARTS = "median", "envelope", "drawn" (C62 fourth amendment:
// per piece, the tenor drawn against the final, the others against it; "drawn-apart"
// draws each lowest and highest note on its own, "drawn-span" the lowest note then
// the span from ambitus.csv) gives EVERY voice its part's
// compass against the mode's final (PALESTRINA_ANALYSIS.md §21d), the
// composed Cantus voice the tenor (MultiVoiceComposer.PartWindows);
// "standing" gives the windows stacked on the chant, as before 2026-10-30;
// unset keeps production's (drawn, since the C62 fifth amendment).
// Each position's compass is also reported against the final.
// ─────────────────────────────────────────────────────────────────────────────
public class VoiceExtremaProbe
{
    // The last six fields are the cadence diagnosis (2026-10-27): whether the
    // phrase's first and last notes were SOLE-CANDIDATE decisions in the search
    // (a pinned subject or cadence tone, read from the trace the way the chain
    // probe reads it), whether the peak is that first or last note, and how far
    // the peak sits above the phrase's final note.
    private sealed record PhraseRow(long Seed, string Position, int PhraseIndex, int NoteCount,
        int MaxPitch, int MaxTouches, double MaxPosFirst, string MaxApproach, string MaxDeparture,
        int MinPitch, int MinTouches, double MinPosFirst, string MinApproach, string MinDeparture,
        bool FirstPinned, bool LastPinned, bool PeakIsFirst, bool PeakIsLast, bool PeakPinned, int PeakAboveFinal,
        // The plan beside the result (designs on): the engine phrase this
        // rest-cut phrase starts in, whether it is the first rest-cut phrase
        // there, the planned peak and its place, the slot's window top, and
        // whether the pin-floor hit the window top (the peak cannot clear the pin).
        int EnginePhrase = -1, bool FirstInEnginePhrase = true, bool HasPlan = false,
        int PlannedPeak = 0, double PlannedFraction = 0, int WindowHigh = 0, bool Capped = false,
        int FinalPitch = 0,
        // 2026-11-05, the departure diagnosis: the note after the peak's last touch
        // a sole-candidate decision (pinned), the last touch itself pinned, and the
        // written values of the peak's last touch and of the note after it.
        bool NextAfterPeakPinned = false, bool LastTouchPinned = false,
        string PeakValue = "", string NextValue = "",
        // 2026-11-05: the phrase's melodic intervals by class (the corpus's
        // overall shares: the top voice steps 84.8%, obj\corpus-peak-vs-final).
        int Steps = 0, int Thirds = 0, int Leaps = 0);

    private sealed record MovementRow(long Seed, string Position,
        int MaxPitch, int MaxTouches, double MaxPos, int PhrasesTouchingMax,
        int MinPitch, int MinTouches, double MinPos, int PhrasesTouchingMin,
        int PhraseCount, int EnginePhraseCount, int NoteCount, int Span, int Tessitura,
        int CfLow = 0, int CfHigh = 0, int P10 = 0, int P90 = 0, int CfP10 = 0, int CfP90 = 0,
        int Final = 0, string Mode = "");

    // §21a's rows (the voice's compass against the tenor's; the chant stands as
    // the tenor here): low − tenor low and high − tenor high, the median and the
    // decile values. The internal row is "internal above the tenor".
    private static readonly Dictionary<string, (string Low, string High, string P10, string P90)> CorpusCompass = new()
    {
        ["outer-top"] = ("12 [7 9 10 11 12 12 12 12 14]", "10 [7 8 10 10 10 10 10 12 12]",
                         "12 [8 10 10 12 12 12 12 14 14]", "10 [7 9 9 10 10 11 12 12 12]"),
        ["internal"] = ("3 [0 0 2 2 3 5 5 7 9]", "3 [0 0 2 3 3 4 5 5 8]",
                        "5 [0 2 3 5 5 6 7 7 10]", "4 [0 2 2 3 4 5 5 6 8]"),
        ["outer-bottom"] = ("-7 [-9 -7 -7 -7 -7 -7 -6 -5 -5]", "-7 [-9 -7 -7 -7 -7 -6 -5 -5 -4]",
                            "-7 [-11 -9 -9 -7 -7 -7 -7 -7 -5]", "-7 [-8 -7 -7 -7 -7 -5 -5 -5 -4]"),
    };

    // The corpus's rows, in the order the probe prints: touches (once / twice /
    // 3+), position deciles, approach and departure (step / third / leap>=4th /
    // phrase edge).
    private sealed record CorpusRow(
        string MaxTouched, string MinTouched, string MaxPos, string MinPos,
        string MaxApproach, string MaxDeparture, string MinApproach, string MinDeparture,
        string Span, string Tessitura,
        // 2026-11-05 (obj\corpus-peak-vs-final.ps1, the four-part movements' top voice):
        // the peak above the phrase's last note, and the last note below the voice's
        // highest note in the movement.
        string PeakAboveFinal = "not measured", string FinalBelowTop = "not measured",
        // The melodic intervals inside phrases by class, step / third / leap (notes.csv,
        // the four-part movements, 2026-11-05).
        string Intervals = "not measured");

    private static readonly Dictionary<string, CorpusRow> Corpus = new()
    {
        ["outer-top"] = new(
            "57.6% / 25.1% / 17.3%", "64.3% / 22.6% / 13.1%",
            "27.4 11.3 12.8 9.9 9.2 9.0 7.7 5.7 3.4 3.6, med 0.29",
            "22.0 6.1 8.0 7.6 8.4 7.8 7.5 6.6 7.9 18.1, med 0.46",
            "46.9% / 12.8% / 18.1% / 22.1%", "71.7% / 12.2% / 6.7% / 9.4%",
            "50.0% / 17.2% / 12.4% / 20.3%", "50.3% / 8.4% / 17.9% / 23.4%",
            "12 [3..19]", "7",
            PeakAboveFinal: "8.1% / 12.1% / 19.1% / 35.0% / 25.7%",
            FinalBelowTop: "7 [3 5 5 7 7 8 10 10 12]",
            Intervals: "84.8% / 9.9% / 5.3%"),
        ["internal"] = new(
            "53.8% / 25.3% / 20.8%", "62.2% / 23.8% / 14.0%",
            "29.3 10.3 11.9 9.5 9.0 8.3 7.5 5.7 4.0 4.5, med 0.29",
            "22.0 6.2 8.3 7.7 7.7 8.5 7.8 6.9 7.1 17.8, med 0.46",
            "43.4% / 11.2% / 21.0% / 24.4%", "60.0% / 14.0% / 14.0% / 12.0%",
            "36.6% / 18.9% / 24.4% / 20.0%", "39.4% / 7.7% / 23.0% / 29.9%",
            "14 [3..19]", "8",
            Intervals: "81.3% / 11.0% / 7.7%"),
        ["outer-bottom"] = new(
            "52.5% / 27.4% / 20.1%", "56.8% / 26.2% / 17.0%",
            "31.9 9.0 11.2 9.3 8.0 8.4 8.0 6.2 4.2 3.8, med 0.27",
            "21.4 5.0 7.8 6.4 6.4 8.6 7.7 6.2 5.9 24.6, med 0.53",
            "37.8% / 8.0% / 26.1% / 28.1%", "48.0% / 11.4% / 28.5% / 12.2%",
            "25.7% / 10.9% / 43.3% / 20.2%", "21.0% / 3.8% / 29.4% / 45.9%",
            "14 [0..20]", "10",
            Intervals: "73.4% / 11.0% / 15.6%"),
    };

    [Fact]
    public void MeasureExtrema()
    {
        string? outPath = Environment.GetEnvironmentVariable("EXTREMA_PROBE_OUT");
        if (string.IsNullOrEmpty(outPath)) return; // by-hand probe: suite self-skip
        int seedCount = int.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_SEEDS"), out int n) && n > 0 ? n : 20;
        int threads = int.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_THREADS"), out int th) && th > 0
            ? th : Environment.ProcessorCount;
        int limitSeconds = int.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_SECONDS"), out int ls) && ls > 0
            ? ls : 60;
        long dumpSeed = long.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_DUMP"), out long ds) ? ds : -1;
        double designStrength = double.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_DESIGN"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
            out double dsv) ? dsv : 0;
        bool uniformDraw = string.Equals(Environment.GetEnvironmentVariable("EXTREMA_PROBE_DRAW"), "uniform", StringComparison.OrdinalIgnoreCase);
        bool latePeak = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("EXTREMA_PROBE_LATEPEAK"));
        var topWindow = (Environment.GetEnvironmentVariable("EXTREMA_PROBE_WINDOW") ?? "").ToLowerInvariant() switch
        {
            "median" => MultiVoiceComposer.CorpusTopWindowKind.Median,
            "envelope" => MultiVoiceComposer.CorpusTopWindowKind.Envelope,
            _ => MultiVoiceComposer.CorpusTopWindowKind.Off,
        };
        var partWindows = (Environment.GetEnvironmentVariable("EXTREMA_PROBE_PARTS") ?? "").ToLowerInvariant() switch
        {
            "median" => MultiVoiceComposer.PartWindowKind.Median,
            "envelope" => MultiVoiceComposer.PartWindowKind.Envelope,
            "drawn" => MultiVoiceComposer.PartWindowKind.Drawn,
            "drawn-apart" => MultiVoiceComposer.PartWindowKind.DrawnEdgesSeparately,
            "drawn-span" => MultiVoiceComposer.PartWindowKind.DrawnLowestThenSpan,
            "standing" => MultiVoiceComposer.PartWindowKind.Standing,
            _ => MultiVoiceComposer.PartWindows,
        };
        var productionPartWindows = MultiVoiceComposer.PartWindows;
        // EXTREMA_PROBE_CANTUS_TENOR = "1": the Cantus line is the tenor whatever its
        // place (the voice assignment before the C62 seventh amendment).
        bool cantusLineIsTenor = Environment.GetEnvironmentVariable("EXTREMA_PROBE_CANTUS_TENOR") == "1";
        // EXTREMA_PROBE_EDGES = "semitone": the drawn window edges stay where the
        // draw put them (before the C62 eighth amendment); unset = production's.
        bool productionEdgesOnMode = MultiVoiceComposer.PartWindowEdgesOnMode;
        bool edgesOnMode = (Environment.GetEnvironmentVariable("EXTREMA_PROBE_EDGES") ?? "").ToLowerInvariant() switch
        {
            "semitone" => false,
            "mode" => true,
            _ => productionEdgesOnMode,
        };
        // EXTREMA_PROBE_UNISON = the C96 unison price per voice sharing the
        // candidate's pitch; unset keeps production's.
        double productionUnisonPrice = JointVoiceSearchEngine.UnisonPricePerVoice;
        double unisonPrice = double.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_UNISON"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double up)
            ? up : productionUnisonPrice;
        string designLabel = (designStrength <= 0 ? "no designs (the baseline)"
            : $"peak goal strength {designStrength}, place drawn {(uniformDraw ? "uniformly around 0.286" : "from the corpus's decile row")}, late-peak price {(latePeak ? "on" : "off")}")
            + topWindow switch
            {
                MultiVoiceComposer.CorpusTopWindowKind.Median => "; top voice's window = the corpus's median compass against the chant (low + 12, high + 10)",
                MultiVoiceComposer.CorpusTopWindowKind.Envelope => "; top voice's window = the corpus's 80% envelope against the chant (low + 7, high + 12)",
                _ => "; the standing windows",
            }
            + partWindows switch
            {
                MultiVoiceComposer.PartWindowKind.Median => "; EVERY voice's window = its part's compass against the final (§21d medians), the Cantus voice the tenor",
                MultiVoiceComposer.PartWindowKind.Envelope => "; EVERY voice's window = its part's compass against the final (§21d, lowest note's p10 to highest note's p90), the Cantus voice the tenor",
                MultiVoiceComposer.PartWindowKind.Drawn => "; EVERY voice's window DRAWN per piece: the tenor's against the final (§21d), the others against that tenor (§21a deciles), the Cantus voice the tenor",
                MultiVoiceComposer.PartWindowKind.DrawnEdgesSeparately => "; EVERY voice's window DRAWN per piece, its lowest and highest note drawn apart: the tenor's against the final (§21d), the others against that tenor (§21a deciles), the Cantus voice the tenor",
                MultiVoiceComposer.PartWindowKind.DrawnLowestThenSpan => "; EVERY voice's window DRAWN per piece, its lowest note then its span (ambitus.csv deciles): the tenor's lowest against the final (§21d), the others' against that tenor's (§21a deciles), the Cantus voice the tenor",
                _ => "; the windows stacked on the chant (standing before 2026-10-30)",
            }
            + (cantusLineIsTenor
                ? "; the Cantus line the tenor whatever its place (before the C62 seventh amendment)"
                : "; each voice's part by its place, the tenor second from the bottom")
            + (!MultiVoiceComposer.IsDrawn(partWindows) ? ""
                : edgesOnMode ? "; the drawn edges on pitches of the mode (C62 eighth amendment)"
                : "; the drawn edges in semitones, off the mode where they fall there")
            + $"; unison price {unisonPrice} per voice sharing the pitch (C96)";

        CounterpointPlanSettings.Current = CounterpointPlanSettings.Values.PracticeDefault;
        var preset = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!;
        int above = 1, below = 0;
        var voiceCounts = (Environment.GetEnvironmentVariable("EXTREMA_PROBE_VOICES") ?? "").Split('+');
        if (voiceCounts.Length == 2 && int.TryParse(voiceCounts[0], out int va) && int.TryParse(voiceCounts[1], out int vb))
            (above, below) = (va, vb);
        var unit = new TextureUnitEntry("cf-free-above-below", 1.0,
            FreeVoicesAbove: above, FreeVoicesBelow: below);
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "voice-extrema probe", new List<TextureUnitEntry> { unit }) with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = preset.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
            StyleYear = 1570,
            UsesStylePresets = true,
            RuleWeightValues = new Dictionary<string, double>(StringComparer.Ordinal),
        };

        // The corpus's phrase gap: a rest of a semiminim (a quarter) or longer.
        long gap = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
        string progressPath = outPath + ".progress";
        File.WriteAllText(progressPath, $"{DateTime.Now:HH:mm:ss} started, {seedCount} seeds, {threads} threads, {limitSeconds} s limit, texture {above}+{below}{Environment.NewLine}");
        var progressLock = new object();
        int finished = 0;
        var perSeed = new (string Line, bool Solved, List<PhraseRow> Phrases, List<MovementRow> Movements)[seedCount];
        // The commissioned chant's own compass per seed — at adherence 0 (the
        // free fabric, C43) the piece's Cantus line is a COMPOSED voice, not
        // the chant, so the chant is caught at the commissioner.
        var sourceCompass = new (int Low, int High)?[seedCount];
        // Per solved piece, its unisons on the quarter-note grid, the Cantus
        // line included (2026-10-30, the unisons he found).
        var unisonCounts = new UnisonCount?[seedCount];
        // Per solved piece, how each unison attack's note was chosen.
        var unisonCauses = new (int Forced, int First, int Later, Dictionary<string, int> ForcedKinds)?[seedCount];
        // Per solved piece, each voice's window as the search was given it
        // against the compass it wrote (2026-10-30, the spans of 12 against
        // the windows' 14).
        var windowRows = new List<WindowRow>?[seedCount];
        // 2026-11-05, the departure diagnosis (his "left by a step ... much closer"):
        // at the top voice's decisions right after its phrase's maximum so far, was
        // a step down among the survivors, and if so did it rank first?
        var departureTally = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        var departureGaps = new System.Collections.Concurrent.ConcurrentBag<double>();
        var total = System.Diagnostics.Stopwatch.StartNew();

        JointVoiceSearchEngine.ProbeDesignStrength = designStrength;
        // EXTREMA_PROBE_SHAPE: the engine's probe-only voice order (0 = production;
        // 2 = every free voice together in one pass, C94's shape) — 2026-11-05.
        JointVoiceSearchEngine.ProbePhaseShape =
            int.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_SHAPE"), out int shape) ? shape : 0;
        // EXTREMA_PROBE_PEAKSTEP / EXTREMA_PROBE_RETOUCH (2026-11-05, his order on the
        // top voice's contour): the two peak terms of the melodic profile; unset = the
        // style's own (0 until fitted).
        JointVoiceSearchEngine.ProbePeakDepartureStepPreference =
            double.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_PEAKSTEP"),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double peakStep)
            ? peakStep : null;
        JointVoiceSearchEngine.ProbePeakRetouchPrice =
            double.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_RETOUCH"),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double retouch)
            ? retouch : null;
        // EXTREMA_PROBE_TOPCLOSE = "1": the top voice's cadence close drawn from the
        // corpus's top voices (CadencePlanning.ProbeTopVoiceCloseDraw), 2026-11-05.
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeTopVoiceCloseDraw =
            Environment.GetEnvironmentVariable("EXTREMA_PROBE_TOPCLOSE") == "1";
        // EXTREMA_PROBE_PINLICENCE = "1": the future-pin gate prices a licensable clash
        // instead of refusing it (JointVoiceSearchEngine.ProbeFuturePinLicence), 2026-11-05.
        JointVoiceSearchEngine.ProbeFuturePinLicence =
            Environment.GetEnvironmentVariable("EXTREMA_PROBE_PINLICENCE") == "1";
        // EXTREMA_PROBE_THIRD: the third-skip's price (MelodicProfile.ThirdSkipPrice), 2026-11-05.
        JointVoiceSearchEngine.ProbeThirdSkipPrice =
            double.TryParse(Environment.GetEnvironmentVariable("EXTREMA_PROBE_THIRD"),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double thirdPrice)
            ? thirdPrice : null;
        // Ruling C121 first amendment (2026-11-07), the fitting: EXTREMA_PROBE_TOPCEILING =
        // the soprano ceiling plan's strength, EXTREMA_PROBE_TOPONCE = its one-phrase
        // share, EXTREMA_PROBE_BASSFLOOR = the bass's floor retouch price; unset = the
        // style's own.
        static double? EnvDouble(string name) =>
            double.TryParse(Environment.GetEnvironmentVariable(name),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v)
            ? v : null;
        JointVoiceSearchEngine.ProbeTopCeilingStrength = EnvDouble("EXTREMA_PROBE_TOPCEILING");
        JointVoiceSearchEngine.ProbeTopCeilingOnceShare = EnvDouble("EXTREMA_PROBE_TOPONCE");
        JointVoiceSearchEngine.ProbeBassFloorRetouchPrice = EnvDouble("EXTREMA_PROBE_BASSFLOOR");
        JointVoiceSearchEngine.ProbeTopCeilingRetouchPrice = EnvDouble("EXTREMA_PROBE_TOPRETOUCH");
        JointVoiceSearchEngine.UnisonPricePerVoice = unisonPrice;
        JointVoiceSearchEngine.ProbeUniformPeakDraw = uniformDraw;
        JointVoiceSearchEngine.ProbeLatePeakPrice = latePeak;
        MultiVoiceComposer.ProbeCorpusTopWindow = topWindow;
        MultiVoiceComposer.PartWindows = partWindows;
        MultiVoiceComposer.ProbeCantusLineIsTenor = cantusLineIsTenor;
        MultiVoiceComposer.PartWindowEdgesOnMode = edgesOnMode;
        try
        {
        System.Threading.Tasks.Parallel.For(1, seedCount + 1,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = threads },
            i =>
        {
            long seed = i;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var recorder = new SearchTraceRecorder();
            // The engine's plan for this piece, caught on this thread (the last
            // solve's plan is the finished piece's).
            DesignProbeReport? planned = null;
            JointVoiceSearchEngine.ProbeDesignsPlanned = r => planned = r;
            IReadOnlyList<FreeVoiceSlotSpec>? slotsSolved = null;
            JointVoiceSearchEngine.ProbeSlotsSolved = s => slotsSolved = s;
            // The departure diagnosis: the LAST enumeration at each (slot, column)
            // after the phrase's maximum, and every scored candidate's rank parts.
            var departures = new Dictionary<(int Slot, int Col), JointVoiceSearchEngine.PeakDepartureProbeEvent>();
            var scoredParts = new Dictionary<(int Slot, int Col, int Pitch), List<(double Amount, string Rules)>>();
            bool diagnoseDepartures = Environment.GetEnvironmentVariable("EXTREMA_PROBE_DEPARTURES") == "1";
            if (diagnoseDepartures)
            {
                JointVoiceSearchEngine.ProbePeakDeparture = e => departures[(e.Slot, e.Col)] = e;
                JointVoiceSearchEngine.ProbeCandidateScored = (slot, col, pitch, rank, parts) => scoredParts[(slot, col, pitch)] = parts;
            }
            CounterpointAgentDeployment.DeploymentResult result;
            var commissioner = new RecordingCommissioner();
            try
            {
                result = CounterpointAgentDeployment.Deploy(
                    new InMemoryBlackboard(), agent, seed,
                    suppliedCantusFirmus: null,
                    commissioner,
                    traceRecorder: recorder,
                    timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(limitSeconds), _ => false),
                    captureAnnotations: false);
            }
            finally
            {
                JointVoiceSearchEngine.ProbeDesignsPlanned = null;
                JointVoiceSearchEngine.ProbeSlotsSolved = null;
                JointVoiceSearchEngine.ProbePeakDeparture = null;
                JointVoiceSearchEngine.ProbeCandidateScored = null;
            }
            if (commissioner.Last is { } chantAsset)
            {
                var chantEvents = MultiVoiceComposer.ReadCfEvents(chantAsset);
                if (chantEvents.Count > 0)
                    sourceCompass[i - 1] = (chantEvents.Min(e => e.Pitch), chantEvents.Max(e => e.Pitch));
            }
            sw.Stop();
            void Progress(string what)
            {
                lock (progressLock)
                    File.AppendAllText(progressPath,
                        $"{DateTime.Now:HH:mm:ss} seed {seed} {what} in {sw.Elapsed.TotalSeconds:0.0} s ({++finished} of {seedCount}){Environment.NewLine}");
            }
            if (!result.Success || result.Piece is null)
            {
                string why = result.DeadEnd?.Cause.ToString() ?? "failed";
                // Where it died (2026-10-30, the one-above-two-below solve
                // drop): the voice and phrase of the exhausted decision, the
                // deepest phrase any attempt reached, and the three refusals
                // the search counted most.
                string where = result.DeadEnd is { } dead
                    ? $"{dead.VoiceName}, phrase {dead.PhraseIndex}, deepest phrase {dead.DeepestPhraseReached}; refusals "
                      + string.Join(", ", dead.Diagnostics.RefusalCounts.OrderByDescending(kv => kv.Value).Take(3)
                          .Select(kv => $"{kv.Key} {kv.Value}"))
                    : "";
                perSeed[i - 1] = ($"| {seed} | {why}: {where} | {sw.Elapsed.TotalSeconds:0.0} s |", false, new(), new());
                Progress($"{why} ({where})");
                return;
            }
            // The departure diagnosis, the top voice (the slot with the highest window).
            if (diagnoseDepartures && slotsSolved is { Count: > 0 } specsForDeparture && departures.Count > 0)
            {
                int topSlotIdx = Enumerable.Range(0, specsForDeparture.Count)
                    .OrderByDescending(s => specsForDeparture[s].Window.Lowest + specsForDeparture[s].Window.Highest).First();
                foreach (var ev in departures.Values.Where(e => e.Slot == topSlotIdx))
                {
                    departureTally.AddOrUpdate("decisions right after the peak", 1, (_, n) => n + 1);
                    if (ev.CadencePin || ev.ImitationPin)
                    {
                        departureTally.AddOrUpdate(ev.CadencePin
                            ? "the next note is a cadence plan's pin (one tone enumerated)"
                            : "the next note is an imitation entry's pin (one tone enumerated)", 1, (_, n) => n + 1);
                        int pinned = ev.Ranked.Count > 0 ? ev.Ranked[0].Pitch : int.MinValue;
                        if (pinned != int.MinValue)
                            departureTally.AddOrUpdate($"  the pinned tone against the peak: {(ev.Peak - pinned is 1 or 2 ? "a step down" : pinned > ev.Peak ? "higher" : pinned == ev.Peak ? "the same" : Class(pinned - ev.Peak) + " down")}", 1, (_, n) => n + 1);
                        continue;
                    }
                    var steps = ev.Ranked.Where(r => ev.Peak - r.Pitch is 1 or 2).ToList();
                    if (steps.Count == 0)
                    {
                        departureTally.AddOrUpdate("no step down survives the gates", 1, (_, n) => n + 1);
                        bool anyRefused = false;
                        foreach (var rp in ev.Refused.Where(r => ev.Peak - r.Pitch is 1 or 2))
                        {
                            anyRefused = true;
                            departureTally.AddOrUpdate($"  the step refused by: {rp.Reason}", 1, (_, n) => n + 1);
                        }
                        if (!anyRefused)
                            departureTally.AddOrUpdate("  the step neither ranked nor refused (outside the window, or refused by a gate that names nothing)", 1, (_, n) => n + 1);
                        continue;
                    }
                    var best = ev.Ranked.OrderBy(r => r.Rank).First();
                    var bestStep = steps.OrderBy(r => r.Rank).First();
                    if (ev.Peak - best.Pitch is 1 or 2)
                    {
                        departureTally.AddOrUpdate("the step down ranks first", 1, (_, n) => n + 1);
                        continue;
                    }
                    string cls = best.Pitch > ev.Peak ? "higher note" : best.Pitch == ev.Peak ? "repeat" : Class(best.Pitch - ev.Peak);
                    departureTally.AddOrUpdate($"the step down loses to a {cls}", 1, (_, n) => n + 1);
                    departureGaps.Add(bestStep.Rank - best.Rank);
                    if (scoredParts.TryGetValue((ev.Slot, ev.Col, best.Pitch), out var winnerParts)
                        && scoredParts.TryGetValue((ev.Slot, ev.Col, bestStep.Pitch), out var stepParts))
                    {
                        var byRule = new Dictionary<string, double>();
                        foreach (var (amount, rule) in stepParts) byRule[rule] = byRule.GetValueOrDefault(rule) + amount;
                        foreach (var (amount, rule) in winnerParts) byRule[rule] = byRule.GetValueOrDefault(rule) - amount;
                        foreach (var kv in byRule.Where(kv => kv.Value > 0.5).OrderByDescending(kv => kv.Value).Take(2))
                            departureTally.AddOrUpdate($"  the step pays more for: {kv.Key}", 1, (_, n) => n + 1);
                    }
                }
            }
            Progress("solved");
            var phraseRows = new List<PhraseRow>();
            var movRows = new List<MovementRow>();
            var voices = result.Piece.Voices;
            unisonCounts[i - 1] = CountUnisons(voices
                .Select(v => (Key: v.Above ? v.StackIndex : -v.StackIndex, v.Events))
                .Append((Key: 0, Events: result.Piece.CantusFirmus))
                .OrderByDescending(v => v.Key)
                .Select(v => v.Events)
                .ToList());
            unisonCauses[i - 1] = UnisonAttackCauses(recorder,
                voices.Select(v => v.Events).Append(result.Piece.CantusFirmus).ToList());
            if (slotsSolved is { } slots)
                windowRows[i - 1] = WindowRowsOf(slots,
                    voices.Select(v => (v.Above, v.StackIndex, (IReadOnlyList<VoiceEvent>)v.Events)).ToList(),
                    result.Piece.CantusFirmus, result.Piece.Mode);
            var sole = SoleCandidateNotes(recorder, voices);
            int topStack = voices.Where(v => v.Above).Select(v => v.StackIndex).DefaultIfEmpty(-1).Max();
            int botStack = voices.Where(v => !v.Above).Select(v => v.StackIndex).DefaultIfEmpty(-1).Max();
            for (int vi = 0; vi < voices.Count; vi++)
            {
                var v = voices[vi];
                string position = v.Above && v.StackIndex == topStack ? "outer-top"
                    : !v.Above && v.StackIndex == botStack ? "outer-bottom" : "internal";
                var notes = v.Events.OrderBy(e => e.StartChronons).ToList();
                if (notes.Count == 0) continue;
                var phrases = CutPhrases(notes, gap);
                int prevEnginePhrase = -1;
                for (int pi = 0; pi < phrases.Count; pi++)
                {
                    var row = PhraseRowOf(seed, position, pi, phrases[pi], sole);
                    if (planned is { } plan)
                    {
                        // The voice's index is its free-slot index (the piece
                        // emits the slots in order).
                        ulong start = (ulong)phrases[pi][0].StartChronons;
                        int ep = -1;
                        for (int k = 0; k < plan.Phrases.Count; k++)
                            if (start >= plan.Phrases[k].Start && start < plan.Phrases[k].End) { ep = k; break; }
                        var goal = plan.Goals.FirstOrDefault(g => g.Slot == vi && g.Phrase == ep
                                                                  && g.Kind == DesignGoalKind.OwnContour);
                        int windowHigh = vi < plan.Slots.Count ? plan.Slots[vi].Window.Highest : 0;
                        bool capped = false;
                        if (goal is not null)
                        {
                            int latePin = int.MinValue;
                            foreach (var pin in plan.Pins)
                                if (pin.Slot == vi && pin.Phrase == ep
                                    && pin.Fraction > goal.PeakFraction + VoiceDesignPlanner.PeakWindowHalfWidth
                                    && pin.Pitch > latePin)
                                    latePin = pin.Pitch;
                            capped = latePin != int.MinValue
                                && latePin + 2 + VoiceDesignPlanner.PeakTolerance > windowHigh;
                        }
                        row = row with
                        {
                            EnginePhrase = ep, FirstInEnginePhrase = ep != prevEnginePhrase,
                            HasPlan = goal is not null, PlannedPeak = goal?.PeakPitch ?? 0,
                            PlannedFraction = goal?.PeakFraction ?? 0, WindowHigh = windowHigh, Capped = capped,
                        };
                        prevEnginePhrase = ep;
                    }
                    phraseRows.Add(row);
                }
                movRows.Add(MovementRowOf(seed, position, notes, phrases, v.Phrases.Count, result.Piece.CantusFirmus) with
                {
                    Final = MultiVoiceComposer.PartFinal(result.Piece.Mode),
                    Mode = MultiVoiceComposer.CorpusModeName(result.Piece.Mode),
                });
            }
            if (seed == dumpSeed)
            {
                var dump = new StringBuilder();
                var all = new List<(string Name, IReadOnlyList<VoiceEvent> Events)> { ("Cantus", result.Piece.CantusFirmus) };
                all.AddRange(voices.Select(v => (v.Name, v.Events)));
                foreach (var (name, events) in all)
                {
                    dump.AppendLine($"== {name}");
                    foreach (var e in events.OrderBy(e => e.StartChronons))
                        dump.AppendLine($"  m{e.StartChronons / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1}" +
                            $"+{(e.StartChronons % (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE) * 4 / (double)ChrononTime.CHRONONS_PER_WHOLE_NOTE:0.##}q" +
                            $"  len {e.LengthChronons * 4 / (double)ChrononTime.CHRONONS_PER_WHOLE_NOTE:0.##}q  pitch {e.Pitch} {NoteName(e.Pitch)}");
                }
                File.WriteAllText(outPath + $".seed{seed}.txt", dump.ToString());
            }
            long length = voices.Max(v => v.Events.Count == 0 ? 0 : v.Events.Max(e => e.StartChronons + e.LengthChronons));
            perSeed[i - 1] = (
                $"| {seed} | {voices.Count} free voices, {length / (double)ChrononTime.CHRONONS_PER_WHOLE_NOTE:0} semibreves | {sw.Elapsed.TotalSeconds:0.0} s |",
                true, phraseRows, movRows);
        });
        }
        finally
        {
            JointVoiceSearchEngine.ProbeDesignStrength = 0;
            JointVoiceSearchEngine.ProbePhaseShape = 0;
            JointVoiceSearchEngine.ProbePeakDepartureStepPreference = null;
            JointVoiceSearchEngine.ProbePeakRetouchPrice = null;
            Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeTopVoiceCloseDraw = false;
            JointVoiceSearchEngine.ProbeFuturePinLicence = false;
            JointVoiceSearchEngine.ProbeThirdSkipPrice = null;
            JointVoiceSearchEngine.ProbeTopCeilingStrength = null;
            JointVoiceSearchEngine.ProbeTopCeilingOnceShare = null;
            JointVoiceSearchEngine.ProbeBassFloorRetouchPrice = null;
            JointVoiceSearchEngine.ProbeTopCeilingRetouchPrice = null;
            JointVoiceSearchEngine.UnisonPricePerVoice = productionUnisonPrice;
            JointVoiceSearchEngine.ProbeUniformPeakDraw = false;
            JointVoiceSearchEngine.ProbeLatePeakPrice = false;
            MultiVoiceComposer.ProbeCorpusTopWindow = MultiVoiceComposer.CorpusTopWindowKind.Off;
            MultiVoiceComposer.PartWindows = productionPartWindows;
            MultiVoiceComposer.ProbeCantusLineIsTenor = false;
            MultiVoiceComposer.PartWindowEdgesOnMode = productionEdgesOnMode;
        }
        total.Stop();

        var allPhrases = new List<PhraseRow>();
        var allMov = new List<MovementRow>();
        var runLines = new List<string>();
        int solved = 0;
        foreach (var (line, ok, ph, mv) in perSeed)
        {
            runLines.Add(line);
            if (!ok) continue;
            solved++;
            allPhrases.AddRange(ph);
            allMov.AddRange(mv);
        }

        var sb = new StringBuilder();
        void L(string s = "") { sb.AppendLine(s); }
        static string Pct(double num, double den) => den == 0 ? "—" : $"{100.0 * num / den:0.0}%";
        static string Dec(IEnumerable<double> xs)
        {
            var list = xs.ToList();
            if (list.Count == 0) return "—";
            var bins = new int[10];
            foreach (var x in list) bins[Math.Clamp((int)(x * 10), 0, 9)]++;
            return string.Join(" ", bins.Select(b => $"{100.0 * b / list.Count:0.0}")) + $", med {Med(list):0.00}";
        }
        string Classes(IEnumerable<string> kinds, string edge)
        {
            var list = kinds.ToList();
            return $"{Pct(list.Count(k => k == "step"), list.Count)} / {Pct(list.Count(k => k == "third"), list.Count)} / " +
                   $"{Pct(list.Count(k => k == "leap>=4th"), list.Count)} / {Pct(list.Count(k => k == edge), list.Count)}";
        }

        L("# Voice extrema probe — the lone voice's high and low notes against the corpus");
        L();
        L($"{DateTime.Now:yyyy-MM-dd HH:mm}; texture {above}+{below} free voices (above+below the cantus); " +
          $"{seedCount} seeds, {solved} solved; {total.Elapsed.TotalSeconds:0} s on {threads} threads; {limitSeconds} s per piece. " +
          $"Designs: {designLabel}. " +
          $"Voice order (EXTREMA_PROBE_SHAPE): {Environment.GetEnvironmentVariable("EXTREMA_PROBE_SHAPE") ?? "0, production"}; " +
          $"all-together audition switch: {(Environment.GetEnvironmentVariable("ZYLAFAUN_ALL_VOICES_TOGETHER") == "1" ? "on" : "off")}; " +
          $"C121 soprano ceiling plan strength {Environment.GetEnvironmentVariable("EXTREMA_PROBE_TOPCEILING") ?? "the style's"}, " +
          $"one-phrase share {Environment.GetEnvironmentVariable("EXTREMA_PROBE_TOPONCE") ?? "the style's"}, " +
          $"bass floor retouch price {Environment.GetEnvironmentVariable("EXTREMA_PROBE_BASSFLOOR") ?? "the style's"}, " +
          $"soprano ceiling retouch price {Environment.GetEnvironmentVariable("EXTREMA_PROBE_TOPRETOUCH") ?? "the style's"}.");
        L("Corpus rows: Tools/PalestrinaCorpus/Results/PALESTRINA_ANALYSIS.md §4 (1,319 movements) and " +
          "PALESTRINA_CORPUS_HEURISTICS.md §3.3–3.5. A phrase here is a run of notes with no rest of a " +
          "quarter or longer inside it (the corpus's rule), not the engine's form phrase. Positions are " +
          "shares of elapsed time, first onset to last onset.");
        L();
        // The chant's own compass (one row per solved piece), against §21a's
        // tenor: G2 lowest / F3 median low / G4 median high / G5 highest.
        var chants = allMov.GroupBy(m => m.Seed).Select(g => g.First()).ToList();
        if (chants.Count > 0)
        {
            L($"The piece's Cantus line (at adherence 0 the engine's composed Cantus voice, not the chant), {chants.Count} pieces: lowest note med {NoteName((int)Med(chants.Select(m => (double)m.CfLow)))} " +
              $"[{string.Join(" ", chants.GroupBy(m => m.CfLow).OrderBy(g => g.Key).Select(g => $"{NoteName(g.Key)}×{g.Count()}"))}]; " +
              $"highest note med {NoteName((int)Med(chants.Select(m => (double)m.CfHigh)))} " +
              $"[{string.Join(" ", chants.GroupBy(m => m.CfHigh).OrderBy(g => g.Key).Select(g => $"{NoteName(g.Key)}×{g.Count()}"))}]; " +
              $"span {MedDec(chants.Select(m => (double)(m.CfHigh - m.CfLow)))}. " +
              "The corpus's tenor (§21a): G2 lowest, F3 median low, G4 median high, G5 highest; span med 14 (F3–G4).");
            L($"Modes: {string.Join(", ", chants.GroupBy(m => m.Mode).Select(g => $"{g.Key} ×{g.Count()}"))}; final placed at " +
              $"{string.Join(", ", chants.GroupBy(m => m.Final).Select(g => $"{NoteName(g.Key)} ×{g.Count()}"))}. " +
              $"The Cantus line against the final: lowest {MedDec(chants.Select(m => (double)(m.CfLow - m.Final)))} (corpus tenor {FinalCorpus(chants, MultiVoiceComposer.PartPosition.Tenor, low: true)}); " +
              $"highest {MedDec(chants.Select(m => (double)(m.CfHigh - m.Final)))} (corpus tenor {FinalCorpus(chants, MultiVoiceComposer.PartPosition.Tenor, low: false)}).");
            L();
        }
        var unisons = unisonCounts.Where(u => u is not null).Select(u => u!).ToList();
        if (unisons.Count > 0)
        {
            double UnisonPct(int part, int whole) => whole == 0 ? 0 : 100.0 * part / whole;
            L($"Unisons (the Cantus line included, the quarter-note grid), {unisons.Count} pieces: pairs adjacent in score order " +
              $"{UnisonPct(unisons.Sum(u => u.AdjacentUnison), unisons.Sum(u => u.AdjacentBoth)):0.0}% of their both-sounding time (corpus §3 5.46%); " +
              $"the other pairs {UnisonPct(unisons.Sum(u => u.NonAdjacentUnison), unisons.Sum(u => u.NonAdjacentBoth)):0.0}% (corpus 2.12%); " +
              $"beats with any two voices on one pitch, per piece, % {MedDec(unisons.Select(u => Math.Round(UnisonPct(u.AnyUnison, u.Beats))))}.");
            int voiceCount = unisons[0].PairBoth.GetLength(0);
            var pairs = new List<string>();
            for (int a = 0; a < voiceCount; a++)
                for (int b = a + 1; b < voiceCount; b++)
                    pairs.Add($"{a + 1}–{b + 1} {UnisonPct(unisons.Sum(u => u.PairUnison[a, b]), unisons.Sum(u => u.PairBoth[a, b])):0.0}%");
            L($"By pair, the voices numbered from the top (the Cantus line in its place among them): {string.Join("; ", pairs)}.");
            var causes = unisonCauses.Where(c => c.HasValue).Select(c => c!.Value).ToList();
            int forced = causes.Sum(c => c.Forced), firstChoice = causes.Sum(c => c.First), laterChoice = causes.Sum(c => c.Later);
            int attacks = Math.Max(1, forced + firstChoice + laterChoice);
            L($"Unison attacks (a voice striking a pitch another voice sounds), {forced + firstChoice + laterChoice}: the only legal pitch (a planned tone or no alternative) {100.0 * forced / attacks:0.0}%; the search's first choice {100.0 * firstChoice / attacks:0.0}%; a later choice after backtracking {100.0 * laterChoice / attacks:0.0}%.");
            var kinds = causes.SelectMany(c => c.ForcedKinds)
                .GroupBy(kv => kv.Key).Select(g => (Kind: g.Key, Count: g.Sum(kv => kv.Value)))
                .OrderByDescending(k => k.Count).ToList();
            L($"The only-legal-pitch unisons by what fixed the note, onto what fixed its partner: " +
              string.Join("; ", kinds.Select(k => $"{k.Kind} {k.Count} ({100.0 * k.Count / Math.Max(1, forced):0}%)")) + ".");
            L();
        }
        var windows = windowRows.Where(w => w is not null).SelectMany(w => w!).ToList();
        if (windows.Count > 0)
        {
            L($"Each voice's window as the search was given it, against the compass it wrote ({windowRows.Count(w => w is not null)} pieces); " +
              "semitones, med [10th … 90th]; \"short\" = how far the written edge stops inside the window's edge, " +
              "\"in mode\" = the same against the window's highest and lowest pitch of the mode:");
            L("| position | n | window span | written span | low short | high short | low short, in mode | high short, in mode | both edges reached | a note outside |");
            L("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var position in Enum.GetValues<MultiVoiceComposer.PartPosition>())
            {
                var w = windows.Where(r => r.Position == position).ToList();
                if (w.Count == 0) continue;
                L($"| {position} | {w.Count} | {MedDec(w.Select(r => (double)(r.WinHigh - r.WinLow)))} | {MedDec(w.Select(r => (double)(r.High - r.Low)))} | " +
                  $"{MedDec(w.Select(r => (double)(r.Low - r.WinLow)))} | {MedDec(w.Select(r => (double)(r.WinHigh - r.High)))} | " +
                  $"{MedDec(w.Select(r => (double)(r.Low - r.ModeLow)))} | {MedDec(w.Select(r => (double)(r.ModeHigh - r.High)))} | " +
                  $"{Pct(w.Count(r => r.Low <= r.ModeLow && r.High >= r.ModeHigh), w.Count)} | {Pct(w.Count(r => r.Low < r.WinLow || r.High > r.WinHigh), w.Count)} |");
            }
            L();
        }
        var sources = sourceCompass.Where(c => c.HasValue).Select(c => c!.Value).ToList();
        if (sources.Count > 0)
        {
            L($"The commissioned chant itself (the source), {sources.Count} pieces: lowest note med {NoteName((int)Med(sources.Select(c => (double)c.Low)))} " +
              $"[{string.Join(" ", sources.GroupBy(c => c.Low).OrderBy(g => g.Key).Select(g => $"{NoteName(g.Key)}×{g.Count()}"))}]; " +
              $"highest note med {NoteName((int)Med(sources.Select(c => (double)c.High)))} " +
              $"[{string.Join(" ", sources.GroupBy(c => c.High).OrderBy(g => g.Key).Select(g => $"{NoteName(g.Key)}×{g.Count()}"))}]; " +
              $"span {MedDec(sources.Select(c => (double)(c.High - c.Low)))}.");
            L();
        }

        foreach (string position in new[] { "outer-top", "internal", "outer-bottom" })
        {
            var rows = allPhrases.Where(r => r.Position == position && r.NoteCount >= 4).ToList();
            var movs = allMov.Where(m => m.Position == position).ToList();
            if (movs.Count == 0) continue;
            var c = Corpus[position];
            int allCount = allPhrases.Count(r => r.Position == position);
            L($"## {position} — {rows.Count} phrases of >= 4 notes (of {allCount} phrases) in {movs.Count} pieces");
            L();
            L("| measure | probe | corpus |");
            L("|---|---|---|");
            {
                int steps = rows.Sum(r => r.Steps), thirds = rows.Sum(r => r.Thirds), leaps = rows.Sum(r => r.Leaps);
                int all = steps + thirds + leaps;
                L($"| melodic intervals inside phrases: step / third / leap>=4th | {Pct(steps, all)} / {Pct(thirds, all)} / {Pct(leaps, all)} | {c.Intervals} |");
            }
            L($"| maximum touched once / twice / 3+ | {Pct(rows.Count(r => r.MaxTouches == 1), rows.Count)} / {Pct(rows.Count(r => r.MaxTouches == 2), rows.Count)} / {Pct(rows.Count(r => r.MaxTouches >= 3), rows.Count)} | {c.MaxTouched} |");
            L($"| minimum touched once / twice / 3+ | {Pct(rows.Count(r => r.MinTouches == 1), rows.Count)} / {Pct(rows.Count(r => r.MinTouches == 2), rows.Count)} / {Pct(rows.Count(r => r.MinTouches >= 3), rows.Count)} | {c.MinTouched} |");
            L($"| position of maximum (first touch), decile % | {Dec(rows.Select(r => r.MaxPosFirst))} | {c.MaxPos} |");
            L($"| position of minimum (first touch), decile % | {Dec(rows.Select(r => r.MinPosFirst))} | {c.MinPos} |");
            L($"| approach to maximum: step / third / leap>=4th / phrase-initial | {Classes(rows.Select(r => r.MaxApproach), "phrase-initial")} | {c.MaxApproach} |");
            L($"| departure from maximum: step / third / leap>=4th / phrase-final | {Classes(rows.Select(r => r.MaxDeparture), "phrase-final")} | {c.MaxDeparture} |");
            // 2026-11-05, the departure diagnosis (his "left by a step ... much
            // closer"): the departures that are not phrase-final, split by what
            // fixed the next note and by the peak note's written value.
            {
                var dep = rows.Where(r => !r.PeakIsLast).ToList();
                string StepShare(IEnumerable<PhraseRow> g) { var l = g.ToList(); return $"{l.Count} ({Pct(l.Count(r => r.MaxDeparture == "step"), l.Count)} by step, {Pct(l.Count(r => r.MaxDeparture == "third"), l.Count)} third, {Pct(l.Count(r => r.MaxDeparture == "leap>=4th"), l.Count)} leap)"; }
                L($"| departures from the maximum (not phrase-final) by what fixed the NEXT note: pinned / free | {StepShare(dep.Where(r => r.NextAfterPeakPinned))} / {StepShare(dep.Where(r => !r.NextAfterPeakPinned))} | — |");
                L($"| the same by the peak's last touch: pinned / free | {StepShare(dep.Where(r => r.LastTouchPinned))} / {StepShare(dep.Where(r => !r.LastTouchPinned))} | — |");
                L($"| the same by the peak note's value: semibreve+ / minim / crotchet- | {StepShare(dep.Where(r => r.PeakValue == "semibreve+"))} / {StepShare(dep.Where(r => r.PeakValue == "minim"))} / {StepShare(dep.Where(r => r.PeakValue == "crotchet-"))} | — |");
                L($"| the same by the NEXT note's value: semibreve+ / minim / crotchet- | {StepShare(dep.Where(r => r.NextValue == "semibreve+"))} / {StepShare(dep.Where(r => r.NextValue == "minim"))} / {StepShare(dep.Where(r => r.NextValue == "crotchet-"))} | — |");
            }
            L($"| approach to minimum: step / third / leap>=4th / phrase-initial | {Classes(rows.Select(r => r.MinApproach), "phrase-initial")} | {c.MinApproach} |");
            L($"| departure from minimum: step / third / leap>=4th / phrase-final | {Classes(rows.Select(r => r.MinDeparture), "phrase-final")} | {c.MinDeparture} |");
            // The cadence diagnosis.
            var peakLast = rows.Where(r => r.PeakIsLast).ToList();
            var peakFirst = rows.Where(r => r.PeakIsFirst).ToList();
            var lastPinned = rows.Where(r => r.LastPinned).ToList();
            var lastFree = rows.Where(r => !r.LastPinned).ToList();
            L($"| phrases whose LAST note was a sole-candidate decision (pinned) / whose FIRST was | {Pct(lastPinned.Count, rows.Count)} / {Pct(rows.Count(r => r.FirstPinned), rows.Count)} | not measured |");
            L($"| peak is the phrase's last note; of those, that note pinned | {Pct(peakLast.Count, rows.Count)} ({peakLast.Count}); {Pct(peakLast.Count(r => r.LastPinned), peakLast.Count)} | 9.4%; not measured |");
            L($"| peak is the phrase's first note; of those, that note pinned | {Pct(peakFirst.Count, rows.Count)} ({peakFirst.Count}); {Pct(peakFirst.Count(r => r.FirstPinned), peakFirst.Count)} | 22.1%; not measured |");
            L($"| the peak note itself pinned | {Pct(rows.Count(r => r.PeakPinned), rows.Count)} | not measured |");
            L($"| peak position median: phrases with the last note pinned / not pinned | {(lastPinned.Count > 0 ? Med(lastPinned.Select(r => r.MaxPosFirst)).ToString("0.00") : "—")} ({lastPinned.Count}) / {(lastFree.Count > 0 ? Med(lastFree.Select(r => r.MaxPosFirst)).ToString("0.00") : "—")} ({lastFree.Count}) | 0.29 overall |");
            L($"| peak is the last note: with the last note pinned / not pinned | {Pct(lastPinned.Count(r => r.PeakIsLast), lastPinned.Count)} / {Pct(lastFree.Count(r => r.PeakIsLast), lastFree.Count)} | 9.4% overall |");
            L($"| peak above the phrase's final note, semitones: 0 / 1–2 / 3–4 / 5–7 / 8+ | {Pct(rows.Count(r => r.PeakAboveFinal == 0), rows.Count)} / {Pct(rows.Count(r => r.PeakAboveFinal is 1 or 2), rows.Count)} / {Pct(rows.Count(r => r.PeakAboveFinal is 3 or 4), rows.Count)} / {Pct(rows.Count(r => r.PeakAboveFinal is >= 5 and <= 7), rows.Count)} / {Pct(rows.Count(r => r.PeakAboveFinal >= 8), rows.Count)} | {c.PeakAboveFinal} |");
            // 2026-11-05 (his order on the peaks): where the phrase's last note
            // sits against the VOICE'S highest note in the piece — the corpus
            // row from obj\corpus-peak-vs-final.ps1 (the top voice of the
            // four-part movements), the register the cadence closes take.
            var pieceTop = rows.GroupBy(r => r.Seed).ToDictionary(g => g.Key, g => g.Max(r => r.MaxPitch));
            L($"| the phrase's last note below the voice's highest note in the piece, semitones: med [10th … 90th] | {MedDec(rows.Select(r => (double)(pieceTop[r.Seed] - r.FinalPitch)))} | {c.FinalBelowTop} |");
            // The plan beside the result (designs on): why a peak still lands
            // on the pinned final.
            var withPlan = rows.Where(r => r.HasPlan).ToList();
            if (withPlan.Count > 0)
            {
                var onPin = rows.Where(r => r.PeakIsLast && r.LastPinned).ToList();
                int capped = onPin.Count(r => r.Capped);
                int split = onPin.Count(r => !r.Capped && !r.FirstInEnginePhrase);
                var unreached = onPin.Where(r => !r.Capped && r.FirstInEnginePhrase).ToList();
                L($"| phrases with a planned peak; of those, the plan reached (max >= plan − tolerance) | {Pct(withPlan.Count, rows.Count)}; {Pct(withPlan.Count(r => r.MaxPitch >= r.PlannedPeak - VoiceDesignPlanner.PeakTolerance), withPlan.Count)} | — |");
                L($"| planned peak at or within 2 of the window's top | {Pct(withPlan.Count(r => r.PlannedPeak >= r.WindowHigh - 2), withPlan.Count)} | — |");
                L($"| rest-cut phrases that are not the first in their engine phrase | {Pct(rows.Count(r => !r.FirstInEnginePhrase), rows.Count)} | — |");
                L($"| peak on the pinned final ({onPin.Count}): the pin at the window's top / a later rest-cut phrase of a split engine phrase / the target not reached | {Pct(capped, onPin.Count)} / {Pct(split, onPin.Count)} / {Pct(unreached.Count, onPin.Count)} | — |");
                L($"| …the target not reached: shortfall below the plan, semitones, median; planned place, median | {(unreached.Count > 0 ? Med(unreached.Select(r => (double)(r.PlannedPeak - r.MaxPitch))).ToString("0.#") : "—")}; {(unreached.Count > 0 ? Med(unreached.Select(r => r.PlannedFraction)).ToString("0.00") : "—")} | — |");
                // Where the pinned finals sit in the window (the window top is
                // the pin's ceiling): semitones below the window's top, median,
                // and the share within 2 of it.
                var pinnedFinals = rows.Where(r => r.LastPinned).ToList();
                L($"| pinned finals: semitones below the window's top, median; share within 2 of it | {Med(pinnedFinals.Select(r => (double)(r.WindowHigh - r.FinalPitch))):0.#}; {Pct(pinnedFinals.Count(r => r.WindowHigh - r.FinalPitch <= 2), pinnedFinals.Count)} | — |");
                L($"| all phrase finals: semitones below the window's top, median | {Med(rows.Select(r => (double)(r.WindowHigh - r.FinalPitch))):0.#} | — |");
            }
            L($"| written span, semitones: med [min..max] | {Med(movs.Select(m => (double)m.Span)):0} [{movs.Min(m => m.Span)}..{movs.Max(m => m.Span)}] | {c.Span} |");
            L($"| band holding the middle 80% of sounding time, semitones: med | {Med(movs.Select(m => (double)m.Tessitura)):0} | {c.Tessitura} |");
            // The compass against the chant's, read as §21a reads it against
            // the tenor's (the chant stands as the tenor): med [10th … 90th].
            var cc = CorpusCompass[position];
            L($"| lowest note − the chant's lowest: med [deciles] | {MedDec(movs.Select(m => (double)(m.MinPitch - m.CfLow)))} | {cc.Low} |");
            L($"| highest note − the chant's highest: med [deciles] | {MedDec(movs.Select(m => (double)(m.MaxPitch - m.CfHigh)))} | {cc.High} |");
            L($"| 10th-percentile pitch − the chant's: med [deciles] | {MedDec(movs.Select(m => (double)(m.P10 - m.CfP10)))} | {cc.P10} |");
            L($"| 90th-percentile pitch − the chant's: med [deciles] | {MedDec(movs.Select(m => (double)(m.P90 - m.CfP90)))} | {cc.P90} |");
            // The compass against the final (§21d), the final placed as the
            // part windows place it (C62 third amendment (a)).
            var finalPosition = position switch
            {
                "outer-top" => MultiVoiceComposer.PartPosition.OuterTop,
                "outer-bottom" => MultiVoiceComposer.PartPosition.OuterBottom,
                _ => MultiVoiceComposer.PartPosition.InternalAbove,
            };
            L($"| lowest note − the final: med [deciles] | {MedDec(movs.Select(m => (double)(m.MinPitch - m.Final)))} | {FinalCorpus(movs, finalPosition, low: true)} |");
            L($"| highest note − the final: med [deciles] | {MedDec(movs.Select(m => (double)(m.MaxPitch - m.Final)))} | {FinalCorpus(movs, finalPosition, low: false)} |");
            L($"| phrases per piece: rest-cut med / engine form phrases med | {Med(movs.Select(m => (double)m.PhraseCount)):0.#} / {Med(movs.Select(m => (double)m.EnginePhraseCount)):0.#} | — |");
            L($"| notes per rest-cut phrase: med | {Med(allPhrases.Where(r => r.Position == position).Select(r => (double)r.NoteCount)):0.#} | — |");
            L();

            L($"### {position} — movement level ({movs.Count} pieces)");
            L();
            L("| measure | probe | corpus |");
            L("|---|---|---|");
            L($"| ceiling touched once (med touches) | {movs.Count(m => m.MaxTouches == 1)}/{movs.Count} (med {Med(movs.Select(m => (double)m.MaxTouches)):0.#}) | {(position == "outer-top" ? "357/1319 (med 3)" : "—")} |");
            L($"| ceiling reached in a single phrase; med position | {movs.Count(m => m.PhrasesTouchingMax == 1)}/{movs.Count}; {Med(movs.Select(m => m.MaxPos)):0.00} | {(position == "outer-top" ? "500/1319; 0.22" : "—")} |");
            L($"| floor touched once (med touches) | {movs.Count(m => m.MinTouches == 1)}/{movs.Count} (med {Med(movs.Select(m => (double)m.MinTouches)):0.#}) | {(position == "outer-bottom" ? "343/1319 (med 3)" : "—")} |");
            L($"| floor reached in a single phrase; med position | {movs.Count(m => m.PhrasesTouchingMin == 1)}/{movs.Count}; {Med(movs.Select(m => m.MinPos)):0.00} | {(position == "outer-bottom" ? "487/1319; 0.26" : "—")} |");
            L();

            // Successive phrase extrema within a piece (phrases >= 4 notes).
            var deltasMax = new List<int>();
            var deltasMin = new List<int>();
            var climaxPos = new List<double>();
            var nadirPos = new List<double>();
            foreach (var g in rows.GroupBy(r => r.Seed))
            {
                var seq = g.OrderBy(r => r.PhraseIndex).ToList();
                for (int k = 1; k < seq.Count; k++)
                {
                    deltasMax.Add(seq[k].MaxPitch - seq[k - 1].MaxPitch);
                    deltasMin.Add(seq[k].MinPitch - seq[k - 1].MinPitch);
                }
                if (seq.Count > 1)
                {
                    int best = seq.Max(r => r.MaxPitch);
                    climaxPos.Add(seq.FindIndex(r => r.MaxPitch == best) / (double)(seq.Count - 1));
                    int worst = seq.Min(r => r.MinPitch);
                    nadirPos.Add(seq.FindIndex(r => r.MinPitch == worst) / (double)(seq.Count - 1));
                }
            }
            L($"### {position} — successive phrase extrema (phrases >= 4 notes, within a piece)");
            L();
            L("| measure | probe | corpus |");
            L("|---|---|---|");
            L($"| next phrase's maximum vs previous: higher / same / lower (n); abs move med | {Pct(deltasMax.Count(d => d > 0), deltasMax.Count)} / {Pct(deltasMax.Count(d => d == 0), deltasMax.Count)} / {Pct(deltasMax.Count(d => d < 0), deltasMax.Count)} ({deltasMax.Count}); {Med(deltasMax.Select(d => (double)Math.Abs(d))):0.#} | {(position == "outer-top" ? "33.5% / 34.5% / 31.9% (7803); 2" : "—")} |");
            L($"| position of the highest phrase in the piece's phrase sequence, decile % | {Dec(climaxPos)} | {(position == "outer-top" ? "43.7 7.3 8.7 6.4 3.5 9.0 4.7 2.2 2.7 11.8, med 0.17" : "—")} |");
            L($"| next phrase's minimum vs previous: higher / same / lower (n); abs move med | {Pct(deltasMin.Count(d => d > 0), deltasMin.Count)} / {Pct(deltasMin.Count(d => d == 0), deltasMin.Count)} / {Pct(deltasMin.Count(d => d < 0), deltasMin.Count)} ({deltasMin.Count}); {Med(deltasMin.Select(d => (double)Math.Abs(d))):0.#} | not measured |");
            L($"| position of the lowest phrase in the piece's phrase sequence, decile % | {Dec(nadirPos)} | not measured |");
            L();

            L($"### {position} — the pitches themselves ({movs.Count} pieces; the corpus quotes no absolute pitches, §3.5)");
            L();
            L("ceiling per piece: " + string.Join(", ", movs.GroupBy(m => m.MaxPitch).OrderByDescending(g => g.Key).Select(g => $"{NoteName(g.Key)} ×{g.Count()}")));
            L();
            L("floor per piece: " + string.Join(", ", movs.GroupBy(m => m.MinPitch).OrderByDescending(g => g.Key).Select(g => $"{NoteName(g.Key)} ×{g.Count()}")));
            L();
            L("phrase maxima (phrases >= 4 notes): " + string.Join(", ", rows.GroupBy(r => r.MaxPitch).OrderByDescending(g => g.Key).Select(g => $"{NoteName(g.Key)} ×{g.Count()}")));
            L();
        }

        L("## Runs");
        L();
        L("| seed | result | time |");
        L("|---|---|---|");
        foreach (var line in runLines) L(line);
        if (!departureTally.IsEmpty)
        {
            L();
            L("## Departure diagnosis — the top voice's decisions right after its phrase's maximum so far (the last enumeration at each column)");
            L();
            L("| finding | count |");
            L("|---|---|");
            foreach (var kv in departureTally.OrderByDescending(kv => kv.Value)) L($"| {kv.Key} | {kv.Value} |");
            if (departureGaps.Count > 0)
                L($"| the rank gap where the step loses (the step's rank less the winner's): med [10th … 90th] | {MedDec(departureGaps)} |");
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>The corpus's phrase cut (CorpusModel.BuildPhrases): a new phrase
    /// begins after a gap of <paramref name="gap"/> or longer between one note's
    /// end and the next's start.</summary>
    private static List<List<VoiceEvent>> CutPhrases(List<VoiceEvent> notes, long gap)
    {
        var phrases = new List<List<VoiceEvent>>();
        if (notes.Count == 0) return phrases;
        int start = 0;
        for (int i = 1; i <= notes.Count; i++)
        {
            bool split = i == notes.Count
                || notes[i].StartChronons - (notes[i - 1].StartChronons + notes[i - 1].LengthChronons) >= gap;
            if (split)
            {
                phrases.Add(notes.GetRange(start, i - start));
                start = i;
            }
        }
        return phrases;
    }

    /// <summary>The corpus's Phrase.PositionOf: 0 = first onset, 1 = last onset.</summary>
    private static double PosOf(List<VoiceEvent> ph, long onset)
    {
        long first = ph[0].StartChronons, lastOn = ph[^1].StartChronons;
        return lastOn == first ? 0.5 : (onset - first) / (double)(lastOn - first);
    }

    private static string Class(int semitones) =>
        Math.Abs(semitones) <= 2 ? "step" : Math.Abs(semitones) <= 4 ? "third" : "leap>=4th";

    private static PhraseRow PhraseRowOf(long seed, string position, int index, List<VoiceEvent> ph,
        HashSet<(long, int)> sole)
    {
        int max = ph.Max(e => e.Pitch), min = ph.Min(e => e.Pitch);
        var maxIdx = Enumerable.Range(0, ph.Count).Where(k => ph[k].Pitch == max).ToList();
        var minIdx = Enumerable.Range(0, ph.Count).Where(k => ph[k].Pitch == min).ToList();
        bool Pinned(VoiceEvent e) => sole.Contains((e.StartChronons, e.Pitch));
        return new PhraseRow(seed, position, index, ph.Count,
            max, maxIdx.Count, PosOf(ph, ph[maxIdx[0]].StartChronons),
            maxIdx[0] == 0 ? "phrase-initial" : Class(max - ph[maxIdx[0] - 1].Pitch),
            maxIdx[^1] == ph.Count - 1 ? "phrase-final" : Class(ph[maxIdx[^1] + 1].Pitch - max),
            min, minIdx.Count, PosOf(ph, ph[minIdx[0]].StartChronons),
            minIdx[0] == 0 ? "phrase-initial" : Class(min - ph[minIdx[0] - 1].Pitch),
            minIdx[^1] == ph.Count - 1 ? "phrase-final" : Class(ph[minIdx[^1] + 1].Pitch - min),
            FirstPinned: Pinned(ph[0]), LastPinned: Pinned(ph[^1]),
            PeakIsFirst: maxIdx[0] == 0, PeakIsLast: maxIdx[^1] == ph.Count - 1,
            PeakPinned: Pinned(ph[maxIdx[0]]), PeakAboveFinal: max - ph[^1].Pitch,
            FinalPitch: ph[^1].Pitch,
            NextAfterPeakPinned: maxIdx[^1] + 1 < ph.Count && Pinned(ph[maxIdx[^1] + 1]),
            LastTouchPinned: Pinned(ph[maxIdx[^1]]),
            PeakValue: ValueOf(ph[maxIdx[^1]].LengthChronons),
            NextValue: maxIdx[^1] + 1 < ph.Count ? ValueOf(ph[maxIdx[^1] + 1].LengthChronons) : "",
            Steps: Enumerable.Range(1, ph.Count - 1).Count(k => Math.Abs(ph[k].Pitch - ph[k - 1].Pitch) <= 2),
            Thirds: Enumerable.Range(1, ph.Count - 1).Count(k => Math.Abs(ph[k].Pitch - ph[k - 1].Pitch) is 3 or 4),
            Leaps: Enumerable.Range(1, ph.Count - 1).Count(k => Math.Abs(ph[k].Pitch - ph[k - 1].Pitch) > 4));
    }

    /// <summary>A written value's class by length: a semibreve or longer, a
    /// minim (or dotted), a crotchet or shorter.</summary>
    private static string ValueOf(long length)
    {
        long w = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        return length >= w ? "semibreve+" : length >= w / 2 ? "minim" : "crotchet-";
    }

    /// <summary>The notes of the finished piece that were the ONLY candidate
    /// at their decision — a pinned subject or cadence tone, or everything
    /// else refused — read from the search trace the way the chain probe reads
    /// it: the last decision prepared for each (slot, onset) before the note
    /// was placed, and only placements that survive into the piece.</summary>
    private static HashSet<(long, int)> SoleCandidateNotes(SearchTraceRecorder recorder,
        IReadOnlyList<ComposedVoice> voices)
    {
        var sole = new HashSet<(long, int)>();
        var lastDecision = new Dictionary<(int, int), DecisionPreparedTraceEvent>();
        var placed = new Dictionary<(int, int), (NotePlacedTraceEvent Note, DecisionPreparedTraceEvent? Decision)>();
        foreach (var ev in recorder.Events)
        {
            switch (ev)
            {
                case DecisionPreparedTraceEvent d:
                    lastDecision[(d.FreeSlot, d.OnsetIndex)] = d;
                    break;
                case NotePlacedTraceEvent p:
                    placed[(p.FreeSlot, p.OnsetIndex)] =
                        (p, lastDecision.TryGetValue((p.FreeSlot, p.OnsetIndex), out var dd) ? dd : null);
                    break;
                case NoteRetractedTraceEvent r:
                    placed.Remove((r.FreeSlot, r.OnsetIndex));
                    break;
            }
        }
        var final = new HashSet<(long, long, int)>(voices.SelectMany(v => v.Events)
            .Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
        foreach (var (n, d) in placed.Values)
            if (d is not null && d.CandidatePitches.Count == 1
                && final.Contains((n.StartChronons, n.LengthChronons, n.Pitch)))
                sole.Add((n.StartChronons, n.Pitch));
        return sole;
    }

    private static MovementRow MovementRowOf(long seed, string position, List<VoiceEvent> notes,
        List<List<VoiceEvent>> phrases, int enginePhraseCount, IReadOnlyList<VoiceEvent> cantus)
    {
        var cf = cantus.ToList();
        long cfSounding = cf.Sum(e => e.LengthChronons);
        int max = notes.Max(e => e.Pitch), min = notes.Min(e => e.Pitch);
        var maxNotes = notes.Where(e => e.Pitch == max).ToList();
        var minNotes = notes.Where(e => e.Pitch == min).ToList();
        long first = notes[0].StartChronons, last = notes[^1].StartChronons;
        double span = Math.Max(1, last - first);
        long sounding = notes.Sum(e => e.LengthChronons);
        int p10 = PitchAtShare(notes, sounding, 0.10), p90 = PitchAtShare(notes, sounding, 0.90);
        return new MovementRow(seed, position,
            max, maxNotes.Count, (maxNotes[0].StartChronons - first) / span, phrases.Count(ph => ph.Any(e => e.Pitch == max)),
            min, minNotes.Count, (minNotes[0].StartChronons - first) / span, phrases.Count(ph => ph.Any(e => e.Pitch == min)),
            phrases.Count, enginePhraseCount, notes.Count, max - min, p90 - p10,
            CfLow: cf.Count > 0 ? cf.Min(e => e.Pitch) : 0, CfHigh: cf.Count > 0 ? cf.Max(e => e.Pitch) : 0,
            P10: p10, P90: p90,
            CfP10: cf.Count > 0 ? PitchAtShare(cf, cfSounding, 0.10) : 0,
            CfP90: cf.Count > 0 ? PitchAtShare(cf, cfSounding, 0.90) : 0);
    }

    /// <summary>The pitch below which <paramref name="share"/> of the voice's
    /// sounding time lies (the tessitura band's edges, §3.5).</summary>
    private static int PitchAtShare(List<VoiceEvent> notes, long sounding, double share)
    {
        long target = (long)(sounding * share), acc = 0;
        foreach (var e in notes.OrderBy(e => e.Pitch))
        {
            acc += e.LengthChronons;
            if (acc >= target) return e.Pitch;
        }
        return notes.Max(e => e.Pitch);
    }

    private static double Med(IEnumerable<double> xs)
    {
        var s = xs.OrderBy(x => x).ToList();
        if (s.Count == 0) return double.NaN;
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2.0;
    }

    /// <summary>One piece's unisons, counted on the quarter-note grid: the
    /// beats where two or more voices sound and those where two of them share
    /// a pitch; and, pooled over the voice pairs as the corpus report §3
    /// pools them, the beats where both voices of a pair sound and those
    /// where they share a pitch, for pairs adjacent in score order and for
    /// the rest.</summary>
    private sealed record UnisonCount(int Beats, int AnyUnison, int AdjacentBoth, int AdjacentUnison,
        int NonAdjacentBoth, int NonAdjacentUnison, int[,] PairBoth, int[,] PairUnison);

    /// <summary>How each unison attack in the finished piece was chosen
    /// (2026-10-30, C96 tuning): for every note the search placed and kept
    /// whose pitch another voice sounds at its attack, whether its decision
    /// offered one legal pitch only (a planned imitation or cadence tone, or
    /// nothing else legal), offered several and the unison was the first
    /// tried, or offered several and the unison came later (after
    /// backtracking).</summary>
    private static (int Forced, int First, int Later, Dictionary<string, int> ForcedKinds) UnisonAttackCauses(SearchTraceRecorder recorder,
        IReadOnlyList<IReadOnlyList<VoiceEvent>> allVoices)
    {
        var lastDecision = new Dictionary<(int, int), DecisionPreparedTraceEvent>();
        var placed = new Dictionary<(int, int), (NotePlacedTraceEvent Note, DecisionPreparedTraceEvent? Decision)>();
        foreach (var ev in recorder.Events)
        {
            switch (ev)
            {
                case DecisionPreparedTraceEvent d:
                    lastDecision[(d.FreeSlot, d.OnsetIndex)] = d;
                    break;
                case NotePlacedTraceEvent p:
                    placed[(p.FreeSlot, p.OnsetIndex)] =
                        (p, lastDecision.TryGetValue((p.FreeSlot, p.OnsetIndex), out var dd) ? dd : null);
                    break;
                case NoteRetractedTraceEvent r:
                    placed.Remove((r.FreeSlot, r.OnsetIndex));
                    break;
            }
        }
        // What fixed a note in advance, read from the tags the search writes
        // on every emitted note (D124): a cadence plan's role, or a source
        // pointer into the given material (an imitation tone).
        static string KindOf(VoiceEvent e) =>
            Zylafaun.Services.Generators.Counterpoint.NoteRoles.CounterpointNoteRole.Read(e.Role)?.Cadence is { } role
                ? $"cadence {role}"
                : e.Provenance.HasSource ? "imitation" : "free";
        int forced = 0, first = 0, later = 0;
        var forcedKinds = new Dictionary<string, int>();
        foreach (var (n, d) in placed.Values)
        {
            if (d is null) continue;
            int owners = 0, sharing = 0;
            VoiceEvent? own = null, partner = null;
            foreach (var v in allVoices)
            {
                bool owns = false, shares = false;
                foreach (var e in v)
                {
                    if (e.StartChronons == n.StartChronons && e.LengthChronons == n.LengthChronons && e.Pitch == n.Pitch)
                    { owns = true; if (own is null) own = e; else partner ??= e; }
                    else if (e.Pitch == n.Pitch && e.StartChronons <= n.StartChronons
                             && n.StartChronons < e.StartChronons + e.LengthChronons)
                    { shares = true; partner ??= e; }
                }
                if (owns) owners++;
                if (shares || (owns && owners > 1)) sharing++;
            }
            if (owners == 0 || sharing == 0) continue;   // not in the piece, or no unison
            if (d.CandidatePitches.Count == 1)
            {
                forced++;
                string key = $"{KindOf(own!.Value)} onto {(partner is { } p ? KindOf(p) : "?")}"
                    + (partner is { } q && q.StartChronons == n.StartChronons ? ", struck together" : ", onto a held tone");
                forcedKinds[key] = forcedKinds.GetValueOrDefault(key) + 1;
            }
            else if (d.CandidatePitches[0] == n.Pitch) first++;
            else later++;
        }
        return (forced, first, later, forcedKinds);
    }

    /// <summary>Counts one piece's unisons; the voices are given top to
    /// bottom in score order.</summary>
    private static UnisonCount CountUnisons(IReadOnlyList<IReadOnlyList<VoiceEvent>> topDown)
    {
        long quarter = (long)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        long end = topDown.Max(v => v.Count == 0 ? 0 : v.Max(e => e.StartChronons + e.LengthChronons));
        int beats = 0, any = 0, adjBoth = 0, adjUni = 0, nonBoth = 0, nonUni = 0;
        var pairBoth = new int[topDown.Count, topDown.Count];
        var pairUni = new int[topDown.Count, topDown.Count];
        var sounding = new int?[topDown.Count];
        for (long t = 0; t < end; t += quarter)
        {
            for (int v = 0; v < topDown.Count; v++)
            {
                sounding[v] = null;
                foreach (var e in topDown[v])
                    if (e.StartChronons <= t && t < e.StartChronons + e.LengthChronons) { sounding[v] = e.Pitch; break; }
            }
            var present = sounding.Where(p => p.HasValue).Select(p => p!.Value).ToList();
            if (present.Count < 2) continue;
            beats++;
            if (present.Distinct().Count() < present.Count) any++;
            for (int a = 0; a < topDown.Count; a++)
                for (int b = a + 1; b < topDown.Count; b++)
                {
                    if (sounding[a] is not int pa || sounding[b] is not int pb) continue;
                    bool same = pa == pb;
                    if (b == a + 1) { adjBoth++; if (same) adjUni++; }
                    else { nonBoth++; if (same) nonUni++; }
                    pairBoth[a, b]++; if (same) pairUni[a, b]++;
                }
        }
        return new UnisonCount(beats, any, adjBoth, adjUni, nonBoth, nonUni, pairBoth, pairUni);
    }

    /// <summary>The median and the values at the 10th … 90th percentile
    /// (nearest rank), the way the corpus report prints a decile row.</summary>

    private static string MedDec(IEnumerable<double> xs)
    {
        var s = xs.OrderBy(x => x).ToList();
        if (s.Count == 0) return "—";
        var d = Enumerable.Range(1, 9).Select(k => s[Math.Clamp((int)Math.Ceiling(k / 10.0 * s.Count) - 1, 0, s.Count - 1)]);
        return $"{Med(s):0.#} [{string.Join(" ", d.Select(v => v.ToString("0")))}]";
    }

    /// <summary>One voice of one piece: its corpus position by place, the
    /// window the search was given, that window's lowest and highest pitch
    /// of the mode, and the compass the voice wrote.</summary>
    private sealed record WindowRow(MultiVoiceComposer.PartPosition Position,
        int WinLow, int WinHigh, int ModeLow, int ModeHigh, int Low, int High);

    /// <summary>The window rows of one solved piece. The free slots are
    /// matched to the written voices by side and stack; the Cantus voice's
    /// slot (above, stack 0) is the piece's Cantus line.</summary>
    private static List<WindowRow> WindowRowsOf(IReadOnlyList<FreeVoiceSlotSpec> slots,
        IReadOnlyList<(bool Above, int StackIndex, IReadOnlyList<VoiceEvent> Events)> voices,
        IReadOnlyList<VoiceEvent> cantusLine, ModeContext mode)
    {
        var positions = MultiVoiceComposer.PartPositionsByPlace(slots.Select(s => (s.Above, s.StackIndex)).ToList());
        bool InMode(int p) => mode.PitchClasses.Contains(((p % 12) + 12) % 12);
        var rows = new List<WindowRow>();
        for (int s = 0; s < slots.Count; s++)
        {
            var slot = slots[s];
            var events = slot.Above && slot.StackIndex == 0 ? cantusLine
                : voices.FirstOrDefault(v => v.Above == slot.Above && v.StackIndex == slot.StackIndex).Events;
            if (events is null || events.Count == 0) continue;
            int lo = slot.Window.Lowest, hi = slot.Window.Highest;
            int modeLo = lo, modeHi = hi;
            while (modeLo < hi && !InMode(modeLo)) modeLo++;
            while (modeHi > lo && !InMode(modeHi)) modeHi--;
            rows.Add(new WindowRow(positions[s], lo, hi, modeLo, modeHi,
                events.Min(e => e.Pitch), events.Max(e => e.Pitch)));
        }
        return rows;
    }

    private static readonly string[] Names ={ "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
    private static string NoteName(int midi) => $"{Names[((midi % 12) + 12) % 12]}{midi / 12 - 1}";

    /// <summary>§21d's row for the pieces' mode: the lowest note's median and
    /// 10th percentile, or the highest note's median and 90th.</summary>
    private static string FinalCorpus(List<MovementRow> rows, MultiVoiceComposer.PartPosition position, bool low)
    {
        var modes = rows.Select(m => m.Mode).Distinct().ToList();
        if (modes.Count != 1) return "mixed modes";
        var c = MultiVoiceComposer.FinalRelativeCompassOf(modes[0], position);
        return low ? $"{modes[0]} med {c.Low}, p10 {c.LowP10}" : $"{modes[0]} med {c.High}, p90 {c.HighP90}";
    }

    /// <summary>The corpus commissioner, keeping the chant it supplied.</summary>
    private sealed class RecordingCommissioner : ICantusFirmusCommissioner
    {
        private readonly GregorianCantusFirmusCommissioner _inner = new();
        public Zylafaun.Models.Resources.Melodies.MelodyAsset? Last { get; private set; }

        public Zylafaun.Models.Resources.Melodies.MelodyAsset? Commission(
            ModeContext mode, ContrapuntalCapabilities capabilities, long seed)
            => Last = _inner.Commission(mode, capabilities, seed);
    }
}
