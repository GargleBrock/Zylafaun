using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Models.Curves;

namespace Zylafaun.Services.Curves
{
 public static class CurveSerializer
 {
 private static readonly JsonSerializerOptions Options = new()
 {
 WriteIndented = true,
 DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
 };

 public static CurveDto ToDto(IPiecewiseMeteredCurve curve)
 {
 return new CurveDto
 {
 DomainStart = ToDto(curve.Domain.Start),
 DomainEnd = ToDto(curve.Domain.End),
 Continuity = curve.Continuity.ToString(),
 Anchors = curve.Anchors.Select(ToDto).ToList(),
 Segments = curve.Segments.Select(ToDto).ToList(),
 RangeScale = curve is IRangeScaledCurve scaled && scaled.RangeScale != 0.0 ? scaled.RangeScale : null
 };
 }

 public static PiecewiseCurve FromDto(CurveDto dto)
 {
 var start = FromDto(dto.DomainStart);
 var end = FromDto(dto.DomainEnd);
 var domain = new MeasureSpanEx(start, end);
 var anchors = dto.Anchors.Select(FromDto).ToList();
 var segs = dto.Segments.Select(FromDto).ToList();
 return new PiecewiseCurve(domain, anchors, segs) { RangeScale = dto.RangeScale ?? 0.0 };
 }

 public static void Save(IPiecewiseMeteredCurve curve, string filePath)
 {
 var dto = ToDto(curve);
 var dir = Path.GetDirectoryName(filePath);
 if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
 File.WriteAllText(filePath, JsonSerializer.Serialize(dto, Options));
 }
 public static PiecewiseCurve Load(string filePath)
 {
 var text = File.ReadAllText(filePath);
 var dto = JsonSerializer.Deserialize<CurveDto>(text, Options) ?? new CurveDto();
 return FromDto(dto);
 }

 // --- mapping helpers ---
 private static StartExDto ToDto(StartPositionEx s) => new() { MeasureNumber = s.MeasureNumber, BeatNumber = s.BeatNumber, FractionNumerator = s.FractionNumerator, FractionDenominator = s.FractionDenominator };
 private static StartPositionEx FromDto(StartExDto s) => StartPositionEx.Create(s.MeasureNumber, s.BeatNumber, s.FractionNumerator, s.FractionDenominator);
 private static AnchorDto ToDto(MeteredAnchor a) => new() { Position = ToDto(a.Position), Y = a.Y, In = a.In.HasValue ? new TangentDto { dBeats = a.In.Value.dBeats, dY = a.In.Value.dY } : null, Out = a.Out.HasValue ? new TangentDto { dBeats = a.Out.Value.dBeats, dY = a.Out.Value.dY } : null };
 private static MeteredAnchor FromDto(AnchorDto a)
 {
 Tangent? tin = a.In != null ? new Tangent(a.In.dBeats, a.In.dY) : null;
 Tangent? tout = a.Out != null ? new Tangent(a.Out.dBeats, a.Out.dY) : null;
 return new MeteredAnchor(FromDto(a.Position), a.Y, tin, tout);
 }
 private static SegmentDto ToDto(SegmentDef s)
 {
 var sd = new SegmentDto { Kind = s.Kind.ToString() };
 sd.Params = s.Params switch
 {
 CatmullRomParams cr => new SegmentParamDto { Kind = nameof(CatmullRomParams), Tension = cr.Tension },
 HermiteParams h => new SegmentParamDto { Kind = nameof(HermiteParams), Tension = h.Tension, Bias = h.Bias },
 CubicBezierParams bz => new SegmentParamDto { Kind = nameof(CubicBezierParams), AutoHandles = bz.AutoHandles },
 CustomParams cp => new SegmentParamDto { Kind = nameof(CustomParams), Payload = cp.Payload },
 LinearParams => new SegmentParamDto { Kind = nameof(LinearParams) },
 _ => null
 };
 return sd;
 }
 private static SegmentDef FromDto(SegmentDto s)
 {
 var kind = Enum.TryParse<CurveSegmentKind>(s.Kind, out var k) ? k : CurveSegmentKind.Linear;
 SegmentParams? pars = s.Params?.Kind switch
 {
 nameof(CatmullRomParams) => new CatmullRomParams(s.Params!.Tension ??0.5),
 nameof(HermiteParams) => new HermiteParams(s.Params!.Tension ??0.0, s.Params!.Bias ??0.0),
 nameof(CubicBezierParams) => new CubicBezierParams(s.Params!.AutoHandles ?? true),
 nameof(CustomParams) => new CustomParams(s.Params!.Payload!),
 nameof(LinearParams) => new LinearParams(),
 _ => null
 };
 return new SegmentDef(kind, pars);
 }
 }
}
