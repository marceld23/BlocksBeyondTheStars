// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace BlocksBeyondTheStars.Client.Feedback
{
    /// <summary>Where a report stands, in the player's words (#4471) — one status chip in the postbox.</summary>
    public enum PostboxState
    {
        /// <summary>Written offline and waiting in the spool for the next upload.</summary>
        Queued,

        /// <summary>The inbox has it; nobody looked yet (<c>new</c>).</summary>
        Sent,

        /// <summary>The developers looked at it (<c>triaged</c>, or a developer line without a question).</summary>
        Read,

        /// <summary>The newest entry is a developer question the player has not answered.</summary>
        Question,

        /// <summary>The player answered and the developers have not written since (<c>player_replied</c>).</summary>
        Answered,

        /// <summary>Finished (<c>done</c>) — with "fixed in" / "in the game from" when a version is set.</summary>
        Done,
    }

    /// <summary>What kind of thing a postbox entry is — the row's icon and the wording of its "done" line.</summary>
    public enum PostboxKind
    {
        Report,
        Texture,
        Ship,
        Structure,
        Avatar,
        Hud,
        Playtest,
    }

    /// <summary>A report still waiting in the offline spool: no inbox id yet, only what the player typed.</summary>
    public readonly struct QueuedReport
    {
        public QueuedReport(string title, long queuedUnix)
        {
            Title = title ?? string.Empty;
            QueuedUnix = queuedUnix;
        }

        public string Title { get; }

        public long QueuedUnix { get; }
    }

    /// <summary>One row of the postbox.</summary>
    public sealed class PostboxEntry
    {
        public string ReportId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public PostboxKind Kind { get; set; }
        public PostboxState State { get; set; }
        public string FixedInVersion { get; set; } = string.Empty;
        public long CreatedUnix { get; set; }

        /// <summary>The conversation, when the inbox list was available; null for an entry known only locally.</summary>
        public FeedbackReplyThread? Thread { get; set; }

        /// <summary>Developer lines the player has not seen yet (acknowledged when the entry is opened).</summary>
        public bool HasUnread => Thread != null && Thread.UnseenIds.Count > 0;

        /// <summary>Counts toward the number on the Feedback button and the tab: something new, or a question to answer.</summary>
        public bool NeedsAttention => HasUnread || State == PostboxState.Question;

        /// <summary>The answer box shows: the thread's newest entry is a developer question (same rule as the reply window).</summary>
        public bool CanAnswer => Thread != null && Thread.AwaitsAnswer;

        /// <summary>A texture, ship, structure, avatar or HUD frame sent in — "done" with a version means "in the game".</summary>
        public bool IsSubmission => Kind == PostboxKind.Texture || Kind == PostboxKind.Ship || Kind == PostboxKind.Structure
            || Kind == PostboxKind.Avatar || Kind == PostboxKind.Hud;
    }

    /// <summary>
    /// The in-game postbox's model (#4471, #4472): merges the inbox's list of own reports (<c>GET /api/replies/mine</c>)
    /// with what the install remembers (<see cref="SentReportsLog"/>) and what still waits offline
    /// (<see cref="FeedbackSpool"/>), maps the inbox status to the player's words, and keeps the local "open question"
    /// marks in step with the inbox. No Unity, no I/O beyond the log it is handed.
    /// </summary>
    public static class FeedbackPostbox
    {
        /// <summary>The kind of an inbox category; anything unknown (and the poll's empty category) is a report.</summary>
        public static PostboxKind KindOf(string? category) => (category ?? string.Empty) switch
        {
            "texture" => PostboxKind.Texture,
            "ship" => PostboxKind.Ship,
            "structure" => PostboxKind.Structure,
            "avatar" => PostboxKind.Avatar,
            "hud" => PostboxKind.Hud,
            "playtest" => PostboxKind.Playtest,
            _ => PostboxKind.Report,
        };

        /// <summary>
        /// The player's status for an inbox status and its thread. An open question wins over any status — derived from the
        /// thread, as the reply window does (#1369), so an operator's manual status change cannot hide it. A developer line
        /// lifts a report out of "sent" even when nobody set <c>triaged</c>; a developer answer after the player's reply
        /// reads as "read" again rather than "your answer is in".
        /// </summary>
        public static PostboxState StateOf(string? status, FeedbackReplyThread? thread)
        {
            if (thread != null && thread.AwaitsAnswer)
            {
                return PostboxState.Question;
            }

            bool hasDev = false;
            bool lastIsPlayer = false;
            if (thread != null && thread.Replies.Count > 0)
            {
                foreach (var r in thread.Replies)
                {
                    hasDev |= r.IsDev;
                }

                lastIsPlayer = !thread.Replies[thread.Replies.Count - 1].IsDev;
            }

            switch (status ?? string.Empty)
            {
                case "done":
                    return PostboxState.Done;
                case "player_replied":
                    return lastIsPlayer ? PostboxState.Answered : PostboxState.Read;
                case "triaged":
                case "waiting_for_player":
                    return PostboxState.Read;
                default:
                    return hasDev ? PostboxState.Read : PostboxState.Sent;
            }
        }

        /// <summary>
        /// The postbox rows, newest first. <paramref name="server"/> is the inbox list, or null when it could not be fetched
        /// (offline, an older inbox without the route, no API key) — then the remembered reports stand alone as "sent", or as
        /// "question" when the reply window left a question open. A remembered report the inbox list lacks is kept as
        /// "sent" too: the list is capped, and a report is better shown plainly than hidden.
        /// </summary>
        public static List<PostboxEntry> Build(IEnumerable<FeedbackReplyThread>? server, IEnumerable<SentReport>? local,
            IEnumerable<QueuedReport>? queued)
        {
            var entries = new List<PostboxEntry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (server != null)
            {
                foreach (var thread in server)
                {
                    if (thread == null || string.IsNullOrEmpty(thread.ReportId) || !seen.Add(thread.ReportId))
                    {
                        continue;
                    }

                    entries.Add(new PostboxEntry
                    {
                        ReportId = thread.ReportId,
                        Title = thread.Title,
                        Kind = KindOf(thread.Category),
                        State = StateOf(thread.Status, thread),
                        FixedInVersion = thread.FixedInVersion,
                        CreatedUnix = thread.CreatedUnix,
                        Thread = thread,
                    });
                }
            }

            if (local != null)
            {
                foreach (var sent in local)
                {
                    if (sent == null || string.IsNullOrEmpty(sent.Id) || !seen.Add(sent.Id))
                    {
                        continue;
                    }

                    entries.Add(new PostboxEntry
                    {
                        ReportId = sent.Id,
                        Title = sent.Title,
                        Kind = PostboxKind.Report,
                        State = sent.OpenQuestion ? PostboxState.Question : PostboxState.Sent,
                        CreatedUnix = sent.SentUnix,
                    });
                }
            }

            if (queued != null)
            {
                foreach (var q in queued)
                {
                    entries.Add(new PostboxEntry { Title = q.Title, State = PostboxState.Queued, CreatedUnix = q.QueuedUnix });
                }
            }

            entries.Sort((a, b) => b.CreatedUnix.CompareTo(a.CreatedUnix));
            return entries;
        }

        /// <summary>How many rows want the player's attention (new developer lines or an open question).</summary>
        public static int AttentionCount(IEnumerable<PostboxEntry>? entries)
        {
            int n = 0;
            if (entries != null)
            {
                foreach (var e in entries)
                {
                    if (e.NeedsAttention)
                    {
                        n++;
                    }
                }
            }

            return n;
        }

        /// <summary>
        /// Brings the local "open question" marks in line with the inbox list (#4472): a remembered report whose thread now
        /// awaits an answer is marked, one whose question was answered (here or on another device) is cleared. Returns true
        /// when the log changed.
        /// </summary>
        public static bool SyncOpenQuestions(SentReportsLog? log, IEnumerable<FeedbackReplyThread>? server)
        {
            if (log == null || server == null)
            {
                return false;
            }

            bool changed = false;
            foreach (var thread in server)
            {
                if (thread != null && !string.IsNullOrEmpty(thread.ReportId))
                {
                    changed |= log.SetOpenQuestion(thread.ReportId, thread.AwaitsAnswer);
                }
            }

            return changed;
        }

        /// <summary>The locale key of a status chip: <c>ui.postbox.state.queued</c> … <c>ui.postbox.state.done</c>.</summary>
        public static string StateKey(PostboxState state) => state switch
        {
            PostboxState.Queued => "ui.postbox.state.queued",
            PostboxState.Read => "ui.postbox.state.read",
            PostboxState.Question => "ui.postbox.state.question",
            PostboxState.Answered => "ui.postbox.state.answered",
            PostboxState.Done => "ui.postbox.state.done",
            _ => "ui.postbox.state.sent",
        };

        /// <summary>The locale key of a row's kind label (<c>ui.postbox.kind.*</c>).</summary>
        public static string KindKey(PostboxKind kind) => kind switch
        {
            PostboxKind.Texture => "ui.postbox.kind.texture",
            PostboxKind.Ship => "ui.postbox.kind.ship",
            PostboxKind.Structure => "ui.postbox.kind.structure",
            PostboxKind.Avatar => "ui.postbox.kind.avatar",
            PostboxKind.Hud => "ui.postbox.kind.hud",
            PostboxKind.Playtest => "ui.postbox.kind.playtest",
            _ => "ui.postbox.kind.report",
        };

        /// <summary>The "done" line's key with its <c>{0}</c> version, or empty without a version: "fixed in version {0}" for
        /// a report, "in the game from version {0}" for a submission.</summary>
        public static string VersionLineKey(PostboxEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.FixedInVersion))
            {
                return string.Empty;
            }

            return entry.IsSubmission ? "ui.postbox.in_game_from" : "ui.feedback.reply.fixed_in";
        }

        /// <summary>The title of a spooled report (the raw upload body), or empty when it cannot be read.</summary>
        public static string QueuedTitle(string? spoolJson)
        {
            if (string.IsNullOrWhiteSpace(spoolJson))
            {
                return string.Empty;
            }

            try
            {
                using var doc = JsonDocument.Parse(spoolJson);
                return doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String
                    ? t.GetString() ?? string.Empty
                    : string.Empty;
            }
            catch (JsonException)
            {
                return string.Empty;
            }
        }
    }
}
