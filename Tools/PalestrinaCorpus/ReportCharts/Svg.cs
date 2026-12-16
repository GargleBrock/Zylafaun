using System.Globalization;
using System.Text;

namespace ReportCharts;

/// <summary>The chart palette — the data-viz reference instance, light mode only (the report is
/// printed). Categorical hues are assigned in this fixed order and never cycled; the three voice
/// positions always take slots 1–3 (top blue, inner orange, bottom aqua), so a reader who learns
/// the colors once can read every chart.</summary>
static class Pal
{
    public const string Ink = "#0b0b0b", Ink2 = "#52514e", Muted = "#898781", Grid = "#e1e0d9", Axis = "#c3c2b7", Surface = "#ffffff";
    public static readonly string[] Cat = { "#2a78d6", "#eb6834", "#1baf7a", "#eda100", "#e87ba4", "#008300", "#6250d6", "#e34948" };
    /// <summary>Sequential blue, light to dark (steps 100 … 700).</summary>
    public static readonly string[] Seq = { "#cde2fb", "#b7d3f6", "#9ec5f4", "#86b6ef", "#6da7ec", "#5598e7", "#3987e5", "#2a78d6", "#256abf", "#1c5cab", "#184f95", "#104281", "#0d366b" };
    public static string OnFill(string fill) => fill == "#eda100" ? Ink : "#ffffff";
}

/// <summary>A minimal SVG writer for print charts: a 680-unit-wide canvas (the report's text column
/// is about 184 mm, so one unit is about 0.27 mm and 12-unit type prints near 9 pt).</summary>
sealed class Svg
{
    public const double W = 680;
    const string Font = "'Segoe UI', Calibri, Arial, sans-serif";
    readonly StringBuilder b = new();
    public double Y;                       // the layout cursor: everything above it is drawn
    readonly string title;

    public Svg(string title, string subtitle)
    {
        this.title = title;
        Y = 18;
        Text(0, Y, title, 15, Pal.Ink, "start", 600);
        Y += 6;
        foreach (var line in Wrap(subtitle, 12, W))
        {
            Y += 16;
            Text(0, Y, line, 12, Pal.Ink2);
        }
        Y += 14;
    }

    public static string F(double v, int digits = 1) => v.ToString("N" + digits, CultureInfo.InvariantCulture);
    public static string Pct(double v) => v.ToString("0.#", CultureInfo.InvariantCulture) + "%";
    static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    /// <summary>Estimated rendered width of a string in the chart face.</summary>
    public static double TextW(string s, double size) => s.Length * size * 0.55;

    public static IEnumerable<string> Wrap(string s, double size, double width)
    {
        int per = Math.Max(20, (int)(width / (size * 0.53)));
        var line = new StringBuilder();
        foreach (var word in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > per) { yield return line.ToString(); line.Clear(); }
            if (line.Length > 0) line.Append(' ');
            line.Append(word);
        }
        if (line.Length > 0) yield return line.ToString();
    }

    /// <summary>Text; with halo, a 3-unit surface-colored outline under the glyphs keeps a label
    /// legible where it crosses a gridline or a reference line.</summary>
    public void Text(double x, double y, string s, double size, string color, string anchor = "start", int weight = 400, bool halo = false) =>
        b.Append($"<text x=\"{N(x)}\" y=\"{N(y)}\" font-family=\"{Font}\" font-size=\"{N(size)}\" fill=\"{color}\" text-anchor=\"{anchor}\"{(weight != 400 ? $" font-weight=\"{weight}\"" : "")}{(halo ? $" stroke=\"{Pal.Surface}\" stroke-width=\"3\" stroke-linejoin=\"round\" paint-order=\"stroke\"" : "")}>{Esc(s)}</text>\n");

    public void Line(double x1, double y1, double x2, double y2, string color, double width = 1) =>
        b.Append($"<line x1=\"{N(x1)}\" y1=\"{N(y1)}\" x2=\"{N(x2)}\" y2=\"{N(y2)}\" stroke=\"{color}\" stroke-width=\"{N(width)}\"/>\n");

    public void Rect(double x, double y, double w, double h, string fill, double r = 0) =>
        b.Append($"<rect x=\"{N(x)}\" y=\"{N(y)}\" width=\"{N(Math.Max(0, w))}\" height=\"{N(Math.Max(0, h))}\" rx=\"{N(r)}\" fill=\"{fill}\"/>\n");

    public void Circle(double cx, double cy, double r, string fill) =>
        b.Append($"<circle cx=\"{N(cx)}\" cy=\"{N(cy)}\" r=\"{N(r)}\" fill=\"{fill}\" stroke=\"{Pal.Surface}\" stroke-width=\"2\"/>\n");

    public void Path(string d, string fill, string stroke = "none", double width = 0) =>
        b.Append($"<path d=\"{d}\" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{N(width)}\" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>\n");

    /// <summary>A horizontal bar growing right from x, square at the baseline, 4-unit round data end.</summary>
    public void HBar(double x, double y, double w, double h, string fill)
    {
        if (w <= 0.3) return;
        double r = Math.Min(4, Math.Min(w / 2, h / 2));
        Path($"M{N(x)} {N(y)}H{N(x + w - r)}Q{N(x + w)} {N(y)} {N(x + w)} {N(y + r)}V{N(y + h - r)}Q{N(x + w)} {N(y + h)} {N(x + w - r)} {N(y + h)}H{N(x)}Z", fill);
    }

    /// <summary>A vertical column from the baseline y0 to y1 (up or down), round at the data end.</summary>
    public void VBar(double x, double y0, double y1, double w, string fill)
    {
        double h = Math.Abs(y1 - y0);
        if (h <= 0.3) return;
        double r = Math.Min(4, Math.Min(w / 2, h / 2));
        if (y1 < y0)
            Path($"M{N(x)} {N(y0)}V{N(y1 + r)}Q{N(x)} {N(y1)} {N(x + r)} {N(y1)}H{N(x + w - r)}Q{N(x + w)} {N(y1)} {N(x + w)} {N(y1 + r)}V{N(y0)}Z", fill);
        else
            Path($"M{N(x)} {N(y0)}V{N(y1 - r)}Q{N(x)} {N(y1)} {N(x + r)} {N(y1)}H{N(x + w - r)}Q{N(x + w)} {N(y1)} {N(x + w)} {N(y1 - r)}V{N(y0)}Z", fill);
    }

    /// <summary>A legend row: a swatch beside each name, flowing onto further rows as needed.</summary>
    public void Legend(IReadOnlyList<string> names, IReadOnlyList<string> colors, bool lines = false)
    {
        double x = 0, y = Y + 2;
        for (int i = 0; i < names.Count; i++)
        {
            double w = 18 + TextW(names[i], 12) + 16;
            if (x > 0 && x + w > W) { x = 0; y += 20; }
            if (lines) { Line(x, y + 6, x + 12, y + 6, colors[i], 2.5); Circle(x + 6, y + 6, 3.5, colors[i]); }
            else Rect(x, y + 1, 11, 11, colors[i], 2);
            Text(x + 17, y + 11, names[i], 12, Pal.Ink2);
            x += w;
        }
        Y = y + 26;
    }

    public void Note(string s)
    {
        foreach (var line in Wrap(s, 11, W)) { Y += 15; Text(0, Y, line, 11, Pal.Muted); }
        Y += 4;
    }

    public override string ToString()
    {
        double h = Math.Ceiling(Y + 8);
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {N(W)} {N(h)}\" width=\"100%\" role=\"img\" aria-label=\"{Esc(title)}\">\n{b}</svg>";
    }

    /// <summary>Clean tick values over [lo, hi] (about five of them).</summary>
    public static List<double> Ticks(double lo, double hi, int target = 5)
    {
        if (hi <= lo) hi = lo + 1;
        double raw = (hi - lo) / target, mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double step = new[] { 1, 2, 5, 10 }.Select(m => m * mag).First(s => s >= raw * 0.999);
        var t = new List<double>();
        for (double v = Math.Floor(lo / step) * step; v <= hi + step * 0.001; v += step) t.Add(Math.Round(v, 10));
        if (t[^1] < hi - 1e-9) t.Add(t[^1] + step);
        return t;
    }
}
