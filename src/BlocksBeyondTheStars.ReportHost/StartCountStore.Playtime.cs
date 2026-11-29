// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>One stored session-length row: how many sessions of <paramref name="Version"/> on
/// <paramref name="Platform"/> fell into length bucket <paramref name="Bucket"/> (see
/// <see cref="StartCountStore.BucketStarts"/>) on <paramref name="Day"/>, reported directly at the end of the session or
/// <paramref name="Late"/> with a later start, and the sum of their (clamped) <paramref name="Seconds"/>.</summary>
public sealed record PlaytimeRow(string Day, string Version, string Platform, int Bucket, bool Late, long Count, long Seconds);

/// <summary>
/// The two tables that sit next to the start counts in <c>startcounts.db</c>: the update restarts (the start an in-app
/// update causes when it quits and restarts the game — counted apart so one player is not two starts) and the session
/// lengths ("program open", from process start to quit, at most 24 hours) in ten buckets. Stored is again only the day,
/// the version, the platform, the bucket, direct or late, the count and the sum of the seconds — nothing per session, no
/// address, no id, no time of day. Both are buffered like the starts and written by the same once-a-minute flush.
/// </summary>
public sealed partial class StartCountStore
{
    /// <summary>The longest session length that is booked; anything longer counts as this (24 hours).</summary>
    public const long MaxSessionSeconds = 86_400;

    /// <summary>The lower bound (seconds, inclusive) of each of the ten length buckets; a bucket ends where the next
    /// begins, the last one is open.</summary>
    public static readonly IReadOnlyList<long> BucketStarts = new long[] { 0, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400 };

    /// <summary>What the statistics page calls each bucket, in <see cref="BucketStarts"/> order.</summary>
    public static readonly IReadOnlyList<string> BucketLabels = new[]
    {
        "<1 min", "1–2 min", "2–5 min", "5–10 min", "10–15 min", "15–30 min", "30–60 min", "1–2 h", "2–4 h", ">4 h",
    };

    private const string RestartInsertSql = """
        INSERT INTO update_restart(day, version, platform, count) VALUES($d, $v, $p, $c)
        ON CONFLICT(day, version, platform) DO UPDATE SET count = count + $c;
        """;

    private readonly Dictionary<(string Day, string Version, string Platform), long> _restartBuffer = new();

    private readonly Dictionary<(string Day, string Version, string Platform, int Bucket, bool Late), (long Count, long Seconds)>
        _playtimeBuffer = new();

    /// <summary>The bucket index (0–9) of a session of <paramref name="seconds"/>.</summary>
    public static int BucketOf(long seconds)
    {
        for (int i = BucketStarts.Count - 1; i > 0; i--)
        {
            if (seconds >= BucketStarts[i])
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>A session length as a query sends it: a non-negative integer of ASCII digits (no sign, no space, no
    /// fraction), clamped to <see cref="MaxSessionSeconds"/> — a value too large for a number is clamped too. Null for
    /// anything else. Zero stays zero; the callers decide what it means.</summary>
    public static long? ParseSeconds(string? text)
    {
        if (string.IsNullOrEmpty(text) || !text.All(char.IsAsciiDigit))
        {
            return null;
        }

        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long seconds)
            ? Math.Min(seconds, MaxSessionSeconds)
            : MaxSessionSeconds;
    }

    /// <summary>Counts one update restart (both values are normalised here) for today — apart from the starts.</summary>
    public void RecordUpdateRestart(string? version, string? platform)
    {
        var key = (Today(), NormalizeVersion(version), NormalizePlatform(platform));
        lock (_gate)
        {
            _restartBuffer[key] = _restartBuffer.GetValueOrDefault(key) + 1;
        }
    }

    /// <summary>Books one session of <paramref name="seconds"/> (clamped to <see cref="MaxSessionSeconds"/>; below one
    /// second nothing is booked). A direct report is booked on the day the session started (now − seconds, UTC), a
    /// <paramref name="late"/> one on the day it arrives — its start time is unknown.</summary>
    public void RecordPlaytime(string? version, string? platform, long seconds, bool late)
    {
        if (seconds < 1)
        {
            return;
        }

        long clamped = Math.Min(seconds, MaxSessionSeconds);
        DateTimeOffset now = _clock();
        string day = late ? DayOf(now) : DayOf(now.AddSeconds(-clamped));
        var key = (day, NormalizeVersion(version), NormalizePlatform(platform), BucketOf(clamped), late);
        lock (_gate)
        {
            var (count, sum) = _playtimeBuffer.GetValueOrDefault(key);
            _playtimeBuffer[key] = (count + 1, sum + clamped);
        }
    }

    /// <summary>Every stored update-restart row in the range (both inclusive; null = from the first day), ordered by day,
    /// version and platform. Writes the buffers first.</summary>
    public IReadOnlyList<StartCountRow> UpdateRestartRows(string? fromDay, string toDay) => CountRows("update_restart", fromDay, toDay);

    /// <summary>Every stored session-length row in the range (both inclusive; null = from the first day), ordered by day,
    /// version, platform, bucket and direct before late. Writes the buffers first.</summary>
    public IReadOnlyList<PlaytimeRow> PlaytimeRows(string? fromDay, string toDay)
    {
        Flush();
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT day, version, platform, bucket, late, count, seconds FROM playtime " +
                              "WHERE day >= $from AND day <= $to ORDER BY day, version, platform, bucket, late;";
            cmd.Parameters.AddWithValue("$from", fromDay ?? string.Empty);
            cmd.Parameters.AddWithValue("$to", toDay);
            var rows = new List<PlaytimeRow>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new PlaytimeRow(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3),
                    reader.GetInt64(4) != 0, reader.GetInt64(5), reader.GetInt64(6)));
            }

            return rows;
        }
    }

    private void CreatePlaytimeTables()
    {
        Exec("""
            CREATE TABLE IF NOT EXISTS update_restart(
                day TEXT NOT NULL,
                version TEXT NOT NULL,
                platform TEXT NOT NULL,
                count INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY(day, version, platform));
            """);
        Exec("""
            CREATE TABLE IF NOT EXISTS playtime(
                day TEXT NOT NULL,
                version TEXT NOT NULL,
                platform TEXT NOT NULL,
                bucket INTEGER NOT NULL,
                late INTEGER NOT NULL,
                count INTEGER NOT NULL DEFAULT 0,
                seconds INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY(day, version, platform, bucket, late));
            """);
    }

    // Adds the session-length buffer to the playtime table inside the flush's transaction.
    private int WritePlaytime(SqliteTransaction tx)
    {
        if (_playtimeBuffer.Count == 0)
        {
            return 0;
        }

        using var cmd = _db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO playtime(day, version, platform, bucket, late, count, seconds) VALUES($d, $v, $p, $b, $l, $c, $s)
            ON CONFLICT(day, version, platform, bucket, late) DO UPDATE SET count = count + $c, seconds = seconds + $s;
            """;
        var d = cmd.Parameters.Add("$d", SqliteType.Text);
        var v = cmd.Parameters.Add("$v", SqliteType.Text);
        var p = cmd.Parameters.Add("$p", SqliteType.Text);
        var b = cmd.Parameters.Add("$b", SqliteType.Integer);
        var l = cmd.Parameters.Add("$l", SqliteType.Integer);
        var c = cmd.Parameters.Add("$c", SqliteType.Integer);
        var s = cmd.Parameters.Add("$s", SqliteType.Integer);
        foreach (var (key, (count, seconds)) in _playtimeBuffer)
        {
            d.Value = key.Day;
            v.Value = key.Version;
            p.Value = key.Platform;
            b.Value = key.Bucket;
            l.Value = key.Late ? 1 : 0;
            c.Value = count;
            s.Value = seconds;
            cmd.ExecuteNonQuery();
        }

        return _playtimeBuffer.Count;
    }
}
