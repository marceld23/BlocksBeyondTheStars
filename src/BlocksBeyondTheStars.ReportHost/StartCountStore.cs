// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace BlocksBeyondTheStars.ReportHost;

/// <summary>One stored count: how many game starts of <paramref name="Version"/> on <paramref name="Platform"/> asked for
/// the release notes on <paramref name="Day"/> (UTC, <c>yyyy-MM-dd</c>).</summary>
public sealed record StartCountRow(string Day, string Version, string Platform, long Count);

/// <summary>
/// The game-start statistics: every fetch of the release-notes feed that names its version and platform counts as one
/// start. Stored is only the day (UTC date), the version, the platform and the count — no address, no id, no time of
/// day. The counts live in their own small SQLite file (<c>startcounts.db</c>) next to the reports. A start only adds
/// to an in-memory buffer; a timer writes the buffer once a minute, and the app writes it once more when it stops, so a
/// busy release day costs one small transaction a minute instead of one per start. The same file and the same flush
/// also carry the update restarts and the session lengths (<c>StartCountStore.Playtime.cs</c>).
/// </summary>
public sealed partial class StartCountStore : IDisposable
{
    /// <summary>The bucket of everything not on a list.</summary>
    public const string Other = "other";

    /// <summary>The platforms the statistics know, in display order (<see cref="Other"/> last).</summary>
    public static readonly IReadOnlyList<string> Platforms = new[] { "win", "linux", "mac", "web", "glitch", Other };

    private const string StartInsertSql = """
        INSERT INTO start_count(day, version, platform, count) VALUES($d, $v, $p, $c)
        ON CONFLICT(day, version, platform) DO UPDATE SET count = count + $c;
        """;

    private readonly Lock _gate = new();
    private readonly SqliteConnection _db;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Dictionary<(string Day, string Version, string Platform), long> _buffer = new();
    private readonly Timer? _timer;
    private bool _disposed;

    /// <param name="databasePath">The SQLite file.</param>
    /// <param name="clock">The current time; the real UTC clock when null.</param>
    /// <param name="flushInterval">How often the buffer is written; one minute when null, never by itself with
    /// <see cref="Timeout.InfiniteTimeSpan"/> (tests call <see cref="Flush"/>).</param>
    public StartCountStore(string databasePath, Func<DateTimeOffset>? clock = null, TimeSpan? flushInterval = null)
    {
        var dir = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        _clock = clock ?? (() => DateTimeOffset.UtcNow);

        // Unpooled, like the other stores of the inbox (#2768): one connection for the store's whole life.
        _db = new SqliteConnection($"Data Source={databasePath};Pooling=False");
        _db.Open();
        Exec("PRAGMA journal_mode=WAL;");
        Exec("""
            CREATE TABLE IF NOT EXISTS start_count(
                day TEXT NOT NULL,
                version TEXT NOT NULL,
                platform TEXT NOT NULL,
                count INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY(day, version, platform));
            """);
        CreatePlaytimeTables();

        TimeSpan interval = flushInterval ?? TimeSpan.FromMinutes(1);
        if (interval != Timeout.InfiniteTimeSpan)
        {
            _timer = new Timer(_ => FlushFromTimer(), null, interval, interval);
        }
    }

    /// <summary>The platform as it is counted: one of <see cref="Platforms"/>, anything else <see cref="Other"/>.</summary>
    public static string NormalizePlatform(string? platform)
    {
        string p = (platform ?? string.Empty).Trim().ToLowerInvariant();
        return Platforms.Contains(p, StringComparer.Ordinal) ? p : Other;
    }

    /// <summary>The version as it is counted: a release version <c>YYYY.M.N</c> (four digits, one or two, one to
    /// three), anything else <see cref="Other"/> — a development build, a typo, a script's guess.</summary>
    public static string NormalizeVersion(string? version)
    {
        string v = (version ?? string.Empty).Trim();
        string[] parts = v.Split('.');
        bool release = parts.Length == 3
            && IsDigits(parts[0], 4, 4) && IsDigits(parts[1], 1, 2) && IsDigits(parts[2], 1, 3);
        return release ? v : Other;
    }

    /// <summary>The sort key of a counted version: newer releases compare greater; <see cref="Other"/> is the smallest.</summary>
    public static (int Year, int Month, int Number) VersionKey(string version)
    {
        if (NormalizeVersion(version) == Other)
        {
            return (-1, -1, -1);
        }

        string[] parts = version.Split('.');
        return (int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture),
            int.Parse(parts[2], CultureInfo.InvariantCulture));
    }

    /// <summary>Today as the counts name days: the UTC date, <c>yyyy-MM-dd</c>.</summary>
    public string Today() => DayOf(_clock());

    /// <summary>The day key of <paramref name="moment"/>.</summary>
    public static string DayOf(DateTimeOffset moment) => moment.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Counts one game start (both values are normalised here) for today.</summary>
    public void Record(string? version, string? platform)
    {
        var key = (Today(), NormalizeVersion(version), NormalizePlatform(platform));
        lock (_gate)
        {
            _buffer[key] = _buffer.GetValueOrDefault(key) + 1;
        }
    }

    /// <summary>Writes the buffers (starts, update restarts, session lengths) to the database in one transaction (adding
    /// to what is stored) and empties them. Returns how many rows were written. A failed write keeps the buffers for the
    /// next attempt.</summary>
    public int Flush()
    {
        lock (_gate)
        {
            if (_disposed || (_buffer.Count == 0 && _restartBuffer.Count == 0 && _playtimeBuffer.Count == 0))
            {
                return 0;
            }

            using var tx = _db.BeginTransaction();
            int written = WriteCounts(tx, StartInsertSql, _buffer) + WriteCounts(tx, RestartInsertSql, _restartBuffer)
                + WritePlaytime(tx);
            tx.Commit();
            _buffer.Clear();
            _restartBuffer.Clear();
            _playtimeBuffer.Clear();
            return written;
        }
    }

    /// <summary>The earliest day with a start, an update restart or a session length, or null while nothing is
    /// stored.</summary>
    public string? FirstDay()
    {
        Flush();
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT MIN(day) FROM (SELECT day FROM start_count UNION ALL SELECT day FROM update_restart " +
                              "UNION ALL SELECT day FROM playtime);";
            return cmd.ExecuteScalar() as string;
        }
    }

    /// <summary>Every stored start row from <paramref name="fromDay"/> to <paramref name="toDay"/> (both inclusive; a
    /// null start means from the first day), ordered by day, version and platform. Writes the buffer first.</summary>
    public IReadOnlyList<StartCountRow> Rows(string? fromDay, string toDay) => CountRows("start_count", fromDay, toDay);

    // The rows of one of the two count tables (start_count, update_restart) — same shape, a constant table name.
    private List<StartCountRow> CountRows(string table, string? fromDay, string toDay)
    {
        Flush();
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = $"SELECT day, version, platform, count FROM {table} WHERE day >= $from AND day <= $to " +
                              "ORDER BY day, version, platform;";
            cmd.Parameters.AddWithValue("$from", fromDay ?? string.Empty);
            cmd.Parameters.AddWithValue("$to", toDay);
            var rows = new List<StartCountRow>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new StartCountRow(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3)));
            }

            return rows;
        }
    }

    /// <summary>Starts per day and platform in the range.</summary>
    public IReadOnlyDictionary<(string Day, string Platform), long> ByDayAndPlatform(string? fromDay, string toDay)
        => Rows(fromDay, toDay).GroupBy(r => (r.Day, r.Platform)).ToDictionary(g => g.Key, g => g.Sum(r => r.Count));

    /// <summary>Starts per version and platform in the range.</summary>
    public IReadOnlyDictionary<(string Version, string Platform), long> ByVersionAndPlatform(string? fromDay, string toDay)
        => Rows(fromDay, toDay).GroupBy(r => (r.Version, r.Platform)).ToDictionary(g => g.Key, g => g.Sum(r => r.Count));

    /// <summary>All starts in the range.</summary>
    public long Total(string? fromDay, string toDay) => Rows(fromDay, toDay).Sum(r => r.Count);

    /// <summary>Stops the timer, writes what is buffered and closes the database.</summary>
    public void Dispose()
    {
        _timer?.Dispose();
        Flush();
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _db.Dispose();
        }
    }

    private void FlushFromTimer()
    {
        try
        {
            Flush();
        }
        catch (SqliteException)
        {
            // A busy or full disk: the buffer stays and the next tick tries again. A timer callback must never throw.
        }
        catch (ObjectDisposedException)
        {
            // The store closed between the tick and the write.
        }
    }

    // Adds one count buffer (starts or update restarts) to its table inside the flush's transaction.
    private int WriteCounts(SqliteTransaction tx, string sql, Dictionary<(string Day, string Version, string Platform), long> buffer)
    {
        if (buffer.Count == 0)
        {
            return 0;
        }

        using var cmd = _db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        var d = cmd.Parameters.Add("$d", SqliteType.Text);
        var v = cmd.Parameters.Add("$v", SqliteType.Text);
        var p = cmd.Parameters.Add("$p", SqliteType.Text);
        var c = cmd.Parameters.Add("$c", SqliteType.Integer);
        foreach (var (key, count) in buffer)
        {
            d.Value = key.Day;
            v.Value = key.Version;
            p.Value = key.Platform;
            c.Value = count;
            cmd.ExecuteNonQuery();
        }

        return buffer.Count;
    }

    private static bool IsDigits(string s, int min, int max)
        => s.Length >= min && s.Length <= max && s.All(char.IsAsciiDigit);

    private void Exec(string sql)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
