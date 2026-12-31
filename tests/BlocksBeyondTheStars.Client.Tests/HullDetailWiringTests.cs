// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Unity side of the engine bells and raised plates (#4763, #4764), read as text because the pull request checks never compile
/// it: every place that draws a ship hands the mesher the ship's plan, and nothing else does, so planets and bases are meshed as before.
/// </summary>
public sealed class HullDetailWiringTests
{
    private static string ScriptsDir() => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Script(string name) => File.ReadAllText(Path.Combine(ScriptsDir(), name));

    /// <summary>The whole call that starts at <paramref name="start"/>, up to its closing bracket.</summary>
    private static string Call(string text, int start)
    {
        int depth = 0;
        for (int i = text.IndexOf('(', start); i < text.Length; i++)
        {
            depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
            if (depth == 0)
            {
                return text.Substring(start, i - start + 1);
            }
        }

        return text.Substring(start);
    }

    [Fact]
    public void ExactlyThePlacesThatDrawShips_HandTheMesherAPlan()
    {
        var withPlan = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(ScriptsDir(), "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(path);
            foreach (Match m in Regex.Matches(text, @"ChunkMesher\.Build(?:Geometry)?\(", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)))
            {
                if (Call(text, m.Index).Contains("hull: ", StringComparison.Ordinal))
                {
                    withPlan.Add(Path.GetFileName(path));
                }
            }
        }

        Assert.Equal(
            new[] { "EscortCruiserHullView.cs", "LandedShipView.cs", "ShipMeshBuilder.cs", "SpaceView.StructureMesh.cs", "SpaceView.Structures.cs" },
            withPlan);
    }

    [Fact]
    public void TheMesher_DrawsTheDetailsOnlyWithAPlan_AndKeepsTheFlatPanelsWithoutOne()
    {
        string mesher = Script("ChunkMesher.cs");
        Assert.Contains("(hull == null || hull.FlatPanels) && GreebleAt(wx, wy, wz, f)", mesher);
        Assert.Contains("AddHullDetails(data, build, paintTint);", mesher);

        string part = Script("ChunkMesher.HullDetail.cs");
        Assert.DoesNotContain("ColliderVerts", part); // drawn only: nobody walks on a plate or bumps into a bell
        Assert.DoesNotContain("ColliderTris", part);
    }

    /// <summary>#4891: the other way to a bell needs no plan, because an engine block of a parked or crashed ship names its side. The
    /// flat casing panel goes with it, and an engine the hull's own plan draws keeps that one bell.</summary>
    [Fact]
    public void AShipThatStandsInTheWorld_GetsItsBellsFromItsEngineBlocks()
    {
        Assert.Contains("AddStandingBells(data, build, paintTint);", Script("ChunkMesher.cs"));
        Assert.Contains("StandingEngineCells.Clear();", Script("ChunkMesher.BuildContext.cs"));
        string part = Script("ChunkMesher.StandingBells.cs");
        Assert.Contains("PlanDraws(ctx, ", part);
        Assert.Contains("CubeFacing.FrontOf(shape)", part);
        Assert.DoesNotContain("ColliderVerts", part);
        Assert.DoesNotContain("ColliderTris", part);
        Assert.Contains("MarkBellReachDirty(m.X, m.Y, m.Z, oldId);", Script("GameBootstrap.ChunkPipeline.cs"));
        Assert.Contains("DeferBellNeighbours(coord, blocks);", Script("GameBootstrap.ChunkStreaming.cs"));
    }

    [Fact]
    public void ADisplayShip_MakesNoColliderMesh()
    {
        string builder = Script("ShipMeshBuilder.cs");
        Assert.Contains("data.ToMeshes(buildCollider: false)", builder);
        Assert.DoesNotContain("ChunkMesher.Build(", builder);
    }

    [Fact]
    public void ThePlumesAndTheEditor_UseTheSamePlan()
    {
        // An engine block that is formed into a gun is no engine for the plume, the light or the hum.
        foreach (string name in new[] { "ShipMeshBuilder.cs", "ShipSoundscapeView.Modules.cs", "StationDecorView.Facing.cs", "TransitionDirector.Shot.cs" })
        {
            Assert.Contains("HullDetails.IsEngine(", Script(name));
        }

        Assert.Contains("HullDetails.PlanFor(Game.Content, _shipCells, _shipMods, _shipShapes)", Script("SpaceView.Scene.cs"));
        Assert.Contains("HullBlock = EditorHullDetails.BlockOf(", Script("ShipEditor.cs"));
        Assert.Contains("HullDetailPlan.Build(list, content", Script("EditorHullDetails.cs"));
        Assert.Contains("HullDetailPlan.EngineRed", Script("SpaceView.Debris.cs")); // the machines burn red, like their plumes
    }
}
