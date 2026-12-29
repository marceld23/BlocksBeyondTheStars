// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the in-game "What's new?" feed comes from, and the rules around it — the Unity-free half of
    /// <c>WhatsNew</c> (UiWhatsNew.cs). The feed is asked for at program start from the report inbox first
    /// (<see cref="InboxFeedUrl"/>), then from the repository's main branch on GitHub (<see cref="GitHubFeedUrl"/>),
    /// then the copy bundled with the build. The inbox copy can lag right after a release, so a feed without the
    /// game's own version (<see cref="FeedHasVersion"/>) — or a language file without the newest release
    /// (<see cref="LanguageHasVersion"/>) — is topped up from GitHub. The inbox feed request is also the game's
    /// anonymous start counter: it carries the game version and a platform word (<see cref="PlatformWord"/>),
    /// nothing about the player, and only for real player starts (<see cref="SendsCountingParameters"/>).
    /// </summary>
    public static class WhatsNewSource
    {
        /// <summary>The official report inbox (the same host as the bug-report and playtest routes).</summary>
        public const string DefaultInboxBase = "https://reports.blocksbeyondthestars.de";

        /// <summary>Environment variable that points a desktop build at another inbox (a developer's local one):
        /// its base address, e.g. <c>http://localhost:31418</c>. Only https and loopback addresses are accepted.</summary>
        public const string InboxBaseVariable = "BBS_WHATSNEW_URL";

        /// <summary>The committed feed, raw from the main branch — the second source.</summary>
        public const string GitHubFeedUrl =
            "https://raw.githubusercontent.com/marceld23/BlocksBeyondTheStars/main/data/whatsnew.json";

        /// <summary>The folder of the community language files on the main branch (<c>&lt;code&gt;.json</c> each).</summary>
        public const string GitHubLanguageUrlBase =
            "https://raw.githubusercontent.com/marceld23/BlocksBeyondTheStars/main/data-online/whatsnew/";

        private const string FeedRoute = "/api/whatsnew";

        /// <summary>Unattended runs (screenshots, clips, posters, editor, menu and Test Pilot shots, performance
        /// probes) — they still read the feed, but are no player start and are not counted.</summary>
        public static readonly IReadOnlyList<string> UnattendedRunFlags = new[]
        {
            "-captureShots", "-captureClip", "-capturePoster", "-captureEditors", "-captureMenus", "-captureTestPilot", "-perfProbe",
        };

        /// <summary>The inbox base address: <see cref="InboxBaseVariable"/> when <paramref name="environment"/> has an
        /// acceptable one (https, or http on localhost / 127.0.0.1; a trailing <c>/api/whatsnew</c> is tolerated),
        /// otherwise <see cref="DefaultInboxBase"/>. Pass null where the environment cannot be read (the browser).</summary>
        public static string InboxBase(Func<string, string?>? environment)
        {
            string url = (environment?.Invoke(InboxBaseVariable) ?? string.Empty).Trim().TrimEnd('/');
            if (url.EndsWith(FeedRoute, StringComparison.OrdinalIgnoreCase))
            {
                url = url.Substring(0, url.Length - FeedRoute.Length);
            }

            bool acceptable = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                              || url.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase)
                              || url.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase);
            return acceptable && url.Length > "https://".Length ? url : DefaultInboxBase;
        }

        /// <summary>The inbox feed address. With a version AND a platform word it carries the start-counting
        /// parameters (<c>?v=&lt;version&gt;&amp;p=&lt;platform&gt;</c>, both escaped); without either it is the bare
        /// route — the content is the same. Only together with them, two optional markers: <paramref name="updateRestart"/>
        /// adds <c>&amp;k=update</c> (this start is the restart of an in-app update, counted apart from the starts), and
        /// otherwise a <paramref name="lateSeconds"/> of at least 1 adds <c>&amp;ls=&lt;seconds&gt;</c> (the length of an
        /// earlier session whose own report never arrived, capped at <see cref="PlaytimeRules.MaxSeconds"/>). The two are
        /// never sent together.</summary>
        public static string InboxFeedUrl(string? inboxBase, string? version = null, string? platform = null,
            bool updateRestart = false, int lateSeconds = 0)
        {
            string url = NormalizeBase(inboxBase) + FeedRoute;
            if (string.IsNullOrEmpty(version) || string.IsNullOrEmpty(platform))
            {
                return url;
            }

            url += CountingQuery(version!, platform!);
            if (updateRestart)
            {
                return url + "&k=update";
            }

            return lateSeconds >= 1
                ? url + "&ls=" + PlaytimeRules.Clamp(lateSeconds).ToString(CultureInfo.InvariantCulture)
                : url;
        }

        /// <summary><c>?v=&lt;version&gt;&amp;p=&lt;platform&gt;</c>, both escaped — the counting pair the feed and the
        /// play-time report share.</summary>
        internal static string CountingQuery(string version, string platform)
            => "?v=" + Uri.EscapeDataString(version) + "&p=" + Uri.EscapeDataString(platform);

        /// <summary>An inbox base without surrounding blanks or a trailing slash; <see cref="DefaultInboxBase"/> when empty.</summary>
        internal static string NormalizeBase(string? inboxBase)
            => string.IsNullOrWhiteSpace(inboxBase) ? DefaultInboxBase : inboxBase!.Trim().TrimEnd('/');

        /// <summary>The inbox address of one community language file (never with parameters).</summary>
        public static string InboxLanguageUrl(string? inboxBase, string code)
            => InboxFeedUrl(inboxBase) + "/lang/" + Uri.EscapeDataString(code ?? string.Empty);

        /// <summary>The GitHub address of one community language file.</summary>
        public static string GitHubLanguageUrl(string code)
            => GitHubLanguageUrlBase + Uri.EscapeDataString(code ?? string.Empty) + ".json";

        /// <summary>The platform word of the start counter for a Unity <c>RuntimePlatform</c> name: <c>win</c>,
        /// <c>linux</c>, <c>mac</c>, and for the browser player <c>glitch</c> inside the glitch.fun arcade
        /// (<paramref name="glitchInstall"/>: an arcade install id is present) or <c>web</c> elsewhere. Empty for
        /// every other platform (the Editor, phones, consoles) — those are not counted.</summary>
        public static string PlatformWord(string? runtimePlatform, bool glitchInstall)
        {
            switch (runtimePlatform)
            {
                case "WindowsPlayer":
                    return "win";
                case "LinuxPlayer":
                    return "linux";
                case "OSXPlayer":
                    return "mac";
                case "WebGLPlayer":
                    return glitchInstall ? "glitch" : "web";
                default:
                    return string.Empty;
            }
        }

        /// <summary>Whether the feed request may carry the counting parameters: not in the Editor, not for a
        /// local/development build (an empty version or one containing <c>-dev</c>), not for an unattended run
        /// (<see cref="UnattendedRunFlags"/> on the command line), and only on one of the four counted platforms
        /// (a non-empty <paramref name="platformWord"/>).</summary>
        public static bool SendsCountingParameters(bool isEditor, string? version, IEnumerable<string>? commandLine, string? platformWord)
        {
            if (isEditor || string.IsNullOrEmpty(platformWord) || string.IsNullOrWhiteSpace(version)
                || version!.IndexOf("-dev", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            if (commandLine != null)
            {
                foreach (string arg in commandLine)
                {
                    foreach (string flag in UnattendedRunFlags)
                    {
                        if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        /// <summary>Whether a feed JSON (<c>{"entries":[{"version":…}, …]}</c>) has an entry for
        /// <paramref name="version"/>. False for an empty version and for anything that is not such a feed.</summary>
        public static bool FeedHasVersion(string? feedJson, string? version)
            => HasEntry(feedJson, version, requireText: false);

        /// <summary>Whether a language file JSON (<c>{"language":…,"entries":[{"version","title","body"}, …]}</c>)
        /// has a usable entry (title and body present) for <paramref name="version"/>.</summary>
        public static bool LanguageHasVersion(string? languageJson, string? version)
            => HasEntry(languageJson, version, requireText: true);

        private static bool HasEntry(string? json, string? version, bool requireText)
        {
            if (string.IsNullOrWhiteSpace(json) || string.IsNullOrEmpty(version))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(json!);
                if (doc.RootElement.ValueKind != JsonValueKind.Object
                    || !doc.RootElement.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
                {
                    return false;
                }

                foreach (var entry in entries.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.Object && Str(entry, "version") == version
                        && (!requireText || (Str(entry, "title").Length > 0 && Str(entry, "body").Length > 0)))
                    {
                        return true;
                    }
                }

                return false;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        internal static string Str(JsonElement o, string name)
            => o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;
    }

    /// <summary>
    /// The desktop player's copy of the last inbox feed and its ETag (<c>&lt;data root&gt;/whatsnew/cache.json</c>), so
    /// the next start can ask "changed?" with <c>If-None-Match</c> and the usual answer is a tiny 304. The feed is
    /// stored byte-for-byte as received (embedded raw, never re-serialized — the notes are full of emoji). Written
    /// atomically (temp file, then swap); a missing or broken file is simply no cache. Not used in the browser, which
    /// revalidates by itself.
    /// </summary>
    public sealed class WhatsNewFeedCache
    {
        private readonly string _path;

        /// <param name="path">The cache file; empty keeps nothing.</param>
        public WhatsNewFeedCache(string? path) => _path = path ?? string.Empty;

        /// <summary>The cached feed and its ETag; false when there is no usable cache (no file, unreadable JSON, no
        /// ETag, or no feed object).</summary>
        public bool TryRead(out string feedJson, out string etag)
        {
            feedJson = etag = string.Empty;
            if (string.IsNullOrEmpty(_path))
            {
                return false;
            }

            try
            {
                if (!File.Exists(_path))
                {
                    return false;
                }

                using var doc = JsonDocument.Parse(File.ReadAllText(_path, Encoding.UTF8));
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("feed", out var feed)
                    || feed.ValueKind != JsonValueKind.Object)
                {
                    return false;
                }

                string tag = WhatsNewSource.Str(root, "etag");
                if (tag.Length == 0)
                {
                    return false;
                }

                feedJson = feed.GetRawText();
                etag = tag;
                return true;
            }
            catch (Exception)
            {
                feedJson = etag = string.Empty;
                return false; // a broken cache is no cache
            }
        }

        /// <summary>Keeps <paramref name="feedJson"/> with its <paramref name="etag"/>. Nothing is written without an
        /// ETag (it could never be revalidated) or for text that is not a JSON object. Best-effort: false on failure.</summary>
        public bool Store(string? feedJson, string? etag)
        {
            if (string.IsNullOrEmpty(_path) || string.IsNullOrWhiteSpace(feedJson) || string.IsNullOrWhiteSpace(etag))
            {
                return false;
            }

            try
            {
                using (var doc = JsonDocument.Parse(feedJson!))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    {
                        return false;
                    }
                }

                string? dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string text = "{\"etag\":" + JsonSerializer.Serialize(etag!.Trim()) + ",\"feed\":" + feedJson!.Trim() + "}";
                string temp = _path + ".tmp";
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(_path))
                {
                    File.Delete(_path);
                }

                File.Move(temp, _path);
                return true;
            }
            catch (Exception)
            {
                return false; // without a cache the next start simply fetches the whole feed again
            }
        }
    }
}
