// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Client.Feedback;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The in-game postbox's model (#4471, #4472): the player's status words, the merge of the inbox list with the local
/// memory and the offline spool, the attention count behind the number pill, and the local "open question" marks that
/// keep a question answerable after the reply window was closed.
/// </summary>
public sealed class FeedbackPostboxTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bbts_postbox_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // nothing was written, or the folder is held — the temp folder is swept anyway
        }
    }

    private static FeedbackReplyThread Thread(string id, string status, long created, params (string Author, bool Question, bool Seen)[] replies)
    {
        var t = new FeedbackReplyThread { ReportId = id, Title = "T " + id, Status = status, CreatedUnix = created };
        long rid = created * 10;
        foreach (var r in replies)
        {
            rid++;
            t.Replies.Add(new FeedbackReplyEntry { Id = rid, Author = r.Author, IsQuestion = r.Question, Seen = r.Seen, Text = "x" });
            if (r.Author == "dev" && !r.Seen)
            {
                t.UnseenIds.Add(rid);
            }
        }

        return t;
    }

    [Theory]
    [InlineData("new", PostboxState.Sent)]
    [InlineData("triaged", PostboxState.Read)]
    [InlineData("waiting_for_player", PostboxState.Read)]
    [InlineData("done", PostboxState.Done)]
    [InlineData("", PostboxState.Sent)]
    public void StateOf_MapsTheInboxStatus_WithoutAThread(string status, PostboxState expected)
        => Assert.Equal(expected, FeedbackPostbox.StateOf(status, Thread("r", status, 1)));

    [Fact]
    public void StateOf_AnOpenQuestionWinsOverAnyStatus_AndADevLineLiftsSent()
    {
        Assert.Equal(PostboxState.Question, FeedbackPostbox.StateOf("triaged", Thread("r", "triaged", 1, ("dev", true, true))));
        Assert.Equal(PostboxState.Read, FeedbackPostbox.StateOf("new", Thread("r", "new", 1, ("dev", false, false))));
        Assert.Equal(PostboxState.Answered,
            FeedbackPostbox.StateOf("player_replied", Thread("r", "player_replied", 1, ("dev", true, true), ("player", false, true))));
        Assert.Equal(PostboxState.Read,
            FeedbackPostbox.StateOf("player_replied", Thread("r", "player_replied", 1, ("dev", true, true), ("player", false, true), ("dev", false, false))));
    }

    [Fact]
    public void Build_MergesServerLocalAndQueued_NewestFirst()
    {
        var server = new[]
        {
            Thread("a", "done", 100),
            Thread("b", "triaged", 300, ("dev", true, false)),
        };
        server[0].Category = "texture";
        server[0].FixedInVersion = "2026.12.20";
        var local = new[]
        {
            new SentReport { Id = "a", Title = "local a", SentUnix = 100 },
            new SentReport { Id = "c", Title = "only local", SentUnix = 200 },
        };
        var queued = new[] { new QueuedReport("offline", 400) };

        var rows = FeedbackPostbox.Build(server, local, queued);

        Assert.Equal(new[] { "offline", "T b", "only local", "T a" }, rows.Select(r => r.Title).ToArray());
        Assert.Equal(PostboxState.Queued, rows[0].State);
        Assert.Equal(PostboxState.Question, rows[1].State);
        Assert.True(rows[1].CanAnswer);
        Assert.Equal(PostboxState.Sent, rows[2].State);
        Assert.Null(rows[2].Thread);
        Assert.Equal(PostboxKind.Texture, rows[3].Kind);
        Assert.True(rows[3].IsSubmission);
        Assert.Equal("ui.postbox.in_game_from", FeedbackPostbox.VersionLineKey(rows[3]));
        Assert.Equal(1, FeedbackPostbox.AttentionCount(rows)); // only b: an unread question
    }

    [Fact]
    public void Build_WithoutTheInboxList_ShowsRememberedReports_AndTheirOpenQuestions()
    {
        var local = new[]
        {
            new SentReport { Id = "a", Title = "plain", SentUnix = 100 },
            new SentReport { Id = "b", Title = "asked", SentUnix = 200, OpenQuestion = true },
        };

        var rows = FeedbackPostbox.Build(null, local, null);

        Assert.Equal(PostboxState.Question, rows[0].State);
        Assert.False(rows[0].CanAnswer); // no thread to answer from — the view says it needs the connection
        Assert.Equal(PostboxState.Sent, rows[1].State);
        Assert.Equal(1, FeedbackPostbox.AttentionCount(rows));
    }

    [Fact]
    public void OpenQuestionMarks_SurviveAReload_AndFollowTheInboxList()
    {
        string path = Path.Combine(_dir, "sent.json");
        var log = new SentReportsLog(path);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Assert.True(log.Record("a", "door", now));
        Assert.True(log.Record("b", "tree", now));

        Assert.True(log.SetOpenQuestion("a", true));
        Assert.False(log.SetOpenQuestion("a", true)); // unchanged → no write
        Assert.False(log.SetOpenQuestion("zzz", true)); // unknown id → nothing
        Assert.Equal(1, new SentReportsLog(path).OpenQuestionCount(now));

        // The inbox says a was answered (elsewhere) and b now has a question.
        var server = new[] { Thread("a", "player_replied", 1, ("dev", true, true), ("player", false, true)), Thread("b", "triaged", 2, ("dev", true, false)) };
        Assert.True(FeedbackPostbox.SyncOpenQuestions(log, server));
        var reloaded = new SentReportsLog(path).List(now);
        Assert.False(reloaded.Single(e => e.Id == "a").OpenQuestion);
        Assert.True(reloaded.Single(e => e.Id == "b").OpenQuestion);
    }

    [Fact]
    public void QueuedTitle_ReadsTheSpooledBody_Tolerantly()
    {
        Assert.Equal("Hat", FeedbackPostbox.QueuedTitle("{\"title\":\"Hat\",\"description\":\"d\"}"));
        Assert.Equal(string.Empty, FeedbackPostbox.QueuedTitle("not json"));
        Assert.Equal(string.Empty, FeedbackPostbox.QueuedTitle(null));
    }
}
