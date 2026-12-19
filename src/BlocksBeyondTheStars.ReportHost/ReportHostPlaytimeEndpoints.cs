// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// The direct session-length report: <c>POST /api/playtime?v=&lt;version&gt;&amp;p=&lt;platform&gt;&amp;s=&lt;seconds&gt;</c>
/// [<c>&amp;r=&lt;seconds already reported&gt;</c>], sent by the desktop game when it quits and by the browser game
/// (<c>navigator.sendBeacon</c>) when its page is hidden, while it is played and when it goes away. A report with
/// <c>r</c> of at least one second corrects the session the inbox already holds with <c>r</c> seconds instead of counting
/// a new one (<see cref="StartCountStore.CorrectPlaytime"/>, #4475); <c>r</c> equal to <c>s</c> books nothing. No key,
/// CORS open (see <see cref="ReportHostApp"/>), the body is never read. The length is booked on the day the session
/// started. Answers: <c>204</c> counted (or the playtime switch is off), <c>400</c> bad parameters (also an <c>r</c> that
/// is not an integer or is above <c>s</c>), <c>429</c> over the per-IP limit — the desktop game treats every 2xx and 4xx
/// as done and keeps its record only on a network error or a 5xx (it then sends the length late, with its next start).
/// </summary>
public static class ReportHostPlaytimeEndpoints
{
    /// <summary>Maps this group's routes onto <paramref name="app"/>.</summary>
    public static void Map(WebApplication app, ReportHostRuntime runtime)
    {
        app.MapPost("/api/playtime", (HttpContext ctx) => Report(ctx, runtime));
    }

    private static IResult Report(HttpContext ctx, ReportHostRuntime runtime)
    {
        string version = ctx.Request.Query["v"].ToString();
        string platform = ctx.Request.Query["p"].ToString();
        long? seconds = StartCountStore.ParseSeconds(ctx.Request.Query["s"].ToString());
        string sentPrevious = ctx.Request.Query["r"].ToString();
        long? previous = sentPrevious.Length == 0 ? 0 : StartCountStore.ParseSeconds(sentPrevious);
        if (version.Length == 0 || platform.Length == 0 || seconds is not { } length || length < 1
            || previous is not { } reported || reported > length)
        {
            return Results.BadRequest(new { error = "invalid_parameters" });
        }

        if (!runtime.Config.PlaytimeEnabled)
        {
            return Results.NoContent(); // switched off on this inbox: done for the game, nothing counted
        }

        if (!runtime.PlaytimeLimiter.Allow(runtime.ClientIp(ctx), ReportHostRuntime.NowUnix()))
        {
            return Results.Json(new { error = "rate_limited" }, statusCode: StatusCodes.Status429TooManyRequests);
        }

        runtime.StartCounts.CorrectPlaytime(version, platform, reported, length); // reported 0: a new session
        return Results.NoContent();
    }
}
