using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (MELODY_DUMP_AGENT a stored agent's name, _SEEDS how many,
/// _SECONDS per seed, _OUT the notes file), 2026-11-15, his "this really has gone backwards
/// badly": the Audit's deployment (a commissioned chant, the stored agent) on seeds 1..N,
/// every written piece's notes put out as plain text so the SAME file can be written from
/// the source of an earlier commit and measured beside today's by MelodyLineMeasureProbe.
/// Uses only what both sources hold.
/// </summary>
public class MelodyLineDumpProbe
{
    [Fact]
    public void Dump()
    {
        string? agentName = Environment.GetEnvironmentVariable("MELODY_DUMP_AGENT");
        if (string.IsNullOrEmpty(agentName)) return;
        int seeds = int.Parse(Environment.GetEnvironmentVariable("MELODY_DUMP_SEEDS") ?? "32");
        // MELODY_DUMP_FIRSTSEED: the first seed (default 1); MELODY_DUMP_TRACE_OUT: the C146 traces
        // of the piece's last close (the planner's drawn way and what refused a planned tone).
        int firstSeed = int.TryParse(Environment.GetEnvironmentVariable("MELODY_DUMP_FIRSTSEED"), out int fs) && fs > 0 ? fs : 1;
        var closeTrace = new System.Collections.Concurrent.ConcurrentQueue<string>();
        string traceOut = Environment.GetEnvironmentVariable("MELODY_DUMP_TRACE_OUT") ?? "";
        if (traceOut.Length > 0)
        {
            Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassTrace = s => closeTrace.Enqueue("plan " + s);
            JointVoiceSearchEngine.ProbeLastPhrasePinRefusals = s => closeTrace.Enqueue("refused " + s);
        }
        double seconds = double.Parse(Environment.GetEnvironmentVariable("MELODY_DUMP_SECONDS") ?? "90");
        string outPath = Environment.GetEnvironmentVariable("MELODY_DUMP_OUT") ?? "melody-dump.txt";
        ulong w = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        var agent = CounterpointAgentLibrary.Instance.All.First(a => a.Name == agentName);
        // C139 trace: MELODY_DUMP_FULL_SUSPENSIONS=off = the agent's plan with no suspension
        // staged at a full close; MELODY_DUMP_EVADE_FULL=on = a full close may still be evaded.
        if (Environment.GetEnvironmentVariable("MELODY_DUMP_FULL_SUSPENSIONS") == "off")
        {
            var plan = agent.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault;
            agent = agent with { PlanSettings = plan with { Cadence = plan.Cadence with { SuspensionsAtFullGrades = false } } };
        }
        Zylafaun.Services.Generators.Counterpoint.Texture.SeamPlanner.ProbeEvadeFullCloses =
            Environment.GetEnvironmentVariable("MELODY_DUMP_EVADE_FULL") == "on";
        // MELODY_DUMP_SUSP_MIN = minim | semibreve: a cadence suspension staged only where the
        // chant's two notes before the close are each at least that long.
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeSuspensionMinGivenLength =
            Environment.GetEnvironmentVariable("MELODY_DUMP_SUSP_MIN") switch
            {
                "minim" => (long)(w / 2),
                "semibreve" => (long)w,
                "none" => -1,   // no length test, as before C139's third amendment
                _ => 0,         // the ruling's semibreve
            };
        // C140 sixth amendment / C105 third amendment (2026-11-18): MELODY_DUMP_MISFIT =
        // 'ignore' or the list's options by name, comma-separated (unset = the agent's list);
        // MELODY_DUMP_MELODY_UNTESTED=on = figures not tested against the given melody.
        string misfit = Environment.GetEnvironmentVariable("MELODY_DUMP_MISFIT") ?? "";
        MultiVoiceComposer.ProbeMisfitListIgnored = misfit == "ignore";
        MultiVoiceComposer.ProbeMisfitOrder = misfit is "" or "ignore" ? null
            : misfit.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => Enum.Parse<FigureMisfitOption>(s.Trim())).ToList();
        MultiVoiceComposer.ProbeFiguresMelodyUntested =
            Environment.GetEnvironmentVariable("MELODY_DUMP_MELODY_UNTESTED") == "on";
        // C139 trace (2026-11-18, the Audit's drop from 29 of 32 to 9): MELODY_DUMP_FULL_ON_FINAL=off
        // = no Full close where the chant lands on the final (the grades as before C139).
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeNoFullOnFinal =
            Environment.GetEnvironmentVariable("MELODY_DUMP_FULL_ON_FINAL") == "off";
        // MELODY_DUMP_CADENCE_MELODY=on = the staged cadence suspensions tested against the
        // given melody too (C139 second amendment's test, the cantus included).
        MultiVoiceComposer.ProbeCadenceMelodyTested =
            Environment.GetEnvironmentVariable("MELODY_DUMP_CADENCE_MELODY") == "on";
        int suspensionsKept = 0, suspensionsDropped = 0;
        // C141: MELODY_DUMP_AUGMENTED=allowed = the augmented fifth between voices not refused.
        JointVoiceSearchEngine.ProbeAugmentedFifthAllowed =
            Environment.GetEnvironmentVariable("MELODY_DUMP_AUGMENTED") == "allowed";
        // C143 to C145 (2026-11-19, the Harmonic Flow thread): MELODY_DUMP_C143=off = the endings
        // as before the ruling (the last point on the final 28 times in 37, no major third
        // planned at the piece's close, no price or rule there); =noclose = only the price and
        // the approach rule at the piece's closing attack off; MELODY_DUMP_C144=off = no price on the third in the
        // lowest voice; MELODY_DUMP_C145=off = no price on either form of B.
        string c143 = Environment.GetEnvironmentVariable("MELODY_DUMP_C143") ?? "";
        if (c143 == "off")
        {
            MultiVoiceComposer.ProbeFormOptions = Zylafaun.Services.Generators.Counterpoint.Form.FormPlannerOptions.PracticeDefault;
            Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastSonorityMajorThirdShare = -1;
        }
        if (c143 is "off" or "noclose") JointVoiceSearchEngine.ProbeLastSonorityOtherTonesRefused = false;
        if (Environment.GetEnvironmentVariable("MELODY_DUMP_C144") == "off") JointVoiceSearchEngine.ProbeThirdInBassPrice = 0;
        if (Environment.GetEnvironmentVariable("MELODY_DUMP_C145") == "off") JointVoiceSearchEngine.ProbeFormPricePerBit = 0;
        if (Environment.GetEnvironmentVariable("MELODY_DUMP_C146") == "off") Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassWaysOff = true;
        // MELODY_DUMP_C147=off: the major third open to any voice at the close, priced only.
        if (Environment.GetEnvironmentVariable("MELODY_DUMP_C147") == "off") JointVoiceSearchEngine.ProbeLastSonorityUnplannedMajorThirdRefused = false;
        // MELODY_DUMP_SEEDINCREMENT=off: no increments of the seed (the behaviour before ruling C151).
        Zylafaun.Services.Composing.MultiVoiceComposer.ProbeSeedIncrementManner = Environment.GetEnvironmentVariable("MELODY_DUMP_SEEDINCREMENT") == "off"
            ? Zylafaun.Services.Composing.MultiVoiceComposer.SeedIncrementManner.None : null;
        // MELODY_DUMP_PHRASELENGTH = off (every phrase the same work allowance, the state before
        // the C135 first amendment) | n (in place of its 10 bars).
        JointVoiceSearchEngine.ProbePlacementsPerPhraseUpToBars = Environment.GetEnvironmentVariable("MELODY_DUMP_PHRASELENGTH") switch
        {
            "off" => 0,
            { Length: > 0 } upTo => double.Parse(upTo, System.Globalization.CultureInfo.InvariantCulture),
            _ => null,
        };
        // C74 second and third amendments: MELODY_DUMP_FUTUREPIN = before (the future-pin
        // gate as before both: fourths and fifths swapped under a planned tone, a fourth
        // refused) | refused (the interval the right way up, a fourth against the planned
        // tone still refused: the second amendment alone); unset = as built.
        string futurePin = Environment.GetEnvironmentVariable("MELODY_DUMP_FUTUREPIN") ?? "";
        JointVoiceSearchEngine.ProbeFuturePinAsBefore = futurePin == "before";
        JointVoiceSearchEngine.ProbeFuturePinFourthRefused = futurePin == "refused";
        // byvoice (a trial): a fourth refused only where its lower tone is the lowest voice's.
        JointVoiceSearchEngine.ProbeFuturePinFourthByVoice = futurePin == "byvoice";
        var blocks = new string[seeds];
        Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
        {
            long seed = i + firstSeed;
            var sb = new StringBuilder();
            MultiVoiceComposer.ProbeMisfitTally = t => sb.AppendLine(
                $"# seed {seed} MISFIT drawn {t.FitAsDrawn + t.Misfits}, fit as drawn {t.FitAsDrawn}, moved {t.Moved}, "
                + $"other pair {t.OtherPair}, shortened {t.Shortened}, substituted {t.Substituted}, "
                + $"left out {t.LeftOut}, awaiting the user {t.AwaitingUser.Count}");
            MultiVoiceComposer.ProbeSuspensionsFitted = (kept, dropped) =>
            {
                sb.AppendLine($"# seed {seed} STAGED kept {kept}, dropped {dropped}");
                System.Threading.Interlocked.Add(ref suspensionsKept, kept);
                System.Threading.Interlocked.Add(ref suspensionsDropped, dropped);
            };
            // C147 trace (2026-11-20, why a sounding chant ends a piece on the minor third):
            // MELODY_DUMP_DECISIONS = "fromBar,toBar" writes every decision of the search whose
            // note starts in those bars (D| lines: what sounds, what survives, what refused) and
            // each writing of the close once more (W| lines), in the seed's own block.
            if ((Environment.GetEnvironmentVariable("MELODY_DUMP_DECISIONS") ?? "").Split(',') is [var fromBar, var toBar])
            {
                JointVoiceSearchEngine.ProbeDecisionTraceFrom = (long.Parse(fromBar) - 1) * (long)w;
                JointVoiceSearchEngine.ProbeDecisionTraceTo = long.Parse(toBar) * (long)w;
                JointVoiceSearchEngine.ProbeDecisionTrace = line => sb.AppendLine("D|" + line);
                MultiVoiceComposer.ProbeCloseWrittenAgain = line => sb.AppendLine("W|" + line);
            }
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
                    new CounterpointRequest(agent, seed,
                        Commissioner: new GregorianCantusFirmusCommissioner(),
                        TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(seconds), _ => false),
                        CaptureAnnotations: false));
                if (!result.Success || result.Piece is null)
                {
                    sb.AppendLine($"# seed {seed}: not written; {result.Message.Split('\n')[0]}");
                }
                else
                {
                    sb.AppendLine($"P|seed {seed}|{w / 4}");
                    // C147: the last chord written with one of its rules lifted.
                    if (result.Piece.LastChordLapse is { } lapse)
                        sb.AppendLine($"# seed {seed}: lapse: {lapse}");
                    sb.AppendLine("V|given|Cantus firmus");
                    foreach (var e in result.Piece.CantusFirmus.OrderBy(e => e.StartChronons))
                        sb.AppendLine($"N|{e.StartChronons}|{e.LengthChronons}|{e.Pitch}");
                    foreach (var v in result.Piece.Voices)
                    {
                        sb.AppendLine($"V|written|{v.Name}");
                        foreach (var e in v.Events.OrderBy(e => e.StartChronons))
                            sb.AppendLine($"N|{e.StartChronons}|{e.LengthChronons}|{e.Pitch}");
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine($"# seed {seed}: THREW {ex.GetType().Name}: {ex.Message.Split('\n')[0]}");
            }
            MultiVoiceComposer.ProbeMisfitTally = null;
            MultiVoiceComposer.ProbeSuspensionsFitted = null;
            JointVoiceSearchEngine.ProbeDecisionTrace = null;
            MultiVoiceComposer.ProbeCloseWrittenAgain = null;
            blocks[i] = sb.ToString();
        });
        MultiVoiceComposer.ProbeMisfitListIgnored = false;
        MultiVoiceComposer.ProbeMisfitOrder = null;
        MultiVoiceComposer.ProbeFiguresMelodyUntested = false;
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeNoFullOnFinal = false;
        MultiVoiceComposer.ProbeCadenceMelodyTested = false;
        JointVoiceSearchEngine.ProbeAugmentedFifthAllowed = false;
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeSuspensionMinGivenLength = 0;
        Zylafaun.Services.Generators.Counterpoint.Texture.SeamPlanner.ProbeEvadeFullCloses = false;
        MultiVoiceComposer.ProbeFormOptions = null;
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastSonorityMajorThirdShare = null;
        JointVoiceSearchEngine.ProbeLastSonorityOtherTonesRefused = null;
        JointVoiceSearchEngine.ProbeLastSonorityUnplannedMajorThirdRefused = null;
        JointVoiceSearchEngine.ProbeFuturePinAsBefore = false;
        JointVoiceSearchEngine.ProbeFuturePinFourthRefused = false;
        JointVoiceSearchEngine.ProbeFuturePinFourthByVoice = false;
        JointVoiceSearchEngine.ProbeThirdInBassPrice = null;
        JointVoiceSearchEngine.ProbeFormPricePerBit = null;
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassWaysOff = false;
        Zylafaun.Services.Composing.MultiVoiceComposer.ProbeSeedIncrementManner = null;
        JointVoiceSearchEngine.ProbePlacementsPerPhraseUpToBars = null;
        Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeLastBassTrace = null;
        JointVoiceSearchEngine.ProbeLastPhrasePinRefusals = null;
        if (traceOut.Length > 0) File.WriteAllLines(traceOut, closeTrace);
        File.WriteAllText(outPath, string.Concat(blocks));
    }
}
