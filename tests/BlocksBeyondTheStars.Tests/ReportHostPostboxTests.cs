// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.ReportHost;
using BlocksBeyondTheStars.Shared.Feedback;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The in-game postbox's list (#4470, <see cref="ReportStore.OwnReports"/> and <see cref="ReportApiJson.OwnReport"/>):
/// every report of one install, newest first, without the <c>/bump</c> half, crash rows or anything of another key — and
/// never the description, e-mail or reply key.
/// </summary>
public sealed class ReportHostPostboxTests : IDisposable
{
    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_rhp_" + Guid.NewGuid().ToString("N"));
    private readonly ReportStore _store;

    public ReportHostPostboxTests()
    {
        _store = new ReportStore(new ReportHostConfig(), System.IO.Path.Combine(_root, "reports.db"));
    }

    public void Dispose()
    {
        _store.Dispose();
        try
        {
            System.IO.Directory.Delete(_root, recursive: true);
        }
        catch (System.IO.IOException)
        {
        }
    }

    private static string Payload(string title, string replyKey, Dictionary<string, object?>? reportJson = null, string email = "")
        => JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["title"] = title,
            ["description"] = "Secret description " + title,
            ["email"] = email,
            ["gameVersion"] = "2026.12.19",
            ["playerId"] = "token-" + title,
            ["playerName"] = "Justus",
            ["platform"] = "WindowsPlayer",
            ["clientTimestamp"] = "2026-12-19T12:00:00Z",
            ["replyKey"] = replyKey,
            ["reportJson"] = reportJson ?? new Dictionary<string, object?> { ["scene"] = "planet" },
        });

    private string Add(string title, string replyKey, long createdUnix, Dictionary<string, object?>? reportJson = null, string email = "")
    {
        var parsed = ReportIngest.Parse(Payload(title, replyKey, reportJson, email), new ReportHostConfig(), out string error);
        Assert.True(parsed != null, error);
        return _store.Add(parsed!, createdUnix);
    }

    [Fact]
    public void OwnReports_ListsTheKeysReports_NewestFirst_WithoutBumpHalfCrashesOrForeignKeys()
    {
        string key = FeedbackReplyKey.Derive("install-a");
        string other = FeedbackReplyKey.Derive("install-b");
        string older = Add("Door eats hat", key, 1000);
        string newer = Add("Ship Blitz", key, 2000, new Dictionary<string, object?> { ["reportType"] = "ship-submission" });
        Add("Bump [world]: [feedback] Door eats hat", key, 1001, new Dictionary<string, object?> { ["source"] = "server" });
        Add("Crash", key, 1500, new Dictionary<string, object?> { ["source"] = "client", ["kind"] = "exception" });
        Add("Someone else", other, 3000);

        var own = _store.OwnReports(key);

        Assert.Equal(new[] { newer, older }, own.Select(t => t.Report.Id).ToArray());
        Assert.Equal("ship", own[0].Report.Category);
        Assert.Equal("feedback", own[1].Report.Category);
        Assert.Empty(_store.OwnReports("not-a-key"));
    }

    [Fact]
    public void OwnReports_CarriesReadThreads_AndTheJsonLeavesOutPrivateFields()
    {
        string key = FeedbackReplyKey.Derive("install-c");
        string id = Add("Snow in the village", key, 1000, email: "kid@example.org");
        long question = _store.AddDevReply(id, "Which planet?", isQuestion: true, nowUnix: 1100);
        Assert.Equal(1, _store.AckReplies(key, new[] { question }, 1200)); // read already — the poll would skip it now
        Assert.Empty(_store.UnreadThreads(key));

        var thread = _store.OwnReports(key).Single();
        string json = JsonSerializer.Serialize(ReportApiJson.OwnReport(thread));
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(id, root.GetProperty("reportId").GetString());
        Assert.Equal("feedback", root.GetProperty("category").GetString());
        Assert.Equal(BugReportStatus.WaitingForPlayer, root.GetProperty("status").GetString());
        var reply = root.GetProperty("replies").EnumerateArray().Single();
        Assert.True(reply.GetProperty("isQuestion").GetBoolean());
        Assert.Equal(0, root.GetProperty("unseenIds").GetArrayLength());
        Assert.DoesNotContain("Secret description", json, StringComparison.Ordinal);
        Assert.DoesNotContain("kid@example.org", json, StringComparison.Ordinal);
        Assert.DoesNotContain(key, json, StringComparison.Ordinal);
    }

    [Fact]
    public void OwnReports_IsCappedAtFifty()
    {
        string key = FeedbackReplyKey.Derive("install-d");
        for (int i = 0; i < ReportStore.MaxOwnReports + 5; i++)
        {
            Add("Report " + i, key, 1000 + i);
        }

        var own = _store.OwnReports(key, limit: 500);

        Assert.Equal(ReportStore.MaxOwnReports, own.Count);
        Assert.Equal("Report " + (ReportStore.MaxOwnReports + 4), own[0].Report.Title);
    }
}
