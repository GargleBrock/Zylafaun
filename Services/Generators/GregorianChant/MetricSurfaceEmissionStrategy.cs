using System.Collections.Immutable;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Assembles a chant unit as a continuous chronon stream and applies the shaping
/// passes — phrase rests, mora vocis, duration-based breathing (incisiones),
/// cadence detection, and finalis sustain.  These passes operate on note durations
/// and phrase structure, not on the metric bar grid, so they are meter-independent.
///
/// The final packaging depends on the approach:
///   - <see cref="RhythmApproach.PseudoMetric"/>: sliced into uniform-width metric
///     bars (<see cref="ZyNote"/>) via <see cref="SchematicSurfaceEmitter.EmitMetricUniformBars"/>.
///   - <see cref="RhythmApproach.Solesmes"/>: emitted into a free-meter (a-metric)
///     channel (<see cref="ZyAMNote"/>/<see cref="ZyAMRest"/>) via
///     <see cref="SchematicSurfaceEmitter.EmitAmetricUniformBars"/> — the same shaping,
///     but the events float freely under the 4/4 visual guides instead of being sliced.
/// </summary>
internal sealed class MetricSurfaceEmissionStrategy : ISurfaceEmissionStrategy
{
    public SurfaceEmission? Emit(
        ChantMelodyGenerator.ChantUnitResult unit,
        RhythmApproach approach,
        string resourceNameId,
        Random rng,
        RestLengthControls restLengths,
        ulong originChronon = 0)
    {
        int finalisMidi = ChantMelodyGenerator.DefaultFinalisMidi(unit.Mode);

        // D441, D486: in Free Metric a rest ends on a crotchet line or a bar line
        // (FreeMetricRestAlignment.Place). originChronon places this unit against the piece's
        // bar lines; the bar and the beat are the active meter's.
        bool alignRests = approach == RhythmApproach.PseudoMetric
            && PseudoMetricRhythmAllocator.Parameters.IsFreeMetric;
        // D443 seventeenth amendment: where the tempo slows into each cadence — Pseudo-metric
        // proper (even quavers, not Free Metric) — a cadence note is not lengthened in writing
        // as well: no phrase-level mora vocis and no finalis sustain. The note keeps the length
        // the rhythm drew for it. The Arsis / Thesis tempo switch does not change this (its
        // sixteenth amendment: with it off the notes are written the same).
        var pseudoMetric = PseudoMetricRhythmAllocator.Parameters;
        bool tempoSlowsCadences = ChantTempoCurve.ShapesByTempo(approach, pseudoMetric)
            && pseudoMetric.EnableMeteredGradient;
        ulong alignBar = SchematicSurfaceEmitter.ActiveBarWidthChronons;
        ulong alignBeat = SchematicSurfaceEmitter.ActiveBeatChronons;

        // ISS-073: the graded breathing hierarchy. The cadential sites below draw their
        // duration from the level they serve, so a tract can breathe broadly at
        // phrase/verse cadences while keeping light commas short.
        //
        // SUBORDINATE pauses fit INSIDE the note they follow (his ruling
        // 2026-08-13, superseding his 2026-07-10 extend-by-a-sixteenth form):
        // a breath is a MARK — the preceding note is SHORTENED by a sixteenth
        // and the vacated tail is the audible sixteenth rest, so the running
        // offset and the piece's total time do not move. The choir sustains
        // through it; no cadence and no length ceiling attaches to a breath.
        ulong finalCadenceRest = restLengths.PhraseFinalCadence;
        ulong medialCadenceRest = restLengths.PhraseMedialCadence;

        // D462 second amendment: breathing places inside long phrases (the rhythm page's
        // "Breathing places" switch; Pseudo-metric and Free Metric). A written minim in the
        // lengths this unit is drawn in: Pseudo-metric proper is written at twice its drawn
        // length (D519), Free Metric as drawn.
        bool breathingPlaces = approach == RhythmApproach.PseudoMetric
            && pseudoMetric.BreathingPlaces && pseudoMetric.BreathingPlaceAfterNotes > 0;
        ulong writtenMinim = ChrononTime.CHRONONS_PER_HALF_NOTE
            / (ulong)(ChantTempoCurve.ShapesByTempo(approach, pseudoMetric) ? ChantMelodyGenerator.PseudoMetricLengthFactor : 1);

        var allEntries = ImmutableArray.CreateBuilder<TimedPitchEntry>();
        ulong runningOffset = 0;

        // D486: the rest about to be placed at runningOffset, after the last entry. In Free
        // Metric it ends on a crotchet line: lengthened to the next one, or — when one lies a
        // sixteenth or less behind its end and the note before it is a crotchet or longer —
        // moved back onto it, that note ending as much sooner; a crotchet rest less than a quaver
        // before the bar line runs to it. Other rhythms keep the rest exactly as set.
        ulong PlaceRest(ulong length)
        {
            if (!alignRests || allEntries.Count == 0)
                return length;
            var before = allEntries[^1];
            var placement = FreeMetricRestAlignment.Place(originChronon + runningOffset, length,
                before.IsRest ? 0UL : before.ChrononDuration, alignBar, alignBeat);
            if (placement.PullBack > 0)
            {
                allEntries[^1] = before with { ChrononDuration = before.ChrononDuration - placement.PullBack };
                runningOffset -= placement.PullBack;
            }
            return placement.Length;
        }

        // D443 nineteenth amendment: lengthen the last entry, a cadence word's last note, until
        // it stands out from the notes before it by his formula (CadenceFinalLength). Lengths and
        // distances are read as WRITTEN (Pseudo-metric is written at twice its drawn length,
        // D519); the look-back is in written bars.
        void LengthenCadenceFinal(Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind segment, bool endsTheChant)
        {
            double ratio = endsTheChant ? pseudoMetric.CadenceFinalChantEndRatio
                : segment == Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Termination ? pseudoMetric.CadenceFinalClosingRatio
                : segment == Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Mediatio ? pseudoMetric.CadenceFinalMedialRatio
                : 0;
            if (!(ratio > 0) || allEntries.Count < 2 || allEntries[^1].IsRest)
                return;
            // Always the written scale (not the tests' drawn-length switch), so a piece kept at
            // its drawn lengths is exactly half the written one.
            double factor = ChantMelodyGenerator.PseudoMetricLengthFactor;
            double quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            double barWritten = (alignBar > 0 ? alignBar : 4 * ChrononTime.CHRONONS_PER_QUARTER_NOTE) / quarter;
            double lookBack = pseudoMetric.CadenceFinalLookBackBars * barWritten;

            var last = allEntries[^1];
            var before = new List<(double Length, double Distance)>();
            for (int j = allEntries.Count - 2; j >= 0; j--)
            {
                var e = allEntries[j];
                if (e.IsRest || e.ChrononStart + e.ChrononDuration < allEntries[j + 1].ChrononStart)
                    break; // the previous rest (or a gap) ends the window
                double length = e.ChrononDuration * factor / quarter;
                double distance = (last.ChrononStart - (e.ChrononStart + e.ChrononDuration / 2.0)) * factor / quarter;
                if (distance >= lookBack)
                    break;
                before.Add((length, distance));
            }
            if (CadenceFinalLength.Required(before, lookBack, ratio,
                    pseudoMetric.CadenceFinalSpreadWeight, pseudoMetric.CadenceFinalNearSlope) is not double required)
                return;
            double written = last.ChrononDuration * factor / quarter;
            if (written >= required - 1e-6)
                return;
            ulong raised = (ulong)Math.Round(CadenceFinalLength.RaiseTo(required) * quarter / factor);
            if (raised <= last.ChrononDuration)
                return;
            runningOffset += raised - last.ChrononDuration;
            allEntries[^1] = last with { ChrononDuration = raised };
        }

        // Build a set of word indices that are the last word of each phrase.
        // An eighth-note rest gap is inserted at these boundaries.
        HashSet<int>? phraseLastWordIndices = null;
        HashSet<int>? phraseStartWordIndices = null;
        if (unit.PhraseStartIndices is { Count: > 0 } psi)
        {
            phraseLastWordIndices = new HashSet<int>();
            phraseStartWordIndices = new HashSet<int>(psi);
            for (int p = 0; p < psi.Count; p++)
            {
                // Last word of phrase p = (start of phrase p+1) - 1,
                // or (total word count - 1) for the final phrase.
                int lastWord = (p + 1 < psi.Count)
                    ? psi[p + 1] - 1
                    : unit.Words.Count - 1;
                phraseLastWordIndices.Add(lastWord);
            }
        }

        // ── Breath time (D462) ────────────
        // A single breath sustains roughly 8–12 s of comfortable phonation. The
        // breath marks (a sixteenth out of the end of the note they follow, his
        // 2026-08-13 ruling) are placed AFTER the unit is laid out, by
        // BreathPlacement: due at the target breath time in SECONDS (his "It's
        // actually breath time ... the time span which will have to be
        // estimated"), falling only after a note long against the two before it,
        // moved onto a cadence within a word or two.
        double breathTargetSeconds = approach switch
        {
            RhythmApproach.Solesmes => SolesmesRhythmAllocator.Parameters.BreathTargetSeconds,
            RhythmApproach.Semiological => SemiologicalRhythmAllocator.Parameters.BreathTargetSeconds,
            _ => PseudoMetricRhythmAllocator.Parameters.BreathTargetSeconds
        };
        double breathMaxSeconds = approach switch
        {
            RhythmApproach.Solesmes => SolesmesRhythmAllocator.Parameters.BreathMaxSeconds,
            RhythmApproach.Semiological => SemiologicalRhythmAllocator.Parameters.BreathMaxSeconds,
            _ => PseudoMetricRhythmAllocator.Parameters.BreathMaxSeconds
        };
        // Each word's place among the entries, for the breath marks.
        var wordSpans = new List<(int Word, int Start, int Count, ImmutableArray<Zylafaun.DataAnalytics.Tonal.ChantNoteFlags> Flags)>();

        int currentPhraseEntryStartIndex = 0;

        // The time sung since the last rest (a phrase boundary or a medial
        // cadence rest), in chronons. Reset at each phrase start and after each
        // medial cadence rest; the breath marks, placed later, do not reset it.
        ulong chrononsSinceLastBreath = 0;

        // ── Table-driven cadence detection ──
        // When the time since the last rest reaches MinCadenceBreakSeconds and
        // the trailing entries match a cadence pattern, the word boundary takes
        // a medial cadence rest.
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        var contract = ModalContract.Get(unit.Mode);

        double minCadenceBreakSeconds = approach switch
        {
            RhythmApproach.Solesmes => SolesmesRhythmAllocator.Parameters.MinCadenceBreakSeconds,
            RhythmApproach.Semiological => SemiologicalRhythmAllocator.Parameters.MinCadenceBreakSeconds,
            _ => PseudoMetricRhythmAllocator.Parameters.MinCadenceBreakSeconds
        };
        ulong minCadenceBreakChronons = minCadenceBreakSeconds > 0
            ? BreathPlacement.Chronons(minCadenceBreakSeconds)
            : 0;

        // ── Top-down proportional budget allocation ──
        // When the unit carries a chronon budget from the user's
        // percent-space proportions, distribute it across words so
        // the final footprint respects the user's specifications.
        ulong[]? wordBudgets = null;
        if (unit.UnitChrononBudget > 0)
        {
            int phraseCount = unit.PhraseStartIndices?.Count ?? 1;
            wordBudgets = ProportionalBudgetAllocator.AllocateWordBudgets(
                unit.Words, unit.UnitChrononBudget,
                phraseCount, unit.Genre, approach);
        }

        // ── Per-word phrase-progress windows ──
        // For the PseudoMetric metered-agogic gradient, each word needs to know
        // where it sits within its phrase so the per-note note-length ramp spans
        // the whole phrase (not the single word). Compute each word's
        // [start, end] fraction of its phrase's total note count. Words outside
        // any detected phrase range keep the full window [0, 1].
        int totalWords = unit.Words.Count;
        var phraseProgStart = new double[totalWords];
        var phraseProgEnd = new double[totalWords];
        for (int w = 0; w < totalWords; w++) { phraseProgStart[w] = 0.0; phraseProgEnd[w] = 1.0; }
        {
            var phraseRanges = new List<(int start, int end)>();
            if (unit.PhraseStartIndices is { Count: > 0 } pri)
            {
                for (int pp = 0; pp < pri.Count; pp++)
                {
                    int s = pri[pp];
                    int e = (pp + 1 < pri.Count) ? pri[pp + 1] - 1 : totalWords - 1;
                    phraseRanges.Add((s, e));
                }
            }
            else
            {
                phraseRanges.Add((0, totalWords - 1));
            }

            foreach (var (s, e) in phraseRanges)
            {
                if (s < 0 || e >= totalWords || e < s) continue;

                long phraseNotes = 0;
                for (int w = s; w <= e; w++)
                    phraseNotes += Math.Max(1, unit.Words[w].Schematic.Degrees.Length);

                long acc = 0;
                for (int w = s; w <= e; w++)
                {
                    int wn = Math.Max(1, unit.Words[w].Schematic.Degrees.Length);
                    phraseProgStart[w] = phraseNotes > 0 ? (double)acc / phraseNotes : 0.0;
                    acc += wn;
                    phraseProgEnd[w] = phraseNotes > 0 ? (double)acc / phraseNotes : 1.0;
                }
            }
        }

        // The unit-final cadence stamp (mora vocis on the unit's LAST NOTE, D277)
        // must land on the last word that HAS notes — a trailing hole/rest word
        // would otherwise absorb the "last word" position and the stamp with it.
        int lastSoundingWordIndex = -1;
        for (int k = unit.Words.Count - 1; k >= 0; k--)
        {
            if (!unit.Words[k].IsRest) { lastSoundingWordIndex = k; break; }
        }

        // D462 second amendment: the sounding notes since the last real pause — a rest, or a
        // note written a minim or longer (seven eighths of one, so a dotted crotchet is none).
        int NotesSinceARealPause()
        {
            int notes = 0;
            for (int j = allEntries.Count - 1; j >= 0; j--)
            {
                var e = allEntries[j];
                if (e.IsRest || e.ChrononDuration >= writtenMinim - writtenMinim / 8)
                    break;
                notes++;
            }
            return notes;
        }

        // D462 third amendment (4): the breathing places inside the word whose entries begin at
        // 'start' (see the call). A syllable ends on the note before one marked as beginning a
        // syllable; a word with no such mark (made without its syllables) is left as it is.
        void BreatheInsideTheWord(int start, int w)
        {
            static bool BeginsSyllable(TimedPitchEntry e)
                => !e.IsRest && NoteRoles.ChantNoteRole.Read(e.Role) is { IsRepercussionRepetition: false } role
                   && (role.NoteFlags & Zylafaun.DataAnalytics.Tonal.ChantNoteFlags.StartOfSyllable) != 0;
            int run = 0;
            for (int j = start - 1; j >= 0; j--)
            {
                var before = allEntries[j];
                if (before.IsRest || before.ChrononDuration >= writtenMinim - writtenMinim / 8) break;
                run++;
            }
            int afterTheWord = NotesToThePhrasesEnd(w);
            for (int i = start; i < allEntries.Count - 1; i++)
            {
                var e = allEntries[i];
                if (e.IsRest || e.ChrononDuration >= writtenMinim - writtenMinim / 8) { run = 0; continue; }
                run++;
                if (run < pseudoMetric.BreathingPlaceAfterNotes || !BeginsSyllable(allEntries[i + 1])
                    || allEntries.Count - 1 - i + afterTheWord < pseudoMetric.BreathingPlaceNotesToPhraseEnd)
                    continue;
                ulong added = writtenMinim - e.ChrononDuration;
                allEntries[i] = e with { ChrononDuration = writtenMinim };
                for (int j = i + 1; j < allEntries.Count; j++)
                    allEntries[j] = allEntries[j] with { ChrononStart = allEntries[j].ChrononStart + added };
                runningOffset += added;
                run = 0;
                BreathPlacement.BreathingPlacesInsideWords++;
            }
        }

        // The notes still to come in the word's phrase after it.
        int NotesToThePhrasesEnd(int w)
        {
            int notes = 0;
            for (int k = w + 1; k < unit.Words.Count; k++)
            {
                if (!unit.Words[k].IsRest)
                    notes += unit.Words[k].Schematic.Degrees.Length;
                if (phraseLastWordIndices?.Contains(k) == true || k == lastSoundingWordIndex)
                    break;
            }
            return notes;
        }

        // One word's processor and schematic, exactly as the loop below emits it — shared
        // with the cadence-approach plan so the plan reads the lengths the word will have.
        SchematicProcessor MakeProcessor(int w)
        {
            ulong budget = wordBudgets != null ? wordBudgets[w] : 0;
            return new SchematicProcessor
            {
                Name = unit.Words[w].Name,
                Offset = 0,
                Length = budget,
                TargetChannel = 0,
                RhythmApproach = approach,
                ResourceNameId = resourceNameId,
                BudgetIncludesBridgeNotes = budget > 0,
                PhraseProgressStart = phraseProgStart[w],
                PhraseProgressEnd = phraseProgEnd[w],
                EndsTheChant = w == lastSoundingWordIndex,
                // D443: under Solesmes the Arsis / Thesis drawer's amounts set the
                // shaping by melodic direction.
                SolesmesBreath = approach == RhythmApproach.Solesmes
                    ? PhraseCadenceApproach.BreathOfWord(unit, w) : null
            };
        }
        ChantSchematic SchematicFor(int w) => ChantMelodyGenerator.ApplyPhraseBoundaryCadence(
            unit.Words[w].Schematic,
            phraseLastWordIndices?.Contains(w) == true,
            w == lastSoundingWordIndex);

        // D434 first amendment: the cadence approach across the phrase's words, and the
        // thesis broadening, worked out from each word's own lengths before emission.
        // D443 tenth amendment: under Pseudo-metric the arsis and the thesis go to the tempo
        // (each shaped note's speed), and the words keep the lengths the rhythm drew.
        var tempoFactors = ChantTempoCurve.ShapesByTempo(approach, PseudoMetricRhythmAllocator.Parameters)
            ? new Dictionary<NoteTempoKey, double>() : null;
        var plannedDurations = PhraseCadenceApproach.Plan(unit, w =>
        {
            if (unit.Words[w].IsRest) return null;
            var probe = MakeProcessor(w);
            probe.Process(SchematicFor(w));
            return probe.Output;
        }, CadenceApproachSlowing.GridFor(approach, PseudoMetricRhythmAllocator.Parameters), tempoFactors);

        for (int wi = 0; wi < unit.Words.Count; wi++)
        {
            if (phraseStartWordIndices != null && phraseStartWordIndices.Contains(wi))
            {
                currentPhraseEntryStartIndex = allEntries.Count;
                chrononsSinceLastBreath = 0; // reset at phrase boundary
            }

            var word = unit.Words[wi];

            // Hole (rest) word: emit an explicit, contiguous rest entry spanning its
            // duration so the deleted slot occupies the timeline. The metric emit path
            // (EmitFlatEvents) asserts entries leave no gaps, so the hole must be a
            // real IsRest entry — not a jump in the cursor. It is flagged IsHole so the
            // emitter publishes its span and the load gap-fill renders it as a ZyArtifact
            // (an undefined region) rather than a plain rest. (At the generator level a
            // rest "word" only ever stands for a hole — see WordSchematic.Rest.)
            if (word.IsRest)
            {
                ulong span = word.RestChronons > 0
                    ? word.RestChronons
                    : ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                allEntries.Add(new TimedPitchEntry(
                    TimedPitchEntry.RestPitch, runningOffset, span, 0.0, 0)
                {
                    IsHole = true
                });
                runningOffset += span;
                continue;
            }

            // Use proportional budget when available; otherwise fall
            // back to 0 which lets SchematicProcessor adopt from
            // EstimatedChronons.
            var processor = MakeProcessor(wi);
            processor.DurationOverride = plannedDurations[wi];
            processor.Process(SchematicFor(wi));

            if (processor.Output is { } output && !output.Entries.IsDefaultOrEmpty)
            {
                int wordEntryStart = allEntries.Count;
                wordSpans.Add((wi, wordEntryStart, output.Entries.Length, output.NoteFlags));

                // Rebase entries to absolute timeline position.
                foreach (var entry in output.Entries)
                {
                    allEntries.Add(entry with
                    {
                        ChrononStart = entry.ChrononStart + runningOffset
                    });
                }
                runningOffset += output.TotalChronons;

                // ── D462 third amendment (4): a breathing place inside a long word ──
                // With the "Breathing places" switch on, in a word whose notes are marked with
                // their syllables: where a run of BreathingPlaceAfterNotes notes or more without
                // a real pause reaches the last note of a syllable inside the word, that note is
                // held a written minim (time is added; no rest inside a word). Not within
                // BreathingPlaceNotesToPhraseEnd notes of the phrase's end.
                if (breathingPlaces)
                    BreatheInsideTheWord(wordEntryStart, wi);

                // Provenance for any breath/cadence rest inserted after THIS word:
                // the breath belongs to the phrase that just cadenced, so it is part
                // of this word's node (Gregorian). Derived from the word's last
                // emitted note so the SourceWordId matches the surface notes exactly;
                // ForTrailingRest stamps EntryIndex -1 ("a rest, not a degree"). The
                // merge/load gap-fill uses the same rule, so this stamp is reproduced
                // faithfully even after a save round-trip (ISS-076).
                ProgenitorLink? wordRestLink = allEntries.Count > wordEntryStart
                    ? ProgenitorLink.ForTrailingRest(allEntries[allEntries.Count - 1].ProgenitorLink)
                    : null;

                // ── D443 nineteenth amendment: the cadence's last note stands out ──
                // Where the tempo slows the cadences (Pseudo-metric proper), the last note of a
                // medial cadence word, of a closing word, and the chant's last note must be at
                // least ratio x M + z x S written, M and S the weighted mean and spread of the
                // notes before it back to the previous rest (CadenceFinalLength). Lengthened to
                // the next written value; the notes before it are not touched.
                if (tempoSlowsCadences)
                    LengthenCadenceFinal(word.Segment, wi == lastSoundingWordIndex);

                // ── Phrase-level mora vocis ──
                // The per-word rhythm allocator only sees flags within one word.
                // But the last note before a phrase rest must still satisfy
                // mora vocis (≥ 2× its preceding note) regardless of segment kind.
                // D443 seventeenth amendment: not where the tempo curve slows the cadence.
                if (!tempoSlowsCadences
                    && phraseLastWordIndices != null
                    && phraseLastWordIndices.Contains(wi)
                    && allEntries.Count >= 2)
                {
                    int lastIdx = allEntries.Count - 1;
                    if (lastIdx - 1 < currentPhraseEntryStartIndex)
                        goto SkipPhraseMoraVocis;

                    var lastE = allEntries[lastIdx];
                    var prevE = allEntries[lastIdx - 1];

                    if (prevE.ChrononDuration > 0)
                    {
                        // Use the mora vocis ratio from the active rhythm allocator.
                        double moraRatio = approach switch
                        {
                            RhythmApproach.Solesmes => SolesmesRhythmAllocator.Parameters.MoraVocisMinRatio,
                            RhythmApproach.Semiological => SemiologicalRhythmAllocator.Parameters.MoraVocisMinRatio,
                            _ => PseudoMetricRhythmAllocator.Parameters.MoraVocisMinRatio
                        };
                        ulong required = (ulong)Math.Ceiling(
                            prevE.ChrononDuration * moraRatio);

                        if (lastE.ChrononDuration < required)
                        {
                            ulong extension = required - lastE.ChrononDuration;
                            allEntries[lastIdx] = lastE with
                            {
                                ChrononDuration = required
                            };
                            runningOffset += extension;
                        }
                    }
                }

            SkipPhraseMoraVocis:

                // Insert an eighth-note rest after non-terminal phrase boundaries.
                // The rest entry fills the timeline gap so the emitter sees
                // a contiguous stream of notes and rests.
                if (phraseLastWordIndices != null
                    && phraseLastWordIndices.Contains(wi)
                    && wi < unit.Words.Count - 1)
                {
                    // Phrase boundary = a phrase's terminating cadence (within the unit).
                    // D441, D486: in Free Metric it ends on a crotchet line (PlaceRest
                    // may move it back, shortening the note before, so read the offset after).
                    ulong restDur = PlaceRest(finalCadenceRest);
                    allEntries.Add(new TimedPitchEntry(
                        MidiPitch: TimedPitchEntry.RestPitch,
                        ChrononStart: runningOffset,
                        ChrononDuration: restDur,
                        AccentWeight: 0.0,
                        TargetChannel: 0)
                    {
                        ProgenitorLink = wordRestLink
                    });
                    runningOffset += restDur;
                    chrononsSinceLastBreath = 0; // phrase boundary = full breath reset
                }
                // ── Medial cadence rest ──
                // A cadence figure detected at this word join, once the time
                // since the last rest reaches MinCadenceBreakSeconds, takes a
                // medial cadence rest (mediatio). Never after the unit's last
                // word (the finalis sustain ends it) nor after a phrase's last
                // word (the phrase rest breathes). The breath marks are placed
                // after the whole unit (D462, BreathPlacement below).
                else
                {
                    chrononsSinceLastBreath += output.TotalChronons;
                    if (wi < unit.Words.Count - 1
                        && (phraseLastWordIndices == null || !phraseLastWordIndices.Contains(wi))
                        && chrononsSinceLastBreath >= minCadenceBreakChronons
                        && allEntries.Count >= 2
                        && CadenceDetector.Detect(allEntries.ToArray(), allEntries.Count - 1,
                            contract, finalisMidi, cadenceTable).Detected)
                    {
                        // D441, D486: in Free Metric it ends on a crotchet line.
                        ulong cadenceRestDur = PlaceRest(medialCadenceRest);
                        allEntries.Add(new TimedPitchEntry(
                            MidiPitch: TimedPitchEntry.RestPitch,
                            ChrononStart: runningOffset,
                            ChrononDuration: cadenceRestDur,
                            AccentWeight: 0.0,
                            TargetChannel: 0)
                        {
                            ProgenitorLink = wordRestLink
                        });
                        runningOffset += cadenceRestDur;
                        chrononsSinceLastBreath = 0;
                    }
                    // ── D462 second amendment: a breathing place inside a long phrase ──
                    // An ordinary word ending a run of BreathingPlaceAfterNotes notes or more
                    // without a real pause: its last note is held a written minim and a rest of
                    // the Phrase Subordinate length follows (time is added, unlike a breath
                    // mark). Not before a hole, not right before the phrase's last word, and not
                    // where the phrase's own end is near.
                    else if (breathingPlaces
                        && wi < lastSoundingWordIndex
                        && !unit.Words[wi + 1].IsRest
                        && BreathPlacement.IsBreathingPlace(
                            word.Segment == Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Body,
                            phraseLastWordIndices?.Contains(wi + 1) == true || wi + 1 == lastSoundingWordIndex,
                            NotesSinceARealPause(), NotesToThePhrasesEnd(wi), pseudoMetric))
                    {
                        var held = allEntries[^1];
                        if (held.ChrononDuration < writtenMinim)
                        {
                            runningOffset += writtenMinim - held.ChrononDuration;
                            allEntries[^1] = held with { ChrononDuration = writtenMinim };
                        }
                        ulong breathRest = PlaceRest(restLengths.PhraseSubordinate);
                        if (breathRest > 0)
                        {
                            allEntries.Add(new TimedPitchEntry(
                                MidiPitch: TimedPitchEntry.RestPitch,
                                ChrononStart: runningOffset,
                                ChrononDuration: breathRest,
                                AccentWeight: 0.0,
                                TargetChannel: 0)
                            {
                                ProgenitorLink = wordRestLink
                            });
                            runningOffset += breathRest;
                        }
                        chrononsSinceLastBreath = 0;
                        BreathPlacement.BreathingPlacesMade++;
                    }
                }
            }
        }

        // ── Finalis sustain: when the final note (typically a bridge-to-finalis
        // eighth note) is a quarter note or shorter, extend it so it feels like
        // a genuine chant ending rather than an abrupt cut-off.
        // The sustained duration is chosen randomly from standard metric values
        // (half note or dotted half note) so the result stays on the metric
        // grid.  A non-metric extension would shift contentEnd off-grid,
        // causing all subsequent emissions in a multi-unit merge to permanently
        // misalign with bar boundaries.
        // EmitMetricUniformBars will create the additional bar; any trailing
        // space after the last note becomes a ZyArtifact (undefined region).
        // Solesmes always uses proportional scaling,
        // so it never suppresses finalis sustain.

        // D443 seventeenth amendment: where the tempo curve slows the cadence, the chant's last
        // note keeps the length the rhythm drew for it.
        if (allEntries.Count > 0 && !tempoSlowsCadences)
        {
            var lastEntry = allEntries[^1];
            if (lastEntry.ChrononDuration <= ChrononTime.CHRONONS_PER_QUARTER_NOTE)
            {
                // Choose a metric sustain duration: half note or dotted half.
                // Use the threaded RNG so the choice is reproducible
                // from the same seed (no Random.Shared in the pipeline).
                ulong newDuration = rng.Next(2) == 0
                    ? ChrononTime.CHRONONS_PER_HALF_NOTE
                    : ChrononTime.CHRONONS_PER_HALF_NOTE
                      + ChrononTime.CHRONONS_PER_QUARTER_NOTE; // dotted half

                allEntries[^1] = lastEntry with { ChrononDuration = newDuration };
                runningOffset = lastEntry.ChrononStart + newDuration;
            }
        }

        // ── Breath marks (D462) ──
        // Over the laid-out unit: due at the breath time in seconds, after a note
        // long against the two before it, moved onto a cadence within a word or
        // two. Each mark is a sixteenth out of the note it follows; no time moves.
        if (breathTargetSeconds > 0 && allEntries.Count > 0)
        {
            int count = allEntries.Count;
            var wordOf = new int[count];
            Array.Fill(wordOf, -1);
            var cadenceMark = new bool[count];
            foreach (var (w, start, length, flags) in wordSpans)
            {
                bool hasFlags = flags.Length == length;
                for (int k = 0; k < length && start + k < count; k++)
                {
                    wordOf[start + k] = w;
                    cadenceMark[start + k] = hasFlags && CadenceApproachSlowing.IsCadenceMark(flags[k]);
                }
            }
            // D468: the mark's length is the Phrase Subordinate row of Rest Lengths.
            var placed = BreathPlacement.Place(allEntries, wordOf, cadenceMark,
                breathTargetSeconds, breathMaxSeconds, minCadenceBreakSeconds,
                restLengths.PhraseSubordinate);
            allEntries.Clear();
            allEntries.AddRange(placed);
        }

        if (allEntries.Count > 0)
        {
            // Same shaped entry stream, two packagings. Solesmes lands in a
            // free-meter channel (a-metric events float under the visual 4/4
            // guides, never sliced); PseudoMetric is sliced onto the metric grid.
            var emitted = approach is RhythmApproach.Solesmes
                ? SchematicSurfaceEmitter.EmitAmetricUniformBars(
                    allEntries.ToImmutable(),
                    runningOffset,
                    channelIndex: 0,
                    resourceNameId,
                    unit.Mode,
                    finalisMidi,
                    approach)
                : SchematicSurfaceEmitter.EmitMetricUniformBars(
                    allEntries.ToImmutable(),
                    runningOffset,
                    channelIndex: 0,
                    resourceNameId,
                    unit.Mode,
                    finalisMidi,
                    approach);
            // D443 sixteenth amendment: with the page's Arsis / Thesis tempo switch off the
            // speeds are dropped, so the chant gets no tempo curve; its lengths stay as drawn.
            return emitted is not null && tempoFactors is { Count: > 0 }
                && PseudoMetricRhythmAllocator.Parameters.ArsisThesisShapesTempo
                ? emitted with { NoteTempoFactors = tempoFactors.ToImmutableDictionary() }
                : emitted;
        }

        return null;
    }
}
