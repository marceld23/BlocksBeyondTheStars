// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4739: the flying escort cruiser is built from the blocks of its own ship template — the ship whose wreck stays behind. The
/// hull is as big as the template at the flight scale, shows only its outside (the doors are shut), carries the row of red
/// windows with the long barrel above them, two engines, and a far skin of merged faces with the same outline. And the
/// question both sides ask before a shot: does the nose point at the hull, from bow to stern?
/// </summary>
public sealed class EscortCruiserHullTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly EscortCruiserHull Hull = EscortCruiserHull.Build(Content)!;
    private static readonly Vector3f Half = Hull.HalfSize;
    private static readonly Vector3f Bow = new(0f, 0f, 1f);

    private readonly ITestOutputHelper _output;

    public EscortCruiserHullTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void TheHull_IsTheTemplateAtTheFlightScale()
    {
        var template = Content.GetGiantShip(CruiserWreckRules.TemplateKey)!;
        Assert.Equal((template.Width, template.Height, template.Length), (Hull.Width, Hull.Height, Hull.Length));
        Assert.Equal((7.75f, 6.25f, 22f), (Half.X, Half.Y, Half.Z)); // 15.5 × 12.5 × 44 flight units
        var fromTemplate = EscortCruiserAim.HalfSize(template);
        Assert.Equal((Half.X, Half.Y, Half.Z), (fromTemplate.X, fromTemplate.Y, fromTemplate.Z)); // the server's size
        var corner = Hull.ToModel(0, 0, 0);
        Assert.Equal((-Half.X, -Half.Y, -Half.Z), (corner.X, corner.Y, corner.Z));
        Assert.True(Half.Z + 4f < EscortCruiserRules.StandOff, "the pilot it circles stays clear of its bow");
    }

    [Fact]
    public void TheOutside_IsMadeOfTheShipsOwnBlocks_AndTheInsideStaysClosed()
    {
        var ship = GiantShipGenerator.BuildIntact(Content.GetGiantShip(CruiserWreckRules.TemplateKey)!, Content).WithTrim(lights: true); // #4766
        ushort glass = Id("glass"), clear = Id("glass_clear");
        int doors = 0;
        foreach (var (x, y, z) in SeenCells())
        {
            ushort real = ship.Get(x, y, z);
            if (real == 0)
            {
                Assert.Equal(Id("steel_wall"), Hull.BlockAt(x, y, z));
                doors++;
            }
            else if (real != glass && real != clear)
            {
                Assert.Equal(real, Hull.BlockAt(x, y, z));
                Assert.Equal(ship.GetModifier(x, y, z), Hull.ModifierAt(x, y, z));
                Assert.Equal(ship.GetShape(x, y, z), Hull.ShapeAt(x, y, z));
            }
        }

        Assert.Equal(18, doors); // three hull doors of 2 × 3 cells, shut
        Assert.DoesNotContain(Id("steel_floor"), Hull.SkinBlocks); // no deck shows
        Assert.DoesNotContain(Id("bed"), Hull.SkinBlocks);
        Assert.InRange(Hull.OpenFaces, 9000, 12000); // with the doors open it would be 20 000
    }

    [Fact]
    public void TheBarrel_RunsAboveTheRowOfWindows_AndItsFrontEndIsTheMuzzle()
    {
        Assert.Equal(0f, Hull.Muzzle.X, 3); // on the ship's middle line
        Assert.Equal(Half.Z, Hull.Muzzle.Z, 3); // the foremost point of the ship
        Assert.True(Hull.Windows.Count > 0);
        float topWindow = Hull.Windows.Max(f => Hull.ToModel(0f, Enumerable.Range(0, 4).Max(i => f.Corner(i).Y), 0f).Y);
        Assert.True(Hull.Muzzle.Y - 1f > topWindow, "the barrel is above the windows");
        Assert.Contains(Hull.Windows, f => f.Axis == 0 && f.Positive && f.VSize >= 8);  // a row along each side of the bridge…
        Assert.Contains(Hull.Windows, f => f.Axis == 0 && !f.Positive && f.VSize >= 8);
        Assert.Contains(Hull.Windows, f => f.Axis == 2 && f.Positive && f.USize >= 8);  // …and across its front
        var ring = new Vector3f(0f, Hull.Muzzle.Y + 1f, Hull.Muzzle.Z);
        Assert.InRange(Hull.DistanceToHull(ring, new Vector3f(0f, 0f, -1f)), 0f, 0.25f); // the muzzle's ring…
        Assert.True(Hull.DistanceToHull(Hull.Muzzle, new Vector3f(0f, 0f, -1f)) > 10f, "…round an open bore: the shot leaves the barrel");
    }

    [Fact]
    public void TwoEngines_SitSideBySideAtTheStern_WithAGlowInside()
    {
        Assert.Equal(2, Hull.Engines.Count);
        var a = Hull.ToModel(Hull.Engines[0].X, Hull.Engines[0].Y, Hull.Engines[0].Z);
        var b = Hull.ToModel(Hull.Engines[1].X, Hull.Engines[1].Y, Hull.Engines[1].Z);
        Assert.Equal(-a.X, b.X, 3);
        Assert.Equal(a.Y, b.Y, 3);
        Assert.Equal(-Half.Z, a.Z, 3);
        Assert.InRange(Hull.Engines[0].Size, 4f, 8f); // a bell seven blocks wide
        Assert.Equal(10, Hull.EngineGlow.Sum(Area));
        Assert.All(Hull.EngineGlow, f => Assert.True(f.Axis == 2 && !f.Positive));
    }

    [Fact]
    public void TheFarSkin_HasTheSameOutline_InFarFewerTriangles()
    {
        int skin = Hull.Skin.Sum(Area) + Hull.Windows.Sum(Area) + Hull.EngineGlow.Sum(Area);
        Assert.InRange(skin, Hull.OpenFaces - 400, Hull.OpenFaces + 100); // a slab counts as a full block there
        Assert.True(Hull.Skin.Count * 3 < Hull.OpenFaces, "the plates are merged");
        Assert.All(Hull.Skin, f => Assert.InRange(f.Look, 1, Hull.SkinBlocks.Length));
        Assert.Equal(Hull.SkinBlocks.Length, Hull.SkinTints.Length);
        Assert.InRange(Hull.Chunks.Count, 1, 24); // the draw calls of the near picture
        _output.WriteLine($"near: {Hull.OpenFaces * 2} triangles in {Hull.Chunks.Count} chunks; far: {Hull.Skin.Count * 2} triangles; "
            + $"windows {Hull.Windows.Count * 2}, engine discs {Hull.EngineGlow.Count * 2}; muzzle {Hull.Muzzle}, engines {Hull.Engines[0].Size:0.0}");
    }

    [Fact]
    public void TheBuild_RunsInAFewSlices_AndContentWithoutTheShipHasNoHull()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var steps = new EscortCruiserHull.Builder(Content);
        int slices = 1;
        while (!steps.Next())
        {
            Assert.Null(steps.Hull);
            _output.WriteLine($"slice {slices}: {clock.ElapsedMilliseconds} ms so far");
            slices++;
        }

        Assert.InRange(slices, 3, 6);
        Assert.Equal(Hull.OpenFaces, steps.Hull!.OpenFaces);
        Assert.True(steps.Next()); // asking on does nothing
        Assert.Null(EscortCruiserHull.Build(null));
    }

    [Fact]
    public void EveryFace_WindsOutward()
    {
        foreach (var f in Hull.Skin.GroupBy(f => (f.Axis, f.Positive)).Select(g => g.First()))
        {
            var (a, b, c) = (f.Corner(0), f.Corner(1), f.Corner(2));
            var (u, v) = ((X: b.X - a.X, Y: b.Y - a.Y, Z: b.Z - a.Z), (X: c.X - a.X, Y: c.Y - a.Y, Z: c.Z - a.Z));
            var cross = new[] { (u.Y * v.Z) - (u.Z * v.Y), (u.Z * v.X) - (u.X * v.Z), (u.X * v.Y) - (u.Y * v.X) };
            Assert.Equal(f.Positive ? 1 : -1, Math.Sign(cross[f.Axis]));
            Assert.Equal(1, cross.Count(x => x != 0f));
        }

        Assert.Equal(6, Hull.Skin.Select(f => (f.Axis, f.Positive)).Distinct().Count());
    }

    /// <summary>#4766: the near picture has its slopes, small parts and red lights; the far skin, the count of open faces and what a
    /// shot meets are those of the plain ship.</summary>
    [Fact]
    public void TheTrim_IsInTheNearPictureOnly()
    {
        var content = TestContent.Fresh();
        content.GetGiantShip(CruiserWreckRules.TemplateKey)!.HullTrim = false;
        var plain = EscortCruiserHull.Build(content)!;
        int slopes = 0, lights = 0, parts = 0;
        for (int x = 0; x < Hull.Width; x++)
            for (int y = 0; y < Hull.Height; y++)
                for (int z = 0; z < Hull.Length; z++)
                {
                    slopes += Hull.ShapeAt(x, y, z) != plain.ShapeAt(x, y, z) && plain.BlockAt(x, y, z) != 0 ? 1 : 0;
                    bool part = Hull.BlockAt(x, y, z) != 0 && plain.BlockAt(x, y, z) == 0;
                    parts += part ? 1 : 0;
                    lights += part && Hull.BlockAt(x, y, z) == Id("light_red") ? 1 : 0;
                    Assert.True(plain.BlockAt(x, y, z) == 0 || Hull.BlockAt(x, y, z) != 0, $"no hole at {x},{y},{z}");
                }

        _output.WriteLine($"{slopes} formed cells, {parts} parts, {lights} of them red lights, {Hull.Chunks.Count} chunks (plain {plain.Chunks.Count})");
        Assert.InRange(slopes, 700, 1600);
        Assert.InRange(parts, 20, 300);
        Assert.InRange(lights, 2, 60);
        Assert.Equal(plain.OpenFaces, Hull.OpenFaces);
        Assert.Equal(plain.Skin.Sum(Area), Hull.Skin.Sum(Area));
        Assert.Equal(plain.Skin.Count, Hull.Skin.Count);
        for (float y = -Half.Y; y <= Half.Y; y += 0.5f)
            for (float z = -Half.Z; z <= Half.Z; z += 0.5f)
            {
                Assert.Equal(plain.DistanceToHull(new Vector3f(-40f, y, z), new Vector3f(1f, 0f, 0f)), Hull.DistanceToHull(new Vector3f(-40f, y, z), new Vector3f(1f, 0f, 0f)));
            }
    }

    [Fact]
    public void AShot_EndsOnTheHull_AndOnePastItFindsNothing()
    {
        float barrel = Hull.DistanceToHull(new Vector3f(0f, Hull.Muzzle.Y + 1f, 60f), new Vector3f(0f, 0f, -5f));
        Assert.Equal(60f - Half.Z, barrel, 0); // the muzzle ring
        float side = Hull.DistanceToHull(new Vector3f(-40f, 0f, 0f), new Vector3f(1f, 0f, 0f));
        Assert.InRange(side, 40f - Half.X - 0.1f, 40f);
        Assert.Equal(-1f, Hull.DistanceToHull(new Vector3f(-40f, 0f, 0f), new Vector3f(-1f, 0f, 0f)));
        Assert.Equal(-1f, Hull.DistanceToHull(new Vector3f(-40f, 0f, 30f), new Vector3f(1f, 0f, 0f)));
        Assert.Equal(-1f, Hull.DistanceToHull(new Vector3f(0f, 0f, 60f), Vector3f.Zero));
    }

    [Theory]
    [InlineData(0f, true)]    // amidships
    [InlineData(21f, true)]   // the bow
    [InlineData(-21f, true)]  // the stern
    [InlineData(35f, false)]  // well past the bow
    [InlineData(-35f, false)]
    public void TheNose_PointsAtTheHull_FromBowToStern(float z, bool hit)
    {
        var centre = new Vector3f(10f, 5f, 0f);
        var nose = new Vector3f(-30f, 5f, 0f);
        Assert.Equal(hit, EscortCruiserAim.NoseMeetsHull(nose, new Vector3f(40f, 0f, z), centre, Bow, Half, 0f, out float along));
        Assert.True(along > 20f);
        Assert.False(EscortCruiserAim.NoseMeetsHull(nose, new Vector3f(-40f, 0f, z), centre, Bow, Half, 0f, out _), "behind the ship");
    }

    /// <summary>The client asks with the direction the model is drawn in, which eases into a turn; the server with the one it has at
    /// once. Up to 20 degrees behind, the server takes every shot at the hull the pilot sees, also without auto-aim.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(-10)]
    [InlineData(20)]
    [InlineData(-20)]
    public void TheServer_TakesEveryShotTheClientPicks_WhileTheModelLagsALittle(int lag)
    {
        var centre = new Vector3f(0f, 0f, EscortCruiserRules.StandOff);
        for (int yaw = -60; yaw <= 60; yaw++)
        {
            for (int turn = 0; turn < 360; turn += 10)
            {
                var aim = Level(yaw);
                bool client = EscortCruiserAim.NoseMeetsHull(Vector3f.Zero, aim, centre, Level(turn + lag), Half, 0f, out _);
                bool server = EscortCruiserAim.NoseMeetsHull(Vector3f.Zero, aim, centre, Level(turn), Half, EscortCruiserAim.CorridorPerDistance, out _)
                    || Math.Abs(Math.Sin(yaw * Math.PI / 180.0)) * centre.Z <= (2.5f * EscortCruiserRules.ModelScale) + (0.1f * centre.Z); // ValidateSpaceAim
                Assert.True(server || !client, $"aim {yaw}°, bow {turn}°");
            }
        }
    }

    [Fact]
    public void WithoutAnAim_OrAFacing_NothingIsHit()
    {
        var centre = new Vector3f(0f, 0f, 48f);
        Assert.False(EscortCruiserAim.NoseMeetsHull(Vector3f.Zero, Vector3f.Zero, centre, Bow, Half, 1f, out _)); // no aim sent
        Assert.False(EscortCruiserAim.NoseMeetsHull(Vector3f.Zero, Bow, centre, Vector3f.Zero, Half, 1f, out _)); // nobody it faces
    }

    private static Vector3f Level(int degrees) => new((float)Math.Sin(degrees * Math.PI / 180.0), 0f, (float)Math.Cos(degrees * Math.PI / 180.0));

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    private static int Area(HullFace f) => f.USize * f.VSize;

    /// <summary>The blocks with a face toward open space.</summary>
    private static IEnumerable<(int X, int Y, int Z)> SeenCells()
    {
        for (int x = 0; x < Hull.Width; x++)
        {
            for (int y = 0; y < Hull.Height; y++)
            {
                for (int z = 0; z < Hull.Length; z++)
                {
                    bool open = Hull.BlockAt(x - 1, y, z) == 0 || Hull.BlockAt(x + 1, y, z) == 0 || Hull.BlockAt(x, y - 1, z) == 0
                        || Hull.BlockAt(x, y + 1, z) == 0 || Hull.BlockAt(x, y, z - 1) == 0 || Hull.BlockAt(x, y, z + 1) == 0;
                    if (open && Hull.BlockAt(x, y, z) != 0)
                    {
                        yield return (x, y, z);
                    }
                }
            }
        }
    }
}
