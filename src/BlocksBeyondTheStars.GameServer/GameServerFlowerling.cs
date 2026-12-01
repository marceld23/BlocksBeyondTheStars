// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Damian's flowerling (school club wave 3, #1760) — the two authored temperament traits, kept out of the
/// creature state machine so nothing about rolled species changes:
/// <list type="bullet">
/// <item><b>Angered by mining</b> — every block a player breaks is reported here; a species with
/// <see cref="CreatureSpecies.AngeredByMining"/> within <see cref="MiningAngerRange"/> AND with line of sight
/// takes a <see cref="MiningGrudgeSeconds"/> grudge: its <c>ProvokeTimer</c> runs, so the existing "provoked"
/// path does the rest (it reads as hostile on the client — the grin becomes the maw — chases and bites with its
/// species' damage, and calms down when the timer lapses). Breaking another block in front of it refreshes the
/// grudge.</item>
/// <item><b>Gifts when calm</b> — a calm individual (no grudge, awake) with a player within
/// <see cref="GiftRange"/> whose last block break on this world lies more than <see cref="CalmSecondsForGift"/>
/// ago spills a small present at its feet, at most once per <see cref="GiftCooldownSeconds"/>: berries most of
/// the time, a material block now and then. The player is told once per gift.</item>
/// </list>
/// The trait flags come from <c>data/creatures.json</c>; nothing here is persisted.
/// </summary>
public sealed partial class GameServer
{
    private const float MiningAngerRange = 16f;
    private const double MiningGrudgeSeconds = 60.0;
    private const float MiningWakeRange = 8f;           // #1997: mining this close wakes a sleeping flowerling
    private const double MiningGrudgeChaseSeconds = 15.0; // #1997: an angry flowerling chases twice as long as a hunter
    private const float MiningGrudgeSpeedFactor = 1.4f;  // #1997: …and 40 % faster (a burst of ~4.7, a walk is 6)
    private const double CalmSecondsForGift = 120.0;
    private const float GiftRange = 3f;
    private const double GiftCooldownSeconds = 45.0;
    private const double ItemGiftCooldownSeconds = 300.0; // #4124: one crystal per animal every five minutes at most
    private const double GiftScanInterval = 1.0;

    // #2226: per world — the uptime stands still inside one tick, so one gate let only the first world ever scan.
    private double _nextGiftScanAt { get => _worlds.Active.NextGiftScanAt; set => _worlds.Active.NextGiftScanAt = value; }

    /// <summary>The uptime of each player's last block break, per world ("locationId|playerId").</summary>
    private readonly Dictionary<string, double> _lastBlockBreakAt = new();

    private static readonly string[] GiftMaterials = { "stone", "wood_log", "iron_ore", "copper_ore" };

    private string BreakKey(string playerId) => _world.LocationId + "|" + playerId;

    /// <summary>Called after every block a player breaks (#1760): remembers the break for the gifting rule and
    /// provokes every mining-angered creature that can see the spot.</summary>
    private void CreaturesOnBlockBroken(PlayerSession session, Vector3i pos)
    {
        _lastBlockBreakAt[BreakKey(session.State.PlayerId)] = _uptime;
        if (_creatures.Count == 0)
        {
            return;
        }

        var at = new Vector3f(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);
        // #2001: every break is also a knock on the ground — a sandworm hears it when it happened on the sand sea.
        // Heard from the cell under the broken one (the break itself left air): mining into the sand shakes the sand.
        EmitVibration(new Vector3f(at.X, at.Y - 0.5f, at.Z), VibrationSource.Mining, session.State.PlayerId);
        float range2 = MiningAngerRange * MiningAngerRange;
        foreach (var c in _creatures)
        {
            if (c.IsCompanion || !_speciesById.TryGetValue(c.SpeciesId, out var sp) || !sp.AngeredByMining)
            {
                continue;
            }

            double distSq = WrapDistSq(c.Position, at);
            if (distSq > range2)
            {
                continue;
            }

            // #1997: the noise of mining right beside it wakes a sleeping flowerling (it used to sleep through its own
            // grudge, which then ran out by morning); awake it stays for as long as the grudge lasts.
            bool close = distSq <= MiningWakeRange * MiningWakeRange;
            if (!HasLineOfSight(c.Position, at))
            {
                if (close)
                {
                    c.AwakeOverrideTimer = System.Math.Max(c.AwakeOverrideTimer, CreatureWakeSeconds);
                }

                continue; // it heard it but did not see who
            }

            c.ProvokeTimer = System.Math.Max(c.ProvokeTimer, MiningGrudgeSeconds);
            if (close)
            {
                c.AwakeOverrideTimer = System.Math.Max(c.AwakeOverrideTimer, MiningGrudgeSeconds);
            }
        }
    }

    /// <summary>The gifting scan (#1760), once a second from the creature tick.</summary>
    private void TickCalmGifts(List<PlayerSession> targets)
    {
        if (_uptime < _nextGiftScanAt || _creatures.Count == 0)
        {
            return;
        }

        _nextGiftScanAt = _uptime + GiftScanInterval;
        float range2 = GiftRange * GiftRange;
        foreach (var c in _creatures)
        {
            if (c.IsCompanion || c.ProvokeTimer > 0 || c.FrozenTimer > 0 || _uptime < c.GiftReadyAt
                || !_speciesById.TryGetValue(c.SpeciesId, out var sp) || !sp.GiftsWhenCalm || !SpeciesActive(sp, c.Position))
            {
                continue;
            }

            foreach (var s in targets)
            {
                if (WrapDistSq(s.State.Position, c.Position) > range2)
                {
                    continue;
                }

                if (_lastBlockBreakAt.TryGetValue(BreakKey(s.State.PlayerId), out double last) && _uptime - last < CalmSecondsForGift)
                {
                    continue; // still a miner in its eyes
                }

                var feet = c.Position.ToBlock();
                SpillToGround(feet, new[] { PickGift(c, sp) });
                // #4124: a species' own gift (the Glitzerpferd's crystal) is worth more than berries — a longer pause between two.
                c.GiftReadyAt = _uptime + (string.IsNullOrEmpty(sp.GiftItem) ? GiftCooldownSeconds : ItemGiftCooldownSeconds);
                Send(s, new ServerMessage { Text = GiftText(s.Locale, sp) });
                break;
            }
        }
    }

    /// <summary>What a calm flowerling hands over: berries ×1–2 three times in five, else one material block.
    /// Runtime-random on purpose (like where an animal stands), not seed-reproducible. #4124: a species with its own
    /// <see cref="CreatureSpecies.GiftItem"/> (the Glitzerpferd's crystal) hands over one of that instead.</summary>
    private ItemAmount PickGift(CombatEntity c, CreatureSpecies sp)
    {
        if (!string.IsNullOrEmpty(sp.GiftItem))
        {
            return new ItemAmount(sp.GiftItem, 1);
        }

        var rng = new System.Random(unchecked((int)(_uptime * 1000.0) ^ System.StringComparer.Ordinal.GetHashCode(c.Id)));
        return rng.NextDouble() < 0.6
            ? new ItemAmount("berries", 1 + rng.Next(2))
            : new ItemAmount(GiftMaterials[rng.Next(GiftMaterials.Length)], 1);
    }

    /// <summary>The line a player reads with a calm gift: the flowerling's smile, or (#4124) the species' own sparkle — a
    /// species with its own gift item names itself in it.</summary>
    private string GiftText(string locale, CreatureSpecies sp)
        => string.IsNullOrEmpty(sp.GiftItem)
            ? Localize(locale, "srv.flowerling.gift")
            : Localize(locale, "srv.creature.sparkle_gift").Replace("{name}", sp.Name);

    /// <summary>Test seam (#1760): a creature's remaining grudge / provocation, 0 when calm.</summary>
    public double ProvokeTimerForTest(string creatureId)
    {
        foreach (var c in _creatures)
        {
            if (c.Id == creatureId)
            {
                return c.ProvokeTimer;
            }
        }

        return 0;
    }

    /// <summary>Test seam (#1763): the spawner's full reject list for a named roster species at a spot.</summary>
    public bool SpawnSpotClearForSpeciesTest(string speciesId, Vector3f at)
    {
        int x = (int)System.Math.Floor(at.X), z = (int)System.Math.Floor(at.Z);
        return SpawnSpotClear(_speciesById[speciesId], at, x, z, _generator.SurfaceHeight(_world.Planet, x, z));
    }

    /// <summary>Test seam (#1760): the uptime of the player's last block break on this world, or null.</summary>
    public double? LastBlockBreakForTest(string playerId)
        => _lastBlockBreakAt.TryGetValue(BreakKey(playerId), out double t) ? t : null;

    /// <summary>Test seam (#1760): forces the gift scan and cooldowns as if that much uptime had passed.</summary>
    public void AdvanceGiftClockForTest(double seconds)
    {
        _uptime += seconds;
        _nextGiftScanAt = 0;
    }
}
