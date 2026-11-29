// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4108: during a festival whose effects carry <c>"fireworks": true</c> (the New Year festivals in
/// <c>data/festivals.json</c>) the villages launch fireworks at night by themselves.
/// <list type="bullet">
/// <item><b>Who</b>: every inhabited, named village (never a ruin) with a player on foot within
/// <see cref="FestivalFireworkPlayerRange"/> blocks of its square — at most <see cref="FestivalFireworkMaxVillages"/> at a
/// time, the ones nearest to a player.</item>
/// <item><b>When</b>: the village's local night (the sun below the horizon), a volley of 1–<see cref="FestivalFireworkMaxVolley"/>
/// rockets every <see cref="FestivalFireworkMinGap"/>–<see cref="FestivalFireworkMaxGap"/> s, random per village.</item>
/// <item><b>What</b>: the Signal Pistol's rocket and burst (<see cref="LaunchFirework"/> with no shooter): the same random
/// patterns, the same audience range, the villagers look up. No ping, no VEGA line, nobody's energy or reload.</item>
/// </list>
/// Runtime state only (the next volley per village), checked once a second per world; nothing is saved.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>A village fires while a player on foot is this close to its square.</summary>
    internal const float FestivalFireworkPlayerRange = 200f;

    /// <summary>At most this many villages fire at the same time.</summary>
    internal const int FestivalFireworkMaxVillages = 3;

    /// <summary>The most rockets of one volley.</summary>
    internal const int FestivalFireworkMaxVolley = 3;

    /// <summary>The shortest pause between two volleys of one village, in seconds …</summary>
    internal const double FestivalFireworkMinGap = 8.0;

    /// <summary>… and the longest.</summary>
    internal const double FestivalFireworkMaxGap = 20.0;

    /// <summary>How far from the square's middle a rocket may leave (a well or a statue often stands right there).</summary>
    private const float FestivalFireworkSpread = 3f;

    /// <summary>A village rocket bursts this far along its path at the least …</summary>
    private const float FestivalFireworkMinReach = 28f;

    /// <summary>… and at the most.</summary>
    private const float FestivalFireworkMaxReach = 42f;

    /// <summary>The village rockets rise at least this steeply (degrees above the horizon).</summary>
    private const double FestivalFireworkMinElevation = 72.0;

    private readonly Dictionary<string, double> _festivalFireworkTickAt = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _festivalFireworkNextAt = new(StringComparer.Ordinal);
    private readonly List<(SettlementInstance Village, Vector3f Square, double NearestSq)> _fireworkVillages = new();

    /// <summary>Whether a festival with fireworks is on.</summary>
    internal bool FestivalFireworksOn
        => ActiveFestivals.Any(k => _content.FindFestival(k)?.Effects?.Fireworks == true);

    /// <summary>The once-a-second look of this world: which villages fire, and whose volley is due.</summary>
    private void TickFestivalFireworks(double dt)
    {
        if (_world is null || _settlements.Count == 0)
        {
            return;
        }

        string world = _world.LocationId;
        if (_festivalFireworkTickAt.TryGetValue(world, out double due) && _uptime < due)
        {
            return;
        }

        _festivalFireworkTickAt[world] = _uptime + 1.0;
        if (!FestivalFireworksOn)
        {
            return;
        }

        FindFireworkVillages();
        foreach (var (village, square, _) in _fireworkVillages)
        {
            string key = world + "|" + SettlementPlaceKey(village);
            if (!_festivalFireworkNextAt.TryGetValue(key, out double next))
            {
                _festivalFireworkNextAt[key] = _uptime + (_fireworkRng.NextDouble() * 6.0); // the first volley soon, not all at once
                continue;
            }

            if (_uptime < next)
            {
                continue;
            }

            FireVillageVolley(square);
            _festivalFireworkNextAt[key] = _uptime + FestivalFireworkMinGap
                                           + (_fireworkRng.NextDouble() * (FestivalFireworkMaxGap - FestivalFireworkMinGap));
        }
    }

    /// <summary>The villages that fire now: inhabited, named, at night, with a player on foot near the square — the
    /// <see cref="FestivalFireworkMaxVillages"/> nearest to a player.</summary>
    private void FindFireworkVillages()
    {
        _fireworkVillages.Clear();
        double rangeSq = (double)FestivalFireworkPlayerRange * FestivalFireworkPlayerRange;
        foreach (var s in _settlements)
        {
            if (s.Ruined || s.Name.Length == 0)
            {
                continue;
            }

            var square = SettlementSquareCentre(s);
            double nearest = NearestOnFootSq(square);
            if (nearest <= rangeSq && NightAt(square))
            {
                _fireworkVillages.Add((s, square, nearest));
            }
        }

        _fireworkVillages.Sort((a, b) => a.NearestSq.CompareTo(b.NearestSq));
        if (_fireworkVillages.Count > FestivalFireworkMaxVillages)
        {
            _fireworkVillages.RemoveRange(FestivalFireworkMaxVillages, _fireworkVillages.Count - FestivalFireworkMaxVillages);
        }
    }

    /// <summary>The squared distance from <paramref name="at"/> to the nearest player on foot here (infinity = none).</summary>
    private double NearestOnFootSq(Vector3f at)
    {
        double best = double.PositiveInfinity;
        foreach (var session in JoinedInActiveWorld())
        {
            if (!session.Spectating && !session.OtherSide && OnFootHere(session))
            {
                best = Math.Min(best, WrapDistSq(session.State.Position, at));
            }
        }

        return best;
    }

    /// <summary>Whether the sun is below the horizon at <paramref name="at"/> (the sky's own sun height: noon at 0.5).</summary>
    private bool NightAt(Vector3f at)
        => Math.Sin((LocalDayFraction(at) - 0.25) * Math.PI * 2.0) < -0.05;

    /// <summary>One volley from a village square: 1–<see cref="FestivalFireworkMaxVolley"/> rockets from spots round its
    /// middle, steeply up, bursting at different heights (so they open one after another).</summary>
    private void FireVillageVolley(Vector3f square)
    {
        int count = 1 + _fireworkRng.Next(FestivalFireworkMaxVolley);
        for (int i = 0; i < count; i++)
        {
            var from = new Vector3f(
                square.X + (float)(((_fireworkRng.NextDouble() * 2.0) - 1.0) * FestivalFireworkSpread),
                square.Y + 0.5f,
                square.Z + (float)(((_fireworkRng.NextDouble() * 2.0) - 1.0) * FestivalFireworkSpread));
            double elevation = (FestivalFireworkMinElevation + (_fireworkRng.NextDouble() * (90.0 - FestivalFireworkMinElevation))) * Math.PI / 180.0;
            double heading = _fireworkRng.NextDouble() * Math.PI * 2.0;
            var dir = ((float)(Math.Cos(elevation) * Math.Cos(heading)), (float)Math.Sin(elevation), (float)(Math.Cos(elevation) * Math.Sin(heading)));
            float reach = FestivalFireworkMinReach + ((float)_fireworkRng.NextDouble() * (FestivalFireworkMaxReach - FestivalFireworkMinReach));
            var (burst, openSky) = FireworkPath(from, dir, reach);
            LaunchFirework(null, from, burst, openSky, NewFireworkSeed());
        }
    }

    /// <summary>Test seam: runs this world's festival fireworks look now, ignoring the once-a-second gate and firing every
    /// chosen village at once. Returns how many villages fired.</summary>
    internal int FireFestivalFireworksNowForTest()
    {
        if (_world is null || !FestivalFireworksOn)
        {
            return 0;
        }

        FindFireworkVillages();
        foreach (var (_, square, _) in _fireworkVillages)
        {
            FireVillageVolley(square);
        }

        return _fireworkVillages.Count;
    }
}
