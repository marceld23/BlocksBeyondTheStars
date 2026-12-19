// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.ReportHost;

/// <summary>
/// Operator configuration for the bug-report inbox ("ReportHost"). Everything is set through
/// <c>BBS_REPORTS_*</c> environment variables. All three credentials default to EMPTY, which fails
/// closed: no write key = ingest rejects everything, no read key = the read API is off, no admin
/// password = the admin UI is off. A self-hoster only enables what they need.
/// </summary>
public sealed class ReportHostConfig
{
    /// <summary>Bind address; loopback by default so the service is never accidentally public — in the
    /// intended deployment a reverse proxy (Caddy) terminates TLS in front of it.</summary>
    public string BindAddress { get; set; } = "127.0.0.1";

    /// <summary>31418 = one above the WorldHost control plane (31417), same private-port family.</summary>
    public int Port { get; set; } = 31418;

    /// <summary>Directory holding the report database (reports.db) and the screenshots/ folder.</summary>
    public string DataDir { get; set; } = "reporthost";

    /// <summary>Spam-gate key clients present in <c>x-bugreport-key</c> (the same header the game already
    /// sends to the Wix endpoint — it is a gate, not a secret; it ships inside the client). Empty (the
    /// default) rejects ALL ingest, so a misconfigured deployment can't silently collect anonymous spam.</summary>
    public string WriteKey { get; set; } = string.Empty;

    /// <summary>Separate, independently rotatable key for the read API (<c>x-report-read-key</c>) used by
    /// pull scripts / CI. Empty (the default) disables the read API entirely.</summary>
    public string ReadKey { get; set; } = string.Empty;

    /// <summary>Basic-Auth credentials for the admin UI (and the status/delete API). Both empty (the
    /// default) disables the admin surface entirely.</summary>
    public string AdminUser { get; set; } = string.Empty;

    public string AdminPassword { get; set; } = string.Empty;

    /// <summary>Kestrel request-body cap. 4 MB comfortably fits the client's report JSON with its ~1.5 MB
    /// (2M base64 chars) screenshot and bounds abuse.</summary>
    public long MaxBodyBytes { get; set; } = 4_000_000;

    /// <summary>Screenshot base64 cap, mirroring the client-side <c>FeedbackUploader</c> cap — an oversized
    /// image is dropped (the report is kept) rather than rejected.</summary>
    public int MaxScreenshotBase64Length { get; set; } = 2_000_000;

    /// <summary>Description cap, matching the Wix endpoint contract the game was built against.</summary>
    public int MaxDescriptionLength { get; set; } = 5000;

    public int MaxTitleLength { get; set; } = 200;

    /// <summary>Ingest rate limit per client IP per minute (fixed window). Generous for real players —
    /// the in-game dialog is hand-typed — while blunting scripted floods.</summary>
    public int IngestPerMinute { get; set; } = 10;

    /// <summary>Rate limit for the player reply routes (<c>/api/replies*</c>) per reply key per minute
    /// (fixed window; <c>0</c> = off). Separate from <see cref="IngestPerMinute"/> on purpose (#1352):
    /// every install polls for answers, so a LAN class behind one NAT must not spend the per-IP report
    /// budget on polls — and a leaked key still cannot hammer the inbox.</summary>
    public int ReplyPerMinute { get; set; } = 30;

    /// <summary>Rate limit for the playtest catalogue fetch (<c>GET /api/playtests</c>) per client IP per minute
    /// (fixed window; <c>0</c> = off). Its own budget for the same reason as <see cref="ReplyPerMinute"/>: every
    /// client fetches the catalogue, and a school class behind one NAT must still be able to file its reports. A
    /// client asks at most every few hours, so sixty a minute covers a large network.</summary>
    public int PlaytestPerMinute { get; set; } = 60;

    /// <summary>Files a submission may carry: a texture's picture as a PNG and the texture in the game's own format
    /// (#1966), or the one JSON document of a ship, station/town module or avatar skin (#3262). Other report kinds
    /// carry none — their one image stays the screenshot.</summary>
    public int MaxAttachments { get; set; } = 4;

    /// <summary>Size cap per attachment of a texture, avatar or HUD frame submission. Eight raw 64×64 frames are 131 KB;
    /// a PNG strip is far smaller; a whole painted skin is under 30 KB, a HUD frame's four tiles about 5 KB.</summary>
    public int MaxAttachmentBytes { get; set; } = 400_000;

    /// <summary>Size cap per attachment of a ship or structure submission (#3262): the client sends at most 1.5 MB
    /// (gzipped above 300 KB). The request body stays capped by <see cref="MaxBodyBytes"/>.</summary>
    public int MaxCreationAttachmentBytes { get; set; } = 2_000_000;

    /// <summary>Days to keep a submission (any of <see cref="ReportIngest.SubmissionCategories"/>) that was NOT adopted
    /// (no "fixed in version" set); 0 keeps them forever. The privacy page promises twelve months at the latest, so
    /// that is the default.</summary>
    public int SubmissionRetentionDays { get; set; } = 365;

    /// <summary>The attachment size cap for a report of <paramref name="category"/>.</summary>
    public int MaxAttachmentBytesFor(string category)
        => category == ReportIngest.ShipCategory || category == ReportIngest.StructureCategory
           || category == ReportIngest.PlaytestCategory // the tester's work, which may be a ship or a structure
            ? MaxCreationAttachmentBytes
            : MaxAttachmentBytes;

    /// <summary>Days to keep reports; 0 (default) keeps them forever. Pruning also removes the screenshot
    /// file (reports carry an optional e-mail, so retention is a privacy lever, not just disk hygiene).</summary>
    public int RetentionDays { get; set; }

    /// <summary>When true, the FIRST address in <c>X-Forwarded-For</c> is used as the client IP for rate
    /// limiting. Only enable behind a trusted reverse proxy that overwrites the header; otherwise clients
    /// could spoof their way past the limiter.</summary>
    public bool TrustProxy { get; set; }

    /// <summary>Operator push-notification URL (<c>BBS_REPORTS_NOTIFY_URL</c>, issue #938) — an ntfy
    /// topic URL or any webhook accepting a plain-text POST; pinged once per stored report. Empty
    /// (default) = off, matching the fail-closed credential defaults above.</summary>
    public string NotifyUrl { get; set; } = string.Empty;

    /// <summary>Key for the release-notes upload (<c>BBS_REPORTS_WHATSNEW_KEY</c>): <c>PUT /api/whatsnew/files/{name}</c>
    /// needs it in the <c>x-whatsnew-key</c> header. Empty (the default) switches the upload off; the two GET routes that
    /// serve the files are public either way.</summary>
    public string WhatsNewKey { get; set; } = string.Empty;

    /// <summary>How many game starts one client IP may add to the start counts per minute (fixed window; <c>0</c> = no
    /// limit). A request above it is still answered, it is only not counted, so a script cannot inflate the statistics.
    /// Twenty covers a school class behind one NAT starting the game at the same moment.</summary>
    public int StartCountPerMinute { get; set; } = 20;

    /// <summary>Whether session lengths are taken at all (<c>BBS_REPORTS_PLAYTIME</c>; <c>off</c>, <c>0</c> or
    /// <c>false</c> switch it off, anything else or unset leaves it on). Off, the <c>ls</c> parameter of the feed fetch is
    /// ignored and <c>POST /api/playtime</c> answers <c>204</c> without counting. Starts and update restarts are counted
    /// either way.</summary>
    public bool PlaytimeEnabled { get; set; } = true;

    /// <summary>How many direct session-length reports (<c>POST /api/playtime</c>) one client IP may send per minute
    /// (fixed window; <c>0</c> = no limit); above it the answer is <c>429</c> and nothing is counted. The browser reports
    /// when its page is hidden and while it is played (once a minute during the first five minutes, #4474), so a school
    /// class behind one NAT sends about one report per player and minute: 120 covers a full class (#4477) and still caps
    /// a script.</summary>
    public int PlaytimePerMinute { get; set; } = 120;

    /// <summary>The value of an on/off switch that is on by default: <c>off</c>, <c>0</c> and <c>false</c> (any case,
    /// surrounding spaces ignored) are off, everything else is on.</summary>
    public static bool ParseDefaultOnSwitch(string? value)
    {
        string v = (value ?? string.Empty).Trim();
        return !(v.Equals("off", StringComparison.OrdinalIgnoreCase) || v == "0"
                 || v.Equals("false", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Loads config from BBS_REPORTS_* environment variables over the defaults.</summary>
    public static ReportHostConfig FromEnvironment()
    {
        var c = new ReportHostConfig();

        static string? Env(string name)
        {
            var v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(v) ? null : v;
        }

        if (Env("BBS_REPORTS_BIND") is { } bind) { c.BindAddress = bind; }
        if (Env("BBS_REPORTS_PORT") is { } portStr && int.TryParse(portStr, out var port)) { c.Port = port; }
        if (Env("BBS_REPORTS_DATA_DIR") is { } dataDir) { c.DataDir = dataDir; }
        if (Env("BBS_REPORTS_WRITE_KEY") is { } writeKey) { c.WriteKey = writeKey; }
        if (Env("BBS_REPORTS_READ_KEY") is { } readKey) { c.ReadKey = readKey; }
        if (Env("BBS_REPORTS_ADMIN_USER") is { } adminUser) { c.AdminUser = adminUser; }
        if (Env("BBS_REPORTS_ADMIN_PASSWORD") is { } adminPass) { c.AdminPassword = adminPass; }
        if (Env("BBS_REPORTS_MAX_BODY_BYTES") is { } mbStr && long.TryParse(mbStr, out var mb)) { c.MaxBodyBytes = mb; }
        if (Env("BBS_REPORTS_INGEST_PER_MINUTE") is { } rlStr && int.TryParse(rlStr, out var rl)) { c.IngestPerMinute = rl; }
        if (Env("BBS_REPORTS_REPLY_PER_MINUTE") is { } rpStr && int.TryParse(rpStr, out var rp)) { c.ReplyPerMinute = rp; }
        if (Env("BBS_REPORTS_PLAYTEST_PER_MINUTE") is { } ppStr && int.TryParse(ppStr, out var pp)) { c.PlaytestPerMinute = pp; }
        if (Env("BBS_REPORTS_RETENTION_DAYS") is { } rdStr && int.TryParse(rdStr, out var rd)) { c.RetentionDays = rd; }
        // The texture-era name still works; the general one (#3262) wins when both are set.
        if (Env("BBS_REPORTS_TEXTURE_RETENTION_DAYS") is { } trStr && int.TryParse(trStr, out var tr)) { c.SubmissionRetentionDays = tr; }
        if (Env("BBS_REPORTS_SUBMISSION_RETENTION_DAYS") is { } srStr && int.TryParse(srStr, out var sr)) { c.SubmissionRetentionDays = sr; }
        if (Env("BBS_REPORTS_MAX_ATTACHMENT_BYTES") is { } abStr && int.TryParse(abStr, out var ab)) { c.MaxAttachmentBytes = ab; }
        if (Env("BBS_REPORTS_MAX_CREATION_ATTACHMENT_BYTES") is { } cbStr && int.TryParse(cbStr, out var cb)) { c.MaxCreationAttachmentBytes = cb; }
        if (Env("BBS_REPORTS_TRUST_PROXY") is { } tpStr && bool.TryParse(tpStr, out var tp)) { c.TrustProxy = tp; }
        if (Env("BBS_REPORTS_NOTIFY_URL") is { } notifyUrl) { c.NotifyUrl = notifyUrl; }
        if (Env("BBS_REPORTS_WHATSNEW_KEY") is { } whatsNewKey) { c.WhatsNewKey = whatsNewKey; }
        if (Env("BBS_REPORTS_START_COUNT_PER_MINUTE") is { } scStr && int.TryParse(scStr, out var sc)) { c.StartCountPerMinute = sc; }
        if (Env("BBS_REPORTS_PLAYTIME") is { } ptStr) { c.PlaytimeEnabled = ParseDefaultOnSwitch(ptStr); }
        if (Env("BBS_REPORTS_PLAYTIME_PER_MINUTE") is { } pmStr && int.TryParse(pmStr, out var pm)) { c.PlaytimePerMinute = pm; }

        return c;
    }
}
