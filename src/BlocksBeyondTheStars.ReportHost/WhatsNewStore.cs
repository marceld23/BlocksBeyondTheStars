// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Security.Cryptography;
using System.Text.Json;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>One stored release-notes file: its bytes as uploaded, their ETag and when the file was last written.</summary>
public sealed record WhatsNewFile(string Name, byte[] Bytes, string ETag, long WrittenUnix);

/// <summary>
/// The game's "What's new?" files the inbox serves: the feed (<c>whatsnew.json</c>, German and English) and one file per
/// community language (<c>&lt;code&gt;.json</c>). They live under <c>&lt;DataDir&gt;/whatsnew/</c> with a fixed list of
/// names, are held in memory with their ETag (every game start asks for the feed, almost always answered "not
/// modified"), and are replaced only through an authorised upload. A write goes to a temporary file in the same folder
/// first and then takes the place of the old one, so a reader never sees half a file.
/// </summary>
public sealed class WhatsNewStore
{
    /// <summary>The feed's file name.</summary>
    public const string FeedName = "whatsnew.json";

    /// <summary>The community languages that have a file of their own (German and English live in the feed).</summary>
    public static readonly IReadOnlyList<string> LanguageCodes = new[]
    {
        "es", "fr", "it", "ja", "ko", "nl", "pl", "pt", "ru", "tr", "uk", "zh",
    };

    private const string TempMarker = ".tmp-";

    private readonly Lock _gate = new();
    private readonly string _directory;
    private readonly Dictionary<string, WhatsNewFile> _files = new(StringComparer.Ordinal);
    private string _newestVersion = string.Empty;

    /// <summary>Opens the folder (creating it) and loads every allowed file that is there.</summary>
    public WhatsNewStore(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
        foreach (string path in Directory.EnumerateFiles(directory))
        {
            string name = Path.GetFileName(path);
            if (name.Contains(TempMarker, StringComparison.Ordinal))
            {
                TryDelete(path); // left over from a write that never finished
                continue;
            }

            if (IsAllowedName(name))
            {
                byte[] bytes = File.ReadAllBytes(path);
                long written = new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero).ToUnixTimeSeconds();
                Remember(name, bytes, written);
            }
        }
    }

    /// <summary>Every file name the store accepts: the feed and the twelve language files.</summary>
    public static IEnumerable<string> AllowedNames => new[] { FeedName }.Concat(LanguageCodes.Select(c => c + ".json"));

    /// <summary>When any file was last written (unix seconds), or null while none is stored.</summary>
    public long? LastPushUnix
    {
        get
        {
            lock (_gate)
            {
                return _files.Count == 0 ? null : _files.Values.Max(f => f.WrittenUnix);
            }
        }
    }

    /// <summary>The version of the feed's first entry — the newest release it announces; empty without a feed.</summary>
    public string NewestVersion
    {
        get
        {
            lock (_gate)
            {
                return _newestVersion;
            }
        }
    }

    /// <summary>True for a name on the fixed list.</summary>
    public static bool IsAllowedName(string name) => AllowedNames.Contains(name, StringComparer.Ordinal);

    /// <summary>The stored file of <paramref name="name"/>, or null.</summary>
    public WhatsNewFile? Get(string name)
    {
        lock (_gate)
        {
            return _files.GetValueOrDefault(name);
        }
    }

    /// <summary>
    /// Replaces the file of <paramref name="name"/> (on the list; its content checked with <see cref="IsValid"/> by the
    /// caller): temp file in the same folder, then the swap. Returns the file as it is now served.
    /// </summary>
    public WhatsNewFile Put(string name, byte[] bytes, long nowUnix)
    {
        if (!IsAllowedName(name))
        {
            throw new ArgumentException("not a release-notes file name", nameof(name));
        }

        string target = Path.Combine(_directory, name);
        string temp = Path.Combine(_directory, name + TempMarker + Guid.NewGuid().ToString("N"));
        lock (_gate)
        {
            try
            {
                File.WriteAllBytes(temp, bytes);
                File.Move(temp, target, overwrite: true);
            }
            catch
            {
                TryDelete(temp);
                throw;
            }

            return Remember(name, bytes, nowUnix);
        }
    }

    /// <summary>
    /// True when <paramref name="bytes"/> are JSON of the shape the game reads for <paramref name="name"/>: the feed is
    /// an object with an <c>entries</c> array whose items each carry a non-empty string <c>version</c>; a language file
    /// is an object with a string <c>language</c> and an <c>entries</c> array.
    /// </summary>
    public static bool IsValid(string name, byte[] bytes)
    {
        try
        {
            using var doc = JsonDocument.Parse(bytes);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            if (name != FeedName)
            {
                return root.TryGetProperty("language", out var language) && language.ValueKind == JsonValueKind.String;
            }

            return entries.EnumerateArray().All(e => e.ValueKind == JsonValueKind.Object
                && e.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(v.GetString()));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>The quoted SHA-256 hex of <paramref name="bytes"/> — the ETag a file is served with.</summary>
    public static string ETagOf(byte[] bytes) => "\"" + Convert.ToHexStringLower(SHA256.HashData(bytes)) + "\"";

    private WhatsNewFile Remember(string name, byte[] bytes, long writtenUnix)
    {
        var file = new WhatsNewFile(name, bytes, ETagOf(bytes), writtenUnix);
        _files[name] = file;
        if (name == FeedName)
        {
            _newestVersion = FirstVersion(bytes);
        }

        return file;
    }

    private static string FirstVersion(byte[] bytes)
    {
        try
        {
            using var doc = JsonDocument.Parse(bytes);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array
                && entries.GetArrayLength() > 0 && entries[0].ValueKind == JsonValueKind.Object
                && entries[0].TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.String)
            {
                return version.GetString() ?? string.Empty;
            }
        }
        catch (JsonException)
        {
            // A file on disk that is not JSON is still served as it is; it just names no version.
        }

        return string.Empty;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Best effort: a temp file that cannot go now is removed at the next start.
        }
        catch (UnauthorizedAccessException)
        {
            // Same.
        }
    }
}
