namespace ReportCharts;

/// <summary>The chart forms the report uses. Each takes its data already parsed and returns one
/// SVG. Specs (data-viz method): thin bars at most 24 units thick with a 4-unit round data end,
/// a 2-unit surface gap between stacked segments, 2-unit lines, markers with a surface ring,
/// hairline solid gridlines, a legend for two series or more, text in ink tokens only.</summary>
static class Forms
{
    const double BarH = 14, RowH = 22;

    static double LabelWidth(IEnumerable<string> labels, double size = 12, double cap = 290) =>
        Math.Min(cap, labels.Select(l => Svg.TextW(l, size)).DefaultIfEmpty(40).Max() + 10);

    /// <summary>A reference-line label broken into lines of at most 13 characters (it sits in the
    /// 78-unit margin to the right of the plot).</summary>
    static IEnumerable<string> Short(string label)
    {
        var line = "";
        foreach (var w in label.Split(' '))
        {
            if (line.Length > 0 && line.Length + 1 + w.Length > 13) { yield return line; line = ""; }
            line = line.Length == 0 ? w : line + " " + w;
        }
        if (line.Length > 0) yield return line;
    }

    /// <summary>One series of horizontal bars, the value at each tip.</summary>
    public static string HBars(string title, string sub, IReadOnlyList<(string Label, double V)> items, Func<double, string> fmt, string? note = null, int color = 0)
    {
        var s = new Svg(title, sub);
        double lw = LabelWidth(items.Select(i => i.Label)), x0 = lw + 8, x1 = Svg.W - 64;
        double max = items.Select(i => i.V).DefaultIfEmpty(1).Max();
        if (max <= 0) max = 1;
        double top = s.Y;
        foreach (var (label, v) in items)
        {
            double y = s.Y, w = v / max * (x1 - x0);
            s.Text(x0 - 8, y + BarH - 3, label, 12, Pal.Ink, "end");
            s.HBar(x0, y, w, BarH, Pal.Cat[color]);
            s.Text(x0 + Math.Max(0, w) + 6, y + BarH - 3, fmt(v), 12, Pal.Ink2);
            s.Y += RowH;
        }
        s.Line(x0, top - 3, x0, s.Y - RowH + BarH + 3, Pal.Axis);
        if (note != null) s.Note(note);
        return s.ToString();
    }

    /// <summary>Two or three series side by side in each row (e.g. share of notes and share of time).</summary>
    public static string GroupedHBars(string title, string sub, IReadOnlyList<string> rows, IReadOnlyList<string> series, double[][] v, Func<double, string> fmt, string? note = null)
    {
        var s = new Svg(title, sub);
        s.Legend(series, series.Select((_, i) => Pal.Cat[i]).ToList());
        double lw = LabelWidth(rows), x0 = lw + 8, x1 = Svg.W - 64, bh = 9;
        double max = v.SelectMany(r => r).Where(x => !double.IsNaN(x)).DefaultIfEmpty(1).Max();
        if (max <= 0) max = 1;
        double top = s.Y;
        for (int r = 0; r < rows.Count; r++)
        {
            double y = s.Y, gh = series.Count * (bh + 2);
            s.Text(x0 - 8, y + gh / 2 + 4, rows[r], 12, Pal.Ink, "end");
            for (int k = 0; k < series.Count; k++)
            {
                double val = v[r][k], w = double.IsNaN(val) ? 0 : val / max * (x1 - x0), yy = y + k * (bh + 2);
                s.HBar(x0, yy, w, bh, Pal.Cat[k]);
                if (!double.IsNaN(val)) s.Text(x0 + w + 5, yy + bh - 1, fmt(val), 10.5, Pal.Ink2);
            }
            s.Y += gh + 9;
        }
        s.Line(x0, top - 3, x0, s.Y - 6, Pal.Axis);
        if (note != null) s.Note(note);
        return s.ToString();
    }

    /// <summary>Part-to-whole rows: each row's parts drawn as a 100% bar (parts are percentages
    /// or counts; each row is scaled to its own sum). A row whose parts are null is a group heading.</summary>
    public static string Stacked(string title, string sub, IReadOnlyList<(string Label, double[]? Parts)> rows, IReadOnlyList<string> segs, string? note = null)
    {
        var s = new Svg(title, sub);
        s.Legend(segs, segs.Select((_, i) => Pal.Cat[i]).ToList());
        double lw = LabelWidth(rows.Select(r => r.Label)), x0 = lw + 8, x1 = Svg.W - 4, bh = 17;
        foreach (var (label, parts) in rows)
        {
            if (parts == null)
            {
                s.Y += 4;
                s.Text(0, s.Y + 11, label, 12, Pal.Ink, "start", 600);
                s.Y += 19;
                continue;
            }
            double y = s.Y, sum = parts.Where(p => !double.IsNaN(p)).Sum();
            s.Text(x0 - 8, y + bh - 4, label, 12, Pal.Ink, "end");
            double x = x0;
            for (int k = 0; k < parts.Length; k++)
            {
                if (double.IsNaN(parts[k]) || sum <= 0) continue;
                double share = parts[k] / sum, w = share * (x1 - x0);
                if (w > 2.2) s.Rect(x + 1, y, w - 2, bh, Pal.Cat[k]);
                string t = Svg.Pct(Math.Round(share * 100));
                if (w - 2 >= Svg.TextW(t, 10.5) + 6) s.Text(x + w / 2, y + bh - 4.5, t, 10.5, Pal.OnFill(Pal.Cat[k]), "middle", 600);
                x += w;
            }
            s.Y += bh + 7;
        }
        if (note != null) s.Note(note);
        return s.ToString();
    }

    /// <summary>Vertical columns over ordered bins (a histogram or a profile), one series.</summary>
    public static string Columns(string title, string sub, IReadOnlyList<string> xs, IReadOnlyList<double> v, Func<double, string> fmt, string yTitle, string? note = null, int highlight = -1, (double Y, string Label)? refLine = null)
    {
        var s = new Svg(title, sub);
        double lo = Math.Min(0, v.Min()), hi = Math.Max(v.Max(), refLine?.Y ?? double.MinValue);
        var ticks = Svg.Ticks(lo, hi);
        lo = ticks[0]; hi = ticks[^1];
        double x0 = 46, x1 = Svg.W - (refLine != null ? 84 : 6), top = s.Y + 26, ph = 190, bot = top + ph;
        double Yv(double val) => bot - (val - lo) / (hi - lo) * ph;
        s.Text(x0 - 40, s.Y + 6, yTitle, 11, Pal.Muted);
        foreach (var t in ticks)
        {
            s.Line(x0, Yv(t), x1, Yv(t), t == 0 ? Pal.Axis : Pal.Grid);
            s.Text(x0 - 6, Yv(t) + 4, fmt(t), 11, Pal.Muted, "end");
        }
        // the reference line first, so the bars and their labels sit on top of it
        if (refLine is { } rl)
        {
            s.Line(x0, Yv(rl.Y), x1, Yv(rl.Y), Pal.Ink2, 1);
            foreach (var (part, k) in Short(rl.Label).Select((p, k) => (p, k)))
                s.Text(x1 + 6, Yv(rl.Y) + 4 + k * 12, part, 10.5, Pal.Ink2);
        }
        double band = (x1 - x0) / xs.Count, bw = Math.Min(24, band * 0.62);
        int every = xs.Count > 16 ? (int)Math.Ceiling(xs.Count / 14.0) : 1;
        for (int i = 0; i < xs.Count; i++)
        {
            double cx = x0 + band * (i + 0.5);
            string fill = highlight >= 0 && i != highlight ? Pal.Seq[4] : Pal.Cat[0];
            s.VBar(cx - bw / 2, Yv(0), Yv(v[i]), bw, fill);
            if (xs.Count <= 16) s.Text(cx, v[i] >= 0 ? Yv(v[i]) - 5 : Yv(v[i]) + 13, fmt(v[i]), 10.5, Pal.Ink2, "middle", halo: true);
            if (i % every == 0) s.Text(cx, bot + 16, xs[i], 11, Pal.Ink2, "middle");
        }
        s.Y = bot + 24;
        if (note != null) s.Note(note);
        return s.ToString();
    }

    /// <summary>One to four series over ordered x positions, 2-unit lines with ringed markers.</summary>
    public static string Lines(string title, string sub, IReadOnlyList<string> xs, IReadOnlyList<(string Name, double[] V)> series, Func<double, string> fmt, string yTitle, string? note = null, double? yLo = null, double? yHi = null, (double Y, string Label)? refLine = null, int[]? colors = null)
    {
        var s = new Svg(title, sub);
        var cols = series.Select((_, i) => Pal.Cat[colors?[i] ?? i]).ToList();
        if (series.Count > 1) s.Legend(series.Select(x => x.Name).ToList(), cols, true);
        var all = series.SelectMany(x => x.V).Where(x => !double.IsNaN(x)).ToList();
        if (refLine is { } r0) all.Add(r0.Y);
        var ticks = Svg.Ticks(yLo ?? Math.Min(0, all.Min()), yHi ?? all.Max());
        double lo = ticks[0], hi = ticks[^1];
        double x0 = 46, x1 = Svg.W - (refLine != null ? 84 : 10), top = s.Y + 26, ph = 190, bot = top + ph;
        double Yv(double val) => bot - (val - lo) / (hi - lo) * ph;
        s.Text(x0 - 40, s.Y + 6, yTitle, 11, Pal.Muted);
        foreach (var t in ticks)
        {
            s.Line(x0, Yv(t), x1, Yv(t), t == lo ? Pal.Axis : Pal.Grid);
            s.Text(x0 - 6, Yv(t) + 4, fmt(t), 11, Pal.Muted, "end");
        }
        double band = (x1 - x0) / xs.Count;
        double Xi(int i) => x0 + band * (i + 0.5);
        int every = xs.Count > 16 ? (int)Math.Ceiling(xs.Count / 14.0) : 1;
        for (int i = 0; i < xs.Count; i++)
            if (i % every == 0) s.Text(Xi(i), bot + 16, xs[i], 11, Pal.Ink2, "middle");
        if (refLine is { } rl)
        {
            s.Line(x0, Yv(rl.Y), x1, Yv(rl.Y), Pal.Ink2, 1);
            foreach (var (part, k) in Short(rl.Label).Select((p, k) => (p, k)))
                s.Text(x1 + 6, Yv(rl.Y) + 4 + k * 12, part, 10.5, Pal.Ink2);
        }
        for (int k = 0; k < series.Count; k++)
        {
            var v = series[k].V;
            var d = new System.Text.StringBuilder();
            bool pen = false;
            for (int i = 0; i < v.Length; i++)
            {
                if (double.IsNaN(v[i])) { pen = false; continue; }
                d.Append(pen ? "L" : "M").Append($"{Xi(i):0.##} {Yv(v[i]):0.##}");
                pen = true;
            }
            s.Path(d.ToString(), "none", cols[k], 2);
            for (int i = 0; i < v.Length; i++)
                if (!double.IsNaN(v[i])) s.Circle(Xi(i), Yv(v[i]), 3.5, cols[k]);
        }
        s.Y = bot + 24;
        if (note != null) s.Note(note);
        return s.ToString();
    }

    /// <summary>A grid of cells shaded on one blue ramp by value, the value printed in each cell.</summary>
    public static string Heat(string title, string sub, IReadOnlyList<string> rows, IReadOnlyList<string> cols, double[][] v, Func<double, string> fmt, string? note = null, string rowHead = "", string colHead = "")
    {
        var s = new Svg(title, sub);
        double lw = LabelWidth(rows.Append(rowHead)), x0 = lw + 8, cw = Math.Min(70, (Svg.W - x0) / cols.Count), ch = 22;
        double max = v.SelectMany(r => r).Where(x => !double.IsNaN(x)).DefaultIfEmpty(1).Max();
        if (colHead != "") { s.Text(x0, s.Y + 2, colHead, 11, Pal.Muted); s.Y += 14; }
        for (int c = 0; c < cols.Count; c++) s.Text(x0 + cw * (c + 0.5), s.Y + 10, cols[c], 11, Pal.Ink2, "middle");
        if (rowHead != "") s.Text(x0 - 8, s.Y + 10, rowHead, 11, Pal.Muted, "end");
        s.Y += 16;
        for (int r = 0; r < rows.Count; r++)
        {
            s.Text(x0 - 8, s.Y + ch - 7, rows[r], 12, Pal.Ink, "end");
            for (int c = 0; c < cols.Count; c++)
            {
                double val = v[r][c];
                if (double.IsNaN(val)) continue;
                int idx = (int)Math.Round(Math.Clamp(val / max, 0, 1) * (Pal.Seq.Length - 1));
                s.Rect(x0 + cw * c + 1, s.Y + 1, cw - 2, ch - 2, Pal.Seq[idx], 2);
                s.Text(x0 + cw * (c + 0.5), s.Y + ch - 7, fmt(val), 10.5, idx >= 7 ? "#ffffff" : Pal.Ink, "middle");
            }
            s.Y += ch;
        }
        s.Y += 6;
        if (note != null) s.Note(note);
        return s.ToString();
    }

    /// <summary>Ranges on one horizontal scale: a bar from the 10th to the 90th percentile, a dot at
    /// the median. A row whose Mid is NaN and Lo is NaN is a group heading; a row with only Lo and
    /// Hi (Mid NaN) is drawn as a plain range.</summary>
    public static string Ranges(string title, string sub, IReadOnlyList<(string Label, double Lo, double Mid, double Hi)> rows, Func<double, string> tick, string axisTitle, string? note = null, (double X, string Label)? refLine = null, bool medianText = true, IReadOnlyList<double>? customTicks = null)
    {
        var s = new Svg(title, sub);
        var vals = rows.SelectMany(r => new[] { r.Lo, r.Mid, r.Hi }).Where(x => !double.IsNaN(x)).ToList();
        if (refLine is { } r0) vals.Add(r0.X);
        var ticks = customTicks?.ToList() ?? Svg.Ticks(vals.Min(), vals.Max(), 7);
        double lo = ticks[0], hi = ticks[^1];
        if (refLine != null) s.Y += 12;
        double lw = LabelWidth(rows.Select(r => r.Label)), x0 = lw + 14, x1 = Svg.W - 56;
        double Xv(double val) => x0 + (val - lo) / (hi - lo) * (x1 - x0);
        double top = s.Y;
        var plot = new List<(double Y, (string Label, double Lo, double Mid, double Hi) Row)>();
        foreach (var row in rows)
        {
            if (double.IsNaN(row.Lo) && double.IsNaN(row.Mid)) { s.Y += 4; plot.Add((s.Y, row)); s.Y += 19; continue; }
            plot.Add((s.Y, row));
            s.Y += RowH;
        }
        double bot = s.Y;
        foreach (var t in ticks)
        {
            s.Line(Xv(t), top - 4, Xv(t), bot, Pal.Grid);
            s.Text(Xv(t), bot + 14, tick(t), 11, Pal.Muted, "middle");
        }
        if (refLine is { } rl)
        {
            s.Line(Xv(rl.X), top - 4, Xv(rl.X), bot, Pal.Ink2, 1);
            s.Text(Xv(rl.X), top - 7, rl.Label, 10.5, Pal.Ink2, "middle");
        }
        foreach (var (y, row) in plot)
        {
            if (double.IsNaN(row.Lo) && double.IsNaN(row.Mid)) { s.Text(0, y + 11, row.Label, 12, Pal.Ink, "start", 600); continue; }
            s.Text(x0 - 10, y + 12, row.Label, 12, Pal.Ink, "end");
            double a = Xv(row.Lo), c = Xv(row.Hi);
            s.Rect(a - 1, y + 4, Math.Max(2, c - a + 2), 9, Pal.Seq[3], 4.5);
            if (!double.IsNaN(row.Mid))
            {
                s.Circle(Xv(row.Mid), y + 8.5, 5, Pal.Seq[9]);
                if (medianText) s.Text(c + 8, y + 12.5, tick(row.Mid), 11, Pal.Ink2);
            }
        }
        s.Y = bot + 32;
        s.Text((x0 + x1) / 2, s.Y, axisTitle, 11, Pal.Muted, "middle");
        s.Y += 4;
        if (note != null) s.Note(note);
        return s.ToString();
    }
}
