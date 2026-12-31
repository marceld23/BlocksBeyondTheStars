// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the police's nights need from the server (implemented explicitly by <see cref="GameServer"/>).</summary>
internal interface IPoliceNightHost
{
    long WorldSeed { get; }

    /// <summary>The shared clock in seconds plus the nights slept through on this world (#4848).</summary>
    double CalendarSeconds { get; }

    /// <summary>Seconds of one day of the active world.</summary>
    double DayLength { get; }

    double LocalDayFraction(Vector3f pos);

    /// <summary>The place key of the settlement this person keeps the night watch in, or null where nobody does.</summary>
    string? RoundPlace(GameServer.ServerNpc npc);

    /// <summary>Whether a player stands at this officer's counter with a caught robber to report.</summary>
    bool ReportWaits(GameServer.ServerNpc npc);
}

/// <summary>
/// The police at night (#4741): the officer of a city walks the watch's round on about five nights of seven, besides the
/// two residents, and is back at the counter a little later the morning after; a repaired Guardian
/// (<see cref="RepairedGuardian"/>) stands in about one station of three and walks every night.
/// <list type="bullet">
/// <item><b>One draw per night</b>, keyed to the evening it began on, so nothing changes at midnight. Stable: every player
/// sees the same, nothing is stored.</item>
/// <item><b>The counter is not left empty</b> while a player waits there with a caught robber, from the evening to the morning:
/// the officer comes back (or gets up), and goes on afterwards. Anybody can talk to him on the round, too.</item>
/// </list>
/// The walking itself is the night watch's (<c>GameServerSettlementWork.cs</c>).
/// </summary>
internal sealed class PoliceNightSystem
{
    /// <summary>The local day fraction until which the officer sleeps after a night on the round.</summary>
    internal const double SleepsUntil = 0.34;

    private readonly IPoliceNightHost _host;

    public PoliceNightSystem(IPoliceNightHost host) => _host = host;

    /// <summary>The share of the nights an officer walks. Tests set 0 or 1.</summary>
    internal double NightShare { get; set; } = 5.0 / 7.0;

    /// <summary>The share of the stations with a repaired Guardian. Tests set 0 or 1.</summary>
    internal double GuardianShare { get; set; } = 1.0 / 3.0;

    /// <summary>Whether the station of this place has a repaired Guardian: a draw of its own, the same for ever.</summary>
    public bool HasGuardian(string placeKey) => StableHashing.Unit("police_guardian:" + placeKey, _host.WorldSeed) < GuardianShare;

    /// <summary>Whether the officer of this place walks in the night <paramref name="night"/>.</summary>
    internal bool WalksIn(string placeKey, long night)
        => StableHashing.Unit("police_night:" + placeKey + ":" + night.ToString(CultureInfo.InvariantCulture), _host.WorldSeed) < NightShare;

    /// <summary>The number of the night at a spot: the same from noon to noon, one more the next evening.</summary>
    internal long NightAt(Vector3f pos)
    {
        // That clock counted in days of this world runs level with the local hour: their difference steps at midnight.
        double t = _host.LocalDayFraction(pos);
        double day = Math.Floor((_host.CalendarSeconds / Math.Max(60.0, _host.DayLength)) - t + 1e-6);
        return (long)day + (t >= 0.5 ? 1 : 0);
    }

    /// <summary>The phase of an officer or a repaired Guardian where the police's night rules it, else null (the ordinary
    /// day). The hours are the person's own; the clock is the one at the counter, wherever the round has led.</summary>
    public GameServer.NpcPhase? PhaseFor(GameServer.ServerNpc npc, double eveningStart, double nightStart, double nightEnd)
    {
        bool machine = npc.Job == RepairedGuardian.Job;
        if (!machine && npc.Job != CityPosts.PoliceOfficer)
        {
            return null;
        }

        double t = _host.LocalDayFraction(npc.Work);
        bool night = t >= nightStart || t < nightEnd;
        if (machine)
        {
            return night && _host.RoundPlace(npc) is not null ? GameServer.NpcPhase.NightRound : GameServer.NpcPhase.Day;
        }

        bool morning = t < SleepsUntil;
        if ((night || morning || t >= eveningStart) && _host.ReportWaits(npc))
        {
            return GameServer.NpcPhase.Day;
        }

        if (!night && !morning)
        {
            return null;
        }

        if (_host.RoundPlace(npc) is not { } place || !WalksIn(place, NightAt(npc.Work)))
        {
            return null;
        }

        return night ? GameServer.NpcPhase.NightRound : GameServer.NpcPhase.Night;
    }

    /// <summary>The stop of a loop of <paramref name="stops"/> that lies farthest from those already taken (the first of
    /// several).</summary>
    internal static int FarthestStart(IReadOnlyCollection<int> taken, int stops)
    {
        int best = 0, bestGap = -1;
        for (int i = 0; i < stops; i++)
        {
            int gap = stops;
            foreach (int t in taken)
            {
                int d = Math.Abs(i - t);
                gap = Math.Min(gap, Math.Min(d, stops - d));
            }

            if (gap > bestGap)
            {
                (best, bestGap) = (i, gap);
            }
        }

        return best;
    }
}
