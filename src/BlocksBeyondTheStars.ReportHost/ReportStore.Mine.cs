// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Feedback;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// The in-game postbox's query (#4470): every report one install sent, with its status and its whole reply thread —
/// what <c>GET /api/replies/mine</c> answers. Unlike the poll (<see cref="UnreadThreads"/>) it also lists reports
/// without an answer and threads the player has already read.
/// </summary>
public sealed partial class ReportStore
{
    /// <summary>Upper bound on the postbox list — the client remembers at most 50 sent reports as well.</summary>
    public const int MaxOwnReports = 50;

    /// <summary>
    /// The reports sent under <paramref name="replyKey"/>, newest first, each with its thread (oldest entry first). Left
    /// out on purpose: the <c>/bump</c> forward of an F1 report (<c>source = "server"</c>), which carries the same key
    /// since #1359 and would list every report twice, and crash reports, which get the install's key derived from their
    /// player id at ingest but were never written by the player. A malformed key reads nothing.
    /// </summary>
    public List<ReportThread> OwnReports(string replyKey, int limit = MaxOwnReports)
    {
        if (!FeedbackReplyKey.IsWellFormed(replyKey))
        {
            return new List<ReportThread>();
        }

        lock (_gate)
        {
            List<BugReportRecord> reports;
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = """
                    SELECT * FROM bugreport
                    WHERE reply_key = $key AND source <> 'server' AND category <> 'crash'
                    ORDER BY created_unix DESC, id DESC
                    LIMIT $limit;
                    """;
                cmd.Parameters.AddWithValue("$key", replyKey);
                cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, MaxOwnReports));
                reports = ReadAll(cmd);
            }

            return reports.Select(r => new ReportThread(r, ListRepliesLocked(r.Id))).ToList();
        }
    }
}
