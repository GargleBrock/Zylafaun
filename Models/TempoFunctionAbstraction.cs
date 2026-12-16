using System;
using System.Linq;
using Zylafaun.Models.Curves;

namespace Zylafaun.Models
{
 public sealed class TempoFunctionAbstraction : Abstraction
 {
 private readonly object _lock = new();
 private PiecewiseCurve? _curve;

 public TempoFunctionAbstraction(string id, string treeId) : base(id, dimension: "tempo", treeId: treeId) { }

 public override bool CanActivate(IBlackboard board, Span span) => !span.IsEmpty && !board.IsCompleted(Id, span);

 public override bool ValidateDependencies(IBlackboard board, Span span, out string? reason)
 {
 var meter = board.QueryConstraints(span).FirstOrDefault(c => c.Name == "Meter");
 if (meter == null) { reason = "Missing Meter constraint"; return false; }
 reason = null; return true;
 }

 protected override BuildResult BuildInternal(IBlackboard board, Span span, System.Threading.CancellationToken ct)
 {
 var composition = (board as InMemoryBlackboard)?.Composition;
 lock (_lock)
 {
 if (_curve == null)
 {
 var tempoConstraint = board.QueryConstraints(span).FirstOrDefault(c => c.Name == "Tempo");
 double bpm =120.0; string tempoName = "Default";
 if (tempoConstraint?.Payload != null)
 {
 var bpmProp = tempoConstraint.Payload.GetType().GetProperty("Bpm");
 var nameProp = tempoConstraint.Payload.GetType().GetProperty("Name");
 if (bpmProp != null) bpm = Convert.ToDouble(bpmProp.GetValue(tempoConstraint.Payload) ??120.0);
 if (nameProp != null) tempoName = nameProp.GetValue(tempoConstraint.Payload)?.ToString() ?? tempoName;
 }
 // Normalize BPM onto the tempo lane's fixed absolute 40..208 range
 double norm = Composition.CurveYFromTempoBpm(bpm);
 var domain = BuildTempoDomain(composition);
 var start = domain.Start;
 var end = domain.End;
 double mid = norm;
 if (tempoName.Contains("rubato", StringComparison.OrdinalIgnoreCase) || tempoName.Contains("express", StringComparison.OrdinalIgnoreCase))
 {
 mid = Math.Clamp(norm +0.05,0.0,1.0);
 }
 var anchors = new[]
 {
 new MeteredAnchor(start, norm),
 new MeteredAnchor(end, mid)
 };
 _curve = new PiecewiseCurve(domain, anchors) { Title = "Tempo" };
 }
 }
 if (composition != null)
 {
 var foundation = composition.GetFoundationChannel();
 if (foundation != null)
 {
 if (string.IsNullOrWhiteSpace(foundation.Name) || string.Equals(foundation.Name, "Foundation", StringComparison.Ordinal))
 {
 foundation.Name = "Tempo Function";
 }
 foundation.SetParameter("ChannelFunction", Composition.TempoChannelFunctionName);
 foundation.SetParameter("PreferredCurveName", Composition.TempoCurveName);
 composition.SetFunctionCurve(foundation.ChannelIndex, Composition.TempoCurveName, _curve!);
 }
 }

 var res = ResourceOf("TempoFunction", span, _curve!, Provenance.Generated(Id));
 return BuildResult.Ok(res);
 }

 private static MeasureSpanEx BuildTempoDomain(Composition? composition)
 {
 if (composition == null || composition.Measures.Count ==0)
 {
 var fallbackStart = StartPositionEx.Create(1,1,0,1);
 // Domain is half-open [Start..End). Use measure 5 to cover 4 fallback measures.
 var fallbackEnd = StartPositionEx.Create(5,1,0,1);
 return new MeasureSpanEx(fallbackStart, fallbackEnd);
 }

 var first = composition.Measures.First();
 var last = composition.Measures.Last();
 var start = StartPositionEx.Create(first.MeasureNumber, 1,0,1);
 // Domain is half-open [Start..End). Use last+1 so the curve
 // spans through the end of the final measure.
 var end = StartPositionEx.Create(last.MeasureNumber + 1, 1,0,1);
 return new MeasureSpanEx(start, end);
 }
 }
}
