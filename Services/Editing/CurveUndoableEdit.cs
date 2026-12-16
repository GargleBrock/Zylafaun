using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// One editing gesture on a function curve — a control point moved, added or
    /// removed, a span of the line shifted, a span's kind changed — recorded so it can
    /// be undone and redone (D378, his report 2026-10-18: "Undo does not work in the
    /// function lanes").
    ///
    /// <para>The same whole-state shape as <see cref="UndoableEdit"/> for the note
    /// lanes: <see cref="Begin"/> captures the curve's control points and spans,
    /// <see cref="Commit"/> captures them again and pushes onto
    /// <see cref="UndoRedoManager"/> only when the two differ, so a gesture that
    /// changed nothing leaves no entry. An undo or a redo writes a captured state back
    /// into the curve through the curve's own editing methods, so the curve raises its
    /// change event and every lane showing it redraws.</para>
    ///
    /// <para>The edit belongs to the composition it was made in, as the note edits do
    /// (<see cref="EditHistory"/>), so note edits and curve edits share one history and
    /// one Ctrl+Z, in the order they were made.</para>
    /// </summary>
    public sealed class CurveUndoableEdit
    {
        private readonly string _description;
        private readonly object _document;
        private readonly IEditablePiecewiseMeteredCurve _curve;
        private readonly CurveSnapshot _before;
        private readonly Action _afterRestore;
        private bool _finished;

        private CurveUndoableEdit(string description, object document, IEditablePiecewiseMeteredCurve curve,
            CurveSnapshot before, Action afterRestore)
        {
            _description = description;
            _document = document;
            _curve = curve;
            _before = before;
            _afterRestore = afterRestore;
        }

        /// <summary>
        /// Captures the curve as it stands before the gesture. Returns null when there is
        /// nothing to record against — no document or no editable curve — and every call
        /// on a null edit is then a no-op, so callers need no branching.
        /// </summary>
        public static CurveUndoableEdit? Begin(string description, object? document,
            IEditablePiecewiseMeteredCurve? curve, Action afterRestore)
        {
            if (document == null || curve == null) return null;
            try
            {
                EditHistory.EnterDocument(document);
                return new CurveUndoableEdit(description, document, curve, CurveSnapshot.Capture(curve), afterRestore);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' will not be undoable: capturing the curve before it failed ({ex.GetType().Name}).");
                return null;
            }
        }

        /// <summary>
        /// Records the gesture. Does nothing if the curve is unchanged, or if this edit
        /// has already been committed or abandoned.
        /// </summary>
        public void Commit()
        {
            if (_finished) return;
            _finished = true;
            try
            {
                var after = CurveSnapshot.Capture(_curve);
                if (after.Reading == _before.Reading) return;

                // Locals: the closures must not hold this edit alive.
                var description = _description;
                var document = _document;
                var curve = _curve;
                var before = _before;
                var afterRestore = _afterRestore;

                UndoRedoManager.Instance.Push(description,
                    undo: () => Apply(before, curve, document, afterRestore, "Undone", description),
                    redo: () => Apply(after, curve, document, afterRestore, "Redone", description));
                (document as Zylafaun.Models.Composition)?.NoteValueChangedInPlace();
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{_description}' was not recorded for undo ({ex.GetType().Name}).");
            }
        }

        /// <summary>Drops the gesture without recording it. Calling Commit afterwards does nothing.</summary>
        public void Abandon() => _finished = true;

        private static void Apply(CurveSnapshot snapshot, IEditablePiecewiseMeteredCurve curve, object document,
            Action afterRestore, string verb, string description)
        {
            if (!EditHistory.IsCurrentDocument(document))
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' was not {verb.ToLowerInvariant()}: it belongs to material that is no longer open.");
                return;
            }
            try
            {
                snapshot.RestoreInto(curve);
                (document as Zylafaun.Models.Composition)?.NoteValueChangedInPlace();
                afterRestore();
                TraceLogger.LogInspectorEvent("EditHistory", $"{verb}: {description}.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' could not be {verb.ToLowerInvariant()} ({ex.GetType().Name}).");
            }
        }
    }

    /// <summary>
    /// A function curve's domain, control points and spans at one moment, with a text
    /// reading of them for comparison and the means to write them back into a curve.
    /// </summary>
    public sealed class CurveSnapshot
    {
        public MeasureSpanEx Domain { get; }
        public IReadOnlyList<MeteredAnchor> Anchors { get; }
        public IReadOnlyList<SegmentDef> Segments { get; }

        /// <summary>One line naming every value held; two snapshots with equal readings hold the same curve.</summary>
        public string Reading { get; }

        /// <summary>The curve's range scale (D520); 0 for a curve that has none.</summary>
        public double RangeScale { get; }

        private CurveSnapshot(MeasureSpanEx domain, IReadOnlyList<MeteredAnchor> anchors, IReadOnlyList<SegmentDef> segments, double rangeScale)
        {
            Domain = domain;
            Anchors = anchors;
            Segments = segments;
            RangeScale = rangeScale;
            Reading = ReadingOf(domain, anchors, segments)
                + "scale|" + rangeScale.ToString("R", CultureInfo.InvariantCulture) + ";";
        }

        public static CurveSnapshot Capture(IPiecewiseMeteredCurve curve)
            => new(curve.Domain, curve.Anchors.ToList(), curve.Segments.ToList(),
                curve is IRangeScaledCurve scaled ? scaled.RangeScale : 0.0);

        /// <summary>
        /// Writes this state into <paramref name="curve"/> through its editing methods:
        /// the interior control points are removed (a curve keeps its two endpoints),
        /// the endpoints are set in place, the interior points are inserted again in
        /// order with their tangents, and every span takes its recorded kind. Each step
        /// raises the curve's change event, so the lanes showing it redraw.
        /// </summary>
        public void RestoreInto(IEditablePiecewiseMeteredCurve curve)
        {
            if (!curve.Domain.Equals(Domain)) curve.SetDomain(Domain);

            while (curve.Anchors.Count > 2) curve.RemoveAnchorAt(1);

            if (Anchors.Count >= 2 && curve.Anchors.Count >= 2)
            {
                curve.SetAnchor(0, Anchors[0]);
                curve.SetAnchor(curve.Anchors.Count - 1, Anchors[Anchors.Count - 1]);
            }

            for (int i = 1; i < Anchors.Count - 1; i++)
            {
                int index = curve.InsertAnchor(Anchors[i].Position, Anchors[i].Y);
                curve.SetAnchor(index, Anchors[i]);
            }

            for (int i = 0; i < Segments.Count && i < curve.Segments.Count; i++)
            {
                var segment = Segments[i];
                SegmentParams parameters = segment.Params
                    ?? (segment.Kind == CurveSegmentKind.Linear ? new LinearParams() : new CubicBezierParams());
                curve.SetSegmentKindAfterAnchor(i, segment.Kind, parameters);
            }

            if (curve is IRangeScaledCurve scaled && scaled.RangeScale != RangeScale) scaled.RangeScale = RangeScale;
        }

        private static string ReadingOf(MeasureSpanEx domain, IReadOnlyList<MeteredAnchor> anchors, IReadOnlyList<SegmentDef> segments)
        {
            var sb = new StringBuilder();
            sb.Append(Pos(domain.Start)).Append("..").Append(Pos(domain.End)).Append(';');
            foreach (var a in anchors)
            {
                sb.Append(Pos(a.Position)).Append('|')
                  .Append(a.Y.ToString("R", CultureInfo.InvariantCulture)).Append('|')
                  .Append(a.In?.ToString() ?? "-").Append('|')
                  .Append(a.Out?.ToString() ?? "-").Append(';');
            }
            foreach (var s in segments)
                sb.Append(s.Kind).Append('|').Append(s.Params?.ToString() ?? "-").Append(';');
            return sb.ToString();
        }

        private static string Pos(StartPositionEx p)
            => $"{p.MeasureNumber}:{p.BeatNumber}:{p.FractionNumerator}/{p.FractionDenominator}";
    }
}
