// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The speeder, the boat and the Guardian speeder as blocks with forms (#4771): every part is one block in one cell of the hull box, the
/// few forms of their own keep to the rules of the form editor, both sides are alike, no side of a block shows a hole, and the engines, the
/// gun, the paint and the water line are where the rest of the game expects them.
/// </summary>
public sealed class VehicleBlocksTests
{
    private const string Speeder = "speeder", Boat = VehicleVoxels.BoatKind, Guardian = VehicleVoxels.GuardianSpeederKind;
    private static readonly GameContent Content = TestContent.Shared;

    internal static VehicleCells Cells(string kind) => VehicleVoxels.Cells(kind, k => Content.GetBlock(k)?.NumericId);

    private static string Key(VehicleCells cells, Vector3i at) => cells.Blocks.TryGetValue(at, out var id) ? Content.BlockById(id)!.Key : string.Empty;

    private static int Shape(VehicleCells cells, int x, int y, int z) => cells.Shapes.TryGetValue(new Vector3i(x, y, z), out int form) ? ShapeCode.ShapeOf(form) : 0;

    /// <summary>Every cell holds a block of the game, and its form is one of the game's own or one of the vehicles' few.</summary>
    [Theory]
    [InlineData(Speeder, 27, 8)]
    [InlineData(Boat, 25, 15)]
    [InlineData(Guardian, 29, 10)]
    public void EveryPart_IsOneBlockInOneCellOfTheBox(string kind, int blocks, int ownForms)
    {
        var cells = Cells(kind);
        Assert.Equal(blocks, cells.Blocks.Count);
        Assert.Equal(ownForms, cells.Shapes.Values.Count(f => VehicleForms.IsDefined(ShapeCode.ShapeOf(f))));
        Assert.All(cells.Shapes, s => Assert.True(cells.Blocks.ContainsKey(s.Key)));
        Assert.All(cells.Dyes, d => Assert.True(cells.Blocks.ContainsKey(d.Key)));
        Assert.All(cells.Shapes.Values, f => Assert.True(ShapeCode.IsBuiltIn(ShapeCode.ShapeOf(f)) || VehicleForms.IsDefined(ShapeCode.ShapeOf(f))));
        var barrel = new[] { new Vector3i(1, 0, 5), new Vector3i(1, 1, 5) }; // the laser reaches past the bow, as it always did
        foreach (var at in cells.Blocks.Keys.Where(c => kind != Guardian || !barrel.Contains(c)))
        {
            Assert.InRange(at.X, 0, (int)VehicleHull.Width - 1);
            Assert.InRange(at.Y, 0, (int)VehicleHull.Height - 1);
            Assert.InRange(at.Z, 0, (int)VehicleHull.Length - 1);
        }

        for (int z = 0; z < (int)VehicleHull.Length; z++)
        {
            Assert.Contains(cells.Blocks.Keys, c => c.Z == z); // the whole length, as the collider always had it
        }
    }

    [Fact]
    public void TheShapes_AreTheOnesAVehicleIsKnownBy()
    {
        var speeder = Cells(Speeder);
        Assert.Equal((int)BlockShape.CornerRamp, Shape(speeder, 0, 0, 4));
        Assert.Equal((int)BlockShape.Ramp, Shape(speeder, 1, 0, 4));
        Assert.Equal((int)BlockShape.Ramp, Shape(speeder, 0, 1, 1));
        Assert.Equal(VehicleForms.Windscreen, Shape(speeder, 1, 1, 4));
        Assert.Equal("glass", Key(speeder, new Vector3i(1, 1, 4)));
        Assert.Equal(VehicleForms.SteeringBar, Shape(speeder, 1, 1, 3));
        Assert.Equal(VehicleForms.SeatBack, Shape(speeder, 1, 1, 1));
        Assert.Equal(VehicleForms.Headlamp, Shape(speeder, 0, 1, 3));

        // The nose is low at the front and rises to the deck.
        Assert.True(VehicleSolids.TopAt(speeder, 1.5f, 4.9f) < 0.2f);
        Assert.True(VehicleSolids.TopAt(speeder, 1.5f, 4.2f) > 0.7f);

        var boat = Cells(Boat);
        Assert.Equal("wood_planks", Key(boat, new Vector3i(0, 0, 2)));
        Assert.Equal(VehicleForms.MotorHood, Shape(boat, 1, 1, 0));
        Assert.Equal("iron_wall", Key(boat, new Vector3i(1, 1, 0)));
        Assert.Equal((int)BlockShape.CornerRamp, Shape(boat, 2, 0, 3));

        // Narrow at the keel, wide at the deck; toward the bow it runs together and the keel comes up.
        Assert.False(VehicleSolids.Contains(boat, 0.5f, 0.3f, 1.5f));
        Assert.True(VehicleSolids.Contains(boat, 0.5f, 0.9f, 1.5f));
        Assert.True(VehicleSolids.Contains(boat, 0.3f, 0.95f, 3.1f));
        Assert.False(VehicleSolids.Contains(boat, 0.3f, 0.95f, 3.8f));
        Assert.True(VehicleSolids.Contains(boat, 1.5f, 0.98f, 4.9f));
        Assert.False(VehicleSolids.Contains(boat, 1.5f, 0.3f, 4.8f));

        // Seen from above the bow is pointed: as wide as the hull's middle where it begins, a quarter of a block at its tip.
        float last = 1.01f;
        foreach (float z in new[] { 4.1f, 4.35f, 4.6f, 4.9f })
        {
            float width = Enumerable.Range(0, 48).Count(i => VehicleSolids.TopAt(boat, (i + 0.5f) / 16f, z) > 0f) / 16f;
            Assert.True(width < last, $"the bow is {width} wide at {z}");
            last = width;
        }

        Assert.Equal(0.25f, last);
        Assert.True(VehicleSolids.TopAt(boat, 1.5f, 4.1f) > VehicleSolids.TopAt(boat, 0.1f, 2.5f) + 0.3f); // the bow stands higher than the sides
    }

    /// <summary>What stands on the left stands on the right, point for point, in the same block and dye.</summary>
    [Theory]
    [InlineData(Speeder)]
    [InlineData(Boat)]
    [InlineData(Guardian)]
    public void LeftAndRight_AreAlike(string kind)
    {
        var cells = Cells(kind);
        foreach (var (at, block) in cells.Blocks)
        {
            var other = new Vector3i(2 - at.X, at.Y, at.Z);
            Assert.Equal(block, cells.Blocks[other]);
            Assert.Equal(cells.Dyes.GetValueOrDefault(at), cells.Dyes.GetValueOrDefault(other));
        }

        for (int i = 0; i < 24 * 16 * 48; i++)
        {
            // Off the middles of the micro cells, so that no point lies on a slope.
            float x = ((i % 24) + 0.24f) / 8f, y = ((i / 24 % 16) + 0.56f) / 8f, z = ((i / (24 * 16)) + 0.4f) / 8f;
            Assert.True(VehicleSolids.Contains(cells, x, y, z) == VehicleSolids.Contains(cells, 3f - x, y, z), $"{kind} differs at {x} {y} {z}");
        }
    }

    /// <summary>The vehicles' own forms are bitmaps a player could draw in the form editor: a valid 8x8x8 bitmap within the box budget, with
    /// and without its colour slots. None is left over.</summary>
    [Fact]
    public void EveryFormOfTheVehicles_KeepsTheRulesOfTheFormEditor()
    {
        Assert.Equal(23, VehicleForms.All.Count);
        Assert.Equal(VehicleForms.BowUpper, VehicleForms.First + VehicleForms.All.Count - 1);
        var used = new[] { Speeder, Boat, Guardian }.SelectMany(k => Cells(k).Shapes.Values.Select(ShapeCode.ShapeOf)).ToHashSet();
        for (int i = 0; i < VehicleForms.All.Count; i++)
        {
            var (name, voxels) = VehicleForms.All[i];
            Assert.True(CustomShape.IsValidVoxels(voxels), name);
            Assert.True(CustomShape.FitsBudget(voxels), name);
            Assert.True(ShapeColourSlots.FitsBudget(voxels), name);
            Assert.InRange(ShapeColourSlots.Merge(voxels).Count, 1, CustomShape.MaxBoxes);
            Assert.True(used.Contains(VehicleForms.First + i), $"no vehicle has {name}");
        }
    }

    /// <summary>They stay the client's: nobody can craft or place them, they have no name, and no world, save or message may hold them.</summary>
    [Fact]
    public void TheVehicleForms_AreNoFormsOfTheGame()
    {
        for (int i = VehicleForms.First; i < VehicleForms.First + VehicleForms.All.Count; i++)
        {
            Assert.False(ShapeCode.IsBuiltIn(i));
            Assert.False(ShapeCode.IsCustomShape(i));
            Assert.False(ShapeCode.IsBitmapForm(i));
            Assert.False(ShapeCode.IsPlaceableShape(i, _ => true));
            Assert.Null(ItemNames.BuiltInShapeKey(i));
            Assert.Null(BuiltInBitmapForms.Of(i));
            Assert.False(Enum.IsDefined((BlockShape)i));
        }

        Assert.False(VehicleForms.IsDefined(VehicleForms.First - 1));
        Assert.False(VehicleForms.TryGetVoxels(VehicleForms.First + VehicleForms.All.Count, out _));

        string geometry = Script("BlockShapeGeometry.cs"), look = Script("BlockShapeGeometry.ShapeLook.cs");
        Assert.Contains("VehicleForms.TryGetVoxels(shapeIndex, out voxels)", geometry, StringComparison.Ordinal);
        Assert.Contains("if (IsBitmapForm(shapeIndex))", geometry, StringComparison.Ordinal);
        Assert.DoesNotContain(" ShapeCode.IsBitmapForm(shapeIndex)", look, StringComparison.Ordinal); // soft edges and slots too
    }

    /// <summary>The faces of a block are left out only where the block beside it covers them: beside a cube, or beside a side a slope fills
    /// (the mesher's rule on a painted hull). Behind every face left out the neighbour is solid all over; all others are drawn.</summary>
    [Theory]
    [InlineData(Speeder)]
    [InlineData(Guardian)]
    public void NoBlock_HasAnOpenSide(string kind)
    {
        var cells = Cells(kind);
        int covered = 0, drawn = 0;
        foreach (var at in cells.Blocks.Keys.Where(c => !cells.Shapes.ContainsKey(c)))
        {
            for (int face = 0; face < 6; face++)
            {
                var (dx, dy, dz) = ShapeCode.FaceDirection(face);
                var beside = new Vector3i(at.X + dx, at.Y + dy, at.Z + dz);
                if (!cells.Blocks.ContainsKey(beside)
                    || (cells.Shapes.TryGetValue(beside, out int form) && !BlockShapeFacts.SlopeFillsSide(form, -dx, -dy, -dz)))
                {
                    drawn++;
                    continue;
                }

                covered++;
                for (int i = 0; i < 64; i++)
                {
                    float a = ((i % 8) + 0.45f) / 8f, b = ((i / 8) + 0.55f) / 8f;
                    float x = dx != 0 ? at.X + (dx > 0 ? 1.01f : -0.01f) : at.X + a;
                    float y = dy != 0 ? at.Y + (dy > 0 ? 1.01f : -0.01f) : at.Y + (dx != 0 ? a : b);
                    float z = dz != 0 ? at.Z + (dz > 0 ? 1.01f : -0.01f) : at.Z + b;
                    Assert.True(VehicleSolids.Contains(cells, x, y, z), $"{kind}: a hole beside {at} toward {dx} {dy} {dz}");
                }
            }
        }

        // The boat is all forms, and each of those is a closed body of its own.
        Assert.True(covered > 8 && drawn > 20, $"{covered} covered, {drawn} drawn");
        Assert.DoesNotContain(Cells(Boat).Blocks.Keys, c => !Cells(Boat).Shapes.ContainsKey(c));
        Assert.Contains("worldShape: grid.Shapes.Count > 0 ? ShapeAt : null", Script("ShipMeshBuilder.cs"), StringComparison.Ordinal); // without it those faces are culled
    }

    /// <summary>Both engines are whole engine blocks with nothing astern of them, so the ships' bells stand on them, and the glow sits in
    /// the bells.</summary>
    [Theory]
    [InlineData(Speeder)]
    [InlineData(Guardian)]
    public void TheEngines_CarryTheBellsOfTheShips(string kind)
    {
        var cells = Cells(kind);
        var engines = cells.Blocks.Where(c => Content.BlockById(c.Value)!.Key == "engine_nozzle").Select(c => c.Key).OrderBy(c => c.X).ToList();
        Assert.Equal(new[] { new Vector3i(0, 1, 0), new Vector3i(2, 1, 0) }, engines);
        Assert.All(engines, e => Assert.False(cells.Shapes.ContainsKey(e)));

        var list = cells.Blocks.Select(c => new HullCell(c.Key.X, c.Key.Y, c.Key.Z, c.Value.Value, cells.Shapes.GetValueOrDefault(c.Key), 0)).ToList();
        foreach (var level in Enum.GetValues<HullDetailLevel>())
        {
            var plan = HullDetailPlan.Build(list, Content, new HullDetailOptions { Level = level });
            Assert.Equal(2, plan.BellCount);
        }

        Assert.Contains("BellGlows = { new Vector3(-1f, 1.3f, -2.6f), new Vector3(1f, 1.3f, -2.6f) }", Script("SpeederView.cs"), StringComparison.Ordinal);
        Assert.Equal(-1f, VehicleHull.OffsetX + 0.5f); // the middle of the engine's stern face, and a little into the bell
        Assert.Equal(1.3f, VehicleHull.SpeederOffsetY + 1.5f, 3);
        Assert.InRange(2.6f, -VehicleHull.OffsetZ, -VehicleHull.OffsetZ + HullDetailGeometry.BellLength(1, 1));
    }

    /// <summary>The barrel ends where the server starts the beam and the client draws the flash, and its middle is the beam's line.</summary>
    [Fact]
    public void TheGuardiansBarrel_EndsAtTheMuzzle()
    {
        float x = -VehicleHull.OffsetX, y = VehicleWeaponRules.MuzzleUp - VehicleHull.SpeederOffsetY, z = VehicleWeaponRules.MuzzleAhead - VehicleHull.OffsetZ;
        var cells = Cells(Guardian);
        Assert.Equal(5.8f, z, 3);
        Assert.False(VehicleSolids.Contains(cells, x, y + 0.01f, z));
        Assert.False(VehicleSolids.Contains(cells, x, y - 0.01f, z));
        for (float at = 5.02f; at < z - 0.051f; at += 0.09f)
        {
            // Both halves: the middle of the barrel is on the border between the two rows of blocks.
            Assert.True(VehicleSolids.Contains(cells, x, y + 0.05f, at) && VehicleSolids.Contains(cells, x, y - 0.05f, at), $"the barrel is broken at {at}");
        }

        Assert.DoesNotContain(Cells(Speeder).Blocks.Keys, c => c.Z > 4);
    }

    /// <summary>The Guardian speeder is the speeder in other dyes: near black with blue lights, the laser in the place of the windscreen.</summary>
    [Fact]
    public void TheGuardianSpeeder_IsTheSpeederInItsOwnDress()
    {
        var own = Cells(Guardian);
        var speeder = Cells(Speeder);
        foreach (var at in speeder.Blocks.Keys.Where(c => c != new Vector3i(1, 1, 4)))
        {
            Assert.Equal(speeder.Shapes.GetValueOrDefault(at), own.Shapes.GetValueOrDefault(at));
        }

        Assert.Equal(VehicleForms.LaserMount, Shape(own, 1, 1, 4));
        foreach (var at in own.Blocks.Keys.Where(c => Key(own, c) != "engine_nozzle"))
        {
            Assert.Equal("iron_wall", Key(own, at)); // the block a dye covers like paint; on any other it only changes the hue
            Assert.True(own.Dyes[at].Tint is VehicleVoxels.GuardianHullTint or VehicleVoxels.GuardianMountTint or VehicleVoxels.GuardianBlue, $"{at}");
        }

        Assert.Equal(5, own.Dyes.Values.Count(d => d.Tint == VehicleVoxels.GuardianBlue)); // two headlamps, the tail light, the barrel's two halves

        Assert.True(VehicleVoxels.HasOwnLook(Guardian));
        Assert.False(VehicleVoxels.HasOwnLook(Speeder));
        Assert.False(VehicleVoxels.HasOwnLook(Boat));
        Assert.False(VehicleVoxels.HasOwnLook(null));
        Assert.Equal(0x3D8CFF, VehicleVoxels.GuardianBlue);
    }

    /// <summary>The owner's colour lies on the undyed hull blocks, with a form as well as without, and on the hood of the boat's motor. It
    /// goes through the hull paint of the ships, which paints a cell with a form like the cube beside it (SlopeFormsTests).</summary>
    [Fact]
    public void TheOwnersPaint_LiesOnTheHull_AlsoOnItsForms_NeverOnTheGuardiansDress()
    {
        var speeder = Cells(Speeder);
        var painted = speeder.Blocks.Where(c => Content.BlockById(c.Value)!.Key == "iron_wall" && !speeder.Dyes.ContainsKey(c.Key)).Select(c => c.Key).ToList();
        Assert.Equal(6, painted.Count(c => !speeder.Shapes.ContainsKey(c)));
        Assert.Equal(5, painted.Count(c => speeder.Shapes.ContainsKey(c)));
        Assert.Equal(3, speeder.Dyes.Values.Count(d => d.Tint == VehicleVoxels.StripeTint));
        var boat = Cells(Boat);
        Assert.False(boat.Dyes.ContainsKey(new Vector3i(1, 1, 0)));
        Assert.Equal("iron_wall", Key(boat, new Vector3i(1, 1, 0)));

        string ships = Script("ShipMeshBuilder.cs"), view = Script("SpeederView.cs"), held = Script("HeldMiniatures.cs");
        Assert.Contains("int rgb = own ? VehicleVoxels.GuardianHullTint : hullRgb;", ships, StringComparison.Ordinal);
        Assert.Contains("return BuildGrid(content, atlas, vehicle, HullPaint(content, hull), details, collider);", ships, StringComparison.Ordinal);
        Assert.Contains("s.HullColor != 0 ? s.HullColor : DefaultHullColor(obj.Boat), collider: true);", view, StringComparison.Ordinal);
        Assert.Contains("VehicleVoxels.Cells(kind,", held, StringComparison.Ordinal);
        Assert.Contains("ShipMeshBuilder.BuildVehicle(content, atlas, kind, vehicle,", held, StringComparison.Ordinal); // one source for the world and the hand
    }

    /// <summary>A design from the vehicle workshop is meshed from the player's cells and dyes alone; only its place moved with the box.</summary>
    [Fact]
    public void ABuiltDesign_KeepsItsBlocks_WithoutPaintOrDetails()
    {
        string view = Script("SpeederView.cs");
        Assert.Contains("bool built = VehicleVoxels.TryDesignCells(s.Design, Block, out var cells, out var dyes) && !own;", view, StringComparison.Ordinal);
        Assert.Contains("built ? new VehicleCells(cells, dyes) : VehicleVoxels.Cells(s.Kind, Block);", view, StringComparison.Ordinal);
        Assert.Contains("ShipMeshBuilder.BuildGrid(Game.Content, Game.Atlas, vehicle, null, null, collider: true)", view, StringComparison.Ordinal);
        Assert.Contains("obj.Boat ? BoatMeshOffset : MeshOffset;", view, StringComparison.Ordinal);
        Assert.Contains("built ? EngineGlows : BellGlows", view, StringComparison.Ordinal);
    }

    /// <summary>The drawn water stands up to 0.36 high in the boat's frame. Everywhere between the rails the boat has a floor above it, and
    /// the motor's screw is below it.</summary>
    [Fact]
    public void NoWaterShowsInTheBoat_AndTheScrewIsBelowIt()
    {
        const float water = 0.36f, lowWater = 0.24f;
        var boat = Cells(Boat);
        for (float z = 0.05f; z < 4.7f; z += 0.083f)
        {
            float half = z < 3f ? 1.4f : z < 4f ? 1.4f - (z - 3f) : ((4f - MathF.Floor((z - 4f) * 4f)) / 8f) - 0.02f;
            for (float x = -half; x <= half; x += 0.087f)
            {
                if (z < 1f && Math.Abs(x) < 0.5f)
                {
                    continue; // the motor hangs behind the stern there
                }

                Assert.True(VehicleSolids.TopAt(boat, 1.5f + x, z) > water + 0.3f, $"the water shows at {x}, {z}");
            }
        }

        Assert.True(VehicleSolids.Contains(boat, 1.5f, lowWater - 0.05f, 0.05f)); // the screw
        Assert.True(VehicleSolids.Contains(boat, 1.5f, 0.5f, 0.3f)); // the shaft
    }

    private static string Script(string name)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "client", "Assets", "BlocksBeyondTheStars", "Scripts", name))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
}
