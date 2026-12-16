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
/// Scratch probe, run by hand (OFFLINE_PROBE_OUT set), his "Yes, we need to get our defaults
/// as close to Palestrina's style as possible" (2026-11-04 night) to measuring the class
/// ruling C113 left open: a note struck OFF the semibreve line — a crotchet or weak minim —
/// dissonant against a note held over that moment, where the held note then steps down (the
/// corpus analyzer's "agent of a suspension" struck off the line). Over the generated pieces
/// (OFFLINE_PROBE_SEEDS, default 40, the Late Renaissance polyphony agent, four voices with the
/// Cantus line, OFFLINE_PROBE_SECONDS per piece, default 60) and, with OFFLINE_PROBE_CORPUS
/// = a corpus root, the corpus read the same way (all movements and the four-voice ones):
/// where the strike falls and how long it is; how the striker enters and how it leaves at the
/// held note's resolution (the classical figure that makes: passing, neighbour, cambiata,
/// escape…); the dissonance; the held note's value; and the denominator — every off-the-line
/// strike against held notes only, split by whether a held note then steps down, so the
/// effect of the step-down preference (C103) on this class can be told from the striker's
/// own conduct.
/// </summary>
public class OffLineStrikeProbe
{
    private const long Semibreve = PA.NoteValue.Semibreve;
    private const long Adjacent = PA.NoteValue.Semiminim;   // the analyzer's joined-notes tolerance

    internal sealed class Tally
    {
        public int Pieces;
        public double Semibreves;
        // A. the agents of suspensions struck off the line
        public int Agents;
        public readonly Dictionary<string, int> Place = new(), Value = new(), Approach = new(), Exit = new(),
            Device = new(), Interval = new(), HeldValue = new(), HeldSide = new(), ExitLeapSize = new(),
            ApproachByExit = new();
        public int ExitHold, ExitStep, ExitLeap, ExitRepeat, OctaveOfResolution, UnisonWithResolution;
        // B. the denominator: struck dissonances off the line whose clash is with held notes only
        public int StruckOffLine, AgainstHeldOnly, HeldStepsDown, HeldStepsDownStrikerLeaves, AgainstHeldStrikerLeaps, HeldStepsDownStrikerLeaps;
        public int OnLineAgents;
        // The denominator's own shape: every off-line strike against held notes only — the
        // striker's approach, the figure it makes, its voice position, and which lies above.
        public readonly Dictionary<string, int> DenApproach = new(), DenFigure = new(), DenPosition = new(), DenHeldSide = new();
        // Where the held note's end falls against the striker's leap exit (the path that
        // judges, or fails to judge, the exit depends on it), and the first cases in full.
        public readonly Dictionary<string, int> DenLeapTiming = new();
        public readonly List<string> DenLeapCases = new();
        // CROTCHET_DISSONANCE_FIT_PLAN C6: the off-line agents landing at an octave of the
        // resolution tone, in full.
        public readonly List<string> AgentOctaveCases = new();
        // CROTCHET_DISSONANCE_FIT_PLAN C5: the melodic level — two consecutive crotchets, the
        // first entered by step: how the second continues (a run, a reversal, a repeat, a
        // leap), over every such pair and over those whose first crotchet is struck dissonant.
        public readonly Dictionary<string, int> CrotchetContinuationAll = new(), CrotchetContinuationDissonant = new();
        public string Label = "";
        // The generated piece the movement was read from, with its notes' annotation
        // records (C50): set before Add so each leap-exit case can say what the grammar
        // charged the struck note and its exit — nothing recorded = never judged.
        public Composition? Source;

        private string ChargesOf(int channel, long onTick)
        {
            if (Source is null) return "";
            ulong perTick = (ulong)(Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / (4 * PA.NoteValue.Tpq));
            foreach (var measure in Source.Measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar is null) continue;
                foreach (var e in bar.Events)
                {
                    if (e is not ZyNote note || (note.MetricChronons ?? 0UL) == 0UL) continue;
                    long tick = (long)((note.AbsoluteStartTime + perTick / 2) / perTick);
                    if (tick != onTick) continue;
                    if (note.Annotation is null) return "no record";
                    return note.Annotation.Charges.Count == 0 ? "clean"
                        : string.Join(" + ", note.Annotation.Charges.Select(c => $"{c.RuleId} {c.Penalty:0.##}"));
                }
            }
            return "note not found";
        }

        private static string Figure(int? dIn, int? dOut)
        {
            if (dOut is null) return "held or gone";
            bool stepIn = dIn is int di && Math.Abs(di) <= 2 && di != 0;
            bool stepOut = Math.Abs(dOut.Value) <= 2 && dOut != 0;
            return dIn is null ? "entered from a rest"
                : dOut == 0 ? "repeated (held into the consonance)"
                : stepIn && stepOut && Math.Sign(dOut.Value) == Math.Sign(dIn!.Value) ? "passing"
                : stepIn && stepOut ? "neighbour"
                : stepIn && dIn < 0 && dOut is -3 or -4 ? "cambiata-shaped (step down, third down)"
                : stepIn ? "escape (step in, leap out)"
                : dIn == 0 && stepOut ? "repeated in, step out"
                : stepOut ? "appoggiatura-shaped (leap in, step out)"
                : "leap in, leap out";
        }

        private static string ApproachName(int? dIn) => dIn is null ? "from a rest" : dIn == 0 ? "repetition"
            : Math.Abs(dIn.Value) <= 2 ? (dIn > 0 ? "step up" : "step down") : (dIn > 0 ? "leap up" : "leap down");

        private static void Bump(Dictionary<string, int> d, string k) => d[k] = d.GetValueOrDefault(k) + 1;

        private static string ValueName(long dur) => dur switch
        {
            <= PA.NoteValue.Fusa => "quaver or shorter",
            <= PA.NoteValue.Semiminim => "crotchet",
            <= 3 * PA.NoteValue.Fusa => "dotted crotchet",
            <= PA.NoteValue.Minim => "minim",
            <= 3 * PA.NoteValue.Semiminim => "dotted minim",
            <= PA.NoteValue.Semibreve => "semibreve",
            _ => "longer",
        };

        private static bool AnalyzerDissonant(int a, int b, int lowest)
        {
            int ic = PA.SonorityAnalyzer.Ic(a - b);
            if (ic is 1 or 2) return true;
            return ic is 5 or 6 && Math.Min(a, b) == lowest;
        }

        public void Add(PA.Movement mov)
        {
            Pieces++;
            Semibreves += mov.LastOffTick / (double)Semibreve;
            var events = PA.DissonanceAnalyzer.Analyze(mov);

            // ── C5 (CROTCHET_DISSONANCE_FIT_PLAN): the melodic level ──
            {
                var struck = new HashSet<(int, int)>();
                foreach (var ev in events)
                    if (ev.Struck && ev.VoiceIndex >= 0) struck.Add((ev.VoiceIndex, ev.NoteIndex));
                for (int vi = 0; vi < mov.Voices.Count; vi++)
                {
                    var notes = mov.Voices[vi].Notes;
                    for (int i = 1; i + 1 < notes.Count; i++)
                    {
                        var a = notes[i - 1]; var b = notes[i]; var c = notes[i + 1];
                        if (b.OffTick - b.OnTick > PA.NoteValue.Semiminim) continue;          // a crotchet or shorter
                        if (b.OnTick - a.OffTick > Adjacent || c.OnTick - b.OffTick > Adjacent) continue;
                        int dIn = b.Pitch - a.Pitch, dOut = c.Pitch - b.Pitch;
                        if (dIn == 0 || Math.Abs(dIn) > 2) continue;                          // entered by step
                        string how = dOut == 0 ? "repeats"
                            : Math.Abs(dOut) <= 2 ? (Math.Sign(dOut) == Math.Sign(dIn) ? "continues by step (a run)" : "reverses by step (a neighbour)")
                            : "leaps";
                        Bump(CrotchetContinuationAll, how);
                        if (struck.Contains((vi, i))) Bump(CrotchetContinuationDissonant, how);
                    }
                }
            }

            var agentsAtTick = new Dictionary<long, List<PA.DissonanceEvent>>();
            foreach (var ev in events)
                if (ev.Kind == "agent-of-suspension" && ev.VoiceIndex >= 0)
                {
                    if (!agentsAtTick.TryGetValue(ev.Tick, out var list)) agentsAtTick[ev.Tick] = list = new();
                    list.Add(ev);
                }

            // ── A. the agents of suspensions, struck off the line ──
            foreach (var ev in events)
            {
                if (ev.Struck || ev.Kind != "suspension" || ev.VoiceIndex < 0) continue;
                var heldVoice = mov.Voices[ev.VoiceIndex];
                var held = heldVoice.Notes[ev.NoteIndex];
                var resolution = ev.NoteIndex + 1 < heldVoice.Notes.Count
                    && heldVoice.Notes[ev.NoteIndex + 1].OnTick - held.OffTick <= Adjacent
                    ? heldVoice.Notes[ev.NoteIndex + 1] : null;
                if (resolution is null || !agentsAtTick.TryGetValue(ev.Tick, out var agents)) continue;
                bool onLine = ev.Tick % Semibreve == 0;
                foreach (var ag in agents)
                {
                    if (ag.VoiceIndex == ev.VoiceIndex) continue;
                    if (onLine) { OnLineAgents++; continue; }
                    var voice = mov.Voices[ag.VoiceIndex];
                    var strike = voice.Notes[ag.NoteIndex];
                    Agents++;
                    long inBar = ev.Tick % Semibreve;
                    Bump(Place, inBar == PA.NoteValue.Minim ? "weak minim (crotchet 3)"
                        : inBar == PA.NoteValue.Semiminim ? "crotchet 2"
                        : inBar == 3 * PA.NoteValue.Semiminim ? "crotchet 4"
                        : "between the crotchets");
                    Bump(Value, ValueName(strike.OffTick - strike.OnTick));
                    Bump(HeldValue, ValueName(held.OffTick - held.OnTick));
                    int lowest = Math.Min(held.Pitch, strike.Pitch);
                    foreach (var v in mov.Voices)
                        if (v.NoteAt(ev.Tick) is { } s && s.Pitch < lowest) lowest = s.Pitch;
                    int ic = PA.SonorityAnalyzer.Ic(held.Pitch - strike.Pitch);
                    int wide = Math.Abs(held.Pitch - strike.Pitch) % 12;
                    Bump(Interval, ic switch
                    {
                        1 or 2 => wide is 1 or 2 ? "second" : "seventh or ninth",
                        5 => "fourth over the lowest",
                        6 => "tritone over the lowest",
                        _ => "other",
                    });
                    Bump(HeldSide, held.Pitch > strike.Pitch ? "held above the striker" : "held below the striker");
                    // the striker's approach
                    var before = ag.NoteIndex > 0 && strike.OnTick - voice.Notes[ag.NoteIndex - 1].OffTick <= Adjacent
                        ? voice.Notes[ag.NoteIndex - 1] : null;
                    int? dIn = before is null ? null : strike.Pitch - before.Pitch;
                    string approach = dIn is null ? "from a rest" : dIn == 0 ? "repetition"
                        : Math.Abs(dIn.Value) <= 2 ? (dIn > 0 ? "step up" : "step down") : (dIn > 0 ? "leap up" : "leap down");
                    Bump(Approach, approach);
                    // the striker at the held note's resolution onset
                    int i1 = voice.IndexOfNoteAt(held.OffTick);
                    var after = i1 >= 0 && voice.Notes[i1].OnTick == held.OffTick ? voice.Notes[i1] : null;
                    string exit;
                    string device;
                    if (after is null)
                    {
                        ExitHold++;
                        exit = strike.OffTick > held.OffTick ? "holds through the resolution" : "has moved on before it (or rests)";
                        device = "held or gone";
                    }
                    else
                    {
                        int dOut = after.Pitch - strike.Pitch;
                        if (dOut == 0) { ExitRepeat++; exit = "repetition"; }
                        else if (Math.Abs(dOut) <= 2) { ExitStep++; exit = dOut > 0 ? "step up" : "step down"; }
                        else
                        {
                            ExitLeap++;
                            exit = dOut > 0 ? "leap up" : "leap down";
                            string size = Math.Abs(dOut) switch { 3 or 4 => "third", 5 => "fourth", 6 => "tritone", 7 => "fifth", 8 or 9 => "sixth", 12 => "octave", _ => "other" };
                            Bump(ExitLeapSize, size + (dOut > 0 ? " up" : " down"));
                        }
                        if (after.Pitch == resolution.Pitch) UnisonWithResolution++;
                        else if ((after.Pitch - resolution.Pitch) % 12 == 0)
                        {
                            OctaveOfResolution++;
                            // C6 (CROTCHET_DISSONANCE_FIT_PLAN): the cases, with what the
                            // grammar recorded on the strike and on the octave note.
                            if (AgentOctaveCases.Count < 30)
                                AgentOctaveCases.Add($"{Label} bar {strike.OnTick / Semibreve + 1}: {voice.Name} {(before is null ? "rest" : before.Pitch.ToString())}->{strike.Pitch}->{after.Pitch} "
                                    + $"(crotchets {strike.OnTick / PA.NoteValue.Tpq}-{strike.OffTick / PA.NoteValue.Tpq}) against {heldVoice.Name} {held.Pitch} held {held.OnTick / PA.NoteValue.Tpq}-{held.OffTick / PA.NoteValue.Tpq}->{resolution.Pitch}"
                                    + (Source is null ? "" : $"; recorded on the strike: {ChargesOf(voice.Channel, strike.OnTick)}; on the octave note: {ChargesOf(voice.Channel, after.OnTick)}"));
                        }
                        bool stepIn = dIn is int di && Math.Abs(di) <= 2 && di != 0;
                        bool stepOut = Math.Abs(dOut) <= 2 && dOut != 0;
                        device = dIn is null ? "entered from a rest"
                            : dOut == 0 ? "repeated at the resolution"
                            : stepIn && stepOut && Math.Sign(dOut) == Math.Sign(dIn!.Value) ? "passing"
                            : stepIn && stepOut ? "neighbour"
                            : stepIn && dIn < 0 && dOut is -3 or -4 ? "cambiata-shaped (step down, third down)"
                            : stepIn ? "escape (step in, leap out)"
                            : dIn == 0 && stepOut ? "repeated in, step out"
                            : stepOut ? "appoggiatura-shaped (leap in, step out)"
                            : "leap in, leap out";
                    }
                    Bump(Exit, exit);
                    Bump(Device, device);
                    Bump(ApproachByExit, $"{approach} → {exit}");
                }
            }

            // ── B. every struck dissonance off the line whose clash is with held notes only ──
            foreach (var ev in events)
            {
                if (!ev.Struck || ev.VoiceIndex < 0 || ev.Tick % Semibreve == 0) continue;
                var voice = mov.Voices[ev.VoiceIndex];
                var n = voice.Notes[ev.NoteIndex];
                StruckOffLine++;
                int lowest = n.Pitch;
                foreach (var v in mov.Voices)
                    if (v.NoteAt(n.OnTick) is { } s && s.Pitch < lowest) lowest = s.Pitch;
                bool heldOnly = true, anyClash = false, anyStepsDown = false;
                foreach (var v in mov.Voices)
                {
                    if (ReferenceEquals(v, voice)) continue;
                    var o = v.NoteAt(n.OnTick);
                    if (o is null || !AnalyzerDissonant(o.Pitch, n.Pitch, lowest)) continue;
                    anyClash = true;
                    if (o.OnTick >= n.OnTick) { heldOnly = false; break; }
                    int oi = v.Notes.IndexOf(o);
                    if (oi + 1 < v.Notes.Count && v.Notes[oi + 1].OnTick - o.OffTick <= Adjacent
                        && (o.Pitch - v.Notes[oi + 1].Pitch) is 1 or 2 && o.OffTick <= n.OffTick + Adjacent)
                        anyStepsDown = true;
                }
                if (!anyClash || !heldOnly) continue;
                AgainstHeldOnly++;
                var next = ev.NoteIndex + 1 < voice.Notes.Count && voice.Notes[ev.NoteIndex + 1].OnTick - n.OffTick <= Adjacent
                    ? voice.Notes[ev.NoteIndex + 1] : null;
                var prev = ev.NoteIndex > 0 && n.OnTick - voice.Notes[ev.NoteIndex - 1].OffTick <= Adjacent
                    ? voice.Notes[ev.NoteIndex - 1] : null;
                int? dInDen = prev is null ? null : n.Pitch - prev.Pitch;
                int? dOutDen = next is null ? null : next.Pitch - n.Pitch;
                Bump(DenApproach, ApproachName(dInDen));
                Bump(DenFigure, Figure(dInDen, dOutDen));
                Bump(DenPosition, ev.VoiceIndex == 0 ? "top voice" : ev.VoiceIndex == mov.Voices.Count - 1 ? "bottom voice" : "inner voice");
                {
                    int above = 0, below = 0;
                    foreach (var v in mov.Voices)
                    {
                        if (ReferenceEquals(v, voice)) continue;
                        var o = v.NoteAt(n.OnTick);
                        if (o is null || !AnalyzerDissonant(o.Pitch, n.Pitch, lowest)) continue;
                        if (o.Pitch > n.Pitch) above++; else below++;
                    }
                    Bump(DenHeldSide, above > 0 && below == 0 ? "held note above the striker" : below > 0 && above == 0 ? "held note below the striker" : "held notes on both sides");
                }
                bool leaves = next is not null;
                bool leaps = next is not null && Math.Abs(next.Pitch - n.Pitch) > 2;
                if (leaps) AgainstHeldStrikerLeaps++;
                if (leaps)
                {
                    // The clashing held notes: where each ends against the striker's exit.
                    foreach (var v in mov.Voices)
                    {
                        if (ReferenceEquals(v, voice)) continue;
                        var o = v.NoteAt(n.OnTick);
                        if (o is null || !AnalyzerDissonant(o.Pitch, n.Pitch, lowest) || o.OnTick >= n.OnTick) continue;
                        string timing = o.OffTick == next!.OnTick ? "held note ends at the striker's exit"
                            : o.OffTick > next.OnTick ? "held note sounds on past the exit"
                            : "held note ends before the exit";
                        int oi = v.Notes.IndexOf(o);
                        var oNext = oi + 1 < v.Notes.Count ? v.Notes[oi + 1] : null;
                        bool stepsDown = oNext is not null && oNext.OnTick - o.OffTick <= Adjacent && (o.Pitch - oNext.Pitch) is 1 or 2;
                        Bump(DenLeapTiming, timing + (stepsDown ? ", then steps down" : ", then does not step down"));
                        if (DenLeapCases.Count < 30)
                            DenLeapCases.Add($"{Label} bar {n.OnTick / Semibreve + 1}: {voice.Name} {(prev is null ? "rest" : prev.Pitch.ToString())}->{n.Pitch}->{next.Pitch} "
                                + $"(crotchets {n.OnTick / PA.NoteValue.Tpq}-{n.OffTick / PA.NoteValue.Tpq}, exit at {next.OnTick / PA.NoteValue.Tpq}) against {v.Name} {o.Pitch} held {o.OnTick / PA.NoteValue.Tpq}-{o.OffTick / PA.NoteValue.Tpq}"
                                + $"{(oNext is null ? "" : "->" + oNext.Pitch)}; {timing}"
                                + (Source is null ? "" : $"; recorded on the strike: {ChargesOf(voice.Channel, n.OnTick)}; on the exit: {ChargesOf(voice.Channel, next.OnTick)}"));
                    }
                }
                if (anyStepsDown)
                {
                    HeldStepsDown++;
                    if (leaves) HeldStepsDownStrikerLeaves++;
                    if (leaps) HeldStepsDownStrikerLeaps++;
                }
            }
        }

        public string Report(string name)
        {
            var sb = new StringBuilder();
            double per100 = Semibreves > 0 ? 100.0 / Semibreves : 0;
            sb.AppendLine($"### {name}: {Pieces} pieces, {Semibreves:0} semibreves");
            sb.AppendLine($"Agents of a suspension struck ON the line: {OnLineAgents} ({OnLineAgents * per100:0.00} per 100 semibreves); struck OFF the line: {Agents} ({Agents * per100:0.00} per 100), "
                + $"{(OnLineAgents + Agents > 0 ? 100.0 * Agents / (OnLineAgents + Agents) : 0):0.0}% of all.");
            string Pct(int n) => Agents == 0 ? "-" : $"{100.0 * n / Agents:0.0}%";
            sb.AppendLine($"At the held note's resolution the off-line striker: holds (no onset) {Pct(ExitHold)}, repeats {Pct(ExitRepeat)}, steps {Pct(ExitStep)}, leaps {Pct(ExitLeap)}; "
                + $"lands on the resolution tone in unison {UnisonWithResolution} ({Pct(UnisonWithResolution)}), at an octave {OctaveOfResolution} ({Pct(OctaveOfResolution)}).");
            void Table(string title, Dictionary<string, int> d)
            {
                sb.AppendLine($"- {title}: " + string.Join("; ", d.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value} ({Pct(kv.Value)})")));
            }
            Table("where the strike falls", Place);
            Table("the striker's value", Value);
            Table("the held note's value", HeldValue);
            Table("the dissonance", Interval);
            Table("which lies above", HeldSide);
            Table("the striker's approach", Approach);
            Table("the striker's exit at the resolution", Exit);
            Table("the figure the striker makes", Device);
            Table("the exit leap's size", ExitLeapSize);
            Table("approach → exit", ApproachByExit);
            sb.AppendLine($"Denominator — struck dissonances off the line {StruckOffLine} ({StruckOffLine * per100:0.00} per 100 sb); of them clashing with held notes only {AgainstHeldOnly} "
                + $"({(StruckOffLine > 0 ? 100.0 * AgainstHeldOnly / StruckOffLine : 0):0.0}%), the striker leaving by leap {AgainstHeldStrikerLeaps} ({(AgainstHeldOnly > 0 ? 100.0 * AgainstHeldStrikerLeaps / AgainstHeldOnly : 0):0.0}%); "
                + $"a held note then steps down in {HeldStepsDown} ({(AgainstHeldOnly > 0 ? 100.0 * HeldStepsDown / AgainstHeldOnly : 0):0.0}% of those), where the striker leaves by leap {HeldStepsDownStrikerLeaps} ({(HeldStepsDown > 0 ? 100.0 * HeldStepsDownStrikerLeaps / HeldStepsDown : 0):0.0}%).");
            string PctDen(int n) => AgainstHeldOnly == 0 ? "-" : $"{100.0 * n / AgainstHeldOnly:0.0}%";
            void TableDen(string title, Dictionary<string, int> d)
                => sb.AppendLine($"- all off-line strikes against held notes, {title}: " + string.Join("; ", d.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value} ({PctDen(kv.Value)})")));
            TableDen("the striker's approach", DenApproach);
            TableDen("the figure", DenFigure);
            TableDen("the striker's voice", DenPosition);
            TableDen("which lies above", DenHeldSide);
            sb.AppendLine("- the striker's LEAP exits, where the clashing held note ends: " + string.Join("; ", DenLeapTiming.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")));
            foreach (var c in DenLeapCases) sb.AppendLine("    " + c);
            if (AgentOctaveCases.Count > 0)
            {
                sb.AppendLine("- off-line agents landing at an octave of the resolution tone, the cases:");
                foreach (var c in AgentOctaveCases) sb.AppendLine("    " + c);
            }
            string Own(Dictionary<string, int> d)
            {
                int total = d.Values.Sum();
                return total == 0 ? "none" : $"n {total}: " + string.Join("; ", d.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value} ({100.0 * kv.Value / total:0.0}%)"));
            }
            sb.AppendLine("- two consecutive crotchets, the first entered by step, how the second continues (every such pair): " + Own(CrotchetContinuationAll));
            sb.AppendLine("- the same where the first crotchet is struck dissonant: " + Own(CrotchetContinuationDissonant));
            return sb.ToString();
        }
    }

    [Fact]
    public void ProfileOffLineStrikes()
    {
        string? outPath = Environment.GetEnvironmentVariable("OFFLINE_PROBE_OUT");
        if (string.IsNullOrEmpty(outPath)) return; // by-hand probe: suite self-skip
        int seedCount = int.TryParse(Environment.GetEnvironmentVariable("OFFLINE_PROBE_SEEDS"), out int sc) && sc > 0 ? sc : 40;
        int limitSeconds = int.TryParse(Environment.GetEnvironmentVariable("OFFLINE_PROBE_SECONDS"), out int ls) && ls > 0 ? ls : 60;
        string? corpusRoot = Environment.GetEnvironmentVariable("OFFLINE_PROBE_CORPUS");

        var sb = new StringBuilder();
        sb.AppendLine("# The strike off the semibreve line against a held note that then steps down (C113's open class)");
        sb.AppendLine();
        // The lever check: OFFLINE_PROBE_WEIGHTS = "cambiata=100,escape-tone=100,…" sets
        // deviations from the Late Renaissance polyphony preset's rule weights (the device licences'
        // cost of use, 0–100); OFFLINE_PROBE_LICENCE_SCALE multiplies the grammar's ornamental
        // licence bases (passing, neighbour, cambiata, escape), to see whether the sliders
        // can reach the corpus's figure mix at the bases as they stand.
        var deviations = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var part in (Environment.GetEnvironmentVariable("OFFLINE_PROBE_WEIGHTS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=');
            if (kv.Length == 2 && double.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double w))
                deviations[kv[0].Trim()] = w;
        }
        double licenceScale = double.TryParse(Environment.GetEnvironmentVariable("OFFLINE_PROBE_LICENCE_SCALE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double lsc) && lsc > 0 ? lsc : 1.0;
        GrammarParser.ProbeOrnamentLicenceScale = licenceScale;
        // C114's fitting: OFFLINE_PROBE_CAMBIATA_SCALE multiplies the cambiata's base alone.
        double cambiataScale = double.TryParse(Environment.GetEnvironmentVariable("OFFLINE_PROBE_CAMBIATA_SCALE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double cs) && cs > 0 ? cs : 1.0;
        GrammarParser.ProbeCambiataLicenceScale = cambiataScale;
        // C114's fitting: OFFLINE_PROBE_ESCAPE_SCALE multiplies the escape figure's base alone.
        double escapeScale = double.TryParse(Environment.GetEnvironmentVariable("OFFLINE_PROBE_ESCAPE_SCALE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double es) && es > 0 ? es : 1.0;
        GrammarParser.ProbeEscapeLicenceScale = escapeScale;
        // C115's fitting: OFFLINE_PROBE_RUN_PREFERENCE overrides MelodicProfile.CrotchetRunPreference.
        double? runPreference = double.TryParse(Environment.GetEnvironmentVariable("OFFLINE_PROBE_RUN_PREFERENCE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double rp) ? rp : null;
        JointVoiceSearchEngine.ProbeCrotchetRunPreference = runPreference;
        // C114's measurement: OFFLINE_PROBE_EXIT=off leaves the written striker's exit
        // unjudged at the hold's placement (the before side).
        bool exitOff = Environment.GetEnvironmentVariable("OFFLINE_PROBE_EXIT") == "off";
        // CROTCHET_DISSONANCE_FIT_PLAN C3/C4: OFFLINE_PROBE_REFUSE = a comma list of licence rule
        // ids the Palestrina preset is to refuse outright for this run (in place of its own set).
        var refuseList = (Environment.GetEnvironmentVariable("OFFLINE_PROBE_REFUSE") ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        IReadOnlySet<string>? refused = refuseList.Length == 0 ? null : new HashSet<string>(refuseList, StringComparer.Ordinal);
        sb.AppendLine($"Lever check: rule-weight deviations {(deviations.Count == 0 ? "none" : string.Join(", ", deviations.Select(kv => $"{kv.Key}={kv.Value}")))}; ornamental licence bases × {licenceScale}; the cambiata's base × {cambiataScale}; the escape's base × {escapeScale}; the striker's exit judged (C114): {!exitOff}; devices refused for this run: {(refused is null ? "the preset's own" : string.Join(", ", refused))}; crotchet run preference: {(runPreference is double rpv ? rpv.ToString("0.#") : "the style's own")}.");
        sb.AppendLine();
        if (seedCount > 0)
        {
            var agent = GeneratedConsonantFourthProbe.MakeAgent(2, 1);
            if (deviations.Count > 0) agent = agent with { RuleWeightValues = deviations };
            var svc = typeof(HarmonicCogencyService);
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            svc.GetMethod("EnsureClassingConfigured", Any)!.Invoke(null, null);
            var build = svc.GetMethod("BuildMovement", Any)!;
            var movements = new PA.Movement?[seedCount];
            var compositions = new Composition?[seedCount];
            var failures = new string?[seedCount];
            // The gates' counts over each seed's last search: how often the C113/C114 gates
            // and the pair gates refused anything at all.
            var gateCounts = new System.Collections.Concurrent.ConcurrentDictionary<string, long>();
            string[] watched = { "strike-exit-unlicensed", "agent-on-resolution-tone", "pair-categorical", "pair-spanned", "melodic-ban", "mode-ban" };
            System.Threading.Tasks.Parallel.For(1, seedCount + 1,
                new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
                i =>
                {
                    JointVoiceSearchEngine.ProbeStrikeExitOff = exitOff;
                    CounterpointStyleAgentDefinition.ProbeRefusedDevices = refused;
                    SearchDiagnostics? last = null;
                    MultiVoiceComposer.ProbeSearchOutcome = o => last = o switch
                    {
                        JointVoiceSearchSuccess s => s.Diagnostics,
                        JointVoiceSearchDeadEnd d => d.Diagnostics,
                        _ => last,
                    };
                    try
                    {
                        var result = CounterpointAgentDeployment.Deploy(
                            new InMemoryBlackboard(), agent, i,
                            suppliedCantusFirmus: null,
                            new GregorianCantusFirmusCommissioner(),
                            timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(limitSeconds), _ => false),
                            captureAnnotations: true);
                        if (!result.Success || result.Assembled is null) { failures[i - 1] = result.DeadEnd?.Cause.ToString() ?? "failed"; return; }
                        var comp = result.Assembled.Composition;
                        compositions[i - 1] = comp;
                        var mf = HarmonicCogencyService.DetermineModeAndFinal(comp);
                        if (mf is null) { failures[i - 1] = "no mode"; return; }
                        var channels = HarmonicCogencyService.DefaultChannelIndices(comp);
                        movements[i - 1] = (PA.Movement)build.Invoke(null, new object[] { comp, channels, mf.Value.Mode, mf.Value.FinalPc })!;
                    }
                    catch (Exception ex) { failures[i - 1] = ex.GetType().Name + ": " + ex.Message; }
                    finally
                    {
                        JointVoiceSearchEngine.ProbeStrikeExitOff = false;
                        CounterpointStyleAgentDefinition.ProbeRefusedDevices = null;
                        MultiVoiceComposer.ProbeSearchOutcome = null;
                        if (last?.RefusalCounts is { } rc)
                            foreach (var key in watched)
                                if (rc.TryGetValue(key, out long n)) gateCounts.AddOrUpdate(key, n, (_, old) => old + n);
                    }
                });
            var generated = new Tally();
            for (int s = 0; s < movements.Length; s++)
                if (movements[s] is { } mov) { generated.Label = $"seed {s + 1}"; generated.Source = compositions[s]; generated.Add(mov); }
            sb.AppendLine(generated.Report($"generated (Late Renaissance polyphony, 2 above + 1 below the Cantus line, seeds 1-{seedCount}, {limitSeconds} s; {movements.Count(m => m != null)} solved)"));
            sb.AppendLine("Gate refusals over each seed's last search: " + string.Join("; ", watched.Select(k => $"{k} {gateCounts.GetValueOrDefault(k)}")));
            foreach (var (f, i) in failures.Select((f, i) => (f, i)).Where(p => p.f != null))
                sb.AppendLine($"  seed {i + 1}: {f}");
            sb.AppendLine();
        }
        if (!string.IsNullOrEmpty(corpusRoot))
        {
            var all = new Tally();
            var four = new Tally();
            foreach (var mov in PA.CorpusLoader.LoadAll(corpusRoot))
            {
                all.Add(mov);
                if (mov.Voices.Count == 4) four.Add(mov);
            }
            sb.AppendLine(all.Report("corpus, all movements"));
            sb.AppendLine(four.Report("corpus, four-voice movements"));
        }
        GrammarParser.ProbeOrnamentLicenceScale = 1.0;
        GrammarParser.ProbeCambiataLicenceScale = 1.0;
        GrammarParser.ProbeEscapeLicenceScale = 1.0;
        JointVoiceSearchEngine.ProbeCrotchetRunPreference = null;
        File.WriteAllText(outPath, sb.ToString());
    }
}
