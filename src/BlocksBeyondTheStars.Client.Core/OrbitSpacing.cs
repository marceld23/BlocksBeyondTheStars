// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>
/// How a small system chart keeps its orbits readable (#4726): what <see cref="SystemOrreryLayout"/> does with orbits that lie
/// on the star or on each other. Real distances put Sol's Mercury on the travel chart's star and its Mercury and Venus inside
/// the hologram's.
/// <para>
/// <b>Readable</b> = no planet's dot touches the star, and no orbit runs under a neighbour's dot. Such a chart keeps its real
/// distances. Any other one is spread: orbits move just far enough, the order outward and every direction stay, nothing leaves
/// the chart, and a belt moves as one band. When there is not enough room for that — or a moon would stand on the star or on
/// another planet's orbit — the chart is <b>crowded</b>: the dots get as small as it takes for neighbouring planets never to
/// touch, wherever they stand, and for every moon to stay short of the next orbit.
/// </para>
/// <para>Decided on the dots as they are without a highlight, so the chart does not jump when another body is picked.</para>
/// </summary>
public sealed class OrbitSpacing
{
    /// <summary>Clear chart units between the star's disc and a planet's dot. The bigger dot of the
    /// body the player is at uses them up: on the travel chart it can end on the disc's soft edge.</summary>
    public const float StarGap = 3f;

    /// <summary>Clear chart units between neighbours on a crowded chart.</summary>
    public const float OrbitGap = 1f;

    /// <summary>The smallest a crowded chart draws its dots; fuller systems move closer together than the gaps ask.</summary>
    public const float MinDotScale = 0.3f;

    /// <summary>The travel screen's chart: a star of 18 units across, moons as big as planets, everything standing still.</summary>
    public static readonly OrbitSpacing TravelChart = new(9f, 2f / 3f, satellitesCircle: false);

    private const float Slack = 1e-3f;

    /// <param name="starRadius">The radius of the star's disc.</param>
    /// <param name="crowdedSatelliteScale">How big a moon's dot is on a crowded chart, as a share of its usual size — for a chart
    /// that otherwise draws moons as big as planets.</param>
    /// <param name="satellitesCircle">Whether the moons travel around their planets: they then pass every direction, and a neighbour's
    /// orbit under one of them is a matter of a second.</param>
    public OrbitSpacing(float starRadius, float crowdedSatelliteScale, bool satellitesCircle)
    {
        StarRadius = starRadius;
        CrowdedSatelliteScale = crowdedSatelliteScale;
        SatellitesCircle = satellitesCircle;
    }

    public float StarRadius { get; }
    public float CrowdedSatelliteScale { get; }
    public bool SatellitesCircle { get; }

    /// <summary>How much of a picked body's extra size a crowded chart draws. Where the moons stand still a planet at full size
    /// would push its own onto the next orbit.</summary>
    public float CrowdedHighlight => SatellitesCircle ? 1f : 0.5f;

    /// <summary>One orbit around the star, or one belt with everything inside its band. Distances in flight-scene units, dots in
    /// chart units.</summary>
    public struct Lane
    {
        public float Inner, Outer;

        /// <summary>The biggest dot on it.</summary>
        public float Dot;

        /// <summary>How far the satellites of its bodies need the next orbit to stay away, at a crowded chart's dot scale 1.</summary>
        public float Satellites;

        public bool IsBelt;
    }

    /// <summary>Whether the lanes, <paramref name="scale"/> chart units per scene unit, are readable as they are.</summary>
    public bool Readable(IReadOnlyList<Lane> lanes, float scale)
    {
        for (int i = 0; i < lanes.Count; i++)
        {
            float from = i == 0 ? 0f : lanes[i - 1].Outer * scale;
            if ((lanes[i].Inner * scale) - from < Near(lanes, i) - Slack)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The smallest spread that makes the lanes readable inside <paramref name="room"/> chart units, which are
    /// <paramref name="extent"/> scene units; null when they do not fit.</summary>
    public OrbitMap? Nudge(IReadOnlyList<Lane> lanes, float extent, float room)
        => Spread(lanes, extent, room, i => Near(lanes, i));

    /// <summary>Spreads a crowded chart and finds the biggest dots it has room for. <paramref name="roomAt"/> gives the chart
    /// units at a dot scale: smaller dots leave more room at the rim.</summary>
    public OrbitMap Crowd(IReadOnlyList<Lane> lanes, float extent, Func<float, float> roomAt, out float dotScale)
    {
        float low = MinDotScale, high = 1f;
        if (Spread(lanes, extent, roomAt(high), i => Far(lanes, i, high)) is { } all)
        {
            dotScale = high;
            return all;
        }

        for (int step = 0; step < 16; step++)
        {
            float mid = (low + high) * 0.5f;
            if (Needed(lanes, extent, roomAt(mid), i => Far(lanes, i, mid)) <= roomAt(mid))
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        // Too many orbits even for the smallest dots: every gap gives way alike.
        float room = roomAt(low);
        float belts = Needed(lanes, extent, room, _ => 0f);
        float gaps = Needed(lanes, extent, room, i => Far(lanes, i, low)) - belts;
        float share = gaps > 0f ? Math.Min(1f, (room - belts) / gaps) : 1f;
        dotScale = low;
        return Spread(lanes, extent, room, i => Far(lanes, i, low) * share) ?? new OrbitMap(lanes, null, extent);
    }

    /// <summary>What lane <paramref name="i"/> keeps from the one inside it (the star for the first) to be readable.</summary>
    private float Near(IReadOnlyList<Lane> lanes, int i)
        => i == 0 ? StarRadius + lanes[0].Dot + StarGap : Math.Max(lanes[i - 1].Dot, lanes[i].Dot);

    /// <summary>What it keeps on a crowded chart: no two dots can touch, no satellite reaches the other's orbit.</summary>
    private float Far(IReadOnlyList<Lane> lanes, int i, float dotScale)
        => i == 0
            ? StarRadius + (Math.Max(lanes[0].Dot, lanes[0].Satellites) * dotScale) + StarGap
            : (Math.Max(lanes[i - 1].Dot + lanes[i].Dot, Math.Max(lanes[i - 1].Satellites, lanes[i].Satellites)) * dotScale) + OrbitGap;

    private static float Needed(IReadOnlyList<Lane> lanes, float extent, float room, Func<int, float> keep)
    {
        float sum = 0f;
        for (int i = 0; i < lanes.Count; i++)
        {
            sum += keep(i) + ((lanes[i].Outer - lanes[i].Inner) * room / extent);
        }

        return sum;
    }

    /// <summary>Pushes every lane out to the distance it keeps, then, when the last one left the room, back in from the rim.
    /// Lanes that already keep it stay.</summary>
    private static OrbitMap? Spread(IReadOnlyList<Lane> lanes, float extent, float room, Func<int, float> keep)
    {
        if (Needed(lanes, extent, room, keep) > room + Slack)
        {
            return null;
        }

        float scale = room / extent;
        var inner = new float[lanes.Count];
        float edge = 0f;
        for (int i = 0; i < inner.Length; i++)
        {
            inner[i] = Math.Max(lanes[i].Inner * scale, edge + keep(i));
            edge = inner[i] + Width(i);
        }

        edge = room;
        for (int i = inner.Length - 1; i >= 0; i--)
        {
            inner[i] = Math.Min(inner[i], edge - Width(i));
            edge = inner[i] - keep(i);
        }

        for (int i = 0; i < inner.Length; i++)
        {
            inner[i] /= room;
        }

        return new OrbitMap(lanes, inner, extent);

        float Width(int i) => (lanes[i].Outer - lanes[i].Inner) * scale;
    }
}

/// <summary>Where the orbits are drawn, as shares of the chart's room.</summary>
public sealed class OrbitMap
{
    private readonly IReadOnlyList<OrbitSpacing.Lane> _lanes;
    private readonly float[]? _inner;
    private readonly float _extent;

    /// <param name="inner">The inner edge of each lane; null = every lane at its real distance.</param>
    internal OrbitMap(IReadOnlyList<OrbitSpacing.Lane> lanes, float[]? inner, float extent)
    {
        _lanes = lanes;
        _inner = inner;
        _extent = extent;
    }

    /// <summary>A body of lane <paramref name="lane"/> at its real <paramref name="distance"/>: a belt keeps its width.</summary>
    public float OnLane(int lane, float distance)
        => _inner == null ? distance / _extent : _inner[lane] + ((distance - _lanes[lane].Inner) / _extent);

    /// <summary>A body on no orbit (a station): straight lines between the orbits, so it stays between the same two.</summary>
    public float Between(float distance)
    {
        float fromReal = 0f, fromDrawn = 0f;
        for (int i = 0; i < _lanes.Count && _inner != null; i++)
        {
            if (distance <= _lanes[i].Inner)
            {
                return Line(distance, fromReal, _lanes[i].Inner, fromDrawn, _inner[i]);
            }

            if (distance <= _lanes[i].Outer)
            {
                return OnLane(i, distance);
            }

            fromReal = _lanes[i].Outer;
            fromDrawn = OnLane(i, fromReal);
        }

        return Line(distance, fromReal, _extent, fromDrawn, 1f);
    }

    private static float Line(float at, float real0, float real1, float drawn0, float drawn1)
        => real1 <= real0 ? drawn1 : drawn0 + ((drawn1 - drawn0) * Math.Min(1f, (at - real0) / (real1 - real0)));
}
