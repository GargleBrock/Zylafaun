using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Models.Curves;

namespace Zylafaun.Models.Curves
{
 /// <summary>
 /// Abstraction wrapper that exposes a piecewise continuous metered curve as a knowledge source.
 /// Publishes a single Resource(Type="ContinuousCurve") carrying the current curve over the requested span.
 /// Implements IEditablePiecewiseMeteredCurve so the UI (Piano Roll function lanes) can edit anchors/segments directly.
 /// </summary>
 public sealed class ContinuousCurveAbstraction : Abstraction, IEditablePiecewiseMeteredCurve, ICurveChangeSource
 {
 private readonly PiecewiseCurve _curve; // internal editable curve
 private readonly object _lock = new();
 // ICurveChangeSource (ISS-002) — re-raises the inner PiecewiseCurve's change/version.
 public event EventHandler? Changed;
 public int Version => _curve.Version;

 public ContinuousCurveAbstraction(string id, string treeId, string dimension,
 MeasureSpanEx domain,
 IEnumerable<MeteredAnchor>? anchors = null,
 IEnumerable<SegmentDef>? segments = null) : base(id, dimension, treeId)
 {
 _curve = new PiecewiseCurve(domain, anchors ?? Array.Empty<MeteredAnchor>(), segments);
 _curve.Changed += (_, __) => Changed?.Invoke(this, EventArgs.Empty);
 }

 // --- IEditablePiecewiseMeteredCurve / IPiecewiseMeteredCurve delegation ---
 public MeasureSpanEx Domain => _curve.Domain;
 public IReadOnlyList<MeteredAnchor> Anchors => _curve.Anchors;
 public IReadOnlyList<SegmentDef> Segments => _curve.Segments;
 public ContinuityOrder Continuity => _curve.Continuity;

 public void SetDomain(MeasureSpanEx domain)
 {
 lock (_lock) _curve.SetDomain(domain);
 }
 public int InsertAnchor(StartPositionEx pos, double y)
 {
 lock (_lock) return _curve.InsertAnchor(pos, y);
 }
 public void SetAnchor(int index, MeteredAnchor anchor)
 {
 lock (_lock) _curve.SetAnchor(index, anchor);
 }
 public void RemoveAnchorAt(int index)
 {
 lock (_lock) _curve.RemoveAnchorAt(index);
 }
 public void SetSegmentKindAfterAnchor(int anchorIndex, CurveSegmentKind kind, SegmentParams parameters)
 {
 lock (_lock) _curve.SetSegmentKindAfterAnchor(anchorIndex, kind, parameters);
 }

 public double Evaluate(StartPositionEx pos)
 {
 lock (_lock) return _curve.Evaluate(pos);
 }
 public double Derivative(StartPositionEx pos, DerivativeSide side = DerivativeSide.Auto)
 {
 lock (_lock) return _curve.Derivative(pos, side);
 }
 public (double y, double dy) EvaluateWithDerivative(StartPositionEx pos)
 {
 lock (_lock) return _curve.EvaluateWithDerivative(pos);
 }
 public IReadOnlyList<System.Windows.Point> Resample(int samples, IPositionProjector projector, Composition composition)
 {
 lock (_lock) return _curve.Resample(samples, projector, composition);
 }

 // --- Abstraction overrides ---
 public override bool CanActivate(IBlackboard board, Span span)
 {
 // Active if not completed and not overridden for requested span.
 return !board.IsCompleted(Id, span) && !GetOverrides().Any(o => o.Time.Overlaps(span)) && !span.IsEmpty;
 }

 public override bool ValidateDependencies(IBlackboard board, Span span, out string? reason)
 {
 // Require a Meter constraint overlapping the span (similar to ExampleRhythmAbstraction).
 var hasMeter = board.QueryConstraints(span).Any(c => string.Equals(c.Name, "Meter", StringComparison.Ordinal));
 if (!hasMeter) { reason = "Missing Meter constraint"; return false; }
 reason = null; return true;
 }

 protected override BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct)
 {
 if (span.IsEmpty) return BuildResult.Fail("Empty span");
 // Publish the current curve snapshot as a resource; payload is the curve instance (UI/consumers can inspect Anchors/Segments).
 PiecewiseCurve snapshot;
 lock (_lock)
 {
 // Optionally could clone; for now share instance (assumed immutable for readers except through this abstraction API).
 snapshot = _curve;
 }
 var prov = Provenance.Generated(Id);
 var res = ResourceOf("ContinuousCurve", span, snapshot, prov);
 return BuildResult.Ok(res);
 }

 // Editing helpers for external callers (e.g., ViewModel)
 public void ClearAllAnchorsExceptEndpoints()
 {
 lock (_lock)
 {
 // preserve endpoints
 while (_curve.Anchors.Count >2)
 {
 // remove middle anchors from last to first
 var idx = _curve.Anchors.Count /2; // approximate center each iteration
 if (idx <=0 || idx >= _curve.Anchors.Count -1) break;
 _curve.RemoveAnchorAt(idx);
 }
 }
 }
 }
}
