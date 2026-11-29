// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Security;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// The release-notes routes: the game's fetch of the "What's new?" feed (which also counts the game start), the fetch of
/// one community-language file, and the authorised upload that replaces a file. The two GETs are public content — no
/// key, CORS open (see <see cref="ReportHostApp"/>), revalidated by ETag.
/// </summary>
public static class ReportHostWhatsNewEndpoints
{
    private const string JsonType = "application/json; charset=utf-8";

    /// <summary>Maps this group's routes onto <paramref name="app"/>.</summary>
    public static void Map(WebApplication app, ReportHostRuntime runtime)
    {
        // The feed. A fetch that names its version (v) and platform (p) is one game start — counted on "200" and on
        // "not modified" alike, but at most StartCountPerMinute per client IP (above that the answer still comes). With
        // k=update it is an update restart instead, and ls carries the late length of an earlier session (CountStart).
        app.MapGet("/api/whatsnew", (HttpContext ctx) =>
        {
            if (runtime.WhatsNew.Get(WhatsNewStore.FeedName) is not { } file)
            {
                return Results.NotFound();
            }

            CountStart(ctx, runtime);
            return Serve(ctx, file);
        });

        app.MapGet("/api/whatsnew/lang/{code}", (HttpContext ctx, string code) =>
        {
            if (!WhatsNewStore.LanguageCodes.Contains(code, StringComparer.Ordinal)
                || runtime.WhatsNew.Get(code + ".json") is not { } file)
            {
                return Results.NotFound();
            }

            return Serve(ctx, file);
        });

        app.MapPut("/api/whatsnew/files/{name}", (HttpContext ctx, string name) => UploadAsync(ctx, runtime, name));
    }

    /// <summary>
    /// True when the request's <c>If-None-Match</c> names <paramref name="etag"/>: one of a comma-separated list, a weak
    /// <c>W/</c> form of it (a compressing proxy weakens the tag on the way out), or <c>*</c>.
    /// </summary>
    public static bool ETagMatches(string ifNoneMatch, string etag)
    {
        foreach (string part in ifNoneMatch.Split(','))
        {
            string tag = part.Trim();
            if (tag.StartsWith("W/", StringComparison.Ordinal))
            {
                tag = tag[2..];
            }

            if (tag == "*" || tag == etag)
            {
                return true;
            }
        }

        return false;
    }

    // One start of v on p — or, with k=update, one update restart (the start an in-app update causes; counted apart).
    // ls is the late length of an earlier session of the same install whose own report never arrived: booked on today
    // with late=1 while the playtime switch is on; anything but a positive integer is ignored. Both only when the
    // per-IP start limiter lets the request count.
    private static void CountStart(HttpContext ctx, ReportHostRuntime runtime)
    {
        string version = ctx.Request.Query["v"].ToString();
        string platform = ctx.Request.Query["p"].ToString();
        if (version.Length == 0 || platform.Length == 0)
        {
            return; // an old client, a browser, a script: answered, never counted
        }

        if (!runtime.StartCountLimiter.Allow(runtime.ClientIp(ctx), ReportHostRuntime.NowUnix()))
        {
            return;
        }

        if (ctx.Request.Query["k"].ToString() == "update")
        {
            runtime.StartCounts.RecordUpdateRestart(version, platform);
        }
        else
        {
            runtime.StartCounts.Record(version, platform);
        }

        if (runtime.Config.PlaytimeEnabled && StartCountStore.ParseSeconds(ctx.Request.Query["ls"].ToString()) is { } lateSeconds
            && lateSeconds >= 1)
        {
            runtime.StartCounts.RecordPlaytime(version, platform, lateSeconds, late: true);
        }
    }

    private static IResult Serve(HttpContext ctx, WhatsNewFile file)
    {
        ctx.Response.Headers.ETag = file.ETag;
        ctx.Response.Headers.CacheControl = "no-cache"; // always revalidate; the ETag makes that cheap
        if (ETagMatches(ctx.Request.Headers.IfNoneMatch.ToString(), file.ETag))
        {
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        return Results.Bytes(file.Bytes, JsonType);
    }

    // Replaces one file: the key first (403 — also while the upload is switched off), then the name (404), then the
    // content (400). The answer carries the new ETag, so the uploader can check what is served.
    private static async Task<IResult> UploadAsync(HttpContext ctx, ReportHostRuntime runtime, string name)
    {
        if (!BasicAuth.TokenEquals(ctx.Request.Headers["x-whatsnew-key"].ToString(), runtime.Config.WhatsNewKey))
        {
            return Results.Json(new { error = "forbidden" }, statusCode: StatusCodes.Status403Forbidden);
        }

        if (!WhatsNewStore.IsAllowedName(name))
        {
            return Results.NotFound();
        }

        using var body = new MemoryStream();
        await ctx.Request.Body.CopyToAsync(body, ctx.RequestAborted);
        byte[] bytes = body.ToArray();
        if (!WhatsNewStore.IsValid(name, bytes))
        {
            return Results.BadRequest(new { error = "invalid_file" });
        }

        var file = runtime.WhatsNew.Put(name, bytes, ReportHostRuntime.NowUnix());
        runtime.Log.LogInformation("Release-notes file {Name} replaced ({Bytes} bytes, ETag {ETag}).",
            ReportHostRuntime.LogSafe(name), bytes.Length, file.ETag);
        return Results.Json(new { ok = true, name, etag = file.ETag });
    }
}
