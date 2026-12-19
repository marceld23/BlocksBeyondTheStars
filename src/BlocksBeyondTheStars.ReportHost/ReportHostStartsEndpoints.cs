// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// The admin routes of the game-start statistics (Basic Auth like every <c>/admin</c> page): the page and its CSV export,
/// both for the range of the <c>days</c> query (7, 30, 90 or <c>all</c>; 30 by default); the page also takes
/// <c>updates=1</c> (update restarts added to the starts), <c>short=1|2|5|10</c> (sessions shorter than that many
/// minutes taken off the starts), <c>by=week</c> (the time charts and per-period tables in weeks) and
/// <c>view=share</c> (the platform chart as shares) — the CSV always carries the raw rows. Read only, so no CSRF form.
/// </summary>
public static class ReportHostStartsEndpoints
{
    /// <summary>Maps this group's routes onto <paramref name="app"/>.</summary>
    public static void Map(WebApplication app, ReportHostRuntime runtime)
    {
        app.MapGet("/admin/starts", (HttpContext ctx) =>
        {
            if (runtime.GuardAdmin(ctx) is { } denied)
            {
                return denied;
            }

            var report = Build(ctx, runtime);
            return Results.Content(ReportHostStartsPages.Page(report), "text/html; charset=utf-8");
        });

        app.MapGet("/admin/starts.csv", (HttpContext ctx) =>
        {
            if (runtime.GuardAdmin(ctx) is { } denied)
            {
                return denied;
            }

            var report = Build(ctx, runtime);
            byte[] csv = Encoding.UTF8.GetBytes(ReportHostStartsPages.Csv(report));
            return Results.File(csv, "text/csv; charset=utf-8", $"starts-{report.FromDay}-to-{report.ToDay}.csv");
        });
    }

    private static StartsReport Build(HttpContext ctx, ReportHostRuntime runtime)
    {
        var query = ctx.Request.Query;
        var view = new StartsView(
            StartsReport.ParseDays(query["days"].ToString()),
            StartsReport.ParseUpdates(query["updates"].ToString()),
            StartsReport.ParseShort(query["short"].ToString()),
            StartsReport.ParseWeekly(query["by"].ToString()),
            StartsReport.ParseShares(query["view"].ToString()));
        return StartsReport.BuildFor(runtime.StartCounts, runtime.WhatsNew, view);
    }
}
