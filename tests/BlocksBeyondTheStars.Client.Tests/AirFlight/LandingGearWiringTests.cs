// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>The struts and the ramp of the parked ships in the scene (#4796): what keeps them beside the hull, walkable and free of
/// leaks. The scripts are read as text (<see cref="FlightHudWiringTests.Code"/>).</summary>
public sealed class LandingGearWiringTests
{
    private static string View => FlightHudWiringTests.Code("LandingGearView.cs", "LandingGearView.Build.cs");

    private static string Body(string code, string from, string to)
    {
        int start = code.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, "no " + from);
        int end = code.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, $"no {to} after {from}");
        return code[start..end];
    }

    /// <summary>The landing film measures and copies every child of the hull's root, and a rebuilt hull throws them all away.</summary>
    [Fact]
    public void TheGear_IsNoChildOfTheHull()
    {
        string view = View;
        Assert.Contains("gear.Root.transform.SetParent(transform, false);", view);
        Assert.DoesNotContain("SetParent(gear.Hull", view);
        Assert.Contains("new Vector3(Game.SceneX(origin.X), origin.Y, Game.SceneZ(origin.Z))", view); // over the seam like the hull
    }

    [Fact]
    public void ANewModelOrAnotherLevel_BuildsItAgain()
    {
        string view = View;
        Assert.Contains("if (!ReferenceEquals(gear.Model, model))", view);
        Assert.Contains("gear.Plan = LandingGearPlan.Read(model.GearLegs, model.GearCells, model.GearLadder); Build(gear);", view);
        Assert.Contains("if (detail != _detail)", view);
    }

    [Fact]
    public void AnEmptyGear_HasNoObject()
        => Assert.Matches(@"if \(gear\.Plan\.IsEmpty\) \{ return; \} gear\.Root = new GameObject\(", Body(View, "private void Build(Gear gear)", "private Strut BuildStrut("));

    [Fact]
    public void TheRamp_CarriesAPlayer_AndTheLegsStopNobody()
    {
        string view = View;
        Assert.Contains("AddComponent<BoxCollider>()", Body(view, "private Ramp BuildRamp(", "private Transform Part("));
        Assert.DoesNotContain("Collider", Body(view, "private Strut BuildStrut(", "private Ramp BuildRamp("));
        Assert.DoesNotContain("Collider", Body(view, "private Transform Part(", "private void Pose("));
        Assert.DoesNotContain("CreatePrimitive", view); // primitives bring one along
    }

    /// <summary>One plate for every level of detail, cut where <see cref="Client.AirFlight.LandingGearPose.RampEnd"/> says.</summary>
    [Fact]
    public void TheRampsPlate_EndsOnTheGround()
        => Assert.Contains("b.Plate(half, LandingGearPose.PlateThickness, length, LandingGearPose.RampEnd(length, LandingGearPose.PlateThickness));",
            FlightHudWiringTests.Code("LandingGearMeshes.cs"));

    [Fact]
    public void WhatItMade_IsFreed()
    {
        string view = View;
        string end = Body(view, "private void OnDestroy()", "public void FollowTouchdown(");
        Assert.Contains("DropAll();", end);
        Assert.Contains("_meshes.Release();", end);
        Assert.Contains("ReleasePaint();", Body(view, "private void DropAll()", "public sealed partial class"));
        Assert.Contains("Object.Destroy(mesh);", FlightHudWiringTests.Code("LandingGearMeshes.cs"));
    }

    /// <summary>Another world takes the gear at once; the gear of a hull that nobody flies goes with it.</summary>
    [Fact]
    public void NothingDrawsIn_InAnotherWorldOrWithoutItsHull()
    {
        string view = View;
        Assert.Contains("if (Game.WorldEpoch != _epoch) { _epoch = Game.WorldEpoch; DropAll(); }", view);
        Assert.Contains("if (gear.Hull == null || gear.Since >= LandingGearPose.DrawInSeconds || Game.SpaceViewActive)", view);
        Assert.Contains("if (!seen) { gear.Root.SetActive(false); continue; }", view); // the own hull waits hidden for its film
    }

    /// <summary>A ladder is climbed by its key, not by a collider, and a ramp in the air is ground for somebody who sneaks.</summary>
    [Fact]
    public void ThePlayer_FindsTheLadderAndTheRamp()
    {
        Assert.Contains("return id.IsAir ? Game.Views.LandingGear?.KeyAt(x, y, z)", FlightHudWiringTests.Code("PlayerController.Footing.cs"));
        Assert.Contains("return game.Views.LandingGear?.LadderFaceAt(x, y, z) ?? -1;", FlightHudWiringTests.Code("LadderPlate.cs"));
        string view = View;
        Assert.Contains("\"ladder\" : RampKey", view);
        Assert.Contains("WorldConstants.WrapDeltaX(x - origin.X, Game.Circumference)", view);
    }

    [Fact]
    public void TheRampsKey_SoundsLikeMetal_AndIsNoCover()
    {
        Assert.Contains("private const string RampKey = \"ship_ramp\";", View);
        Assert.Equal(FootstepSurface.MetalCue, FootstepSurface.CueFor("ship_ramp"));
        Assert.Null(FootstepSurface.CoverCueFor("ship_ramp"));
    }

    /// <summary>The landing of somebody else's ship brings its gear out the same way.</summary>
    [Fact]
    public void EveryLandingFilm_TellsTheGear()
    {
        string other = FlightHudWiringTests.Code("ShipTransitView.Cinematic.cs");
        Assert.Contains("Game.Views.LandingGear?.FollowTouchdown(f.Hull, f.Stand.transform, f.T, RemoteDescendSeconds);",
            Body(other, "private bool UpdateRemoteTouchdown(", "private void RemoteImpact("));
        Assert.Contains("Game.Views.LandingGear?.Touched(f.Hull);", Body(other, "private void RemoteImpact(", "private bool UpdateRemoteLiftoff("));
    }

    [Fact]
    public void WithoutCameraMovement_TheLegsDoNotGive()
        => Assert.Contains("LandingGearPose.Spring(gear.Since, !FxKit.CameraMotion)", View);
}
