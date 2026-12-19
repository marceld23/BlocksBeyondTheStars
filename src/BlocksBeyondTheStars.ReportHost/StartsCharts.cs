// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>One stacked series of a column chart: what the legend calls it and its fixed colour.</summary>
public sealed record ChartSeries(string Name, string Colour);

/// <summary>What <see cref="StartsCharts.StackedColumns"/> draws: one column per period (<paramref name="PeriodStarts"/>
/// holds each period's first day, <c>yyyy-MM-dd</c>, for the date labels), the <paramref name="Series"/> stacked bottom-up
/// in list order, each segment <paramref name="Value"/>(period index, series index). <paramref name="AxisLabel"/> prints
/// a value on the axis and on the busiest column; <paramref name="Tooltip"/> is the plain text of a period's tooltip.
/// With <paramref name="Shares"/> every column is scaled to its own total (0–100 %).</summary>
public sealed record StackedChart(
    string AriaLabel,
    IReadOnlyList<string> PeriodStarts,
    IReadOnlyList<ChartSeries> Series,
    Func<int, int, double> Value,
    Func<double, string> AxisLabel,
    Func<int, string> Tooltip,
    bool Shares = false);

/// <summary>
/// The charts of the start statistics, drawn on the server as inline SVG — no script, no font, no external file: the
/// starts per period as columns stacked by platform (or each period's platform shares), the share of each day's starts
/// on the newest release as a line, and the session charts of <c>StartsCharts.Sessions.cs</c>. Every column chart goes
/// through <see cref="StackedColumns"/>. The admin pages are dark only, so the platform colours are the dark steps of a
/// validated categorical palette (checked against the card surface <c>#141b33</c> for lightness band, chroma,
/// colour-vision separation and 3:1 contrast). Text always wears the page's text colours; identity comes from the legend
/// swatches beside it. Every column and every day of the line carries a native tooltip (<c>&lt;title&gt;</c>) over a hit
/// area the full width of its period, and the tables below the charts hold every value, so nothing is reachable by hover
/// alone.
/// </summary>
public static partial class StartsCharts
{
    /// <summary>One fixed colour per platform, in <see cref="StartCountStore.Platforms"/> order (never cycled).</summary>
    public static readonly IReadOnlyDictionary<string, string> PlatformColours = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["win"] = "#338ced",
        ["linux"] = "#e76624",
        ["mac"] = "#00a888",
        ["web"] = "#d28e05",
        ["glitch"] = "#e24d8b",
        ["other"] = "#0aac23",
    };

    /// <summary>What the page calls each platform.</summary>
    public static readonly IReadOnlyDictionary<string, string> PlatformNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["win"] = "Windows",
        ["linux"] = "Linux",
        ["mac"] = "macOS",
        ["web"] = "Browser",
        ["glitch"] = "glitch.fun",
        ["other"] = "Other",
    };

    /// <summary>The platforms as chart series, in <see cref="StartCountStore.Platforms"/> order (declared after the two
    /// tables it reads, so it is initialised after them).</summary>
    public static readonly IReadOnlyList<ChartSeries> PlatformSeries =
        StartCountStore.Platforms.Select(p => new ChartSeries(PlatformNames[p], PlatformColours[p])).ToList();

    private const string LineColour = "#338ced";
    private const string Surface = "#141b33";
    private const string Grid = "#26314f";
    private const string Axis = "#3a4670";
    private const string TextPrimary = "#dbe4ff";
    private const string TextSecondary = "#8ea0c9";

    private const double Width = 1000, Height = 260, Left = 52, Right = 16, Top = 18, Bottom = 28;
    private const double PlotW = Width - Left - Right, PlotH = Height - Top - Bottom;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The legend of the platform columns: a swatch and the name of every platform, in stack order.</summary>
    public static string Legend() => Legend(PlatformSeries, "platforms");

    /// <summary>The legend of a stacked column chart: a swatch and the name of every series, in stack order.</summary>
    public static string Legend(IReadOnlyList<ChartSeries> series, string label)
    {
        var sb = new StringBuilder($"<ul class='legend' aria-label='{ReportHostPages.E(label)}'>");
        foreach (var s in series)
        {
            sb.Append($"<li><span class='swatch' style='background:{s.Colour}'></span>{ReportHostPages.E(s.Name)}</li>");
        }

        return sb.Append("</ul>").ToString();
    }

    /// <summary>The starts of <paramref name="report"/>'s periods as columns stacked by platform (bottom = first) — or,
    /// with <see cref="StartsReport.Shares"/>, each period's platform shares.</summary>
    public static string StartColumns(StartsReport report)
    {
        var periods = report.Periods;
        long max = periods.Count == 0 ? 0 : periods.Max(p => report.OnPeriod(p));
        string when = report.Weekly ? "weekly" : "daily";
        string aria = report.Shares
            ? $"Share of the {when} game starts by platform, {periods.Count} {report.PeriodWord}s"
            : $"{(report.Weekly ? "Weekly" : "Daily")} game starts by platform, {periods.Count} {report.PeriodWord}s, highest {max.ToString("N0", Inv)}";
        return StackedColumns(new StackedChart(aria, FirstDays(periods), PlatformSeries,
            (i, s) => report.OnPeriod(periods[i], StartCountStore.Platforms[s]), v => v.ToString("N0", Inv),
            i => StartTooltip(report, periods[i]), report.Shares));
    }

    /// <summary>A stacked column chart: the grid, one column per period with a 2px surface gap between its segments and a
    /// rounded top, the date labels, the busiest column's total (not in the share view) and a hit area with the tooltip
    /// over every period.</summary>
    public static string StackedColumns(StackedChart chart)
    {
        int n = chart.PeriodStarts.Count;
        var totals = Enumerable.Range(0, n).Select(i => Enumerable.Range(0, chart.Series.Count).Sum(s => chart.Value(i, s))).ToList();
        int peak = 0;
        for (int i = 1; i < n; i++)
        {
            peak = totals[i] > totals[peak] ? i : peak;
        }

        double max = n == 0 ? 0 : totals[peak];
        var (top, step) = chart.Shares ? (1.0, 0.25) : NiceScale((long)Math.Ceiling(max));
        double band = PlotW / Math.Max(1, n);
        double barW = Math.Max(1, Math.Min(24, band * 0.7));
        double Y(double value) => Top + PlotH - (value / top * PlotH);

        var sb = new StringBuilder(SvgOpen(chart.AriaLabel));
        AppendYGrid(sb, top, step, chart.Shares ? Percent : chart.AxisLabel, Y);
        for (int i = 0; i < n; i++)
        {
            int period = i;
            double scale = !chart.Shares ? 1 : totals[i] > 0 ? 1 / totals[i] : 0;
            AppendStack(sb, chart.Series, s => chart.Value(period, s) * scale,
                Left + (i * band) + ((band - barW) / 2), barW, Y);
        }

        AppendBaseline(sb);
        AppendXLabels(sb, chart.PeriodStarts, band);
        if (!chart.Shares && max > 0)
        {
            AppendPeakLabel(sb, Left + (peak * band) + (band / 2), Y(max), chart.AxisLabel(max));
        }

        for (int i = 0; i < n; i++)
        {
            sb.Append($"<rect class='hit' x='{F(Left + (i * band))}' y='{F(Top)}' width='{F(band)}' height='{F(PlotH)}' fill='transparent'>" +
                      $"<title>{ReportHostPages.E(chart.Tooltip(i))}</title></rect>");
        }

        return sb.Append("</svg>").ToString();
    }

    /// <summary>The share of each day's starts on the newest release counted up to that day, 0–100 %.</summary>
    public static string NewestShareLine(StartsReport report)
    {
        var points = report.NewestShare;
        double band = PlotW / Math.Max(1, points.Count);
        double X(int i) => Left + (i * band) + (band / 2);
        double Y(double share) => Top + PlotH - (share * PlotH);

        var sb = new StringBuilder();
        sb.Append(SvgOpen("Share of each day's game starts on the newest version, 0 to 100 percent"));
        AppendYGrid(sb, 1.0, 0.25, v => (v * 100).ToString("0", Inv) + "%", Y);
        string line = LinePath(points, X, Y);
        if (line.Length > 0)
        {
            sb.Append($"<path d='{line}' fill='none' stroke='{LineColour}' stroke-width='2' stroke-linejoin='round' stroke-linecap='round'/>");
        }

        AppendBaseline(sb);
        AppendXLabels(sb, points.Select(p => p.Day).ToList(), band);

        int last = LastIndexWithShare(points);
        if (last >= 0)
        {
            double cx = X(last), cy = Y(points[last].Share!.Value);
            sb.Append($"<circle cx='{F(cx)}' cy='{F(cy)}' r='4' fill='{LineColour}' stroke='{Surface}' stroke-width='2'/>");
            string label = Percent(points[last].Share!.Value) + " on " + ReportHostPages.E(points[last].Version);
            sb.Append($"<text x='{F(Math.Min(cx, Width - Right))}' y='{F(Math.Max(Top + 10, cy - 10))}' text-anchor='{(cx > Left + 160 ? "end" : "start")}' fill='{TextPrimary}' font-size='12'>{label}</text>");
        }

        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            string tip = p.Share is { } s ? $"{p.Day}: {Percent(s)} of the starts on {ReportHostPages.E(p.Version)}" : $"{p.Day}: no starts";
            sb.Append($"<rect class='hit' x='{F(Left + (i * band))}' y='{F(Top)}' width='{F(band)}' height='{F(PlotH)}' fill='transparent'><title>{tip}</title></rect>");
        }

        return sb.Append("</svg>").ToString();
    }

    /// <summary>A share as the page prints it (<c>63%</c>).</summary>
    public static string Percent(double share) => (share * 100).ToString("0", Inv) + "%";

    /// <summary>A clean axis for values up to <paramref name="max"/>: the top of the scale and the tick step (1, 2 or 5
    /// times a power of ten, about four ticks).</summary>
    public static (double Top, double Step) NiceScale(long max)
    {
        if (max <= 0)
        {
            return (4, 1);
        }

        double raw = max / 4.0;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double step = new[] { 1.0, 2.0, 5.0, 10.0 }.Select(m => m * magnitude).First(s => s >= raw);
        step = Math.Max(1, step);
        return (Math.Ceiling(max / step) * step, step);
    }

    private static string SvgOpen(string label)
        => $"<svg class='chart' viewBox='0 0 {F(Width)} {F(Height)}' role='img' aria-label='{ReportHostPages.E(label)}' " +
           $"font-family='system-ui, sans-serif' preserveAspectRatio='xMidYMid meet'>";

    // One period's column: the series bottom-up, a 2px surface gap between segments, the top end rounded (4px), the
    // baseline end square.
    private static void AppendStack(StringBuilder sb, IReadOnlyList<ChartSeries> series, Func<int, double> value,
        double x, double w, Func<double, double> y)
    {
        double baseValue = 0;
        int last = Enumerable.Range(0, series.Count).LastOrDefault(s => value(s) > 0, -1);
        for (int s = 0; s < series.Count; s++)
        {
            double n = value(s);
            if (n <= 0)
            {
                continue;
            }

            double bottom = y(baseValue), top = y(baseValue + n);
            double gap = baseValue > 0 && bottom - top > 3 ? 2 : 0;
            double h = Math.Max(0.5, bottom - top - gap);
            string fill = series[s].Colour;
            sb.Append(s == last
                ? $"<path d='{TopRounded(x, top, w, h)}' fill='{fill}'/>"
                : $"<rect x='{F(x)}' y='{F(top)}' width='{F(w)}' height='{F(h)}' fill='{fill}'/>");
            baseValue += n;
        }
    }

    private static string TopRounded(double x, double y, double w, double h)
    {
        double r = Math.Min(4, Math.Min(w / 2, h));
        return $"M{F(x)},{F(y + h)} V{F(y + r)} Q{F(x)},{F(y)} {F(x + r)},{F(y)} H{F(x + w - r)} " +
               $"Q{F(x + w)},{F(y)} {F(x + w)},{F(y + r)} V{F(y + h)} Z";
    }

    private static void AppendYGrid(StringBuilder sb, double top, double step, Func<double, string> label, Func<double, double> y)
    {
        for (double v = step; v <= top + (step / 1000); v += step)
        {
            sb.Append($"<line x1='{F(Left)}' x2='{F(Width - Right)}' y1='{F(y(v))}' y2='{F(y(v))}' stroke='{Grid}' stroke-width='1'/>");
        }

        for (double v = 0; v <= top + (step / 1000); v += step)
        {
            sb.Append($"<text x='{F(Left - 8)}' y='{F(y(v) + 4)}' text-anchor='end' fill='{TextSecondary}' font-size='11' class='num'>{label(v)}</text>");
        }
    }

    private static void AppendBaseline(StringBuilder sb)
        => sb.Append($"<line x1='{F(Left)}' x2='{F(Width - Right)}' y1='{F(Top + PlotH)}' y2='{F(Top + PlotH)}' stroke='{Axis}' stroke-width='1'/>");

    // About seven date labels along the axis (MM-dd), always the first and the last day.
    private static void AppendXLabels(StringBuilder sb, IReadOnlyList<string> days, double band)
    {
        if (days.Count == 0)
        {
            return;
        }

        int every = Math.Max(1, (int)Math.Ceiling(days.Count / 7.0));
        for (int i = 0; i < days.Count; i++)
        {
            bool lastDay = i == days.Count - 1;
            if (i % every != 0 && !lastDay)
            {
                continue;
            }

            if (!lastDay && days.Count - 1 - i < every / 2.0)
            {
                continue; // too close to the last label, which is always drawn
            }

            double x = Left + (i * band) + (band / 2);
            string anchor = days.Count == 1 ? "middle" : i == 0 ? "start" : lastDay ? "end" : "middle";
            double ax = anchor == "start" ? Math.Max(Left, x - (band / 2)) : anchor == "end" ? Math.Min(Width - Right, x + (band / 2)) : x;
            sb.Append($"<text x='{F(ax)}' y='{F(Height - 8)}' text-anchor='{anchor}' fill='{TextSecondary}' font-size='11'>{days[i][5..]}</text>");
        }
    }

    // The one direct label of the columns: the busiest period's total on its cap (x = the column's centre, yTop = its cap).
    private static void AppendPeakLabel(StringBuilder sb, double x, double yTop, string label)
    {
        string anchor = x < Left + 40 ? "start" : x > Width - Right - 40 ? "end" : "middle";
        sb.Append($"<text x='{F(x)}' y='{F(Math.Max(Top - 4, yTop - 6))}' text-anchor='{anchor}' fill='{TextPrimary}' font-size='12' class='num'>" +
                  $"{ReportHostPages.E(label)}</text>");
    }

    // The first day of every period, for the date labels.
    private static List<string> FirstDays(IReadOnlyList<StartsPeriod> periods) => periods.Select(p => p.First).ToList();

    private static string StartTooltip(StartsReport report, StartsPeriod period)
    {
        long total = report.OnPeriod(period);
        var sb = new StringBuilder($"{period.Label}: {total.ToString("N0", Inv)} {(report.IsAdjusted ? "starts adjusted" : "starts")}");
        foreach (string p in StartCountStore.Platforms)
        {
            long n = report.OnPeriod(period, p);
            if (n > 0)
            {
                sb.Append($"\n{n.ToString("N0", Inv)}  {PlatformNames[p]}");
                if (report.Shares)
                {
                    sb.Append($" ({Percent((double)n / total)})");
                }
            }
        }

        return sb.ToString();
    }

    // The line, broken where a day has no starts (no share to draw).
    private static string LinePath(IReadOnlyList<StartsNewestShare> points, Func<int, double> x, Func<double, double> y)
    {
        var sb = new StringBuilder();
        bool open = false;
        for (int i = 0; i < points.Count; i++)
        {
            if (points[i].Share is not { } share)
            {
                open = false;
                continue;
            }

            sb.Append(open ? " L" : " M").Append(F(x(i))).Append(',').Append(F(y(share)));
            open = true;
        }

        return sb.ToString().Trim();
    }

    private static int LastIndexWithShare(IReadOnlyList<StartsNewestShare> points)
    {
        for (int i = points.Count - 1; i >= 0; i--)
        {
            if (points[i].Share != null)
            {
                return i;
            }
        }

        return -1;
    }

    private static string F(double v) => v.ToString("0.##", Inv);
}
