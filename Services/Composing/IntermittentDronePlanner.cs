using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // The intermittent drone's TIMING realization (user spec, 2026-07-10;
    // replaces the flagged one-note-per-phrase placeholder).
    //
    // The intermittent drone alternates SEGMENTS (drone sounding, released at a
    // structural break of the chosen level) and SOLOS (drone silent, bounded the
    // same way). A bound is reached either by COUNTING that many breaks of the
    // level, or at the level's break NEAREST a percent point — before or after
    // it, whichever is nearer. At each re-entry an optional RE-INTRO is
    // INSERTED: the drone sounds alone that long before the melody resumes, and
    // the piece (every voice) lengthens by it — the same displacement idea as
    // the DroneIntro/head start (user ruling 2026-07-10: the percent form also
    // inserts; it is a floating-point percent of the seam's own rest, so a
    // deeper break yields a longer re-intro, and values over 100 are allowed).
    //
    // Break classification is PROVENANCE-FIRST, never surface guessing:
    // - Between-run gaps (the runs are phrase runs, PhraseSpanExtractor): the
    //   recipe snapshot tells whether the two phrases belong to the same Unit
    //   node — different units ⇒ a CHANT-UNIT break, same unit ⇒ PHRASE-FINAL.
    // - Within-run gaps (rests inside a phrase) are the medial/subordinate
    //   breaths, told apart by NEAREST length: medial against the recipe's
    //   configured medial rest (ISS-073, suite→unit cascade), subordinate
    //   against the structural SIXTEENTH the emission now uses (user ruling
    //   2026-07-10). A gap equidistant from both matches either choice.
    //
    // PITCH is not decided here: the drone still holds the modal final; the
    // user's re-pitch-to-mode-at-occurrence rule awaits his full definition.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One classified rest between notes of the cantus firmus.</summary>
    /// <param name="RestStart">Where the music releases into the rest (original time).</param>
    /// <param name="RestEnd">Where the music resumes (original time).</param>
    /// <param name="Levels">The breathing-hierarchy levels this rest can count
    /// as — one entry normally; two when medial/subordinate are configured to
    /// the same length and cannot be told apart.</param>
    public sealed record StructuralBreak(ulong RestStart, ulong RestEnd, IReadOnlyList<RestLevel> Levels);

    /// <summary>Inserted time: at original melody time <paramref name="At"/>,
    /// <paramref name="Amount"/> chronons of drone-alone re-intro are inserted,
    /// displacing everything at or after that time.</summary>
    public sealed record TimeInsertion(ulong At, ulong Amount);

    /// <summary>A drone sounding span, already in DISPLACED time.</summary>
    public sealed record DroneSpan(ulong Start, ulong End);

    /// <summary>
    /// The resolved intermittent-drone timing: the drone's sounding spans (in
    /// displaced time) plus the displacement map the composer applies to the
    /// chant events and phrase leaves.
    /// </summary>
    public sealed record IntermittentDroneRealization(
        IReadOnlyList<DroneSpan> DroneSpans,
        IReadOnlyList<TimeInsertion> Insertions,
        ulong HeadStart,
        ulong TotalInserted)
    {
        /// <summary>Original chant time → displaced time: the head start plus
        /// every insertion at or before the given time.</summary>
        public ulong Map(ulong originalTime)
        {
            ulong shifted = originalTime + HeadStart;
            foreach (var insertion in Insertions)
            {
                if (insertion.At > originalTime) break; // sorted by At
                shifted += insertion.Amount;
            }
            return shifted;
        }
    }

    /// <summary>Resolves an intermittent drone's segment/solo/re-intro settings
    /// against a cantus firmus and its phrases into concrete sounding spans and
    /// a displacement map. Pure: no UI, no blackboard, no asset mutation.</summary>
    public static class IntermittentDronePlanner
    {
        public static IntermittentDroneRealization Plan(
            MelodyAsset cfAsset,
            IReadOnlyList<PhraseLeaf> runs,
            DronePlan plan)
        {
            if (cfAsset is null) throw new ArgumentNullException(nameof(cfAsset));
            if (plan is null) throw new ArgumentNullException(nameof(plan));

            ulong headStart = plan.HeadStartChronons;
            ulong totalChronons = cfAsset.TotalChronons;

            if (runs.Count == 0)
                return new IntermittentDroneRealization(
                    Array.Empty<DroneSpan>(), Array.Empty<TimeInsertion>(), headStart, 0);

            var breaks = ClassifyBreaks(cfAsset, runs);

            var segmentLevel = ParseLevel(plan.SegmentBreakLevel);
            int segmentCount = Math.Max(1, plan.SegmentBreakCount ?? 1);
            var soloLevel = ParseLevel(plan.SoloBreakLevel);
            int soloCount = Math.Max(1, plan.SoloBreakCount ?? 1);

            // The alternation, walked in ORIGINAL time. A segment records the
            // melody-time it begins at (the resume point) plus its re-intro
            // lead; the lead becomes an insertion at that same point.
            var segments = new List<(ulong Start, ulong End, ulong Lead)>();
            var insertions = new List<TimeInsertion>();

            ulong cursor = runs[0].Span.Start;
            ulong lead = 0;
            while (true)
            {
                var termination = FindBound(
                    breaks, cursor, segmentLevel, segmentCount, plan.SegmentBreakPercent, totalChronons);
                if (termination is null)
                {
                    // No matching break remains: the final segment holds to the
                    // end of the span, trailing rest included (the continuous
                    // drone's convention).
                    segments.Add((cursor, totalChronons, lead));
                    break;
                }
                segments.Add((cursor, termination.RestStart, lead));

                var reentry = FindBound(
                    breaks, termination.RestStart, soloLevel, soloCount, plan.SoloBreakPercent, totalChronons);
                if (reentry is null) break; // the drone never returns

                ulong resume = reentry.RestEnd;
                lead = ReintroAmount(plan, reentry);
                if (lead > 0) insertions.Add(new TimeInsertion(resume, lead));
                cursor = resume;
            }

            // End-with-drone (user, 2026-07-10): unchecked, the piece ends however
            // the alternation lands — with or without a drone. Checked, when the
            // final stretch would be a SOLO (the last segment released before the
            // end and the drone never returned), that last segment is instead
            // EXTENDED to the end of the cantus firmus, uninterrupted. A pattern
            // already ending in a drone (the continuous-convention final segment)
            // is unchanged.
            if (plan.EndWithDrone && segments.Count > 0 && segments[^1].End < totalChronons)
                segments[^1] = (segments[^1].Start, totalChronons, segments[^1].Lead);

            ulong totalInserted = insertions.Aggregate(0UL, (sum, i) => sum + i.Amount);
            var realization = new IntermittentDroneRealization(
                Array.Empty<DroneSpan>(), insertions, headStart, totalInserted);

            // Sounding spans in displaced time. The first segment pulls back to
            // ZERO when there is a head start (the drone enters alone — the
            // 2026-07-10 fix); a re-entry segment pulls back by its own lead
            // (the drone-alone re-intro before the melody resumes).
            var droneSpans = new List<DroneSpan>();
            for (int i = 0; i < segments.Count; i++)
            {
                var (start, end, segLead) = segments[i];
                ulong soundStart = i == 0
                    ? (headStart > 0 ? 0 : realization.Map(start))
                    : realization.Map(start) - segLead;
                ulong soundEnd = realization.Map(end);
                if (soundEnd > soundStart)
                    droneSpans.Add(new DroneSpan(soundStart, soundEnd));
            }

            return realization with { DroneSpans = droneSpans };
        }

        // ───────────────────── Break classification ─────────────────────

        private static IReadOnlyList<StructuralBreak> ClassifyBreaks(
            MelodyAsset cfAsset, IReadOnlyList<PhraseLeaf> runs)
        {
            var breaks = new List<StructuralBreak>();

            // A melody without a recipe (read from the score, or written out for the counterpoint
            // with its phrases beside it) tells of no chant units: every rest between two of its
            // phrases is a phrase's end, and the rests inside a phrase are told apart by the
            // lengths the chant generator starts with.
            var suite = cfAsset.Recipe?.Suite;
            var (nodeToUnit, unitRestOverrides) = suite is null
                ? (new Dictionary<Guid, Guid>(), new Dictionary<Guid, RestLengthOverrides?>())
                : BuildUnitMaps(suite);
            var suiteRestLengths = (suite?.RestLengths ?? RestLengthControls.Default).Clamped();

            Guid UnitOf(PhraseLeaf run) =>
                nodeToUnit.TryGetValue(run.PhraseNodeId, out var unit) ? unit : Guid.Empty;

            RestLengthControls ResolvedFor(Guid unit) =>
                suiteRestLengths.Resolve(
                    unitRestOverrides.TryGetValue(unit, out var o) ? o : null).Clamped();

            // Between-run gaps: chant-unit vs phrase-final by PROVENANCE.
            for (int i = 1; i < runs.Count; i++)
            {
                ulong prevEnd = runs[i - 1].Span.End;
                ulong nextStart = runs[i].Span.Start;
                if (nextStart <= prevEnd) continue;
                var level = UnitOf(runs[i - 1]) != UnitOf(runs[i])
                    ? RestLevel.ChantUnit
                    : RestLevel.PhraseFinalCadence;
                breaks.Add(new StructuralBreak(prevEnd, nextStart, new[] { level }));
            }

            // Within-run gaps: the medial/subordinate breaths, classified by
            // nearest configured rest length (ties match both).
            var notes = cfAsset.Bars
                .OfType<ChannelBar_Voice>()
                .SelectMany(b => b.Notes)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();
            foreach (var run in runs)
            {
                var resolved = ResolvedFor(UnitOf(run));
                ulong medialLength = resolved.PhraseMedialCadence;
                // A subordinate pause is a breath mark taken out of the note before it,
                // its length the Phrase Subordinate row (D468; a sixteenth at start).
                ulong subordinateLength = Math.Max(resolved.PhraseSubordinate, ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE);

                ulong prevNoteEnd = 0;
                bool havePrev = false;
                foreach (var note in notes)
                {
                    ulong start = note.AbsoluteStartTime;
                    if (start < run.Span.Start || start >= run.Span.End) continue;
                    ulong end = start + (note.MetricChronons ?? 0UL);

                    if (havePrev && start > prevNoteEnd)
                    {
                        ulong gap = start - prevNoteEnd;
                        ulong distMedial = Distance(gap, medialLength);
                        ulong distSubordinate = Distance(gap, subordinateLength);
                        var levels =
                            distMedial < distSubordinate ? new[] { RestLevel.PhraseMedialCadence }
                            : distSubordinate < distMedial ? new[] { RestLevel.PhraseSubordinate }
                            : new[] { RestLevel.PhraseMedialCadence, RestLevel.PhraseSubordinate };
                        breaks.Add(new StructuralBreak(prevNoteEnd, start, levels));
                    }
                    if (end > prevNoteEnd) prevNoteEnd = end;
                    havePrev = true;
                }
            }

            return breaks.OrderBy(b => b.RestStart).ToList();

            static ulong Distance(ulong a, ulong b) => a > b ? a - b : b - a;
        }

        /// <summary>Maps every Phrase node id (and bare-word id — a bare word
        /// forms its own leaf) to its nearest Unit ancestor's id, and each unit
        /// to its rest-length override bag. Nodes outside any Unit map to
        /// <see cref="Guid.Empty"/>.</summary>
        private static (Dictionary<Guid, Guid> NodeToUnit, Dictionary<Guid, RestLengthOverrides?> UnitOverrides)
            BuildUnitMaps(ChantTimelineNodeSnapshot suite)
        {
            var nodeToUnit = new Dictionary<Guid, Guid>();
            var unitOverrides = new Dictionary<Guid, RestLengthOverrides?>();
            Walk(suite, Guid.Empty);
            return (nodeToUnit, unitOverrides);

            void Walk(ChantTimelineNodeSnapshot node, Guid enclosingUnit)
            {
                if (string.Equals(node.Kind, "Unit", StringComparison.OrdinalIgnoreCase)
                    && node.NodeId is Guid unitId)
                {
                    enclosingUnit = unitId;
                    unitOverrides[unitId] = node.RestLengthOverrides;
                }
                else if ((string.Equals(node.Kind, "Phrase", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(node.Kind, "Word", StringComparison.OrdinalIgnoreCase))
                         && node.NodeId is Guid nodeId)
                {
                    nodeToUnit[nodeId] = enclosingUnit;
                }
                foreach (var child in node.Children)
                    Walk(child, enclosingUnit);
            }
        }

        // ───────────────────── Bounds ─────────────────────

        /// <summary>
        /// The break that ends a segment or solo starting at <paramref name="after"/>:
        /// count mode = the Nth matching break strictly after that point (null when
        /// fewer remain — the stretch runs out); percent mode = the matching break
        /// nearest the point <c>after + percent% of the whole span</c>, before or
        /// after it, whichever is nearer.
        /// </summary>
        private static StructuralBreak? FindBound(
            IReadOnlyList<StructuralBreak> breaks,
            ulong after,
            RestLevel level,
            int count,
            int? percent,
            ulong totalChronons)
        {
            var candidates = breaks
                .Where(b => b.RestStart > after && b.Levels.Contains(level))
                .ToList();
            if (candidates.Count == 0) return null;

            if (percent is int p)
            {
                double target = after + (double)totalChronons * Math.Clamp(p, 1, 100) / 100.0;
                return candidates
                    .OrderBy(b => Math.Abs((double)b.RestStart - target))
                    .First();
            }

            return count <= candidates.Count ? candidates[count - 1] : null;
        }

        /// <summary>The inserted drone-alone lead at one re-entry seam: the fixed
        /// length, or the floating-point percent of the seam's own rest.</summary>
        private static ulong ReintroAmount(DronePlan plan, StructuralBreak seam)
        {
            if (plan.ReintroChronons is ulong fixedLength) return fixedLength;
            if (plan.ReintroPercent is double percent && percent > 0)
                return (ulong)Math.Round(percent / 100.0 * (seam.RestEnd - seam.RestStart));
            return 0;
        }

        private static RestLevel ParseLevel(string? key) => key switch
        {
            TextureUnitEntry.BreakLevelChantUnit => RestLevel.ChantUnit,
            TextureUnitEntry.BreakLevelPhraseMedial => RestLevel.PhraseMedialCadence,
            TextureUnitEntry.BreakLevelPhraseSubordinate => RestLevel.PhraseSubordinate,
            _ => RestLevel.PhraseFinalCadence, // null, "phrase-final", or a newer build's key
        };
    }
}
