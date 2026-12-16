using System;
using System.Collections.Generic;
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
using PA = PalestrinaAnalysis;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (GENERATED_FOURTH_OUT set), his "yes." 2026-11-01 to
/// measuring whether the generator ever writes Jeppesen's consonant fourth (RULINGS C99):
/// the Late Renaissance polyphony preset deployed headlessly over a run of seeds
/// (GENERATED_FOURTH_SEEDS, default 40; _VOICES "above+below", default "2+1" = four
/// voices with the Cantus line; _SECONDS per piece, default 60), each solved piece read
/// exactly as the Harmonic Flow Analysis window reads a composition
/// (HarmonicCogencyService.BuildMovement), and the §4 grammar asked for its consonant
/// fourths, its suspensions and the cadences. GENERATED_FOURTH_CORPUS = a corpus root
/// gives the same counts over the corpus beside them, all movements and the four-voice
/// ones apart. Also counted: every tone struck on a weak minim a perfect fourth over the
/// lowest other sounding voice, whatever follows, and how many of those are held across
/// the next strong minim — whether the engine writes the figure's entry at all.
/// </summary>
public class GeneratedConsonantFourthProbe
{
    private sealed class Tally
    {
        public int Pieces, Cadences, CadencesWithSuspension, ConsonantFourths, FourthsAtCadence,
            Suspensions, WeakFourthStrikes, WeakFourthStrikesHeld, Notes, NotesHeldOverTheSemibreve, MinimToBreveRests, HeldOverNotesSuspended;
        public double Semibreves;
        public readonly List<string> Examples = new();

        public int AgentsByCantus, AgentsByFree, HeldOverStruck, HeldOverStruckByFree;
        public readonly (int Held, int Suspended, int StepDown)[] ByPos = new (int, int, int)[3];
        public readonly int[,] NextAfterHeld = new int[3, 6];

        // C113's measurement: the striking voice (the analyzer's agent of a suspension) at
        // the held note's resolution onset — read as obj\suspension-agent-at-resolution.ps1
        // read the corpus: holds (no onset of its own there), moves by step (two semitones
        // or fewer from its strike note), leaps; lands on the resolution tone in unison, or
        // at an octave of it.
        public int Agents, AgentHolds, AgentSteps, AgentLeaps, AgentUnison, AgentUnisonByLeap, AgentOctave;
        // 2026-11-05 (bar 51 of seed 5433): a striker that HOLDS its strike note through the
        // resolution and is thereby in unison with the resolution tone, or at an octave of it
        // — the case the attack-only counts above never saw.
        public int AgentHoldUnison, AgentHoldOctave;
        public readonly List<string> AgentCases = new();
        public readonly List<string> AgentHoldCases = new();
        // By where the strike falls: [0] on a semibreve line (the C101 form), [1] off it;
        // each: agents, holds, steps, leaps, octaves.
        public readonly int[,] AgentsByStrikePlace = new int[2, 5];

        public string AgentPlaceRow(string name)
        {
            var sbr = new StringBuilder($"| {name} |");
            for (int p = 0; p < 2; p++)
            {
                int n = AgentsByStrikePlace[p, 0];
                sbr.Append(n == 0 ? " - |" : $" {n}: hold {100.0 * AgentsByStrikePlace[p, 1] / n:0}%, step {100.0 * AgentsByStrikePlace[p, 2] / n:0}%, leap {100.0 * AgentsByStrikePlace[p, 3] / n:0}%, octave {AgentsByStrikePlace[p, 4]} |");
            }
            return sbr.ToString();
        }

        public string AgentRow(string name)
        {
            string P(int n) => Agents == 0 ? "-" : $"{100.0 * n / Agents:0.0}%";
            string P2(int n) => Agents == 0 ? "-" : $"{100.0 * n / Agents:0.00}%";
            return $"| {name} | {Agents} | {P(AgentHolds)} | {P(AgentSteps)} | {P(AgentLeaps)} | {AgentUnison} ({P2(AgentUnison)}; by leap {AgentUnisonByLeap}) | {AgentOctave} ({P2(AgentOctave)}) | {AgentHoldUnison} ({P2(AgentHoldUnison)}) | {AgentHoldOctave} ({P2(AgentHoldOctave)}) |";
        }

        public string NextRow(string name)
        {
            var sbr = new StringBuilder($"| {name} |");
            for (int p = 0; p < 3; p++)
            {
                int total = 0;
                for (int c = 0; c < 6; c++) total += NextAfterHeld[p, c];
                sbr.Append(' ');
                for (int c = 0; c < 6; c++)
                    sbr.Append(total == 0 ? "- " : $"{100.0 * NextAfterHeld[p, c] / total:0}{(c < 5 ? "/" : " ")}");
                sbr.Append('|');
            }
            return sbr.ToString();
        }

        public string PositionRow(string name)
        {
            string P((int Held, int Suspended, int StepDown) c)
                => c.Held == 0 ? "-" : $"{c.Held}: {100.0 * c.Suspended / c.Held:0.0}% suspension, {100.0 * c.StepDown / c.Held:0.0}% step down next";
            return $"| {name} | {P(ByPos[0])} | {P(ByPos[1])} | {P(ByPos[2])} |";
        }

        public void Add(PA.Movement mov, string label, int cantusChannel = int.MinValue)
        {
            var dissonances = PA.DissonanceAnalyzer.Analyze(mov);
            var agentsAtTick = new Dictionary<long, List<PA.DissonanceEvent>>();
            foreach (var ev in dissonances)
                if (ev.Kind == "agent-of-suspension" && ev.VoiceIndex >= 0)
                {
                    if (mov.Voices[ev.VoiceIndex].Channel == cantusChannel) AgentsByCantus++;
                    else AgentsByFree++;
                    if (!agentsAtTick.TryGetValue(ev.Tick, out var list)) agentsAtTick[ev.Tick] = list = new();
                    list.Add(ev);
                }
            Pieces++;
            Semibreves += mov.LastOffTick / (double)(4 * PA.NoteValue.Tpq);
            var cadences = PA.CadenceAnalyzer.Analyze(mov);
            Cadences += cadences.Count;
            CadencesWithSuspension += cadences.Count(c => c.Susp != PA.SuspensionKind.None);
            var arrivals = cadences.Select(c => c.T).ToHashSet();
            var suspOnsets = cadences.Where(c => c.SuspOnset >= 0).Select(c => c.SuspOnset).ToHashSet();

            var suspendedNotes = new HashSet<(int, int)>();
            foreach (var ev in dissonances)
            {
                if (!ev.Struck && ev.Kind == "suspension")
                {
                    Suspensions++;
                    suspendedNotes.Add((ev.VoiceIndex, ev.NoteIndex));
                    // C113: each agent struck at this suspension's dissonant moment,
                    // at the held note's resolution onset.
                    var heldVoice = mov.Voices[ev.VoiceIndex];
                    var held = heldVoice.Notes[ev.NoteIndex];
                    var resolution = ev.NoteIndex + 1 < heldVoice.Notes.Count
                        && heldVoice.Notes[ev.NoteIndex + 1].OnTick - held.OffTick <= PA.NoteValue.Semiminim
                        ? heldVoice.Notes[ev.NoteIndex + 1] : null;
                    if (resolution is not null && agentsAtTick.TryGetValue(ev.Tick, out var agents))
                        foreach (var ag in agents)
                        {
                            if (ag.VoiceIndex == ev.VoiceIndex) continue;
                            var agentVoice = mov.Voices[ag.VoiceIndex];
                            var strike = agentVoice.Notes[ag.NoteIndex];
                            Agents++;
                            int place = ev.Tick % (4 * PA.NoteValue.Tpq) == 0 ? 0 : 1;
                            AgentsByStrikePlace[place, 0]++;
                            int i1 = agentVoice.IndexOfNoteAt(held.OffTick);
                            var after = i1 >= 0 && agentVoice.Notes[i1].OnTick == held.OffTick ? agentVoice.Notes[i1] : null;
                            if (after is null)
                            {
                                AgentHolds++; AgentsByStrikePlace[place, 1]++;
                                // The striker's note still sounding at the resolution (its strike
                                // note held through, or a later note of its own begun before the
                                // resolution): in unison with the resolution tone, or at an octave.
                                var standing = i1 >= 0 ? agentVoice.Notes[i1] : null;
                                string? holdLanding = null;
                                if (standing is not null && standing.Pitch == resolution.Pitch) { AgentHoldUnison++; holdLanding = "unison, held through"; }
                                else if (standing is not null && (standing.Pitch - resolution.Pitch) % 12 == 0) { AgentHoldOctave++; holdLanding = "octave, held through"; }
                                if (holdLanding is not null && AgentHoldCases.Count < 60)
                                    AgentHoldCases.Add($"{label} bar {held.OffTick / (4 * PA.NoteValue.Tpq) + 1}: {agentVoice.Name} {strike.Pitch} standing {standing!.Pitch} against {heldVoice.Name} {held.Pitch}->{resolution.Pitch} ({holdLanding}; "
                                        + $"struck {(place == 0 ? "on" : "off")} the line at crotchet {ev.Tick / PA.NoteValue.Tpq}, held from crotchet {held.OnTick / PA.NoteValue.Tpq}, resolved at {held.OffTick / PA.NoteValue.Tpq}; "
                                        + $"the striker's note {strike.OnTick / PA.NoteValue.Tpq}-{strike.OffTick / PA.NoteValue.Tpq})");
                                continue;
                            }
                            int move = Math.Abs(after.Pitch - strike.Pitch);
                            if (move <= 2) { AgentSteps++; AgentsByStrikePlace[place, 2]++; } else { AgentLeaps++; AgentsByStrikePlace[place, 3]++; }
                            string? landing = null;
                            if (after.Pitch == resolution.Pitch) { AgentUnison++; if (move > 2) AgentUnisonByLeap++; landing = "unison"; }
                            else if ((after.Pitch - resolution.Pitch) % 12 == 0) { AgentOctave++; AgentsByStrikePlace[place, 4]++; landing = "octave"; }
                            if (landing is not null && AgentCases.Count < 40)
                                AgentCases.Add($"{label} bar {held.OffTick / (4 * PA.NoteValue.Tpq) + 1}: {agentVoice.Name} {strike.Pitch}->{after.Pitch} against {heldVoice.Name} {held.Pitch}->{resolution.Pitch} ({landing}; "
                                    + $"struck {(place == 0 ? "on" : "off")} the line at crotchet {ev.Tick / PA.NoteValue.Tpq}, held from crotchet {held.OnTick / PA.NoteValue.Tpq}, resolved at {held.OffTick / PA.NoteValue.Tpq}; "
                                    + $"the striker's note {strike.OnTick / PA.NoteValue.Tpq}-{strike.OffTick / PA.NoteValue.Tpq})");
                        }
                }
                if (!ev.ConsonantFourth || ev.VoiceIndex < 0 || ev.NoteIndex < 0) continue;
                ConsonantFourths++;
                var notes = mov.Voices[ev.VoiceIndex].Notes;
                var n = notes[ev.NoteIndex];
                var next = ev.NoteIndex + 1 < notes.Count ? notes[ev.NoteIndex + 1] : null;
                bool atCadence = suspOnsets.Contains(n.OnTick) || suspOnsets.Contains(ev.Tick)
                    || (next != null && arrivals.Contains(next.OffTick));
                if (atCadence) FourthsAtCadence++;
                if (Examples.Count < 12)
                    Examples.Add($"{label} {mov.Voices[ev.VoiceIndex].Name} pitch {n.Pitch} tick {n.OnTick}"
                        + $" (semibreve {n.OnTick / (4 * PA.NoteValue.Tpq) + 1}){(atCadence ? " at a cadence" : "")}");
            }

            long sb = 4 * PA.NoteValue.Tpq;
            var onsets = mov.Voices.Select(v => v.Notes.Select(x => x.OnTick).ToHashSet()).ToList();
            foreach (var v in mov.Voices)
                for (int k = 1; k < v.Notes.Count; k++)
                {
                    long gapLen = v.Notes[k].OnTick - v.Notes[k - 1].OffTick;
                    if (gapLen >= 2 * PA.NoteValue.Tpq && gapLen < 2 * sb) MinimToBreveRests++;
                }
            for (int vi = 0; vi < mov.Voices.Count; vi++)
                for (int ni = 0; ni < mov.Voices[vi].Notes.Count; ni++)
                {
                    var v = mov.Voices[vi];
                    var n = v.Notes[ni];
                    Notes++;
                    if (n.OnTick / sb != (n.OffTick - 1) / sb && n.OnTick % sb != 0)
                    {
                        NotesHeldOverTheSemibreve++;
                        if (suspendedNotes.Contains((vi, ni))) HeldOverNotesSuspended++;
                        // C102's fitting, by voice position (top, inner, bottom): held-over
                        // notes, how many are graded a suspension, how many step down next.
                        int pos = vi == 0 ? 0 : vi == mov.Voices.Count - 1 ? 2 : 1;
                        ByPos[pos].Held++;
                        if (suspendedNotes.Contains((vi, ni))) ByPos[pos].Suspended++;
                        if (ni + 1 < v.Notes.Count && v.Notes[ni + 1].OnTick == n.OffTick
                            && (n.Pitch - v.Notes[ni + 1].Pitch) is 1 or 2) ByPos[pos].StepDown++;
                        // What follows: 0 step down, 1 step up, 2 the same pitch, 3 leap down,
                        // 4 leap up, 5 a rest or nothing.
                        int next = 5;
                        if (ni + 1 < v.Notes.Count && v.Notes[ni + 1].OnTick == n.OffTick)
                        {
                            int d = v.Notes[ni + 1].Pitch - n.Pitch;
                            next = d is -1 or -2 ? 0 : d is 1 or 2 ? 1 : d == 0 ? 2 : d < 0 ? 3 : 4;
                        }
                        NextAfterHeld[pos, next]++;
                        // C102's fitting: whether any voice strikes at the semibreve line the
                        // note is held over, and whether a voice other than the Cantus line does.
                        long line = (n.OnTick / sb + 1) * sb;
                        bool any = false, free = false;
                        for (int ov = 0; ov < mov.Voices.Count; ov++)
                        {
                            if (ov == vi || !onsets[ov].Contains(line)) continue;
                            any = true;
                            if (mov.Voices[ov].Channel != cantusChannel) free = true;
                        }
                        if (any) HeldOverStruck++;
                        if (free) HeldOverStruckByFree++;
                    }
                    if (mov.BeatStrengthAt(n.OnTick) != "weak-quarter") continue;
                    int lowest = int.MaxValue;
                    foreach (var o in mov.Voices)
                    {
                        if (ReferenceEquals(o, v)) continue;
                        var s = o.NoteAt(n.OnTick);
                        if (s != null && s.Pitch < lowest) lowest = s.Pitch;
                    }
                    if (lowest == int.MaxValue || n.Pitch <= lowest || (n.Pitch - lowest) % 12 != 5) continue;
                    WeakFourthStrikes++;
                    for (long t = n.OnTick + PA.NoteValue.Semiminim; t < n.OffTick; t += PA.NoteValue.Semiminim)
                        if (mov.BeatStrengthAt(t) == "strong-quarter") { WeakFourthStrikesHeld++; break; }
                }
        }

        public string Row(string name)
        {
            double per100 = Semibreves > 0 ? 100.0 / Semibreves : 0;
            return $"| {name} | {Pieces} | {Semibreves:0} | {ConsonantFourths} | {ConsonantFourths * per100:0.00} | "
                + $"{FourthsAtCadence} | {WeakFourthStrikes * per100:0.00} | {WeakFourthStrikesHeld * per100:0.00} | "
                + $"{Suspensions * per100:0.00} | {Cadences} | "
                + $"{(Cadences > 0 ? 100.0 * CadencesWithSuspension / Cadences : 0):0.0}% | "
                + $"{(Notes > 0 ? 100.0 * NotesHeldOverTheSemibreve / Notes : 0):0.0}% | "
                + $"{MinimToBreveRests * per100:0.0} | "
                + $"{(NotesHeldOverTheSemibreve > 0 ? 100.0 * HeldOverNotesSuspended / NotesHeldOverTheSemibreve : 0):0.0}% | "
                + $"{(NotesHeldOverTheSemibreve > 0 ? 100.0 * HeldOverStruck / NotesHeldOverTheSemibreve : 0):0.0}% / "
                + $"{(NotesHeldOverTheSemibreve > 0 ? 100.0 * HeldOverStruckByFree / NotesHeldOverTheSemibreve : 0):0.0}% |";
        }
    }

    [Fact]
    public void CountTheFigureInGeneratedPieces()
    {
        string? outPath = Environment.GetEnvironmentVariable("GENERATED_FOURTH_OUT");
        if (string.IsNullOrEmpty(outPath)) return; // by-hand probe: suite self-skip
        int seedCount = int.TryParse(Environment.GetEnvironmentVariable("GENERATED_FOURTH_SEEDS"), out int sc) && sc > 0 ? sc : 40;
        int limitSeconds = int.TryParse(Environment.GetEnvironmentVariable("GENERATED_FOURTH_SECONDS"), out int ls) && ls > 0 ? ls : 60;
        int above = 2, below = 1;
        var counts = (Environment.GetEnvironmentVariable("GENERATED_FOURTH_VOICES") ?? "").Split('+');
        if (counts.Length == 2 && int.TryParse(counts[0], out int va) && int.TryParse(counts[1], out int vb))
            (above, below) = (va, vb);

        var agent = MakeAgent(above, below);
        // GENERATED_FOURTH_RULE_WEIGHTS='rule-id=value;rule-id=value' (ruling C153 first
        // amendment, 2026-11-22): the agent's own weights for the rules named, laid over the
        // preset's, for fitting the preset's values on the pieces the app composes.
        if (Environment.GetEnvironmentVariable("GENERATED_FOURTH_RULE_WEIGHTS") is { Length: > 0 } ruleWeights)
        {
            var values = new Dictionary<string, double>(agent.RuleWeightValues, StringComparer.Ordinal);
            foreach (string part in ruleWeights.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] kv = part.Split('=');
                if (kv.Length != 2 || !ModalRuleCatalogue.All.Any(r => r.RuleId == kv[0]))
                    throw new InvalidOperationException($"GENERATED_FOURTH_RULE_WEIGHTS: '{part}' names no rule of the catalogue.");
                values[kv[0]] = double.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
            }
            agent = agent with { RuleWeightValues = values };
        }
        // C102's fitting: GENERATED_FOURTH_PREFERENCE overrides the style's
        // HeldSuspensionPreference; unset = the style's own.
        double? preference = double.TryParse(Environment.GetEnvironmentVariable("GENERATED_FOURTH_PREFERENCE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double pv)
            ? pv : null;
        JointVoiceSearchEngine.ProbeHeldSuspensionPreference = preference;
        // C103's fitting: GENERATED_FOURTH_STEPDOWN = "top,inner,bottom" overrides the
        // style's three HeldStepDownPreference values; unset = the style's own.
        double[]? stepDown = (Environment.GetEnvironmentVariable("GENERATED_FOURTH_STEPDOWN") ?? "").Split(',')
            is { Length: 3 } sd
            && sd.All(x => double.TryParse(x, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out _))
            ? sd.Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray()
            : null;
        JointVoiceSearchEngine.ProbeHeldStepDownPreference = stepDown;
        // C113's measurement: GENERATED_FOURTH_RESOLUTION=off composes without the
        // resolution gate, the three prices and the figures' striker motion (the before
        // side); GENERATED_FOURTH_OCTAVE_PRICE, _MOVE_PRICE, _LEAP_PRICE override the
        // style's three prices; unset = the style's own.
        bool resolutionOff = Environment.GetEnvironmentVariable("GENERATED_FOURTH_RESOLUTION") == "off";
        static double? PriceEnv(string name)
            => double.TryParse(Environment.GetEnvironmentVariable(name), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : null;
        JointVoiceSearchEngine.ProbeAgentOctavePrice = PriceEnv("GENERATED_FOURTH_OCTAVE_PRICE");
        JointVoiceSearchEngine.ProbeAgentMovesPrice = PriceEnv("GENERATED_FOURTH_MOVE_PRICE");
        JointVoiceSearchEngine.ProbeAgentLeapPrice = PriceEnv("GENERATED_FOURTH_LEAP_PRICE");
        // C115's fitting: GENERATED_FOURTH_RUN_PREFERENCE overrides the crotchet run preference.
        JointVoiceSearchEngine.ProbeCrotchetRunPreference = PriceEnv("GENERATED_FOURTH_RUN_PREFERENCE");
        // GENERATED_FOURTH_WEAK_MINIM_RULES=off (ruling C153 first amendment, 2026-11-22): the
        // pieces composed as before the three rules of the weak minim, for the count beside
        // the count with them.
        GrammarParser.ProbeWeakMinimRulesOff =
            Environment.GetEnvironmentVariable("GENERATED_FOURTH_WEAK_MINIM_RULES") == "off";
        double heldDownOnly = PriceEnv("GENERATED_FOURTH_HELD_DOWN_ONLY") ?? 0;
        double? heldDownOnlyLowest = PriceEnv("GENERATED_FOURTH_HELD_DOWN_ONLY_LOWEST");
        bool countScores = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GENERATED_FOURTH_SCORES"));
        var scoreCounts = new Dictionary<string, int>();

        var svc = typeof(HarmonicCogencyService);
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        svc.GetMethod("EnsureClassingConfigured", Any)!.Invoke(null, null);
        var build = svc.GetMethod("BuildMovement", Any)!;

        var movements = new PA.Movement?[seedCount];
        var cantusChannels = new int[seedCount];
        var failures = new string?[seedCount];
        // The reading check: notes the engine wrote across a semibreve boundary, against
        // notes the analyzer reads across one (a held note split by the assembler and not
        // rejoined would read as two strikes and hide every suspension).
        var crossings = new (int Engine, int Engine2, int Read)[seedCount];
        // The figure trace (the search's rhythm decisions): per seed, the shape drawn first
        // at each decision, the shape placed, and the shapes standing in the finished piece.
        var drawnFirst = new Dictionary<string, int>[seedCount];
        var placed = new Dictionary<string, int>[seedCount];
        var standing = new Dictionary<string, int>[seedCount];
        var tieDrawnButOther = new int[seedCount];
        var tieOffered = new int[seedCount];
        var searchStarts = new int[seedCount];
        var tieCarried = new int[seedCount];
        var tieCut = new int[seedCount];
        var restEntered = new int[seedCount];
        bool truncated = false;
        long semibreve = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        // C105's measurement: GENERATED_FOURTH_FIGURES=off composes without the planned
        // suspension figures; per solved piece, the figures planned, accepted, abandoned.
        var savedSettings = CounterpointPlanSettings.Current;
        bool figuresOff = Environment.GetEnvironmentVariable("GENERATED_FOURTH_FIGURES") == "off";
        if (figuresOff)
            CounterpointPlanSettings.Current = savedSettings with
            {
                SuspensionFigures = new Zylafaun.Services.Generators.Counterpoint.Suspensions
                    .SuspensionFigurePlannerOptions(PlanFigures: false),
            };
        var figuresSettled = new (int Planned, int Accepted, int Abandoned, int Written)[seedCount];
        JointVoiceSearchEngine.ProbeFigureBreakdown = new();
        // C105's measurement: GENERATED_FOURTH_PHASES = the engine's ProbePhaseShape (0 =
        // production: soprano, bass, then the inner voices; 3 = soprano, then the rest together).
        JointVoiceSearchEngine.ProbePhaseShape =
            int.TryParse(Environment.GetEnvironmentVariable("GENERATED_FOURTH_PHASES"), out int phases) ? phases : 0;
        JointVoiceSearchEngine.ProbeFigureMode =
            int.TryParse(Environment.GetEnvironmentVariable("GENERATED_FOURTH_FIGURE_MODE"), out int fm) ? fm : 0;
        System.Threading.Tasks.Parallel.For(1, seedCount + 1,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            i =>
            {
                JointVoiceSearchEngine.ProbeFiguresSettled = (p, a, ab, w) => figuresSettled[i - 1] = (p, a, ab, w);
                JointVoiceSearchEngine.ProbeAgentAtResolutionOff = resolutionOff;
                // 2026-11-22 late (the wall of C102 and C103, measured on the app's pieces):
                // GENERATED_FOURTH_HELD_DOWN_ONLY = the share (0 to 1) of notes after a note
                // held over a bar line where, a step down surviving, only it is offered (C137's
                // test switch); GENERATED_FOURTH_HELD_DOWN_ONLY_LOWEST = that share for the
                // lowest voice alone. Unset = production, the step down priced only (C103).
                JointVoiceSearchEngine.ProbeHeldStepDownOnlyShare = heldDownOnly;
                JointVoiceSearchEngine.ProbeHeldStepDownOnlyShareLowest = heldDownOnlyLowest;
                // C102's fitting: how often the search scored a candidate with the
                // held-suspension preference, by side (GENERATED_FOURTH_SCORES set).
                if (countScores)
                    JointVoiceSearchEngine.ProbeCandidateScored = (_, _, _, _, parts) =>
                    {
                        foreach (var (_, rules) in parts)
                            if (rules.StartsWith("held-suspension preference", StringComparison.Ordinal)
                                || rules.StartsWith("agent ", StringComparison.Ordinal))
                                lock (scoreCounts) scoreCounts[rules] = scoreCounts.GetValueOrDefault(rules) + 1;
                    };
                try
                {
                    var recorder = new SearchTraceRecorder(maxEvents: 5_000_000, maxRefusalDetailEntries: 0);
                    // GENERATED_FOURTH_MODE (ruling C152, 2026-11-22): one of the agent's
                    // eight modes; unset = no mode named, the agent's default (Dorian on D).
                    var askedMode = MeasuredCorpusByMode.AgentMode(Environment.GetEnvironmentVariable("GENERATED_FOURTH_MODE"));
                    var result = askedMode is null
                        ? CounterpointAgentDeployment.Deploy(
                            new InMemoryBlackboard(), agent, i,
                            suppliedCantusFirmus: null,
                            new GregorianCantusFirmusCommissioner(),
                            traceRecorder: recorder,
                            timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(limitSeconds), _ => false),
                            captureAnnotations: false)
                        : CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
                            new CounterpointRequest(agent, i, Mode: askedMode,
                                Commissioner: new GregorianCantusFirmusCommissioner(),
                                TraceRecorder: recorder,
                                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(limitSeconds), _ => false),
                                CaptureAnnotations: false));
                    if (!result.Success || result.Assembled is null)
                    {
                        var rc = result.DeadEnd?.Diagnostics.RefusalCounts;
                        string Rc(string k) => rc is not null && rc.TryGetValue(k, out long v) ? $" {k} {v}" : "";
                        failures[i - 1] = (result.DeadEnd?.Cause.ToString() ?? "failed")
                            + $" (figures planned {figuresSettled[i - 1].Planned}, accepted {figuresSettled[i - 1].Accepted};"
                            + Rc("suspension-figure") + Rc("suspension-figure-abandoned") + Rc("figure-must-strike")
                            + Rc("figure-tie-unholdable") + Rc("figure-tie-hold-impossible") + Rc("cadence-plan-abandoned")
                            + $"; steps {result.DeadEnd?.Diagnostics.StepsUsed}, phrase {result.DeadEnd?.PhraseIndex}, deepest phrase {result.DeadEnd?.DeepestPhraseReached})";
                        return;
                    }
                    var comp = result.Assembled.Composition;
                    var mf = HarmonicCogencyService.DetermineModeAndFinal(comp);
                    if (mf is null) { failures[i - 1] = "no mode"; return; }
                    var channels = HarmonicCogencyService.DefaultChannelIndices(comp);
                    var mov = (PA.Movement)build.Invoke(null, new object[] { comp, channels, mf.Value.Mode, mf.Value.FinalPc })!;
                    movements[i - 1] = mov;
                    cantusChannels[i - 1] = result.Assembled.CfChannelIndex;
                    if (recorder.EventsTruncated) truncated = true;
                    var events = recorder.Events;
                    int lastStart = -1;
                    for (int e = 0; e < events.Count; e++)
                        if (events[e] is SearchStartedTraceEvent) { lastStart = e; searchStarts[i - 1]++; }
                    var dFirst = new Dictionary<string, int>();
                    var dPlaced = new Dictionary<string, int>();
                    var current = new Dictionary<(int Slot, int Given), string>();
                    static bool IsTie(string s) => s is nameof(GivenNoteRhythm.SuspensionAttack) or nameof(GivenNoteRhythm.TwoNotesTied);
                    for (int e = Math.Max(0, lastStart); e < events.Count; e++)
                    {
                        if (events[e] is FigureDecidedTraceEvent fd)
                        {
                            string first = fd.CandidateShapes.Count > 0 ? fd.CandidateShapes[0] : fd.Shape;
                            dFirst[first] = dFirst.GetValueOrDefault(first) + 1;
                            dPlaced[fd.Shape] = dPlaced.GetValueOrDefault(fd.Shape) + 1;
                            if (fd.CandidateShapes.Any(IsTie)) tieOffered[i - 1]++;
                            if (IsTie(first) && !IsTie(fd.Shape)) tieDrawnButOther[i - 1]++;
                            current[(fd.FreeSlot, fd.GivenIndex)] = fd.Shape;
                        }
                        else if (events[e] is FigureRetractedTraceEvent fr)
                            current.Remove((fr.FreeSlot, fr.GivenIndex));
                    }
                    drawnFirst[i - 1] = dFirst;
                    placed[i - 1] = dPlaced;
                    standing[i - 1] = current.Values.GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count());
                    // The tie is carried only where the NEXT figure's first attack falls after
                    // the bar line (TryAssignFigure: attacks[0].Col > decision.Onset).
                    foreach (var ((slot, given), shape) in current)
                    {
                        current.TryGetValue((slot, given + 1), out var nextShape);
                        current.TryGetValue((slot, given - 1), out var prevShape);
                        bool lateNext = nextShape is nameof(GivenNoteRhythm.SuspensionAttack) or nameof(GivenNoteRhythm.RestThenNote);
                        if (IsTie(shape)) { if (lateNext) tieCarried[i - 1]++; else tieCut[i - 1]++; }
                        if (shape == nameof(GivenNoteRhythm.SuspensionAttack) && !(prevShape is { } p && IsTie(p)))
                            restEntered[i - 1]++;
                    }
                    var engineEvents = result.Piece!.Voices.SelectMany(v => v.Events).Concat(result.Piece.CantusFirmus).ToList();
                    int Crosses(long start, long len, long unit) => (start / unit) != ((start + len - 1) / unit) ? 1 : 0;
                    crossings[i - 1] = (
                        engineEvents.Sum(e => Crosses(e.StartChronons, e.LengthChronons, semibreve)),
                        engineEvents.Sum(e => Crosses(e.StartChronons, e.LengthChronons, 2 * semibreve)),
                        mov.Voices.SelectMany(v => v.Notes).Sum(n => Crosses(n.OnTick, n.OffTick - n.OnTick, 4 * PA.NoteValue.Tpq)));
                }
                catch (Exception ex)
                {
                    failures[i - 1] = ex.GetType().Name + ": " + ex.Message;
                }
                finally
                {
                    JointVoiceSearchEngine.ProbeAgentAtResolutionOff = false;
                    JointVoiceSearchEngine.ProbeHeldStepDownOnlyShare = 0;
                    JointVoiceSearchEngine.ProbeHeldStepDownOnlyShareLowest = null;
                }
            });

        JointVoiceSearchEngine.ProbeHeldSuspensionPreference = null;
        JointVoiceSearchEngine.ProbeHeldStepDownPreference = null;
        JointVoiceSearchEngine.ProbeAgentOctavePrice = null;
        JointVoiceSearchEngine.ProbeAgentMovesPrice = null;
        JointVoiceSearchEngine.ProbeAgentLeapPrice = null;
        JointVoiceSearchEngine.ProbeCrotchetRunPreference = null;
        CounterpointPlanSettings.Current = savedSettings;
        JointVoiceSearchEngine.ProbeFigureMode = 0;
        JointVoiceSearchEngine.ProbePhaseShape = 0;
        // GENERATED_FOURTH_NOTES = a file (ruling C153 first amendment, 2026-11-22): the notes
        // of every solved piece, in the form the measuring programs read (MelodyLineMeasureProbe,
        // StruckAgainstHeldProbe, ParallelFourthNinthProbe: P|title|crotchet, V|written|voice,
        // N|start|length|pitch), so the pieces the agent composes AS THE APP COMPOSES are
        // measured by the same counts as the test program's.
        if (Environment.GetEnvironmentVariable("GENERATED_FOURTH_NOTES") is { Length: > 0 } notesPath)
        {
            using var notes = new StreamWriter(notesPath);
            for (int s = 0; s < seedCount; s++)
            {
                if (movements[s] is not { } piece) continue;
                notes.WriteLine($"P|seed {s + 1}|{PA.NoteValue.Tpq}");
                foreach (var voice in piece.Voices)
                {
                    notes.WriteLine($"V|written|{voice.Name}");
                    foreach (var n in voice.Notes) notes.WriteLine($"N|{n.OnTick}|{n.OffTick - n.OnTick}|{n.Pitch}");
                }
            }
        }
        var generated = new Tally();
        for (int s = 0; s < seedCount; s++)
            if (movements[s] is { } mov) generated.Add(mov, $"seed {s + 1}", cantusChannels[s]);
        // 2026-11-12: the resolution note sounding against its suspension, read as
        // ResolutionToneProbe reads the corpus (GENERATED_FOURTH_RESTONE = an output path).
        if (Environment.GetEnvironmentVariable("GENERATED_FOURTH_RESTONE") is { Length: > 0 } resToneOut)
            File.WriteAllText(resToneOut, ResolutionToneProbe.Measure(movements.Where(m => m is not null)!));
        if (Environment.GetEnvironmentVariable("GENERATED_FOURTH_MAJORMINOR") is { Length: > 0 } majorMinorOut)
            File.WriteAllText(majorMinorOut, MajorMinorClashProbe.Measure(movements.Where(m => m is not null)!));
        // C104's fitting: the kernel tables of the generated pieces (GENERATED_FOURTH_KERNELS
        // = an output path), read as SuspensionProfileProbe reads the corpus.
        if (Environment.GetEnvironmentVariable("GENERATED_FOURTH_KERNELS") is { Length: > 0 } kernelOut)
        {
            var kernels = new SuspensionProfileProbe.Profile();
            foreach (var mov in movements) if (mov is not null) SuspensionProfileProbe.AddKernels(kernels, mov);
            File.WriteAllText(kernelOut, SuspensionProfileProbe.KernelReport("GENERATED", kernels));
        }

        var sb = new StringBuilder();
        sb.AppendLine($"Generated: Late Renaissance polyphony, {above} above + {below} below the Cantus line, seeds 1-{seedCount}, phase order {phases}, "
            + $"{limitSeconds} s per piece; {generated.Pieces} solved; held-suspension preference "
            + (preference is double p ? p.ToString(System.Globalization.CultureInfo.InvariantCulture) : "the style's own")
            + "; held-note step-down preference "
            + (stepDown is { } sdv ? string.Join("/", sdv.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture))) : "the style's own") + ".");
        sb.AppendLine("By position: " + generated.PositionRow("generated"));
        {
            var solvedSettled = figuresSettled.Where((_, s) => movements[s] is not null).ToList();
            sb.AppendLine($"Suspension figures (C105){(figuresOff ? " OFF" : "")}: planned {solvedSettled.Sum(x => x.Planned)}, "
                + $"accepted by the engine {solvedSettled.Sum(x => x.Accepted)}, abandoned in the final search {solvedSettled.Sum(x => x.Abandoned)}, written as planned {solvedSettled.Sum(x => x.Written)}, "
                + $"over {solvedSettled.Count} solved pieces.");
            if (JointVoiceSearchEngine.ProbeFigureBreakdown is { } breakdown)
            {
                sb.AppendLine("  by register rank (0 = top) and interval: planned / the held voice took the rhythm / written as planned");
                foreach (var kv in breakdown.OrderByDescending(kv => kv.Value[0]))
                    sb.AppendLine($"    {kv.Key}: {kv.Value[0]} / {kv.Value[1]} / {kv.Value[2]}");
                JointVoiceSearchEngine.ProbeFigureBreakdown = null;
            }
        }
        foreach (var (f, i) in failures.Select((f, i) => (f, i)).Where(p => p.f != null))
            sb.AppendLine($"  seed {i + 1}: {f}");
        sb.AppendLine($"Reading check: engine notes across a semibreve boundary {crossings.Sum(c => c.Engine)}, "
            + $"across a breve boundary {crossings.Sum(c => c.Engine2)}; notes the analyzer reads across a semibreve boundary {crossings.Sum(c => c.Read)}");
        sb.AppendLine();
        sb.AppendLine($"Figure trace (the last search of each solved piece){(truncated ? " — TRUNCATED in some piece" : "")}:");
        sb.AppendLine("| shape | drawn first at a decision | placed at a decision | standing in the finished pieces |");
        sb.AppendLine("|---|---|---|---|");
        static int SumOf(Dictionary<string, int>?[] d, string k) => d.Where(x => x != null).Sum(x => x!.GetValueOrDefault(k));
        foreach (var shape in Enum.GetNames<GivenNoteRhythm>())
            sb.AppendLine($"| {shape} | {SumOf(drawnFirst, shape)} | {SumOf(placed, shape)} | {SumOf(standing, shape)} |");
        sb.AppendLine($"Standing tied figures whose next figure starts after the bar line (tie carried): {tieCarried.Sum()}; "
            + $"whose next figure starts on the bar line (tie cut to nothing): {tieCut.Sum()}; "
            + $"standing SuspensionAttack figures not preceded by a tied figure (a rest in the first half): {restEntered.Sum()}.");
        sb.AppendLine($"Searches started per solved piece: {string.Join(" ", searchStarts.Where(s => s > 0))}.");
        sb.AppendLine($"Decisions offering a tied shape: {tieOffered.Sum()}; decisions whose first draw was tied but placed another shape: {tieDrawnButOther.Sum()}.");
        sb.AppendLine();
        sb.AppendLine("Per 100 semibreves. Weak-minim fourths = tones struck on a weak minim a perfect fourth over the lowest other voice;");
        sb.AppendLine("held = of those, held across the next strong minim. Suspensions = the grammar's held suspensions.");
        sb.AppendLine();
        sb.AppendLine("| source | pieces | semibreves | consonant fourths | per 100 | at a cadence | weak-minim fourths per 100 | held per 100 | suspensions per 100 | cadences | cadences with a suspension | notes struck off the semibreve and held over it | rests inside a voice, a minim to under a breve, per 100 | held-over notes graded a suspension | held-over notes struck against at the line: by any voice / by a voice not the Cantus line |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        sb.AppendLine(generated.Row("generated"));
        foreach (var kv in scoreCounts) sb.AppendLine($"Candidates scored with the {kv.Key}: {kv.Value}");
        sb.AppendLine($"Generated: the strikes that make a held note dissonant (the grammar's agents of a suspension) — by the Cantus line {generated.AgentsByCantus}, by a free voice {generated.AgentsByFree}.");
        sb.AppendLine();
        sb.AppendLine($"The striking voice at the resolution (C113{(resolutionOff ? " OFF" : "")}; prices octave "
            + (PriceEnv("GENERATED_FOURTH_OCTAVE_PRICE") is double op ? op.ToString(System.Globalization.CultureInfo.InvariantCulture) : "the style's own")
            + ", moves " + (PriceEnv("GENERATED_FOURTH_MOVE_PRICE") is double mp ? mp.ToString(System.Globalization.CultureInfo.InvariantCulture) : "the style's own")
            + ", leap " + (PriceEnv("GENERATED_FOURTH_LEAP_PRICE") is double lp ? lp.ToString(System.Globalization.CultureInfo.InvariantCulture) : "the style's own") + "):");
        sb.AppendLine("| source | agents | hold | step | leap | on the resolution tone in unison | at an octave | holding through, in unison with the resolution tone | holding through, at an octave |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        sb.AppendLine(generated.AgentRow("generated"));
        sb.AppendLine("| source | struck on a semibreve line | struck off the line |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine(generated.AgentPlaceRow("generated"));
        foreach (var c in generated.AgentCases) sb.AppendLine("  " + c);
        foreach (var c in generated.AgentHoldCases) sb.AppendLine("  " + c);

        string? corpusRoot = Environment.GetEnvironmentVariable("GENERATED_FOURTH_CORPUS");
        if (!string.IsNullOrEmpty(corpusRoot))
        {
            var all = new Tally();
            var four = new Tally();
            foreach (var mov in MeasuredCorpusByMode.Load(corpusRoot))
            {
                all.Add(mov, mov.RelPath);
                if (mov.Voices.Count == above + below + 1) four.Add(mov, mov.RelPath);
            }
            sb.AppendLine(all.Row("corpus, all movements"));
            sb.AppendLine(four.Row($"corpus, {above + below + 1}-voice movements"));
            sb.AppendLine();
            sb.AppendLine("Held-over notes by voice position:");
            sb.AppendLine("| source | top voice | inner voices | bottom voice |");
            sb.AppendLine("|---|---|---|---|");
            sb.AppendLine(generated.PositionRow("generated"));
            sb.AppendLine(four.PositionRow($"corpus, {above + below + 1}-voice movements"));
            sb.AppendLine();
            sb.AppendLine("After a held-over note, % step down / step up / same pitch / leap down / leap up / rest:");
            sb.AppendLine("| source | top voice | inner voices | bottom voice |");
            sb.AppendLine("|---|---|---|---|");
            sb.AppendLine(generated.NextRow("generated"));
            sb.AppendLine(four.NextRow($"corpus, {above + below + 1}-voice movements"));
            sb.AppendLine();
            sb.AppendLine("The striking voice at the resolution, the corpus read the same way:");
            sb.AppendLine("| source | agents | hold | step | leap | on the resolution tone in unison | at an octave | holding through, in unison with the resolution tone | holding through, at an octave |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            sb.AppendLine(all.AgentRow("corpus, all movements"));
            sb.AppendLine(four.AgentRow($"corpus, {above + below + 1}-voice movements"));
            sb.AppendLine("| source | struck on a semibreve line | struck off the line |");
            sb.AppendLine("|---|---|---|");
            sb.AppendLine(all.AgentPlaceRow("corpus, all movements"));
            sb.AppendLine(four.AgentPlaceRow($"corpus, {above + below + 1}-voice movements"));
            sb.AppendLine("The corpus's strikers held through on the resolution tone or an octave of it (the first sixty, four-voice movements):");
            foreach (var c in four.AgentHoldCases) sb.AppendLine("  " + c);
        }
        sb.AppendLine();
        sb.AppendLine("Generated examples:");
        foreach (var e in generated.Examples) sb.AppendLine("  " + e);
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>The Late Renaissance polyphony agent the probes deploy, with the given texture.</summary>
    internal static CounterpointStyleAgentDefinition MakeAgent(int above, int below)
    {
        CounterpointPlanSettings.Current = CounterpointPlanSettings.Values.PracticeDefault;
        var preset = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!;
        var unit = new TextureUnitEntry("cf-free-above-below", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below);
        return CounterpointStyleAgentDefinition.CreateNew(
            "consonant-fourth probe", new List<TextureUnitEntry> { unit }) with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = preset.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
            StyleYear = 1570,
            UsesStylePresets = true,
            RuleWeightValues = new Dictionary<string, double>(StringComparer.Ordinal),
        };
    }

    /// <summary>
    /// The held-note trace (2026-11-02, his "Yes." to tracing why the search keeps the held
    /// notes consonant; RULINGS C100's open question), run by hand with GENERATED_HELD_OUT
    /// (GENERATED_HELD_SEEDS, default 12; 2 above + 1 below the Cantus line). At every
    /// semibreve line where a free voice holds a note struck before it and another voice
    /// strikes, the striker's LAST prepared decision there in the search trace (the one the
    /// finished piece stands on): which of its pitches would sound dissonant against the held
    /// note — a second or seventh, or a fourth or tritone whose lower tone is the lowest
    /// sounding — which of those were refused and why (when the candidates were listed, or at
    /// placement), which survived and at what rank, and whether the pitch struck is dissonant.
    /// The Cantus line's strikes have no decision and are counted apart.
    /// </summary>
    /// <summary>
    /// C105's diagnosis, run by hand (GENERATED_FIGURE_TRACE_OUT set; _SEED, default 1;
    /// _MODE the engine's ProbeFigureMode, default 0): one piece composed with the search
    /// trace, the planned figures (the Inspector line), the phases, and the decision points
    /// the search returned to most, each with its refusal reasons and empty arrivals.
    /// </summary>
    [Fact]
    public void FigureHotSpots()
    {
        string? outPath = Environment.GetEnvironmentVariable("GENERATED_FIGURE_TRACE_OUT");
        if (string.IsNullOrEmpty(outPath)) return;
        int seed = int.TryParse(Environment.GetEnvironmentVariable("GENERATED_FIGURE_TRACE_SEED"), out int sd) ? sd : 1;
        int limitSeconds = int.TryParse(Environment.GetEnvironmentVariable("GENERATED_FOURTH_SECONDS"), out int ls) && ls > 0 ? ls : 60;
        JointVoiceSearchEngine.ProbeFigureMode =
            int.TryParse(Environment.GetEnvironmentVariable("GENERATED_FIGURE_TRACE_MODE"), out int fm) ? fm : 0;
        var agent = MakeAgent(2, 1);
        var recorder = new SearchTraceRecorder(maxEvents: 20_000_000, maxRefusalDetailEntries: 20_000_000);
        var console = Console.Out;
        var captured = new StringWriter();
        Console.SetOut(captured);
        CounterpointAgentDeployment.DeploymentResult result;
        try
        {
            result = CounterpointAgentDeployment.Deploy(
                new InMemoryBlackboard(), agent, seed,
                suppliedCantusFirmus: null,
                new GregorianCantusFirmusCommissioner(),
                traceRecorder: recorder,
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(limitSeconds), _ => false),
                captureAnnotations: false);
        }
        finally
        {
            Console.SetOut(console);
            JointVoiceSearchEngine.ProbeFigureMode = 0;
        }
        var sb = new StringBuilder();
        sb.AppendLine($"seed {seed}, mode {Environment.GetEnvironmentVariable("GENERATED_FIGURE_TRACE_MODE") ?? "0"}: "
            + (result.Success ? "SOLVED" : $"dead end {result.DeadEnd?.Cause} at {result.DeadEnd?.VoiceName} onset {result.DeadEnd?.OnsetIndex}"));
        foreach (var line in captured.ToString().Split('\n'))
            if (line.Contains("Suspension figures planned") || line.Contains("Imitation plans")) sb.AppendLine(line.Trim());
        var events = recorder.Events;
        int lastStart = 0;
        for (int e = 0; e < events.Count; e++) if (events[e] is SearchStartedTraceEvent) lastStart = e;
        double sem = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var visits = new Dictionary<(string Voice, int Onset), (long Start, int Phrase, int Count, int Empty, Dictionary<string, int> Reasons)>();
        var figureVisits = new Dictionary<(string Voice, int Given), int>();
        var requirementDecisions = new Dictionary<(string Voice, int Onset), (int Count, int Empty, Dictionary<string, int> Reasons)>();
        var placementRefusals = new Dictionary<(string Voice, int Onset), Dictionary<string, int>>();
        var shapesDecided = new Dictionary<(string Voice, int Given), Dictionary<string, int>>();
        int phaseStarts = 0;
        for (int e = lastStart; e < events.Count; e++)
        {
            switch (events[e])
            {
                case PhaseStartedTraceEvent ps:
                    phaseStarts++;
                    if (phaseStarts <= 3) sb.AppendLine($"phase {ps.PhaseIndex}: {string.Join(", ", ps.VoiceNames)}");
                    break;
                case DecisionPreparedTraceEvent d:
                {
                    var key = (d.VoiceName, d.OnsetIndex);
                    if (!visits.TryGetValue(key, out var v)) v = (d.StartChronons, d.PhraseIndex, 0, 0, new Dictionary<string, int>());
                    v.Count++;
                    if (d.CandidatePitches.Count == 0) v.Empty++;
                    foreach (var r in d.RefusedPitches)
                    {
                        string reason = r.Reason.StartsWith("melodic-ban", StringComparison.Ordinal) ? "melodic-ban" : r.Reason;
                        v.Reasons[reason] = v.Reasons.GetValueOrDefault(reason) + 1;
                    }
                    visits[key] = v;
                    // A decision carrying a figure's requirement: why the pitches that
                    // met it were refused.
                    if (d.RefusedPitches.Any(r => r.Reason == "suspension-figure"))
                    {
                        if (!requirementDecisions.TryGetValue(key, out var rd)) rd = (0, 0, new Dictionary<string, int>());
                        rd.Count++;
                        if (d.CandidatePitches.Count == 0) rd.Empty++;
                        foreach (var r in d.RefusedPitches)
                            if (r.Reason != "suspension-figure")
                            {
                                string reason = r.Reason.StartsWith("melodic-ban", StringComparison.Ordinal) ? "melodic-ban" : r.Reason;
                                rd.Reasons[reason] = rd.Reasons.GetValueOrDefault(reason) + 1;
                            }
                        requirementDecisions[key] = rd;
                    }
                    break;
                }
                case CandidateRefusedTraceEvent cr:
                {
                    var key = (cr.VoiceName, cr.OnsetIndex);
                    if (!placementRefusals.TryGetValue(key, out var pr)) placementRefusals[key] = pr = new Dictionary<string, int>();
                    pr[cr.Reason] = pr.GetValueOrDefault(cr.Reason) + 1;
                    break;
                }
                case FigureDecidedTraceEvent fd:
                    figureVisits[(fd.VoiceName, fd.GivenIndex)] = figureVisits.GetValueOrDefault((fd.VoiceName, fd.GivenIndex)) + 1;
                    var fkey = (fd.VoiceName, fd.GivenIndex);
                    if (!shapesDecided.TryGetValue(fkey, out var sdict)) shapesDecided[fkey] = sdict = new Dictionary<string, int>();
                    sdict[fd.Shape] = sdict.GetValueOrDefault(fd.Shape) + 1;
                    break;
            }
        }
        sb.AppendLine("Decisions carrying a figure's requirement (voice, onset: arrivals, empty; why the pitches meeting it were refused | refused at placement):");
        foreach (var (key, rd) in requirementDecisions.OrderBy(kv => kv.Key.Onset))
            sb.AppendLine($"  {key.Voice} onset {key.Onset}: {rd.Count}, {rd.Empty} empty; "
                + string.Join(", ", rd.Reasons.OrderByDescending(r => r.Value).Take(6).Select(r => $"{r.Key} {r.Value}"))
                + (placementRefusals.TryGetValue(key, out var prs)
                    ? " | " + string.Join(", ", prs.OrderByDescending(r => r.Value).Take(4).Select(r => $"{r.Key} {r.Value}")) : ""));
        sb.AppendLine("Shapes decided at the planned figures' given notes (voice g: shape count):");
        foreach (var line in captured.ToString().Split('\n'))
        {
            int at = line.IndexOf("Suspension figures planned", StringComparison.Ordinal);
            if (at < 0) continue;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                         line, @"g(\d+) (.+?) held, (.+?) strikes, (\w+)"))
            {
                int fg = int.Parse(m.Groups[1].Value);
                string hv = m.Groups[2].Value.Trim().TrimStart('·', ' ', '—').Trim();
                string sv = m.Groups[3].Value.Trim();
                string Shapes(string v, int g) => shapesDecided.TryGetValue((v, g), out var s)
                    ? string.Join(" ", s.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}")) : "none decided";
                sb.AppendLine($"  g{fg} {m.Groups[4].Value}: held {hv} g{fg - 1} [{Shapes(hv, fg - 1)}] g{fg} [{Shapes(hv, fg)}]; striker {sv} g{fg} [{Shapes(sv, fg)}]");
            }
        }
        sb.AppendLine($"phases started {phaseStarts}; decision points visited {visits.Count}");
        sb.AppendLine("Most visited decision points (voice, onset, semibreve, phrase: visits, empty arrivals; refusals per reason):");
        foreach (var (key, v) in visits.OrderByDescending(kv => kv.Value.Count).Take(16))
            sb.AppendLine($"  {key.Voice} onset {key.Onset} at {v.Start / sem:0.##} (phrase {v.Phrase}): {v.Count} visits, {v.Empty} empty; "
                + string.Join(", ", v.Reasons.OrderByDescending(r => r.Value).Take(7).Select(r => $"{r.Key} {r.Value}")));
        sb.AppendLine("Most decided figures (voice, given note: decisions):");
        foreach (var (key, c) in figureVisits.OrderByDescending(kv => kv.Value).Take(12))
            sb.AppendLine($"  {key.Voice} g{key.Given}: {c}");
        File.WriteAllText(outPath, sb.ToString());
    }

    [Fact]
    public void HeldNoteCandidates()
    {
        string? outPath = Environment.GetEnvironmentVariable("GENERATED_HELD_OUT");
        if (string.IsNullOrEmpty(outPath)) return; // by-hand probe: suite self-skip
        int seedCount = int.TryParse(Environment.GetEnvironmentVariable("GENERATED_HELD_SEEDS"), out int sc) && sc > 0 ? sc : 12;
        var agent = MakeAgent(2, 1);
        // GENERATED_FOURTH_STEPDOWN applies here too ("top,inner,bottom").
        var stepEnv = (Environment.GetEnvironmentVariable("GENERATED_FOURTH_STEPDOWN") ?? "").Split(',');
        JointVoiceSearchEngine.ProbeHeldStepDownPreference = stepEnv.Length == 3
            && stepEnv.All(x => double.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
            ? stepEnv.Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : null;
        long semibreve = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        var gate = new object();
        int pieces = 0, situations = 0, noDecision = 0, noDetail = 0, withDissonantSurvivor = 0,
            chosenDissonant = 0, cantusStrikes = 0, cantusStrikesDissonant = 0,
            dissonantSurvivors = 0, consonantSurvivors = 0, firstRankedDissonant = 0;
        bool truncated = false;
        var refusedListing = new Dictionary<string, int>();
        var refusedPlacing = new Dictionary<string, int>();
        var firstDissonantRank = new SortedDictionary<int, int>();
        var heldSide = new Dictionary<string, int>();
        var phaseOrders = new Dictionary<string, int>();
        var afterHeld = new Dictionary<string, int>();
        var costGap = new Dictionary<string, double>();
        var costGapCases = new Dictionary<string, int>();
        var examples = new List<string>();

        System.Threading.Tasks.Parallel.For(1, seedCount + 1,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            i =>
            {
                // The candidate scorings of every decision where a step down after a held
                // note was scored (its part carries the step-down label), kept by
                // (slot, column) — the last such pass, which the finished piece stands on.
                var scoredPasses = new Dictionary<(int Slot, int Col), Dictionary<int, List<(double Amount, string Rules)>>>();
                (int Slot, int Col) currentKey = (-1, -1);
                var currentPass = new Dictionary<int, List<(double Amount, string Rules)>>();
                bool currentLabeled = false;
                void Flush()
                {
                    if (currentLabeled) scoredPasses[currentKey] = currentPass;
                    currentPass = new(); currentLabeled = false;
                }
                JointVoiceSearchEngine.ProbeCandidateScored = (s, c, p, r, parts) =>
                {
                    if ((s, c) != currentKey || currentPass.ContainsKey(p)) { Flush(); currentKey = (s, c); }
                    currentPass[p] = new List<(double Amount, string Rules)>(parts);
                    if (parts.Any(x => x.Rules == "held-note step-down preference")) currentLabeled = true;
                };
                var recorder = new SearchTraceRecorder(maxEvents: 50_000_000, maxRefusalDetailEntries: 50_000_000);
                // GENERATED_FOURTH_MODE (ruling C152): one of the agent's eight modes; unset =
                // no mode named, the agent's default (Dorian on D), which is not a test.
                var askedMode = MeasuredCorpusByMode.AgentMode(Environment.GetEnvironmentVariable("GENERATED_FOURTH_MODE"));
                var result = askedMode is null
                    ? CounterpointAgentDeployment.Deploy(
                        new InMemoryBlackboard(), agent, i,
                        suppliedCantusFirmus: null,
                        new GregorianCantusFirmusCommissioner(),
                        traceRecorder: recorder,
                        timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false),
                        captureAnnotations: false)
                    : CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
                        new CounterpointRequest(agent, i, Mode: askedMode,
                            Commissioner: new GregorianCantusFirmusCommissioner(),
                            TraceRecorder: recorder,
                            TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false),
                            CaptureAnnotations: false));
                Flush();
                JointVoiceSearchEngine.ProbeCandidateScored = null;
                if (!result.Success || result.Piece is null) return;
                var events = recorder.Events;
                int lastStart = 0;
                for (int e = 0; e < events.Count; e++) if (events[e] is SearchStartedTraceEvent) lastStart = e;
                var lastPrep = new Dictionary<(string, long), int>();
                var onsetAt = new Dictionary<long, int>();
                for (int e = lastStart; e < events.Count; e++)
                    if (events[e] is DecisionPreparedTraceEvent d0) onsetAt[d0.StartChronons] = d0.OnsetIndex;
                var placing = new Dictionary<(string, int), List<(int Index, int Pitch, string Reason)>>();
                for (int e = lastStart; e < events.Count; e++)
                {
                    if (events[e] is DecisionPreparedTraceEvent dp) lastPrep[(dp.VoiceName, dp.StartChronons)] = e;
                    else if (events[e] is CandidateRefusedTraceEvent cr)
                    {
                        if (!placing.TryGetValue((cr.VoiceName, cr.OnsetIndex), out var list))
                            placing[(cr.VoiceName, cr.OnsetIndex)] = list = new();
                        list.Add((e, cr.Pitch, cr.Reason));
                    }
                }

                // 2026-11-22: where the chant is the source of the subjects (C125, every
                // approach but Cantus Firmus) the Cantus line is itself a voice the search
                // composes, the free slot "Cantus voice", with decisions of its own; only a
                // chant sounding as given has none.
                const string CantusVoiceName = "Cantus voice";
                bool cantusComposed = false;
                for (int e = lastStart; e < events.Count && !cantusComposed; e++)
                    cantusComposed = events[e] is DecisionPreparedTraceEvent dc && dc.VoiceName == CantusVoiceName;
                var lines = result.Piece.Voices
                    .Select(v => (Name: v.Name, Free: true, Events: v.Events))
                    .Append((Name: cantusComposed ? CantusVoiceName : "Cantus", Free: cantusComposed, Events: result.Piece.CantusFirmus)).ToList();
                int? SoundingAt(IReadOnlyList<VoiceEvent> evs, long t)
                {
                    foreach (var x in evs) if (x.StartChronons <= t && t < x.StartChronons + x.LengthChronons) return x.Pitch;
                    return null;
                }

                var local = (Situations: 0, NoDecision: 0, NoDetail: 0, WithDiss: 0, ChosenDiss: 0, Cantus: 0, CantusDiss: 0,
                    DissSurv: 0, ConsSurv: 0, FirstDiss: 0);
                var localListing = new Dictionary<string, int>();
                var localPlacing = new Dictionary<string, int>();
                var localRank = new Dictionary<int, int>();
                var localHeldSide = new Dictionary<string, int>();
                var localExamples = new List<string>();
                for (int hv = 0; hv < lines.Count; hv++)
                {
                    if (!lines[hv].Free) continue;
                    foreach (var held in lines[hv].Events)
                    {
                        if (held.StartChronons % semibreve == 0) continue;
                        long bar = (held.StartChronons / semibreve + 1) * semibreve;
                        if (held.StartChronons + held.LengthChronons <= bar) continue;
                        for (int wv = 0; wv < lines.Count; wv++)
                        {
                            if (wv == hv) continue;
                            var strike = lines[wv].Events.FirstOrDefault(x => x.StartChronons == bar && x.LengthChronons > 0);
                            if (strike.LengthChronons == 0) continue;
                            int lowestOthers = int.MaxValue;
                            for (int ov = 0; ov < lines.Count; ov++)
                                if (ov != hv && ov != wv && SoundingAt(lines[ov].Events, bar) is int op && op < lowestOthers)
                                    lowestOthers = op;
                            bool Dissonant(int p)
                            {
                                int lo = Math.Min(p, held.Pitch), hi = Math.Max(p, held.Pitch);
                                int ic = (hi - lo) % 12;
                                if (ic is 1 or 2 or 10 or 11) return true;
                                return ic is 5 or 6 && lo <= lowestOthers;
                            }
                            if (!lines[wv].Free)
                            {
                                local.Cantus++;
                                if (Dissonant(strike.Pitch)) local.CantusDiss++;
                                // The held voice's own refusals at this line over the search:
                                // a tie extended into the Cantus line's strike is checked
                                // there (TryAssignFigure → SpannedColumnAccepts).
                                if (onsetAt.TryGetValue(bar, out int barCol)
                                    && placing.TryGetValue((lines[hv].Name, barCol), out var heldRefusals))
                                    foreach (var (_, pitch, reason) in heldRefusals)
                                    {
                                        int lo = Math.Min(pitch, strike.Pitch), hi = Math.Max(pitch, strike.Pitch), ic = (hi - lo) % 12;
                                        bool againstStrike = ic is 1 or 2 or 10 or 11 || (ic is 5 or 6 && lo <= lowestOthers);
                                        string key = (againstStrike ?"held pitch dissonant against the Cantus strike: " : "held pitch consonant there: ") + reason;
                                        localHeldSide[key] = localHeldSide.GetValueOrDefault(key) + 1;
                                    }
                                continue;
                            }
                            local.Situations++;
                            if (Dissonant(strike.Pitch)) local.ChosenDiss++;
                            if (!lastPrep.TryGetValue((lines[wv].Name, bar), out int idx)) { local.NoDecision++; continue; }
                            var prep = (DecisionPreparedTraceEvent)events[idx];
                            if (prep.RefusedPitches.Count == 0) local.NoDetail++;
                            // A pitch dissonant ONLY against the held note — consonant with every
                            // other voice's pitch at the line, as the finished piece has them — is
                            // a clean suspension strike: its refusal can come from no other pair.
                            bool CleanAgainstOthers(int p)
                            {
                                var sounding = new List<int>();
                                for (int ov = 0; ov < lines.Count; ov++)
                                    if (ov != hv && ov != wv && SoundingAt(lines[ov].Events, bar) is int op) sounding.Add(op);
                                int lowest = Math.Min(p, sounding.Count > 0 ? sounding.Min() : p);
                                lowest = Math.Min(lowest, held.Pitch);
                                foreach (int op in sounding)
                                {
                                    int lo = Math.Min(p, op), hi = Math.Max(p, op), ic = (hi - lo) % 12;
                                    if (ic is 1 or 2 or 10 or 11) return false;
                                    if (ic is 5 or 6 && lo == lowest) return false;
                                }
                                return true;
                            }
                            foreach (var r in prep.RefusedPitches)
                                if (Dissonant(r.Pitch))
                                {
                                    string key = (CleanAgainstOthers(r.Pitch) ? "clean, " : "also against another voice, ") + r.Reason;
                                    localListing[key] = localListing.GetValueOrDefault(key) + 1;
                                }
                            int firstDiss = -1;
                            for (int k = 0; k < prep.CandidatePitches.Count; k++)
                            {
                                if (Dissonant(prep.CandidatePitches[k])) { local.DissSurv++; if (firstDiss < 0) firstDiss = k; }
                                else local.ConsSurv++;
                            }
                            if (firstDiss >= 0)
                            {
                                local.WithDiss++;
                                localRank[firstDiss] = localRank.GetValueOrDefault(firstDiss) + 1;
                                if (firstDiss == 0) local.FirstDiss++;
                            }
                            if (placing.TryGetValue((lines[wv].Name, prep.OnsetIndex), out var refusals))
                                foreach (var (index, pitch, reason) in refusals)
                                    if (index > idx && Dissonant(pitch))
                                        localPlacing[reason] = localPlacing.GetValueOrDefault(reason) + 1;
                            if (localExamples.Count < 3)
                                localExamples.Add($"seed {i} {lines[hv].Name} holds {held.Pitch} over the line at {bar / (double)semibreve:0} semibreves; "
                                    + $"{lines[wv].Name} strikes {strike.Pitch}; listed [{string.Join(" ", prep.CandidatePitches)}]; "
                                    + $"refused [{string.Join(" ", prep.RefusedPitches.Select(r => $"{r.Pitch}:{r.Reason}"))}]");
                        }
                    }
                }
                // C103's trace: the decision right after each held-over note of a
                // composed voice — whether the step down (a semitone or a whole tone
                // below the held note) was listed, at what rank, or refused and why.
                var allLines = lines.Select(x => (x.Name, x.Free, x.Events, Mean: x.Events.Count == 0 ? 0 : x.Events.Average(e => (double)e.Pitch)))
                    .OrderByDescending(x => x.Mean).ToList();
                var localAfter = new Dictionary<string, int>();
                // 2026-11-22 (the wall of C102 and C103 traced again on the standing code, in
                // every mode): which voice each refusal was judged against, and whether that
                // voice was written in an earlier phase of the search, in the same phase, or is
                // the fixed chant line.
                var slotName = new Dictionary<int, string>();
                var phaseOf = new Dictionary<string, int>();
                for (int e = lastStart; e < events.Count; e++)
                {
                    if (events[e] is DecisionPreparedTraceEvent dn) slotName[dn.FreeSlot] = dn.VoiceName;
                    else if (events[e] is PhaseStartedTraceEvent ph)
                        foreach (string vn in ph.VoiceNames) phaseOf[vn] = ph.PhaseIndex;
                }
                var orderSeen = new List<string>();
                for (int e = lastStart; e < events.Count; e++)
                    if (events[e] is PhaseStartedTraceEvent ph2 && string.Join(" + ", ph2.VoiceNames) is var grouping
                        && !orderSeen.Contains(grouping)) orderSeen.Add(grouping);
                lock (gate)
                {
                    string orderKey = string.Join("; then ", orderSeen);
                    phaseOrders[orderKey] = phaseOrders.GetValueOrDefault(orderKey) + 1;
                }
                for (int r = 0; r < allLines.Count; r++)
                {
                    if (!allLines[r].Free) continue;
                    string pos = (r == 0 ? "top" : r == allLines.Count - 1 ? "bottom" : "inner")
                        + (allLines[r].Name == CantusVoiceName ? " (the Cantus voice)" : "");
                    var evs = allLines[r].Events;
                    for (int k = 0; k + 1 < evs.Count; k++)
                    {
                        var h = evs[k]; var nx = evs[k + 1];
                        if (h.StartChronons % semibreve == 0) continue;
                        long line = (h.StartChronons / semibreve + 1) * semibreve;
                        if (h.StartChronons + h.LengthChronons <= line) continue;
                        if (nx.StartChronons != h.StartChronons + h.LengthChronons) continue;
                        void Tally(string key) => localAfter[$"{pos}: {key}"] = localAfter.GetValueOrDefault($"{pos}: {key}") + 1;
                        Tally("held notes");
                        bool steppedDown = (h.Pitch - nx.Pitch) is 1 or 2;
                        if (steppedDown) Tally("stepped down");
                        // Where the note after the held note is struck, and whether a voice
                        // striking at the line made the held note dissonant (a suspension
                        // where it then steps down).
                        long place = nx.StartChronons % semibreve;
                        string where = place == 0 ? "on a bar's start" : place == semibreve / 2 ? "on a bar's middle" : "on a crotchet between";
                        Tally("next note struck " + where);
                        if (steppedDown) Tally("next note struck " + where + ", stepped down");
                        bool madeDissonant = false;
                        int lowestAtLine = h.Pitch;
                        for (int ov = 0; ov < allLines.Count; ov++)
                            if (ov != r && SoundingAt(allLines[ov].Events, line) is int lp && lp < lowestAtLine) lowestAtLine = lp;
                        for (int ov = 0; ov < allLines.Count && !madeDissonant; ov++)
                        {
                            if (ov == r) continue;
                            var st = allLines[ov].Events.FirstOrDefault(x => x.StartChronons == line && x.LengthChronons > 0);
                            if (st.LengthChronons == 0) continue;
                            int lo = Math.Min(st.Pitch, h.Pitch), hi = Math.Max(st.Pitch, h.Pitch), ic = (hi - lo) % 12;
                            madeDissonant = ic is 1 or 2 or 10 or 11 || (ic is 5 or 6 && lo <= lowestAtLine);
                        }
                        Tally(madeDissonant ? "dissonant at the line" : "consonant at the line");
                        if (steppedDown) Tally((madeDissonant ? "dissonant at the line" : "consonant at the line") + ", stepped down");
                        if (!lastPrep.TryGetValue((allLines[r].Name, nx.StartChronons), out int pi)) { Tally("no decision found"); continue; }
                        var prep = (DecisionPreparedTraceEvent)events[pi];
                        int bestRank = int.MaxValue;
                        foreach (int down in new[] { h.Pitch - 1, h.Pitch - 2 })
                        {
                            int ix = -1;
                            for (int c = 0; c < prep.CandidatePitches.Count; c++) if (prep.CandidatePitches[c] == down) { ix = c; break; }
                            if (ix >= 0) bestRank = Math.Min(bestRank, ix);
                        }
                        string Against(RefusedPitch rp)
                        {
                            if (rp.PartnerFixedVoice >= 0) return "against the fixed chant line";
                            if (rp.PartnerFreeSlot < 0 || !slotName.TryGetValue(rp.PartnerFreeSlot, out var pn))
                                return "(its own line, a plan or the whole chord)";
                            if (!phaseOf.TryGetValue(pn, out int pp) || !phaseOf.TryGetValue(allLines[r].Name, out int mp))
                                return "against another composed voice";
                            return pp < mp ? "against a voice written earlier" : pp == mp ? "against a voice written at the same time" : "against a voice written later";
                        }
                        if (bestRank != int.MaxValue && !steppedDown)
                        {
                            // Listed, yet the finished piece does not step down: refused when
                            // placed (the whole-chord test), or taken back later by the search.
                            var placedReasons = placing.TryGetValue((allLines[r].Name, prep.OnsetIndex), out var pl)
                                ? pl.Where(x => x.Index > pi && (x.Pitch == h.Pitch - 1 || x.Pitch == h.Pitch - 2)).Select(x => x.Reason).Distinct().ToList()
                                : new List<string>();
                            if (placedReasons.Count == 0) Tally("WHY NOT: step down listed, not refused when placed (outranked, or taken back later)");
                            else foreach (string pr in placedReasons) Tally("WHY NOT: step down listed, refused when placed: " + pr);
                        }
                        if (bestRank == int.MaxValue)
                        {
                            var refs = prep.RefusedPitches.Where(rp => rp.Pitch == h.Pitch - 1 || rp.Pitch == h.Pitch - 2).ToList();
                            // One of the two pitches is usually outside the mode; its refusal
                            // says nothing where the other pitch has a refusal of its own.
                            if (refs.Any(rp => rp.Reason is not ("mode-ban" or "chromatic-step")))
                                refs = refs.Where(rp => rp.Reason is not ("mode-ban" or "chromatic-step")).ToList();
                            if (refs.Count == 0)
                            {
                                // Neither listed nor refused: the next note was a planned tone
                                // (a subject entry's or a cadence's; one pitch offered), or the
                                // held note lies at the floor of the voice's window.
                                var offered = prep.CandidatePitches.Concat(prep.RefusedPitches.Select(x => x.Pitch)).Distinct().ToList();
                                Tally("WHY NOT: " + (offered.Count == 0 ? "no pitch offered at all"
                                    : offered.Count <= 2 ? "the next note was planned (a subject's or a cadence's tone; one or two pitches offered)"
                                    : h.Pitch - 1 < offered.Min() ? "the held note lies at the floor of the voice's window"
                                    : "the step down not offered, for another reason"));
                            }
                            else foreach (string key in refs.Select(rp => rp.Reason + " " + Against(rp)).Distinct())
                                Tally("WHY NOT: step down refused when listed: " + key);
                        }
                        if (bestRank == 0) Tally("a step down listed first");
                        else if (bestRank != int.MaxValue)
                        {
                            Tally("a step down listed, not first");
                            // What the first-listed pitch paid less than the step down did,
                            // rule by rule (positive = the step down paid more).
                            if (scoredPasses.TryGetValue((prep.FreeSlot, prep.OnsetIndex), out var pass)
                                && pass.TryGetValue(prep.CandidatePitches[0], out var winParts)
                                && pass.TryGetValue(prep.CandidatePitches[bestRank], out var downParts))
                            {
                                var diff = new Dictionary<string, double>();
                                foreach (var (amount, rules) in downParts) diff[rules] = diff.GetValueOrDefault(rules) + amount;
                                foreach (var (amount, rules) in winParts) diff[rules] = diff.GetValueOrDefault(rules) - amount;
                                foreach (var kv in diff)
                                    if (Math.Abs(kv.Value) > 1e-9 && !kv.Key.StartsWith("#", StringComparison.Ordinal))
                                        lock (gate) costGap[$"{pos}: {kv.Key}"] = costGap.GetValueOrDefault($"{pos}: {kv.Key}") + kv.Value;
                                lock (gate) costGapCases[pos] = costGapCases.GetValueOrDefault(pos) + 1;
                            }
                        }
                        else
                        {
                            var reasons = prep.RefusedPitches.Where(rp => rp.Pitch == h.Pitch - 1 || rp.Pitch == h.Pitch - 2)
                                .Select(rp => rp.Reason).Distinct().ToList();
                            Tally(reasons.Count == 0 ? "no step down listed or refused (outside the window)"
                                : "both steps refused: " + string.Join(" + ", reasons.OrderBy(x => x)));
                        }
                    }
                }
                lock (gate)
                {
                    foreach (var kv in localAfter) afterHeld[kv.Key] = afterHeld.GetValueOrDefault(kv.Key) + kv.Value;
                    pieces++;
                    if (recorder.EventsTruncated || recorder.RefusalDetailTruncated) truncated = true;
                    situations += local.Situations; noDecision += local.NoDecision; noDetail += local.NoDetail;
                    withDissonantSurvivor += local.WithDiss; chosenDissonant += local.ChosenDiss;
                    cantusStrikes += local.Cantus; cantusStrikesDissonant += local.CantusDiss;
                    dissonantSurvivors += local.DissSurv; consonantSurvivors += local.ConsSurv; firstRankedDissonant += local.FirstDiss;
                    foreach (var kv in localListing) refusedListing[kv.Key] = refusedListing.GetValueOrDefault(kv.Key) + kv.Value;
                    foreach (var kv in localPlacing) refusedPlacing[kv.Key] = refusedPlacing.GetValueOrDefault(kv.Key) + kv.Value;
                    foreach (var kv in localRank) firstDissonantRank[kv.Key] = firstDissonantRank.GetValueOrDefault(kv.Key) + kv.Value;
                    foreach (var kv in localHeldSide) heldSide[kv.Key] = heldSide.GetValueOrDefault(kv.Key) + kv.Value;
                    if (examples.Count < 12) examples.AddRange(localExamples);
                }
            });

        var sb = new StringBuilder();
        sb.AppendLine($"Held-note trace, mode {Environment.GetEnvironmentVariable("GENERATED_FOURTH_MODE") ?? "(none named: Dorian)"}: {pieces} of {seedCount} pieces solved, 2 above + 1 below the Cantus line{(truncated ? "; TRACE TRUNCATED in some piece" : "")}.");
        sb.AppendLine($"Free-voice strikes against a free voice's held note at a semibreve line: {situations} "
            + $"(no prepared decision found {noDecision}; decisions with no refusal listed {noDetail}).");
        sb.AppendLine($"  struck pitch dissonant against the held note: {chosenDissonant}");
        sb.AppendLine($"  decisions listing at least one dissonant pitch as a candidate: {withDissonantSurvivor}; a dissonant pitch ranked first: {firstRankedDissonant}");
        sb.AppendLine($"  candidates listed in all: dissonant {dissonantSurvivors}, consonant {consonantSurvivors}");
        sb.AppendLine($"  rank of the first dissonant candidate (0 = best): {string.Join(", ", firstDissonantRank.Select(kv => $"{kv.Key}: {kv.Value}"))}");
        sb.AppendLine("  dissonant pitches refused when the candidates were listed, by reason:");
        foreach (var kv in refusedListing.OrderByDescending(kv => kv.Value)) sb.AppendLine($"    {kv.Key}: {kv.Value}");
        sb.AppendLine("  dissonant candidates refused at placement, by reason:");
        foreach (var kv in refusedPlacing.OrderByDescending(kv => kv.Value)) sb.AppendLine($"    {kv.Key}: {kv.Value}");
        sb.AppendLine($"Cantus-line strikes against a free voice's held note: {cantusStrikes}, dissonant {cantusStrikesDissonant}.");
        sb.AppendLine("  the held voice's refusals at those lines over the search, by reason:");
        foreach (var kv in heldSide.OrderByDescending(kv => kv.Value)) sb.AppendLine($"    {kv.Key}: {kv.Value}");
        sb.AppendLine("The order the voices were written in (pieces):");
        foreach (var kv in phaseOrders.OrderByDescending(kv => kv.Value)) sb.AppendLine($"  {kv.Key}: {kv.Value}");
        sb.AppendLine("The decision after a held-over note (C103):");
        foreach (var kv in afterHeld.OrderBy(kv => kv.Key.Split(':')[0]).ThenBy(kv => kv.Key.Contains("WHY NOT") ? 1 : 0).ThenByDescending(kv => kv.Value))
            sb.AppendLine($"  {kv.Key}: {kv.Value}");
        sb.AppendLine("Where a step down was listed but not first: the rules it paid MORE for than the first-listed pitch, mean per case:");
        foreach (var kv in costGap.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value))
        {
            string pos = kv.Key.Split(':')[0];
            sb.AppendLine($"  {kv.Key}: {kv.Value / Math.Max(1, costGapCases.GetValueOrDefault(pos)):0.00}");
        }
        sb.AppendLine($"  cases: {string.Join(", ", costGapCases.Select(kv => $"{kv.Key} {kv.Value}"))}");
        sb.AppendLine("Examples:");
        foreach (var e in examples) sb.AppendLine("  " + e);
        File.WriteAllText(outPath, sb.ToString());
    }
}
