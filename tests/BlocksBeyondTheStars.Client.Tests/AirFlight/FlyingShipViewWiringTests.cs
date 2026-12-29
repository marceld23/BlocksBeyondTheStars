// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4794: the ships over a planet as others see them, read from the Unity scripts as text.</summary>
public sealed class FlyingShipViewWiringTests
{
    private static readonly string View = ClientTestPaths.ScriptPartsText("FlyingShipView");

    private static readonly string Hull = ClientTestPaths.ScriptPartsText("FlyingShipHull");

    private static readonly string Parked = ClientTestPaths.ScriptPartsText("LandedShipView");

    [Fact]
    public void TheOwnShip_IsNotDrawnTwice()
        => Assert.Contains("if (id == Game.LocalPlayerId)", LandingPadChooserWiringTests.Method(View, "private void Follow("));

    /// <summary>The land bends away with the distance; a ship that did not would hang high over its horizon.</summary>
    [Fact]
    public void FarShips_BendWithTheLand()
        => Assert.Contains("FarSightView.Bent(Game.ScenePos(", View);

    [Fact]
    public void WhatIsBuilt_IsTakenDownAgain()
    {
        Assert.Contains("DropAll();", LandingPadChooserWiringTests.Method(View, "private void OnDestroy()"));
        Assert.Contains("_designs?.Release();", LandingPadChooserWiringTests.Method(View, "private void OnDestroy()"));
        Assert.Contains("ShipCinematicFx.DestroyWithMeshes(_blocks);", LandingPadChooserWiringTests.Method(Hull, "internal void Destroy()"));
        Assert.Contains("DropShip();", LandingPadChooserWiringTests.Method(ClientTestPaths.ScriptPartsText("AtmosphereFlight"), "private void OnDestroy()"));
    }

    /// <summary>Nobody can stand on a flying ship or be pushed by it.</summary>
    [Fact]
    public void AFlyingShip_HasNoColliders()
    {
        Assert.DoesNotContain("AddComponent<", Hull);
        Assert.DoesNotContain("AddComponent<", View);
    }

    /// <summary>First test flight: "the ship is open at the back". The doorways of a design are air; the ground hangs a door in
    /// them, so every flying hull brings its own, the own ship and the others, over a planet and in space.</summary>
    [Fact]
    public void AFlyingShip_HasItsDoorsShut()
    {
        Assert.Contains("_doors = ShipHatchDoor.BuildAll(_blocks.transform, game.Content, design, cells, _centre);", LandingPadChooserWiringTests.Method(Hull, "internal bool Fit("));
        Assert.Contains("_doors.SetActive(_drawn);", LandingPadChooserWiringTests.Method(Hull, "private void Draw()")); // not in the pilot's window
        string space = ClientTestPaths.ScriptPartsText("SpaceView");
        Assert.Contains("CloseDoors(vox.transform, rd, blocks, pivot);", space);
        Assert.Contains("var hatch = ShipHatchDoor.PlanFor(Game.Content, d, cells, _shipShapes);", space);
        string door = ClientTestPaths.ScriptPartsText("ShipHatchDoor");
        Assert.Contains("SpaceDoors.HatchOf(design), ownerDoors)", LandingPadChooserWiringTests.Method(door, "public static ShipHatch.Plan PlanFor(GameContent"));
        Assert.Contains("SpaceDoors.DoorsOf(design)", LandingPadChooserWiringTests.Method(door, "public static GameObject BuildAll("));
    }

    [Fact]
    public void AWeakDevice_DrawsTheNearestFew()
    {
        Assert.Contains("private const int FewHulls = 8;", View);
        Assert.Contains("_near.Sort(NearestFirst);", View);
        Assert.Contains("mayBuild = !Fit(ship);", View);
    }

    /// <summary>The parked hull goes when the flight has its own there, and no film takes it.</summary>
    [Fact]
    public void ALiftOff_LeavesNoFrameWithoutAShip()
    {
        Assert.Contains("!Game.LandedShips.ContainsKey(kv.Key) && !WaitsForItsFlight(kv.Key)", Parked);
        Assert.Contains("Game.Airborne && Game.Views.AirFlight is { ShipTransform: null }", Parked);
        Assert.Contains("if (transitions == null || Game.Air.Airborne)", Parked);
    }

    /// <summary>Whoever sits in a ship over this planet does not stand on the ground as well.</summary>
    [Fact]
    public void APilotsFigure_LeavesTheGround()
        => Assert.Contains("Game.Air.Ships.All.ContainsKey(kv.Key)", ClientTestPaths.ScriptPartsText("RemotePlayers"));
}
