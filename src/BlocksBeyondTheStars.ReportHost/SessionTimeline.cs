// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.ReportHost;

/// <summary>One of the four length bands the time charts fold the ten stored buckets into: buckets
/// <paramref name="FirstBucket"/> to <paramref name="LastBucket"/> (inclusive, see <see cref="StartCountStore.BucketStarts"/>),
/// drawn in <paramref name="Colour"/>.</summary>
public sealed record SessionBand(string Label, int FirstBucket, int LastBucket, string Colour);

/// <summary>
/// The session lengths of a range per period (a day, or a week — see <see cref="StartsPeriod"/>): the sessions per
/// length band, the summed play time and the play time per platform. Built from the stored rows only, so a direct length
/// sits in the period of the day its session started and a late one in the period of the day it arrived.
/// </summary>
public sealed class SessionTimeline
{
    /// <summary>The four bands, longest first — the stack order of the chart (bottom first), its legend and the table.
    /// The colours are one blue ramp from light (long) to dark (short), checked as an ordinal ramp against the card surface
    /// <c>#141b33</c> (monotone lightness, visible steps, the darkest step still 2.4:1 against the surface).</summary>
    public static readonly IReadOnlyList<SessionBand> Bands = new SessionBand[]
    {
        new(">1 h", 7, 9, "#b6d5f8"),
        new("10–60 min", 4, 6, "#6aabf1"),
        new("1–10 min", 1, 3, "#257de0"),
        new("<1 min", 0, 0, "#1757ac"),
    };

    private readonly long[][] _perBand;
    private readonly long[] _seconds;
    private readonly Dictionary<(int Period, string Platform), long> _platformSeconds;

    private SessionTimeline(IReadOnlyList<StartsPeriod> periods, long[][] perBand, long[] seconds,
        Dictionary<(int Period, string Platform), long> platformSeconds)
    {
        Periods = periods;
        _perBand = perBand;
        _seconds = seconds;
        _platformSeconds = platformSeconds;
    }

    /// <summary>The periods of the range, oldest first.</summary>
    public IReadOnlyList<StartsPeriod> Periods { get; }

    /// <summary>True when any period holds a session.</summary>
    public bool Any => Enumerable.Range(0, Periods.Count).Any(i => Sessions(i) > 0);

    /// <summary>The band of a stored bucket (an index into <see cref="Bands"/>), or -1 for a bucket outside 0–9.</summary>
    public static int BandOf(int bucket)
    {
        for (int i = 0; i < Bands.Count; i++)
        {
            if (bucket >= Bands[i].FirstBucket && bucket <= Bands[i].LastBucket)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The sessions of period <paramref name="period"/> (direct and late).</summary>
    public long Sessions(int period) => _perBand[period].Sum();

    /// <summary>The sessions of period <paramref name="period"/> in band <paramref name="band"/>.</summary>
    public long InBand(int period, int band) => _perBand[period][band];

    /// <summary>The summed (clamped) session lengths of period <paramref name="period"/>, in seconds.</summary>
    public long Seconds(int period) => _seconds[period];

    /// <summary>The summed session lengths of period <paramref name="period"/> on <paramref name="platform"/>, in seconds.</summary>
    public long Seconds(int period, string platform) => _platformSeconds.GetValueOrDefault((period, platform));

    /// <summary>The summed session lengths of the whole range on <paramref name="platform"/>, in seconds.</summary>
    public long PlatformSeconds(string platform) => _platformSeconds.Where(kv => kv.Key.Platform == platform).Sum(kv => kv.Value);

    /// <summary>The mean session length of period <paramref name="period"/> in seconds; null without sessions.</summary>
    public double? AverageSeconds(int period)
    {
        long count = Sessions(period);
        return count == 0 ? null : (double)Seconds(period) / count;
    }

    /// <summary>The timeline of <paramref name="rows"/> over <paramref name="periods"/>; a row of a day outside the periods
    /// or of a bucket outside 0–9 is left out.</summary>
    public static SessionTimeline From(IReadOnlyList<PlaytimeRow> rows, IReadOnlyList<StartsPeriod> periods)
    {
        var periodOf = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < periods.Count; i++)
        {
            foreach (string day in periods[i].Days)
            {
                periodOf[day] = i;
            }
        }

        long[][] perBand = periods.Select(_ => new long[Bands.Count]).ToArray();
        long[] seconds = new long[periods.Count];
        var platformSeconds = new Dictionary<(int Period, string Platform), long>();
        foreach (var row in rows)
        {
            int band = BandOf(row.Bucket);
            if (band < 0 || !periodOf.TryGetValue(row.Day, out int period))
            {
                continue;
            }

            perBand[period][band] += row.Count;
            seconds[period] += row.Seconds;
            platformSeconds[(period, row.Platform)] = platformSeconds.GetValueOrDefault((period, row.Platform)) + row.Seconds;
        }

        return new SessionTimeline(periods, perBand, seconds, platformSeconds);
    }
}
