using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// One stretch of the score the sketch writes to (D494 step 3; since D544 a run of sketch
    /// leaves standing under the same settings): the bars of those leaves, with the time
    /// signature, key and initial tempo in force there and the member nearest them that sets
    /// one (<see cref="Member"/>; null when only the composition does). A setting is null when
    /// nothing in the sketch sets one (the score then keeps its own). <see cref="First"/> and
    /// <see cref="Last"/> are bars of the score, both included.
    /// </summary>
    public sealed record SketchScoreStretch(
        FormTimelineMember? Member,
        string Name,
        int First,
        int Last,
        SketchTimeSignature? Time,
        SketchKeySignature? Key,
        SketchTempo? Tempo)
    {
        public int Count => Last - First + 1;
    }

    /// <summary>What <see cref="SketchScoreWriter.Plan"/> found: the stretches in score order,
    /// and in words what could not be placed (a leaf holding no bar, which D544 does not allow
    /// to stand; said rather than skipped silently).</summary>
    public sealed record SketchScorePlan(IReadOnlyList<SketchScoreStretch> Stretches, IReadOnlyList<string> NotReached)
    {
        public bool IsEmpty => Stretches.Count == 0;
    }

    /// <summary>What <see cref="SketchScoreWriter.Write"/> did.</summary>
    public sealed record SketchScoreWriteResult(
        bool Changed,
        bool Cancelled,
        string Summary);

    /// <summary>
    /// Asks how a time signature is to be written over bars of the score that hold music —
    /// Erase, Push or Re-bar (D494) — and returns the change, or null when he cancelled.
    /// <c>first</c> and <c>last</c> are the score's bars.
    /// </summary>
    public delegate MeterRewriteRequest? SketchMeterAsk(SketchScoreStretch stretch, int first, int last, ZyMeter meter);

    /// <summary>
    /// D494 step 3 (his words 2026-11-11: the sketch's settings reach the score "by a command you
    /// choose"): WRITE TO THE SCORE. The sketch holds no lengths in bars (D74 second amendment);
    /// since D544 (2026-11-23) every sketch leaf holds bars of its own in the score
    /// (<see cref="SketchLeafBars"/>), so each member's own settings are written at its first bar.
    /// Since D544 second amendment (2026-11-24) the write adds no bar and takes none away: the
    /// score's bars are the leaves' bars.
    /// <list type="number">
    /// <item>THE TIME SIGNATURE in force at each leaf, over its bars: bars holding only unwritten
    /// time simply take it; bars holding music ask Erase, Push or Re-bar, as every
    /// time-signature change over music does (D494).</item>
    /// <item>THE KEY in force at each run of leaves, on every pitched staff at the run's first
    /// bar, where that key is not already in force.</item>
    /// <item>THE TEMPO in force at each run of leaves, held on the tempo curve over its bars; a
    /// run with points drawn inside keeps them.</item>
    /// </list>
    /// Leaves standing under the same settings, set by the same members, are written as one
    /// stretch. Only settings the sketch sets are written: following only the starting values
    /// (4/4, C major, the composition's tempo) leaves the score's own. Cancelling any window takes
    /// the whole write back. One undo step in the piano roll takes the score back. Runs with no
    /// window (D78): the question is asked through <see cref="SketchMeterAsk"/>.
    /// </summary>
    public static class SketchScoreWriter
    {
        // ------------------------------------------------------------ the plan

        /// <summary>
        /// The stretches the sketch writes (D544): the leaves' bars as they stand in
        /// <paramref name="composition"/>, the last leaf's running on to the score's last bar
        /// (D544 second amendment: Create Score adds no bar); leaves next to each other standing
        /// under the same settings, set by the same members, make one stretch. Empty when the
        /// score has no bar. <paramref name="startingTempo"/> is the composition's own tempo, the
        /// tempo when nothing sets one. A leaf holding no bar (the bars not yet put in step with
        /// the sketch) is named in <see cref="SketchScorePlan.NotReached"/>.
        /// </summary>
        public static SketchScorePlan Plan(Composition composition, FormDefinition form, int startingTempo,
            Func<FormTimelineMember, string>? nameOf = null)
        {
            var stretches = new List<SketchScoreStretch>();
            var notReached = new List<string>();
            if (composition == null || form == null) return new SketchScorePlan(stretches, notReached);
            int bars = composition.Measures.Count;
            if (bars < 1) return new SketchScorePlan(stretches, notReached);
            nameOf ??= DefaultName;

            var spans = SketchLeafBars.Spans(composition, form).ToList();
            var held = new HashSet<FormTimelineMember?>(spans.Select(s => s.Leaf), ReferenceEqualityComparer.Instance);
            foreach (var leaf in SketchLeaves.Of(form))
                if (!held.Contains(leaf))
                    notReached.Add($"{(leaf == null ? "The composition" : nameOf(leaf))} holds no bar in the score: nothing written for it.");
            if (spans.Count == 0)
            {
                stretches.Add(StretchOf(form, null, 1, bars, startingTempo, nameOf));
                return new SketchScorePlan(stretches, notReached);
            }

            // Any bar after the last leaf's own (none, while the bars stand in step) is the last leaf's.
            var lastSpan = spans[^1];
            spans[^1] = (lastSpan.Leaf, lastSpan.First, Math.Max(lastSpan.Last, bars));

            (object? Time, object? Key, object? Tempo) previousOwners = default;
            foreach (var (leaf, first, last) in spans)
            {
                var owners = (SketchSignatures.TimeAt(form, leaf).Owner,
                              SketchSignatures.KeyAt(form, leaf).Owner,
                              SketchSignatures.TempoAt(form, leaf, startingTempo).Owner);
                if (stretches.Count > 0 && stretches[^1].Last + 1 == first
                    && ReferenceEquals(owners.Item1, previousOwners.Time)
                    && ReferenceEquals(owners.Item2, previousOwners.Key)
                    && ReferenceEquals(owners.Item3, previousOwners.Tempo))
                {
                    stretches[^1] = stretches[^1] with { Last = last };
                    continue;
                }
                stretches.Add(StretchOf(form, leaf, first, last, startingTempo, nameOf));
                previousOwners = owners;
            }

            // A member's own setting covers it and nothing after it: once one stretch writes a
            // time signature, key or tempo, every later stretch writes the one in force there,
            // the starting value (4/4, C major, the composition's tempo) included, so the music
            // after a section in G major goes back to C. Before the first, the score keeps its own.
            bool time = false, key = false, tempo = false;
            for (int i = 0; i < stretches.Count; i++)
            {
                var s = stretches[i];
                stretches[i] = s with
                {
                    Time = s.Time ?? (time ? SketchSignatures.DefaultTime : null),
                    Key = s.Key ?? (key ? SketchSignatures.DefaultKey : null),
                    Tempo = s.Tempo ?? (tempo ? SketchTempo.Of(startingTempo) : null),
                };
                time |= s.Time != null;
                key |= s.Key != null;
                tempo |= s.Tempo != null;
            }
            return new SketchScorePlan(stretches, notReached);
        }

        /// <summary>
        /// The stretch of bars <paramref name="first"/> to <paramref name="last"/> under the
        /// settings in force at <paramref name="leaf"/>, named after the member nearest the leaf
        /// that sets one of them ("The composition" when only the composition does, or nothing).
        /// </summary>
        private static SketchScoreStretch StretchOf(FormDefinition form, FormTimelineMember? leaf,
            int first, int last, int startingTempo, Func<FormTimelineMember, string> nameOf)
        {
            var time = SketchSignatures.TimeAt(form, leaf);
            var key = SketchSignatures.KeyAt(form, leaf);
            var tempo = SketchSignatures.TempoAt(form, leaf, startingTempo);
            var setter = new[] { time.Owner, key.Owner, tempo.Owner }
                .OfType<FormTimelineMember>()
                .OrderByDescending(m => SketchSignatures.PathTo(form, m)?.Count ?? 0)
                .FirstOrDefault();
            return new SketchScoreStretch(setter, setter == null ? "The composition" : nameOf(setter), first, last,
                time.Owner == null ? null : time.Value,
                key.Owner == null ? null : key.Value,
                tempo.Owner == null ? null : tempo.Value);
        }

        private static string DefaultName(FormTimelineMember member) => member switch
        {
            FormSection s when s.Label.Length > 0 => s.Label,
            FormDivision d when d.Label.Length > 0 => d.Label,
            _ => "a section",
        };

        // ------------------------------------------------------------ what is missing

        /// <summary>
        /// What the sketch still lacks before a score can be created from it (D494 first
        /// amendment, his words 2026-11-14: "check to make sure that everything that's necessary
        /// to do that is in place and inform the user of what is missing"), one line each, in
        /// the sketch's own order; empty when nothing is missing. Needed: a voice (a channel)
        /// in the composition. No length in bars is needed since D74 second amendment
        /// (2026-11-22): since D544 every leaf of the sketch holds its own bars. A time signature, a key and a
        /// tempo are never missing: the composition starts in 4/4, C major and its own tempo.
        /// </summary>
        public static IReadOnlyList<string> Missing(Composition composition, FormDefinition form)
        {
            var missing = new List<string>();
            if (composition == null || form == null) return missing;

            if (!composition.ChannelMetadata.Values.Any(m => m.IsSurface))
            {
                missing.Add("The composition has no voice yet: right-click the composition's rectangle and choose " +
                            "Add/Edit Channels.");
            }
            return missing;
        }

        // ------------------------------------------------------------ the write

        /// <summary>
        /// Writes <paramref name="plan"/> into <paramref name="composition"/>.
        /// <paramref name="meterLibrary"/> names meters by label (the sketch keeps the label of a
        /// grouped meter, 5/4 (2+3)). <paramref name="afterUndoRedo"/> runs after the piano roll's
        /// undo or redo of the write (the caller's redraw). No bar is added or taken away (D544
        /// second amendment); only a re-bar or a push over music, which he chooses, changes the
        /// number of bars.
        /// </summary>
        public static SketchScoreWriteResult Write(Composition composition, FormDefinition form, SketchScorePlan plan,
            SketchMeterAsk ask, IEnumerable<ZyMeter>? meterLibrary = null, Action? afterUndoRedo = null,
            bool fillEmptyBarsWithRests = false)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (plan == null || plan.IsEmpty)
                return new SketchScoreWriteResult(false, false,
                    plan?.NotReached.FirstOrDefault() ?? "Nothing in the sketch can be placed in the score yet.");

            var before = ScoreState.Capture(composition);
            var said = new List<string>();
            var placed = new List<(SketchScoreStretch Stretch, int First, int Last)>();
            bool wrote = false;
            try
            {
                // 1. Time signatures, in score order; a re-bar or a push moves everything after it.
                var library = meterLibrary?.ToList() ?? new List<ZyMeter>();
                int offset = 0;
                foreach (var s in plan.Stretches)
                {
                    int f = s.First + offset, l = s.Last + offset;
                    int countBefore = composition.Measures.Count;
                    if (s.Time != null && f <= countBefore)
                    {
                        l = Math.Min(l, countBefore);
                        var meter = ResolveMeter(composition, s.Time, library);
                        if (!Stands(composition, f, l, s.Time, meter))
                        {
                            if (MeterRewrite.HoldsMusic(composition, f, l))
                            {
                                var request = ask(s, f, l, meter);
                                if (request == null)
                                {
                                    before.Restore(composition);
                                    return new SketchScoreWriteResult(false, true, "Nothing was written: the write was cancelled.");
                                }
                                var done = MeterRewrite.Make(composition, request);
                                if (done.Changed) { wrote = true; said.Add($"{s.Name}: {done.Summary}"); }
                            }
                            else if (composition.ChangeMeter(f, l, meter) != null)
                            {
                                wrote = true;
                                said.Add($"{s.Name}: {(f == l ? $"bar {f}" : $"bars {f} to {l}")} set in {s.Time.Numbers}.");
                            }
                        }
                    }
                    int delta = composition.Measures.Count - countBefore;
                    placed.Add((s, f, s.Last + offset + delta));
                    offset += delta;
                }

                // 2. Keys, on every pitched staff at each stretch's first bar.
                foreach (var (s, f, _) in placed)
                {
                    if (s.Key == null || f < 1 || f > composition.Measures.Count) continue;
                    int written = WriteKey(composition, composition.Measures[f - 1], s.Key, out bool noStaff);
                    if (noStaff) { said.Add($"{s.Name}: no pitched staff to carry the key {s.Key.Name}."); continue; }
                    if (written > 0) wrote = true;
                    if (written > 0) said.Add($"{s.Name}: key {s.Key.Name} at bar {f}, on {(written == 1 ? "1 staff" : $"{written} staves")}.");
                }

                // 3. Tempos, on the tempo curve.
                if (WriteTempos(composition, placed, said)) wrote = true;

                // 4. The voices' empty bars, when he chose rests (D494 third amendment).
                if (fillEmptyBarsWithRests)
                {
                    int filled = FillEmptyBarsWithRests(composition);
                    if (filled > 0)
                    {
                        wrote = true;
                        said.Add(filled == 1 ? "1 empty bar filled with a rest." : $"{filled} empty bars filled with rests, one whole-bar rest each.");
                    }
                }
            }
            catch
            {
                before.Restore(composition);
                throw;
            }

            if (!wrote)
            {
                // Nothing changed; a note said on the way (a longer score, a drawn tempo kept) still told.
                said.Insert(0, "The score already stands as the sketch says: nothing needed writing.");
                said.AddRange(plan.NotReached);
                return new SketchScoreWriteResult(false, false, string.Join("\n", said));
            }

            // The score's undo: one step back to the state before the write, and forward again.
            var after = ScoreState.Capture(composition);
            try { EditHistory.EnterDocument(composition); } catch { }
            UndoRedoManager.Instance.Push("Write the sketch to the score",
                undo: () =>
                {
                    try { if (!EditHistory.IsCurrentDocument(composition)) return; } catch { }
                    before.Restore(composition);
                    afterUndoRedo?.Invoke();
                },
                redo: () =>
                {
                    try { if (!EditHistory.IsCurrentDocument(composition)) return; } catch { }
                    after.Restore(composition);
                    afterUndoRedo?.Invoke();
                });

            said.AddRange(plan.NotReached);
            return new SketchScoreWriteResult(true, false, string.Join("\n", said));
        }

        // ------------------------------------------------------------ bars and meters

        /// <summary>
        /// True when some voice holds a bar with nothing written in it — only artifacts (D494
        /// third amendment: the Rests / Artifacts question is put only then).
        /// </summary>
        public static bool HasEmptyVoiceBars(Composition composition)
        {
            if (composition == null) return false;
            if (!composition.ChannelMetadata.Values.Any(c => c.IsSurface)) return false;
            return composition.Measures
                .Any(m => m.ChannelBars.Any(b => IsScoreVoiceBar(composition, b) && IsEmptyBar(b!)));
        }

        /// <summary>A metric bar of one of the score's voices — a surface channel — never a deep
        /// or foundation channel, which can hold voice bars too.</summary>
        private static bool IsScoreVoiceBar(Composition composition, ChannelBar? bar) =>
            bar is ChannelBar_Voice && composition.GetChannelMetadata(bar.ChannelIndex) is { IsSurface: true } md
                                    && md.ChannelKind != ChannelKind.Annotation;

        /// <summary>
        /// D494 third amendment (his words 2026-11-14: "There should be an option to fill the
        /// staves with a rest or artifact"): every bar of every metric voice that holds nothing
        /// but artifacts is given one rest the length of the bar in their place. A bar holding a
        /// note, a chord or a rest is left as it is. Returns the bars filled.
        /// </summary>
        public static int FillEmptyBarsWithRests(Composition composition)
        {
            int filled = 0;
            foreach (var measure in composition.Measures)
            {
                ulong length = measure.Duration;
                if (length == 0) continue;
                foreach (var bar in measure.ChannelBars)
                {
                    if (!IsScoreVoiceBar(composition, bar) || bar is not ChannelBar_Voice voice || !IsEmptyBar(voice)) continue;
                    foreach (var artifact in voice.Events.ToList()) voice.RemoveEvent(artifact);
                    var rest = new ZyRest(0UL, length, voice.ChannelIndex)
                    {
                        MeasureNumber = measure.MeasureNumber,
                        Composition = composition,
                        AbsoluteStartTime = measure.StartTime,
                        AlteredByUser = false,
                    };
                    voice.AddEvent(rest, composition);
                    filled++;
                }
            }
            return filled;
        }

        /// <summary>A voice's bar with nothing written in it: no events, or artifacts only.</summary>
        private static bool IsEmptyBar(ChannelBar bar) => bar.Events.All(e => e is ZyArtifact);

        /// <summary>
        /// The meter a sketch time signature names: by the meter library's label when it keeps
        /// one (5/4 (2+3)); else a meter the composition already has with those numbers; else new.
        /// </summary>
        internal static ZyMeter ResolveMeter(Composition composition, SketchTimeSignature time, IReadOnlyList<ZyMeter> library)
        {
            var signature = new TimeSignature(Math.Max(1, time.BeatsPerMeasure), Math.Max(1, time.BeatUnit));
            if (!string.IsNullOrWhiteSpace(time.MeterLabel))
            {
                var labelled = composition.Meters.Values.FirstOrDefault(m => m.Label == time.MeterLabel)
                    ?? library.FirstOrDefault(m => m.Label == time.MeterLabel);
                if (labelled != null && labelled.Signature.Equals(signature)) return labelled;
            }
            return composition.Meters.Values.FirstOrDefault(m => m.Signature.Equals(signature))
                ?? new ZyMeter(signature);
        }

        /// <summary>True when every bar from <paramref name="first"/> to <paramref name="last"/>
        /// already stands in the time signature (and, when the sketch names one, the grouping).</summary>
        private static bool Stands(Composition composition, int first, int last, SketchTimeSignature time, ZyMeter meter)
        {
            var signature = new TimeSignature(Math.Max(1, time.BeatsPerMeasure), Math.Max(1, time.BeatUnit));
            for (int n = first; n <= last; n++)
            {
                var m = composition.Measures[n - 1];
                if (!string.IsNullOrWhiteSpace(time.MeterLabel))
                {
                    if (m.MeterId != meter.Id && MeterLookup.SharedMeter(m)?.Label != time.MeterLabel) return false;
                }
                else if (!MeterLookup.SharedTime(m).Equals(signature))
                {
                    return false;
                }
            }
            return true;
        }

        // ------------------------------------------------------------ keys

        /// <summary>
        /// Writes the key at the start of <paramref name="measure"/> on every pitched staff where it
        /// is not already in force: a key marker standing at the bar's start is changed, else one
        /// is placed. Returns the staves written; <paramref name="noStaff"/> when the piece has none.
        /// </summary>
        internal static int WriteKey(Composition composition, Measure measure, SketchKeySignature key, out bool noStaff)
        {
            var staves = Notation.BarSignatureEditor.PitchedStaves(composition);
            noStaff = staves.Count == 0;
            var want = IdiomSignature.FromKey(key.Key, key.Plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic);
            ulong at = measure.StartTime;
            int written = 0;
            foreach (int ch in staves)
            {
                var bar = measure.GetChannelBar(ch);
                if (bar == null) continue;
                var here = bar.Events.OfType<ZyKeySignature>()
                    .FirstOrDefault(k => k.StartTime == 0 && k.Origin == ChronOrigin.Authored);
                if (here != null)
                {
                    if (Equals(here.Signature, want)) continue;
                    here.Signature = want;
                    written++;
                    continue;
                }
                var inForce = composition.ChannelKeySignatureAt(ch, at) ?? composition.RootKeySignatureAt(at);
                if (inForce != null && Equals(inForce.Signature, want)) continue;
                if (inForce == null && Equals(want, IdiomSignature.FromKey(SketchSignatures.DefaultKey.Key))) continue;
                if (MarkerPlacement.PlaceMarker(composition.Measures, at, new ZyKeySignature(want), ch) != null) written++;
            }
            return written;
        }

        // ------------------------------------------------------------ tempos

        /// <summary>Writes the stretches' tempos; true when the score's tempo changed.</summary>
        private static bool WriteTempos(Composition composition, List<(SketchScoreStretch Stretch, int First, int Last)> placed, List<string> said)
        {
            var wanted = placed.Where(p => p.Stretch.Tempo != null && p.First >= 1 && p.First <= composition.Measures.Count).ToList();
            if (wanted.Count == 0) return false;
            bool changed = false;

            var foundation = composition.GetFoundationChannel()
                ?? composition.GetChannelsByHierarchy().FirstOrDefault(c => c.HierarchyLevel == 0);
            int n = composition.Measures.Count;
            var domain = new MeasureSpanEx(StartPositionEx.Create(1, 1, 0, 1), StartPositionEx.Create(n + 1, 1, 0, 1));

            if (foundation == null)
            {
                // The piece's own tempo, at least, follows a stretch starting at bar 1.
                if (wanted[0].First == 1 && wanted[0].Stretch.Tempo!.CrotchetsPerMinute != composition.Tempo)
                {
                    composition.Tempo = wanted[0].Stretch.Tempo!.CrotchetsPerMinute;
                    said.Add($"{wanted[0].Stretch.Name}: the piece's tempo set to {wanted[0].Stretch.Tempo!.Name}.");
                    changed = true;
                }
                said.Add("The piece has no tempo channel: only its opening tempo could be written.");
                return changed;
            }

            PiecewiseCurve old;
            if (composition.TryGetFunctionCurve(foundation.ChannelIndex, Composition.TempoCurveName, out var existing) && existing is PiecewiseCurve pc)
            {
                old = pc;
            }
            else
            {
                double y0 = Composition.CurveYFromTempoBpm(composition.Tempo);
                old = new PiecewiseCurve(domain, new[] { new MeteredAnchor(domain.Start, y0), new MeteredAnchor(domain.End, y0) });
            }

            // The old points, the last carried to the new end when bars were added or taken.
            var oldAnchors = old.Anchors.ToList();
            if (oldAnchors.Count > 0 && PositionComparer.Compare(oldAnchors[^1].Position, old.Domain.End) == 0)
                oldAnchors[^1] = oldAnchors[^1] with { Position = domain.End };

            var stretches = new List<(StartPositionEx S, StartPositionEx E, double Y, SketchScoreStretch Stretch, int First, int Last)>();
            foreach (var (s, f, l) in wanted)
            {
                var start = StartPositionEx.Create(f, 1, 0, 1);
                var end = StartPositionEx.Create(Math.Min(l, n) + 1, 1, 0, 1);
                bool drawnInside = oldAnchors.Any(a => PositionComparer.Compare(a.Position, start) > 0 && PositionComparer.Compare(a.Position, end) < 0);
                if (drawnInside)
                {
                    said.Add($"{s.Name}: the tempo drawn on the curve there was kept; {s.Tempo!.Name} not written.");
                    continue;
                }
                int bpm = s.Tempo!.CrotchetsPerMinute;
                double y = Composition.CurveYFromTempoBpm(bpm);
                double asWritten = Composition.TempoBpmFromCurveY(y);
                if (Math.Abs(asWritten - bpm) > 0.5)
                    said.Add($"{s.Name}: {s.Tempo.Name} is outside the tempo lane's {Composition.TempoLaneBpmMin:0} to {Composition.TempoLaneBpmMax:0}; written as {asWritten:0}.");
                stretches.Add((start, end, y, s, f, l));
            }
            if (stretches.Count == 0) return false;

            // The piece's own tempo follows a stretch written from bar 1 (the tempo a new lane starts at).
            if (stretches[0].First == 1 && stretches[0].Stretch.Tempo!.CrotchetsPerMinute != composition.Tempo)
            {
                composition.Tempo = stretches[0].Stretch.Tempo!.CrotchetsPerMinute;
                changed = true;
            }

            bool Within(StartPositionEx p) => stretches.Any(w => PositionComparer.Compare(p, w.S) >= 0 && PositionComparer.Compare(p, w.E) <= 0);
            double LeftOf(StartPositionEx p)
            {
                int i = oldAnchors.FindIndex(a => PositionComparer.Compare(a.Position, p) == 0);
                return i >= 0 ? oldAnchors[i].Y : old.EvaluateSetValue(p);
            }
            double RightOf(StartPositionEx p)
            {
                int i = oldAnchors.FindLastIndex(a => PositionComparer.Compare(a.Position, p) == 0);
                return i >= 0 ? oldAnchors[i].Y : old.EvaluateSetValue(p);
            }

            // Each point: where it stands, its value, and its index in the old curve (-1 = new).
            var points = new List<(MeteredAnchor A, int OldIndex, int Order)>();
            var told = new List<string>();
            int order = 0;
            for (int i = 0; i < oldAnchors.Count; i++)
                if (!Within(oldAnchors[i].Position)) points.Add((oldAnchors[i], i, order++));
            for (int k = 0; k < stretches.Count; k++)
            {
                var w = stretches[k];
                bool joinedBefore = k > 0 && PositionComparer.Compare(stretches[k - 1].E, w.S) == 0;
                bool joinedAfter = k < stretches.Count - 1 && PositionComparer.Compare(stretches[k + 1].S, w.E) == 0;
                if (!joinedBefore && PositionComparer.Compare(w.S, domain.Start) > 0)
                {
                    double left = LeftOf(w.S);
                    if (Math.Abs(left - w.Y) > 1e-9) points.Add((new MeteredAnchor(w.S, left), -1, order++));
                }
                points.Add((new MeteredAnchor(w.S, w.Y), -1, order++));
                points.Add((new MeteredAnchor(w.E, w.Y), -1, order++));
                if (!joinedAfter && PositionComparer.Compare(w.E, domain.End) < 0)
                {
                    double right = RightOf(w.E);
                    if (Math.Abs(right - w.Y) > 1e-9) points.Add((new MeteredAnchor(w.E, right), -1, order++));
                }
                told.Add($"{w.Stretch.Name}: tempo {w.Stretch.Tempo!.Name} from bar {w.First}.");
            }

            var sorted = points
                .OrderBy(p => p.A.Position, Comparer<StartPositionEx>.Create(PositionComparer.Compare))
                .ThenBy(p => p.Order)
                .ToList();
            var segments = new List<SegmentDef>();
            for (int i = 0; i + 1 < sorted.Count; i++)
            {
                int a = sorted[i].OldIndex, b = sorted[i + 1].OldIndex;
                segments.Add(a >= 0 && b == a + 1 && a < old.Segments.Count
                    ? old.Segments[a]
                    : new SegmentDef(CurveSegmentKind.Linear, null));
            }
            // A curve already standing so is left alone: writing again changes nothing.
            bool same = existing is PiecewiseCurve now
                && PositionComparer.Compare(now.Domain.End, domain.End) == 0
                && now.Anchors.Count == sorted.Count
                && now.Anchors.Zip(sorted, (x, p) => PositionComparer.Compare(x.Position, p.A.Position) == 0 && Math.Abs(x.Y - p.A.Y) < 1e-9).All(ok => ok);
            if (same) return changed;

            var curve = new PiecewiseCurve(domain, sorted.Select(p => p.A), segments) { Title = old.Title ?? "Tempo", RangeScale = old.RangeScale };
            composition.SetFunctionCurve(foundation.ChannelIndex, Composition.TempoCurveName, curve);
            said.AddRange(told);
            return true;
        }

        // ------------------------------------------------------------ the score's state, for undo

        /// <summary>The bars, every channel's events, the tempo curve and the piece's tempo as they stood.</summary>
        private sealed class ScoreState
        {
            private BarListState _bars = null!;
            private ChannelEditSnapshot _events = null!;
            private int? _tempoChannel;
            private IPiecewiseMeteredCurve? _tempoCurve;
            private int _tempo;

            public static ScoreState Capture(Composition composition)
            {
                var channels = new SortedSet<int>();
                foreach (var m in composition.Measures)
                    foreach (var bar in m.ChannelBars)
                        if (bar != null) channels.Add(bar.ChannelIndex);
                var foundation = composition.GetFoundationChannel()
                    ?? composition.GetChannelsByHierarchy().FirstOrDefault(c => c.HierarchyLevel == 0);
                IPiecewiseMeteredCurve? curve = null;
                if (foundation != null) composition.TryGetFunctionCurve(foundation.ChannelIndex, Composition.TempoCurveName, out curve);
                return new ScoreState
                {
                    _bars = composition.CaptureBarListState(),
                    _events = ChannelEditSnapshot.Capture(composition.Measures.ToList(), channels),
                    _tempoChannel = foundation?.ChannelIndex,
                    _tempoCurve = curve,
                    _tempo = composition.Tempo,
                };
            }

            public void Restore(Composition composition)
            {
                composition.RestoreBarListState(_bars);
                _events.RestoreInto(composition.Measures.ToList());
                if (_tempoChannel is int ch)
                {
                    if (_tempoCurve != null) composition.SetFunctionCurve(ch, Composition.TempoCurveName, _tempoCurve);
                    else composition.RemoveFunctionCurve(ch, Composition.TempoCurveName);
                }
                if (composition.Tempo != _tempo) composition.Tempo = _tempo;
            }
        }
    }
}
