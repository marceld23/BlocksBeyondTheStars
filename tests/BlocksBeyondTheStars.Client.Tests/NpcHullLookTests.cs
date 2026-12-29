// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4435: the Guardian's drones and UFOs fly the block hulls of the two Guardian ships — the flight view's rules for them
/// (<see cref="NpcHullLook"/>): heading, explosion, brackets, aim pick and the Codex portrait's design, each falling back to
/// what the hand-built model always had; and the hull designs leave the client's cache with the flight.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class NpcHullLookTests
{
    private const float FlightScale = 0.5f; // SpaceView.FlightShipScale

    [Fact]
    public void DronesAndUfos_AreVoxelHullShips_NowLikeTheRaider()
    {
        Assert.True(SpaceTargeting.IsVoxelHullShipKind(SpaceTargeting.Drone));
        Assert.True(SpaceTargeting.IsVoxelHullShipKind(SpaceTargeting.Ufo));
        Assert.True(SpaceTargeting.IsVoxelHullShipKind(SpaceTargeting.BanditShip));
        Assert.False(SpaceTargeting.IsVoxelHullShipKind(SpaceTargeting.Cruiser));
    }

    [Fact]
    public void OnlyAShownHull_TurnsToTheCourse_TheHandBuiltDroneKeepsItsSpin()
    {
        Assert.True(NpcHullLook.FacesCourse(SpaceTargeting.BanditShip, hullShown: false)); // as ever, wedge or hull
        Assert.True(NpcHullLook.FacesCourse(SpaceTargeting.HunterShuttle, hullShown: false));
        Assert.True(NpcHullLook.FacesCourse(SpaceTargeting.Drone, hullShown: true));
        Assert.True(NpcHullLook.FacesCourse(SpaceTargeting.Ufo, hullShown: true));
        Assert.False(NpcHullLook.FacesCourse(SpaceTargeting.Drone, hullShown: false));
        Assert.False(NpcHullLook.FacesCourse(SpaceTargeting.Ufo, hullShown: false));
        Assert.False(NpcHullLook.FacesCourse(SpaceTargeting.Cruiser, hullShown: true));
        Assert.False(NpcHullLook.FacesCourse(null, hullShown: true));
    }

    [Fact]
    public void TheExplosion_KeepsTheOldSizeWithoutAHull_AndGrowsAlittleWithOne()
    {
        Assert.Equal(0.9f, NpcHullLook.ExplosionScale(SpaceTargeting.Drone, hullShown: false));
        Assert.Equal(1.2f, NpcHullLook.ExplosionScale(SpaceTargeting.Ufo, hullShown: false));
        Assert.True(NpcHullLook.ExplosionScale(SpaceTargeting.Drone, hullShown: true) > 0.9f);
        Assert.True(NpcHullLook.ExplosionScale(SpaceTargeting.Ufo, hullShown: true) > 1.2f);
        Assert.Equal(0f, NpcHullLook.ExplosionScale(SpaceTargeting.Cruiser, hullShown: true)); // the view's own table
    }

    [Fact]
    public void ThePortraitDesign_IsTheGuardianShipsHull_ForTheDroneAndTheUfoOnly()
    {
        var content = TestContent.Shared;
        var drone = NpcHullLook.PortraitDesign(content, EnemyCatalog.SpaceDrone);
        var ufo = NpcHullLook.PortraitDesign(content, EnemyCatalog.Ufo);
        Assert.NotNull(drone);
        Assert.NotNull(ufo);
        // The layout's cells less the open hatch, plus any floor the server lays — the hull the server flies.
        int droneCells = content.GetShipLayout(content.GetShip(GuardianShips.Drone)!.Layout)!.Cells.Count;
        int ufoCells = content.GetShipLayout(content.GetShip(GuardianShips.Ufo)!.Layout)!.Cells.Count;
        Assert.True(drone!.X.Length >= droneCells * 9 / 10, $"drone: {drone.X.Length} of {droneCells} layout cells");
        Assert.True(ufo!.X.Length >= ufoCells * 9 / 10, $"UFO: {ufo.X.Length} of {ufoCells} layout cells");
        Assert.True(ufo.X.Length > drone.X.Length);

        Assert.Null(NpcHullLook.PortraitDesign(content, EnemyCatalog.BanditShip));
        Assert.Null(NpcHullLook.PortraitDesign(content, EnemyCatalog.Cruiser));
        Assert.Null(NpcHullLook.PortraitDesign(content, null));
        Assert.Null(NpcHullLook.PortraitDesign(null, EnemyCatalog.SpaceDrone));
    }

    [Fact]
    public void TheCommandersPortrait_IsItsOwnHull_ALayoutThatIsNoShip()
    {
        // #4449: the commander space drone's hull is bigger than the drone's, and no ship carries it.
        var content = TestContent.Shared;
        var commander = NpcHullLook.PortraitDesign(content, EnemyCatalog.SpaceDroneCommander);
        var drone = NpcHullLook.PortraitDesign(content, EnemyCatalog.SpaceDrone)!;
        Assert.NotNull(commander);
        Assert.Null(content.GetShip(GuardianShips.DroneCommanderHull));
        int cells = content.GetShipLayout(GuardianShips.DroneCommanderHull)!.Cells.Count;
        Assert.True(commander!.X.Length >= cells * 9 / 10, $"commander: {commander.X.Length} of {cells} layout cells");
        Assert.True(commander.X.Length > drone.X.Length);

        float commanderR = NpcHullLook.HullRadius(commander, FlightScale);
        Assert.True(commanderR > NpcHullLook.HullRadius(drone, FlightScale), "the commander is the bigger hull");
        float ceiling = NpcHullLook.AimBodyRadius + (NpcHullLook.AimCorridorPerDistance * NpcHullLook.AimPointBlank);
        Assert.InRange(NpcHullLook.AimPickRadius(1f, commanderR), 2.5f, ceiling);
        Assert.True(NpcHullLook.FrameRadius(commander, FlightScale) >= NpcHullLook.FrameRadius(drone, FlightScale));
    }

    [Fact]
    public void ThePortraitDesign_FallsBack_WhenTheContentLacksTheShipsLayout()
    {
        var content = TestContent.Fresh();
        content.GetShip(GuardianShips.Ufo)!.Layout = "no_such_layout";
        Assert.Null(NpcHullLook.PortraitDesign(content, EnemyCatalog.Ufo));
        Assert.NotNull(NpcHullLook.PortraitDesign(content, EnemyCatalog.SpaceDrone));
    }

    [Fact]
    public void TheHullsSizes_FrameAndAim_StayInsideWhatTheServerTakes()
    {
        var content = TestContent.Shared;
        var drone = NpcHullLook.PortraitDesign(content, EnemyCatalog.SpaceDrone)!;
        var ufo = NpcHullLook.PortraitDesign(content, EnemyCatalog.Ufo)!;

        float droneR = NpcHullLook.HullRadius(drone, FlightScale);
        float ufoR = NpcHullLook.HullRadius(ufo, FlightScale);
        Assert.InRange(droneR, 1f, 2.5f);   // a small machine, about the old drone's size
        Assert.True(ufoR > droneR, "the saucer is the bigger hull");

        // The brackets: never below the hand-built models' 2.5, and they follow the design's size.
        Assert.True(NpcHullLook.FrameRadius(drone, FlightScale) >= NpcHullLook.MinFrameRadius);
        Assert.True(NpcHullLook.FrameRadius(ufo, FlightScale) >= NpcHullLook.FrameRadius(drone, FlightScale));
        Assert.Equal(NpcHullLook.MinFrameRadius, NpcHullLook.FrameRadius(null, FlightScale));

        // The aim pick: the body radius without a hull, the hull's up to what the server still accepts at point-blank range.
        float ceiling = NpcHullLook.AimBodyRadius + (NpcHullLook.AimCorridorPerDistance * NpcHullLook.AimPointBlank);
        Assert.Equal(2.5f, NpcHullLook.AimPickRadius(1f, 0f));
        Assert.Equal(2.5f, NpcHullLook.AimPickRadius(0f, droneR)); // the drone fits inside the old body radius
        Assert.InRange(NpcHullLook.AimPickRadius(1f, ufoR), 2.5f, ceiling);
        Assert.Equal(ceiling, NpcHullLook.AimPickRadius(1f, 50f));
        Assert.Equal(5f, NpcHullLook.AimPickRadius(2f, 1f)); // a scaled body keeps its own
    }

    /// <summary>#4766: the slopes and small parts of the Guardians change nothing about their size: the same frame, the same aim.</summary>
    [Theory]
    [InlineData(EnemyCatalog.SpaceDrone)]
    [InlineData(EnemyCatalog.Ufo)]
    [InlineData(EnemyCatalog.SpaceDroneCommander)]
    public void TheTrim_ShowsInThePortrait_AndLeavesTheSizeAsItWas(string enemy)
    {
        var bare = TestContent.Fresh();
        bare.SetShipTrims(null);
        var plain = NpcHullLook.PortraitDesign(bare, enemy)!;
        var trimmed = NpcHullLook.PortraitDesign(TestContent.Shared, enemy)!;
        Assert.InRange(trimmed.X.Length - plain.X.Length, 6, 24);
        Assert.True(trimmed.Shape.Count(s => s != 0) >= plain.Shape.Count(s => s != 0) + 25);
        Assert.Equal(NpcHullLook.HullRadius(plain, FlightScale), NpcHullLook.HullRadius(trimmed, FlightScale));
        Assert.Equal(NpcHullLook.FrameRadius(plain, FlightScale), NpcHullLook.FrameRadius(trimmed, FlightScale));
    }

    [Fact]
    public void HullRadius_IsTheFarthestCellCorner_FromTheCellBoxsMiddle()
    {
        // Two cells side by side: a 2x1x1 box, its corners sqrt(1 + 0.25 + 0.25) from the middle.
        var d = new SpaceShipDesign { X = new[] { 4, 5 }, Y = new[] { 0, 0 }, Z = new[] { 0, 0 }, Block = new ushort[] { 1, 1 } };
        Assert.Equal((float)System.Math.Sqrt(1.5), NpcHullLook.HullRadius(d, 1f), 4);
        Assert.Equal(0f, NpcHullLook.HullRadius(new SpaceShipDesign(), 1f));
        Assert.Equal(0f, NpcHullLook.HullRadius(null, 1f));
    }

    [Fact]
    public void TheFlightsHullDesigns_LeaveWithTheFlight_OtherPilotsShipsStay()
    {
        var space = new SpaceClientState();
        space.EnterSpace(new SpaceState());
        space.OnDesignReady(new SpaceShipDesign { Kind = "ship_remote", Id = "ship:bandit:e7" });
        space.OnDesignReady(new SpaceShipDesign { Kind = "ship_remote", Id = "ship:friend" });
        space.OnDesignReady(new SpaceShipDesign { Kind = "ship_remote", Id = "ship:npc:trader-1" });
        Assert.NotNull(space.RemoteShipDesignFor(SpaceClientState.NpcHullPrefix + "e7"));

        space.OnSpaceClosed();

        Assert.Null(space.RemoteShipDesignFor("bandit:e7"));
        Assert.NotNull(space.RemoteShipDesignFor("friend"));
        Assert.NotNull(space.RemoteShipDesignFor("npc:trader-1"));
    }
}
