// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The pilot in the open cockpit (#4785) and the view from the seat (#4786) in the Unity client, read as text because the
/// pull request checks never compile it.</summary>
public sealed class OpenCockpitWiringTests
{
    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    private static string Pilot => Script("OpenCockpitPilot.cs");

    private static string View => Script("FlightCockpitView.cs");

    private static string Method(string text, string head)
    {
        int start = text.IndexOf(head, StringComparison.Ordinal);
        Assert.True(start >= 0, head);
        int depth = 0;
        for (int i = text.IndexOf('{', start); i < text.Length; i++)
        {
            depth += text[i] == '{' ? 1 : text[i] == '}' ? -1 : 0;
            if (depth == 0)
            {
                return text.Substring(start, i - start + 1);
            }
        }

        return text.Substring(start);
    }

    [Fact]
    public void EveryPlaceThatFliesAShip_PutsItsPilotIn()
    {
        Assert.Contains("OpenCockpitPilot.Attach(_shipVox.parent.gameObject", Method(Script("SpaceView.Scene.cs"), "private void RebuildShipVoxels()")); // the build and each block edit
        Assert.Contains("OpenCockpitPilot.Attach(vox, Game.Content, rd)", Script("SpaceView.Entities.cs"));
        Assert.Contains("OpenCockpitPilot.Attach(_stand", Script("TransitionDirector.Shot.cs"));
        Assert.Contains("OpenCockpitPilot.Attach(voxel, Game.Content, design)", Script("ShipTransitView.cs"));
        Assert.Contains("SeatPilot(root, model);", Script("ShipTransitView.Cinematic.cs"));
        Assert.Contains("SeatPilot(f.Stand, model);", Script("ShipTransitView.Cinematic.cs"));
        Assert.Contains("OpenCockpitPilot.Attach(voxel, _game.Content, design)", Script("CutsceneStage.cs"));
    }

    /// <summary>A parked ship is empty: its owner walks about.</summary>
    [Fact]
    public void AParkedShip_AndTheShipOnItsStand_HaveNoPilot()
    {
        foreach (string file in new[] { "LandedShipView.cs", "ShipPreviewRig.cs" })
        {
            Assert.DoesNotContain("OpenCockpitPilot", Script(file));
        }
    }

    [Fact]
    public void WhoIsSeen_FollowsTheRules()
    {
        Assert.Contains("OpenPilotRules.OwnShown(_view._eva, _view._shipDestroyed, FirstPersonFlight())", View);
        Assert.Contains("OpenPilotRules.OtherShown(rp.Eva, rp.Parked)", Script("SpaceView.Entities.cs"));
        Assert.Contains("OpenPilotRules.TransitionShown(_mode == ShotMode.Outside, _toEye, _blend)", Script("TransitionDirector.Shot.cs"));
        Assert.Contains("ShowPilot();", Method(Script("TransitionDirector.Touchdown.cs"), "private void UpdateTouchdown("));
        Assert.Contains("ShowPilot();", Method(Script("TransitionDirector.Liftoff.cs"), "private void UpdateLiftoff("));
    }

    /// <summary>Another pilot's hull was meshed once and kept for good, so a ship they changed or swapped stayed the old one.</summary>
    [Fact]
    public void AChangedShipOfAnotherPilot_IsBuiltAgain()
    {
        string entities = Script("SpaceView.Entities.cs");
        Assert.Contains("!ReferenceEquals(av.Design, rd)", entities);
        Assert.Contains("av.Design = rd;", entities);
    }

    /// <summary>All figures share the meshes of their parts. A hull that is destroyed with its meshes lets its pilot go first.</summary>
    [Fact]
    public void AHullDestroyedWithItsMeshes_LetsThePilotGoFirst()
    {
        string destroy = Method(Script("ShipCinematicFx.cs"), "public static void DestroyWithMeshes(");
        int leave = destroy.IndexOf("OpenCockpitPilot.Leave(root);", StringComparison.Ordinal);
        Assert.InRange(leave, 0, destroy.IndexOf("foreach", StringComparison.Ordinal));
        Assert.Contains("SetParent(null, false);", Method(Pilot, "private void DropFigure()"));
    }

    [Fact]
    public void FirstPerson_SitsInTheSeat_WithTheOwnHullInView()
    {
        Assert.Contains("HideHull(inside && seat == null);", View);
        Assert.Contains("bool scene = inside && seat == null", View); // no 3D cockpit round an open seat
        Assert.Contains("CockpitShown |= seat != null;", View);       // and no motion blur on the nose
        Assert.Contains("settings == null || settings.FlightCockpit ? OpenCockpitPilot.On(view._ship) : null", View);
        Assert.Contains("seat.PlaceEye(Camera.transform, view);", Method(Script("SpaceView.Flight.cs"), "private void PlaceFirstPersonCamera("));
        Assert.Contains("transform.localRotation = view;", Method(Pilot, "internal void PlaceEye("));
        Assert.DoesNotContain("nearClipPlane", Pilot);
    }

    /// <summary>#4784: aboard gives air; light, weather and sound ask for a roof.</summary>
    [Fact]
    public void LightWeatherAndSound_AskForACabin_NotForBeingAboard()
    {
        string space = Script("GameBootstrap.Space.cs");
        Assert.Contains("public bool InCabin => ShipShelter.InCabin(Aboard, InOpenCockpit || Airborne);", space);
        Assert.Contains("!s.OpenCockpit(Content) || ShipShelter.RoofedAt(", Method(space, "public bool LandedShipCovers("));
        Assert.Contains("if (InCabin && !CaptureLens.HasValue)", Method(Script("GameBootstrap.Environment.cs"), "private bool ComputeExposedToSky()"));
        Assert.Contains("if (InCabin)", Method(Script("GameBootstrap.Environment.cs"), "private bool ComputeAtHome()"));
        string mix = Script("ClientAudio.Mix.cs");
        Assert.Contains("ListenerRoofed() => Game != null && (Game.InCabin || !Game.ExposedToSky);", mix);
        Assert.Contains("Game.InCabin && OnPlanet() && weatherBedId is", mix);
        foreach (string file in new[] { "ClientAudio.Mix.cs", "AmbientParticles.cs", "CloudSea.cs", "MistCards.cs", "VolumetricSunLight.cs", "AtmosphereProbe.cs" })
        {
            Assert.DoesNotContain("Game.Aboard", Script(file));
        }

        Assert.Contains("_openCockpit = null;", Method(Script("LandedShipView.cs"), "public void Set(")); // a changed block is read again
    }

    [Fact]
    public void AnOpenShip_ShowsItsSeatOnASpacewalk_ShootsFromItsWings_AndOffersNoVisit()
    {
        Assert.Contains("return ShipHatch.ForOpenSeat(seat);", Script("ShipHatchDoor.cs"));
        Assert.Contains("ShipHatchDoor.PlanFor(Game.Content, d, cells, _shipShapes)", Script("SpaceView.Scene.cs"));
        Assert.Contains("open != null ? open.WingMuzzle(side)", Script("SpaceFx.cs"));
        Assert.Contains("oneSeat: HasOneSeat(dock?.Partner)", Script("SpaceView.Docking.cs"));
    }

    [Fact]
    public void ItHasNoStateInTheFlightView_AndMakesNoGarbagePerFrame()
    {
        Assert.DoesNotContain("OpenCockpitPilot _", ClientTestPaths.ScriptPartsText("SpaceView"));
        Assert.DoesNotContain("OpenCockpitPilot _", ClientTestPaths.ScriptPartsText("TransitionDirector"));
        string frame = Method(Pilot, "private void LateUpdate()");
        Assert.Contains("Time.unscaledTime >= _next", frame);
        foreach (string text in new[] { frame, Method(View, "private void ShowPilot()"), Method(Pilot, "internal bool SeesPast(") })
        {
            Assert.DoesNotContain("GetComponentsInChildren", text);
            Assert.DoesNotContain("=> ", text); // no closure
            Assert.DoesNotContain("new List", text);
        }
    }
}
