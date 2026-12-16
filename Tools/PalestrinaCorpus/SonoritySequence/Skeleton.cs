using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PalestrinaAnalysis;
namespace SonoritySequence;

/// <summary>One dissonant tone the commission's shape list does not cover (step 4): the row the
/// exceptions CSV carries. The tone is KEPT SOUNDING in the skeleton, so its effect stands
/// visibly in the numbers rather than being hidden.</summary>
public sealed class ExceptionRow
{
    public required string File, Mode, Voice, Position, PitchName, GrammarKind, BeatClass;
    public int Pitch, Measure;
    public double Beat;
    public long Tick, DurTicks;
}

/// <summary>Which shape list the reduction applies. His rulings of 2026-08-19: EXTENDED is
/// the canonical reading; COMMISSION-LITERAL is published beside it as the bound, so where
/// the two disagree is where the added ornament tissue lives.</summary>
public enum ReductionMode
{
    /// <summary>The commission's shape list applied literally: passing/neighbor only when
    /// metrically weak, suspensions only on strong positions, cambiata and anticipation.
    /// Escape and appoggiatura shapes are exceptions.</summary>
    CommissionLiteral,
    /// <summary>His extension (2026-08-19): every shape the §4 grammar names participates —
    /// passing/neighbor on any position, escapes deleted too, suspensions substituted on any
    /// position, and the appoggiatura (a struck dissonance resolving by step — a suspension
    /// without the preparation) substituted by its resolution tone, his ruling.</summary>
    Extended,
}

/// <summary>What the reduction did to one movement.</summary>
public sealed class SkeletonResult
{
    public required Movement Original;
    public required Movement Skeleton;
    /// <summary>(skeleton voice index, tick) pairs where a suspension substitution SPLIT a note —
    /// the second part's onset is an artifact of the substitution, not a sounded attack, and must
    /// not count as a chord restatement. (An appoggiatura substitution replaces the note from its
    /// own onset — that attack was sounded, so it stays a real attack.)</summary>
    public required HashSet<(int Voice, long Tick)> SyntheticOnsets;
    public required List<ExceptionRow> Exceptions;
    public int RemovedPassing, RemovedNeighbor, RemovedCambiata, RemovedAnticipation, RemovedEscape,
               SubstitutedSuspensions, SubstitutedAppoggiaturas;
    public int TotalRemoved => RemovedPassing + RemovedNeighbor + RemovedCambiata + RemovedAnticipation + RemovedEscape;
}

/// <summary>Builds the consonant skeleton of a movement per the commission of 2026-08-19
/// (settled in the counterpoint thread) and his same-day extension ruling: classify every
/// vertically dissonant tone by its melodic shape using the §4 dissonance grammar (shared
/// source, Dissonance.cs), then
///   - DELETE the struck ornament shapes (which shapes, and with what metric condition,
///     depends on the <see cref="ReductionMode"/>);
///   - SUBSTITUTE each suspension's — and in the extended mode each appoggiatura's —
///     RESOLUTION TONE at the moment of the dissonance;
///   - KEEP every other dissonant tone sounding and write it to the exceptions CSV. Tones whose
///     dissonance exists only against a handled tone — the grammar's agent-of-suspension and
///     passive-hold kinds — are neither removed nor exceptions: their clash partner is the tone
///     the reduction handles, and counting them would double-count every device.
/// </summary>
public static class SkeletonBuilder
{
    /// <summary>Kinds that are the OTHER SIDE of a handled configuration: not removed, not
    /// exceptions.</summary>
    static readonly HashSet<string> BenignKinds = new() { "agent-of-suspension", "passive-hold" };

    public static SkeletonResult Build(Movement mov, ReductionMode mode)
    {
        bool extended = mode == ReductionMode.Extended;
        var events = DissonanceAnalyzer.Analyze(mov);
        var byNote = new Dictionary<(int V, int N), List<DissonanceEvent>>();
        foreach (var ev in events)
        {
            if (!byNote.TryGetValue((ev.VoiceIndex, ev.NoteIndex), out var l))
                byNote[(ev.VoiceIndex, ev.NoteIndex)] = l = new List<DissonanceEvent>();
            l.Add(ev);
        }

        var result = new SkeletonResult
        {
            Original = mov,
            Skeleton = null!,
            SyntheticOnsets = new HashSet<(int, long)>(),
            Exceptions = new List<ExceptionRow>(),
        };

        var deleted = new HashSet<(int V, int N)>();
        var substitutions = new Dictionary<(int V, int N), (long FromTick, int ReplacementPitch)>();

        foreach (var ((vi, ni), evs) in byNote)
        {
            var voice = mov.Voices[vi];
            var note = voice.Notes[ni];

            // A substitution shape: the grammar's held-suspension kind (commission-literal:
            // strong positions only; extended: any position), and in the extended mode the
            // appoggiatura — a struck dissonance resolving by step, substituted by its
            // resolution like a suspension (his ruling 2026-08-19). Both kinds guarantee a
            // following note (the resolution) by the grammar's construction.
            DissonanceEvent? subEv = evs
                .Where(e => (e.Kind == "suspension" && (extended || e.BeatClass == "strong-quarter"))
                         || (extended && e.Kind == "appoggiatura"))
                .OrderBy(e => e.Tick).FirstOrDefault();

            // A deletable ornament: the struck-ornament kinds. Commission-literal applies the
            // weak-position requirement to passing and neighbor and excludes the escape;
            // extended deletes all of them on any position.
            DissonanceEvent? orn = evs.FirstOrDefault(e =>
                e.Kind is "passing" or "neighbor"
                    ? extended || e.BeatClass != "strong-quarter"
                    : e.Kind is "cambiata" or "anticipation" || (extended && e.Kind == "escape"));

            if (subEv is not null)
            {
                // The resolution tone, substituted from the moment of the dissonance.
                substitutions[(vi, ni)] = (subEv.Tick, voice.Notes[ni + 1].Pitch);
                if (subEv.Kind == "suspension") result.SubstitutedSuspensions++;
                else result.SubstitutedAppoggiaturas++;
                // Any further non-benign shapes on the same note are exceptions, visibly.
                foreach (var e in evs)
                    if (!ReferenceEquals(e, subEv) && !BenignKinds.Contains(e.Kind)
                        && e.Kind != "suspension" && !(extended && e.Kind == "appoggiatura"))
                        result.Exceptions.Add(Row(mov, voice, note, e));
            }
            else if (orn is not null)
            {
                deleted.Add((vi, ni));
                switch (orn.Kind)
                {
                    case "passing": result.RemovedPassing++; break;
                    case "neighbor": result.RemovedNeighbor++; break;
                    case "cambiata": result.RemovedCambiata++; break;
                    case "anticipation": result.RemovedAnticipation++; break;
                    case "escape": result.RemovedEscape++; break;
                }
            }
            else
            {
                foreach (var e in evs)
                    if (!BenignKinds.Contains(e.Kind))
                        result.Exceptions.Add(Row(mov, voice, note, e));
            }
        }

        // Build the skeleton movement: same voices, ornament notes deleted, suspension notes
        // split at the dissonance with the resolution pitch substituted.
        var skelVoices = new List<VoicePart>(mov.Voices.Count);
        for (int vi = 0; vi < mov.Voices.Count; vi++)
        {
            var v = mov.Voices[vi];
            var notes = new List<CorpusNote>(v.Notes.Count);
            for (int ni = 0; ni < v.Notes.Count; ni++)
            {
                if (deleted.Contains((vi, ni))) continue;
                var n = v.Notes[ni];
                if (substitutions.TryGetValue((vi, ni), out var sub))
                {
                    if (sub.FromTick > n.OnTick)
                    {
                        notes.Add(new CorpusNote(n.Channel, n.Pitch, n.OnTick, sub.FromTick));
                        // Only a mid-note split creates an artificial onset. An appoggiatura
                        // substitution starts at the note's own onset — that attack was
                        // sounded, so it stays a real attack for statement counting.
                        result.SyntheticOnsets.Add((vi, sub.FromTick));
                    }
                    notes.Add(new CorpusNote(n.Channel, sub.ReplacementPitch, sub.FromTick, n.OffTick));
                }
                else notes.Add(n);
            }
            var sv = new VoicePart { Name = v.Name, Channel = v.Channel, Rank = v.Rank, Notes = notes };
            sv.ScoreIndex = v.ScoreIndex;
            skelVoices.Add(sv);
        }

        result.Skeleton = new Movement
        {
            RelPath = mov.RelPath,
            Mass = mov.Mass,
            Name = mov.Name,
            Division = mov.Division,
            Voices = skelVoices,
            TimeSigs = mov.TimeSigs,
            LastOffTick = mov.LastOffTick,
            FinalPc = mov.FinalPc,
            KeySignatureFlats = mov.KeySignatureFlats,
        };
        result.Skeleton.AssignVoicePositions();
        return result;
    }

    static readonly string[] PcName = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
    public static string NameOfPc(int pc) => PcName[((pc % 12) + 12) % 12];

    static ExceptionRow Row(Movement mov, VoicePart v, CorpusNote n, DissonanceEvent e) => new()
    {
        File = mov.RelPath,
        Mode = mov.Mode,
        Voice = v.Name,
        Position = v.Position,
        Pitch = n.Pitch,
        PitchName = NameOfPc(n.Pitch) + (n.Pitch / 12 - 1),
        GrammarKind = e.Kind,
        BeatClass = e.BeatClass,
        Tick = e.Tick,
        DurTicks = e.DurTicks,
        Measure = e.Measure,
        Beat = e.Beat,
    };
}
