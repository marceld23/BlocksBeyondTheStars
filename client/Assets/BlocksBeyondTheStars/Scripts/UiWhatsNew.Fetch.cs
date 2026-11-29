// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The fetch half of <see cref="WhatsNew"/>: the Unity wiring (coroutines, <see cref="UnityWebRequest"/>) around
    /// the Unity-free rules in <see cref="WhatsNewSource"/>. Feed: report inbox → GitHub raw → bundled copy; a feed
    /// without the game's own version is topped up from GitHub (the inbox can lag right after a release). Language
    /// file: inbox → GitHub raw → none (English); one without the newest release is topped up the same way. Any
    /// failure just moves on to the next source — never harder than a missing feed.
    /// </summary>
    public static partial class WhatsNew
    {
        private const int RequestTimeoutSeconds = 8;

        /// <summary>How long the bundled fallback waits for the browser's StreamingAssets download before giving up
        /// (desktop players are ready from the first frame).</summary>
        private const float BundledWaitSeconds = 120f;

        /// <summary>The answer of one GET: the body on success, <see cref="NotModified"/> on a 304.</summary>
        private sealed class Reply
        {
            public bool NotModified;
            public string Text;
            public string ETag = "";
            public long Code; // the HTTP status; 0 when no answer came
        }

        /// <summary>One feed source's outcome: the JSON as received (or as cached) and its parsed entries.</summary>
        private sealed class FeedResult
        {
            public string Json;
            public List<WhatsNewEntry> Entries;
        }

        private static IEnumerator Fetch(string languageCode)
        {
            var inbox = new FeedResult();
            yield return FetchInboxFeed(inbox);
            var entries = inbox.Entries;
            if (entries == null || !WhatsNewSource.FeedHasVersion(inbox.Json, AppShell.Version))
            {
                // No inbox copy, or one from before this version shipped: the committed file on GitHub.
                var github = new FeedResult();
                yield return FetchFeed(WhatsNewSource.GitHubFeedUrl, github);
                if (github.Entries != null)
                {
                    entries = github.Entries;
                }
            }

            if (entries != null)
            {
                // The player's language first, the entries second: the first paint — and the auto-open
                // after an update — is then already in that language instead of flipping from English.
                if (HasLanguageFile(languageCode))
                {
                    yield return FetchLanguage(languageCode, entries[0].version);
                }

                Entries = entries;
                yield break;
            }

            yield return LoadBundled();
        }

        /// <summary>The inbox feed, revalidated against the desktop cache: a 304 serves the cached copy, a fresh
        /// feed replaces it. The request carries the start-counting parameters when they apply.</summary>
        private static IEnumerator FetchInboxFeed(FeedResult result)
        {
            var cache = DesktopCache();
            string cachedJson = null;
            string cachedTag = null;
            bool cached = cache != null && cache.TryRead(out cachedJson, out cachedTag);

            var reply = new Reply();
            yield return Get(InboxFeedUrl(), cached ? cachedTag : null, reply);
            Playtime.FeedAnswered(reply.Code); // a late session length rode along: the inbox's 200/304 delivers it
            if (reply.NotModified)
            {
                result.Json = cached ? cachedJson : null; // a 304 without a cache (it vanished meanwhile) is no feed
            }
            else if (reply.Text != null)
            {
                result.Json = reply.Text;
            }

            result.Entries = result.Json != null ? Parse(result.Json) : null;
            if (!reply.NotModified && result.Entries != null && cache != null)
            {
                cache.Store(reply.Text, reply.ETag);
            }
        }

        private static IEnumerator FetchFeed(string url, FeedResult result)
        {
            var reply = new Reply();
            yield return Get(url, null, reply);
            result.Json = reply.Text;
            result.Entries = reply.Text != null ? Parse(reply.Text) : null;
        }

        /// <summary>Offline / rate-limited / malformed everywhere: the copy bundled with this build. In the browser the
        /// StreamingAssets download may still be running this early, so wait for it (bounded) before plain file IO.</summary>
        private static IEnumerator LoadBundled()
        {
            float deadline = Time.realtimeSinceStartup + BundledWaitSeconds;
            while (!StreamingAssetsCache.IsReady && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            List<WhatsNewEntry> entries = null;
            try
            {
                string path = Path.Combine(StreamingAssetsCache.DataDir, "whatsnew.json");
                entries = StreamingAssetsCache.IsReady && File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"What's-new bundled fallback failed: {e.Message}");
            }

            FromBundled = true;
            Entries = entries ?? new List<WhatsNewEntry>();
        }

        private static IEnumerator FetchLanguage(string code, string newestVersion)
        {
            LanguagesLoading.Add(code);
            var reply = new Reply();
            yield return Get(WhatsNewSource.InboxLanguageUrl(InboxBase(), code), null, reply);
            var texts = reply.Text != null ? ParseLanguageFile(reply.Text) : null;
            if (texts == null || !WhatsNewSource.LanguageHasVersion(reply.Text, newestVersion))
            {
                // No inbox copy (HTTP 404) or one that predates the newest release: the file on GitHub.
                var github = new Reply();
                yield return Get(WhatsNewSource.GitHubLanguageUrl(code), null, github);
                var fromGitHub = github.Text != null ? ParseLanguageFile(github.Text) : null;
                if (fromGitHub != null)
                {
                    texts = fromGitHub;
                }
            }

            // No file for this language anywhere, no connection, or unusable JSON: remember the empty
            // result. The language then reads English and is not asked for again this session.
            SetLanguageTexts(code, texts ?? new Dictionary<string, WhatsNewLanguageEntry>());
            LanguagesLoading.Remove(code);
        }

        /// <summary>One GET. <paramref name="ifNoneMatch"/> (desktop only) asks for a 304, which is checked by status
        /// code before anything is read; any other non-success leaves <see cref="Reply.Text"/> null.</summary>
        private static IEnumerator Get(string url, string ifNoneMatch, Reply reply)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = RequestTimeoutSeconds;
                if (!string.IsNullOrEmpty(ifNoneMatch))
                {
                    req.SetRequestHeader("If-None-Match", ifNoneMatch);
                }

                yield return req.SendWebRequest();
                reply.Code = req.responseCode;
                if (req.responseCode == 304)
                {
                    reply.NotModified = true;
                    yield break;
                }

                if (req.result == UnityWebRequest.Result.Success)
                {
                    reply.Text = req.downloadHandler.text;
                    reply.ETag = req.GetResponseHeader("ETag") ?? "";
                }
            }
        }

        /// <summary>The newest release in the loaded feed (empty while none is loaded) — the entry a language file
        /// must have to count as current.</summary>
        private static string NewestVersion()
            => Entries != null && Entries.Count > 0 ? Entries[0].version : "";

        /// <summary>The inbox feed address, with <c>?v=&amp;p=</c> only for a counted player start — plus <c>k=update</c>
        /// for an update restart or <c>ls=</c> for a late session length (<see cref="Playtime"/>, which began before).</summary>
        private static string InboxFeedUrl()
        {
            return CountedStart(out string version, out string word)
                ? WhatsNewSource.InboxFeedUrl(InboxBase(), version, word, Playtime.UpdateRestart, Playtime.LateSeconds)
                : WhatsNewSource.InboxFeedUrl(InboxBase());
        }

        /// <summary>Whether this run is a counted player start (<see cref="WhatsNewSource.SendsCountingParameters"/>), with
        /// the version and platform word the inbox gets. The play-time report follows the same rule.</summary>
        internal static bool CountedStart(out string version, out string word)
        {
            version = AppShell.Version;
            var platform = Application.platform;
            bool glitch = platform == RuntimePlatform.WebGLPlayer && GlitchIntegration.ArcadeInstallId.Length > 0;
            word = WhatsNewSource.PlatformWord(platform.ToString(), glitch);
            return WhatsNewSource.SendsCountingParameters(Application.isEditor, version, CommandLine(), word);
        }

        /// <summary>The inbox base address — the official one, or a developer's <c>BBS_WHATSNEW_URL</c> where the
        /// environment can be read (not in the browser).</summary>
        internal static string InboxBase()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return WhatsNewSource.InboxBase(null);
#else
            return WhatsNewSource.InboxBase(Environment.GetEnvironmentVariable);
#endif
        }

        private static string[] CommandLine()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Array.Empty<string>();
#else
            try
            {
                return Environment.GetCommandLineArgs();
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }
#endif
        }

        /// <summary>The ETag cache of the inbox feed — desktop only: the browser revalidates by itself, and a custom
        /// <c>If-None-Match</c> header there would force a CORS preflight.</summary>
        private static WhatsNewFeedCache DesktopCache()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return null;
#else
            try
            {
                return new WhatsNewFeedCache(Path.Combine(AppPaths.Root, "whatsnew", "cache.json"));
            }
            catch (Exception)
            {
                return null;
            }
#endif
        }

        private static List<WhatsNewEntry> Parse(string json)
        {
            try
            {
                var file = JsonUtility.FromJson<WhatsNewFile>(json);
                return file?.entries == null || file.entries.Count == 0 ? null : file.entries;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"What's-new parse failed: {e.Message}");
                return null;
            }
        }
    }
}
