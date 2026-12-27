// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>One body on the travel screen's small system chart (#2745): where its dot goes and how its orbit ring is drawn.
/// Chart units from the star (the chart's centre), +<see cref="Y"/> = the system's +z — the flight chart's orientation.</summary>
public readonly struct OrreryMarker
{
    public OrreryMarker(int index, string id, float x, float y, float dotRadius, float ringRadius, string hostId, int belt = -1)
    {
        Index = index;
        Id = id;
        X = x;
        Y = y;
        DotRadius = dotRadius;
        RingRadius = ringRadius;
        HostId = hostId;
        Belt = belt;
    }

    /// <summary>Index of the body in the list the layout was built from.</summary>
    public int Index { get; }

    public string Id { get; }
    public float X { get; }
    public float Y { get; }
    public float DotRadius { get; }

    /// <summary>The radius of the body's orbit ring around the star, through its dot; 0 = no ring (a moon, a station, a
    /// belt member, or an orbit too small to read).</summary>
    public float RingRadius { get; }

    /// <summary>The body this one is drawn beside (a moon's planet, a station hanging over one); empty for a body drawn
    /// at its own position.</summary>
    public string HostId { get; }

    /// <summary>The belt this body is a member of — its position in <see cref="OrreryLayout.Belts"/>; -1 = none.</summary>
    public int Belt { get; }

    public bool IsSatellite => HostId.Length > 0;
}

/// <summary>An asteroid belt on the small system chart: three or more star-orbiting asteroid bodies sharing one annulus,
/// drawn as one band (chart radii) instead of a ring each — the flight chart's rule.</summary>
public readonly struct OrreryBelt
{
    public OrreryBelt(float inner, float outer)
    {
        Inner = inner;
        Outer = outer;
    }

    public float Inner { get; }
    public float Outer { get; }
}

/// <summary>The result of <see cref="SystemOrreryLayout.Layout"/>.</summary>
public sealed class OrreryLayout
{
    public OrreryLayout(float scale, bool spread, float dotScale, IReadOnlyList<OrreryMarker> markers, IReadOnlyList<OrreryBelt> belts)
    {
        Scale = scale;
        Spread = spread;
        DotScale = dotScale;
        Markers = markers;
        Belts = belts;
    }

    /// <summary>Flight-scene units → chart units, for a chart whose orbits keep their real distances.</summary>
    public float Scale { get; }

    /// <summary>Whether orbits had to move to be readable (<see cref="OrbitSpacing"/>).</summary>
    public bool Spread { get; }

    /// <summary>The size of a planet's dot as a share of what was asked for; below 1 only on a crowded chart.</summary>
    public float DotScale { get; }

    /// <summary>One marker per (non-null) body, in the order of the input list.</summary>
    public IReadOnlyList<OrreryMarker> Markers { get; }

    public IReadOnlyList<OrreryBelt> Belts { get; }
}

/// <summary>
/// The travel screen's small system chart (#2745), laid out from the star map's bodies like the flight system chart
/// (<c>SpaceMap</c>, #623): every body at its real system position × <see cref="SystemBodyLayout.FlightViewScale"/>, the
/// chart centred on the star and fitted with <see cref="SystemChartLayout.FitScale"/>, an orbit ring through every
/// star-orbiting body (<see cref="SystemChartLayout.OrbitRadius"/>/<see cref="SystemChartLayout.ShowRing"/>), a belt as
/// one band. It used to invent its orbits from the list index and set the dots circling at made-up speeds.
/// <para>Orbits too close to the star or to each other are spread (<see cref="OrbitSpacing"/>, #4726); the flight chart shows
/// the real distances.</para>
/// <para>What the flight chart solves with its scene layout, this chart solves itself: a moon's real offset (90 system
/// units) and a station's (500) are a few pixels here, inside their planet's dot. So a moon — and a station or wreck
/// whose dot would touch a planet's — is drawn on a small ring just outside that planet's dot, in the direction it really
/// lies, spread so no two touch. The fit holds that ring back, so every dot stays on the chart.</para>
/// <para>Pure and deterministic (no string hashing): the same bodies always give the same chart.</para>
/// </summary>
public static class SystemOrreryLayout
{
    /// <summary>Clear space between a satellite's dot and its host's, and between two satellites, in chart units (a crowded
    /// chart scales it with its dots).</summary>
    public const float SatelliteGap = 3f;

    /// <summary>Asteroid bodies whose orbit radii lie this close (flight-scene units) share a belt — the flight chart's
    /// <c>SpaceMap.BeltGroupGap</c>.</summary>
    public const float BeltGroupGap = 160f * SystemBodyLayout.FlightViewScale;

    /// <summary>How many asteroid bodies in one annulus make a belt.</summary>
    public const int BeltMinMembers = 3;

    private const float Tau = (float)(Math.PI * 2.0);

    /// <summary>Whether the body circles the star itself (and gets an orbit ring): planets and the landable asteroid
    /// bodies without a parent — the flight chart's rule. A moon carries its planet's id.</summary>
    public static bool OrbitsStar(NetBody? body)
        => body != null && string.IsNullOrEmpty(body.ParentId) && (body.Kind == "Planet" || body.Kind == "AsteroidField");

    /// <summary>The bodies while they are laid out, one entry per body of the input list.</summary>
    private sealed class Chart
    {
        public Chart(IReadOnlyList<NetBody?> bodies)
        {
            int n = bodies.Count;
            Bodies = bodies;
            X = new float[n];
            Z = new float[n];
            Dot = new float[n];
            Rest = new float[n];
            Orbits = new bool[n];
            Host = new int[n];
            Lane = new int[n];
        }

        public IReadOnlyList<NetBody?> Bodies { get; }

        /// <summary>The real place, in flight-scene units from the star.</summary>
        public float[] X { get; }
        public float[] Z { get; }

        /// <summary>The dot's radius as asked for, and without its highlight.</summary>
        public float[] Dot { get; }
        public float[] Rest { get; }

        /// <summary>Whether it circles the star.</summary>
        public bool[] Orbits { get; }

        /// <summary>The body it is drawn beside; -1 = none.</summary>
        public int[] Host { get; }

        /// <summary>Its entry in <see cref="Lanes"/>; -1 = none.</summary>
        public int[] Lane { get; }
        public List<OrbitSpacing.Lane> Lanes { get; } = new();

        public float Distance(int i) => (float)Math.Sqrt((X[i] * X[i]) + (Z[i] * Z[i]));
    }

    /// <summary>One way to draw the bodies: where the orbits go (null = at their real distances) and how big the dots are.</summary>
    private readonly struct Fit
    {
        public Fit(OrbitMap? map, float dotScale, float satelliteScale, float highlight)
        {
            Map = map;
            DotScale = dotScale;
            SatelliteScale = satelliteScale;
            Highlight = highlight;
        }

        public OrbitMap? Map { get; }
        public float DotScale { get; }
        public float SatelliteScale { get; }

        /// <summary>How much of a picked body's extra size is drawn.</summary>
        public float Highlight { get; }
    }

    /// <summary>A placed chart.</summary>
    private readonly struct Placed
    {
        public Placed(float[] x, float[] y, float[] dot, float scale)
        {
            X = x;
            Y = y;
            Dot = dot;
            Scale = scale;
        }

        public float[] X { get; }
        public float[] Y { get; }
        public float[] Dot { get; }
        public float Scale { get; }
    }

    /// <summary>Lays a system out on a round chart of <paramref name="chartHalf"/> (chart units from the star to the rim).
    /// <paramref name="dotRadius"/> is the drawn radius of a body's dot (chart units, independent of the fit);
    /// <paramref name="markerPad"/> is extra room every dot needs around it (a halo). <paramref name="spacing"/> says what to do
    /// with orbits that cannot be told apart; <paramref name="restRadius"/> is the dot's radius without the highlight of a
    /// picked body, when <paramref name="dotRadius"/> has one.</summary>
    public static OrreryLayout Layout(IReadOnlyList<NetBody?> bodies, float chartHalf, float markerPad, Func<NetBody, float> dotRadius,
        OrbitSpacing spacing, Func<NetBody, float>? restRadius = null)
    {
        var chart = Read(bodies, dotRadius, restRadius ?? dotRadius);
        var bands = new List<OrreryBelt>();
        var beltOf = Belts(bodies, chart.Orbits, chart.X, chart.Z, bands);
        FindLanes(chart, beltOf, bands);

        // The fit and the free bodies (stations, wrecks, debris fields) depend on each other: a free body whose dot would
        // touch a planet's joins that planet's satellites, which holds back more room, which shrinks the chart, which can
        // bring the next one into touch. Joining only ever adds, so this settles within one pass per free body. Settled on the
        // dots without a highlight: a picked body must not turn a station into a satellite and so re-lay the orbits.
        Fit fit;
        int pass = 0;
        do
        {
            fit = Choose(chart, chartHalf, markerPad, spacing);
        }
        while (JoinTouching(chart, Place(chart, chart.Rest, chartHalf, markerPad, fit), SatelliteGap * fit.DotScale) && pass++ < bodies.Count);

        var placed = Place(chart, chart.Dot, chartHalf, markerPad, fit);
        for (int b = 0; b < bands.Count; b++)
        {
            bands[b] = new OrreryBelt(Radius(bands[b].Inner), Radius(bands[b].Outer));
        }

        return new OrreryLayout(placed.Scale, fit.Map != null, fit.DotScale, Markers(chart, placed, beltOf), bands);

        float Radius(float real) => fit.Map == null ? real * placed.Scale : fit.Map.Between(real) * placed.Scale * Extent(chart);
    }

    private static Chart Read(IReadOnlyList<NetBody?> bodies, Func<NetBody, float> dotRadius, Func<NetBody, float> restRadius)
    {
        var chart = new Chart(bodies);
        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < bodies.Count; i++)
        {
            chart.Host[i] = chart.Lane[i] = -1;
            var b = bodies[i];
            if (b == null)
            {
                continue;
            }

            chart.X[i] = b.SystemX * SystemBodyLayout.FlightViewScale;
            chart.Z[i] = b.SystemZ * SystemBodyLayout.FlightViewScale;
            chart.Dot[i] = Math.Max(0f, dotRadius(b));
            chart.Rest[i] = Math.Max(0f, restRadius(b));
            chart.Orbits[i] = OrbitsStar(b);
            if (!string.IsNullOrEmpty(b.Id) && !byId.ContainsKey(b.Id))
            {
                byId[b.Id] = i;
            }
        }

        // A body whose parent is a star-orbiting body is that body's satellite (a moon, a derelict hanging over it).
        for (int i = 0; i < bodies.Count; i++)
        {
            var b = bodies[i];
            if (b != null && !chart.Orbits[i] && !string.IsNullOrEmpty(b.ParentId) && byId.TryGetValue(b.ParentId, out int h) && chart.Orbits[h])
            {
                chart.Host[i] = h;
            }
        }

        return chart;
    }

    /// <summary>Sorts the orbits into lanes from the star outward: one per orbit, one per belt with whatever lies inside it. A body
    /// exactly on the star has no direction to move in and gets none.</summary>
    private static void FindLanes(Chart chart, int[] beltOf, List<OrreryBelt> bands)
    {
        var order = new List<int>();
        for (int i = 0; i < chart.Orbits.Length; i++)
        {
            if (chart.Orbits[i] && chart.Distance(i) > 1e-3f)
            {
                order.Add(i);
            }
        }

        order.Sort((a, b) =>
        {
            int c = chart.Distance(a).CompareTo(chart.Distance(b));
            return c != 0 ? c : string.CompareOrdinal(chart.Bodies[a]!.Id, chart.Bodies[b]!.Id);
        });
        foreach (int i in order)
        {
            var lanes = chart.Lanes;
            float r = chart.Distance(i);
            if (lanes.Count == 0 || !lanes[lanes.Count - 1].IsBelt || r > lanes[lanes.Count - 1].Outer)
            {
                bool belt = beltOf[i] >= 0;
                lanes.Add(new OrbitSpacing.Lane
                {
                    Inner = belt ? bands[beltOf[i]].Inner : r,
                    Outer = belt ? bands[beltOf[i]].Outer : r,
                    IsBelt = belt,
                });
            }

            chart.Lane[i] = lanes.Count - 1;
        }
    }

    /// <summary>Decides how the orbits are drawn, on the dots without a highlight: as they are, spread, or crowded.</summary>
    private static Fit Choose(Chart chart, float chartHalf, float markerPad, OrbitSpacing spacing)
    {
        var real = new Fit(null, 1f, 1f, 1f);
        float extent = Extent(chart);
        var lanes = LanesFor(chart, spacing.CrowdedSatelliteScale);
        float room = Room(chart, chart.Rest, chartHalf, markerPad, real);
        if (spacing.Readable(lanes, room / extent))
        {
            return real;
        }

        if (spacing.Nudge(lanes, extent, room) is { } nudged)
        {
            var fit = new Fit(nudged, 1f, 1f, 1f);
            if (spacing.SatellitesCircle || !SatellitesInTheWay(chart, Place(chart, chart.Rest, chartHalf, markerPad, fit), spacing.StarRadius))
            {
                return fit;
            }
        }

        var crowded = spacing.Crowd(lanes, extent,
            k => Room(chart, chart.Rest, chartHalf, markerPad, new Fit(null, k, spacing.CrowdedSatelliteScale, 1f)), out float dotScale);
        return new Fit(crowded, dotScale, spacing.CrowdedSatelliteScale, spacing.CrowdedHighlight);
    }

    private static List<OrbitSpacing.Lane> LanesFor(Chart chart, float crowdedSatelliteScale)
    {
        var dot = Dots(chart, chart.Rest, new Fit(null, 1f, crowdedSatelliteScale, 1f));
        var ringOf = new float[dot.Length];
        SatelliteRings(chart.Host, dot, ringOf, SatelliteGap);
        var lanes = new List<OrbitSpacing.Lane>(chart.Lanes);
        for (int i = 0; i < dot.Length; i++)
        {
            int l = chart.Host[i] >= 0 ? chart.Lane[chart.Host[i]] : chart.Lane[i];
            if (l < 0)
            {
                continue;
            }

            var lane = lanes[l];
            if (chart.Host[i] >= 0)
            {
                lane.Satellites = Math.Max(lane.Satellites, ringOf[chart.Host[i]] + (dot[i] * 0.5f));
            }
            else
            {
                lane.Dot = Math.Max(lane.Dot, dot[i]);
            }

            lanes[l] = lane;
        }

        return lanes;
    }

    /// <summary>Whether a satellite would be drawn on the star or on the orbit of another planet than its own.</summary>
    private static bool SatellitesInTheWay(Chart chart, Placed placed, float starRadius)
    {
        for (int i = 0; i < chart.Host.Length; i++)
        {
            if (chart.Host[i] < 0)
            {
                continue;
            }

            float at = SystemChartLayout.OrbitRadius(placed.X[i], placed.Y[i]);
            if (at < starRadius + placed.Dot[i])
            {
                return true;
            }

            for (int j = 0; j < chart.Host.Length; j++)
            {
                int lane = chart.Lane[j];
                if (lane >= 0 && lane != chart.Lane[chart.Host[i]] && !chart.Lanes[lane].IsBelt
                    && Math.Abs(at - SystemChartLayout.OrbitRadius(placed.X[j], placed.Y[j])) < placed.Dot[i] * 0.5f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The farthest distance drawn, in flight-scene units; what <see cref="SystemChartLayout.FitScale"/> fits.</summary>
    private static float Extent(Chart chart)
    {
        float extent = SystemChartLayout.MinExtent;
        for (int i = 0; i < chart.Host.Length; i++)
        {
            if (chart.Bodies[i] != null && chart.Host[i] < 0)
            {
                extent = Math.Max(extent, chart.Distance(i));
            }
        }

        return extent;
    }

    private static float[] Dots(Chart chart, float[] asked, Fit fit)
    {
        var dot = new float[asked.Length];
        for (int i = 0; i < dot.Length; i++)
        {
            dot[i] = (chart.Rest[i] + ((asked[i] - chart.Rest[i]) * fit.Highlight)) * fit.DotScale * (chart.Host[i] >= 0 ? fit.SatelliteScale : 1f);
        }

        return dot;
    }

    /// <summary>Chart units from the star to <see cref="Extent"/>: the chart without the room its dots need at the rim.</summary>
    private static float Room(Chart chart, float[] asked, float chartHalf, float markerPad, Fit fit)
        => Scale(chart, Dots(chart, asked, fit), new float[asked.Length], chartHalf, markerPad, fit) * Extent(chart);

    private static float Scale(Chart chart, float[] dot, float[] ringOf, float chartHalf, float markerPad, Fit fit)
    {
        float pad = SatelliteRings(chart.Host, dot, ringOf, SatelliteGap * fit.DotScale);
        for (int i = 0; i < dot.Length; i++)
        {
            if (chart.Bodies[i] != null && chart.Host[i] < 0)
            {
                pad = Math.Max(pad, dot[i]);
            }
        }

        return SystemChartLayout.FitScale(chartHalf, OwnPositions(chart.X, chart), OwnPositions(chart.Z, chart), 0f, 0f, pad + markerPad);
    }

    /// <summary>Bodies of their own at their place, satellites on their host's ring, spread.</summary>
    private static Placed Place(Chart chart, float[] asked, float chartHalf, float markerPad, Fit fit)
    {
        int n = asked.Length;
        var dot = Dots(chart, asked, fit);
        var ringOf = new float[n];
        float scale = Scale(chart, dot, ringOf, chartHalf, markerPad, fit);
        float room = scale * Extent(chart);
        var px = new float[n];
        var py = new float[n];
        for (int i = 0; i < n; i++)
        {
            float at = scale, r = chart.Distance(i);
            if (fit.Map != null && chart.Host[i] < 0 && r > 1e-3f)
            {
                at = (chart.Lane[i] >= 0 ? fit.Map.OnLane(chart.Lane[i], r) : fit.Map.Between(r)) * room / r;
            }

            px[i] = chart.X[i] * at;
            py[i] = chart.Z[i] * at;
        }

        PlaceSatellites(chart, dot, ringOf, SatelliteGap * fit.DotScale, px, py);
        return new Placed(px, py, dot, scale);
    }

    /// <summary>Makes every free body whose dot is less than the gap from a planet's a satellite of that planet; true if there was one.</summary>
    private static bool JoinTouching(Chart chart, Placed placed, float gap)
    {
        bool joined = false;
        for (int i = 0; i < chart.Host.Length; i++)
        {
            if (chart.Bodies[i] == null || chart.Orbits[i] || chart.Host[i] >= 0)
            {
                continue;
            }

            int nearest = NearestPrimary(i, placed.X, placed.Y, chart.Orbits, chart.Bodies);
            if (nearest >= 0)
            {
                float dx = placed.X[i] - placed.X[nearest], dy = placed.Y[i] - placed.Y[nearest];
                if (Math.Sqrt((dx * dx) + (dy * dy)) < placed.Dot[i] + placed.Dot[nearest] + gap)
                {
                    chart.Host[i] = nearest;
                    joined = true;
                }
            }
        }

        return joined;
    }

    private static List<OrreryMarker> Markers(Chart chart, Placed placed, int[] beltOf)
    {
        var markers = new List<OrreryMarker>(beltOf.Length);
        for (int i = 0; i < beltOf.Length; i++)
        {
            var b = chart.Bodies[i];
            if (b == null)
            {
                continue;
            }

            float ring = 0f;
            if (chart.Orbits[i] && beltOf[i] < 0)
            {
                float r = SystemChartLayout.OrbitRadius(placed.X[i], placed.Y[i]);
                ring = SystemChartLayout.ShowRing(r) ? r : 0f;
            }

            markers.Add(new OrreryMarker(i, b.Id ?? string.Empty, placed.X[i], placed.Y[i], placed.Dot[i], ring,
                chart.Host[i] >= 0 ? chart.Bodies[chart.Host[i]]!.Id ?? string.Empty : string.Empty, beltOf[i]));
        }

        return markers;
    }

    /// <summary>Fills <paramref name="ringOf"/> with the ring radius (chart units, from the host's centre) of every host with
    /// satellites: just outside the host's dot, and wide enough that neighbouring satellites, spread evenly, never touch.
    /// Returns the room the widest ring plus its dots needs beyond a host's position — 0 without satellites.</summary>
    private static float SatelliteRings(int[] host, float[] dot, float[] ringOf, float gap)
    {
        int n = host.Length;
        Array.Clear(ringOf, 0, n);
        var count = new int[n];
        var widest = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (host[i] >= 0)
            {
                count[host[i]]++;
                widest[host[i]] = Math.Max(widest[host[i]], dot[i]);
            }
        }

        float reach = 0f;
        for (int h = 0; h < n; h++)
        {
            if (count[h] == 0)
            {
                continue;
            }

            float chord = (2f * widest[h]) + gap;
            float ring = dot[h] + widest[h] + gap;
            if (count[h] > 1)
            {
                ring = Math.Max(ring, chord / (2f * (float)Math.Sin(Math.PI / count[h])));
            }

            ringOf[h] = ring;
            reach = Math.Max(reach, ring + widest[h]);
        }

        return reach;
    }

    /// <summary>The coordinates of the bodies drawn at their own position (not beside a host) — what the fit measures.</summary>
    private static float[] OwnPositions(float[] values, Chart chart)
    {
        var list = new List<float>(values.Length);
        for (int i = 0; i < values.Length; i++)
        {
            if (chart.Bodies[i] != null && chart.Host[i] < 0)
            {
                list.Add(values[i]);
            }
        }

        return list.ToArray();
    }

    private static int NearestPrimary(int i, float[] x, float[] z, bool[] primary, IReadOnlyList<NetBody?> bodies)
    {
        int best = -1;
        float bestSq = float.MaxValue;
        for (int j = 0; j < x.Length; j++)
        {
            if (!primary[j] || bodies[j] == null)
            {
                continue;
            }

            float dx = x[i] - x[j], dz = z[i] - z[j];
            float sq = (dx * dx) + (dz * dz);
            if (sq < bestSq || (sq == bestSq && best >= 0 && string.CompareOrdinal(bodies[j]!.Id, bodies[best]!.Id) < 0))
            {
                bestSq = sq;
                best = j;
            }
        }

        return best;
    }

    /// <summary>Puts every satellite on its host's ring, at the angle it really lies at from the host, then spreads the
    /// angles so neighbours keep a dot and a gap apart (evenly, when the real angles crowd too much).</summary>
    private static void PlaceSatellites(Chart chart, float[] dot, float[] ringOf, float gap, float[] px, float[] py)
    {
        int[] host = chart.Host;
        float[] x = chart.X, z = chart.Z;
        int n = host.Length;
        for (int h = 0; h < n; h++)
        {
            if (ringOf[h] <= 0f)
            {
                continue;
            }

            var members = new List<(float Angle, string Id, int Index)>();
            float widest = 0f;
            for (int i = 0; i < n; i++)
            {
                if (host[i] != h)
                {
                    continue;
                }

                float dx = x[i] - x[h], dz = z[i] - z[h];
                // No offset at all (a degenerate save): point away from the star, the way a moon is usually read.
                float angle = (dx * dx) + (dz * dz) > 1e-6f ? (float)Math.Atan2(dz, dx)
                    : (x[h] * x[h]) + (z[h] * z[h]) > 1e-6f ? (float)Math.Atan2(z[h], x[h]) : 0f;
                members.Add((Wrap(angle), chart.Bodies[i]!.Id ?? string.Empty, i));
                widest = Math.Max(widest, dot[i]);
            }

            members.Sort((a, b) =>
            {
                int c = a.Angle.CompareTo(b.Angle);
                return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
            });

            // The angle two neighbours need between them (chord = a dot plus the gap); the ring is wide enough that
            // members.Count of these fit around it.
            float ring = ringOf[h];
            float step = 2f * (float)Math.Asin(Math.Min(1.0, ((2f * widest) + gap) / (2f * ring)));
            var angles = new float[members.Count];
            for (int k = 0; k < members.Count; k++)
            {
                angles[k] = k == 0 ? members[0].Angle : Math.Max(members[k].Angle, angles[k - 1] + step);
            }

            if (members.Count > 1 && angles[members.Count - 1] - angles[0] > Tau - step + 1e-4f)
            {
                for (int k = 0; k < members.Count; k++)
                {
                    angles[k] = members[0].Angle + (k * Tau / members.Count);
                }
            }

            for (int k = 0; k < members.Count; k++)
            {
                int i = members[k].Index;
                px[i] = px[h] + (ring * (float)Math.Cos(angles[k]));
                py[i] = py[h] + (ring * (float)Math.Sin(angles[k]));
            }
        }
    }

    /// <summary>Groups the star-orbiting asteroid bodies by orbit radius; <see cref="BeltMinMembers"/> or more within
    /// <see cref="BeltGroupGap"/> of each other are one belt. Returns each body's belt (its position in
    /// <paramref name="belts"/>), -1 for a body in none; the bands are in
    /// the units of the positions.</summary>
    private static int[] Belts(IReadOnlyList<NetBody?> bodies, bool[] primary, float[] x, float[] z, List<OrreryBelt> belts)
    {
        int n = bodies.Count;
        var beltOf = new int[n];
        for (int i = 0; i < n; i++)
        {
            beltOf[i] = -1;
        }

        var fields = new List<(float R, string Id, int Index)>();
        for (int i = 0; i < n; i++)
        {
            if (primary[i] && bodies[i]!.Kind == "AsteroidField")
            {
                fields.Add(((float)Math.Sqrt((x[i] * x[i]) + (z[i] * z[i])), bodies[i]!.Id ?? string.Empty, i));
            }
        }

        fields.Sort((a, b) =>
        {
            int c = a.R.CompareTo(b.R);
            return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
        });
        int start = 0;
        for (int k = 1; k <= fields.Count; k++)
        {
            if (k < fields.Count && fields[k].R - fields[k - 1].R <= BeltGroupGap)
            {
                continue;
            }

            if (k - start >= BeltMinMembers)
            {
                for (int m = start; m < k; m++)
                {
                    beltOf[fields[m].Index] = belts.Count;
                }

                belts.Add(new OrreryBelt(fields[start].R, fields[k - 1].R));
            }

            start = k;
        }

        return beltOf;
    }

    private static float Wrap(float angle)
    {
        while (angle < 0f)
        {
            angle += Tau;
        }

        while (angle >= Tau)
        {
            angle -= Tau;
        }

        return angle;
    }
}
