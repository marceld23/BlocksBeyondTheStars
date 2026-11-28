// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Net;
using System.Text;
using System.Text.Json;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// Server-rendered admin pages for triaging reports: a filterable list and a detail view with the
/// screenshot, status buttons and delete. Self-contained (inline CSS, plain form POSTs, no script) like
/// the WorldHost portal pages. Every player-controlled string is HTML-encoded — report content is
/// hostile input rendered in the operator's browser.
/// </summary>
public static class ReportHostPages
{
    public static string List(IReadOnlyList<BugReportRecord> items, Dictionary<string, int> counts, string? status, string? category)
    {
        var sb = new StringBuilder();
        int total = counts.Values.Sum();
        sb.Append($"<h1>Bug reports <span class='sub'>{total} total");
        foreach (var pair in counts.OrderBy(p => p.Key))
        {
            sb.Append($" · {E(pair.Key)} {pair.Value}");
        }

        sb.Append("</span></h1>");

        // Operators keep confusing the two inboxes — say explicitly what lands here vs. in the fleet admin (#379).
        sb.Append("<p class='hint'>This inbox receives in-game feedback (the F1/F2 dialog), crash reports, " +
                  "/bump snapshots and the players' submissions from the editors (texture, ship, structure, avatar, HUD frame). " +
                  "Player reports and the portal website's feedback form live in the fleet " +
                  "admin — <code>play.&lt;your domain&gt;/admin</code>. " +
                  "The tasks of the game's Test Pilot page are edited under <a href='/admin/playtests'>playtest tasks</a>; " +
                  "the game starts by platform and version are under <a href='/admin/starts'>Starts</a>.</p>");

        sb.Append("<form method='get' action='/admin' class='filters'>");
        sb.Append("<select name='status'><option value=''>all statuses</option>");
        foreach (var s in BugReportStatus.All)
        {
            sb.Append($"<option value='{s}'{(s == status ? " selected" : "")}>{s}</option>");
        }

        sb.Append("</select> <select name='category'><option value=''>all categories</option>");
        foreach (var c in new[] { "feedback", "crash", ReportIngest.PlaytestCategory }.Concat(ReportIngest.SubmissionCategories))
        {
            sb.Append($"<option value='{c}'{(c == category ? " selected" : "")}>{c}</option>");
        }

        sb.Append("</select> <button>Filter</button> ");
        // Same filters, exported as one JSON download (all matching, not just the page's 200).
        string exportQuery = $"status={Uri.EscapeDataString(status ?? string.Empty)}&category={Uri.EscapeDataString(category ?? string.Empty)}";
        sb.Append($"<a href='/admin/export?{exportQuery}'><button type='button'>Download JSON</button></a></form>");

        if (items.Count == 0)
        {
            sb.Append("<p class='hint'>No reports match.</p>");
        }
        else
        {
            var groups = GroupDuplicates(items);
            int duplicateRows = items.Count - groups.Count;
            if (duplicateRows > 0)
            {
                sb.Append($"<p class='hint'>{groups.Count} report(s) in {items.Count} rows — every in-game F1 report " +
                          "arrives twice (once straight from the client, once as the server's /bump snapshot). " +
                          "The pairs are shown as one row below; the read API still returns both.</p>");
            }

            sb.Append("<table><tr><th>When (UTC)</th><th>Category</th><th>Title</th><th>Player</th><th>Version</th><th>📷</th><th>Status</th></tr>");
            foreach (var group in groups)
            {
                // Show the cleanest title (the client-direct row carries what the player actually typed; the
                // server forward prefixes "Bump [world]: [feedback] …"), but link to the richest row — the one
                // with the screenshot and the /bump snapshot attached.
                var display = group.OrderBy(r => r.Title.Length).First();
                var primary = group.OrderByDescending(r => r.ScreenshotFile.Length > 0)
                                   .ThenByDescending(r => r.ReportJson.Length)
                                   .First();

                string when = DateTimeOffset.FromUnixTimeSeconds(primary.CreatedUnix).ToString("yyyy-MM-dd HH:mm");
                string cat = primary.Kind.Length > 0 ? $"{primary.Category}/{primary.Kind}" : primary.Category;
                sb.Append($"<tr><td>{when}</td><td>{E(cat)}</td>");
                sb.Append($"<td><a href='/admin/report/{primary.Id}'>{E(Shorten(display.Title.Length > 0 ? display.Title : display.Description, 70))}</a>");

                // The other rows of the pair stay reachable — they are separate records with their own status.
                foreach (var other in group.Where(r => r.Id != primary.Id))
                {
                    sb.Append($" <a class='dup' href='/admin/report/{other.Id}' title='duplicate row: {E(other.Source.Length > 0 ? other.Source : "client")}'>+1</a>");
                }

                sb.Append("</td>");
                sb.Append($"<td>{E(primary.PlayerName)}</td><td>{E(primary.GameVersion)}</td>");
                sb.Append($"<td>{(group.Any(r => r.ScreenshotFile.Length > 0) ? "📷" : "")}</td>");

                // If the pair was triaged apart, show that rather than pretending one status covers both.
                string statuses = string.Join("/", group.Select(r => r.Status).Distinct());
                sb.Append($"<td class='st-{primary.Status}'>{E(statuses)}</td></tr>");
            }

            sb.Append("</table>");
        }

        return Shell("Bug reports — Blocks Beyond the Stars", sb.ToString());
    }

    /// <summary>How far apart the two rows of one F1 report may be stamped. The client posts directly and the
    /// server forwards its /bump snapshot independently, so they land a moment apart — observed 0–2 s.</summary>
    public const long DuplicateWindowSeconds = 8;

    /// <summary>
    /// The half of a report pair that owns its conversation (#1378): the row whose reply key the player's game
    /// polls with. A row that carries a key owns its own thread. A key-less row (the server's /bump forward of a
    /// report filed before the reply channel — #1359 blanked its name-derived key on purpose) hands over to its
    /// paired half when that one has a key, so the detail page shows the pair's one thread whichever half the
    /// operator opened, and an answer typed there is never stored where no game can read it. Without a keyed
    /// partner the row stays its own owner (and the page says nothing can reach the player).
    /// <para>
    /// Since #1359 the game server forwards the client's key with its <c>/bump</c> snapshot, so BOTH halves of a
    /// current report carry the same key — and "a keyed row owns itself" split the pair into two threads: the
    /// list links the <c>/bump</c> half as primary, so an answer typed there landed on that half while an answer
    /// posted on the client row (API scripts) was invisible from it (#1642). A pair keyed alike now hands over to
    /// its client-direct half from either side, the way the key-less legacy pair always did.
    /// </para>
    /// </summary>
    /// <param name="candidates">Rows stamped within <see cref="DuplicateWindowSeconds"/> of <paramref name="r"/>
    /// (see <c>ReportStore.Around</c>); <paramref name="r"/> itself may be among them.</param>
    public static BugReportRecord ThreadOwner(BugReportRecord r, IReadOnlyList<BugReportRecord> candidates)
    {
        if (r.ReplyKey.Length > 0)
        {
            if (r.Source.Length == 0)
            {
                return r; // the client-direct half owns its own thread
            }

            // A keyed server forward: its client-direct twin (same key, same report) owns the conversation (#1642).
            foreach (var c in candidates)
            {
                if (c.Id != r.Id && c.Source.Length == 0 && c.ReplyKey == r.ReplyKey && IsSameReport(r, c))
                {
                    return c;
                }
            }

            return r;
        }

        BugReportRecord? owner = null;
        foreach (var c in candidates)
        {
            if (c.Id == r.Id || c.ReplyKey.Length == 0 || !IsSameReport(r, c))
            {
                continue;
            }

            // Prefer the client-direct half — the one that always carries the install's own key.
            if (owner == null || (owner.Source.Length > 0 && c.Source.Length == 0))
            {
                owner = c;
            }
        }

        return owner ?? r;
    }

    /// <summary>
    /// Every row of the report pair <paramref name="r"/> belongs to — <paramref name="r"/> first, then each
    /// candidate the pairing rule (<see cref="GroupDuplicates"/>) accepts. This is what an operator action
    /// works on (#1380): status changes and deletes apply to the whole pair, because the list shows the pair
    /// as ONE report and an action on one row would otherwise leave the other half behind as a lone row
    /// (still <c>new</c>, or surviving a delete under the server's <c>Bump [world]: …</c> title).
    /// </summary>
    /// <param name="candidates">Rows stamped within <see cref="DuplicateWindowSeconds"/> of <paramref name="r"/>
    /// (see <c>ReportStore.Around</c>); <paramref name="r"/> itself may be among them.</param>
    public static List<BugReportRecord> PairOf(BugReportRecord r, IReadOnlyList<BugReportRecord> candidates)
    {
        var pair = new List<BugReportRecord> { r };
        foreach (var c in candidates)
        {
            if (c.Id != r.Id && IsSameReport(r, c))
            {
                pair.Add(c);
            }
        }

        return pair;
    }

    /// <summary>
    /// Collapses the two database rows that one in-game F1 report produces into a single group.
    /// <para>
    /// Pressing F1 fires two independent uploads by design (see the ReportHost docs): the client posts to
    /// /api/bugreport itself, so feedback arrives even from someone else's dedicated server, AND the game server
    /// forwards the rich /bump snapshot to the same inbox. Both paths were built when only one of them reached
    /// the inbox; since singleplayer got a crash-upload sink they both do, and the list double-counted every
    /// report. Grouping happens at RENDER time only — ingest still stores both rows (it must never drop a player
    /// report) and the read API still returns both.
    /// </para>
    /// Rows pair up when they were stamped within <see cref="DuplicateWindowSeconds"/> of each other, belong to
    /// the same reporter and one description contains the other: the server forward wraps the player's text as
    /// <c>[feedback] &lt;title&gt; — &lt;description&gt;</c>, so the client row's text is a substring of it.
    /// "Same reporter" is NOT the player id (#1359): the client row carries the install token, the server
    /// forward the player name, so the two halves never agreed on it and nothing ever paired. It is the reply
    /// key when both halves carry one (a #1359 client passes the same key through <c>/bump</c>), and the player
    /// name otherwise (older client or server builds).
    /// </summary>
    public static List<List<BugReportRecord>> GroupDuplicates(IReadOnlyList<BugReportRecord> items)
    {
        var groups = new List<List<BugReportRecord>>();
        var taken = new bool[items.Count];

        for (int i = 0; i < items.Count; i++)
        {
            if (taken[i])
            {
                continue;
            }

            var group = new List<BugReportRecord> { items[i] };
            taken[i] = true;

            for (int j = i + 1; j < items.Count; j++)
            {
                if (!taken[j] && IsSameReport(items[i], items[j]))
                {
                    group.Add(items[j]);
                    taken[j] = true;
                }
            }

            groups.Add(group);
        }

        return groups;
    }

    private static bool IsSameReport(BugReportRecord a, BugReportRecord b)
    {
        if (Math.Abs(a.CreatedUnix - b.CreatedUnix) > DuplicateWindowSeconds)
        {
            return false;
        }

        // Only the two halves of ONE report pair up — never a client report with an unrelated crash, and never
        // two rows from different players/builds that happen to collide in time.
        if (!SameBucket(a, b) || a.GameVersion != b.GameVersion || !SameReporter(a, b))
        {
            return false;
        }

        string da = Normalize(a.Description);
        string db = Normalize(b.Description);
        if (da.Length == 0 || db.Length == 0)
        {
            return false; // nothing to compare — keep them apart rather than guess
        }

        return da.Contains(db, StringComparison.Ordinal) || db.Contains(da, StringComparison.Ordinal);
    }

    /// <summary>
    /// Whether two rows can be the halves of one report by their category. Normally the categories are equal. The one
    /// exception is a playtest report sent from inside a world: the client's own row is filed under
    /// <see cref="ReportIngest.PlaytestCategory"/>, while the server's forward of the same moment — the rich /bump
    /// snapshot — arrives as plain feedback with <c>source: "server"</c>. Without this the pair would stay apart and
    /// an operator action ("confirm") would reach only one half.
    /// </summary>
    private static bool SameBucket(BugReportRecord a, BugReportRecord b)
    {
        if (a.Category == b.Category)
        {
            return true;
        }

        return IsPlaytestWithItsSnapshot(a, b) || IsPlaytestWithItsSnapshot(b, a);
    }

    private static bool IsPlaytestWithItsSnapshot(BugReportRecord playtest, BugReportRecord snapshot)
        => playtest.Category == ReportIngest.PlaytestCategory && playtest.Source != "server"
           && snapshot.Category == "feedback" && snapshot.Source == "server";

    /// <summary>Whether two rows come from the same reporter — by reply key when both carry one (exact: two
    /// installs never share a key), by player name otherwise. Never by player id, which the two halves of one
    /// report do not share (install token vs. player name, #1359).</summary>
    private static bool SameReporter(BugReportRecord a, BugReportRecord b)
    {
        if (a.ReplyKey.Length > 0 && b.ReplyKey.Length > 0)
        {
            return a.ReplyKey == b.ReplyKey;
        }

        return a.PlayerName.Length > 0 && a.PlayerName == b.PlayerName;
    }

    /// <summary>Collapses whitespace so the two wordings compare cleanly.</summary>
    private static string Normalize(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Where a report's reply key came from — decides what the detail page promises about reaching
    /// the player (#1369).</summary>
    public enum ReplyKeyOrigin
    {
        /// <summary>No key: nothing written here can reach anyone.</summary>
        None,

        /// <summary>The client sent the key with the report — the key it polls with.</summary>
        SentByClient,

        /// <summary>Derived from the stored player id at ingest/back-fill (report filed before the reply
        /// channel). A desktop / play.* install polls with the same value; a glitch.fun arcade install does
        /// NOT (it hashes its Glitch install id, the player id there was the browser-local token).</summary>
        DerivedFromPlayerId,
    }

    /// <summary>Classifies <paramref name="r"/>'s reply key. "Sent by the client" means the stored payload
    /// carries a <c>replyKey</c> node — the only way a key other than the player-id derivation gets in.</summary>
    public static ReplyKeyOrigin KeyOrigin(BugReportRecord r)
    {
        if (r.ReplyKey.Length == 0)
        {
            return ReplyKeyOrigin.None;
        }

        try
        {
            using var doc = JsonDocument.Parse(r.ReportJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("replyKey", out var sent)
                && sent.ValueKind == JsonValueKind.String
                && sent.GetString() == r.ReplyKey)
            {
                return ReplyKeyOrigin.SentByClient;
            }
        }
        catch (JsonException)
        {
            // unreadable payload — fall through to the derivation check
        }

        return r.ReplyKey == BlocksBeyondTheStars.Shared.Feedback.FeedbackReplyKey.Derive(r.PlayerId)
            ? ReplyKeyOrigin.DerivedFromPlayerId
            : ReplyKeyOrigin.SentByClient; // passed through a /bump forward (#1359) — the client's own key
    }

    /// <summary>The Unity platform string of every browser build (play.* and the glitch.fun arcade alike).</summary>
    private const string WebGlPlatform = "WebGLPlayer";

    /// <param name="threadOwner">The half of the pair that owns the conversation (<see cref="ThreadOwner"/>);
    /// <paramref name="replies"/> are ITS replies. Null or <paramref name="r"/> itself = the row owns its thread.</param>
    /// <param name="pair">The rows the status buttons and delete act on (<see cref="PairOf"/>, #1380) — the
    /// page says so when there is more than one. Null = <paramref name="r"/> alone.</param>
    /// <param name="readAttachment">Loads an attachment's bytes, so the card of a submitted creation can list the free
    /// text inside it (#3262). Null = the card lists the files only.</param>
    /// <param name="extraCard">Ready-made HTML of one more card, shown after the submission card — the playtest
    /// report's review card (<see cref="ReportHostPlaytestPages.ReportCard"/>). Empty = none.</param>
    public static string Detail(BugReportRecord r, IReadOnlyList<ReplyRecord>? replies = null, AdminCsrf? csrf = null, BugReportRecord? threadOwner = null, IReadOnlyList<BugReportRecord>? pair = null, IReadOnlyList<AttachmentRecord>? attachments = null,
        Func<AttachmentRecord, byte[]?>? readAttachment = null, string extraCard = "")
    {
        attachments ??= Array.Empty<AttachmentRecord>();
        replies ??= Array.Empty<ReplyRecord>();
        threadOwner ??= r;
        var partners = pair?.Where(p => p.Id != r.Id).ToList() ?? new List<BugReportRecord>();
        string csrfField = csrf?.HiddenField() ?? string.Empty;
        var sb = new StringBuilder();
        string when = DateTimeOffset.FromUnixTimeSeconds(r.CreatedUnix).ToString("yyyy-MM-dd HH:mm:ss");
        sb.Append($"<p><a href='/admin'>&larr; back to list</a></p>");
        sb.Append($"<h1>{E(r.Title.Length > 0 ? r.Title : "(no title)")}</h1>");
        sb.Append($"<p class='sub'>{when} UTC · <b class='st-{r.Status}'>{E(r.Status)}</b> · {E(r.Category)}{(r.Kind.Length > 0 ? "/" + E(r.Kind) : "")}{(r.Source.Length > 0 ? " · source " + E(r.Source) : "")}</p>");

        sb.Append("<div class='card'><h2>Description</h2><pre>").Append(E(r.Description)).Append("</pre></div>");

        sb.Append("<div class='card'><h2>Meta</h2><table class='meta'>");
        AppendRow(sb, "Player", $"{r.PlayerName} ({r.PlayerId})");
        AppendRow(sb, "E-mail", r.Email);
        AppendRow(sb, "Version", $"{r.GameVersion} {r.BuildNumber}".Trim());
        AppendRow(sb, "Platform", r.Platform);
        string world = WorldLine(r.ReportJson);
        if (world.Length > 0)
        {
            AppendRow(sb, "World", world); // #4080: which save, beside its seed — without scrolling the raw JSON
        }

        AppendRow(sb, "Session", r.SessionId);
        AppendRow(sb, "Client time", r.ClientTimestamp);
        AppendRow(sb, "Report id", r.Id);
        if (partners.Count > 0)
        {
            // The other half of the pair (#1380): the list shows the two as one report, and the buttons below
            // act on both — name the partner so the operator can see what "both rows" means.
            sb.Append("<tr><th>Paired row</th><td>");
            sb.Append(string.Join(" · ", partners.Select(p =>
                $"<a href='/admin/report/{p.Id}'>{(p.Source.Length > 0 ? E(p.Source) : "client")} row</a> " +
                $"<span class='sub'>({E(p.Status)}{(p.ScreenshotFile.Length > 0 ? ", 📷" : "")})</span>")));
            sb.Append("</td></tr>");
        }

        sb.Append("</table></div>");

        // A submission (#1966 texture, #3262 ship / structure / avatar): its own review card. The preview of a creation
        // rides in the screenshot field — the card shows it, so the plain screenshot card is skipped for those.
        sb.Append(SubmissionCard.Render(r, attachments, readAttachment));
        sb.Append(extraCard);
        bool creation = ReportIngest.IsSubmission(r.Category) && r.Category != ReportIngest.TextureCategory;
        if (r.ScreenshotFile.Length > 0 && !creation)
        {
            sb.Append($"<div class='card'><h2>Screenshot</h2><a href='/admin/report/{r.Id}/screenshot'><img src='/admin/report/{r.Id}/screenshot' alt='screenshot'></a></div>");
        }

        sb.Append("<div class='card'><h2>Report JSON</h2><pre>").Append(E(Pretty(r.ReportJson))).Append("</pre></div>");

        // Reply thread (#1327): what the player sees in the game, plus the form to add to it. Only reports
        // that carry a reply key can reach a player (server crash reports have none).
        sb.Append("<div class='card'><h2>Conversation with the player</h2>");
        bool viaPartner = threadOwner.Id != r.Id;
        if (viaPartner)
        {
            // The screenshot half of a pair (#1378, #1642): the thread lives on the client-direct row — say so,
            // and let the form below write there. A pre-reply-channel half has a blank key of its own; a current
            // one carries the same key as its twin, so both halves reach the same game.
            string why = r.ReplyKey.Length == 0
                ? "This row's own reply key is blank; the conversation lives on the paired "
                : "Both halves of this report carry the player's key; the conversation lives on the paired ";
            sb.Append($"<p class='hint'>{why}" +
                      $"<a href='/admin/report/{threadOwner.Id}'>{(threadOwner.Source.Length > 0 ? E(threadOwner.Source) : "client")} row</a> " +
                      "— the half whose key the player's game polls with. What you write below is stored there.</p>");
        }

        var origin = KeyOrigin(threadOwner);
        if (origin == ReplyKeyOrigin.None)
        {
            sb.Append("<p class='hint'>This report carries no reply key (no player id) — nothing you write here can reach a player.</p>");
        }
        else if (origin == ReplyKeyOrigin.DerivedFromPlayerId && threadOwner.Platform == WebGlPlatform)
        {
            // A browser report from before the reply channel: the key was derived from the browser-local
            // token, which the glitch.fun arcade never polls with (#1369) — only a play.* install would.
            sb.Append("<p class='hint'><b>No in-game reply possible (probably).</b> This browser report was filed before the reply channel " +
                      "existed, so its reply key was derived from the browser-local player id. A glitch.fun arcade install polls with a " +
                      "different key (its Glitch install id) and will never see an answer written here — reach the reporter through the " +
                      "old channel instead. Only a play.* install would match this key.</p>");
        }
        else if (origin == ReplyKeyOrigin.DerivedFromPlayerId)
        {
            sb.Append("<p class='hint'>Reply key derived from the player id (report filed before the reply channel). A desktop install " +
                      "matches it once the player runs a build with the in-game reply inbox; if the answer never turns <i>read</i>, use the old channel.</p>");
        }

        if (origin != ReplyKeyOrigin.None && replies.Count == 0)
        {
            sb.Append("<p class='hint'>No replies yet. An answer shows up in the player's game on their next start (or within ~10 minutes while playing); " +
                      "a <b>question</b> also lets them answer from inside the game.</p>");
        }

        foreach (var reply in replies)
        {
            string who = reply.Author == ReplyRecord.AuthorDev ? (reply.IsQuestion ? "You asked" : "You") : "Player";
            string stamp = DateTimeOffset.FromUnixTimeSeconds(reply.CreatedUnix).ToString("yyyy-MM-dd HH:mm");
            string seen = reply.Author == ReplyRecord.AuthorDev ? (reply.SeenUnix > 0 ? " · read" : " · unread") : string.Empty;
            // A thread that was split before #1642 (answered on the /bump half) is shown merged; name the half
            // an entry lives on when it is not the owner's, so the operator can tell why it sits here.
            string stored = reply.ReportId != threadOwner.Id
                ? $" · stored on the <a href='/admin/report/{E(reply.ReportId)}'>paired row</a>"
                : string.Empty;
            sb.Append($"<div class='reply reply-{E(reply.Author)}'><div class='sub'>{who} · {stamp} UTC{seen}{stored}</div><pre>{E(reply.Text)}</pre></div>");
        }

        if (threadOwner.FixedInVersion.Length > 0)
        {
            sb.Append($"<p class='sub'>Fixed in version: <b>{E(threadOwner.FixedInVersion)}</b> (shown to the player with the thread)</p>");
        }

        // The form posts to THIS row's route; the route resolves the owner the same way (#1378), so a reply
        // typed on either half lands on the keyed one and the redirect returns here.
        sb.Append($"<form method='post' action='/admin/report/{r.Id}/reply' class='replyform'>{csrfField}");
        sb.Append("<textarea name='text' rows='4' maxlength='5000' placeholder='Answer, or a follow-up question. Never ask for personal data — the audience includes children.'></textarea>");
        sb.Append("<label><input type='checkbox' name='question' value='1'> this is a question (status → waiting_for_player; the player can answer in-game)</label>");
        sb.Append($"<label>fixed in version <input type='text' name='fixed_in_version' value='{E(threadOwner.FixedInVersion)}' placeholder='e.g. 2026.8.23' size='14'></label>");
        sb.Append("<button>send to player</button></form></div>");

        // Status and delete act on the whole pair (#1380) — the buttons say so, and a status the partner
        // already has still counts as "not yet set" when this row lacks it.
        string bothRows = partners.Count > 0 ? " (both rows)" : string.Empty;
        string confirmText = partners.Count > 0 ? "Delete this report and its paired row permanently?" : "Delete this report permanently?";
        sb.Append("<div class='card actions'>");
        foreach (var s in BugReportStatus.All)
        {
            bool already = s == r.Status && partners.All(p => p.Status == s);
            sb.Append($"<form method='post' action='/admin/report/{r.Id}/status'>{csrfField}<input type='hidden' name='status' value='{s}'><button{(already ? " disabled" : "")}>mark {s}{bothRows}</button></form>");
        }

        sb.Append($"<form method='post' action='/admin/report/{r.Id}/delete' onsubmit=\"return confirm('{confirmText}')\">{csrfField}<button class='danger'>delete{bothRows}</button></form>");
        sb.Append("</div>");

        return Shell($"Report {r.Id[..8]} — Blocks Beyond the Stars", sb.ToString());
    }

    private static void AppendRow(StringBuilder sb, string label, string value)
        => sb.Append($"<tr><th>{label}</th><td>{E(value)}</td></tr>");

    /// <summary>#4080: the world a report came from, as one Meta line — "name · seed n". The client's reports carry
    /// <c>reportJson.worldName</c>/<c>worldSeed</c> (an F1 report from a world, a client crash report while one is joined),
    /// a server crash report <c>world</c>/<c>seed</c>. Empty when the payload names neither (a menu report, an older client)
    /// or does not parse — the row is then left out.</summary>
    public static string WorldLine(string payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("reportJson", out var rj) || rj.ValueKind != JsonValueKind.Object)
            {
                return string.Empty;
            }

            string name = StringOf(rj, "worldName") ?? StringOf(rj, "world") ?? string.Empty;
            long? seed = LongOf(rj, "worldSeed") ?? LongOf(rj, "seed");
            if (seed == 0L)
            {
                seed = null; // the F1 report's "no world" placeholder
            }

            string seedText = seed is long s ? "seed " + s.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
            return name.Length > 0 && seedText.Length > 0 ? name + " · " + seedText : name + seedText;
        }
        catch (JsonException)
        {
            return string.Empty;
        }

        static string? StringOf(JsonElement o, string key)
            => o.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } text ? text : null;

        static long? LongOf(JsonElement o, string key)
            => o.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out long n) ? n : null;
    }

    private static string Pretty(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static string Shorten(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    /// <summary>HTML-encodes a stored string — every page of the inbox goes through it.</summary>
    internal static string E(string s) => WebUtility.HtmlEncode(s);

    /// <summary>The page frame (head, styles) every admin page shares.</summary>
    internal static string Shell(string title, string body) => $@"<!doctype html>
<html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'>
<meta name='robots' content='noindex'><title>{E(title)}</title>
<style>
 body {{ background:#0b1020; color:#dbe4ff; font:15px/1.5 system-ui, sans-serif; margin:0 auto; max-width:1080px; padding:1.2rem; }}
 a {{ color:#7fb4ff; }}
 h1 {{ font-size:1.4rem; }} h2 {{ font-size:1.05rem; margin:.2rem 0 .5rem; color:#9fb6e8; }}
 .sub {{ color:#8ea0c9; font-size:.85rem; font-weight:normal; }}
 .hint {{ color:#8ea0c9; }}
 .card {{ background:#141b33; border:1px solid #26314f; border-radius:8px; padding: .8rem 1rem; margin:.8rem 0; }}
 table {{ border-collapse:collapse; width:100%; }}
 th, td {{ text-align:left; padding:.3rem .55rem; border-bottom:1px solid #1f2947; vertical-align:top; }}
 th {{ color:#9fb6e8; font-weight:600; white-space:nowrap; }}
 .meta th {{ width:9rem; }}
 pre {{ white-space:pre-wrap; word-break:break-word; background:#0e1428; border-radius:6px; padding:.6rem; margin:0; max-height:32rem; overflow:auto; }}
 img {{ max-width:100%; border-radius:6px; }}
 .filters, .actions {{ display:flex; gap:.5rem; align-items:center; flex-wrap:wrap; }}
 select, button {{ background:#1d2745; color:#dbe4ff; border:1px solid #33406a; border-radius:6px; padding:.35rem .7rem; font:inherit; cursor:pointer; }}
 button:disabled {{ opacity:.45; cursor:default; }}
 button.danger {{ background:#4a1d24; border-color:#7c2f3c; }}
 .st-new {{ color:#ffd479; }} .st-triaged {{ color:#7fb4ff; }} .st-done {{ color:#77dd9a; }}
 .st-waiting_for_player {{ color:#c9a2ff; }} .st-player_replied {{ color:#ff9f6e; }}
 .reply {{ margin:.5rem 0; padding:.5rem .7rem; border-radius:6px; background:#0e1428; border-left:3px solid #33406a; }}
 .reply-dev {{ border-left-color:#7fb4ff; }} .reply-player {{ border-left-color:#ff9f6e; }}
 .reply pre {{ background:transparent; padding:0; }}
 .replyform {{ display:flex; flex-direction:column; gap:.5rem; margin-top:.6rem; }}
 .replyform textarea, .replyform input[type=text] {{ background:#0e1428; color:#dbe4ff; border:1px solid #33406a; border-radius:6px; padding:.4rem .6rem; font:inherit; }}
 .replyform button {{ align-self:flex-start; }}
 .dup {{ background:#26314f; border-radius:4px; padding:0 .3rem; font-size:.8rem; text-decoration:none; }}
 .taskform textarea {{ width:100%; box-sizing:border-box; min-height:28rem; background:#0e1428; color:#dbe4ff; border:1px solid #33406a; border-radius:6px; padding:.6rem; font:13px/1.45 ui-monospace, Consolas, monospace; }}
 .problem-error {{ color:#ff9f9f; }} .problem-warning {{ color:#ffd479; }}
 .off {{ opacity:.55; }}
</style></head><body>
{body}
</body></html>";
}
