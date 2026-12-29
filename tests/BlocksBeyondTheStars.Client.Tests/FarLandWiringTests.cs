// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4792: the seams of the land built ahead — which view the player sees, who may touch the shaders, what a change of world
/// keeps and what the server hears. The scripts are read as text (the UI wiring guards' pattern).</summary>
public sealed class FarLandWiringTests
{
    private static string Script(string name) => File.ReadAllText(
        Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    /// <summary>The text from a declaration to the line that closes it.</summary>
    private static string Method(string file, string declaration)
    {
        string code = Script(file);
        int at = code.IndexOf(declaration, StringComparison.Ordinal);
        Assert.True(at >= 0, $"{declaration} is gone from {file}");
        int end = code.IndexOf("\n        }", at, StringComparison.Ordinal);
        return code.Substring(at, end - at);
    }

    private static void InOrder(string text, params string[] parts)
    {
        int at = 0;
        foreach (string part in parts)
        {
            int found = text.IndexOf(part, at, StringComparison.Ordinal);
            Assert.True(found >= 0, $"'{part}' is missing or stands too early");
            at = found + part.Length;
        }
    }

    [Fact]
    public void AChangeOfWorldSwapsTheViews_KeepsTheAimedLand_OrStartsAnew()
        => InOrder(Method("FarLandApproach.cs", "internal void OnWorldReset(string locationId)"),
            "_standby.Holds(locationId)", "_standby.Promote(seen);", "Game.FarView = _standby;", "_standby = seen;", "seen.Demote();",
            "else if (seen != null && seen.Holds(locationId))", "seen.AwaitWorldInfo();", "else", "Game.FarView?.ResetWorld();");

    [Fact]
    public void TheViewStandingBy_TouchesNoShaderGlobal_NoCameraAndNoServer()
    {
        string update = Method("FarTerrainView.cs", "private void Update()");
        InOrder(update, "if (_standby)", "BuildAhead();", "return;", "Shader.SetGlobalVector(MaskParamsId");
        InOrder(Method("FarTerrainView.cs", "private void Start()"), "if (!_standby)", "AddComponent<GiantTreeEdgeView>()", "if (!_standby)",
            "Shader.SetGlobalTexture(MaskTexId, _mask);");
        InOrder(Method("FarTerrainView.cs", "private void OnDestroy()"), "if (_standby)", "return;", "Shader.SetGlobalVector(", "Camera.farClipPlane");
        InOrder(Method("FarTerrainView.cs", "private void ApplyInfo()"), "if (!_standby)", "PublishSeaKind();");
        Assert.Contains("if (_subscribed || _standby || Game?.Network == null)", Script("FarTerrainView.cs"));

        string ahead = Method("FarTerrainView.Approach.cs", "private void BuildAhead()");
        foreach (string other in new[] { "Shader.", "RequestTiles", "RefreshMask", "EnsureFarClip" })
        {
            Assert.DoesNotContain(other, ahead);
        }

        // What was left out while standing by is caught up with, before the server's description can come.
        InOrder(Method("FarTerrainView.Approach.cs", "internal void Promote("), "_standby = false;", "Shader.SetGlobalTexture(MaskTexId, _mask);",
            "PublishSeaKind();", "Subscribe();");
        InOrder(Method("FarTerrainView.Approach.cs", "internal void Demote()"), "_standby = true;", "Unsubscribe();", "ResetWorld();");
    }

    [Fact]
    public void TheServersDescriptionKeepsThePatches_AndARepaintDoesToo()
    {
        InOrder(Method("FarTerrainView.cs", "private void TakeInfo("), "FarLandMatch.SameLand(_info, info)", "Adopt(info);", "return;", "ClearPatches();");
        string adopt = Method("FarTerrainView.Approach.cs", "private void Adopt(");
        InOrder(adopt, "FarLandMatch.ChangedGround(_info, info)", "_info = info;", "_epoch++;", "DropJobs();", "FarLandMatch.Touches(", "Dirty = true;",
            "_source = null;", "ApplyInfo();");
        Assert.DoesNotContain("ClearPatches", adopt);
        Assert.DoesNotContain("ClearPatches", Method("FarTerrainView.cs", "public void InvalidateBlockColors()"));
        Assert.Contains("_requestTimer > 0f || _prebuilt ||", Script("FarTerrainView.cs")); // no tiles for a world the server has not named
    }

    [Fact]
    public void ALapMovesTheRootAndNotTheKeys()
    {
        string shift = Method("FarTerrainView.Approach.cs", "public void ShiftScene(");
        InOrder(shift, "_sceneOffset += delta;", "_maskOriginCx = int.MinValue;", "_root.position += delta;");
        Assert.DoesNotContain("_patches", shift);
        string view = Script("FarTerrainView.cs");
        Assert.Contains("Plan(p - _sceneOffset);", view);
        Assert.Contains("_sceneOffset + new Vector3(job.Key.OriginX, 0f, job.Key.OriginZ)", view);
        InOrder(Method("FarLandApproach.cs", "public void ShiftScene("), "Game.FarView.ShiftScene(delta);", "_underlay.ShiftScene(delta);");
    }

    [Fact]
    public void InTheAirTheLandReachesFar_WhateverTheSetting()
    {
        Assert.Contains("FarViewBlocksNow", Script("GameBootstrap.ChunkStreaming.cs"));
        Assert.Contains("FarViewBlocksNow", Script("LandmarkSilhouetteView.cs"));
        Assert.Contains("FarViewRange.Effective(AirSight.FarView(RangeSetting, LandAsked), HighDetails.Active)", Script("FarTerrainView.Approach.cs"));
        Assert.Contains("ClientSettings.FarViewLightDevice && LandAsked", Script("FarTerrainView.Approach.cs"));
        Assert.Contains("new Vector4(p.x, ring, p.z, Game.FarLandEndNow)", Script("FarTerrainView.cs"));
        Assert.Contains("geo.MinY - FarBend.MaxDrop", Script("FarTerrainView.cs"));
        Assert.Contains("nearPlayer && FarBend.NearChunkCovers(Game.Airborne, y, surface)", Script("FarTerrainView.Mask.cs"));
        InOrder(Method("UiSettings.Graphics.cs", "private void SetFarView("), "boot.FarView?.SetRange(", "boot.Views.FarLand?.SetRange(");
    }

    [Fact]
    public void TheServerHearsOfTheApproach_NeverInTheAirOrInAPausedWorld()
    {
        string report = Method("FarLandApproach.cs", "private void Report()");
        InOrder(report, "!Game.CanFlyOverPlanets || Game.WorldPaused || Game.Air.Airborne || Entering", "return;",
            "ahead == _told", "return;", "_told = ahead;", "SendAtmosphereApproach(ahead,");
        Assert.Contains("ReportSeconds = 5f", Script("FarLandApproach.cs"));
        InOrder(Method("FarLandApproach.cs", "private void StopListening()"), "BodyLandInfoReceived -= OnBodyLand;");
        InOrder(Method("FarLandApproach.cs", "private void OnDestroy()"), "StopListening();", "Changed -= OnRepainted;");
    }

    [Fact]
    public void TheUnderlayShowsInTheAirOnly_InTheFarLandsOwnMaterial()
    {
        string frame = Method("FarUnderlayView.cs", "private void LateUpdate()");
        InOrder(frame, "Game.Airborne", "far.AllBuilt", "Show(false);", "return;", "CutOut(", "far.SharedMaterial", "Show(true);");
        Assert.Contains("gameObject.AddComponent<FarUnderlayView>();", Script("FarLandApproach.cs"));
    }

    [Fact]
    public void TheLandAhead_IsBuiltWhereTheDiveArrives()
    {
        Assert.Contains("Space.PlaceUnderNose(body, ship - target.Pos, nose, target.Radius, out _, out float x, out float z);", Method("FarLandApproach.cs", "private void Look()"));
        Assert.Contains("view.PlaceUnderNose(body, offset, nose, target.Radius,", Method("DiveRing.cs", "private void Dive("));
        InOrder(Method("SpaceView.Entry.cs", "internal bool PlaceUnderNose("), "BodyGlobe(body.Id)", "return false;", "DivePoint.UnderNose(",
            "PlanetWeatherVisuals.MapPoint(globe, point,", "DivePoint.FromGlobe(");

        // Every globe of the scene is found by its star map id, the one the ship started from too.
        Assert.Contains("SpawnBody(\"HomePlanet\", current?.Id,", Script("SpaceView.Scene.cs"));
        Assert.Contains("SpawnBody(\"SystemBody_\" + ids[k], ids[k],", Script("SpaceView.Scene.cs"));
    }
}
