// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The bare fist on hard material (#4621 — Justus, 2026-12-24: in Hard Survival "you should be able to hit hard material,
/// but it should hurt you — not much, but the more cracks, the more damage"), on a live server. Every other mode keeps
/// refusing the swing, titanium-class blocks keep asking for their drill, and the fist never takes the last health.
/// </summary>
public sealed class BareFistTests : IDisposable
{
    private const int Cx = 300, Cz = 300;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_fist_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose() => SoundersStage.Delete(_root);

    /// <summary>A player with an empty hand beside one block of the given kind.</summary>
    private (SvGameServer Server, IDisposable Repo, PlayerSession Player, Vector3i Block) Stage(string block, DeathPenalty penalty = DeathPenalty.Revive)
    {
        var server = SoundersStage.Started(_root, "Fist", _content, out var repo, c => c.Rules.DeathPenalty = penalty);
        SoundersStage.Pacify(server);
        int padY = SoundersStage.Pad(server, _content, Cx, Cz, 6);
        var player = SoundersStage.OnFoot(server, "Justus", new Vector3f(Cx + 0.5f, padY + 1, Cz + 0.5f));
        player.State.SelectedHotbarSlot = 0;
        player.State.Inventory.SetSlot(0, null);
        player.State.Health = 100f;
        var pos = new Vector3i(Cx + 1, padY + 1, Cz);
        server.World.SetBlock(pos, _content.GetBlock(block)!.NumericId);
        return (server, repo, player, pos);
    }

    /// <summary>Hits until the block is gone or <paramref name="most"/> hits are done; the health each hit cost.</summary>
    private static List<float> HitUntilBroken(SvGameServer server, PlayerSession p, Vector3i pos, int most = 60)
    {
        var costs = new List<float>();
        while (costs.Count < most && !server.World.GetBlock(pos).IsAir)
        {
            float before = p.State.Health;
            server.MineBlockOnce(p.State.Name, pos.X, pos.Y, pos.Z);
            costs.Add(before - p.State.Health);
        }

        return costs;
    }

    [Fact]
    public void TheRule_TakesWhatTheWeakestPickaxeTakes_AndHurtsMoreWithTheCracks()
    {
        var hand = new ToolProperties { Kind = ToolKind.None, Tier = 0 };
        var stone = _content.GetBlock("stone")!;
        var pickaxe = _content.GetItem("wood_pickaxe")!.Tool!;
        Assert.True(BareFistRules.Covers(hand, stone));
        Assert.False(BareFistRules.Covers(hand, _content.GetBlock("machine_block")!));             // titanium-class
        Assert.False(BareFistRules.Covers(hand, _content.GetBlock("dirt")!));                       // never needed a tool: no price
        Assert.False(BareFistRules.Covers(_content.GetItem("machete")!.Tool!, stone));              // a weapon is no fist
        Assert.True(BareFistRules.Power < pickaxe.MiningPower, "The first pickaxe must be worth making.");
        Assert.All(_content.Blocks.Values.Where(b => BareFistRules.Covers(hand, b)), b => Assert.True(MiningRules.ToolCanMine(pickaxe, b), b.Key));

        Assert.Equal(0.5f, BareFistRules.Hurt(0f), 3);
        Assert.Equal(1.25f, BareFistRules.Hurt(0.5f), 3);
        Assert.Equal(2f, BareFistRules.Hurt(1f), 3);
        Assert.Equal(2f, BareFistRules.Hurt(7f), 3);
        Assert.True(BareFistRules.KeepsHitting(BareFistRules.HealthFloor + 2f)); // a held button never runs into the refusal
        Assert.False(BareFistRules.KeepsHitting(BareFistRules.HealthFloor + 1.9f));
    }

    [Fact]
    public void AHardBlock_TakesTheHandAboutThreeTimesAsLongAsTheFirstPickaxe()
    {
        // #4673: 16 hits of 0.4 at the soft blocks' rhythm took 3.5 s — the wooden pickaxe needs 3.1 s.
        float hardness = _content.GetBlock("stone")!.Hardness;
        double hand = Math.Ceiling(hardness / BareFistRules.Power) * BareFistRules.HitSeconds(hard: true);
        double pickaxe = Math.Ceiling(hardness / _content.GetItem("wood_pickaxe")!.Tool!.MiningPower) * MiningRules.ToolHitSeconds;
        Assert.InRange(hand, 8.0, 10.0);
        Assert.InRange(hand / pickaxe, 2.5, 3.5);

        // Soft blocks and the tools keep their rhythm.
        Assert.Equal(0.22f, BareFistRules.HitSeconds(hard: false));
        Assert.Equal(0.28f, MiningRules.ToolHitSeconds);
    }

    [Fact]
    public void InHardSurvival_StoneGivesWay_AndEveryHitCostsMoreThanTheLast()
    {
        var (server, repo, player, pos) = Stage("stone");
        using (repo)
        {
            var costs = HitUntilBroken(server, player, pos);

            Assert.True(server.World.GetBlock(pos).IsAir, "Stone must break in the end.");
            Assert.Equal((int)Math.Ceiling(_content.GetBlock("stone")!.Hardness / BareFistRules.Power), costs.Count);
            Assert.All(costs, c => Assert.InRange(c, BareFistRules.HurtAtFirst, BareFistRules.HurtAtFirst + BareFistRules.HurtByCracks + 0.001f));
            Assert.All(costs.Zip(costs.Skip(1)), pair => Assert.True(pair.Second > pair.First - 0.001f, "The hurt must grow with the cracks."));
            Assert.True(costs[^1] > costs[0] + 1f);
            Assert.Equal(1, player.State.Inventory.CountOf("stone"));                               // the drop comes as usual
            Assert.True(server.HealingPausedForTest(player.State.PlayerId), "The body's own healing waits after such a hit.");
            Assert.True(player.Hazards.FistHintTold);
        }
    }

    [Theory]
    [InlineData(DeathPenalty.Light)]
    [InlineData(DeathPenalty.Hard)]
    public void InEveryOtherWorld_TheSwingIsRefusedAndCostsNothing(DeathPenalty penalty)
    {
        var (server, repo, player, pos) = Stage("stone", penalty);
        using (repo)
        {
            Assert.All(HitUntilBroken(server, player, pos, most: 20), c => Assert.Equal(0f, c));
            Assert.False(server.World.GetBlock(pos).IsAir);
        }
    }

    [Fact]
    public void TitaniumClassBlocks_KeepTheToolRule_AndAPlayerWhomNothingHurtsPaysNothing()
    {
        var (server, repo, player, pos) = Stage("machine_block");
        using (repo)
        {
            Assert.All(HitUntilBroken(server, player, pos, most: 40), c => Assert.Equal(0f, c));
            Assert.False(server.World.GetBlock(pos).IsAir);

            server.World.SetBlock(pos, _content.GetBlock("stone")!.NumericId);
            player.State.GodMode = true;
            Assert.All(HitUntilBroken(server, player, pos, most: 40), c => Assert.Equal(0f, c));
            Assert.True(server.World.GetBlock(pos).IsAir);
        }
    }

    [Fact]
    public void TheFistNeverTakesTheLastHealth()
    {
        var (server, repo, player, pos) = Stage("stone");
        using (repo)
        {
            player.State.Health = BareFistRules.HealthFloor + 3f;
            HitUntilBroken(server, player, pos);

            Assert.False(server.World.GetBlock(pos).IsAir, "Too hurt to go on: the block stands.");
            Assert.InRange(player.State.Health, BareFistRules.HealthFloor, BareFistRules.HealthFloor + 3f);

            player.State.Health = 100f; // rested — the cracks are still there
            Assert.True(HitUntilBroken(server, player, pos).Count < Math.Ceiling(_content.GetBlock("stone")!.Hardness / BareFistRules.Power));
            Assert.True(server.World.GetBlock(pos).IsAir);
        }
    }

    [Fact]
    public void AToolInTheHand_MinesAsEver_WithoutHurting()
    {
        var (server, repo, player, pos) = Stage("stone");
        using (repo)
        {
            player.State.Inventory.SetSlot(0, new ItemStack("wood_pickaxe", 1));
            Assert.All(HitUntilBroken(server, player, pos), c => Assert.Equal(0f, c));
            Assert.True(server.World.GetBlock(pos).IsAir);
            Assert.False(player.Hazards.FistHintTold);
        }
    }

    [Fact]
    public void TheTexts_ExistInGermanAndEnglish()
    {
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            foreach (string key in new[] { "srv.mine.fist_hint", "srv.mine.fist_too_hurt" })
            {
                Assert.DoesNotContain(key, _content.CreateLocalizer(locale).Get(key));
            }
        }
    }
}
