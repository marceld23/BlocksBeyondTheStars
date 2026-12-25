// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The forms a held model asks for by name — the taper, the wedge, the soft box and the threaded bit: the words
/// (<see cref="HeldFormWord"/>), which way they point, and their meshes. Flat faces and hard edges only, closed, wound
/// outward, inside the part's own box; on the lowest stage each of them is its plain box.</summary>
public sealed class HeldFormKitTests
{
    private static readonly HeldItemShapes.Rgb Tint = new(0.5f, 0.5f, 0.5f);

    private static HeldItemShapes.Part Named(string? word, float w, float h, float d, float x = 0f, float y = 0f, float z = 0f)
        => HeldItemShapes.FromModel(new[] { new HeldModelPart { P = new[] { x, y, z }, S = new[] { w, h, d }, C = "tint", F = word } }, Tint).Single();

    private static float Side(Vector3 v, int axis) => HeldPartForms.Side(v, axis);

    /// <summary>The mesh the client builds for a part (<c>HeldTextures.Build</c>).</summary>
    internal static HeldMaterialRules.CubeMesh MeshOf(HeldItemShapes.Part p) => p.Form switch
    {
        HeldPartForm.Cone => HeldFormMeshes.BuildCone(p.Size, p.Axis, p.Tip),
        HeldPartForm.Taper => HeldFormMeshes.BuildTaper(p.Size, p.Axis, p.Tip, 0.28f),
        HeldPartForm.Wedge => HeldFormMeshes.BuildWedge(p.Size, p.Axis, p.Tip, p.Across, p.Lean),
        HeldPartForm.Soft => HeldFormMeshes.BuildSoft(p.Size),
        HeldPartForm.Helix => HeldFormMeshes.BuildHelix(p.Size, p.Axis, p.Tip),
        _ => HeldFormMeshes.BuildChamfer(p.Size, p.Axis, 0.28f),
    };

    // ---------------------------------------------------------------- the words

    [Theory]
    [InlineData("box", HeldPartForm.Box, -1, 0, -1, 0)]
    [InlineData("soft", HeldPartForm.Soft, -1, 0, -1, 0)]
    [InlineData("chamfer", HeldPartForm.Chamfer, -1, 0, -1, 0)]
    [InlineData("chamfer+z", HeldPartForm.Chamfer, 2, 1, -1, 0)]
    [InlineData("cone-y", HeldPartForm.Cone, 1, -1, -1, 0)]
    [InlineData("taper", HeldPartForm.Taper, -1, 0, -1, 0)]
    [InlineData("taper-z", HeldPartForm.Taper, 2, -1, -1, 0)]
    [InlineData("helix+x", HeldPartForm.Helix, 0, 1, -1, 0)]
    [InlineData("wedge", HeldPartForm.Wedge, -1, 0, -1, 0)]
    [InlineData("wedge+z", HeldPartForm.Wedge, 2, 1, -1, 0)]
    [InlineData("wedge+z:y", HeldPartForm.Wedge, 2, 1, 1, 0)]
    [InlineData("wedge-y:+x", HeldPartForm.Wedge, 1, -1, 0, 1)]
    [InlineData("wedge+x:-z", HeldPartForm.Wedge, 0, 1, 2, -1)]
    public void AWord_NamesAForm_AndWhereItPoints(string text, HeldPartForm form, int axis, int tip, int across, int lean)
    {
        Assert.True(HeldFormWord.TryParse(text, out var word));
        Assert.Equal((form, axis, tip, across, lean), (word.Form, word.Axis, word.Tip, word.Across, word.Lean));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("cylinder")]
    [InlineData("Taper")]        // words are lower case
    [InlineData("box+z")]        // a box has no direction
    [InlineData("soft-x")]
    [InlineData("taper+")]
    [InlineData("taper+w")]
    [InlineData("taper:y")]
    [InlineData("taper+z:y")]    // only a wedge closes a side
    [InlineData("wedge:y")]      // the side that closes needs the way the wedge points
    [InlineData("wedge+z:z")]    // … and is not the same axis
    [InlineData("wedge+z:")]
    [InlineData("wedge+z:*y")]
    [InlineData("wedge+z:y ")]
    public void AnythingElse_IsNoWord_AndTheRuleDecides(string? text)
    {
        Assert.False(HeldFormWord.TryParse(text, out _));
        Assert.Equal(HeldPartForm.Chamfer, HeldItemShapes.Parts("Gun", Tint, new[] { new HeldModelPart { P = new[] { 0f, 0f, 0f }, S = new[] { 0.03f, 0.03f, 0.3f }, C = "tint", F = text } })![0].Form);
    }

    [Fact]
    public void WithoutADirection_AFormRunsAlongItsLongestSide_AndNarrowsAwayFromTheMiddle()
    {
        foreach (string word in new[] { "taper", "helix", "cone", "wedge" })
        {
            var front = Named(word, 0.05f, 0.05f, 0.2f, z: 0.1f);
            Assert.Equal((2, 1), (front.Axis, front.Tip));
            var back = Named(word, 0.05f, 0.05f, 0.2f, z: -0.1f);
            Assert.Equal((2, -1), (back.Axis, back.Tip));
            var up = Named(word, 0.05f, 0.2f, 0.05f, z: -0.1f);
            Assert.Equal((1, 1), (up.Axis, up.Tip)); // in the middle of its own axis: toward +
            var named = Named(word + "-x", 0.05f, 0.2f, 0.05f, z: -0.1f);
            Assert.Equal((0, -1), (named.Axis, named.Tip));
        }

        // A blade's point closes the blade's thickness, whichever of the two sides across that is; its own axis never.
        Assert.Equal((0, 0), (Named("wedge", 0.02f, 0.08f, 0.1f).Across, Named("wedge", 0.02f, 0.08f, 0.1f).Lean));
        Assert.Equal(1, Named("wedge+z", 0.08f, 0.02f, 0.1f).Across);
        Assert.Equal(1, Named("wedge+x", 0.02f, 0.08f, 0.1f).Across); // x is the thinnest side but the way it points
        Assert.Equal((1, -1), (Named("wedge+z:-y", 0.02f, 0.08f, 0.1f).Across, Named("wedge+z:-y", 0.02f, 0.08f, 0.1f).Lean));

        // "chamfer" picks a flat part's thin side itself; with a direction it is a bar along that.
        Assert.Equal(0, Named("chamfer", 0.05f, 0.2f, 0.3f).Axis);
        Assert.Equal(2, Named("chamfer+z", 0.05f, 0.2f, 0.3f).Axis);
    }

    [Fact]
    public void TheNewForms_AreNeverTheRulesOwnChoice_AndAreBoxesOnTheLowestStage()
    {
        foreach (var size in new[] { new Vector3(0.05f, 0.05f, 0.2f), new Vector3(0.12f, 0.12f, 0.02f), new Vector3(0.13f, 0.1f, 0.2f), new Vector3(0.02f, 0.1f, 0.3f) })
        {
            foreach (string kind in new[] { "Drill", "Gun", "Blade" })
            {
                var part = HeldPartForms.Automatic(kind, new List<HeldItemShapes.Part> { new(Vector3.Zero, size, Tint) }, null)[0];
                Assert.True(part.Form is HeldPartForm.Box or HeldPartForm.Chamfer or HeldPartForm.Cone);
            }
        }

        foreach (string word in new[] { "taper", "wedge", "soft", "helix" })
        {
            var part = Named(word, 0.05f, 0.05f, 0.2f);
            Assert.NotEqual(HeldPartForm.Box, part.Form);
            Assert.Equal(part.Form, HeldPartForms.Shown(part, 1));
            Assert.Equal(HeldPartForm.Box, HeldPartForms.Shown(part, 0));
        }
    }

    [Fact]
    public void AMirroredGlove_TurnsWhatPointsAlongX()
    {
        var parts = new[]
        {
            Named("wedge+x:y", 0.1f, 0.03f, 0.05f), Named("wedge+z:+x", 0.03f, 0.05f, 0.1f), Named("wedge+z:-y", 0.03f, 0.05f, 0.1f),
            Named("taper-x", 0.1f, 0.03f, 0.03f), Named("taper-z", 0.03f, 0.03f, 0.1f), Named("soft", 0.1f, 0.1f, 0.1f),
        };
        var left = HeldItemShapes.Mirror(parts);
        Assert.Equal(new[] { -1, 1, 1, 1, -1, 1 }, left.Select(p => p.Tip));
        Assert.Equal(new[] { 0, -1, -1, 0, 0, 0 }, left.Select(p => p.Lean));
        Assert.Equal(parts.Select(p => (p.Form, p.Axis, p.Across)), left.Select(p => (p.Form, p.Axis, p.Across)));
        var back = HeldItemShapes.Mirror(left);
        Assert.Equal(parts.Select(p => (p.Tip, p.Lean)), back.Select(p => (p.Tip, p.Lean)));

        // The mirrored part's mesh is the mirror image of the right hand's.
        static HashSet<(int, int, int)> Points(HeldItemShapes.Part p, float flip)
            => MeshOf(p).Positions.Select(v => ((int)MathF.Round(v.X * flip * 1e4f), (int)MathF.Round(v.Y * 1e4f), (int)MathF.Round(v.Z * 1e4f))).ToHashSet();
        for (int i = 0; i < parts.Length; i++)
        {
            Assert.True(Points(parts[i], -1f).SetEquals(Points(left[i], 1f)), $"part {i}");
        }
    }

    // ---------------------------------------------------------------- the meshes

    [Theory]
    [MemberData(nameof(HeldPartFormsTests.Shapes), MemberType = typeof(HeldPartFormsTests))]
    public void TheTaperTheWedgeAndTheSoftBox_AreClosedUnitSolids_WithFlatFaces(float w, float h, float d, int axis, int tip)
    {
        var size = new Vector3(w, h, d);
        var taper = HeldFormMeshes.BuildTaper(size, axis, tip, 0.28f);
        HeldPartFormsTests.AssertSolid(taper, flat: true);
        Assert.Equal((48, 28 * 3), (taper.Positions.Length, taper.Triangles.Length));

        for (int lean = -1; lean <= 1; lean++)
        {
            var wedge = HeldFormMeshes.BuildWedge(size, axis, tip, (axis + (tip > 0 ? 1 : 2)) % 3, lean);
            HeldPartFormsTests.AssertSolid(wedge, flat: true);
            Assert.Equal((48, 28 * 3), (wedge.Positions.Length, wedge.Triangles.Length));
        }

        var soft = HeldFormMeshes.BuildSoft(size);
        HeldPartFormsTests.AssertSolid(soft, flat: true);
        Assert.Equal((96, 44 * 3), (soft.Positions.Length, soft.Triangles.Length));
    }

    private static (float Min, float Max) Extent(HeldMaterialRules.CubeMesh mesh, int along, float at, int axis)
    {
        var values = mesh.Positions.Where(p => MathF.Abs(Side(p, along) - at) < 1e-4f).Select(p => Side(p, axis)).ToList();
        Assert.NotEmpty(values);
        return (values.Min(), values.Max());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ATaper_KeepsSixTenthsOfBothSides_AtItsNarrowEnd(int tip)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            var mesh = HeldFormMeshes.BuildTaper(new Vector3(0.06f, 0.09f, 0.2f), axis, tip, 0.28f);
            foreach (int across in new[] { (axis + 1) % 3, (axis + 2) % 3 })
            {
                var wide = Extent(mesh, axis, -0.5f * tip, across);
                var narrow = Extent(mesh, axis, 0.5f * tip, across);
                Assert.Equal(-0.5f, wide.Min, 4);
                Assert.Equal(0.5f, wide.Max, 4);
                Assert.Equal(-0.5f * HeldFormMeshes.TaperTip, narrow.Min, 4);
                Assert.Equal(0.5f * HeldFormMeshes.TaperTip, narrow.Max, 4);
            }
        }
    }

    [Theory]
    [InlineData(0, -0.05f, 0.05f)] // to the middle: a tenth is left
    [InlineData(1, 0.4f, 0.5f)]    // onto the + face
    [InlineData(-1, -0.5f, -0.4f)] // onto the − face
    public void AWedge_ClosesOneSide_AndKeepsTheOther(int lean, float min, float max)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            int across = (axis + 1) % 3, other = (axis + 2) % 3;
            var mesh = HeldFormMeshes.BuildWedge(new Vector3(0.06f, 0.09f, 0.2f), axis, 1, across, lean);
            var edge = Extent(mesh, axis, 0.5f, across);
            Assert.Equal(min, edge.Min, 4);
            Assert.Equal(max, edge.Max, 4);
            Assert.Equal((-0.5f, 0.5f), Extent(mesh, axis, 0.5f, other));  // the edge is as wide as the part
            Assert.Equal((-0.5f, 0.5f), Extent(mesh, axis, -0.5f, across)); // the thick end is the whole box
        }
    }

    [Fact]
    public void ASoftBox_IsCutAt45Degrees_InMetres_OnAllTwelveEdges()
    {
        var size = new Vector3(0.05f, 0.1f, 0.3f);
        var mesh = HeldFormMeshes.BuildSoft(size);
        var directions = new HashSet<(int, int, int)>();
        foreach (var n in mesh.Normals)
        {
            var metres = Vector3.Normalize(new Vector3(n.X / size.X, n.Y / size.Y, n.Z / size.Z));
            var parts = new[] { MathF.Abs(metres.X), MathF.Abs(metres.Y), MathF.Abs(metres.Z) }.Where(v => v > 1e-3f).ToList();
            Assert.All(parts, v => Assert.Equal(parts[0], v, 3)); // a side, an edge at 45°, or a corner that leans the same on all three
            directions.Add((Math.Sign(MathF.Round(metres.X, 3)), Math.Sign(MathF.Round(metres.Y, 3)), Math.Sign(MathF.Round(metres.Z, 3))));
        }

        Assert.Equal(6 + 12 + 8, directions.Count);
        float cut = HeldFormMeshes.SoftCut * 0.05f;
        Assert.Equal(0.05f - cut, mesh.Positions.Where(p => p.Z > 0.4999f).Max(p => p.Y) * size.Y, 5); // 1 cm of the 5 cm side
    }

    public static TheoryData<float, float, int, int> Bits() => new()
    {
        { 0.12f, 0.30f, 2, 1 }, { 0.12f, 0.30f, 2, -1 }, { 0.05f, 0.20f, 1, 1 }, { 0.05f, 0.20f, 0, -1 }, { 0.10f, 0.12f, 2, 1 }, { 0.06f, 0.50f, 2, 1 },
    };

    [Theory]
    [MemberData(nameof(Bits))]
    public void AThreadedBit_IsClosed_AndNarrowsToAPoint(float across, float length, int axis, int tip)
    {
        var size = axis == 0 ? new Vector3(length, across, across) : axis == 1 ? new Vector3(across, length, across) : new Vector3(across, across, length);
        var mesh = AssertThread(size, axis, tip);
        Assert.InRange(mesh.Triangles.Length / 3, 100, 400);
        Assert.InRange(HeldFormMeshes.HelixTurns(length, across), 2, 5);

        // The thread touches the box at the base and is nearly gone at the point.
        float Reach(float low, float high) => mesh.Positions.Where(p => Side(p, axis) * tip >= low && Side(p, axis) * tip <= high)
            .Max(p => MathF.Max(MathF.Abs(Side(p, (axis + 1) % 3)), MathF.Abs(Side(p, (axis + 2) % 3))));
        Assert.True(Reach(-0.5001f, -0.3f) > 0.45f, "as wide as its box at the base");
        Assert.True(Reach(0.4999f, 0.5001f) < 0.04f, "a point at the front");
    }

    [Fact]
    public void TheThread_RunsBackToTheHand_WhileTheBitSpins()
    {
        // The client turns the bit about +z, x toward y (HeldSpin). A thread that draws the chips out is one whose crest, at a
        // fixed place, comes from further forward with every step of the turn: its angle grows with z.
        var mesh = HeldFormMeshes.BuildHelix(new Vector3(0.12f, 0.12f, 0.3f), 2, 1);
        float pitch = HeldFormMeshes.HelixThread / HeldFormMeshes.HelixTurns(0.3f, 0.12f);
        float CrestAt(int corner) // the foremost end of the first crest along one of the eight corners, as a share of the length
        {
            float angle = 2f * MathF.PI * (corner + 0.5f) / 8f;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            return mesh.Positions
                .Where(p => Vector2.Dot(Vector2.Normalize(new Vector2(p.X, p.Y) + new Vector2(1e-9f, 0f)), direction) > 0.999f)
                .Select(p => (T: p.Z + 0.5f, R: new Vector2(p.X, p.Y).Length()))
                .Where(p => p.T > 0.5f * pitch && p.T < 1.5f * pitch && p.R > 0.35f)
                .Max(p => p.T);
        }

        for (int corner = 0; corner < 3; corner++)
        {
            Assert.InRange(CrestAt(corner + 1) - CrestAt(corner), (pitch / 8f) - 0.0005f, (pitch / 8f) + 0.0005f);
        }
    }

    /// <summary>A threaded bit is not convex, so "outward" is told by its volume and by its normals; everything else is
    /// checked like the other solids'.</summary>
    internal static HeldMaterialRules.CubeMesh AssertThread(Vector3 size, int axis, int tip)
    {
        var mesh = HeldFormMeshes.BuildHelix(size, axis, tip);
        Assert.Equal(mesh.Positions.Length, mesh.Normals.Length);
        Assert.Equal(mesh.Positions.Length, mesh.Uvs.Length);
        Assert.All(mesh.Positions, p => Assert.True(MathF.Abs(p.X) <= 0.5001f && MathF.Abs(p.Y) <= 0.5001f && MathF.Abs(p.Z) <= 0.5001f, $"{p} leaves the unit box"));
        Assert.All(mesh.Uvs, uv => Assert.True(float.IsFinite(uv.X) && float.IsFinite(uv.Y) && uv.X >= 0f && uv.Y >= 0f, $"bad uv {uv}"));

        var ways = new Dictionary<(long, long, long, long, long, long), int>();
        double volume = 0;
        for (int t = 0; t < mesh.Triangles.Length; t += 3)
        {
            var corners = new[] { mesh.Triangles[t], mesh.Triangles[t + 1], mesh.Triangles[t + 2] };
            var p = corners.Select(i => mesh.Positions[i]).ToArray();
            var cross = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
            Assert.True(cross.Length() > 1e-7f, $"triangle {t / 3} is degenerate");
            Assert.All(corners, i => Assert.True(Vector3.Dot(cross, mesh.Normals[i]) > 0f, $"triangle {t / 3} is wound against its normals"));
            volume += Vector3.Dot(p[0], Vector3.Cross(p[1], p[2])) / 6.0;
            for (int k = 0; k < 3; k++)
            {
                var (a, b) = (p[k], p[(k + 1) % 3]);
                var key = HeldPartFormsTests.EdgeKey(a, b);
                bool forward = HeldPartFormsTests.EdgeKey(a, a).CompareTo(HeldPartFormsTests.EdgeKey(b, b)) < 0;
                ways[key] = ways.GetValueOrDefault(key) + (forward ? 1 : -1);
            }
        }

        Assert.All(ways, e => Assert.Equal(0, e.Value)); // closed: every edge is walked once each way
        Assert.InRange(volume, 0.1, 0.5); // outward, and between a needle and half the box
        return mesh;
    }

    // ---------------------------------------------------------------- the far stage and the client

    [Fact]
    public void TheFarStage_KeepsAFormTheLongerTheMoreItLeavesTheBox()
    {
        float Share(HeldItemShapes.Part p) => HeldPartForms.LodShare(p, p.Form, 0.28f, 0.18f);
        var bar = Named("chamfer+z", 0.05f, 0.05f, 0.2f);
        Assert.True(Share(Named("taper+z", 0.05f, 0.05f, 0.2f)) > Share(bar));
        Assert.Equal(1f, Share(Named("helix", 0.05f, 0.05f, 0.2f)));
        Assert.True(Share(Named("soft", 0.05f, 0.05f, 0.2f)) > 0.18f); // a flat cut leaves the corner sooner than a round one

        // A ramp loses the whole side at its edge, a point half of it.
        var point = Named("wedge+z:y", 0.05f, 0.05f, 0.2f);
        Assert.Equal(2f * Share(point), Share(Named("wedge+z:-y", 0.05f, 0.05f, 0.2f)), 4);
        Assert.Equal(0.5f * (1f - HeldFormMeshes.WedgeEdge) * 0.05f, Share(point) * 0.2929f * 0.05f, 4);
    }

    [Fact]
    public void TheClient_BuildsEveryForm_AndSharesAMeshOnlyBetweenEqualParts()
    {
        static string Script(string file)
            => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

        string textures = Script("HeldTextures.cs");
        Assert.Contains("HeldFormMeshes.BuildTaper(part.Size, part.Axis, part.Tip, cut)", textures);
        Assert.Contains("HeldFormMeshes.BuildWedge(part.Size, part.Axis, part.Tip, part.Across, part.Lean)", textures);
        Assert.Contains("HeldFormMeshes.BuildSoft(part.Size)", textures);
        Assert.Contains("HeldFormMeshes.BuildHelix(part.Size, part.Axis, part.Tip)", textures);
        Assert.Contains("Mix(ref key, HeldTextures.FormKey(p, p.Form));", Script("HeldItemMerge.cs")); // a merged model's cache tells them apart too
        Assert.Contains("box.Form, box.Axis, box.Tip, box.Across, box.Lean", Script("HeldItemMerge.cs"));
    }
}
