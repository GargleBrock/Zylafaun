using System;
using System.Collections.Generic;

namespace Zylafaun.Models
{
 /// <summary>
 /// Immutable duration with Metric as authority and cached Chronon for fast arithmetic/conversion.
 /// Replace the instance to signal changes in WPF bindings.
 /// MetricLength has been immutable since 2026-11-05, so a Duration keeps the object it is given.
 /// </summary>
 public sealed record class Duration
 {
 /// <summary>
 /// Authoritative metric value (notation). Never null.
 /// Snapshot of the provided MetricLength at construction time.
 /// </summary>
 public MetricLength Metric { get; init; }

 /// <summary>
 /// Cached exact length in chronons derived from <see cref="Metric"/>.
 /// </summary>
 public Chronon LengthChronon { get; init; }

 /// <summary>
 /// Tie flags (orthogonal to metric value).
 /// </summary>
 public TieFlags Tie { get; init; }

 private Duration(MetricLength metric, Chronon chronon, TieFlags tie)
 {
 Metric = metric ?? throw new ArgumentNullException(nameof(metric));
 LengthChronon = chronon;
 Tie = tie;
 }

 /// <summary>
 /// Creates a Duration from a metric value. Always succeeds.
 /// </summary>
 public static Duration FromMetric(MetricLength metric, TieFlags tie = TieFlags.None)
 {
 if (metric == null) throw new ArgumentNullException(nameof(metric));
 return new Duration(metric, ToChronon(metric), tie);
 }

  /// <summary>
  /// Creates a Duration from an authoritative chronon length while keeping the exact
  /// chronon value even when the display metric is only an approximation.
  /// </summary>
  public static Duration FromChrononPreserveExact(Chronon length, TieFlags tie = TieFlags.None)
  {
  var metric = TryFindMetricForChronon(length, out var exactMetric)
  ? exactMetric!
  : ChrononTime.ToMetricLength((ulong)length);
  return new Duration(metric, length, tie);
  }

 /// <summary>
 /// The written value a length in chronons works out to: the first exact entry of the
 /// allowed set, else the nearest value <see cref="ChrononTime.ToMetricLength"/> finds.
 /// The same object for the same length, allocating nothing (2026-11-05; before, a new
 /// object each call). What a note or rest reads as its written value once its length
 /// has changed (<see cref="ChannelEvent.WrittenValue"/>).
 /// </summary>
 public static MetricLength WrittenValueFor(ulong chronons)
 => TryExactWrittenValue(chronons, out var exact)
 ? exact
 : ChrononTime.ToMetricLength(chronons);

 /// <summary>
 /// The written value of the allowed set whose length is exactly <paramref name="chronons"/>,
 /// the plain value before the triplet where two share a length — the shared object, or
 /// false when no allowed value has that length.
 /// </summary>
 public static bool TryExactWrittenValue(ulong chronons, out MetricLength metric)
 => s_metricByChronons.TryGetValue(chronons, out metric!);

 /// <summary>
 /// Tries to create a Duration from a chronon length by finding an exact representable Metric.
 /// </summary>
 public static bool TryFromChronon(Chronon length, out Duration result, TieFlags tie = TieFlags.None)
 {
 if (TryFindMetricForChronon(length, out var metric))
 {
 result = new Duration(metric!, length, tie);
 return true;
 }
 result = null!;
 return false;
 }

 /// <summary>
 /// Creates a Duration from a chronon length if and only if an exact representable Metric exists; otherwise throws.
 /// </summary>
 public static Duration FromChrononExact(Chronon length, TieFlags tie = TieFlags.None)
 {
 if (TryFromChronon(length, out var d, tie)) return d;
 throw new ChrononNotRepresentableException($"No exact MetricLength mapping exists for chronon length {length} under the current allowed metric set.");
 }

 /// <summary>
 /// Quantizes an arbitrary chronon length to the nearest representable Metric and returns a Duration.
 /// </summary>
 public static bool TryQuantizeFromChronon(Chronon length, out Duration result, TieFlags tie = TieFlags.None)
 {
 if (TryFromChronon(length, out result!, tie)) return true; // exact hit

 int best = -1;
 ulong bestDiff = ulong.MaxValue;
 for (int i =0; i < AllowedMetrics.Length; i++)
 {
 var c = AllowedChronons[i];
 var diff = (c > (ulong)length) ? (c - (ulong)length) : ((ulong)length - c);
 if (diff < bestDiff)
 {
 bestDiff = diff;
 best = i;
 if (bestDiff ==0) break;
 }
 }
 if (best >=0)
 {
 result = new Duration(AllowedMetrics[best], (Chronon)AllowedChronons[best], tie);
 return true;
 }
 result = null!;
 return false;
 }

 /// <summary>
 /// Returns nearest candidate metrics to assist UX. Count limited and ties not stable.
 /// </summary>
 public static IReadOnlyList<MetricLength> GetNearestMetrics(Chronon length, int maxCandidates =3)
 {
 var list = new List<(int index, ulong diff)>(AllowedMetrics.Length);
 for (int i =0; i < AllowedMetrics.Length; i++)
 {
 var c = AllowedChronons[i];
 var diff = (c > (ulong)length) ? (c - (ulong)length) : ((ulong)length - c);
 list.Add((i, diff));
 }
 list.Sort((a,b) => a.diff.CompareTo(b.diff));
 var result = new List<MetricLength>(Math.Min(maxCandidates, list.Count));
 for (int i=0; i< Math.Min(maxCandidates, list.Count); i++) result.Add(AllowedMetrics[list[i].index]);
 return result;
 }

 /// <summary>
 /// Returns a copy with a new metric (chronon cache recomputed).
 /// </summary>
 public Duration WithMetric(MetricLength metric) => FromMetric(metric, Tie);

 /// <summary>
 /// Returns a copy with different tie flags.
 /// </summary>
 public Duration WithTie(TieFlags tie) => new Duration(Metric, LengthChronon, tie);

 // ---- Helpers ----

 private static Chronon ToChronon(MetricLength metric)
 {
 var len = metric.GetDurationInChronons();
 if (len <0) throw new ArgumentOutOfRangeException(nameof(metric), "Metric must map to non-negative chronon length.");
 return (Chronon)(ulong)len;
 }

 /// <summary>
 /// Attempts to find a canonical MetricLength that maps exactly to the given chronon length.
 /// Current implementation enumerates a conservative allowed set; later replace with policy-driven lookup.
 /// </summary>
 private static bool TryFindMetricForChronon(Chronon length, out MetricLength? metric)
 {
 if (s_metricByChronons.TryGetValue((ulong)length, out var found)) { metric = found; return true; }
 metric = null;
 return false;
 }

 /// <summary>
 /// The conservative set of allowed MetricLength values — standard bases, up to 2 dots, and
 /// triplets — one object each, made once, in the order the set has always been searched
 /// (base, then dots, plain before triplet; the first match wins). A metric's chronon length
 /// depends only on its four numbers and ChrononTime's constants. Since 2026-11-05
 /// MetricLength is immutable, so a lookup hands out the table's own object and allocates
 /// nothing; from 2026-11-03 it made one new object for the value it returned; before that
 /// every lookup built each candidate (up to 48) and discarded all but one, which was most of
 /// the memory a new ZyNote allocated.
 /// TODO: Replace with a composition policy (allowed tuplets/dots).
 /// </summary>
 private static readonly MetricLength[] AllowedMetrics = BuildAllowedMetrics();

 /// <summary>Each allowed value's length in chronons, by the same index as <see cref="AllowedMetrics"/>.</summary>
 private static readonly ulong[] AllowedChronons = Array.ConvertAll(AllowedMetrics, m => m.GetDurationInChronons());

 /// <summary>The allowed values by their length; where two share a length, the first in <see cref="AllowedMetrics"/>.</summary>
 private static readonly Dictionary<ulong, MetricLength> s_metricByChronons = BuildMetricByChronons();

 private static MetricLength[] BuildAllowedMetrics()
 {
 int[] bases = {1,2,4,8,16,32,64,128 };
 int[] dots = {0,1,2 }; // keep conservative initially
 var set = new List<MetricLength>(bases.Length * dots.Length *2);
 foreach (var b in bases)
 {
 foreach (var d in dots)
 {
 set.Add(new MetricLength(b, d));
 // Triplet:3 in the time of2
 set.Add(new MetricLength(b, d,3,2));
 }
 }
 return set.ToArray();
 }

 private static Dictionary<ulong, MetricLength> BuildMetricByChronons()
 {
 var byChronons = new Dictionary<ulong, MetricLength>(AllowedMetrics.Length);
 foreach (var metric in AllowedMetrics)
 byChronons.TryAdd(metric.GetDurationInChronons(), metric);   // the first wins
 return byChronons;
 }

 // NOTE: For very large batches, an additional allocation-free lightweight value form was proposed.
 // This is deferred. Operate on Chronon directly for hot loops; materialize Duration at boundaries.

 // ── The exact written series (ruling D454 and its first amendment, 2026-11-06) ──
 // These fields stand AFTER the allowed set's fields above because static fields are
 // made in textual order and they read the table.

 /// <summary>The allowed written values, in the table's order (the plain value before
 /// the triplet for each base and dot count); the shared objects.</summary>
 public static IReadOnlyList<MetricLength> AllowedWrittenValues => AllowedMetrics;

 /// <summary>
 /// Ruling D454 and its first and second amendments (2026-11-06): the exact written form
 /// of a length standing OUTSIDE a tuplet group, as a series of plain and dotted values
 /// summing to it exactly — the fewest values, the longest first, in falling order; one
 /// value when one plain or dotted value has the length. A tuplet value is never part
 /// of a series: tuplets exist only as a braced group (the tuplet span), whose members
 /// hold their plain written values inside it (second amendment, his ruling: "Triplets
 /// can only exist as a braced group"), so a length that only a tuplet value could
 /// complete — a quarter and a triplet eighth, a lone third of a half — is a length the
 /// program is not allowed to make outside a group, and has no series. Null for such a
 /// length and for any length no sum of plain and dotted values reaches; a caller that
 /// meets null holds a length the program should never have made. The objects are the
 /// allowed set's shared ones, and the series for a length is made once and kept. The
 /// series says nothing about bar lines or beats: the writer that stores it places the
 /// values. (The tie-break, longest first among series of equally few values, is the
 /// session's choice, his to change.)
 /// </summary>
 public static IReadOnlyList<MetricLength>? WrittenSeriesFor(ulong chronons)
 {
 if (chronons == 0) return null;
 if (s_seriesByChronons.TryGetValue(chronons, out var kept)) return kept;
 var series = BuildWrittenSeries(chronons);
 if (series is null) return null;
 return s_seriesByChronons.GetOrAdd(chronons, series);
 }

 private static readonly System.Collections.Concurrent.ConcurrentDictionary<ulong, MetricLength[]> s_seriesByChronons = new();

 /// <summary>The distinct plain and dotted lengths, longest first, each with its shared
 /// value (the tuplet values are left out: they exist only inside a group).</summary>
 private static readonly (ulong Length, MetricLength Value)[] s_distinctAllowed = BuildDistinctAllowed();

 /// <summary>The plain and dotted lengths' common grain (a 512th of a whole note): every
 /// such length is a whole number of it, so every sum of them is too, and a length that
 /// is not has no series.</summary>
 private static readonly ulong s_grain = GrainOf(s_distinctAllowed);

 private static (ulong Length, MetricLength Value)[] BuildDistinctAllowed()
 {
 // Where a plain value and a tuplet value share a length, the table holds the plain
 // one, so leaving the tuplet entries out loses no plain length.
 var list = new List<(ulong Length, MetricLength Value)>(s_metricByChronons.Count);
 foreach (var pair in s_metricByChronons)
 if (pair.Value.TupletDivisor == 1) list.Add((pair.Key, pair.Value));
 list.Sort((a, b) => b.Length.CompareTo(a.Length));
 return list.ToArray();
 }

 private static ulong GrainOf((ulong Length, MetricLength Value)[] values)
 {
 ulong g = 0;
 foreach (var (length, _) in values) g = Gcd(g, length);
 return g;
 }

 private static ulong Gcd(ulong a, ulong b)
 {
 while (b != 0) (a, b) = (b, a % b);
 return a;
 }

 private static MetricLength[]? BuildWrittenSeries(ulong chronons)
 {
 if (TryExactWrittenValue(chronons, out var single) && single.TupletDivisor == 1) return new[] { single };
 if (chronons % s_grain != 0) return null;

 var result = new List<MetricLength>();
 // Whole notes are taken first beyond sixteen of them, so the tables below stay
 // small; a series of the fewest values takes whole notes for that part in any case.
 ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
 ulong remaining = chronons;
 while (remaining > 16 * whole) { result.Add(s_metricByChronons[whole]); remaining -= whole; }

 // For every grain count up to the length's: the fewest values summing to it, read
 // from the best way to reach the count less one value. The values are tried longest
 // first and only a strictly shorter series replaces the one found, so among equal
 // series the longest value ending the count is kept; read back from the length's
 // count, that gives the longest first value, then the longest second, and so on.
 int n = (int)(remaining / s_grain);
 var count = new int[n + 1];
 var choice = new int[n + 1];
 for (int i = 1; i <= n; i++) { count[i] = int.MaxValue; choice[i] = -1; }
 for (int i = 1; i <= n; i++)
 {
 for (int v = 0; v < s_distinctAllowed.Length; v++)
 {
 int grains = (int)(s_distinctAllowed[v].Length / s_grain);
 if (grains > i) continue;
 int from = i - grains;
 if (count[from] == int.MaxValue) continue;
 int c = count[from] + 1;
 if (c < count[i]) { count[i] = c; choice[i] = v; }
 }
 }
 if (n > 0 && count[n] == int.MaxValue) return null;

 for (int i = n; i > 0; i -= (int)(s_distinctAllowed[choice[i]].Length / s_grain))
 result.Add(s_distinctAllowed[choice[i]].Value);
 // Falling order over the whole series: the whole notes taken first may stand
 // behind a double-dotted whole the table part chose.
 result.Sort((a, b) => b.GetDurationInChronons().CompareTo(a.GetDurationInChronons()));
 return result.ToArray();
 }
 }
}
