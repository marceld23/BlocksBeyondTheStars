// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the skipped night asks of the server beyond <see cref="IServerHost"/> (ADR 0019).</summary>
internal interface INightSkipHost : IServerHost
{
    IEnumerable<PlayerSession> JoinedInActiveWorld();

    /// <summary>The bed a player lies in right now, or null.</summary>
    BedPlace? LyingIn(PlayerState player);

    /// <summary>Whether the active world has day and night: a station deck and a ship's cabin have neither.</summary>
    bool HasNight { get; }

    double LocalDayFraction(Vector3f pos);

    /// <summary>Turns the active world's clock forward to a local time at a longitude and tells everybody there.</summary>
    void SkipForwardTo(double fraction, float x);

    string Localize(string localeCode, string key);
}

/// <summary>
/// "Sleep until morning" (#4848): players who chose it in a bed skip the rest of the night together.
/// <list type="bullet">
/// <item><b>A choice.</b> Lying down alone skips nothing. The wish (<see cref="SetSeatedIntent.UntilMorning"/>) lasts while the
/// player lies in that bed; getting up, dying or being taken away ends it. By day it waits for the evening.</item>
/// <item><b>Who counts.</b> The rule (<see cref="NightSkipRule"/>) is measured against the players on foot on this world: not
/// those in flight, in space, in a train or a speeder, on another world, watching or on the other side.</item>
/// <item><b>What moves.</b> The clock of this world only. The system clock, played seconds and everything that runs on them
/// (machines, crops, yields, respawns, missions) stay where they are.</item>
/// <item><b>Morning</b> is morning at the bed of whoever chose last and has night there. The jump always stays under half a day,
/// so the sky of a client, which takes the short way round, runs forward. Whoever has day at their own bed helps, but does not
/// wake up: their wish waits for the evening there.</item>
/// </list>
/// </summary>
internal sealed class NightSkipSystem
{
    /// <summary>The local times between which a night can be slept through, and the one it ends at. From dusk to morning is less
    /// than half a day.</summary>
    internal const double NightFrom = 0.77;
    internal const double NightUntil = 0.25;
    internal const double MorningAt = 0.26;

    /// <summary>How long everybody has to lie before it is morning: time to get up again.</summary>
    internal const double FallAsleepSeconds = 4.0;

    /// <summary>The least time between two lines about who lies in bed.</summary>
    internal const double TellEverySeconds = 3.0;

    private const int NamesShown = 5;

    private readonly INightSkipHost _host;
    private readonly IGameLogger _log;
    private readonly Dictionary<string, Night> _nights = new(StringComparer.Ordinal);

    internal NightSkipSystem(INightSkipHost host, IGameLogger log)
    {
        _host = host;
        _log = log;
    }

    /// <summary>The state of one world: who wants to sleep (in the order they chose) and what was told last.</summary>
    private sealed class Night
    {
        public readonly List<string> Wishes = new();
        public double AsleepFor;
        public string Told = string.Empty;
        public double ToldAt = double.NegativeInfinity;
    }

    /// <summary>A player lay down, sat down or got up: the old wish ends, and with <paramref name="untilMorning"/> a new one
    /// begins.</summary>
    internal void RestChanged(PlayerSession session, bool untilMorning)
    {
        var p = session.State;
        foreach (var each in _nights.Values)
        {
            each.Wishes.Remove(p.PlayerId);
        }

        if (!untilMorning || _host.Rules.NightSkip == NightSkipRule.Off)
        {
            return;
        }

        if (!_host.HasNight || !OnFoot(session))
        {
            Tell(session, "srv.sleep.no_night");
            return;
        }

        if (_host.LyingIn(p) is not { } bed)
        {
            Tell(session, "ui.rest.bed_taken");
            return;
        }

        string world = _host.World.LocationId;
        if (!_nights.TryGetValue(world, out var night))
        {
            _nights[world] = night = new Night();
        }

        night.Wishes.Add(p.PlayerId);
        if (!NightAt(bed))
        {
            Tell(session, "srv.sleep.still_day");
        }
    }

    /// <summary>Per world and tick: counts who lies in bed and lets the morning come when enough do.</summary>
    internal void Tick(double dt)
    {
        if (!_nights.TryGetValue(_host.World.LocationId, out var night) || night.Wishes.Count == 0)
        {
            return;
        }

        if (_host.Rules.NightSkip == NightSkipRule.Off)
        {
            night.Wishes.Clear();
        }

        var sleepers = Sleepers(night);
        var bed = sleepers.Select(s => _host.LyingIn(s.State)!).LastOrDefault(NightAt);
        if (bed is null)
        {
            night.AsleepFor = 0;
            night.Told = string.Empty;
            return;
        }

        int missing = NightSkipRules.Needed(_host.Rules.NightSkip, _host.JoinedInActiveWorld().Count(OnFoot)) - sleepers.Count;
        if (missing > 0)
        {
            night.AsleepFor = 0;
            TellAll(night, "srv.sleep.waiting", Names(sleepers), missing);
            return;
        }

        TellAll(night, "srv.sleep.soon", Names(sleepers), 0);
        night.AsleepFor += dt;
        if (night.AsleepFor >= FallAsleepSeconds)
        {
            Skip(night, sleepers, bed);
        }
    }

    private void Skip(Night night, List<PlayerSession> sleepers, BedPlace bed)
    {
        double from = _host.LocalDayFraction(bed.Middle);
        var woken = sleepers.Where(s => NightAt(_host.LyingIn(s.State)!)).ToList(); // before the clock moves
        _host.SkipForwardTo(MorningAt, bed.Middle.X);
        foreach (var s in _host.JoinedInActiveWorld())
        {
            Tell(s, woken.Contains(s) ? "srv.sleep.morning" : "srv.sleep.skipped", Names(woken));
        }

        night.Wishes.RemoveAll(id => woken.Any(s => s.State.PlayerId == id));
        night.AsleepFor = 0;
        night.Told = string.Empty;
        _log.Info($"Night skipped on '{_host.World.LocationId}' by {woken.Count} sleeper(s): local time {from:0.00} -> {MorningAt:0.00}.");
    }

    /// <summary>Everybody whose wish still holds; the others are taken off the list.</summary>
    private List<PlayerSession> Sleepers(Night night)
    {
        var sleepers = new List<PlayerSession>();
        for (int i = 0; i < night.Wishes.Count; i++)
        {
            if (_host.FindSessionByPlayerId(night.Wishes[i]) is { } s && s.CurrentLocationId == _host.World.LocationId
                && OnFoot(s) && _host.LyingIn(s.State) is not null)
            {
                sleepers.Add(s);
            }
            else
            {
                night.Wishes.RemoveAt(i--);
            }
        }

        return sleepers;
    }

    /// <summary>Whether a player of the active world counts: a body on the ground of this side of it.</summary>
    private bool OnFoot(PlayerSession s)
        => !s.Watching && !s.OtherSide && s.State.Health > 0f && !s.State.InEva && s.State.InTrain.Length == 0 && s.State.InSpeeder.Length == 0
           && !_host.OffGround(s.State.PlayerId);

    private bool NightAt(BedPlace bed)
    {
        double t = _host.LocalDayFraction(bed.Middle);
        return t >= NightFrom || t < NightUntil;
    }

    private static string Names(List<PlayerSession> sleepers)
        => string.Join(", ", sleepers.Take(NamesShown).Select(s => s.State.Name))
           + (sleepers.Count > NamesShown ? " +" + (sleepers.Count - NamesShown).ToString(CultureInfo.InvariantCulture) : string.Empty);

    /// <summary>Tells everybody on the world, once per change and not more often than <see cref="TellEverySeconds"/>.</summary>
    private void TellAll(Night night, string key, string names, int missing)
    {
        string line = key + "|" + names + "|" + missing.ToString(CultureInfo.InvariantCulture);
        if (night.Told == line || _host.Uptime - night.ToldAt < TellEverySeconds)
        {
            return;
        }

        night.Told = line;
        night.ToldAt = _host.Uptime;
        foreach (var s in _host.JoinedInActiveWorld())
        {
            Tell(s, key, names, missing);
        }
    }

    /// <summary>Sends a line in the player's own language: it names several things, and a token carries only one.</summary>
    private void Tell(PlayerSession session, string key, params object[] args)
        => _host.Send(session, new ServerMessage
        {
            Text = string.Format(CultureInfo.InvariantCulture, _host.Localize(session.Locale, key), args),
        });
}
