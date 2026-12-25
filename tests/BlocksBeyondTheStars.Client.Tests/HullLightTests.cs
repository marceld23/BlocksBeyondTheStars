// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Core;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The form and the light of a big hull's far skin (LOOK.md §24): against its star a hull shows only sides that turn away from the
/// light, and those still have to read as a body.
/// </summary>
public sealed class HullLightTests
{
    private static readonly Vector3 Key = new(1.12f, 0.98f, 0.80f), Half = new(40f, 60f, 68f);

    /// <summary>A giant wreck seen on the way toward its star (-Z), over a sandy world of middling size: the planet hangs 321 m from the
    /// wreck's middle, below it and on the ship's side, so its light is only an eighth as strong as the star's.</summary>
    private static readonly HullLight Light = Over(0.12f);

    private static HullLight Over(float world) => new(new Vector3(0.23f, 0.39f, -0.89f), Key,
        new Vector3(-0.68f, 0.35f, 0.65f), new Vector3(0.22f, 0.29f, 0.39f), new Vector3(0f, -0.76f, 0.65f), new Vector3(1f, 0.72f, 0.64f) * (world * 0.78f));

    private static HullSilhouette Skin(Func<int, int, int, bool> filled, int size)
    {
        var cells = (from x in Enumerable.Range(0, size)
                     from y in Enumerable.Range(0, size)
                     from z in Enumerable.Range(0, size)
                     where filled(x / 4, y / 4, z / 4)
                     select (x, y, z)).ToArray();
        return HullSilhouette.Build(cells.Select(c => c.x).ToArray(), cells.Select(c => c.y).ToArray(), cells.Select(c => c.z).ToArray(),
            cells.Select(_ => (ushort)7).ToArray(), null);
    }

    private static float Level(Vector3 v) => (v.X * 0.2126f) + (v.Y * 0.7152f) + (v.Z * 0.0722f);

    /// <summary>The far skin's light on the middle of a wall, as its shader shows it: the star's hue and the two soft lights go over the
    /// skin's colours.</summary>
    private static Vector3 Skin(HullLight light, Vector3 face) => light.On(face, face, 0.5f, face * Half * 0.9f, Half) * (Key + light.Soft(face));

    private static Vector3 Wall(Vector3 face) => Skin(Light, face);

    /// <summary>The same wall of real blocks (BlockAtlas.shader in the flight view on Medium): the even light, which a wall's own shade
    /// and the shelter under a hull weaken, the star's, the soft ones and the hull's own.</summary>
    private static Vector3 Blocks(Vector3 face)
    {
        float up = 0.5f + (0.5f * face.Y), shade = 0.62f + (0.38f * (face.Y > 0f ? 1f : face.Y < 0f ? 0.55f : 0.8f));
        Vector3 even = new Vector3(0.97f, 0.985f, 1.10f) * ((0.7f + (0.3f * up)) * HullLight.Even * (face.Y < 0f ? 0.573f : 0.78f));
        Vector3 star = Key * (HullLight.Sun * Math.Max(0f, Vector3.Dot(face, Light.ToStar)));
        return ((even + star + Light.Around(face, face * Half * 0.9f, Half)) * shade) + Light.Soft(face);
    }

    [Fact]
    public void ABox_IsOpenAtItsEdges_AndBulgesOutThere()
    {
        var skin = Skin((_, _, _) => true, 40);
        var form = skin.Form;
        Assert.Same(form, skin.Form);
        Assert.Equal(skin.Mesh.VertexCount, form.Bulge.Length);
        Assert.Equal(0.875f, form.Open.Max(), 3); // the box's corners
        Assert.Equal(0.5f, form.Open.Min(), 3); // the middle of its walls
        Assert.Equal(12 * 10 * 2, form.Edges.Count); // twelve edges of ten cells, noted once per wall

        int corner = Array.FindIndex(form.Open, o => o > 0.87f);
        var way = Vector3.Normalize(new Vector3(skin.Mesh.Positions[corner * 3], skin.Mesh.Positions[(corner * 3) + 1], skin.Mesh.Positions[(corner * 3) + 2]) - new Vector3(20f));
        Assert.True(Vector3.Dot(way, form.Bulge[corner]) > 0.99f);
    }

    /// <summary>The strips of light are laid from these four vertices: turned round, they would be culled.</summary>
    [Fact]
    public void AnEdge_LiesOnTheSideItLooksOver_AndKeepsTheWallsWinding()
    {
        var skin = Skin((x, y, _) => x < 3 || y < 3, 24);
        Vector3 At(int v) => new(skin.Mesh.Positions[v * 3], skin.Mesh.Positions[(v * 3) + 1], skin.Mesh.Positions[(v * 3) + 2]);
        Vector3 Face(int v) => new(skin.Mesh.Normals[v * 3], skin.Mesh.Normals[(v * 3) + 1], skin.Mesh.Normals[(v * 3) + 2]);
        foreach (var edge in skin.Form.Edges)
        {
            Assert.Equal(0f, Vector3.Dot(Face(edge.From), edge.Over));
            Assert.Equal(4f, Vector3.Dot(At(edge.From) - At(edge.InnerFrom), edge.Over));
            Assert.Equal(4f, Vector3.Dot(At(edge.To) - At(edge.InnerTo), edge.Over));
            Assert.Equal((edge.From + 1) % 4, edge.To % 4);
        }

        // The inner corner of the L: a wall stands up from the other there, so neither ends.
        Assert.DoesNotContain(skin.Form.Edges, e => At(e.From) is { X: 12f, Y: 12f } && At(e.To) is { X: 12f, Y: 12f });
    }

    /// <summary>Light from behind a wall does not come through the bottom of a dent in it: the wall gets no more edges.</summary>
    [Fact]
    public void ADentInAWall_IsNoFreeEdgeOfIt()
    {
        var whole = Skin((_, _, _) => true, 40);
        var dented = Skin((x, y, z) => (x, y, z) != (5, 5, 9), 40);
        Assert.Equal(whole.Mesh.QuadCount + 4, dented.Mesh.QuadCount);
        Assert.Equal(40, whole.Form.Edges.Count(e => whole.Mesh.Normals[(e.From * 3) + 2] > 0f));
        Assert.Equal(40, dented.Form.Edges.Count(e => dented.Mesh.Normals[(e.From * 3) + 2] > 0f));
    }

    [Fact]
    public void TheStarsSide_IsWarmAndClearlyBrighter_ThanTheShade()
    {
        Vector3 lit = Wall(-Vector3.UnitZ);
        foreach (var face in new[] { Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitY })
        {
            Assert.True(Level(lit) > 1.8f * Level(Wall(face)), $"lit {Level(lit):0.00}, {face} {Level(Wall(face)):0.00}");
            Assert.True(Level(Wall(face)) > 0.75f, $"{face} {Level(Wall(face)):0.00}"); // never black before a black sky
        }

        Assert.True(lit.X > lit.Z);
    }

    /// <summary>The sides that all turn away from the star are the ones a ship on its way toward it sees: no two of them alike.</summary>
    [Fact]
    public void TheShadedSides_DifferFromEachOther()
    {
        float front = Level(Wall(Vector3.UnitZ)), side = Level(Wall(-Vector3.UnitX)), under = Level(Wall(-Vector3.UnitY));
        Assert.True(front > 1.25f * side, $"front {front:0.00}, side {side:0.00}");
        Assert.True(side > 1.2f * under, $"side {side:0.00}, under {under:0.00}");
    }

    /// <summary>Cool from the gas clouds, and from below in the world's colour, although a world some radii away is a weak light.</summary>
    [Fact]
    public void TheShade_IsCoolTowardTheGas_AndTakesTheWorldsColourFromBelow()
    {
        Vector3 gas = Wall(Vector3.UnitZ), under = Wall(-Vector3.UnitY), alone = Skin(Over(0f), -Vector3.UnitY);
        Assert.True(gas.Z > 1.15f * gas.X, $"{gas.X:0.00} {gas.Z:0.00}");
        Assert.True(under.X > under.Z, $"{under.X:0.00} {under.Z:0.00}");
        Assert.True(under.X / under.Z > 1.25f * (alone.X / alone.Z), $"{under.X / under.Z:0.00}, without a world {alone.X / alone.Z:0.00}");
    }

    /// <summary>The skin gives way to the blocks in one frame, on a hull that fills a good part of the picture.</summary>
    [Fact]
    public void TheFarSkin_IsAsBrightAsTheBlocksThatTakeOver()
    {
        foreach (var face in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
        {
            float step = Level(Wall(face)) / Level(Blocks(face));
            Assert.True(step is > 0.9f and < 1.25f, $"{face} {step:0.00}");
        }
    }

    [Fact]
    public void ADarkWall_ShinesAtItsFreeEdgeTowardTheStar_AndNowhereElse()
    {
        Assert.True(Light.AtEdge(Vector3.UnitZ, Vector3.UnitY, 0.75f).X > 4f); // the star stands behind the wall's upper edge
        Assert.Equal(Vector3.Zero, Light.AtEdge(Vector3.UnitZ, -Vector3.UnitY, 0.75f)); // the lower edge
        Assert.Equal(Vector3.Zero, Light.AtEdge(Vector3.UnitZ, Vector3.UnitY, 0.55f)); // a step of a slope
        Assert.Equal(Vector3.Zero, Light.AtEdge(-Vector3.UnitZ, Vector3.UnitY, 0.75f)); // a wall that lies in the light
    }

    [Fact]
    public void ARecess_IsDarkerThanTheWall_AndTheHullsStarwardEndBrighterThanTheOther()
    {
        Vector3 face = Vector3.UnitZ;
        Assert.True(Level(Light.On(face, face, 0.25f, Vector3.Zero, Half)) < 0.9f * Level(Light.On(face, face, 0.5f, Vector3.Zero, Half)));
        Vector3 end = new(0f, 0f, 0.9f * Half.Z);
        Assert.True(Level(Light.Around(face, -end, Half)) > 1.1f * Level(Light.Around(face, end, Half)));
        Assert.Equal(1f, Vector3.Dot(new Vector3(10f, 20f, -30f), Light.ToStar) / Light.Reach(new Vector3(10f, 20f, 30f)), 3);
    }
}
