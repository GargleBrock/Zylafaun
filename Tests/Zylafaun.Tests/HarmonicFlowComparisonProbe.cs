using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Analysis.Cogency;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Designs;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using HC = SonoritySequence.HarmonicCogency;
using PA = PalestrinaAnalysis;
using RT = SonoritySequence.RootTrace;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (HARMONIC_FLOW_COMPARE_OUT set), his order 2026-11-19 on the
/// Harmonic Flow thread: "Create 50 Palestrina-style compositions using the current version
/// of the Counterpoint agent. Run the analyzer on all of them. Then run the analyzer on the
/// Palestrina corpus that we have. Then compare the results."
///
/// The Late Renaissance polyphony preset is deployed headlessly over seeds 1.. until
/// HARMONIC_FLOW_COMPARE_PIECES (default 50) have solved (HARMONIC_FLOW_COMPARE_SEEDS seeds
/// tried, default 72; _SECONDS per piece, default 120; _THREADS at once, default 32), each
/// solved piece written as a .zycomp into HARMONIC_FLOW_COMPARE_SAVE (when set) and read
/// exactly as the Harmonic Flow Analysis window reads a composition
/// (HarmonicCogencyService.BuildMovement, then the shared root trace, obligations and
/// scoring). HARMONIC_FLOW_COMPARE_REUSE=1 reads the pieces already in that folder
/// instead of composing them again. Every movement of the corpus under
/// HARMONIC_FLOW_COMPARE_CORPUS goes through the same calls, with no cadence anchors, as
/// the window would read it.
///
/// The shipped expectation tables were trained on the corpus, so the corpus scored against
/// them is scored on what the tables have already seen. Beside those figures the corpus is
/// therefore also scored HELD OUT: ten folds by movement, each fold scored against tables
/// built from the other nine. Our pieces were never in the tables; the held-out corpus
/// figures are the like-for-like ones.
/// </summary>
public class HarmonicFlowComparisonProbe
{
    /// <summary>One traced root event, in crotchets, with both scorings where they differ.</summary>
    private sealed class Ev
    {
        public double StartQ, DurQ;
        public int Deg, RootPc, Stretch, IdxInStretch, EventsToClose, Decile, HRootPc, Index;
        public string Quality = "", Position = "", Kind = "", DissonanceReleaseKind = "";
        public bool FifthPresent, DissonanceRelease;
        public double Weight, HStrength;
        public double SF = double.NaN, SR = double.NaN, R = double.NaN, SIntra = double.NaN;
        // The corpus scored held out; for our pieces the same as the three above.
        public double SFh = double.NaN, SRh = double.NaN, Rh = double.NaN;
        // The root's move into this event from the one before it in the same stretch,
        // folded to -5..+6 semitones; int.MinValue at a stretch's first event.
        public int MoveIn = int.MinValue;
        // The root stands on a degree the corpus seldom uses in this mode; and whether
        // this event or either of the two before it in the stretch does.
        public bool RareOwn, RareNear;
        public double Fit => HC.FitBits(SFh);
    }

    private sealed class Piece
    {
        public string Name = "", Mode = "";
        public int FinalPc, Voices;
        public double SoundingQ, RootlessQ, LengthQ;
        public List<Ev> Events = new();
        public List<HC.Row> Rows = new();
        public int Fold = -1;
        // Ours only: the mode the window would read, the closing sonority low to high,
        // its lowest pitch class, and the piece's counts of B flats and B naturals.
        public string WindowReading = "", Closing = "";
        /// <summary>The last sonority's third above its lowest tone: major, minor or none.</summary>
        public string ClosingThird = "";
        public int ClosingLowestPc = -1, BFlats, BNaturals;
        /// <summary>Note time sung on each semitone above the final, in crotchets, all voices.</summary>
        public double[] NoteTime = new double[12];
    }

    private static readonly string[] SixModes = { "Aeolian", "Dorian", "Ionian", "Lydian", "Mixolydian", "Phrygian" };

    /// <summary>The seed this thread is composing, for the C146 trace lines.</summary>
    [ThreadStatic] private static int s_traceSeed;
    private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";
    private static int EnvInt(string name, int fallback)
        => int.TryParse(Env(name), out int v) && v > 0 ? v : fallback;
    private static double EnvDouble(string name)
        => double.TryParse(Env(name), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    [Fact]
    public void CompareGeneratedWithCorpus()
    {
        string outPath = Env("HARMONIC_FLOW_COMPARE_OUT");
        if (outPath.Length == 0) return; // by-hand probe: suite self-skip
        string corpusRoot = Env("HARMONIC_FLOW_COMPARE_CORPUS");
        string saveDir = Env("HARMONIC_FLOW_COMPARE_SAVE");
        bool reuse = Env("HARMONIC_FLOW_COMPARE_REUSE") == "1" && saveDir.Length > 0;
        int wanted = EnvInt("HARMONIC_FLOW_COMPARE_PIECES", 50);
        int seedCount = EnvInt("HARMONIC_FLOW_COMPARE_SEEDS", 72);
        int firstSeed = EnvInt("HARMONIC_FLOW_COMPARE_FIRSTSEED", 1);
        int limitSeconds = EnvInt("HARMONIC_FLOW_COMPARE_SECONDS", 120);
        int threads = EnvInt("HARMONIC_FLOW_COMPARE_THREADS", 32);

        var svc = typeof(HarmonicCogencyService);
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        svc.GetMethod("EnsureClassingConfigured", Any)!.Invoke(null, null);
        var build = svc.GetMethod("BuildMovement", Any)!;

        // ── ours: compose, or read back what an earlier run composed ───────
        var compositions = new List<(string Name, Composition Comp)>();
        var failures = new List<string>();
        string composedLine;
        int solvedCount = -1;
        // The settings of the endings, the bass and B flat are the Late Renaissance polyphony style's
        // since rulings C143 to C145 (2026-11-19). The switches a run may name:
        //   HARMONIC_FLOW_TRIAL_BEFORE=1      the agent as it stood before those rulings
        //   HARMONIC_FLOW_TRIAL_THIRDBASS=n   in place of the style's price on the third in the lowest voice
        //   HARMONIC_FLOW_TRIAL_FORM=n        in place of the style's price per bit on either form of B
        //   HARMONIC_FLOW_TRIAL_THIRDRATE=n   in place of his share of last sonorities with a major third
        //   HARMONIC_FLOW_TRIAL_ROOTMOVE=n    the price per bit on the rarer kinds of root move (a trial)
        //   HARMONIC_FLOW_TRIAL_ROOTTABLE=1   that price weighed by the window's own Dorian tables
        //   HARMONIC_FLOW_TRIAL_BASSWAYS=off  the lowest voice from the fifth into the last sonority, as before C146
        //   HARMONIC_FLOW_TRIAL_BASSOCTAVE=before  the lowest voice closing an octave under the chant's final, as before C146
        // _LASTFINAL, _MAJORTHIRD and _FLAT named the trials before they were built in; they
        // still label a set composed then and read back, and are refused when composing.
        bool legacyNamed = Env("HARMONIC_FLOW_TRIAL_LASTFINAL").Length > 0 || Env("HARMONIC_FLOW_TRIAL_MAJORTHIRD").Length > 0
            || Env("HARMONIC_FLOW_TRIAL_FLAT").Length > 0;
        if (legacyNamed && !reuse)
            throw new InvalidOperationException("HARMONIC_FLOW_TRIAL_LASTFINAL, _MAJORTHIRD and _FLAT are retired: the style holds those settings now (rulings C143 to C145).");
        bool before = Env("HARMONIC_FLOW_TRIAL_BEFORE") == "1";
        string trialLine = legacyNamed
            ? string.Join(", ", new[]
                {
                    Env("HARMONIC_FLOW_TRIAL_LASTFINAL") == "1" ? "the last point always closes on the final" : "",
                    Env("HARMONIC_FLOW_TRIAL_MAJORTHIRD") == "1" ? "the major third at the piece's last close" + (EnvDouble("HARMONIC_FLOW_TRIAL_THIRDRATE") > 0 ? $" (asked of {100 * EnvDouble("HARMONIC_FLOW_TRIAL_THIRDRATE"):0}% of pieces)" : "") : "",
                    EnvDouble("HARMONIC_FLOW_TRIAL_THIRDBASS") > 0 ? $"a price of {EnvDouble("HARMONIC_FLOW_TRIAL_THIRDBASS"):0.##} on the third in the lowest voice" : "",
                    EnvDouble("HARMONIC_FLOW_TRIAL_FLAT") > 0 ? $"a price of {EnvDouble("HARMONIC_FLOW_TRIAL_FLAT"):0.##} on the flat form of a two-form degree" : "",
                    EnvDouble("HARMONIC_FLOW_TRIAL_FORM") > 0 ? $"a price of {EnvDouble("HARMONIC_FLOW_TRIAL_FORM"):0.##} per bit on either form of a two-form degree, by how rare that form is in his movements of the mode" : "",
                    EnvDouble("HARMONIC_FLOW_TRIAL_ROOTMOVE") > 0 ? $"a price of {EnvDouble("HARMONIC_FLOW_TRIAL_ROOTMOVE"):0.##} per bit on the rarer root moves{(Env("HARMONIC_FLOW_TRIAL_ROOTTABLE") == "1" ? " (weighed by his own Dorian expectations, the window's tables)" : "")}" : "",
                }.Where(s => s.Length > 0))
            : string.Join(", ", new[]
                {
                    before ? "the agent as it stood before rulings C143 to C146" : "the Late Renaissance polyphony style as it stands (rulings C143 to C146: the endings, the bass, B flat by mode, the lowest voice's ways into the last sonority)",
                    !before && Env("HARMONIC_FLOW_TRIAL_BASSWAYS") == "off" ? "the lowest voice from the fifth into the last sonority, as before C146" : "",
                    !before && Env("HARMONIC_FLOW_TRIAL_BASSOCTAVE") == "before" ? "the lowest voice closing an octave under the chant's final, as before C146" : "",
                    Env("HARMONIC_FLOW_TRIAL_THIRDBASS").Length > 0 ? $"the price on the third in the lowest voice set to {EnvDouble("HARMONIC_FLOW_TRIAL_THIRDBASS"):0.##}" : "",
                    Env("HARMONIC_FLOW_TRIAL_FORM").Length > 0 ? $"the price per bit on either form of B set to {EnvDouble("HARMONIC_FLOW_TRIAL_FORM"):0.##}" : "",
                    Env("HARMONIC_FLOW_TRIAL_THIRDRATE").Length > 0 ? $"the major third asked of {100 * EnvDouble("HARMONIC_FLOW_TRIAL_THIRDRATE"):0}% of last sonorities" : "",
                    EnvDouble("HARMONIC_FLOW_TRIAL_ROOTMOVE") > 0 ? $"a price of {EnvDouble("HARMONIC_FLOW_TRIAL_ROOTMOVE"):0.##} per bit on the rarer root moves{(Env("HARMONIC_FLOW_TRIAL_ROOTTABLE") == "1" ? " (weighed by his own Dorian expectations, the window's tables)" : "")}" : "",
                }.Where(s => s.Length > 0));
        if (trialLine.Length == 0) trialLine = "none (the agent as it stood)";
        if (reuse)
        {
            foreach (var file in Directory.GetFiles(saveDir, "ours-seed-*.zycomp").OrderBy(f => f, StringComparer.Ordinal))
            {
                var (comp, _) = Zylafaun.Services.Serialization.CompositionFileService.Load(file);
                compositions.Add(("seed " + int.Parse(Path.GetFileNameWithoutExtension(file)[^3..]), comp));
            }
            composedLine = $"the {compositions.Count} pieces an earlier run of this probe composed and saved (Late Renaissance polyphony, 2 voices above and 1 below the Cantus line, four voices), read back from their files";
        }
        else
        {
            var agent = GeneratedConsonantFourthProbe.MakeAgent(2, 1);
            var solved = new Composition?[seedCount];
            var failed = new string?[seedCount];
            // HARMONIC_FLOW_COMPARE_AGENTMODE asks the agent for another mode on its
            // untransposed final (Phrygian on E, Lydian on F, Mixolydian on G); unset =
            // none asked, the agent's default, Dorian on D.
            ChantModeSignature? askedMode = Env("HARMONIC_FLOW_COMPARE_AGENTMODE") switch
            {
                "Dorian" => new(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic),
                "Phrygian" => new(2, 0, ChantMode.Phrygian, ModeAmbitus.Authentic),
                "Lydian" => new(3, 0, ChantMode.Lydian, ModeAmbitus.Authentic),
                "Mixolydian" => new(4, 0, ChantMode.Mixolydian, ModeAmbitus.Authentic),
                _ => null,
            };
            // The switches (see the list above the trial line): unset = the style's own values.
            if (before)
            {
                MultiVoiceComposer.ProbeFormOptions = Zylafaun.Services.Generators.Counterpoint.Form
                    .FormPlannerOptions.PracticeDefault;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastSonorityMajorThirdShare = -1;
                JointVoiceSearchEngine.ProbeLastSonorityOtherTonesRefused = false;
                JointVoiceSearchEngine.ProbeThirdInBassPrice = 0;
                JointVoiceSearchEngine.ProbeFormPricePerBit = 0;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassWaysOff = true;
            }
            if (Env("HARMONIC_FLOW_TRIAL_BASSWAYS") == "off")
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassWaysOff = true;
            if (Env("HARMONIC_FLOW_TRIAL_BASSOCTAVE") == "before")
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassOctaveAsBefore = true;
            if (Env("HARMONIC_FLOW_TRIAL_NOTHIRDAPPROACH") == "1")
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeNoPlagalThirdApproach = true;
            // C74 second and third amendments (2026-11-20): before = the future-pin gate as
            // before both (the interval upside down under a planned tone, a fourth refused);
            // refused = the second amendment alone (the interval right, a fourth refused).
            JointVoiceSearchEngine.ProbeFuturePinAsBefore = Env("HARMONIC_FLOW_TRIAL_FUTUREPIN") == "before";
            JointVoiceSearchEngine.ProbeFuturePinFourthRefused = Env("HARMONIC_FLOW_TRIAL_FUTUREPIN") == "refused";
            // byvoice (a trial): a fourth refused only where its lower tone is the lowest voice's.
            JointVoiceSearchEngine.ProbeFuturePinFourthByVoice = Env("HARMONIC_FLOW_TRIAL_FUTUREPIN") == "byvoice";
            // C146 first amendment: the fallbacks of the last close off; the third's approach as before it.
            if (Env("HARMONIC_FLOW_TRIAL_NOFALLBACKS") == "1")
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeNoLastCloseFallbacks = true;
            if (Env("HARMONIC_FLOW_TRIAL_THIRDAPPROACHBEFORE") == "1")
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastThirdApproachAsBefore = true;
            // C150 (2026-11-21): HARMONIC_FLOW_TRIAL_LASTCLOSE=lowest-voice-first writes the last
            // close by that procedure whatever the style's table names for the mode (the before
            // side); HARMONIC_FLOW_TRIAL_BINDING=n stands in place of the count of refusals at
            // which a binding planned tone is given up, "off" = the third's plan not binding.
            Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastCloseLowestVoiceFirst
                = Env("HARMONIC_FLOW_TRIAL_LASTCLOSE") == "lowest-voice-first";
            Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastThirdNotBinding
                = Env("HARMONIC_FLOW_TRIAL_BINDING") == "off";
            JointVoiceSearchEngine.ProbeBindingPinFailureLimit
                = Env("HARMONIC_FLOW_TRIAL_BINDING") is { Length: > 0 } binding && binding != "off" ? int.Parse(binding) : 0;
            // Ruling C151 (2026-11-21, the seed incremented from the failure point): the standing
            // behaviour is the notes drawn anew for half the increments, then the plans as well.
            // HARMONIC_FLOW_TRIAL_SEEDINCREMENT = off (no increments, the behaviour before the ruling)
            // | notes (the notes alone at every increment) | plans (the plans as well at every
            // increment); _LIMIT = the increments one piece may take (8); _BACK = how many phrases
            // before the one where the search laboured the kept music ends (0).
            MultiVoiceComposer.ProbeSeedIncrementManner = Env("HARMONIC_FLOW_TRIAL_SEEDINCREMENT") switch
            {
                "off" => MultiVoiceComposer.SeedIncrementManner.None,
                "notes" => MultiVoiceComposer.SeedIncrementManner.NotesAlone,
                "plans" => MultiVoiceComposer.SeedIncrementManner.PlansAsWell,
                _ => (MultiVoiceComposer.SeedIncrementManner?)null,
            };
            MultiVoiceComposer.ProbeSeedIncrementLimit = EnvInt("HARMONIC_FLOW_TRIAL_SEEDINCREMENT_LIMIT", 0);
            MultiVoiceComposer.ProbeSeedIncrementBackPhrases = EnvInt("HARMONIC_FLOW_TRIAL_SEEDINCREMENT_BACK", 0);
            // C135 first amendment (2026-11-21 evening, the seeds no increment finished): a phrase
            // longer than 10 bars is allowed work in proportion to its length.
            // HARMONIC_FLOW_TRIAL_PHRASELENGTH = off (every phrase the same allowance, the state
            // before the amendment) | n (in place of the 10 bars); HARMONIC_FLOW_TRIAL_PHRASEBUDGET=x
            // multiplies every phrase's allowance by x.
            JointVoiceSearchEngine.ProbePhraseBudgetScale = EnvDouble("HARMONIC_FLOW_TRIAL_PHRASEBUDGET") is > 0 and var budgetScale ? budgetScale : 1.0;
            JointVoiceSearchEngine.ProbePlacementsPerPhraseUpToBars = Env("HARMONIC_FLOW_TRIAL_PHRASELENGTH") switch
            {
                "off" => 0,
                { Length: > 0 } upTo => double.Parse(upTo, CultureInfo.InvariantCulture),
                _ => null,
            };
            // HARMONIC_FLOW_TRIAL_WAYS = fifth | fifth-rises | fourth | fourth-falls | step: the lowest
            // voice comes to the last sonority that one way in every piece (his Phrygian shares of
            // the third and of its approach otherwise), to learn which way a seed can be closed.
            {
                var phrygian = Zylafaun.Services.Generators.Counterpoint.PalestrinaLastBassWays.Phrygian;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassWays = Env("HARMONIC_FLOW_TRIAL_WAYS") switch
                {
                    "fifth" => phrygian with { FromTheFifth = 1, FromTheFourth = 0, ByStepFromAbove = 0, FifthFalls = 1 },
                    "fifth-rises" => phrygian with { FromTheFifth = 1, FromTheFourth = 0, ByStepFromAbove = 0, FifthFalls = 0 },
                    "fourth" => phrygian with { FromTheFifth = 0, FromTheFourth = 1, ByStepFromAbove = 0, FourthRisesAFifth = 1 },
                    "fourth-falls" => phrygian with { FromTheFifth = 0, FromTheFourth = 1, ByStepFromAbove = 0, FourthRisesAFifth = 0 },
                    "step" => phrygian with { FromTheFifth = 0, FromTheFourth = 0, ByStepFromAbove = 1 },
                    _ => null,
                };
            }
            var writingsTrace = new System.Collections.Concurrent.ConcurrentQueue<string>();
            bool traceWritings = Env("HARMONIC_FLOW_WRITINGS_OUT").Length > 0;
            var deadEnds = new System.Collections.Concurrent.ConcurrentQueue<string>();
            string deadEndsOut = Env("HARMONIC_FLOW_DEADENDS_OUT");
            var requests = new System.Collections.Concurrent.ConcurrentQueue<string>();
            string requestsOut = Env("HARMONIC_FLOW_REQUEST_OUT");
            var decisionTrace = new System.Collections.Concurrent.ConcurrentQueue<string>();
            string decisionsOut = Env("HARMONIC_FLOW_DECISIONS_OUT");
            var bassTrace = new System.Collections.Concurrent.ConcurrentQueue<string>();
            if (Env("HARMONIC_FLOW_BASSTRACE_OUT").Length > 0)
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassTrace = s => bassTrace.Enqueue($"seed {s_traceSeed}: {s}");
            var pinTrace = new System.Collections.Concurrent.ConcurrentQueue<string>();
            if (Env("HARMONIC_FLOW_PINTRACE_OUT").Length > 0)
                JointVoiceSearchEngine.ProbeLastPhrasePinRefusals = s => pinTrace.Enqueue($"seed {s_traceSeed}: {s}");
            if (Env("HARMONIC_FLOW_TRIAL_THIRDBASS").Length > 0)
                JointVoiceSearchEngine.ProbeThirdInBassPrice = EnvDouble("HARMONIC_FLOW_TRIAL_THIRDBASS");
            if (Env("HARMONIC_FLOW_TRIAL_FORM").Length > 0)
                JointVoiceSearchEngine.ProbeFormPricePerBit = EnvDouble("HARMONIC_FLOW_TRIAL_FORM");
            if (Env("HARMONIC_FLOW_TRIAL_THIRDRATE").Length > 0)
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastSonorityMajorThirdShare
                    = EnvDouble("HARMONIC_FLOW_TRIAL_THIRDRATE");
            JointVoiceSearchEngine.ProbeRootMovePricePerBit = EnvDouble("HARMONIC_FLOW_TRIAL_ROOTMOVE");
            if (Env("HARMONIC_FLOW_TRIAL_ROOTTABLE") == "1")
            {
                // His own expectations for the piece's mode, as the window holds them: the surprisal of a
                // root degree after the two before it, from the shipped corpus tables.
                var tables = HC.TrigramModel.FromShipped();
                var bits = new double[12, 12, 12];
                for (int a = 0; a < 12; a++)
                    for (int b = 0; b < 12; b++)
                        for (int v = 0; v < 12; v++)
                            bits[a, b, v] = -Math.Log2(tables.P3("Dorian", a, b, v));
                JointVoiceSearchEngine.ProbeRootSurprisalBits = (a, b, v) => a < 0 ? 0 : bits[a, b, v];
            }
            try
            {
            System.Threading.Tasks.Parallel.For(firstSeed, firstSeed + seedCount,
                new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = threads },
                i =>
                {
                    try
                    {
                        s_traceSeed = i;
                        // [ThreadStatic] in the composer: set on this worker's thread.
                        int seedHere = i;
                        Zylafaun.Services.Composing.MultiVoiceComposer.ProbeLastCloseWritings = traceWritings
                            ? s => { writingsTrace.Enqueue($"seed {seedHere}: {s}"); if (deadEndsOut.Length > 0) deadEnds.Enqueue($"seed {seedHere}: WRITTEN AGAIN: {s}"); } : null;
                        MultiVoiceComposer.ProbeSeedIncrementTrace = traceWritings
                            ? s => writingsTrace.Enqueue($"seed {seedHere}: seed increment: {s}") : null;
                        // The trace of why a seed cannot be closed (2026-11-21): HARMONIC_FLOW_DEADENDS_OUT
                        // writes every dead end the search builds, in order — the voice and place where
                        // backtracking ran out, the cause, and where that phase laboured, with its
                        // commonest refusals and the pitches refused.
                        if (deadEndsOut.Length > 0)
                        {
                            long wholeNote = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                            static string Tone(int p) => new[] { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" }[((p % 12) + 12) % 12] + (p / 12 - 1);
                            JointVoiceSearchEngine.ProbeDeadEnd = d => deadEnds.Enqueue(
                                $"seed {seedHere}: ended at {d.VoiceName} bar {d.OnsetChronons / wholeNote + 1} phrase {d.PhraseIndex} ({d.Cause}; "
                                + $"{(d.RequiresOuterRevision ? "voices already stood" : "no voice stood yet")}; deepest phrase {d.DeepestPhraseReached}); "
                                + (d.HotSpot is not { } h ? "no place of labour"
                                    : $"laboured at {h.VoiceName} bar {h.Bar} beat {h.Beat:0.##} phrase {h.Phrase}, {h.EmptyArrivals} of {h.TotalEmptyArrivals} arrivals with nothing to sing: "
                                      + string.Join("; ", h.Refusals.OrderByDescending(r => r.Count).Take(7).Select(r =>
                                          $"{r.Reason}{(r.PartnerName is null ? "" : " against " + r.PartnerName)} x{r.Count} [{string.Join(" ", r.Pitches.Distinct().OrderBy(p => p).Take(9).Select(Tone))}]"))));
                        }
                        // The seeds no increment finishes (2026-11-21 evening): HARMONIC_FLOW_REQUEST_OUT
                        // writes every request the composer hands the search, in order — the phrases in
                        // bars, each given voice's notes phrase by phrase, each free voice's window, and
                        // the planned closes and points of imitation with their planned tones.
                        if (requestsOut.Length > 0)
                        {
                            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                            static string T(int p) => new[] { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" }[((p % 12) + 12) % 12] + (p / 12 - 1);
                            string Bar(long c) => $"{c / whole + 1}" + (c % whole == 0 ? "" : $"+{(double)(c % whole) / whole:0.##}");
                            int writing = 0;
                            MultiVoiceComposer.ProbeRequestBuilt = req =>
                            {
                                writing++;
                                var sb = new StringBuilder();
                                sb.AppendLine($"seed {seedHere}: REQUEST {writing} (seed {req.Seed}, increment {req.SeedIncrement}): {req.Phrases.Count} phrases: "
                                    + string.Join(", ", req.Phrases.Select((p, k) => $"{k} bars {Bar((long)p.Start)}-{Bar((long)p.End)} ({(double)(p.End - p.Start) / whole:0.##} bars)")));
                                foreach (var fv in req.FixedVoices)
                                {
                                    sb.AppendLine($"seed {seedHere}:   given {fv.Name}{(fv.Sounding ? "" : " (silent)")}{(fv.JudgePairwise ? "" : " (not judged pairwise)")}, {fv.Events.Count} notes, range {(fv.Events.Count == 0 ? "-" : T(fv.Events.Min(e => e.Pitch)) + "-" + T(fv.Events.Max(e => e.Pitch)))}");
                                    for (int k = 0; k < req.Phrases.Count; k++)
                                    {
                                        var (s0, e0) = req.Phrases[k];
                                        var inPhrase = fv.Events.Select((e, gi) => (e, gi)).Where(x => x.e.StartChronons >= (long)s0 && x.e.StartChronons < (long)e0).ToList();
                                        sb.AppendLine($"seed {seedHere}:     phrase {k}: " + string.Join(" ", inPhrase.Select(x => $"{x.gi}:{T(x.e.Pitch)}" + (x.e.LengthChronons == whole / 2 ? "" : $"/{(double)x.e.LengthChronons / whole:0.##}"))));
                                    }
                                }
                                foreach (var fs in req.FreeSlots)
                                    sb.AppendLine($"seed {seedHere}:   free {fs.Name} ({(fs.Above ? "above" : "below")} {fs.StackIndex}), window {T(fs.Window.Lowest)}-{T(fs.Window.Highest)}, {fs.Species}");
                                foreach (var cp in req.CadencePlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanEntry>())
                                    sb.AppendLine($"seed {seedHere}:   close phrase {cp.Phrase} {cp.Grade} on {T(cp.ClosingTone)}: " + string.Join("; ", cp.Voices.Select(v =>
                                        $"slot {v.Slot} {v.Role} {v.Device}{(v.Binding ? " binding" : "")} [{string.Join(" ", v.Pins.Select(p => $"{p.GivenIndex}.{p.AttackOrdinal}={T(p.Pitch)}"))}]")));
                                foreach (var ip in req.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
                                    sb.AppendLine($"seed {seedHere}:   imitation phrase {ip.Phrase} from given {ip.FirstGivenIndex}: " + string.Join("; ", ip.Entries.Select(en =>
                                        $"slot {en.Slot} at given {en.EntryGivenIndex}{(en.PreStatement ? " pre-statement" : "")} [{string.Join(" ", en.Pins.Select(p => $"{p.GivenIndex}.{p.AttackOrdinal}={T(p.Pitch)}"))}]")));
                                foreach (var sp in req.SeamPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Texture.SeamPlanEntry>())
                                    sb.AppendLine($"seed {seedHere}:   seam {sp.Boundary}: gap {Bar(sp.GapStartChronons)}-{Bar(sp.GapEndChronons)}, {sp.Bridges.Count} bridges, resting slots [{string.Join(" ", sp.RestingSlots)}]{(sp.Evasion is null ? "" : ", evaded")}");
                                requests.Enqueue(sb.ToString().TrimEnd());
                            };
                        }
                        // The Phrygian third's trace (2026-11-20): HARMONIC_FLOW_DECISIONS_OUT with
                        // HARMONIC_FLOW_DECISIONS_BARS = "fromBar,toBar" writes every decision of the
                        // search whose note starts in those bars (run one seed at a time).
                        if (decisionsOut.Length > 0 && Env("HARMONIC_FLOW_DECISIONS_BARS").Split(',') is [var fromBar, var toBar])
                        {
                            long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                            JointVoiceSearchEngine.ProbeDecisionTraceFrom = (long.Parse(fromBar) - 1) * whole;
                            JointVoiceSearchEngine.ProbeDecisionTraceTo = long.Parse(toBar) * whole;
                            JointVoiceSearchEngine.ProbeDecisionTrace = line => decisionTrace.Enqueue($"seed {seedHere}: {line}");
                            MultiVoiceComposer.ProbeCloseWrittenAgain = line => decisionTrace.Enqueue($"seed {seedHere}: W {line}");
                        }
                        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
                            new CounterpointRequest(agent, i,
                                Mode: askedMode,
                                Commissioner: new GregorianCantusFirmusCommissioner(),
                                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(limitSeconds), _ => false),
                                CaptureAnnotations: false));
                        if (!result.Success || result.Assembled is null)
                        {
                            failed[i - firstSeed] = result.DeadEnd?.Cause.ToString() ?? "failed";
                            return;
                        }
                        solved[i - firstSeed] = result.Assembled.Composition;
                        // C147: the pieces whose last chord was written with a rule lifted
                        // (the ones the user would be asked about).
                        if (traceWritings && result.Piece?.LastChordLapse is { } lapse)
                            writingsTrace.Enqueue($"seed {seedHere}: lapse: {lapse}");
                    }
                    catch (Exception ex)
                    {
                        failed[i - firstSeed] = ex.GetType().Name + ": " + ex.Message;
                    }
                    finally
                    {
                        JointVoiceSearchEngine.ProbeDecisionTrace = null;
                        JointVoiceSearchEngine.ProbeDeadEnd = null;
                        MultiVoiceComposer.ProbeRequestBuilt = null;
                        MultiVoiceComposer.ProbeCloseWrittenAgain = null;
                        MultiVoiceComposer.ProbeSeedIncrementTrace = null;
                    }
                });
            }
            finally
            {
                if (decisionsOut.Length > 0)
                    File.WriteAllLines(decisionsOut, decisionTrace);
                if (deadEndsOut.Length > 0)
                    File.WriteAllLines(deadEndsOut, deadEnds);
                if (requestsOut.Length > 0)
                    File.WriteAllLines(requestsOut, requests);
                MultiVoiceComposer.ProbeFormOptions = null;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastSonorityMajorThirdShare = null;
                JointVoiceSearchEngine.ProbeLastSonorityOtherTonesRefused = null;
                JointVoiceSearchEngine.ProbeThirdInBassPrice = null;
                JointVoiceSearchEngine.ProbeFormPricePerBit = null;
                JointVoiceSearchEngine.ProbeRootMovePricePerBit = 0;
                JointVoiceSearchEngine.ProbeRootSurprisalBits = null;
                JointVoiceSearchEngine.ProbeFuturePinAsBefore = false;
                JointVoiceSearchEngine.ProbeFuturePinFourthRefused = false;
                JointVoiceSearchEngine.ProbeFuturePinFourthByVoice = false;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassWaysOff = false;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassTrace = null;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassOctaveAsBefore = false;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeNoPlagalThirdApproach = false;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeNoLastCloseFallbacks = false;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastThirdApproachAsBefore = false;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastCloseLowestVoiceFirst = false;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastThirdNotBinding = false;
                Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassWays = null;
                JointVoiceSearchEngine.ProbeBindingPinFailureLimit = 0;
                MultiVoiceComposer.ProbeSeedIncrementManner = null;
                MultiVoiceComposer.ProbeSeedIncrementLimit = 0;
                MultiVoiceComposer.ProbeSeedIncrementBackPhrases = 0;
                JointVoiceSearchEngine.ProbePhraseBudgetScale = 1.0;
                JointVoiceSearchEngine.ProbePlacementsPerPhraseUpToBars = null;
                if (traceWritings)
                    File.WriteAllLines(Env("HARMONIC_FLOW_WRITINGS_OUT"), writingsTrace);
                if (Env("HARMONIC_FLOW_BASSTRACE_OUT").Length > 0)
                    File.WriteAllLines(Env("HARMONIC_FLOW_BASSTRACE_OUT"), bassTrace);
                JointVoiceSearchEngine.ProbeLastPhrasePinRefusals = null;
                if (Env("HARMONIC_FLOW_PINTRACE_OUT").Length > 0)
                    File.WriteAllLines(Env("HARMONIC_FLOW_PINTRACE_OUT"), pinTrace);
            }
            solvedCount = solved.Count(c => c != null);
            for (int s = 0; s < seedCount; s++)
            {
                if (failed[s] is { } why) failures.Add($"{s + firstSeed} ({why})");
                if (solved[s] is { } comp && compositions.Count < wanted) compositions.Add(($"seed {s + firstSeed}", comp));
            }
            composedLine = $"Late Renaissance polyphony, 2 voices above and 1 below the Cantus line (four voices), seeds {firstSeed} to {firstSeed + seedCount - 1} tried at {limitSeconds} s each, {threads} at once; "
                + $"{solved.Count(c => c != null)} solved, the first {compositions.Count} in seed order measured";
            if (saveDir.Length > 0)
            {
                Directory.CreateDirectory(saveDir);
                foreach (var old in Directory.GetFiles(saveDir, "ours-seed-*.zycomp")) File.Delete(old);
            }
        }

        // ── ours: measure ──────────────────────────────────────────────────
        var shipped = HC.TrigramModel.FromShipped();
        var ours = new List<Piece>();
        int serviceChecked = 0, serviceMismatch = 0;
        foreach (var (name, comp) in compositions)
        {
            // The mode the window would take: the agent's pieces declare no key, so the
            // window reads the final from the closing sonority's lowest tone and a flat
            // from B flats outnumbering B naturals. The mode the agent composed in is the
            // request's default modal home, Dorian on D (CounterpointRequest.DefaultModalHome).
            // HARMONIC_FLOW_COMPARE_MODE=window measures under the window's reading instead.
            var windowReading = HarmonicCogencyService.DetermineModeAndFinal(comp);
            // Since 2026-11-19 a piece carries the mode it was composed in, and that is
            // what is measured; a piece saved before then carries none and is Dorian on D.
            bool declaresMode = comp.Definition is { } definition
                && SixModes.Contains(definition.KeyMode, StringComparer.OrdinalIgnoreCase);
            (string Mode, int FinalPc)? mf = Env("HARMONIC_FLOW_COMPARE_MODE") == "window" || declaresMode
                ? windowReading
                : ("Dorian", CounterpointRequest.DefaultModalHome.Finalis % 12);
            if (mf is null) { failures.Add($"{name} (no mode determined)"); continue; }
            var channels = HarmonicCogencyService.DefaultChannelIndices(comp);
            var mov = (PA.Movement)build.Invoke(null, new object[] { comp, channels, mf.Value.Mode, mf.Value.FinalPc })!;
            var piece = Trace(mov, name);
            piece.WindowReading = windowReading is { } w
                ? $"{HarmonicCogencyService.ModeWithTransposition(w.Mode, w.FinalPc)} on {SonoritySequence.SkeletonBuilder.NameOfPc(w.FinalPc)}"
                : "none";
            {
                var notes = mov.Voices.SelectMany(v => v.Notes).ToList();
                long lastOn = notes.Max(n => n.OnTick);
                var closing = mov.Voices.Select(v => v.NoteAt(lastOn)).Where(n => n != null)
                    .Select(n => n!.Pitch).OrderBy(p => p).ToList();
                piece.Closing = string.Join(" ", closing.Select(p => SonoritySequence.SkeletonBuilder.NameOfPc(p % 12)));
                piece.ClosingLowestPc = closing.Count > 0 ? closing[0] % 12 : -1;
                piece.BFlats = notes.Count(n => n.Pitch % 12 == 10);
                piece.BNaturals = notes.Count(n => n.Pitch % 12 == 11);
            }
            HC.ScoreRows(piece.Rows, shipped);
            CopyScores(piece, heldOut: false);
            CopyScores(piece, heldOut: true);
            ours.Add(piece);

            // The window's own call, event for event, on the first five pieces.
            if (serviceChecked < 5)
            {
                serviceChecked++;
                var meas = HarmonicCogencyService.Measure(comp, channels, mf.Value.Mode, mf.Value.FinalPc);
                bool same = meas.Events.Count == piece.Rows.Count;
                for (int k = 0; same && k < piece.Rows.Count; k++)
                    same = meas.Events[k].Degree == piece.Rows[k].Deg
                        && (meas.Events[k].Prospect.Equals(piece.Rows[k].SF)
                            || (double.IsNaN(meas.Events[k].Prospect) && double.IsNaN(piece.Rows[k].SF)));
                if (!same) serviceMismatch++;
            }

            // HARMONIC_FLOW_COMPARE_RESAVE (with _REUSE=1): the pieces read back are saved again
            // into that folder under the same file names, each titled with its seed, the
            // _LABEL and its mode, so a set gathered from several runs can be told apart by ear.
            if (reuse && Env("HARMONIC_FLOW_COMPARE_RESAVE") is { Length: > 0 } resaveDir)
            {
                Directory.CreateDirectory(resaveDir);
                int number = int.Parse(name[5..]);
                string label = Env("HARMONIC_FLOW_COMPARE_LABEL");
                comp.Title = $"Ours {number:000}{(label.Length > 0 ? " " + label : "")}, {HarmonicCogencyService.ModeWithTransposition(mf.Value.Mode, mf.Value.FinalPc)} on {SonoritySequence.SkeletonBuilder.NameOfPc(mf.Value.FinalPc)}";
                Zylafaun.Services.Serialization.CompositionFileService.Save(
                    comp, Path.Combine(resaveDir, $"ours-seed-{number:000}.zycomp"),
                    storeDerivedAnnotations: false, storeGenerativeTree: false);
            }
            if (saveDir.Length > 0 && !reuse)
            {
                int seed = int.Parse(name[5..]);
                string label = Env("HARMONIC_FLOW_COMPARE_LABEL");
                comp.Title = $"Ours seed {seed:000}{(label.Length > 0 ? " " + label : "")}, {HarmonicCogencyService.ModeWithTransposition(mf.Value.Mode, mf.Value.FinalPc)} on {SonoritySequence.SkeletonBuilder.NameOfPc(mf.Value.FinalPc)}";
                Zylafaun.Services.Serialization.CompositionFileService.Save(
                    comp, Path.Combine(saveDir, $"ours-seed-{seed:000}.zycomp"),
                    storeDerivedAnnotations: false, storeGenerativeTree: false);
            }
        }

        // ── the corpus ─────────────────────────────────────────────────────
        var corpus = new List<Piece>();
        foreach (var mov in PA.CorpusLoader.LoadAll(corpusRoot).OrderBy(m => m.RelPath, StringComparer.Ordinal))
        {
            // The final, stamped as the corpus pass stamps it (RootTrace.Analyze).
            long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
            var closing = mov.Voices.Select(v => v.NoteAt(lastOn + 1)).Where(n => n != null)
                .Select(n => n!.Pitch).OrderBy(p => p).ToList();
            mov.FinalPc = closing.Count > 0 ? ((closing[0] % 12) + 12) % 12 : 0;
            var piece = Trace(mov, mov.RelPath);
            if (piece.Rows.Count == 0) continue;
            HC.ScoreRows(piece.Rows, shipped);
            CopyScores(piece, heldOut: false);
            corpus.Add(piece);
        }
        // Held out: ten folds by movement order.
        const int Folds = 10;
        var foldModels = new HC.TrigramModel[Folds];
        for (int f = 0; f < Folds; f++)
        {
            foldModels[f] = HC.TrigramModel.Build(corpus.Where((_, i) => i % Folds != f).Select(p => p.Rows));
            for (int i = f; i < corpus.Count; i += Folds)
            {
                corpus[i].Fold = f;
                HC.ScoreRows(corpus[i].Rows, foldModels[f]);
                CopyScores(corpus[i], heldOut: true);
            }
        }
        // The check on the tables: every corpus movement scored against tables rebuilt
        // from this pass's own rows, against the shipped tables' scores.
        double tableDrift = 0;
        {
            var rebuilt = HC.TrigramModel.Build(corpus.Select(p => p.Rows));
            foreach (var p in corpus)
            {
                HC.ScoreRows(p.Rows, rebuilt);
                for (int k = 0; k < p.Rows.Count; k++)
                    if (!double.IsNaN(p.Rows[k].SF))
                        tableDrift = Math.Max(tableDrift, Math.Abs(p.Rows[k].SF - p.Events[k].SF));
            }
        }

        // ── the sets compared ──────────────────────────────────────────────
        var four = corpus.Where(p => p.Voices == 4).ToList();
        var oursModes = ours.Select(p => p.Mode).Distinct().OrderBy(m => m, StringComparer.Ordinal).ToList();
        // The four-voice corpus movements thinned to our mix of modes: as many as the
        // scarcest mode allows, each mode's movements taken evenly through its path order.
        var matched = new List<Piece>();
        {
            var share = oursModes.ToDictionary(m => m, m => ours.Count(p => p.Mode == m) / (double)ours.Count);
            double total = share.Min(kv => four.Count(p => p.Mode == kv.Key) / kv.Value);
            foreach (var (mode, s) in share)
            {
                var pool = four.Where(p => p.Mode == mode).ToList();
                int take = Math.Min(pool.Count, Math.Max(1, (int)Math.Round(total * s)));
                for (int k = 0; k < take; k++) matched.Add(pool[(int)((long)k * pool.Count / take)]);
            }
        }

        // Degrees the corpus seldom stands on, per mode: under 3% of that mode's root events.
        var rare = new Dictionary<string, HashSet<int>>();
        foreach (var g in corpus.GroupBy(p => p.Mode))
        {
            var evs = g.SelectMany(p => p.Events).ToList();
            rare[g.Key] = Enumerable.Range(0, 12).Where(d => evs.Count(e => e.Deg == d) < 0.03 * evs.Count).ToHashSet();
        }
        foreach (var p in ours.Concat(corpus))
        {
            var r = rare.TryGetValue(p.Mode, out var set) ? set : new HashSet<int>();
            for (int i = 0; i < p.Events.Count; i++)
            {
                var e = p.Events[i];
                e.RareOwn = r.Contains(e.Deg);
                e.RareNear = e.RareOwn
                    || (e.IdxInStretch >= 1 && r.Contains(p.Events[i - 1].Deg))
                    || (e.IdxInStretch >= 2 && r.Contains(p.Events[i - 2].Deg));
            }
        }

        // ── the report ─────────────────────────────────────────────────────
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        string F(double v, string fmt) => double.IsNaN(v) ? "-" : v.ToString(fmt, CultureInfo.InvariantCulture);
        void Header(string first)
        {
            L($"| {first} | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all |");
            L("|---|---|---|---|---|---|");
        }
        void Row(string name, Func<List<Piece>, double> f, string fmt)
        {
            double o = f(ours), m = f(matched);
            L($"| {name} | {F(o, fmt)} | {F(m, fmt)} | {Dev(o, m)} | {F(f(four), fmt)} | {F(f(corpus), fmt)} |");
        }

        L("# Harmonic Flow Analysis: our pieces against the Palestrina corpus");
        L();
        L($"Run {DateTime.Now:yyyy-MM-dd HH:mm} by `Tests\\Zylafaun.Tests\\HarmonicFlowComparisonProbe.cs`. Ours: {composedLine}.");
        L($"Trials switched on: {trialLine}.");
        L($"Corpus: {corpus.Count} movements read from the Palestrina tree's Corpus folder, {four.Count} of them in four voices.");
        L($"\"Corpus, same mix of modes\" is {matched.Count} of the four-voice movements, thinned so that the modes stand in the same proportions as in our {ours.Count} pieces; the \"deviation\" column in every table is ours against that set, as a percentage of the corpus figure.");
        L($"Check of the reading: the window's own call (HarmonicCogencyService.Measure) agreed event for event on {serviceChecked - serviceMismatch} of {serviceChecked} pieces checked.");
        L($"Check of the tables: tables rebuilt from this pass differ from the shipped tables by at most {tableDrift:0.####} bits on any corpus event's Prospect.");
        if (failures.Count > 0) L("Seeds that did not solve: " + string.Join("; ", failures) + ".");
        L();
        L("Fit is in bits over chance (the window's Prospect, Retrospect and Piece so far curves): 0 is a blind guess among the twelve root degrees, higher fits the expectation better. Wherever a corpus figure is a fit, the corpus is scored held out: each movement against tables that never saw it.");
        L();

        // 1. Sizes and modes.
        L("## 1. What was measured");
        L();
        L("| | pieces | root events | semibreves of music | median semibreves per piece |");
        L("|---|---|---|---|---|");
        foreach (var (name, set) in new[] { ("ours", ours), ("corpus, same mix of modes", matched), ("corpus, four voices", four), ("corpus, all", corpus) })
            L($"| {name} | {set.Count} | {set.Sum(p => p.Events.Count)} | {set.Sum(p => p.LengthQ) / 4:0} | {Median(set.Select(p => p.LengthQ / 4)):0.0} |");
        L();
        L("| mode | ours, pieces | corpus same mix, movements | corpus four voices, movements | corpus all, movements |");
        L("|---|---|---|---|---|");
        foreach (var mode in ours.Concat(corpus).Select(p => p.Mode).Distinct().OrderBy(m => m, StringComparer.Ordinal))
            L($"| {mode} | {ours.Count(p => p.Mode == mode)} | {matched.Count(p => p.Mode == mode)} | {four.Count(p => p.Mode == mode)} | {corpus.Count(p => p.Mode == mode)} |");
        L();

        // 1a. The mode of our pieces, and how they end.
        L("### 1a. The mode of our pieces, and how they end");
        L();
        L(Env("HARMONIC_FLOW_COMPARE_MODE") == "window"
            ? "Our pieces are measured here under the mode the window reads for each."
            : $"The agent composed every piece in {string.Join(" and ", ours.GroupBy(p => (p.Mode, p.FinalPc)).Select(g => $"{g.Key.Mode} on {SonoritySequence.SkeletonBuilder.NameOfPc(g.Key.FinalPc)}"))}, and every piece is measured here in that mode.");
        L("What the Harmonic Flow Analysis window reads as the mode of the same pieces. Since 2026-11-19 the agent writes its mode into each piece and the window reads it; a piece composed before that carries none, and the window works one out: the final from the lowest tone of the last sonority, and one flat when the piece holds more B flats than B naturals.");
        L();
        L("| the window's reading | pieces |");
        L("|---|---|");
        foreach (var g in ours.GroupBy(p => p.WindowReading).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
            L($"| {g.Key} | {g.Count()} |");
        L();
        L("| lowest tone of the last sonority | pieces | the last sonorities, lowest tone first (pieces) |");
        L("|---|---|---|");
        foreach (var g in ours.GroupBy(p => p.ClosingLowestPc).OrderByDescending(g => g.Count()))
            L($"| {SonoritySequence.SkeletonBuilder.NameOfPc(g.Key)} | {g.Count()} | {string.Join(", ", g.GroupBy(p => p.Closing).OrderByDescending(c => c.Count()).Select(c => $"{c.Key} ({c.Count()})"))} |");
        L();
        L("The third in the last sonority, read above its lowest tone (share of pieces, %):");
        L();
        L("| the last sonority holds | ours, all | ours, the pieces ending over D | corpus, same mix of modes | corpus, four voices | corpus, all |");
        L("|---|---|---|---|---|---|");
        foreach (var (label, key) in new[] { ("a major third", "major"), ("a minor third", "minor"), ("no third", "none") })
        {
            double ShareOfSet(List<Piece> set) => set.Count == 0 ? double.NaN : 100.0 * set.Count(p => p.ClosingThird == key) / set.Count;
            L($"| {label} | {ShareOfSet(ours):0} | {ShareOfSet(ours.Where(p => p.ClosingLowestPc == p.FinalPc).ToList()):0} | {ShareOfSet(matched):0} | {ShareOfSet(four):0} | {ShareOfSet(corpus):0} |");
        }
        L();
        L($"Pieces holding more B flats than B naturals: {ours.Count(p => p.BFlats > p.BNaturals)} of {ours.Count}. B flats are {100.0 * ours.Sum(p => p.BFlats) / Math.Max(1, ours.Sum(p => p.BFlats + p.BNaturals)):0.0}% of all our B's.");
        L();

        // 2. Harmonic rhythm.
        L("## 2. Harmonic rhythm");
        L();
        Header("measure");
        Row("root events per 100 semibreves", p => 100.0 * p.Sum(x => x.Events.Count) / (p.Sum(x => x.LengthQ) / 4), "0.0");
        Row("mean length of a root event, in minims", p => All(p).Average(e => e.DurQ) / 2, "0.00");
        Row("median length of a root event, in minims", p => Median(All(p).Select(e => e.DurQ)) / 2, "0.00");
        foreach (var (label, lo, hi) in new[] { ("a crotchet or less", 0.0, 1.0), ("over a crotchet, up to a minim", 1.0, 2.0), ("over a minim, up to a semibreve", 2.0, 4.0), ("over a semibreve", 4.0, 1e9) })
            Row($"events lasting {label}, %", p => Share(All(p), e => e.DurQ > lo && e.DurQ <= hi), "0.0");
        Row("sounding time with no root read (rootless), %", p => 100.0 * p.Sum(x => x.RootlessQ) / p.Sum(x => x.SoundingQ), "0.00");
        Row("root events per unbroken stretch", p => All(p).Count / (double)p.Sum(x => x.Events.Select(e => e.Stretch).Distinct().Count()), "0.0");
        L();

        // 3. What the sonorities are.
        L("## 3. What the sonorities are (share of root events, %)");
        L();
        Header("kind of reading");
        foreach (string kind in ours.Concat(corpus).SelectMany(p => p.Events).Select(e => e.Kind).Distinct().OrderBy(k => k, StringComparer.Ordinal))
            Row(kind, p => Share(All(p), e => e.Kind == kind), "0.0");
        L();
        Header("quality");
        foreach (string q in new[] { "maj", "min", "dim", "aug", "open" })
            Row(q, p => Share(All(p), e => e.Quality == q), "0.0");
        L();
        Header("which tone is in the bass");
        foreach (string pos in new[] { "root", "third", "fifth", "other" })
            Row(pos, p => Share(All(p), e => e.Position == pos), "0.0");
        L();
        Header("measure");
        Row("the fifth is sounding, %", p => Share(All(p), e => e.FifthPresent), "0.0");
        Row("Authority, mean (0 to 1)", p => All(p).Average(e => e.Weight), "0.000");
        Row("Root strength (Hindemith), mean", p => All(p).Where(e => e.HStrength >= 0).Average(e => e.HStrength), "0.000");
        Row("Hindemith root is the root read from the score, %", p => Share(All(p).Where(e => e.HRootPc >= 0).ToList(), e => e.HRootPc == e.RootPc), "0.0");
        L();

        // 4. Root motion.
        var moveKinds = new (string Label, Func<int, bool> Test)[]
        {
            ("down a fifth (up a fourth)", d => d == 5),
            ("up a fifth (down a fourth)", d => d == -5),
            ("up a step", d => d is 1 or 2),
            ("down a step", d => d is -1 or -2),
            ("up a third", d => d is 3 or 4),
            ("down a third", d => d is -3 or -4),
            ("a tritone", d => d == 6),
            ("the root stays (the sonority changes over it)", d => d == 0),
        };
        L("## 4. How the root moves from one event to the next (share of moves inside a stretch, %)");
        L();
        Header("move of the root");
        foreach (var (label, test) in moveKinds)
            Row(label, p => Share(Moved(p), e => test(e.MoveIn)), "0.0");
        L();

        // 5. Expectation.
        L("## 5. How well each harmony fits what the ear expects");
        L();
        L("The last column is the same-mix corpus figure against the shipped tables, which have seen those movements; it is what the window shows for a corpus composition.");
        L();
        L("| measure | ours | corpus, same mix of modes | deviation | corpus, four voices | corpus, all | corpus same mix, shipped tables |");
        L("|---|---|---|---|---|---|---|");
        void RowE(string name, Func<List<Ev>, bool, double> f, string fmt)
        {
            double o = f(All(ours), true), m = f(All(matched), true);
            L($"| {name} | {F(o, fmt)} | {F(m, fmt)} | {Dev(o, m)} | {F(f(All(four), true), fmt)} | {F(f(All(corpus), true), fmt)} | {F(f(All(matched), false), fmt)} |");
        }
        RowE("Prospect fit, mean", (es, h) => Mean(es.Select(e => HC.FitBits(h ? e.SFh : e.SF))), "0.00");
        RowE("Prospect fit, median", (es, h) => Median(es.Select(e => HC.FitBits(h ? e.SFh : e.SF))), "0.00");
        RowE("events that fit worse than chance in prospect, %", (es, h) => ShareOf(es.Select(e => HC.FitBits(h ? e.SFh : e.SF)), v => v < 0), "0.0");
        RowE("events more than 2 bits over chance in prospect, %", (es, h) => ShareOf(es.Select(e => HC.FitBits(h ? e.SFh : e.SF)), v => v > 2), "0.0");
        RowE("Retrospect fit, mean", (es, h) => Mean(es.Select(e => HC.FitBits(h ? e.SRh : e.SR))), "0.00");
        RowE("Revelation, mean", (es, h) => Mean(es.Select(e => h ? e.Rh : e.R)), "0.00");
        RowE("Revelation, spread (standard deviation)", (es, h) => Sd(es.Select(e => h ? e.Rh : e.R)), "0.00");
        RowE("events with Revelation of +1 bit or more, %", (es, h) => ShareOf(es.Select(e => h ? e.Rh : e.R), v => v >= 1), "0.0");
        RowE("events with Revelation of -1 bit or less, %", (es, h) => ShareOf(es.Select(e => h ? e.Rh : e.R), v => v <= -1), "0.0");
        RowE("Piece so far fit, mean", (es, _) => Mean(es.Select(e => HC.FitBits(e.SIntra))), "0.00");
        RowE("Piece so far fit, mean over each piece's first 100 root events", (es, _) => Mean(es.Where(e => e.Index < 100).Select(e => HC.FitBits(e.SIntra))), "0.00");
        L();

        L("### 5a. Prospect fit by mode (mean, bits over chance)");
        L();
        L("| mode | ours, pieces | ours | corpus four voices, movements | corpus four voices | deviation | corpus all |");
        L("|---|---|---|---|---|---|---|");
        foreach (var mode in oursModes)
        {
            var o = ours.Where(p => p.Mode == mode).ToList();
            var c4 = four.Where(p => p.Mode == mode).ToList();
            var ca = corpus.Where(p => p.Mode == mode).ToList();
            double fo = Mean(All(o).Select(e => e.Fit)), f4 = Mean(All(c4).Select(e => e.Fit));
            L($"| {mode} | {o.Count} | {fo:0.00} | {c4.Count} | {f4:0.00} | {Dev(fo, f4)} | {Mean(All(ca).Select(e => e.Fit)):0.00} |");
        }
        L();

        L("### 5b. Prospect fit on the approach to a pause (mean, bits over chance)");
        L();
        L("A phrase here ends where every voice is silent together or the piece ends, as the window reads it.");
        L();
        Header("place in the phrase");
        foreach (var (label, test) in new (string, Func<Ev, bool>)[]
        {
            ("the last event before the pause", e => e.EventsToClose == 0),
            ("one event before it", e => e.EventsToClose == 1),
            ("two events before it", e => e.EventsToClose == 2),
            ("three events before it", e => e.EventsToClose == 3),
            ("four to seven events before it", e => e.EventsToClose is >= 4 and <= 7),
            ("eight or more events before it", e => e.EventsToClose >= 8),
        })
            Row(label, p => Mean(All(p).Where(test).Select(e => e.Fit)), "0.00");
        L();

        L("### 5c. Prospect fit through the piece, by tenth of its length (mean, bits over chance)");
        L();
        Header("tenth of the piece");
        for (int d = 0; d < 10; d++)
        {
            int dd = d;
            Row($"{d + 1}", p => Mean(All(p).Where(e => e.Decile == dd).Select(e => e.Fit)), "0.00");
        }
        L();

        L("### 5d. Prospect fit by how the root moved into the event (mean, bits over chance)");
        L();
        Header("move of the root into the event");
        foreach (var (label, test) in moveKinds)
            Row(label, p => Mean(Moved(p).Where(e => test(e.MoveIn)).Select(e => e.Fit)), "0.00");
        L();
        {
            // How much of the gap in mean fit is the different mix of moves, and how much
            // is a lower fit inside each kind of move.
            var o = Moved(ours).Where(e => !double.IsNaN(e.Fit)).ToList();
            var c = Moved(matched).Where(e => !double.IsNaN(e.Fit)).ToList();
            double gap = o.Average(e => e.Fit) - c.Average(e => e.Fit), mix = 0, within = 0;
            foreach (var (_, test) in moveKinds)
            {
                var ok = o.Where(e => test(e.MoveIn)).ToList();
                var ck = c.Where(e => test(e.MoveIn)).ToList();
                if (ok.Count == 0 || ck.Count == 0) continue;
                double so = ok.Count / (double)o.Count, sc = ck.Count / (double)c.Count;
                double fo = ok.Average(e => e.Fit), fc = ck.Average(e => e.Fit);
                mix += (so - sc) * (fo + fc) / 2;
                within += (fo - fc) * (so + sc) / 2;
            }
            L($"Of the gap in mean Prospect fit between ours and the same-mix corpus ({gap:0.00} bits), {mix:0.00} bits come from our different mix of root moves and {within:0.00} bits from a lower fit inside each kind of move.");
            L();
        }

        L("### 5e. Roots on degrees the corpus seldom uses in the mode");
        L();
        L("A degree counts as seldom used in a mode when it carries under 3% of that mode's root events in the whole corpus.");
        L();
        Header("measure");
        Row("root events standing on a seldom-used degree, %", p => Share(All(p), e => e.RareOwn), "0.0");
        Row("root events with a seldom-used degree in themselves or the two events before, %", p => Share(All(p), e => e.RareNear), "0.0");
        Row("Prospect fit of those events, mean", p => Mean(All(p).Where(e => e.RareNear).Select(e => e.Fit)), "0.00");
        Row("Prospect fit of all the other events, mean", p => Mean(All(p).Where(e => !e.RareNear).Select(e => e.Fit)), "0.00");
        L();
        L("Seldom-used degrees, by mode (semitones above the final): "
            + string.Join("; ", oursModes.Select(m => $"{m} {string.Join(",", rare[m].OrderBy(d => d))}")) + ".");
        L();

        // 5f. Which mode's table fits each piece best.
        L("### 5f. Which mode's expectations each piece fits best");
        L();
        L("Each piece is scored again against each of the six modes' tables, its final kept. A corpus movement is scored against tables that never saw it.");
        L();
        {
            (string Best, double BestFit, double OwnFit) BestMode(Piece p, HC.TrigramModel model)
            {
                string best = p.Mode; double bestFit = double.NegativeInfinity, own = double.NaN;
                var phrases = p.Rows.Select(r => r.P).Distinct().ToList();
                foreach (string m in SixModes)
                {
                    foreach (var ph in phrases) ph.Mode = m;
                    HC.ScoreRows(p.Rows, model);
                    double fit = Mean(p.Rows.Select(r => HC.FitBits(r.SF)));
                    if (m == p.Mode) own = fit;
                    if (fit > bestFit) { bestFit = fit; best = m; }
                }
                foreach (var ph in phrases) ph.Mode = p.Mode;
                return (best, bestFit, own);
            }
            var oursBest = ours.Select(p => (p, b: BestMode(p, shipped))).ToList();
            var fourBest = four.Where(p => SixModes.Contains(p.Mode)).Select(p => (p, b: BestMode(p, foldModels[p.Fold]))).ToList();
            L("| | pieces | fit best under their own mode | % | mean fit under their own mode | mean fit under the best-fitting mode |");
            L("|---|---|---|---|---|---|");
            L($"| ours | {oursBest.Count} | {oursBest.Count(x => x.b.Best == x.p.Mode)} | {100.0 * oursBest.Count(x => x.b.Best == x.p.Mode) / oursBest.Count:0}% | {oursBest.Average(x => x.b.OwnFit):0.00} | {oursBest.Average(x => x.b.BestFit):0.00} |");
            L($"| corpus, four voices | {fourBest.Count} | {fourBest.Count(x => x.b.Best == x.p.Mode)} | {100.0 * fourBest.Count(x => x.b.Best == x.p.Mode) / fourBest.Count:0}% | {fourBest.Average(x => x.b.OwnFit):0.00} | {fourBest.Average(x => x.b.BestFit):0.00} |");
            L();
            L("Our pieces, by the mode each is measured under, and the mode whose table fits it best:");
            L();
            L("| measured as | pieces | best-fitting mode (pieces) |");
            L("|---|---|---|");
            foreach (var g in oursBest.GroupBy(x => x.p.Mode).OrderBy(g => g.Key, StringComparer.Ordinal))
                L($"| {g.Key} | {g.Count()} | {string.Join(", ", g.GroupBy(x => x.b.Best).OrderByDescending(b => b.Count()).Select(b => $"{b.Key} {b.Count()}"))} |");
            L();
        }

        // 6. Where the roots lie.
        L("## 6. Which degree above the final the root stands on (share of root events, %)");
        L();
        string[] degName = { "final", "semitone above", "second", "minor third", "major third", "fourth", "tritone", "fifth", "minor sixth", "major sixth", "minor seventh", "major seventh" };
        foreach (var mode in oursModes)
        {
            var o = All(ours.Where(p => p.Mode == mode).ToList());
            var c4 = All(four.Where(p => p.Mode == mode).ToList());
            var ca = All(corpus.Where(p => p.Mode == mode).ToList());
            L($"**{mode}** ({ours.Count(p => p.Mode == mode)} of ours, finals {string.Join(", ", ours.Where(p => p.Mode == mode).GroupBy(p => p.FinalPc).OrderByDescending(g => g.Count()).Select(g => $"{SonoritySequence.SkeletonBuilder.NameOfPc(g.Key)} {g.Count()}"))}; {four.Count(p => p.Mode == mode)} four-voice corpus movements)");
            L();
            L("| root on the | ours | corpus, four voices | deviation | corpus, all |");
            L("|---|---|---|---|---|");
            double distance = 0;
            for (int d = 0; d < 12; d++)
            {
                double so = Share(o, e => e.Deg == d), s4 = Share(c4, e => e.Deg == d), sa = Share(ca, e => e.Deg == d);
                distance += Math.Abs(so - s4);
                if (so < 0.5 && s4 < 0.5 && sa < 0.5) continue;
                L($"| {degName[d]} | {so:0.0} | {s4:0.0} | {Dev(so, s4)} | {sa:0.0} |");
            }
            L();
            L($"Share of root events that would have to move to another degree to match the four-voice corpus: {distance / 2:0.0}%.");
            L();
        }

        // 6a. The notes themselves.
        L("### 6a. Which notes are sung (share of all note time on each semitone above the final, %)");
        L();
        L("This is not the analyzer's reading but the notes under it: it shows which form of a variable degree (B or B flat, in an untransposed piece) each side sings.");
        L();
        foreach (var mode in oursModes)
        {
            double[] Shares(List<Piece> set)
            {
                var t = new double[12];
                foreach (var p in set) for (int d = 0; d < 12; d++) t[d] += p.NoteTime[d];
                double sum = t.Sum();
                return t.Select(x => sum > 0 ? 100.0 * x / sum : double.NaN).ToArray();
            }
            var so = Shares(ours.Where(p => p.Mode == mode).ToList());
            var s4 = Shares(four.Where(p => p.Mode == mode).ToList());
            L($"**{mode}**");
            L();
            L("| note | ours | corpus, four voices | deviation |");
            L("|---|---|---|---|");
            for (int d = 0; d < 12; d++)
            {
                if (so[d] < 0.3 && s4[d] < 0.3) continue;
                L($"| {degName[d]} | {so[d]:0.0} | {s4[d]:0.0} | {Dev(so[d], s4[d])} |");
            }
            L();
        }

        // 7. Obligations.
        L("## 7. Harmonies forced by a dissonance (a suspension or appoggiatura that resolves into the next event)");
        L();
        Header("measure");
        Row("events entered under a suspension, %", p => Share(All(p), e => e.DissonanceRelease && e.DissonanceReleaseKind == "suspension"), "0.00");
        Row("events entered under an appoggiatura, %", p => Share(All(p), e => e.DissonanceRelease && e.DissonanceReleaseKind == "appoggiatura"), "0.00");
        Row("Prospect fit of the events entered under an obligation, mean", p => Mean(All(p).Where(e => e.DissonanceRelease).Select(e => e.Fit)), "0.00");
        Row("Prospect fit of the other events, mean", p => Mean(All(p).Where(e => !e.DissonanceRelease).Select(e => e.Fit)), "0.00");
        L();

        // 8. Piece by piece.
        L("## 8. Piece by piece: where our pieces fall among the same-mix corpus movements");
        L();
        L("Each piece gives one figure (its own mean or rate). The corpus columns are the 5th, 50th and 95th of the same-mix movements; the last column counts how many of our pieces fall outside the corpus's 5th-to-95th band.");
        L();
        L("| measure, per piece | ours 5th | ours median | ours 95th | corpus 5th | corpus median | corpus 95th | deviation of the median | ours outside the corpus band |");
        L("|---|---|---|---|---|---|---|---|---|");
        void RowP(string name, Func<Piece, double> f, string fmt)
        {
            var o = ours.Select(f).Where(v => !double.IsNaN(v)).OrderBy(v => v).ToList();
            var c = matched.Select(f).Where(v => !double.IsNaN(v)).OrderBy(v => v).ToList();
            if (o.Count == 0 || c.Count == 0) return;
            double lo = Quantile(c, 0.05), hi = Quantile(c, 0.95);
            L($"| {name} | {F(Quantile(o, 0.05), fmt)} | {F(Quantile(o, 0.5), fmt)} | {F(Quantile(o, 0.95), fmt)} | {F(lo, fmt)} | {F(Quantile(c, 0.5), fmt)} | {F(hi, fmt)} | {Dev(Quantile(o, 0.5), Quantile(c, 0.5))} | {o.Count(v => v < lo)} below, {o.Count(v => v > hi)} above, of {o.Count} |");
        }
        RowP("Prospect fit, mean", p => Mean(p.Events.Select(e => e.Fit)), "0.00");
        RowP("Retrospect fit, mean", p => Mean(p.Events.Select(e => HC.FitBits(e.SRh))), "0.00");
        RowP("Revelation, mean", p => Mean(p.Events.Select(e => e.Rh)), "0.00");
        RowP("Revelation, spread", p => Sd(p.Events.Select(e => e.Rh)), "0.00");
        RowP("Piece so far fit, mean over the first 100 root events", p => Mean(p.Events.Where(e => e.Index < 100).Select(e => HC.FitBits(e.SIntra))), "0.00");
        RowP("Authority, mean", p => p.Events.Average(e => e.Weight), "0.000");
        RowP("Root strength, mean", p => Mean(p.Events.Where(e => e.HStrength >= 0).Select(e => e.HStrength)), "0.000");
        RowP("root events per 100 semibreves", p => 100.0 * p.Events.Count / (p.LengthQ / 4), "0.0");
        RowP("root in the bass, %", p => Share(p.Events, e => e.Position == "root"), "0.0");
        RowP("third in the bass, %", p => Share(p.Events, e => e.Position == "third"), "0.0");
        RowP("complete triads, %", p => Share(p.Events, e => e.Kind == "complete triad"), "0.0");
        RowP("root moves by fifth or fourth, %", p => Share(Moved(new List<Piece> { p }), e => e.MoveIn is 5 or -5), "0.0");
        RowP("root moves by third, %", p => Share(Moved(new List<Piece> { p }), e => e.MoveIn is 3 or 4 or -3 or -4), "0.0");
        RowP("root moves by step, %", p => Share(Moved(new List<Piece> { p }), e => e.MoveIn is 1 or 2 or -1 or -2), "0.0");
        RowP("events entered under a suspension, %", p => Share(p.Events, e => e.DissonanceRelease && e.DissonanceReleaseKind == "suspension"), "0.00");
        RowP("root events on a seldom-used degree, %", p => Share(p.Events, e => e.RareOwn), "0.0");
        L();

        L("## 9. Our pieces, one line each");
        L();
        L("| piece | the window's reading | last sonority, lowest first | B flats : B naturals | semibreves | root events | Prospect fit, mean | Retrospect fit, mean | Revelation spread | Piece so far fit, mean | Authority | Root strength | third in the bass, % | on a seldom-used degree, % |");
        L("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var p in ours)
            L($"| {p.Name} | {p.WindowReading} | {p.Closing} | {p.BFlats} : {p.BNaturals} | {p.LengthQ / 4:0} | {p.Events.Count} | {Mean(p.Events.Select(e => e.Fit)):0.00} | {Mean(p.Events.Select(e => HC.FitBits(e.SRh))):0.00} | {Sd(p.Events.Select(e => e.Rh)):0.00} | {Mean(p.Events.Select(e => HC.FitBits(e.SIntra))):0.00} | {p.Events.Average(e => e.Weight):0.000} | {Mean(p.Events.Where(e => e.HStrength >= 0).Select(e => e.HStrength)):0.000} | {Share(p.Events, e => e.Position == "third"):0.0} | {Share(p.Events, e => e.RareOwn):0.0} |");

        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllText(outPath, sb.ToString());

        // ── the scoreboard: one line per measure, ours and his, for laying trials side by side ──
        var board = new StringBuilder();
        board.AppendLine($"trial\t{trialLine}\t");
        board.AppendLine($"seeds solved of {seedCount}\t{(solvedCount < 0 ? "-" : solvedCount.ToString())}\t");
        void S(string name, Func<List<Piece>, double> f, string fmt)
            => board.AppendLine($"{name}\t{F(f(ours), fmt)}\t{F(f(matched), fmt)}");
        double NoteShare(List<Piece> set, int degree)
            => 100.0 * set.Sum(p => p.NoteTime[degree]) / set.Sum(p => p.NoteTime.Sum());
        S("Prospect fit, mean bits", p => Mean(All(p).Select(e => e.Fit)), "0.00");
        S("Retrospect fit, mean bits", p => Mean(All(p).Select(e => HC.FitBits(e.SRh))), "0.00");
        S("Revelation, mean bits", p => Mean(All(p).Select(e => e.Rh)), "0.00");
        S("Piece so far fit, first 100 events", p => Mean(All(p).Where(e => e.Index < 100).Select(e => HC.FitBits(e.SIntra))), "0.00");
        board.AppendLine($"pieces ending over the final, %\t{100.0 * ours.Count(p => p.ClosingLowestPc == p.FinalPc) / ours.Count:0}\t100");
        S("last sonority with a major third, %", p => 100.0 * p.Count(x => x.ClosingThird == "major") / p.Count, "0");
        S("last sonority with a minor third, %", p => 100.0 * p.Count(x => x.ClosingThird == "minor") / p.Count, "0");
        S("last sonority with no third, %", p => 100.0 * p.Count(x => x.ClosingThird == "none") / p.Count, "0");
        // The degree a mode holds in two forms, in semitones above the final: B flat (the flat
        // form) and B natural, or their transposed equals, mode by mode, so that a set of
        // several modes can be laid against his in one line.
        static int FlatFormDegree(string mode) => mode switch
        {
            "Dorian" => 8, "Phrygian" => 6, "Lydian" => 5, "Mixolydian" => 3, "Aeolian" => 1, "Ionian" => 10, _ => -1,
        };
        double FormShare(List<Piece> set, int up)
        {
            var known = set.Where(p => FlatFormDegree(p.Mode) >= 0).ToList();
            return known.Count == 0 ? double.NaN
                : 100.0 * known.Sum(p => p.NoteTime[(FlatFormDegree(p.Mode) + up) % 12]) / known.Sum(p => p.NoteTime.Sum());
        }
        S("B flat or its transposed equal, % of note time", p => FormShare(p, 0), "0.0");
        S("B natural or its transposed equal, % of note time", p => FormShare(p, 1), "0.0");
        S("B flat, % of note time", p => NoteShare(p, 8), "0.0");
        S("B natural, % of note time", p => NoteShare(p, 9), "0.0");
        S("C sharp (raised seventh), % of note time", p => NoteShare(p, 11), "0.0");
        S("F sharp (raised third), % of note time", p => NoteShare(p, 4), "0.0");
        S("root on B flat, % of root events", p => Share(All(p), e => e.Deg == 8), "0.0");
        S("root on a seldom-used degree, %", p => Share(All(p), e => e.RareOwn), "0.0");
        S("third in the lowest voice, %", p => Share(All(p), e => e.Position == "third"), "0.0");
        S("root in the lowest voice, %", p => Share(All(p), e => e.Position == "root"), "0.0");
        S("root moves by a third, %", p => Share(Moved(p), e => e.MoveIn is 3 or 4 or -3 or -4), "0.0");
        S("root moves by a fifth or fourth, %", p => Share(Moved(p), e => e.MoveIn is 5 or -5), "0.0");
        S("root moves by step, %", p => Share(Moved(p), e => e.MoveIn is 1 or 2 or -1 or -2), "0.0");
        S("root stays, %", p => Share(Moved(p), e => e.MoveIn == 0), "0.0");
        S("entered under a suspension, %", p => Share(All(p), e => e.DissonanceRelease && e.DissonanceReleaseKind == "suspension"), "0.0");
        S("entered under an appoggiatura, %", p => Share(All(p), e => e.DissonanceRelease && e.DissonanceReleaseKind == "appoggiatura"), "0.00");
        S("diminished sonorities, %", p => Share(All(p), e => e.Quality == "dim"), "0.0");
        S("complete triads, %", p => Share(All(p), e => e.Kind == "complete triad"), "0.0");
        S("bare third or sixth, %", p => Share(All(p), e => e.Kind == "bare third/sixth"), "0.0");
        S("fit, three events before a pause", p => Mean(All(p).Where(e => e.EventsToClose == 3).Select(e => e.Fit)), "0.00");
        S("fit, two events before a pause", p => Mean(All(p).Where(e => e.EventsToClose == 2).Select(e => e.Fit)), "0.00");
        S("fit, one event before a pause", p => Mean(All(p).Where(e => e.EventsToClose == 1).Select(e => e.Fit)), "0.00");
        S("fit, the last event before a pause", p => Mean(All(p).Where(e => e.EventsToClose == 0).Select(e => e.Fit)), "0.00");
        S("root events per 100 semibreves", p => 100.0 * p.Sum(x => x.Events.Count) / (p.Sum(x => x.LengthQ) / 4), "0.0");
        S("median semibreves per piece", p => Median(p.Select(x => x.LengthQ / 4)), "0.0");
        File.WriteAllText(Path.ChangeExtension(outPath, ".scores.tsv"), board.ToString());
    }

    /// <summary>
    /// By hand (HARMONIC_FLOW_BOARD_OUT set; HARMONIC_FLOW_BOARD_IN a semicolon-separated list
    /// of "label=path" to scoreboards the comparison wrote): the trials side by side, one
    /// column each, his figure last, as a table.
    /// </summary>
    [Fact]
    public void LayTrialsSideBySide()
    {
        string outPath = Env("HARMONIC_FLOW_BOARD_OUT");
        if (outPath.Length == 0) return;
        var boards = Env("HARMONIC_FLOW_BOARD_IN").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Split('=', 2))
            .Select(a => (Label: a[0].Trim(), Lines: File.ReadAllLines(a[1].Trim()).Select(l => l.Split('\t')).ToList()))
            .ToList();
        var sb = new StringBuilder();
        sb.AppendLine("| measure | " + string.Join(" | ", boards.Select(b => b.Label)) + " | Palestrina |");
        sb.AppendLine("|---|" + string.Concat(boards.Select(_ => "---|")) + "---|");
        for (int row = 1; row < boards[0].Lines.Count; row++)
        {
            string name = boards[0].Lines[row][0];
            string his = boards[0].Lines[row].Length > 2 ? boards[0].Lines[row][2] : "";
            // Each figure with its deviation from his, as a percentage of his.
            string Cell(string value)
                => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                   && double.TryParse(his, NumberStyles.Float, CultureInfo.InvariantCulture, out double h)
                   && Math.Abs(h) > 1e-9
                    ? $"{value} ({100.0 * (v - h) / Math.Abs(h):+0;-0;0}%)" : value;
            sb.AppendLine($"| {name} | " + string.Join(" | ", boards.Select(b =>
            {
                var line = b.Lines.FirstOrDefault(l => l[0] == name);
                return line is null ? "-" : Cell(line[1]);
            })) + $" | {his} |");
        }
        sb.AppendLine();
        foreach (var b in boards) sb.AppendLine($"- **{b.Label}**: {b.Lines[0][1]}");
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>
    /// By hand (HARMONIC_FLOW_ENDINGS_OUT set, HARMONIC_FLOW_COMPARE_SAVE the folder of saved
    /// pieces): each saved piece's voices, top first, with the last four notes of each, so an
    /// ending that does not stand on the final can be read voice by voice.
    /// </summary>
    [Fact]
    public void DumpEndings()
    {
        string outPath = Env("HARMONIC_FLOW_ENDINGS_OUT");
        if (outPath.Length == 0) return;
        var svc = typeof(HarmonicCogencyService);
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        svc.GetMethod("EnsureClassingConfigured", Any)!.Invoke(null, null);
        var build = svc.GetMethod("BuildMovement", Any)!;
        var sb = new StringBuilder();
        foreach (var file in Directory.GetFiles(Env("HARMONIC_FLOW_COMPARE_SAVE"), "ours-seed-*.zycomp").OrderBy(f => f, StringComparer.Ordinal))
        {
            var (comp, _) = Zylafaun.Services.Serialization.CompositionFileService.Load(file);
            var channels = HarmonicCogencyService.DefaultChannelIndices(comp);
            var mov = (PA.Movement)build.Invoke(null, new object[] { comp, channels, "Dorian", 2 })!;
            long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
            long end = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OffTick);
            var closing = mov.Voices.Select(v => v.NoteAt(lastOn)).Where(n => n != null).Select(n => n!.Pitch).OrderBy(p => p).ToList();
            sb.AppendLine($"{Path.GetFileNameWithoutExtension(file)}: last sonority {string.Join(" ", closing.Select(p => SonoritySequence.SkeletonBuilder.NameOfPc(p % 12) + (p / 12 - 1)))}, ends at semibreve {end / (4.0 * PA.NoteValue.Tpq):0.##}");
            foreach (var v in mov.Voices)
            {
                var tail = v.Notes.Skip(Math.Max(0, v.Notes.Count - 4))
                    .Select(n => $"{SonoritySequence.SkeletonBuilder.NameOfPc(n.Pitch % 12)}{n.Pitch / 12 - 1}@{n.OnTick / (4.0 * PA.NoteValue.Tpq):0.##}-{n.OffTick / (4.0 * PA.NoteValue.Tpq):0.##}");
                sb.AppendLine($"    {v.Name,-22} (channel {v.Channel}): {string.Join("  ", tail)}");
            }
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>
    /// By hand (HARMONIC_FLOW_CHANTS_OUT set): the chant the commissioner hands the agent for
    /// each of seeds 1 to HARMONIC_FLOW_COMPARE_SEEDS (default 72) in the default mode — its
    /// stated final and mode number, its first and last notes, and how many B flats and B
    /// naturals it sings.
    /// </summary>
    [Fact]
    public void DumpChants()
    {
        string outPath = Env("HARMONIC_FLOW_CHANTS_OUT");
        if (outPath.Length == 0) return;
        int seedCount = EnvInt("HARMONIC_FLOW_COMPARE_SEEDS", 72);
        var commissioner = new GregorianCantusFirmusCommissioner();
        // HARMONIC_FLOW_COMPARE_AGENTMODE names another mode, as in the comparison.
        ChantModeSignature? askedMode = Env("HARMONIC_FLOW_COMPARE_AGENTMODE") switch
        {
            "Dorian" => new(1, 0, ChantMode.Dorian, ModeAmbitus.Authentic),
            "Phrygian" => new(2, 0, ChantMode.Phrygian, ModeAmbitus.Authentic),
            "Lydian" => new(3, 0, ChantMode.Lydian, ModeAmbitus.Authentic),
            "Mixolydian" => new(4, 0, ChantMode.Mixolydian, ModeAmbitus.Authentic),
            _ => null,
        };
        var home = askedMode is null ? CounterpointRequest.DefaultModalHome : CounterpointRequest.ModeContextOf(askedMode);
        var sb = new StringBuilder();
        int endsOnFinal = 0, made = 0, singBFlat = 0;
        double timeAll = 0, timeBFlat = 0, timeBNatural = 0;
        for (int seed = 1; seed <= seedCount; seed++)
        {
            var cf = commissioner.Commission(home, ContrapuntalCapabilities.ModalTwoVoice, seed);
            if (cf is null) { sb.AppendLine($"seed {seed}: no chant"); continue; }
            var notes = cf.Bars.OfType<ChannelBar_Voice>().SelectMany(b => b.Notes)
                .Where(n => (n.MetricChronons ?? 0UL) > 0UL).OrderBy(n => n.AbsoluteStartTime).ToList();
            string N(int midi) => SonoritySequence.SkeletonBuilder.NameOfPc(midi % 12) + (midi / 12 - 1);
            made++;
            foreach (var n in notes)
            {
                double length = n.MetricChronons ?? 0UL;
                timeAll += length;
                if (n.MidiNoteNum % 12 == 10) timeBFlat += length;
                if (n.MidiNoteNum % 12 == 11) timeBNatural += length;
            }
            if (notes.Any(n => n.MidiNoteNum % 12 == 10)) singBFlat++;
            bool onFinal = cf.FinalisMidi is int f && notes.Count > 0 && notes[^1].MidiNoteNum % 12 == f % 12;
            if (onFinal) endsOnFinal++;
            sb.AppendLine($"seed {seed}: final {(cf.FinalisMidi is int fm ? N(fm) : "none")}, mode {cf.Mode?.ToString() ?? "none"}, {notes.Count} notes, "
                + $"first {N(notes[0].MidiNoteNum)}, last four {string.Join(" ", notes.Skip(Math.Max(0, notes.Count - 4)).Select(n => N(n.MidiNoteNum)))}, "
                + $"B flats {notes.Count(n => n.MidiNoteNum % 12 == 10)}, B naturals {notes.Count(n => n.MidiNoteNum % 12 == 11)}"
                + (onFinal ? "" : "   <-- does not end on its final"));
        }
        sb.Insert(0, $"{endsOnFinal} of {made} commissioned chants end on their stated final.{Environment.NewLine}"
            + $"{singBFlat} of {made} sing a B flat. Of all the chants' note time, B flat takes {100.0 * timeBFlat / Math.Max(1, timeAll):0.0}% and B natural {100.0 * timeBNatural / Math.Max(1, timeAll):0.0}%.{Environment.NewLine}");
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>
    /// By hand (HARMONIC_FLOW_SAME_OUT set; HARMONIC_FLOW_SAME_A and _B two folders of saved
    /// pieces): for every file name the folders share, whether the two pieces hold the same
    /// notes — every voice's notes by start, length and pitch.
    /// </summary>
    [Fact]
    public void CompareTwoFoldersOfPieces()
    {
        string outPath = Env("HARMONIC_FLOW_SAME_OUT");
        if (outPath.Length == 0) return;
        var svc = typeof(HarmonicCogencyService);
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        svc.GetMethod("EnsureClassingConfigured", Any)!.Invoke(null, null);
        var build = svc.GetMethod("BuildMovement", Any)!;
        string Notes(string file)
        {
            var (comp, _) = Zylafaun.Services.Serialization.CompositionFileService.Load(file);
            var channels = HarmonicCogencyService.DefaultChannelIndices(comp);
            var mov = (PA.Movement)build.Invoke(null, new object[] { comp, channels, "Dorian", 2 })!;
            return string.Join("|", mov.Voices.OrderBy(v => v.Channel)
                .Select(v => v.Channel + ":" + string.Join(",", v.Notes.Select(n => $"{n.OnTick}-{n.OffTick}-{n.Pitch}"))));
        }
        int same = 0, different = 0, onlyInA = 0;
        var differing = new List<string>();
        foreach (var a in Directory.GetFiles(Env("HARMONIC_FLOW_SAME_A"), "ours-seed-*.zycomp").OrderBy(f => f, StringComparer.Ordinal))
        {
            string b = Path.Combine(Env("HARMONIC_FLOW_SAME_B"), Path.GetFileName(a));
            if (!File.Exists(b)) { onlyInA++; continue; }
            if (Notes(a) == Notes(b)) same++; else { different++; differing.Add(Path.GetFileNameWithoutExtension(a)); }
        }
        File.WriteAllText(outPath, $"same notes {same}, different notes {different}, in the first folder only {onlyInA}"
            + (differing.Count > 0 ? Environment.NewLine + "different: " + string.Join(", ", differing) : ""));
    }

    /// <summary>
    /// By hand (HARMONIC_FLOW_APPROACH_OUT set; HARMONIC_FLOW_COMPARE_CORPUS the corpus;
    /// HARMONIC_FLOW_APPROACH_SETS a semicolon-separated list of "label=folder" of saved
    /// pieces): how the last sonority is reached, mode by mode, in his four-voice movements
    /// and in each set of ours — what it holds above its lowest tone, from which tone the
    /// lowest voice comes to it, and from which tone a voice comes to its major third.
    /// </summary>
    [Fact]
    public void DumpFinalApproach()
    {
        string outPath = Env("HARMONIC_FLOW_APPROACH_OUT");
        if (outPath.Length == 0) return;
        var svc = typeof(HarmonicCogencyService);
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        svc.GetMethod("EnsureClassingConfigured", Any)!.Invoke(null, null);
        var build = svc.GetMethod("BuildMovement", Any)!;

        var sets = new List<(string Label, List<PA.Movement> Movements)>();
        var his = new List<PA.Movement>();
        foreach (var mov in PA.CorpusLoader.LoadAll(Env("HARMONIC_FLOW_COMPARE_CORPUS")).OrderBy(m => m.RelPath, StringComparer.Ordinal))
        {
            if (mov.Voices.Count != 4) continue;
            long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
            var closing = mov.Voices.Select(v => v.NoteAt(lastOn + 1)).Where(n => n != null)
                .Select(n => n!.Pitch).OrderBy(p => p).ToList();
            mov.FinalPc = closing.Count > 0 ? ((closing[0] % 12) + 12) % 12 : 0;
            his.Add(mov);
        }
        sets.Add(("Palestrina, four voices", his));
        foreach (string pair in Env("HARMONIC_FLOW_APPROACH_SETS").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = pair.Split('=', 2);
            var movements = new List<PA.Movement>();
            foreach (string file in Directory.GetFiles(kv[1].Trim(), "ours-seed-*.zycomp").OrderBy(f => f, StringComparer.Ordinal))
            {
                var (comp, _) = Zylafaun.Services.Serialization.CompositionFileService.Load(file);
                if (HarmonicCogencyService.DetermineModeAndFinal(comp) is not { } mf) continue;
                var channels = HarmonicCogencyService.DefaultChannelIndices(comp);
                movements.Add((PA.Movement)build.Invoke(null, new object[] { comp, channels, mf.Mode, mf.FinalPc })!);
            }
            sets.Add((kv[0].Trim(), movements));
        }

        string[] holdNames = { "final and fifth only", "with a major third", "with a minor third", "holds another tone" };
        string[] bassNames = { "the fifth", "the fourth", "the semitone above", "the tone above", "the tone below", "the final itself", "another tone", "no earlier note" };
        string[] thirdNames = { "the fourth", "the fifth", "the final", "the second", "the minor third", "the major third itself", "the sixth", "another tone", "no earlier note" };
        var sb = new StringBuilder();
        var hold = new StringBuilder(); var bass = new StringBuilder(); var third = new StringBuilder();
        hold.AppendLine("| set | mode | pieces | " + string.Join(" | ", holdNames) + " |");
        hold.AppendLine("|---|---|---|" + string.Concat(holdNames.Select(_ => "---|")));
        bass.AppendLine("| set | mode | pieces | " + string.Join(" | ", bassNames) + " |");
        bass.AppendLine("|---|---|---|" + string.Concat(bassNames.Select(_ => "---|")));
        third.AppendLine("| set | mode | voices on the major third | " + string.Join(" | ", thirdNames) + " |");
        third.AppendLine("|---|---|---|" + string.Concat(thirdNames.Select(_ => "---|")));
        foreach (var (label, movements) in sets)
            foreach (var group in movements.GroupBy(m => m.Mode).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var holdCount = new int[holdNames.Length];
                var bassCount = new int[bassNames.Length];
                var thirdCount = new int[thirdNames.Length];
                int pieces = 0, thirdVoices = 0;
                foreach (var mov in group)
                {
                    long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
                    // Each voice sounding in the last sonority: its closing note and the note before it.
                    var closing = new List<(int Close, int? Before)>();
                    foreach (var v in mov.Voices)
                    {
                        var n = v.NoteAt(lastOn + 1);
                        if (n is null) continue;
                        int at = v.Notes.IndexOf(n);
                        closing.Add((n.Pitch, at > 0 ? v.Notes[at - 1].Pitch : null));
                    }
                    if (closing.Count == 0) continue;
                    pieces++;
                    int lowest = closing.Min(c => c.Close);
                    var above = closing.Select(c => (c.Close - lowest) % 12).ToHashSet();
                    holdCount[above.Any(a => a is not (0 or 3 or 4 or 7)) ? 3 : above.Contains(4) ? 1 : above.Contains(3) ? 2 : 0]++;
                    var low = closing.First(c => c.Close == lowest);
                    bassCount[low.Before is not int from ? 7 : ((((from - lowest) % 12) + 12) % 12) switch
                    {
                        7 => 0, 5 => 1, 1 => 2, 2 => 3, 10 => 4, 0 => 5, _ => 6,
                    }]++;
                    foreach (var c in closing.Where(c => (c.Close - lowest) % 12 == 4))
                    {
                        thirdVoices++;
                        thirdCount[c.Before is not int thirdFrom ? 8 : ((((thirdFrom - lowest) % 12) + 12) % 12) switch
                        {
                            5 => 0, 7 => 1, 0 => 2, 2 => 3, 3 => 4, 4 => 5, 9 => 6, _ => 7,
                        }]++;
                    }
                }
                string Row(int[] counts, int of) => string.Join(" | ", counts.Select(c => of == 0 ? "-" : $"{100.0 * c / of:0}"));
                hold.AppendLine($"| {label} | {group.Key} | {pieces} | {Row(holdCount, pieces)} |");
                bass.AppendLine($"| {label} | {group.Key} | {pieces} | {Row(bassCount, pieces)} |");
                third.AppendLine($"| {label} | {group.Key} | {thirdVoices} | {Row(thirdCount, thirdVoices)} |");
            }
        sb.AppendLine("## What the last sonority holds above its lowest tone (share of pieces, %)");
        sb.AppendLine();
        sb.Append(hold).AppendLine();
        sb.AppendLine("## From which tone the lowest voice comes to the last sonority (share of pieces, %; the tone named by its place above the lowest tone of the last sonority)");
        sb.AppendLine();
        sb.Append(bass).AppendLine();
        sb.AppendLine("## From which tone a voice comes to the major third of the last sonority (share of the voices that close on it, %)");
        sb.AppendLine();
        sb.Append(third);
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>
    /// By hand (HARMONIC_FLOW_CLOSEVOICES_OUT set; HARMONIC_FLOW_COMPARE_CORPUS the corpus;
    /// HARMONIC_FLOW_APPROACH_SETS as for <see cref="DumpFinalApproach"/>): for each way the
    /// lowest voice comes to the last sonority (from the fifth, from the fourth, by step from
    /// above, any other), what the voices above it do — the lowest voice's leap or step, the
    /// top voice's motion, every upper voice's motion, and whether any voice rises by step
    /// onto the final (the cantizans). Tones are named by their degree above the lowest tone
    /// of the last sonority ("7>1 +1" = from the seventh up a semitone to the final).
    /// </summary>
    [Fact]
    public void DumpFinalCloseVoices()
    {
        string outPath = Env("HARMONIC_FLOW_CLOSEVOICES_OUT");
        if (outPath.Length == 0) return;
        var svc = typeof(HarmonicCogencyService);
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        svc.GetMethod("EnsureClassingConfigured", Any)!.Invoke(null, null);
        var build = svc.GetMethod("BuildMovement", Any)!;

        var sets = new List<(string Label, List<PA.Movement> Movements)>();
        var his = new List<PA.Movement>();
        foreach (var mov in PA.CorpusLoader.LoadAll(Env("HARMONIC_FLOW_COMPARE_CORPUS")).OrderBy(m => m.RelPath, StringComparer.Ordinal))
        {
            if (mov.Voices.Count != 4) continue;
            long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
            var closing = mov.Voices.Select(v => v.NoteAt(lastOn + 1)).Where(n => n != null)
                .Select(n => n!.Pitch).OrderBy(p => p).ToList();
            mov.FinalPc = closing.Count > 0 ? ((closing[0] % 12) + 12) % 12 : 0;
            his.Add(mov);
        }
        sets.Add(("Palestrina, four voices", his));
        var ours = new List<PA.Movement>();
        foreach (string pair in Env("HARMONIC_FLOW_APPROACH_SETS").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = pair.Split('=', 2);
            foreach (string file in Directory.GetFiles(kv[1].Trim(), "ours-seed-*.zycomp").OrderBy(f => f, StringComparer.Ordinal))
            {
                var (comp, _) = Zylafaun.Services.Serialization.CompositionFileService.Load(file);
                if (HarmonicCogencyService.DetermineModeAndFinal(comp) is not { } mf) continue;
                var channels = HarmonicCogencyService.DefaultChannelIndices(comp);
                ours.Add((PA.Movement)build.Invoke(null, new object[] { comp, channels, mf.Mode, mf.FinalPc })!);
            }
        }
        if (ours.Count > 0) sets.Add(("ours", ours));

        string[] degree = { "1", "b2", "2", "b3", "3", "4", "#4", "5", "b6", "6", "b7", "7" };
        string Deg(int semis) => degree[((semis % 12) + 12) % 12];
        string Way(int fromAbove) => fromAbove switch
        {
            7 => "from the fifth", 5 => "from the fourth", 1 or 2 => "by step from above", _ => "another way",
        };
        string Top(Dictionary<string, int> counts, int of, int keep = 8) => string.Join(", ",
            counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(keep)
                .Select(kv => $"{kv.Key} {100.0 * kv.Value / of:0}"));

        var sb = new StringBuilder();
        sb.AppendLine("# The voices above the lowest at the last sonority, by the lowest voice's way in");
        sb.AppendLine();
        sb.AppendLine("Shares in % of the pieces in the row (upper-voice motions: % of the upper voices). "
            + "\"held\" = the voice's closing note began before the last sonority's onset.");
        sb.AppendLine();
        foreach (var (label, movements) in sets)
        {
            sb.AppendLine($"## {label}");
            sb.AppendLine();
            sb.AppendLine("| mode | way in | pieces | share | lowest voice's move | a voice rises by step onto the final | last sonority with a major third | top voice | every upper voice |");
            var register = new StringBuilder();
            register.AppendLine("| mode | pieces | lowest voice's range, median semitones | its closing note above its lowest note: quartiles | closing on its lowest note, % | its approach above its lowest note: quartiles |");
            register.AppendLine("|---|---|---|---|---|---|");
            var thirdTable = new StringBuilder();
            thirdTable.AppendLine("| mode | way in | voices on the major third | how they reach it, % of those voices | the same, voices |");
            thirdTable.AppendLine("|---|---|---|---|---|");
            // Which voice holds the major third (the last-close procedure by mode, 2026-11-21):
            // the voices counted from the top by their closing pitch.
            var placeTable = new StringBuilder();
            placeTable.AppendLine("| mode | pieces with a major third | voices on it | the top voice | the second from the top | the third from the top | the top voice holds it, % of those pieces |");
            placeTable.AppendLine("|---|---|---|---|---|---|---|");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var group in movements.GroupBy(m => m.Mode).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var aboveMin = new List<int>(); var approachAboveMin = new List<int>(); var span = new List<int>();
                var thirdByWay = new Dictionary<string, int>();
                var thirdApproach = new Dictionary<string, Dictionary<string, int>>();
                var thirdPlace = new int[3]; int thirdPieces = 0, thirdOnTop = 0;
                var rows = new Dictionary<string, (int Pieces, Dictionary<string, int> Bass, int Cantizans,
                    Dictionary<string, int> TopVoice, Dictionary<string, int> Upper, int UpperCount)>();
                int total = 0;
                foreach (var mov in group)
                {
                    long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
                    var closing = new List<(int Close, int? Before, bool Held)>();
                    foreach (var v in mov.Voices)
                    {
                        var n = v.NoteAt(lastOn + 1);
                        if (n is null) continue;
                        int at = v.Notes.IndexOf(n);
                        closing.Add((n.Pitch, at > 0 ? v.Notes[at - 1].Pitch : null, n.OnTick < lastOn));
                    }
                    if (closing.Count < 2) continue;
                    total++;
                    int lowest = closing.Min(c => c.Close);
                    int lowAt = closing.FindIndex(c => c.Close == lowest);
                    {
                        var lowVoice = mov.Voices.First(v => v.NoteAt(lastOn + 1) is { } ln && ln.Pitch == lowest);
                        int vMin = lowVoice.Notes.Min(n => n.Pitch), vMax = lowVoice.Notes.Max(n => n.Pitch);
                        aboveMin.Add(lowest - vMin); span.Add(vMax - vMin);
                        if (closing[lowAt].Before is int ab) approachAboveMin.Add(ab - vMin);
                    }
                    var low = closing[lowAt];
                    string way = low.Before is int lb ? Way((((lb - lowest) % 12) + 12) % 12) : "another way";
                    if (!rows.TryGetValue(way, out var row))
                        row = (0, new Dictionary<string, int>(), 0, new Dictionary<string, int>(), new Dictionary<string, int>(), 0);
                    row.Pieces++;
                    string[] names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
                    string Name(int pitch) => names[((pitch % 12) + 12) % 12] + (pitch / 12 - 1);
                    string bassMove = low.Before is int b ? $"{Name(b)}>{Name(lowest)}" : "none";
                    row.Bass[bassMove] = row.Bass.GetValueOrDefault(bassMove) + 1;
                    var uppers = closing.Where((c, i) => i != lowAt).ToList();
                    bool cantizans = false;
                    string Motion((int Close, int? Before, bool Held) c) => c.Before is not int f
                        ? $"? > {Deg(c.Close - lowest)}"
                        : $"{Deg(f - lowest)}>{Deg(c.Close - lowest)} {c.Close - f:+0;-0;0}{(c.Held ? " held" : "")}";
                    foreach (var c in uppers)
                    {
                        string m = Motion(c);
                        row.Upper[m] = row.Upper.GetValueOrDefault(m) + 1;
                        row.UpperCount++;
                        if (c.Before is int f && (((c.Close - lowest) % 12) + 12) % 12 == 0 && c.Close - f is 1 or 2)
                            cantizans = true;
                    }
                    if (cantizans) row.Cantizans++;
                    if (uppers.Any(c => (((c.Close - lowest) % 12) + 12) % 12 == 4)) thirdByWay[way] = thirdByWay.GetValueOrDefault(way) + 1;
                    // The place, counted from the top by closing pitch, of each voice on the major third.
                    {
                        var fromTop = uppers.OrderByDescending(c => c.Close).ToList();
                        bool any = false;
                        for (int place = 0; place < fromTop.Count; place++)
                        {
                            if ((((fromTop[place].Close - lowest) % 12) + 12) % 12 != 4) continue;
                            thirdPlace[Math.Min(place, 2)]++;
                            any = true;
                        }
                        if (any) thirdPieces++;
                        if (fromTop.Count > 0 && (((fromTop[0].Close - lowest) % 12) + 12) % 12 == 4) thirdOnTop++;
                    }
                    // How each voice closing on the major third reaches it (the fallback
                    // order of the piece's last close, 2026-11-19 night): its previous
                    // note's degree above the lowest closing tone and the signed motion.
                    foreach (var c in uppers.Where(c => (((c.Close - lowest) % 12) + 12) % 12 == 4))
                    {
                        string m = c.Held ? "held" : c.Before is not int f ? "none" : $"{Deg(f - lowest)}>3 {c.Close - f:+0;-0;0}";
                        if (!thirdApproach.TryGetValue(way, out var counts)) thirdApproach[way] = counts = new Dictionary<string, int>();
                        counts[m] = counts.GetValueOrDefault(m) + 1;
                        if (!thirdApproach.TryGetValue("every way", out var all)) thirdApproach["every way"] = all = new Dictionary<string, int>();
                        all[m] = all.GetValueOrDefault(m) + 1;
                    }
                    var top = closing.OrderByDescending(c => c.Close).First();
                    string tm = Motion(top);
                    row.TopVoice[tm] = row.TopVoice.GetValueOrDefault(tm) + 1;
                    rows[way] = row;
                }
                foreach (string way in new[] { "from the fifth", "from the fourth", "by step from above", "another way" })
                {
                    if (!rows.TryGetValue(way, out var r)) continue;
                    sb.AppendLine($"| {group.Key} | {way} | {r.Pieces} | {100.0 * r.Pieces / total:0} | {Top(r.Bass, r.Pieces, 4)} | "
                        + $"{100.0 * r.Cantizans / r.Pieces:0} | {100.0 * thirdByWay.GetValueOrDefault(way) / r.Pieces:0} | {Top(r.TopVoice, r.Pieces, 5)} | {Top(r.Upper, r.UpperCount, 8)} |");
                }
                foreach (string way in new[] { "from the fifth", "from the fourth", "by step from above", "another way", "every way" })
                {
                    if (!thirdApproach.TryGetValue(way, out var counts)) continue;
                    int voices = counts.Values.Sum();
                    thirdTable.AppendLine($"| {group.Key} | {way} | {voices} | {Top(counts, voices, 10)} | "
                        + string.Join(", ", counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key} {kv.Value}")) + " |");
                }
                {
                    int onIt = thirdPlace.Sum();
                    string P(int n) => onIt == 0 ? "-" : $"{n} ({100.0 * n / onIt:0}%)";
                    placeTable.AppendLine($"| {group.Key} | {thirdPieces} | {onIt} | {P(thirdPlace[0])} | {P(thirdPlace[1])} | {P(thirdPlace[2])} | {(thirdPieces == 0 ? "-" : $"{100.0 * thirdOnTop / thirdPieces:0}")} |");
                }
                string Q(List<int> xs) { if (xs.Count == 0) return "-"; var s = xs.OrderBy(x => x).ToList(); return $"{s[s.Count / 4]} / {s[s.Count / 2]} / {s[3 * s.Count / 4]}"; }
                register.AppendLine($"| {group.Key} | {aboveMin.Count} | {(span.Count == 0 ? "-" : span.OrderBy(x => x).ElementAt(span.Count / 2).ToString())} | {Q(aboveMin)} | {(aboveMin.Count == 0 ? 0 : 100.0 * aboveMin.Count(x => x == 0) / aboveMin.Count):0} | {Q(approachAboveMin)} |");
            }
            sb.AppendLine();
            sb.AppendLine("Where the lowest voice stands at the close (semitones above the lowest note it sings in the piece; quartiles = first / median / third):");
            sb.AppendLine();
            sb.Append(register).AppendLine();
            sb.AppendLine("How the voice on the last sonority's major third reaches it (\"4>3 -1\" = from the fourth above the lowest tone down a semitone; \"held\" = sounding before the last onset):");
            sb.AppendLine();
            sb.Append(thirdTable).AppendLine();
            sb.AppendLine("Which voice holds the last sonority's major third (the voices above the lowest counted from the top by their closing pitch; shares of the voices on the third):");
            sb.AppendLine();
            sb.Append(placeTable).AppendLine();
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>The movement's reduced root trace and obligations, as the service runs them
    /// (no cadence anchors); the rows are left unscored on the piece.</summary>
    private static Piece Trace(PA.Movement mov, string name)
    {
        var acc = new RT.Acc();
        RT.ProcessReduced(mov, new List<long>(), acc, new Dictionary<string, int>());
        RT.Reweight(acc, HC.ShippedDistTable());
        var rows = HC.BuildRows(mov, acc.Union);
        HC.MarkDissonanceCaptures(mov, rows, new HC.DissonanceTallies());
        double q = PA.NoteValue.Tpq;
        long first = mov.Voices.SelectMany(v => v.Notes).Min(n => n.OnTick);
        long last = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OffTick);
        var piece = new Piece
        {
            Name = name, Mode = mov.Mode, FinalPc = mov.FinalPc, Voices = mov.Voices.Count,
            SoundingQ = acc.Sounding / q,
            RootlessQ = acc.KindTicks.GetValueOrDefault("rootless") / q,
            LengthQ = (last - first) / q,
            Rows = rows,
        };
        foreach (var n in mov.Voices.SelectMany(v => v.Notes))
            piece.NoteTime[((n.Pitch - mov.FinalPc) % 12 + 12) % 12] += (n.OffTick - n.OnTick) / q;
        {
            // The last sonority's third, read above its own lowest tone.
            long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
            var closing = mov.Voices.Select(v => v.NoteAt(lastOn)).Where(n => n != null)
                .Select(n => n!.Pitch).OrderBy(p => p).ToList();
            var above = closing.Select(p => (p - closing[0]) % 12).ToHashSet();
            piece.ClosingThird = above.Contains(4) ? "major" : above.Contains(3) ? "minor" : "none";
        }
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            piece.Events.Add(new Ev
            {
                Index = i,
                StartQ = r.E.Start / q, DurQ = r.E.Dur / q, Deg = r.Deg, RootPc = r.E.RootPc,
                Stretch = r.Stretch, IdxInStretch = r.IdxInStretch, EventsToClose = r.EventsToClose,
                Decile = r.Decile, HRootPc = r.E.HRootPc, Quality = r.E.Quality, Position = r.E.Position,
                Kind = r.E.Kind, DissonanceReleaseKind = r.DissonanceReleaseKind, FifthPresent = r.E.FifthPresent,
                DissonanceRelease = r.DissonanceRelease, Weight = r.E.Weight, HStrength = r.E.HStrength,
                MoveIn = r.IdxInStretch >= 1 ? RT.Fold(r.E.RootPc - rows[i - 1].E.RootPc) : int.MinValue,
            });
        }
        return piece;
    }

    private static void CopyScores(Piece piece, bool heldOut)
    {
        for (int k = 0; k < piece.Rows.Count; k++)
        {
            var e = piece.Events[k];
            var r = piece.Rows[k];
            if (heldOut) { e.SFh = r.SF; e.SRh = r.SR; e.Rh = r.R; }
            else { e.SF = r.SF; e.SR = r.SR; e.R = r.R; e.SIntra = r.SIntra; }
        }
    }

    private static List<Ev> All(List<Piece> set) => set.SelectMany(p => p.Events).ToList();

    /// <summary>The events entered by a root move inside a stretch (every event but a stretch's first).</summary>
    private static List<Ev> Moved(List<Piece> set)
        => set.SelectMany(p => p.Events).Where(e => e.MoveIn != int.MinValue).ToList();

    private static double Share(List<Ev> events, Func<Ev, bool> test)
        => events.Count == 0 ? double.NaN : 100.0 * events.Count(test) / events.Count;

    private static double ShareOf(IEnumerable<double> values, Func<double, bool> test)
    {
        var v = values.Where(x => !double.IsNaN(x)).ToList();
        return v.Count == 0 ? double.NaN : 100.0 * v.Count(test) / v.Count;
    }

    private static double Mean(IEnumerable<double> values)
    {
        var v = values.Where(x => !double.IsNaN(x)).ToList();
        return v.Count == 0 ? double.NaN : v.Average();
    }

    private static double Sd(IEnumerable<double> values)
    {
        var v = values.Where(x => !double.IsNaN(x)).ToList();
        if (v.Count < 2) return double.NaN;
        double m = v.Average();
        return Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Count - 1));
    }

    private static double Median(IEnumerable<double> values)
    {
        var v = values.Where(x => !double.IsNaN(x)).OrderBy(x => x).ToList();
        return v.Count == 0 ? double.NaN : Quantile(v, 0.5);
    }

    /// <summary>Quantile of an ascending list, linear between neighbours.</summary>
    private static double Quantile(List<double> sorted, double q)
    {
        if (sorted.Count == 0) return double.NaN;
        double at = q * (sorted.Count - 1);
        int lo = (int)Math.Floor(at), hi = Math.Min(sorted.Count - 1, lo + 1);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (at - lo);
    }

    /// <summary>Ours against the corpus figure, as a signed percentage of the corpus figure.</summary>
    private static string Dev(double ours, double corpus)
        => double.IsNaN(ours) || double.IsNaN(corpus) || Math.Abs(corpus) < 1e-9
            ? "-" : $"{100.0 * (ours - corpus) / Math.Abs(corpus):+0;-0;0}%";
}
