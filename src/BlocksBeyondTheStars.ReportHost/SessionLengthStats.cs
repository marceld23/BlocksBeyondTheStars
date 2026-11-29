// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.ReportHost;

/// <summary>How many of one platform's starts in a range came with a session length: reported directly, reported late
/// with a later start, or none. The shares are of the starts, capped so the three add up to one (a late length is booked
/// on the day it arrives, so near the edge of a range there can be more lengths than starts); null without starts.</summary>
public sealed record SessionCoverage(long Starts, long Direct, long Late)
{
    /// <summary>The share of the starts with a direct length.</summary>
    public double? DirectShare => Starts == 0 ? null : Math.Min(1.0, (double)Direct / Starts);

    /// <summary>The share of the starts with a late length.</summary>
    public double? LateShare => Starts == 0 ? null : Math.Min(1.0 - DirectShare!.Value, (double)Late / Starts);

    /// <summary>The share of the starts without any length.</summary>
    public double? NoneShare => Starts == 0 ? null : Math.Max(0.0, 1.0 - DirectShare!.Value - LateShare!.Value);
}

/// <summary>
/// The session lengths of one range of the start statistics: the count per length bucket (direct and late apart), the
/// total time the game was open, the average, the bucket that holds the median (the buckets are all that is stored, so
/// the median is only known to its bucket) and per platform the coverage of the starts.
/// </summary>
public sealed class SessionLengthStats
{
    private SessionLengthStats(long[] direct, long[] late, long totalSeconds, IReadOnlyDictionary<string, SessionCoverage> coverage)
    {
        Direct = direct;
        Late = late;
        TotalSeconds = totalSeconds;
        Coverage = coverage;
    }

    /// <summary>Direct reports per bucket (ten entries, <see cref="StartCountStore.BucketStarts"/> order).</summary>
    public IReadOnlyList<long> Direct { get; }

    /// <summary>Late reports per bucket (ten entries).</summary>
    public IReadOnlyList<long> Late { get; }

    /// <summary>All sessions of the range.</summary>
    public long Count => Direct.Sum() + Late.Sum();

    /// <summary>The summed (clamped) length of every session of the range, in seconds.</summary>
    public long TotalSeconds { get; }

    /// <summary>The mean session length in seconds; null without sessions.</summary>
    public double? AverageSeconds => Count == 0 ? null : (double)TotalSeconds / Count;

    /// <summary>The bucket that holds the median session; null without sessions.</summary>
    public int? MedianBucket => MedianBucketOf(Enumerable.Range(0, Direct.Count).Select(i => Direct[i] + Late[i]).ToList());

    /// <summary>The coverage per platform, for every platform of <see cref="StartCountStore.Platforms"/>.</summary>
    public IReadOnlyDictionary<string, SessionCoverage> Coverage { get; }

    /// <summary>The statistics of <paramref name="sessions"/> against the plain starts <paramref name="starts"/> of the
    /// same range (without update restarts — an update restart continues its session, which is reported once).</summary>
    public static SessionLengthStats From(IReadOnlyList<PlaytimeRow> sessions, IReadOnlyList<StartCountRow> starts)
    {
        int buckets = StartCountStore.BucketStarts.Count;
        long[] direct = new long[buckets], late = new long[buckets];
        foreach (var row in sessions.Where(r => r.Bucket >= 0 && r.Bucket < buckets))
        {
            (row.Late ? late : direct)[row.Bucket] += row.Count;
        }

        var coverage = StartCountStore.Platforms.ToDictionary(
            p => p,
            p => new SessionCoverage(
                starts.Where(r => r.Platform == p).Sum(r => r.Count),
                sessions.Where(r => r.Platform == p && !r.Late).Sum(r => r.Count),
                sessions.Where(r => r.Platform == p && r.Late).Sum(r => r.Count)),
            StringComparer.Ordinal);
        return new SessionLengthStats(direct, late, sessions.Sum(r => r.Seconds), coverage);
    }

    /// <summary>The bucket holding the median of the counts per bucket (the lower median for an even count); null when
    /// every bucket is empty.</summary>
    public static int? MedianBucketOf(IReadOnlyList<long> perBucket)
    {
        long n = perBucket.Sum();
        if (n == 0)
        {
            return null;
        }

        long target = (n + 1) / 2;
        long seen = 0;
        for (int i = 0; i < perBucket.Count; i++)
        {
            seen += perBucket[i];
            if (seen >= target)
            {
                return i;
            }
        }

        return perBucket.Count - 1;
    }

    /// <summary>True when every session of <paramref name="bucket"/> is shorter than <paramref name="limitSeconds"/> —
    /// the bucket ends at or below the limit (the open last bucket never is).</summary>
    public static bool IsShorterThan(int bucket, long limitSeconds)
        => bucket >= 0 && bucket + 1 < StartCountStore.BucketStarts.Count && StartCountStore.BucketStarts[bucket + 1] <= limitSeconds;
}
