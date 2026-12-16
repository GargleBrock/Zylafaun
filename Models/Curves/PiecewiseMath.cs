using System;

namespace Zylafaun.Models.Curves
{
 internal static class PiecewiseMath
 {
 public static double CatmullRom(double p0, double p1, double p2, double p3, double u)
 {
 double u2 = u * u; double u3 = u2 * u;
 return 0.5 * ((2 * p1) + (-p0 + p2) * u + (2 * p0 -5 * p1 +4 * p2 - p3) * u2 + (-p0 +3 * p1 -3 * p2 + p3) * u3);
 }
 public static double CatmullRomDeriv(double p0, double p1, double p2, double p3, double u)
 {
 double u2 = u * u;
 return 0.5 * ((-p0 + p2) +2 * (2 * p0 -5 * p1 +4 * p2 - p3) * u +3 * (-p0 +3 * p1 -3 * p2 + p3) * u2);
 }
 public static double Bezier(double y0, double y1, double y2, double y3, double t)
 {
 double mt =1 - t; double mt2 = mt * mt; double t2 = t * t;
 return mt2 * mt * y0 +3 * mt2 * t * y1 +3 * mt * t2 * y2 + t2 * t * y3;
 }
 public static double BezierDeriv(double y0, double y1, double y2, double y3, double t)
 {
 double mt =1 - t; double t2 = t * t;
 return 3 * mt * mt * (y1 - y0) +6 * mt * t * (y2 - y1) +3 * t2 * (y3 - y2);
 }
 }
}
