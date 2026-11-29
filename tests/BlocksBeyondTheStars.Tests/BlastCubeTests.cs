// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Sounders;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4096–#4099 — the Blast Cube: the use key arms its detonator, after the countdown the cube is gone and a crater of
/// radius 4 is carved; every third removed cell yields its drop into one pile while tier-2 blocks stay; mining a beeping
/// cube defuses it; a cube in a crater goes off after its chain delay, at most eight per second; hostile animals and
/// machines are shoved and dazed, friendly ones and the player are left alone; fire never sets it off, the terrain
/// blaster does.
/// </summary>
public sealed class BlastCubeTests
{
    private static readonly Lazy<GameContent> Content = new(() => ContentLoader.LoadFromDirectory(TestPaths.DataDir()));

    private static NpcLifeWorld World(string name) => new(Content.Value, name, padHalf: 10);

    /// <summary>A spot in open air above the pad's east half — room for a stone box of radius 5 around it.</summary>
    private static Vector3i Spot(NpcLifeWorld w) => new(NpcLifeWorld.Cx + 6, w.Feet + 6, NpcLifeWorld.Cz);

    private static Vector3i At(Vector3i c, int dx, int dy, int dz) => new(c.X + dx, c.Y + dy, c.Z + dz);

    private static void Fill(NpcLifeWorld w, Vector3i c, int r, string key)
    {
        var id = w.Block(key);
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
                for (int dz = -r; dz <= r; dz++)
                {
                    w.Server.World.SetBlock(At(c, dx, dy, dz), id);
                }
    }

    private static void Cube(NpcLifeWorld w, Vector3i cell) => w.Server.World.SetBlock(cell, w.Block(BlastCubeRules.BlockKey));

    /// <summary>Five blocks west of the cell — within the use key's and the mining reach, outside the crater.</summary>
    private static void StandNear(NpcLifeWorld w, Vector3i cell)
        => w.Player.State.Position = new Vector3f(cell.X - 4.5f, cell.Y - 0.5f, cell.Z + 0.5f);

    private static void Run(NpcLifeWorld w, double seconds)
    {
        for (int i = 0, n = (int)Math.Round(seconds / 0.1); i < n; i++)
        {
            w.Server.Tick(0.1);
        }
    }

    [Fact]
    public void TheUseKey_ArmsTheCube_AndAfterItsCountdown_TheCubeIsGoneAndACraterCarved()
    {
        using var w = World("blast_cube_arm");
        var c = Spot(w);
        var stone = w.Block("stone");
        Fill(w, c, 5, "stone");
        Cube(w, c);
        StandNear(w, c);

        w.Server.UseBlockForTest(w.Player, c);

        Assert.True(w.Server.IsBlastCubeArmedForTest(c), "the use key arms the detonator");
        Assert.Contains(w.Transport.Messages().OfType<WorldFx>(), f => f.Kind == BlastCubeRules.ArmFx && Math.Abs(f.Strength - 3f) < 0.01f);

        Run(w, 2.5);
        Assert.Equal(w.Block(BlastCubeRules.BlockKey), w.Server.World.GetBlock(c)); // still beeping

        Run(w, 0.7);
        Assert.True(w.Server.World.GetBlock(c).IsAir, "the cube is used up");
        Assert.False(w.Server.IsBlastCubeArmedForTest(c));
        Assert.True(w.Server.World.GetBlock(At(c, 4, 0, 0)).IsAir, "the crater reaches radius 4");
        Assert.True(w.Server.World.GetBlock(At(c, 1, 1, 1)).IsAir);
        Assert.Equal(stone, w.Server.World.GetBlock(At(c, 5, 0, 0))); // beyond the radius
        Assert.Equal(stone, w.Server.World.GetBlock(At(c, 4, 1, 0))); // a sphere, not a cube
        var blast = Assert.Single(w.Transport.Messages().OfType<WorldFx>(), f => f.Kind == BlastCubeRules.BlastFx);
        Assert.Equal(0f, blast.Radius); // a Blast Cube never pushes a player
    }

    [Fact]
    public void TheCrater_YieldsEveryThirdBlockAsOnePile_AndLeavesHardBlocksStanding()
    {
        using var w = World("blast_cube_loot");
        var c = Spot(w);
        Fill(w, c, 5, "stone");
        var obsidian = w.Block("obsidian");
        w.Server.World.SetBlock(At(c, 1, 0, 0), obsidian); // tool tier 2: the cube cannot break it
        Cube(w, c);
        int stoneCarried = w.Player.State.Inventory.CountOf("stone");

        w.Server.DetonateBlastCubeForTest(c, NpcLifeWorld.Owner);

        Assert.Equal(obsidian, w.Server.World.GetBlock(At(c, 1, 0, 0)));
        // 257 cells: the cube, the obsidian and 255 stones — every third of those (an even pick) is the yield.
        var pile = Assert.Single(w.Server.DropPackets, d => d.Items.Any(s => s.Item == "stone"));
        Assert.Equal(86, pile.Items.Where(s => s.Item == "stone").Sum(s => s.Count));
        Assert.Equal(stoneCarried, w.Player.State.Inventory.CountOf("stone")); // on the ground, not in the pack
    }

    [Fact]
    public void MiningABeepingCube_DefusesIt_AndHandsItBack()
    {
        using var w = World("blast_cube_defuse");
        var c = Spot(w);
        var stone = w.Block("stone");
        Fill(w, c, 3, "stone");
        Cube(w, c);
        StandNear(w, c);
        w.Server.World.SetBlock(At(c, -1, 0, 0), BlocksBeyondTheStars.Shared.Primitives.BlockId.Air); // a line of sight to the cube
        w.Server.World.SetBlock(At(c, -2, 0, 0), BlocksBeyondTheStars.Shared.Primitives.BlockId.Air);
        w.Server.World.SetBlock(At(c, -3, 0, 0), BlocksBeyondTheStars.Shared.Primitives.BlockId.Air);
        int before = w.Player.State.Inventory.CountOf(BlastCubeRules.BlockKey);

        w.Server.UseBlockForTest(w.Player, c);
        w.Server.MineBlock(NpcLifeWorld.Owner, c.X, c.Y, c.Z);

        Assert.True(w.Server.World.GetBlock(c).IsAir);
        Assert.False(w.Server.IsBlastCubeArmedForTest(c), "a mined cube stops counting down");
        Assert.Equal(before + 1, w.Player.State.Inventory.CountOf(BlastCubeRules.BlockKey));
        Run(w, 4);
        Assert.Equal(stone, w.Server.World.GetBlock(At(c, 1, 0, 0))); // nothing went off
    }

    [Fact]
    public void ACubeCaughtInACrater_GoesOffItselfAfterItsChainDelay()
    {
        using var w = World("blast_cube_chain");
        var c = Spot(w);
        Fill(w, c, 3, "stone");
        var second = At(c, 2, 0, 0);
        Cube(w, c);
        Cube(w, second);

        w.Server.ArmBlastCubeForTest(c, NpcLifeWorld.Owner);
        Run(w, 3.1);

        Assert.True(w.Server.World.GetBlock(c).IsAir, "the first cube went off");
        Assert.Equal(w.Block(BlastCubeRules.BlockKey), w.Server.World.GetBlock(second)); // caught, not destroyed …
        Assert.True(w.Server.IsBlastCubeArmedForTest(second), "… but set off");

        Run(w, 0.6);
        Assert.True(w.Server.World.GetBlock(second).IsAir, "it goes off half a second later");
        Assert.Equal(0, w.Server.ArmedBlastCubeCountForTest);
    }

    [Fact]
    public void AtMostEightCubesGoOffPerSecond_TheRestWaitTheirTurn()
    {
        using var w = World("blast_cube_cap");
        var row = Enumerable.Range(0, 12).Select(i => new Vector3i(NpcLifeWorld.Cx - 30 + (6 * i), w.Feet + 8, NpcLifeWorld.Cz)).ToList();
        foreach (var cell in row)
        {
            Cube(w, cell);
            w.Server.ArmBlastCubeForTest(cell, NpcLifeWorld.Owner);
        }

        for (int i = 0; i < 50 && w.Server.ArmedBlastCubeCountForTest == row.Count; i++)
        {
            w.Server.Tick(0.1);
        }

        Assert.Equal(row.Count - BlastCubeRules.MaxBlastsPerSecond, w.Server.ArmedBlastCubeCountForTest); // eight at once
        Run(w, 1.0);
        Assert.Equal(0, w.Server.ArmedBlastCubeCountForTest);
        Assert.All(row, cell => Assert.True(w.Server.World.GetBlock(cell).IsAir));
    }

    [Fact]
    public void TheShockwave_DazesHostileAnimalsAndMachines_LeavesFriendlyOnesAndThePlayerAlone()
    {
        using var w = World("blast_cube_shove");
        var c = new Vector3i(NpcLifeWorld.Cx - 4, w.Feet, NpcLifeWorld.Cz); // standing on the pad, room to the east
        Cube(w, c);
        float cx = c.X + 0.5f, cz = c.Z + 0.5f;
        var sp = Walker(w.Server);
        var hostile = Animal(w, sp, cx + 4.5f, cz, provoked: true);
        var friendly = Animal(w, sp, cx, cz + 4.5f, provoked: false);
        w.Server.SpawnPlanetEnemyAtForTest(new Vector3f(cx, w.Feet, cz - 4.5f), damagePerSecond: 0f);
        var machine = w.Server.PlanetEnemies.Last();
        var standing = new Vector3f(cx - 4.5f, w.Feet, cz);
        w.Player.State.Position = standing;
        float hostileX = hostile.Position.X;
        float health = w.Player.State.Health;

        w.Server.DetonateBlastCubeForTest(c, NpcLifeWorld.Owner);

        Assert.True(w.Server.IsStaggeredForTest(hostile.Id), "the angry animal is dazed");
        Assert.True(hostile.Position.X > hostileX, "and shoved away from the cube");
        Assert.True(w.Server.IsStaggeredForTest(machine.Id), "a machine is dazed too");
        Assert.False(w.Server.IsStaggeredForTest(friendly.Id), "a friendly animal is left alone");
        Assert.Equal(200f, hostile.Hull); // it never hurts
        Assert.Equal(standing, w.Player.State.Position); // the player is never pushed …
        Assert.Equal(health, w.Player.State.Health); // … nor hurt
    }

    [Fact]
    public void FireNeverSetsItOff_TheTerrainBlasterDoes()
    {
        using var w = World("blast_cube_fire");
        var c = Spot(w);
        Cube(w, c);
        StandNear(w, c);

        w.Server.IgniteForTest(c.X, c.Y, c.Z);
        Assert.Equal(w.Block(BlastCubeRules.BlockKey), w.Server.World.GetBlock(c));
        Assert.False(w.Server.IsBlastCubeArmedForTest(c), "fire, torches and lava never arm it");

        w.Player.State.Inventory.Add("terrain_blaster", 1, 1);
        w.Player.State.SuitEnergy = 100f;
        w.Server.UseGadgetForTest(NpcLifeWorld.Owner, "terrain_blaster", new Vector3f(c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f));

        Assert.Equal(w.Block(BlastCubeRules.BlockKey), w.Server.World.GetBlock(c)); // a blast does not destroy it …
        Assert.True(w.Server.IsBlastCubeArmedForTest(c), "… it sets it off");
    }

    [Fact]
    public void TheContent_IsAHandRecipeOfStarterMaterials_AndAUsableBlockWithSaneBlastNumbers()
    {
        var content = Content.Value;
        var block = content.GetBlock(BlastCubeRules.BlockKey)!;
        Assert.True(block.Usable);
        Assert.False(block.Flammable);
        Assert.NotNull(block.Blast);
        Assert.Empty(block.Blast!.Problems(block.Key));
        Assert.Equal(BlastCubeRules.BlockKey, content.GetItem(BlastCubeRules.BlockKey)!.PlacesBlock);

        var recipe = content.Recipes.Values.Single(r => r.Outputs.Any(o => o.Item == BlastCubeRules.BlockKey));
        Assert.Equal(CraftingStation.Hand, recipe.Station);
        Assert.True(string.IsNullOrEmpty(recipe.RequiredBlueprint));
        Assert.All(recipe.Inputs, i => Assert.True(content.GetBlock(i.Item) is null || content.GetBlock(i.Item)!.MinToolTier <= 1));
    }

    [Fact]
    public void TheLootPick_TakesEveryThirdCell_AndTheBeepQuickens()
    {
        Assert.Equal(10, Enumerable.Range(0, 31).Count(i => BlastCubeRules.TakesLoot(i, 0.34f)));
        Assert.False(BlastCubeRules.TakesLoot(0, 0.34f));
        Assert.True(BlastCubeRules.TakesLoot(2, 0.34f));
        Assert.Equal(0, Enumerable.Range(0, 31).Count(i => BlastCubeRules.TakesLoot(i, 0f)));
        Assert.Equal(31, Enumerable.Range(0, 31).Count(i => BlastCubeRules.TakesLoot(i, 1f)));
        Assert.True(BlastCubeRules.BeepInterval(2.5f) > BlastCubeRules.BeepInterval(1.5f));
        Assert.True(BlastCubeRules.BeepInterval(1.5f) > BlastCubeRules.BeepInterval(0.2f));
    }

    private static CreatureSpecies Walker(SvGameServer server)
        => server.SpeciesRoster
            .Where(sp => CreatureMotion.ClassOf(sp) == MotionClass.Walker && !CreatureMotion.IsGiant(sp)
                && !ArachnidRules.Lurks(sp) && !sp.Hostile && !SoundersFauna.IsSoundrak(sp))
            .OrderBy(sp => sp.Size)
            .First();

    private static CombatEntity Animal(NpcLifeWorld w, CreatureSpecies sp, float x, float z, bool provoked)
    {
        string id = w.Server.SpawnCreatureAtForTest(new Vector3f(x, w.Feet, z), sp.Id);
        var c = w.Server.Creatures.First(e => e.Id == id);
        c.HullMax = c.Hull = 200f;
        c.ProvokeTimer = provoked ? 60 : 0; // a provoked animal is hostile until it calms down
        return c;
    }
}
