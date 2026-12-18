using System;
using System.Collections.Generic;
using System.Linq;
using PalestrinaAnalysis;
using SonoritySequence;
using Zylafaun.Models;

namespace Zylafaun.Services.Analysis.Cogency
{
    // ─────────────────────────────────────────────────────────────────────────
    // C91 (2026-09-06): the harmonic-cogency measures, computed INSIDE the app
    // over any composition. The pipeline is the corpus battery's own — the
    // shared code in RootTrace/HarmonicCogency, compiled into this assembly —
    // scored against the SHIPPED corpus-trained tables (Generated\Cogency), so
    // every number here means "measured against the same Palestrina expectation
    // the battery measured." Mode and final are explicit arguments (his ruling);
    // the result is per-event records plus NAMED SERIES, one per measure, so a
    // future entrainment dimension (imitation salience, the runs' landing
    // expectation) adds a series without touching this shape.
    //
    // What differs from the corpus pass, stated once:
    //   - phrase closes come from sounding pauses alone — the corpus's
    //     suspension-cadence anchors are corpus results the app does not load,
    //     so EventsToClose counts to the next pause and ClosesAtPause replaces
    //     the battery's cadence flag;
    //   - onsets quantize to the corpus tick (13,305,600 chronons) on the way
    //     in, so sub-tick placements shift by up to half a tick;
    //   - a composition declaring a mode the tables never measured is scored
    //     against the uniform fallback in every context (the numbers then say
    //     only "unmeasured expectation").
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One traced root event of the measured composition, in app time
    /// (chronons; bar and beat from the composition's own measures). NaN in a
    /// score field means the value does not exist there — a stretch's opening
    /// events have no prospect, its closing events no retrospect, and the piece
    /// teaches nothing until it has been heard (his 2d: the curves carry gaps).
    /// Prospect, Retrospect and PieceSoFar are SURPRISAL in bits, the battery's own
    /// terms (the verify gate compares them); what the user sees is their fit,
    /// <c>HarmonicCogency.FitBits</c> (C91 ninth amendment).</summary>
    public sealed record CogencyEvent(
        ulong StartChronon, ulong EndChronon, int Measure, double Beat,
        int RootPc, string RootName, string Quality, string Position, bool FifthPresent, string Kind,
        double Authority, int Degree,
        int HindemithRootPc, double HindemithRank, double HindemithStrength,
        bool DissonanceRelease, bool DissonantCapture, string DissonanceReleaseKind,
        int EventsToClose, bool ClosesAtPause,
        double Prospect, double Retrospect, double Revelation, double PieceSoFar, double Contour,
        int Stretch);

    /// <summary>One named curve over the events: Values[i] belongs to Events[i];
    /// NaN is a gap, drawn as a break in the plot.</summary>
    public sealed record CogencySeries(string Name, IReadOnlyList<double> Values);

    /// <summary>Everything one measurement produces.</summary>
    public sealed class CogencyMeasurement
    {
        public required string Mode;
        public required int FinalPc;
        public required IReadOnlyList<CogencyEvent> Events;
        public required IReadOnlyList<CogencySeries> Series;
        /// <summary>What was measured against what — shown by the window under its plot title.</summary>
        public required string Provenance;
    }

    public static class HarmonicCogencyService
    {
        /// <summary>The mode names the shipped tables actually hold — what the window's
        /// mode drop list offers. Any other string is legal and scores against the
        /// uniform fallback everywhere.</summary>
        public static IReadOnlyList<string> KnownModes { get; } =
            Zylafaun.Generated.Cogency.GeneratedCogencyTables.Trigram
                .Select(t => t.Mode).Distinct().OrderBy(m => m, StringComparer.Ordinal).ToList();

        /// <summary>The six mode names a composition can declare or an analysis can
        /// determine — KnownModes without the "unclassified"/"unknown" table buckets.</summary>
        static readonly string[] RealModes =
            { "Ionian", "Dorian", "Phrygian", "Lydian", "Mixolydian", "Aeolian" };

        /// <summary>The untransposed final of each of the six modes — the reference
        /// point of the Harmonic Flow window's anomalous-final remark (his word
        /// 2026-09-07) and of the transposition arrow in a corpus composition's title
        /// (his order 2026-11-01). "unclassified" and "unknown" have none.</summary>
        public static readonly IReadOnlyDictionary<string, int> UntransposedFinalPc =
            new Dictionary<string, int>
            {
                ["Ionian"] = 0, ["Dorian"] = 2, ["Phrygian"] = 4,
                ["Lydian"] = 5, ["Mixolydian"] = 7, ["Aeolian"] = 9,
            };

        /// <summary>The mode's name with an arrow after it when the final is a
        /// transposition of the mode's untransposed final — "Dorian↑" for Dorian on G,
        /// the one-flat transposition a fourth above D; "Dorian" alone on D. The arrow
        /// points the shorter way round from the untransposed final: up for one to six
        /// semitones above it, down for one to five below (session's choice: a tritone
        /// away counts as up). A mode with no untransposed final is returned as is.</summary>
        public static string ModeWithTransposition(string mode, int finalPc)
        {
            if (mode is null) throw new ArgumentNullException(nameof(mode));
            if (!UntransposedFinalPc.TryGetValue(mode, out int untransposedPc)) return mode;
            int up = ((finalPc - untransposedPc) % 12 + 12) % 12;
            return up == 0 ? mode : up <= 6 ? mode + "↑" : mode + "↓";
        }

        // Classing (the shared corpus-analysis pipeline's sonority classer) reads two
        // statics that Configure() fills; the corpus tool's Main configures them, and a
        // process that measures without configuring gets a silent analyzer refusal —
        // every Hindemith reading -1 (found 2026-09-07: the verify gate runs inside the
        // configured tool, so it could not see this). Configured once, lazily.
        static bool _classingConfigured;
        static readonly object _classingLock = new();

        static void EnsureClassingConfigured()
        {
            if (_classingConfigured) return;
            lock (_classingLock)
            {
                if (_classingConfigured) return;
                Classing.Configure();
                _classingConfigured = true;
            }
        }

        /// <summary>The channels a measurement reads by default: every surface channel
        /// holding at least one note.</summary>
        public static IReadOnlyList<int> DefaultChannelIndices(Composition composition)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));
            var result = new List<int>();
            foreach (var meta in composition.ChannelMetadata.Values.OrderBy(m => m.ChannelIndex))
            {
                if (!meta.IsSurface) continue;
                if (ChannelNotes(composition, meta.ChannelIndex).Any()) result.Add(meta.ChannelIndex);
            }
            return result;
        }

        /// <summary>Measures the composition's harmonic cogency: the C81/C82 root trace
        /// over the selected channels, per-event dyad authority from the shipped §14
        /// table, and the surprisal scores against the shipped per-mode trigram plus the
        /// piece's own causal bigram. Deterministic; recompute after any edit.</summary>
        /// <param name="channelIndices">The channels forming the texture — each must be
        /// monophonic (one sounding note at a time; tied segments count as one note).</param>
        /// <param name="mode">The mode name the trigram is keyed by (see <see cref="KnownModes"/>).</param>
        /// <param name="finalPc">Pitch class of the final, 0–11; degrees are measured above it.</param>
        public static CogencyMeasurement Measure(
            Composition composition, IReadOnlyList<int> channelIndices, string mode, int finalPc)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));
            if (channelIndices is null || channelIndices.Count == 0)
                throw new ArgumentException("At least one channel must be selected.", nameof(channelIndices));
            if (string.IsNullOrWhiteSpace(mode)) throw new ArgumentException("A mode name is required.", nameof(mode));
            if (finalPc is < 0 or > 11) throw new ArgumentOutOfRangeException(nameof(finalPc));

            EnsureClassingConfigured();
            var mov = BuildMovement(composition, channelIndices, mode, finalPc);

            var acc = new RootTrace.Acc();
            var removedByKind = new Dictionary<string, int>();
            RootTrace.ProcessReduced(mov, new List<long>(), acc, removedByKind);
            RootTrace.Reweight(acc, HarmonicCogency.ShippedDistTable());

            var rows = HarmonicCogency.BuildRows(mov, acc.Union);
            HarmonicCogency.MarkDissonanceCaptures(mov, rows, new HarmonicCogency.DissonanceTallies());
            HarmonicCogency.ScoreRows(rows, HarmonicCogency.TrigramModel.FromShipped());

            var events = new List<CogencyEvent>(rows.Count);
            foreach (var r in rows)
            {
                ulong start = checked((ulong)(r.E.Start * HarmonicCogency.ChrononsPerTick));
                ulong end = checked((ulong)(r.E.End * HarmonicCogency.ChrononsPerTick));
                var (measure, beat) = LocateInComposition(composition, start);
                events.Add(new CogencyEvent(
                    start, end, measure, beat,
                    r.E.RootPc, SkeletonBuilder.NameOfPc(r.E.RootPc), r.E.Quality, r.E.Position,
                    r.E.FifthPresent, r.E.Kind,
                    r.E.Weight, r.Deg,
                    r.E.HRootPc, r.E.HRank, r.E.HStrength,
                    r.DissonanceRelease, r.DissonantCapture, r.DissonanceReleaseKind,
                    r.EventsToClose, ClosesAtPause: true,
                    r.SF, r.SR, r.R, r.SIntra, r.Contour,
                    r.Stretch));
            }

            var series = new List<CogencySeries>
            {
                // The three expectation curves are drawn as FIT (C91 ninth amendment:
                // higher = fits the ear's anticipation better); the events keep surprisal.
                new("Prospect", events.Select(e => HarmonicCogency.FitBits(e.Prospect)).ToList()),
                new("Retrospect", events.Select(e => HarmonicCogency.FitBits(e.Retrospect)).ToList()),
                new("Revelation", events.Select(e => e.Revelation).ToList()),
                new("Piece so far", events.Select(e => HarmonicCogency.FitBits(e.PieceSoFar)).ToList()),
                new("Authority", events.Select(e => e.Authority).ToList()),
                new("Root strength", events.Select(e => e.HindemithStrength < 0 ? double.NaN : e.HindemithStrength).ToList()),
            };

            return new CogencyMeasurement
            {
                Mode = mode,
                FinalPc = finalPc,
                Events = events,
                Series = series,
                Provenance = $"{mode} on {SkeletonBuilder.NameOfPc(finalPc)}, " +
                    $"{channelIndices.Count} channel{(channelIndices.Count == 1 ? "" : "s")}, " +
                    $"{events.Count} events; corpus-trained tables (Generated\\Cogency)",
            };
        }

        // ── mode and final, determined from the composition itself ─────────────
        // (his order 2026-09-07: the user is not assigned this task except where it
        // cannot otherwise be determined). Three sources, in order:
        //   1. the composition's DECLARED key fields, when KeyMode names one of the
        //      six modes the tables know (the "C Major" default never counts — Major
        //      is not a table mode, so an untouched default cannot masquerade);
        //   2. a stored C90 analysis annotation's Source line, which names the corpus
        //      source's mode and final ("…, Mixolydian on G") — the excerpt files all
        //      carry these;
        //   3. analysis: the final from the concluding sonority's lowest tone (the
        //      corpus's own practice), the signature inferred from the notes (one
        //      flat when Bb outweighs B natural — MY construction, flagged), and the
        //      pair mapped by the corpus's own derived-mode mapping, the ruled
        //      Lydian exception included (reused, not copied).
        // Null when none of the three answers — the rare case that stays the user's.

        /// <summary>A Prospect, Retrospect or Piece-so-far surprisal shown as fit, in bits
        /// over chance (C91 ninth amendment; higher fits the ear's anticipation better).
        /// NaN stays NaN.</summary>
        public static double Fit(double surprisal) => HarmonicCogency.FitBits(surprisal);

        /// <summary>Determines the mode and final the composition itself carries or
        /// reveals, or null when it cannot be determined and the pick is the user's.</summary>
        public static (string Mode, int FinalPc)? DetermineModeAndFinal(Composition composition)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));

            // 1. The declared key fields.
            if (composition.Definition is { } def
                && RealModes.Contains(def.KeyMode, StringComparer.OrdinalIgnoreCase)
                && TryParsePitchName(def.KeyNote, out int declaredPc))
            {
                string declared = RealModes.First(m =>
                    string.Equals(m, def.KeyMode, StringComparison.OrdinalIgnoreCase));
                return (declared, declaredPc);
            }

            // 2. A stored analysis annotation's Source line.
            foreach (var note in AllSurfaceNotes(composition))
            {
                var src = note.AnalysisAnnotation?.Lines
                    .FirstOrDefault(l => l.Label == "Source")?.Value;
                if (src is null) continue;
                int comma = src.LastIndexOf(", ", StringComparison.Ordinal);
                if (comma < 0) continue;
                string[] parts = src[(comma + 2)..].Split(" on ", StringSplitOptions.TrimEntries);
                if (parts.Length == 2
                    && RealModes.Contains(parts[0], StringComparer.Ordinal)
                    && TryParsePitchName(parts[1], out int annotatedPc))
                    return (parts[0], annotatedPc);
            }

            // 3. Analysis of the notes themselves.
            var notes = AllSurfaceNotes(composition).ToList();
            if (notes.Count == 0) return null;

            ulong lastStart = notes.Max(n => n.AbsoluteStartTime);
            int finalPc = notes
                .Where(n => n.AbsoluteStartTime <= lastStart
                            && lastStart < n.AbsoluteStartTime + (n.MetricChronons ?? 0UL))
                .Select(n => n.MidiNoteNum)
                .DefaultIfEmpty(notes[^1].MidiNoteNum)
                .Min() % 12;

            int bFlats = notes.Count(n => n.MidiNoteNum % 12 == 10);
            int bNaturals = notes.Count(n => n.MidiNoteNum % 12 == 11);
            int flats = bFlats > bNaturals ? 1 : 0;

            // The corpus's own derived-mode mapping, reused through the Movement
            // property that holds it (one implementation, never copied here).
            string mode = new Movement
            {
                RelPath = "", Mass = "", Name = "", Division = 1,
                Voices = new List<VoicePart>(), TimeSigs = new List<TimeSigEvent>(),
                FinalPc = finalPc, KeySignatureFlats = flats,
            }.Mode;
            return RealModes.Contains(mode, StringComparer.Ordinal) ? (mode, finalPc) : null;
        }

        /// <summary>"C", "F#", "Bb" (also ♯/♭) → pitch class 0–11; false for anything else.</summary>
        static bool TryParsePitchName(string? name, out int pc)
        {
            pc = -1;
            if (string.IsNullOrWhiteSpace(name)) return false;
            string s = name.Trim();
            int letter = char.ToUpperInvariant(s[0]) switch
            {
                'C' => 0, 'D' => 2, 'E' => 4, 'F' => 5, 'G' => 7, 'A' => 9, 'B' => 11,
                _ => -1,
            };
            if (letter < 0) return false;
            int shift = 0;
            foreach (char c in s[1..])
                shift += c switch { '#' or '♯' => 1, 'b' or '♭' => -1, _ => -100 };
            if (shift is < -2 or > 2) return false;
            pc = ((letter + shift) % 12 + 12) % 12;
            return true;
        }

        static IEnumerable<ZyNote> AllSurfaceNotes(Composition composition)
        {
            foreach (var meta in composition.ChannelMetadata.Values.OrderBy(m => m.ChannelIndex))
            {
                if (!meta.IsSurface) continue;
                foreach (var n in ChannelNotes(composition, meta.ChannelIndex)) yield return n;
            }
        }

        // ── the adapter: composition → the shared pipeline's movement shape ──

        static Movement BuildMovement(
            Composition composition, IReadOnlyList<int> channelIndices, string mode, int finalPc)
        {
            var voices = new List<VoicePart>();
            foreach (int ci in channelIndices)
            {
                string name = composition.ChannelMetadata.TryGetValue(ci, out var meta) && meta.Name.Length > 0
                    ? meta.Name : $"Channel {ci}";

                var merged = Playback.ScheduledPlaybackService
                    .MergeTiedSegments(ChannelNotes(composition, ci))
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ToList();
                if (merged.Count == 0)
                    throw new InvalidOperationException($"Channel \"{name}\" holds no notes.");

                var notes = new List<CorpusNote>(merged.Count);
                foreach (var n in merged)
                {
                    long onTick = ToTick(n.AbsoluteStartTime);
                    long offTick = ToTick(n.AbsoluteStartTime + (n.MetricChronons ?? 0UL));
                    if (offTick <= onTick) continue;
                    notes.Add(new CorpusNote(ci, n.MidiNoteNum, onTick, offTick));
                }
                for (int i = 1; i < notes.Count; i++)
                    if (notes[i].OnTick < notes[i - 1].OffTick)
                        throw new InvalidOperationException(
                            $"Channel \"{name}\" sounds two notes at once (bar area of tick {notes[i].OnTick}); " +
                            "the measurement reads one voice per channel.");

                voices.Add(new VoicePart { Name = name, Channel = ci, Rank = 0, Notes = notes });
            }

            // Top-first registral order, the shape every corpus reader delivers.
            voices = voices.OrderByDescending(v => v.Notes.Average(n => (double)n.Pitch)).ToList();
            for (int i = 0; i < voices.Count; i++) { voices[i].Rank = i; voices[i].ScoreIndex = i; }

            var mov = new Movement
            {
                RelPath = string.IsNullOrWhiteSpace(composition.Title) ? "composition" : composition.Title,
                Mass = "",
                Name = string.IsNullOrWhiteSpace(composition.Title) ? "composition" : composition.Title,
                Division = (int)NoteValue.Tpq,
                Voices = voices,
                // C99: the app's 4/4 bar in Palestrina's original values is one semibreve
                // tactus. Read as 2/2 — strong on its first minim, weak on its second, as
                // the corpus reads each half of its 4/2 bar; bar length and beat numbers
                // are those of 4/4. The grammar's consonant fourth depends on it.
                TimeSigs = new List<TimeSigEvent> { new(0, 2, 2) },
                FinalPc = finalPc,
                ModeOverride = mode,
                LastOffTick = voices.SelectMany(v => v.Notes).Max(n => n.OffTick),
            };
            mov.AssignVoicePositions();
            return mov;
        }

        static IEnumerable<ZyNote> ChannelNotes(Composition composition, int channelIndex)
        {
            foreach (var measure in composition.Measures)
            {
                var bar = measure.GetChannelBar(channelIndex);
                if (bar is null) continue;
                foreach (var e in bar.Events)
                    if (e is ZyNote note && (note.MetricChronons ?? 0UL) > 0UL)
                        yield return note;
            }
        }

        /// <summary>Chronon → corpus tick, rounded to nearest (integer arithmetic, exact
        /// for anything the excerpt writer produced; half-tick worst case otherwise).</summary>
        static long ToTick(ulong chronons)
            => (long)((chronons + (ulong)(HarmonicCogency.ChrononsPerTick / 2))
                      / (ulong)HarmonicCogency.ChrononsPerTick);

        /// <summary>1-based bar number and 1-based quarter-note beat from the
        /// composition's OWN measure grid — the numbers he sees in the piano roll.</summary>
        static (int Measure, double Beat) LocateInComposition(Composition composition, ulong chronon)
        {
            foreach (var m in composition.Measures)
            {
                if (chronon >= m.StartTime && chronon < m.StartTime + m.Duration)
                    return (m.MeasureNumber,
                        (chronon - m.StartTime) / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE + 1.0);
            }
            var last = composition.Measures.LastOrDefault();
            return last is null ? (1, 1.0) : (last.MeasureNumber, 1.0);
        }
    }
}
