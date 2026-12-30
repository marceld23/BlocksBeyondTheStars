// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>"Sleep until morning" on the server (#4848): the facade of <see cref="NightSkipSystem"/> (ADR 0019).</summary>
public sealed partial class GameServer : INightSkipHost
{
    private void TickNightSkip(double dt) => _nightSkipSystem.Tick(dt);

    /// <summary>The world rule from <c>SetWorldRulesIntent.NightSkip</c>; empty or unknown = unchanged. Live: the next tick
    /// counts by it.</summary>
    private void ApplyNightSkipRule(string? word)
    {
        if (NightSkipRules.TryParse(word, out var rule))
        {
            Rules.NightSkip = rule;
        }
    }

    /// <summary>The shared clock plus the nights slept through on the active world, in seconds: what counts that world's own days
    /// (a sick day, a night of the police). It runs level with the local hour across a skipped night; the shared clock alone does
    /// not. Nothing else may use it: machines, crops and markets never gain a skipped night.</summary>
    private double LocalCalendarSeconds => (_systemTimeDays * SystemDaySeconds) + (_worlds.Active.SkippedDays * System.Math.Max(60.0, _dayLength));

    // INightSkipHost: each member delegates to the server's own member of the same name.
    IEnumerable<PlayerSession> INightSkipHost.JoinedInActiveWorld() => JoinedInActiveWorld();

    BedPlace? INightSkipHost.LyingIn(PlayerState player) => LyingIn(player);

    bool INightSkipHost.HasNight => _world.Planet?.Void != true && _dayLength > 0;

    double INightSkipHost.LocalDayFraction(Vector3f pos) => LocalDayFraction(pos);

    void INightSkipHost.SkipForwardTo(double fraction, float x)
    {
        _worlds.Active.SkippedDays += (fraction - LocalDayFraction(new Vector3f(x, 0f, 0f)) + 1.0) % 1.0;
        MoveLocalClock(fraction, x);
    }

    string INightSkipHost.Localize(string localeCode, string key) => Localize(localeCode, key);

    /// <summary>Test seam (#4848): the number of the sick day and of the police's night at the bed of somebody.</summary>
    internal (long SickDay, long PoliceNight) LocalDayNumbersForTest(int npcId)
    {
        var npc = _npcs.Find(n => n.Id == npcId)!;
        var bed = npc.Bed!.Value;
        return (_sickDaySystem.LocalDay(npc), _policeNightSystem.NightAt(new Vector3f(bed.X + 0.5f, bed.Y, bed.Z + 0.5f)));
    }

    /// <summary>Test seam (#4848): one tick of the count alone.</summary>
    public void NightSkipTickForTest(double dt) => TickNightSkip(dt);

    /// <summary>Test seam (#4848): a player chooses "Sleep until morning" in the bed at <paramref name="cell"/>.</summary>
    public void SleepUntilMorningForTest(string playerId, Vector3i cell)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleSetSeated(session, new Networking.Messages.SetSeatedIntent
            {
                Lying = true,
                HasCell = true,
                X = cell.X,
                Y = cell.Y,
                Z = cell.Z,
                UntilMorning = true,
            });
        }
    }
}
