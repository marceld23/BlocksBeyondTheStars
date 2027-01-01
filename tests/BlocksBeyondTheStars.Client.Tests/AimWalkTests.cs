// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The walk along the aim ray (<see cref="AimWalk"/>): the block march mining and placing always had, and the part of a growth
/// form that is drawn outside its cell, which belongs to the plant.
/// </summary>
public sealed class AimWalkTests
{
    private const float Reach = 8f; // PlayerController.Reach
    private const string Water = "water";
    private const string Lava = "lava"; // here: the fluid whose surface is the target

    /// <summary>A few blocks in an empty world.</summary>
    private readonly struct Cells : IAimCells
    {
        private readonly Dictionary<(int X, int Y, int Z), string> _blocks;

        public Cells(Dictionary<(int X, int Y, int Z), string> blocks) => _blocks = blocks;

        public AimCell At(int x, int y, int z, bool fromFluid) => KeyAt(x, y, z) switch
        {
            null => AimCell.Open,
            Water => AimCell.Fluid,
            Lava => fromFluid ? AimCell.Fluid : AimCell.Surface,
            _ => AimCell.Block,
        };

        public bool IsFluid(int x, int y, int z) => KeyAt(x, y, z) is Water or Lava;

        public string? KeyAt(int x, int y, int z) => _blocks.GetValueOrDefault((x, y, z));
    }

    private static AimRay Toward(float ox, float oy, float oz, float x, float y, float z, float length = Reach)
    {
        float dx = x - ox, dy = y - oy, dz = z - oz, n = MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        return new AimRay(ox, oy, oz, dx / n, dy / n, dz / n, length);
    }

    private static bool March(Dictionary<(int X, int Y, int Z), string> blocks, in AimRay ray, out AimHit hit, int circumference = WorldConstants.Circumference)
    {
        var cells = new Cells(blocks);
        return AimWalk.March(ref cells, ray, circumference, out hit);
    }

    /// <summary>A cell in layer 0 whose bundle of this form has a given height step.</summary>
    private static (int X, int Z) CellOfStep(string key, int step)
    {
        for (int i = 0; i < 4096; i++)
        {
            if (GrowthForms.StepAt(key, i % 64, 0, i / 64) == step)
            {
                return (i % 64, i / 64);
            }
        }

        throw new InvalidOperationException($"no cell of {key} has step {step}");
    }

    private static void AssertCell((int X, int Y, int Z) cell, (int X, int Y, int Z) place, AimHit hit)
    {
        Assert.Equal(cell, (hit.X, hit.Y, hit.Z));
        Assert.Equal(place, (hit.PlaceX, hit.PlaceY, hit.PlaceZ));
    }

    /// <summary>#4928: the stone drill digs 12 blocks away, a door is only taken out from 8. One that stands between keeps the
    /// wall behind it whole; one behind the wall, or none (infinitely far), changes nothing.</summary>
    [Theory]
    [InlineData(4f, 9.5f, true)]
    [InlineData(4f, 11f, false)]  // behind the wall's face
    [InlineData(4f, float.PositiveInfinity, false)]
    [InlineData(0f, 9.5f, false)] // the normal reach: the door itself was asked first, as ever
    public void AFarDig_StopsAtADoorInFrontOfTheWall(float further, float door, bool stops)
    {
        var ray = Toward(0.5f, 1.5f, 0.5f, 20.5f, 1.5f, 0.5f, Reach + 4f);
        Assert.True(March(new() { [(11, 1, 0)] = "stone" }, ray, out var wall)); // its face is 10.5 away

        Assert.Equal(stops, DoorAim.StopsFarDig(further, door, ray, wall));
        Assert.Equal(door <= 10.5f, DoorAim.StandsBefore(door, ray, wall));
    }

    [Fact]
    public void ABlock_IsHit_AndTheCellBeforeItsFaceTakesThePlacedOne()
    {
        var blocks = new Dictionary<(int X, int Y, int Z), string> { [(4, 0, 0)] = "stone" };
        Assert.True(March(blocks, Toward(0.5f, 0.5f, 0.5f, 4.5f, 0.5f, 0.5f), out var hit));
        AssertCell((4, 0, 0), (3, 0, 0), hit);
        Assert.Equal(3.5f, hit.Distance, 3);
        Assert.False(hit.OutsideCell);
        Assert.False(March(blocks, Toward(0.5f, 0.5f, 0.5f, 4.5f, 0.5f, 0.5f, length: 3f), out _));
    }

    [Theory]
    [InlineData(GrowthForms.PrismClusterKey)]
    [InlineData(GrowthForms.OrbClusterKey)]
    [InlineData(GrowthForms.BigTuftKey)]
    [InlineData(GrowthForms.FingerCoralKey)]
    public void TheTipOfAStandingForm_IsThePlant(string key)
    {
        var (x, z) = CellOfStep(key, GrowthForms.Steps - 1);
        float tip = GrowthForms.HeightOfStep(key, GrowthForms.Steps - 1) - 0.03f;
        Assert.True(tip > 1f, "the highest bundle rises above its cell");

        // Something stands behind it, which the ray took before.
        var blocks = new Dictionary<(int X, int Y, int Z), string> { [(x, 0, z)] = key, [(x + 3, 1, z)] = "stone" };
        var level = Toward(x - 3.5f, tip, z + 0.5f, x + 0.5f, tip, z + 0.5f);
        Assert.True(March(blocks, level, out var hit));
        AssertCell((x, 0, z), (x, 1, z), hit);
        Assert.True(hit.OutsideCell);
        Assert.Equal(4f - AimWalk.TipHalfWidth, hit.Distance, 3);

        // Over the tip and beside it the ray goes on to the stone.
        Assert.True(March(blocks, Toward(x - 3.5f, tip + 0.06f, z + 0.5f, x + 0.5f, tip + 0.06f, z + 0.5f), out hit));
        Assert.Equal((x + 3, 1, z), (hit.X, hit.Y, hit.Z));
        Assert.True(March(blocks, Toward(x - 3.5f, tip, z + 0.95f, x + 0.5f, tip, z + 0.95f), out hit));
        Assert.Equal((x + 3, 1, z), (hit.X, hit.Y, hit.Z));
    }

    /// <summary>The cell alone decides how high the bundle is, as for the drawn body.</summary>
    [Fact]
    public void ALowBundle_HasNothingAboveItsCell()
    {
        const string Key = GrowthForms.PrismClusterKey;
        var (x, z) = CellOfStep(Key, 0);
        Assert.True(GrowthForms.HeightOfStep(Key, 0) < 1f);
        var blocks = new Dictionary<(int X, int Y, int Z), string> { [(x, 0, z)] = Key };
        Assert.False(March(blocks, Toward(x - 3.5f, 1.02f, z + 0.5f, x + 0.5f, 1.02f, z + 0.5f), out _));
    }

    [Fact]
    public void ABlockThatReallyStandsInTheCellAbove_Wins()
    {
        const string Key = GrowthForms.PrismClusterKey;
        var (x, z) = CellOfStep(Key, GrowthForms.Steps - 1);
        var ray = Toward(x - 3.5f, 1.3f, z + 0.5f, x + 0.5f, 1.3f, z + 0.5f);
        foreach (string above in new[] { "glass", Lava })
        {
            var blocks = new Dictionary<(int X, int Y, int Z), string> { [(x, 0, z)] = Key, [(x, 1, z)] = above };
            Assert.True(March(blocks, ray, out var hit));
            Assert.Equal((x, 1, z), (hit.X, hit.Y, hit.Z));
            Assert.False(hit.OutsideCell);
        }

        // Water the ray passes through hides nothing: a coral on the sea floor.
        var sea = new Dictionary<(int X, int Y, int Z), string> { [(x, 0, z)] = Key, [(x, 1, z)] = Water };
        Assert.True(March(sea, ray, out var under));
        AssertCell((x, 0, z), (x, 1, z), under);
    }

    [Fact]
    public void ABlossomVine_IsHitWhereItHangsUnderItsCell()
    {
        const string Key = GrowthForms.BlossomVineKey;
        var (x, z) = CellOfStep(Key, GrowthForms.Steps - 1);
        float drop = GrowthForms.HeightOfStep(Key, GrowthForms.Steps - 1) - 1f;
        var blocks = new Dictionary<(int X, int Y, int Z), string> { [(x, 0, z)] = Key, [(x, 1, z)] = "leaves", [(x, -1, z + 3)] = "stone" };

        Assert.True(March(blocks, Toward(x + 0.5f, -drop + 0.03f, z - 2.5f, x + 0.5f, -drop + 0.03f, z + 0.5f), out var hit));
        AssertCell((x, 0, z), (x, -1, z), hit);
        Assert.True(hit.OutsideCell);

        // Under its end the way is free, and from right below it the strand is hit from its end.
        Assert.True(March(blocks, Toward(x + 0.5f, -drop - 0.03f, z - 2.5f, x + 0.5f, -drop - 0.03f, z + 0.5f), out hit));
        Assert.Equal((x, -1, z + 3), (hit.X, hit.Y, hit.Z));
        Assert.True(March(blocks, Toward(x + 0.5f, -3f, z + 0.5f, x + 0.5f, 0f, z + 0.5f), out hit));
        AssertCell((x, 0, z), (x, -1, z), hit);
        Assert.Equal(3f - drop, hit.Distance, 3);
    }

    /// <summary>A hanging form does not reach upward, a standing one not downward, and a ledge vine ends with its cell.</summary>
    [Theory]
    [InlineData(GrowthForms.BlossomVineKey, 1.02f)]
    [InlineData(GrowthForms.LedgeVineKey, 1.02f)]
    [InlineData(GrowthForms.LedgeVineKey, -0.02f)]
    [InlineData(GrowthForms.PrismClusterKey, -0.02f)]
    public void AForm_ReachesOnlyItsOwnWay(string key, float y)
    {
        var (x, z) = CellOfStep(key, GrowthForms.Steps - 1);
        var blocks = new Dictionary<(int X, int Y, int Z), string> { [(x, 0, z)] = key };
        Assert.False(March(blocks, Toward(x - 3.5f, y, z + 0.5f, x + 0.5f, y, z + 0.5f), out _));
    }

    /// <summary>A player who stands in a tall tuft must still reach what is before him.</summary>
    [Fact]
    public void AnEyeInsideATip_LooksOutOfThePlant()
    {
        const string Key = GrowthForms.PrismClusterKey;
        var (x, z) = CellOfStep(Key, GrowthForms.Steps - 1);
        var blocks = new Dictionary<(int X, int Y, int Z), string> { [(x, 0, z)] = Key, [(x + 3, 1, z)] = "stone" };
        Assert.True(March(blocks, Toward(x + 0.5f, 1.2f, z + 0.5f, x + 3.5f, 1.2f, z + 0.5f), out var hit));
        Assert.Equal((x + 3, 1, z), (hit.X, hit.Y, hit.Z));
    }

    /// <summary>The scene runs on past the world's seam; the height is the one of the cell inside the world, as it is drawn.</summary>
    [Fact]
    public void BeyondTheSeam_TheHeightIsTheCanonicalCells()
    {
        const string Key = GrowthForms.PrismClusterKey;
        const int Around = 512;
        int checkedCells = 0;
        for (int x = -40; x < 0; x++)
        {
            float height = GrowthForms.Height(Key, WorldConstants.WrapX(x, Around), 0, 0);
            if (Math.Abs(height - GrowthForms.Height(Key, x, 0, 0)) < 0.01f)
            {
                continue;
            }

            checkedCells++;
            var blocks = new Dictionary<(int X, int Y, int Z), string> { [(x, 0, 0)] = Key };
            foreach (float y in new[] { 1.05f, 1.2f, 1.4f })
            {
                Assert.Equal(y < height, March(blocks, Toward(x + 0.5f, y, -2.5f, x + 0.5f, y, 0.5f), out _, Around));
            }
        }

        Assert.True(checkedCells > 10, "cells whose height differs without the wrap");
    }

    /// <summary>What the player's march did before: every ray that meets no tip still ends exactly where it did, and a tip is only
    /// ever hit before the old end. The server measures its reach to the plant's own cell: 8 blocks and one of slack.</summary>
    [Fact]
    public void WithoutATipInTheWay_TheWalkIsTheOldOne()
    {
        var rng = new Random(62);
        int tips = 0, plain = 0;
        for (int world = 0; world < 40; world++)
        {
            var blocks = RandomBlocks(rng);
            for (int i = 0; i < 500; i++)
            {
                float ox = Between(rng, -6f, 6f), oy = Between(rng, -4f, 4f), oz = Between(rng, -6f, 6f);
                var ray = Toward(ox, oy, oz, Between(rng, -6f, 6f), Between(rng, -4f, 4f), Between(rng, -6f, 6f));
                bool was = OldMarch(new Cells(blocks), ray, out var old);
                bool now = March(blocks, ray, out var hit);
                if (now && hit.OutsideCell)
                {
                    tips++;
                    Assert.True(!was || hit.Distance <= old.Distance + 1e-3f);
                    Assert.True(GrowthForms.IsGrowthForm(blocks[(hit.X, hit.Y, hit.Z)]));
                    Assert.Equal((hit.X, hit.Z), (hit.PlaceX, hit.PlaceZ));
                    Assert.Equal(1, Math.Abs(hit.PlaceY - hit.Y));
                    Assert.False(blocks.TryGetValue((hit.PlaceX, hit.PlaceY, hit.PlaceZ), out string? there) && there != Water && there != Lava);
                    Assert.True(DistanceToCell(ray, hit) < Reach + 1f);
                    continue;
                }

                plain++;
                Assert.Equal(was, now);
                Assert.Equal((old.X, old.Y, old.Z, old.PlaceX, old.PlaceY, old.PlaceZ), (hit.X, hit.Y, hit.Z, hit.PlaceX, hit.PlaceY, hit.PlaceZ));
            }
        }

        Assert.True(tips > 200 && plain > 10000, $"{tips} tips, {plain} other rays");
    }

    private static float Between(Random rng, float min, float max) => min + ((float)rng.NextDouble() * (max - min));

    private static Dictionary<(int X, int Y, int Z), string> RandomBlocks(Random rng)
    {
        var blocks = new Dictionary<(int X, int Y, int Z), string>();
        for (int i = 0; i < 220; i++)
        {
            string key = rng.Next(4) switch
            {
                0 => "stone",
                1 => rng.Next(2) == 0 ? Water : Lava,
                _ => GrowthForms.Keys[rng.Next(GrowthForms.Keys.Count)],
            };
            blocks[(rng.Next(-7, 8), rng.Next(-5, 6), rng.Next(-7, 8))] = key;
        }

        return blocks;
    }

    private static float DistanceToCell(in AimRay ray, AimHit hit)
    {
        float x = ray.Ox - Math.Clamp(ray.Ox, hit.X, hit.X + 1f), y = ray.Oy - Math.Clamp(ray.Oy, hit.Y, hit.Y + 1f), z = ray.Oz - Math.Clamp(ray.Oz, hit.Z, hit.Z + 1f);
        return MathF.Sqrt((x * x) + (y * y) + (z * z));
    }

    /// <summary>The march as it stood in PlayerController before the growth forms (its AimTarget, without the parked ships).</summary>
    private static bool OldMarch(Cells world, in AimRay ray, out AimHit hit)
    {
        int x = (int)MathF.Floor(ray.Ox), y = (int)MathF.Floor(ray.Oy), z = (int)MathF.Floor(ray.Oz);
        int px = x, py = y, pz = z;
        int sx = ray.Dx >= 0 ? 1 : -1, sy = ray.Dy >= 0 ? 1 : -1, sz = ray.Dz >= 0 ? 1 : -1;
        float invx = MathF.Abs(ray.Dx) > 1e-6f ? 1f / MathF.Abs(ray.Dx) : float.PositiveInfinity;
        float invy = MathF.Abs(ray.Dy) > 1e-6f ? 1f / MathF.Abs(ray.Dy) : float.PositiveInfinity;
        float invz = MathF.Abs(ray.Dz) > 1e-6f ? 1f / MathF.Abs(ray.Dz) : float.PositiveInfinity;
        float tMaxX = float.IsInfinity(invx) ? float.PositiveInfinity : (ray.Dx > 0 ? (x + 1 - ray.Ox) : (ray.Ox - x)) * invx;
        float tMaxY = float.IsInfinity(invy) ? float.PositiveInfinity : (ray.Dy > 0 ? (y + 1 - ray.Oy) : (ray.Oy - y)) * invy;
        float tMaxZ = float.IsInfinity(invz) ? float.PositiveInfinity : (ray.Dz > 0 ? (z + 1 - ray.Oz) : (ray.Oz - z)) * invz;

        bool prevFluid = world.IsFluid(x, y, z);
        float t = 0f;
        for (int i = 0; i < 80 && t <= ray.Length; i++)
        {
            string? key = world.KeyAt(x, y, z);
            bool fluid = key is Water or Lava;
            if (key != null && !fluid)
            {
                hit = new AimHit(x, y, z, px, py, pz, t, false);
                return true;
            }

            if (key == Lava && !prevFluid)
            {
                hit = new AimHit(x, y, z, x, y, z, t, false);
                return true;
            }

            prevFluid = fluid;
            px = x;
            py = y;
            pz = z;
            if (tMaxX <= tMaxY && tMaxX <= tMaxZ)
            {
                x += sx;
                t = tMaxX;
                tMaxX += invx;
            }
            else if (tMaxY <= tMaxZ)
            {
                y += sy;
                t = tMaxY;
                tMaxY += invy;
            }
            else
            {
                z += sz;
                t = tMaxZ;
                tMaxZ += invz;
            }
        }

        hit = default;
        return false;
    }
}
