// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A pilot who flies low over a planet is in its world, but not on its ground (#4790): nothing there meets them, and they meet,
/// find, take and lose nothing. Every test puts the pilot where the same person on foot is met, so the ground itself proves the
/// setup. The pilot of a real flight counts as aboard; the other case is here because no rule may lean on it.
/// </summary>
public sealed class AirborneWorldTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatLiesOnTheGround_StaysThere(bool aboard)
    {
        using var w = World("airdrops");
        var at = w.Player.State.Position;
        w.Server.SpillToGroundForTest(new Vector3i((int)MathF.Floor(at.X), w.Feet, (int)MathF.Floor(at.Z)), "iron_ore", 5);
        TakeOff(w, aboard);

        w.Server.SweepDropPacketsForTest();
        Assert.Single(w.Server.DropPackets);
        Assert.Equal(0, w.Player.State.Inventory.CountOf("iron_ore"));

        Land(w);
        w.Server.SweepDropPacketsForTest();
        Assert.Empty(w.Server.DropPackets);
        Assert.Equal(5, w.Player.State.Inventory.CountOf("iron_ore"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABandit_HoldsNobodyUpInTheAir(bool aboard)
    {
        using var w = World("airbandit", c =>
        {
            c.Rules.PlanetEnemies = AlienActivity.Off;
            c.Rules.Bandits = AlienActivity.Normal;
        });
        w.Player.State.Inventory.Add("iron_ore", 90, 100);
        TakeOff(w, aboard);
        var at = w.Player.State.Position;
        w.Server.SpawnBanditAtForTest(new Vector3f(at.X + 3f, at.Y, at.Z + 3f), NpcLifeWorld.Owner);

        w.Server.Tick(0.1);
        w.Server.Tick(0.1);

        Assert.Equal(0, w.Server.PendingBanditDemandIdForTest(NpcLifeWorld.Owner));
        Assert.Equal(90, w.Player.State.Inventory.CountOf("iron_ore"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMachine_NeitherHuntsNorHurtsThePilot(bool aboard)
    {
        using var w = World("airenemy");
        TakeOff(w, aboard);
        var at = w.Player.State.Position;
        w.Player.State.Health = 80f;
        w.Server.SpawnPlanetEnemyAtForTest(new Vector3f(at.X + 1f, at.Y, at.Z));

        for (int i = 0; i < 10; i++)
        {
            w.Server.TickEnemiesForTest(0.2);
        }

        Assert.Equal(80f, w.Player.State.Health);

        // The same machine beside the same person on foot.
        Land(w);
        for (int i = 0; i < 10 && w.Player.State.Health >= 80f; i++)
        {
            foreach (var enemy in w.Server.PlanetEnemies)
            {
                enemy.Position = new Vector3f(at.X + 1f, at.Y, at.Z);
            }

            w.Server.TickEnemiesForTest(0.2);
        }

        Assert.True(w.Player.State.Health < 80f, "on foot the machine must hurt, or this test proves nothing");
    }

    [Fact]
    public void TheOthers_SeeNoFigureUnderTheShip()
    {
        using var w = World("airpresence");
        var bea = w.Server.AddLocalPlayer("Bea");
        PlayerPresence Seen()
        {
            w.Transport.Sent.Clear();
            w.Server.Tick(0.2);
            return w.Transport.To<PlayerPresence>(bea).First(p => p.PlayerId == NpcLifeWorld.Owner);
        }

        Assert.False(Seen().Stealthed);
        TakeOff(w);
        Assert.True(Seen().Stealthed);
        Land(w);
        Assert.False(Seen().Stealthed);
    }

    [Fact]
    public void Companions_LeaveTheWorldWithThePilot()
    {
        using var w = World("airpets");
        var species = w.Server.SpeciesRoster.First();
        w.Player.State.TamedCreatures.Add(new TamedCreature
        {
            Id = "c1",
            HomeBodyId = w.Server.ActiveLocationId,
            Name = "Flock",
            SpeciesId = species.Id,
            Species = species,
            SizeScale = 1f,
            Bond = 60,
        });
        w.Server.SpawnCompanionsForTest(NpcLifeWorld.Owner);
        Assert.Single(w.Server.CompanionEntitiesForTest(NpcLifeWorld.Owner));

        TakeOff(w);
        w.Server.Tick(0.3);
        Assert.Empty(w.Server.CompanionEntitiesForTest(NpcLifeWorld.Owner));
        Assert.False(w.Server.PlayerWardedByCompanionForTest(NpcLifeWorld.Owner));
        Assert.Single(w.Player.State.TamedCreatures); // still theirs

        Land(w);
        w.Server.SpawnCompanionsForTest(NpcLifeWorld.Owner);
        Assert.Single(w.Server.CompanionEntitiesForTest(NpcLifeWorld.Owner));
    }

    [Fact]
    public void TheRescueFromBelowTheWorld_LeavesAPilotAlone()
    {
        using var w = World("airvoid");
        TakeOff(w);
        var at = w.Player.State.Position;
        int floor = (int)at.Y - w.Server.FloorDepthForTest;
        for (int y = floor + 8; y > floor - 200; y--)
        {
            w.Server.World.SetBlock(new Vector3i((int)MathF.Floor(at.X), y, (int)MathF.Floor(at.Z)), BlockId.Air);
        }

        var below = new Vector3f(at.X, floor - 150, at.Z);
        w.Player.State.Position = below;
        Assert.True(w.Server.IsInVoidForTest(below));

        w.Server.RunVoidRescueForTest();
        Assert.Equal(below, w.Player.State.Position);

        Land(w);
        w.Server.RunVoidRescueForTest();
        Assert.NotEqual(below, w.Player.State.Position);
    }

    [Fact]
    public void LowOverAVillage_NothingIsFound_AndNobodySpeaks()
    {
        using var w = World("airvillage");
        w.Server.StampSettlementForTest("stone_roundhouse_home", NpcLifeWorld.Cx + 2, w.PadY, NpcLifeWorld.Cz + 2);
        var events = new RecordingGameEventListener();
        TakeOff(w);
        w.Server.Tick(1.1);
        w.Server.AddGameEventListener("*", events);
        w.Transport.Sent.Clear();
        int items = w.Player.State.Inventory.Slots.Count(s => s is not null);

        int knowledge = w.Player.State.KnowledgePoints;
        for (int i = 0; i < 60; i++)
        {
            w.Server.Tick(0.25);
        }

        Assert.Empty(events.Events);
        Assert.Equal(knowledge, w.Player.State.KnowledgePoints);
        Assert.Empty(w.Transport.To<DiscoveryLog>(w.Player));
        Assert.Empty(w.Transport.To<AchievementUnlocked>(w.Player));
        Assert.Equal(items, w.Player.State.Inventory.Slots.Count(s => s is not null));
    }

    // --- What the admin sees ---

    [Fact]
    public void TheAdminList_NamesThePilot_AndAJumpToOneEndsOnTheGround()
    {
        using var w = new AdminTestWorld(TestContent.Shared);
        var admin = w.Join("Owner", PlayerRole.WorldAdmin);
        var pilot = w.Join("Justus");
        var ground = pilot.State.Position;
        pilot.Flight.Phase = AirFlightPhase.Airborne;
        pilot.State.Position = new Vector3f(ground.X + 30f, ground.Y + 200f, ground.Z + 30f);

        Assert.Equal(AdminPlayerStates.Airborne, w.Server.AdminRosterForTest(admin).Players.Single(r => r.Name == "Justus").State);

        w.Server.SetAdminModeForTest(admin, true);
        w.Server.AdminJumpForTest(admin, new AdminJumpIntent { PlayerId = pilot.State.PlayerId });
        Assert.InRange(admin.State.Position.X - pilot.State.Position.X, -8f, 8f);
        Assert.True(admin.State.Position.Y < pilot.State.Position.Y - 60f, $"the admin arrived at {admin.State.Position.Y}, the ship flies at {pilot.State.Position.Y}");
    }

    // --- Helpers ---

    private static NpcLifeWorld World(string name, Action<ServerConfig>? configure = null) => new(TestContent.Shared, name, padHalf: 12, configure);

    private static void TakeOff(NpcLifeWorld w, bool aboard = true)
    {
        w.Player.Flight.Phase = AirFlightPhase.Airborne;
        w.Player.State.AboardShip = aboard;
    }

    private static void Land(NpcLifeWorld w)
    {
        w.Player.Flight.Clear();
        w.Player.State.AboardShip = false;
    }
}
