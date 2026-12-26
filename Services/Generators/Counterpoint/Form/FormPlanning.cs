using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Form
{
    // ─────────────────────────────────────────────────────────────────────────
    // The free-fabric mode's FormPlan (rulings C34/C37; the destination is
    // `Design, etc/FREE_FABRIC_MODE_PLAN.md`). In this mode the PLANNER owns
    // the clock: the piece is a list of planned points of imitation, and the
    // given voice the engine writes against is a SILENT SCAFFOLD emitted from
    // the plan (FixedVoiceSpec.Sounding = false — the C21 machinery), not a
    // chant.
    //
    // Phase 1 (the parity harness) carries only the fields a single point
    // mirroring a chant phrase needs: length, soggetto, final. Phase 2 adds the
    // planner-drawn fields (entry schedules, cadence grades, planned gaps and
    // seams between points) — extend the records then, in step with ruling
    // C37.2 (the commissioned span of score is the primary length authority;
    // a FormPlan is normally FITTED to a given span, and this layer must
    // never become a length chooser of its own).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One planned point of imitation. <paramref name="LengthChronons"/> is the
    /// point's SOUNDING span — its material, from the soggetto's first tone to
    /// the end of its close. The inter-point breath the emitter adds after it
    /// (C46) is not counted here, so this value keeps the meaning the corpus
    /// inter-cadence table measures. <paramref name="Soggetto"/> is the point's
    /// soggetto, drawn from the C32 figure vocabulary — the chant remains the
    /// SOURCE of soggetti (C23) without supplying the clock; its contour is
    /// realized from <paramref name="SoggettoStartTone"/> by walking the mode's
    /// degrees. <paramref name="CadenceTone"/> is the point's planned final —
    /// the scaffold's last given tone, which the cadence machinery reads as the
    /// phrase-final tone.
    /// </summary>
    /// <param name="ElidesIntoNext">Ruling C72 (2026-08-28): true when the
    /// boundary AFTER this point ELIDES — the emitter leaves no breath there
    /// (the next point's material begins the instant this close ends) and the
    /// imitation planner lets the next point's first voice enter DURING this
    /// point's closing semibreve, as the practice does. Drawn per boundary at
    /// the corpus rate; false keeps the C46 breath. The last point's value is
    /// meaningless (nothing follows it). Ruling C87 (2026-09-04): a drawn
    /// elision is revoked by the planner when the two closes it joins lie a
    /// step or less apart (see FormPlannerOptions.ElisionCloseClearanceSemitones)
    /// — the value here is the post-revocation truth.</param>
    /// <summary>Ruling C89 (2026-09-05): one PLANNED RUN CHAIN — quick motion
    /// handed voice to voice (the C84.2 technique; the chain-lengths battery:
    /// no single-voice corpus run exceeds 14 quick notes, every longer stretch
    /// is handed). The plan states WHERE and HOW LONG; the voices are assigned
    /// where the plan and the texture first meet (the C86 pattern), and each
    /// segment reaches the engine as a SOFT intent the chooser scalings
    /// realize — never a hard constraint.
    /// <para><paramref name="StartFillerOrdinal"/> is the 0-based ordinal of
    /// the point's interior filler semibreve where the chain's first segment
    /// sits — a free seeded draw over the interior (the C88 freedom-of-
    /// occasion reading: deliberately no placement law). Consecutive segments
    /// occupy consecutive filler semibreves.
    /// <paramref name="Segments"/> is the chain's length in segments, drawn
    /// from the measured decay.</para></summary>
    public sealed record PlannedRunChain(int StartFillerOrdinal, int Segments);

    /// <summary>Ruling C109 (2026-11-03): one stretch of a point of imitation
    /// ending in a cadence. <paramref name="Semibreves"/> is its length;
    /// <paramref name="CloseTone"/> the tone its close stands on (the last
    /// span's is the point's own <see cref="FormPointPlan.CadenceTone"/>).</summary>
    public sealed record FormCadenceSpan(int Semibreves, int CloseTone);

    /// <param name="PlannedRunChains">Ruling C89: the point's planned run
    /// chains, beside the close where he ruled they live. Null or empty =
    /// none planned — every pre-C89 consumer is byte-identical.</param>
    /// <param name="VoicesStating">Ruling C109: how many voices state the
    /// point's soggetto, drawn with its length; 0 = not drawn (the imitation
    /// planner draws its own, C108).</param>
    /// <param name="Spans">Ruling C109: the point's stretches in time order,
    /// each ending in a cadence, their lengths summing to the point's; the
    /// point's entries run on past the cadences inside it. Null = one stretch,
    /// the whole point, closing on <see cref="CadenceTone"/>.</param>
    /// <param name="Design">Ruling C109: the soggetto's imitative design the
    /// point's length was drawn to hold; null = the imitation planner draws
    /// it.</param>
    /// <param name="EntryGaps">Ruling C110: the gap before each follower
    /// (index 0 = before the second entry), drawn from the corpus by voices
    /// stating and the entry's place; null = every follower at the design's
    /// one lag.</param>
    public sealed record FormPointPlan(
        long LengthChronons,
        MelodicFigure Soggetto,
        int SoggettoStartTone,
        int CadenceTone,
        bool ElidesIntoNext = false,
        IReadOnlyList<PlannedRunChain>? PlannedRunChains = null,
        int VoicesStating = 0,
        IReadOnlyList<FormCadenceSpan>? Spans = null,
        Imitation.SoggettoImitationDesign? Design = null,
        IReadOnlyList<int>? EntryGaps = null);

    /// <summary>
    /// The planned form: points of imitation in time order. The points' MATERIAL
    /// is separated by the inter-point breath the scaffold emitter inserts
    /// (C46); the plan itself carries only the sounding spans.
    /// </summary>
    public sealed record FormPlan(IReadOnlyList<FormPointPlan> Points)
    {
        /// <summary>The sounding material's total, breaths EXCLUDED. The piece's
        /// extent is the emitted scaffold's last phrase end, which is this plus
        /// one breath per boundary — read it from the emitter's spans, never
        /// from here.</summary>
        public long TotalChronons => Points.Sum(p => p.LengthChronons);
    }

    /// <summary>
    /// Phase 1 (plan §6): builds a FormPlan whose SINGLE point mirrors one
    /// chant phrase — same length, same soggetto (through the C32 vocabulary),
    /// same final tone — so the free-fabric machinery can be run against the
    /// chant-clocked mode on the same material.
    /// </summary>
    public static class ChantPhraseMirror
    {
        /// <summary>
        /// Null when the phrase cannot be mirrored: no soggetto in the
        /// vocabulary for it (the phrase is under the vocabulary's note
        /// minimum), or no events inside its span.
        /// </summary>
        public static FormPlan? MirrorPhrase(
            IReadOnlyList<VoiceEvent> cfEvents,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            int phraseIndex,
            FigureVocabulary vocabulary)
        {
            var (start, end) = phrases[phraseIndex];
            var inPhrase = cfEvents
                .Where(e => e.StartChronons >= (long)start && e.StartChronons < (long)end)
                .OrderBy(e => e.StartChronons)
                .ToList();
            if (inPhrase.Count == 0) return null;

            var soggetto = vocabulary.Figures.FirstOrDefault(
                f => f.Kind == FigureKind.Soggetto && f.Phrase == phraseIndex);
            if (soggetto is null) return null;
            if (soggetto.FirstGivenIndex < 0 || soggetto.FirstGivenIndex >= cfEvents.Count)
                return null;

            return new FormPlan(new[]
            {
                new FormPointPlan(
                    LengthChronons: (long)(end - start),
                    Soggetto: soggetto,
                    SoggettoStartTone: cfEvents[soggetto.FirstGivenIndex].Pitch,
                    CadenceTone: inPhrase[^1].Pitch),
            });
        }
    }

    /// <summary>
    /// Emits the silent scaffold from a FormPlan: the rhythm-bearing given
    /// voice the joint voice search writes against, and the phrase spans (one
    /// per point). The caller wraps the events in a
    /// <c>FixedVoiceSpec(..., Sounding: false)</c>.
    /// </summary>
    public static class FormPlanScaffoldEmitter
    {
        /// <summary>
        /// Per point, in order: the soggetto's tones at their canonical
        /// durations (realized from the start tone over the mode's degrees),
        /// then filler up to the close on the semibreve lattice, then one
        /// semibreve on the point's cadence tone ending the point's MATERIAL
        /// exactly. The point must be at least one semibreve longer than its
        /// soggetto.
        /// <para>Every point but the last is followed by the INTER-POINT
        /// BREATH (ruling C46, 2026-08-13): exactly one semibreve of silence
        /// in the given voice, the same value the chant normalizer inserts
        /// between chant phrases (C15/C18.3). Without it the scaffold tiled
        /// the timeline with no silence anywhere, and the two mechanisms that
        /// carry sound across a point boundary — the C34 seam bridge and the
        /// Form B imitation pre-statement — are both reachable ONLY through a
        /// gap in the given voice, so both were structurally unreachable in
        /// this mode.</para>
        /// <para>The breath lies INSIDE the point's phrase span, at its end
        /// (spans still tile: SeamPlanning's lattice rule, "breaths absorb
        /// into leaf edges"). The point's own LengthChronons is untouched by
        /// it — the breath adds to the piece's extent rather than eating the
        /// drawn material, exactly as the chant's phrase breath does.</para>
        /// <para>Ruling C72 (2026-08-28) amends C46: a boundary whose point
        /// carries <see cref="FormPointPlan.ElidesIntoNext"/> takes NO breath
        /// — the phrases abut, and the sound is carried across the seam by
        /// the next point's ELIDING entry instead of by a bridge through a
        /// gap. The breath survives as the drawn exception. Elision is
        /// honored only when the point's close is exactly one semibreve; a
        /// close holding a lattice fraction keeps its breath.</para>
        /// <para>The filler tone is the mode's finalis — a RULED INTERIM
        /// (C39.2, 2026-08-10): it stands until the line-shape machinery
        /// replaces the filler with a planned internal line. The scaffold is
        /// heard by nothing and its interior tones reach no judgment today.</para>
        /// </summary>
        public static (IReadOnlyList<VoiceEvent> Events, IReadOnlyList<(ulong Start, ulong End)> Phrases)
            Emit(FormPlan plan, ModeContext mode)
        {
            if (plan.Points.Count == 0)
                throw new ArgumentException("A FormPlan must hold at least one point.", nameof(plan));
            if (mode.PitchClasses.IsDefaultOrEmpty)
                throw new ArgumentException(
                    "An unconstrained mode (no pitch classes) cannot realize a degree contour.",
                    nameof(mode));

            long w = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
            // Ruling C46: the inter-point breath is exactly one semibreve —
            // the value C15/C18.3 fixed for the chant's inter-phrase breath,
            // and the value the Form B pre-imitation detection was built on.
            long breath = w;
            var events = new List<VoiceEvent>();
            var phrases = new List<(ulong Start, ulong End)>();
            long cursor = 0;

            for (int p = 0; p < plan.Points.Count; p++)
            {
                var point = plan.Points[p];
                long pointStart = cursor;
                long pointEnd = checked(pointStart + point.LengthChronons);

                // 1. The soggetto.
                long t = pointStart;
                int pitch = point.SoggettoStartTone;
                var tones = new List<int>(point.Soggetto.ToneCount) { pitch };
                foreach (int step in point.Soggetto.DegreeContour)
                    tones.Add(pitch = StepDegrees(pitch, step, mode));
                for (int i = 0; i < tones.Count; i++)
                {
                    long duration = point.Soggetto.CanonicalDurations[i];
                    events.Add(new VoiceEvent(t, duration, tones[i]));
                    t += duration;
                }

                // Ruling C109: a point of several stretches emits each as its
                // own phrase, the stretches abutting — the point's entries run
                // on past the cadences between them. The first stretch's close
                // carries the lattice fraction the soggetto leaves, so every
                // later cadence arrives on the semibreve lattice and the
                // point's last close is exactly one semibreve (elision needs
                // that).
                if (point.Spans is { Count: > 1 } spans)
                {
                    long spanStart = pointStart;
                    for (int k = 0; k < spans.Count; k++)
                    {
                        long stretchEnd = checked(spanStart + spans[k].Semibreves * w);
                        long closeLen = w;
                        if (k == 0)
                        {
                            long left = stretchEnd - t;
                            if (left < w)
                                throw new ArgumentException(
                                    $"Point {p + 1}'s first stretch of {spans[k].Semibreves} semibreves "
                                    + "leaves no semibreve after its soggetto for the close.",
                                    nameof(plan));
                            closeLen = w + left % w;
                        }
                        while (stretchEnd - t > closeLen)
                        {
                            events.Add(new VoiceEvent(t, w, mode.Finalis));
                            t += w;
                        }
                        events.Add(new VoiceEvent(t, stretchEnd - t,
                            k == spans.Count - 1 ? point.CadenceTone : spans[k].CloseTone));
                        t = stretchEnd;
                        if (k < spans.Count - 1)
                        {
                            phrases.Add(((ulong)spanStart, (ulong)stretchEnd));
                            spanStart = stretchEnd;
                        }
                    }
                    if (t != pointEnd)
                        throw new ArgumentException(
                            $"Point {p + 1}'s stretches sum to {(t - pointStart) / w} semibreves, "
                            + $"not its {point.LengthChronons / w}.", nameof(plan));
                    bool elideSpans = point.ElidesIntoNext;
                    long lastSpanEnd = p == plan.Points.Count - 1 || elideSpans
                        ? pointEnd
                        : checked(pointEnd + breath);
                    phrases.Add(((ulong)spanStart, (ulong)lastSpanEnd));
                    cursor = lastSpanEnd;
                    continue;
                }

                long remaining = pointEnd - t;
                if (remaining < w)
                    throw new ArgumentException(
                        $"Point of {point.LengthChronons} chronons leaves {remaining} after its "
                        + "soggetto — at least one semibreve is needed for the close.",
                        nameof(plan));

                // 2. The filler: whole semibreves ONLY (ruling C45, 2026-08-12).
                //    The fraction the soggetto leaves off the semibreve lattice
                //    goes to the CLOSE, never to a short filler slot — the old
                //    ragged remainder was a crotchet-or-odder silent given note
                //    that the florid voices subdivided into semiquavers (his
                //    seed-1004 report: "measure 2 ... contains 16th notes").
                long closeLength = w + remaining % w;
                while (pointEnd - t > closeLength)
                {
                    events.Add(new VoiceEvent(t, w, mode.Finalis));
                    t += w;
                }

                // 3. The close: one held tone, at least a semibreve, carrying
                //    the lattice fraction. The free voices realize it with the
                //    C48 arrival devices (single note / still-resolving
                //    division / late re-entry); the run shapes stay excluded
                //    at a close, so it is never subdivided into runs (C45).
                events.Add(new VoiceEvent(t, pointEnd - t, point.CadenceTone));

                // 4. The boundary (ruling C72): an ELIDED boundary carries no
                //    breath — the next point's material begins the instant
                //    this close ends, and the imitation planner reads the
                //    zero gap as its license to elide. Elision requires the
                //    close to be exactly one semibreve (the planner anchors
                //    the eliding entry at its second minim); a close carrying
                //    a lattice fraction keeps the C46 breath instead. A
                //    non-elided boundary carries the breath as before, at the
                //    END of this point's own span so the spans still tile.
                //    The last point takes neither — nothing follows it.
                bool elide = point.ElidesIntoNext
                    && pointEnd - t == w; // t stands at the close's start here
                long spanEnd = p == plan.Points.Count - 1 || elide
                    ? pointEnd
                    : checked(pointEnd + breath);
                phrases.Add(((ulong)pointStart, (ulong)spanEnd));
                cursor = spanEnd;
            }

            return (events, phrases);
        }

        /// <summary>Ruling C109: the point each phrase <see cref="Emit"/>
        /// writes belongs to — one phrase per stretch of each point, in
        /// order.</summary>
        public static int[] PointOfPhrase(FormPlan plan)
        {
            var result = new List<int>();
            for (int p = 0; p < plan.Points.Count; p++)
            {
                int spans = plan.Points[p].Spans is { Count: > 1 } s ? s.Count : 1;
                for (int k = 0; k < spans; k++) result.Add(p);
            }
            return result.ToArray();
        }

        /// <summary>Walks <paramref name="steps"/> signed scale degrees from
        /// <paramref name="pitch"/> over the mode's pitch classes. Shared with
        /// the FormPlanner (cadence-degree realization).</summary>
        internal static int StepDegrees(int pitch, int steps, ModeContext mode)
        {
            int direction = Math.Sign(steps);
            for (int k = 0; k < Math.Abs(steps); k++)
            {
                do { pitch += direction; }
                while (!mode.IsInMode(pitch));
            }
            return pitch;
        }
    }
}
