// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Beehives and honey (#4270, GameServerHives): an empty hive near flowers fills by day — not at night, in rain, in frost
/// or without flowers; breaking a full hive gives its honey (poisonous where the world's honey insect is) and leaves the
/// empty hive standing, which fills again; the gathering list survives a restart; a wild hive works like a built one; a
/// hive placed far from flowers makes VEGA say so. The arena is <see cref="NpcLifeWorld"/>'s pad on rocky (an atmosphere).
/// </summary>
public sealed class HiveTests
{
    private const string Visitor = "Visitor";
    private readonly GameContent _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    /// <summary>A hive on the pad, set by <paramref name="owner"/> (empty: a server write — the world's own).</summary>
    internal static Vector3i Hive(NpcLifeWorld w, int x, int z, string key = HiveRules.EmptyKey, string owner = NpcLifeWorld.Owner)
    {
        var cell = new Vector3i(x, w.Feet, z);
        w.Server.World.SetBlock(cell, w.Block(key), 0, 0, 0, owner);
        return cell;
    }

    /// <summary>A flower on a soil cell of the pad, planted by the owner.</summary>
    internal static Vector3i Flower(NpcLifeWorld w, int x, int z, string key = "flora_flower")
    {
        w.Server.World.SetBlock(new Vector3i(x, w.PadY, z), w.Block("dirt"), 0, 0, 0, NpcLifeWorld.Owner);
        var cell = new Vector3i(x, w.Feet, z);
        w.Server.World.SetBlock(cell, w.Block(key), 0, 0, 0, NpcLifeWorld.Owner);
        return cell;
    }

    /// <summary>Midday at the hive, a clear sky and a mild 15 °C.</summary>
    internal static void FairDay(SvGameServer server, Vector3i hive)
    {
        server.SetLocalDayFractionForTest(0.45, hive.X);
        server.SetWeatherForTest("clear");
        server.SetHiveTemperatureForTest(15f);
    }

    /// <summary>Hits the cell as <paramref name="player"/> until the block in it changes (a hive's harvest leaves a block,
    /// so <c>MineBlock</c>, which hits until air, would break the empty hive too).</summary>
    internal static void HitUntilChanged(NpcLifeWorld w, string player, Vector3i cell)
    {
        var before = w.Server.World.GetBlock(cell);
        for (int i = 0; i < 32 && w.Server.World.GetBlock(cell) == before; i++)
        {
            w.Server.MineBlockOnce(player, cell.X, cell.Y, cell.Z);
        }
    }

    private static int VegaHints(NpcLifeWorld w)
        => w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).OfType<ShipAiLine>()
            .Count(l => l.LineKey == SvGameServer.HiveNoFlowersLine);

    [Fact]
    public void TheBlossomRule_CountsFlowersAndTheMarigold_NotOtherPlants()
    {
        Assert.True(HiveRules.IsBlossomKey("flora_flower"));
        Assert.True(HiveRules.IsBlossomKey("flora_lupine"));
        Assert.True(HiveRules.IsBlossomKey(FloraCatalog.EchoFlowerKey));
        Assert.True(HiveRules.IsBlossomKey(FloraCatalog.BellBloomOpenKey));
        Assert.True(HiveRules.IsBlossomKey(FloraCatalog.MarigoldKey)); // a flower without the Floral theme tag
        Assert.False(HiveRules.IsBlossomKey("flora_fern"));
        Assert.False(HiveRules.IsBlossomKey("flora_cropgrain"));
        Assert.False(HiveRules.IsBlossomKey(FloraCatalog.PumpkinKey));
        Assert.False(HiveRules.IsBlossomKey(null));
        Assert.Equal(0, HiveRules.Advance(5, 300));
        Assert.Equal(295, HiveRules.Advance(300, 5));
    }

    [Fact]
    public void AnEmptyHiveNearFlowers_FillsByDay()
    {
        using var w = new NpcLifeWorld(_content, "hive_day", padHalf: 12);
        var hive = Hive(w, NpcLifeWorld.Cx + 2, NpcLifeWorld.Cz);
        Flower(w, NpcLifeWorld.Cx + 5, NpcLifeWorld.Cz + 3);
        FairDay(w.Server, hive);

        Assert.Equal(SvGameServer.HiveFillSeconds, w.Server.HiveRemainingForTest(hive));
        Assert.True(w.Server.HiveCanGatherForTest(hive));

        w.Server.StepHivesForTest(SvGameServer.HiveFillSeconds / 2);
        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.Equal(SvGameServer.HiveFillSeconds / 2, w.Server.HiveRemainingForTest(hive));

        w.Server.StepHivesForTest(SvGameServer.HiveFillSeconds / 2);
        Assert.Equal(w.Block(HiveRules.FullKey), w.Server.World.GetBlock(hive));
        Assert.Null(w.Server.HiveRemainingForTest(hive)); // a full hive leaves the gathering list
        Assert.Equal(NpcLifeWorld.Owner, w.Server.CellEditorForTest(hive)); // the refill keeps the hive's owner
    }

    [Theory]
    [InlineData("night")]
    [InlineData("storm")]
    [InlineData("frost")]
    [InlineData("no flowers")]
    public void AnEmptyHive_StaysEmpty_AtNightInRainInFrostAndWithoutFlowers(string spoiler)
    {
        using var w = new NpcLifeWorld(_content, "hive_spoiled", padHalf: 12);
        var hive = Hive(w, NpcLifeWorld.Cx + 2, NpcLifeWorld.Cz);
        if (spoiler != "no flowers")
        {
            Flower(w, NpcLifeWorld.Cx + 5, NpcLifeWorld.Cz + 3);
        }
        else
        {
            Flower(w, NpcLifeWorld.Cx + 9, NpcLifeWorld.Cz); // seven cells away: out of reach
            w.Server.World.SetBlock(new Vector3i(hive.X + 2, hive.Y, hive.Z), w.Block("flora_fern")); // a plant, but no flower
        }

        FairDay(w.Server, hive);
        switch (spoiler)
        {
            case "night":
                w.Server.SetLocalDayFractionForTest(0.95, hive.X);
                break;
            case "storm":
                w.Server.SetWeatherForTest("storm");
                break;
            case "frost":
                w.Server.SetHiveTemperatureForTest(-4f);
                break;
        }

        Assert.False(w.Server.HiveCanGatherForTest(hive));
        w.Server.StepHivesForTest(SvGameServer.HiveFillSeconds * 2);

        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.Equal(SvGameServer.HiveFillSeconds, w.Server.HiveRemainingForTest(hive));
    }

    [Fact]
    public void BreakingAFullHive_GivesItsHoney_LeavesTheEmptyHive_WhichFillsAgain()
    {
        using var w = new NpcLifeWorld(_content, "hive_harvest", padHalf: 12);
        var hive = Hive(w, NpcLifeWorld.Cx + 1, NpcLifeWorld.Cz, HiveRules.FullKey);
        Flower(w, NpcLifeWorld.Cx + 3, NpcLifeWorld.Cz + 2);
        w.Server.ForceHoneyToxicForTest(false);

        HitUntilChanged(w, NpcLifeWorld.Owner, hive);

        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.Equal(2, w.Player.State.Inventory.CountOf("honey"));
        Assert.Equal(0, w.Player.State.Inventory.CountOf(HiveRules.EmptyKey)); // the hive itself stays standing
        Assert.Equal(SvGameServer.HiveFillSeconds, w.Server.HiveRemainingForTest(hive));

        FairDay(w.Server, hive);
        w.Server.StepHivesForTest(SvGameServer.HiveFillSeconds);
        Assert.Equal(w.Block(HiveRules.FullKey), w.Server.World.GetBlock(hive));

        HitUntilChanged(w, NpcLifeWorld.Owner, hive); // the second harvest, from the refilled hive
        Assert.Equal(4, w.Player.State.Inventory.CountOf("honey"));
    }

    [Fact]
    public void OnAWorldWithAPoisonousHoneyInsect_TheSameHive_GivesToxicHoney()
    {
        using var w = new NpcLifeWorld(_content, "hive_toxic", padHalf: 12);
        var hive = Hive(w, NpcLifeWorld.Cx + 1, NpcLifeWorld.Cz, HiveRules.FullKey);
        w.Server.ForceHoneyToxicForTest(true);

        HitUntilChanged(w, NpcLifeWorld.Owner, hive);

        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.Equal(2, w.Player.State.Inventory.CountOf("toxic_honey"));
        Assert.Equal(0, w.Player.State.Inventory.CountOf("honey"));
    }

    [Fact]
    public void AVisitorWhoHarvests_DoesNotBecomeTheHivesOwner()
    {
        using var w = new NpcLifeWorld(_content, "hive_visitor", padHalf: 12);
        var hive = Hive(w, NpcLifeWorld.Cx + 1, NpcLifeWorld.Cz + 1, HiveRules.FullKey);
        var visitor = w.Server.AddLocalPlayer(Visitor);
        visitor.State.AboardShip = false;
        visitor.State.Position = new Vector3f(NpcLifeWorld.Cx + 2.5f, w.Feet, NpcLifeWorld.Cz - 0.5f);

        HitUntilChanged(w, Visitor, hive);

        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.True(visitor.State.Inventory.CountOf("honey") + visitor.State.Inventory.CountOf("toxic_honey") == 2, "the visitor got no honey");
        Assert.Equal(NpcLifeWorld.Owner, w.Server.CellEditorForTest(hive));
    }

    [Fact]
    public void AWildHive_HarvestsAndFillsLikeABuiltOne_AndStaysNobodys()
    {
        using var w = new NpcLifeWorld(_content, "hive_wild", padHalf: 12);
        var hive = Hive(w, NpcLifeWorld.Cx + 1, NpcLifeWorld.Cz, HiveRules.FullKey, owner: ""); // as world generation sets it
        Flower(w, NpcLifeWorld.Cx + 2, NpcLifeWorld.Cz + 4);
        Assert.Null(w.Server.HiveRemainingForTest(hive)); // a full hive is not gathering

        HitUntilChanged(w, NpcLifeWorld.Owner, hive);
        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.Equal(2, w.Player.State.Inventory.CountOf("honey") + w.Player.State.Inventory.CountOf("toxic_honey"));
        Assert.True(string.IsNullOrEmpty(w.Server.CellEditorForTest(hive)), "harvesting made a wild hive somebody's");

        FairDay(w.Server, hive);
        w.Server.StepHivesForTest(SvGameServer.HiveFillSeconds);
        Assert.Equal(w.Block(HiveRules.FullKey), w.Server.World.GetBlock(hive));
        Assert.True(string.IsNullOrEmpty(w.Server.CellEditorForTest(hive)));
    }

    [Fact]
    public void AnEmptyHiveStandingAtARestart_GoesOnFilling()
    {
        using var w = new NpcLifeWorld(_content, "hive_restart", padHalf: 12);
        var hive = Hive(w, NpcLifeWorld.Cx + 2, NpcLifeWorld.Cz);
        Flower(w, NpcLifeWorld.Cx + 4, NpcLifeWorld.Cz - 2);
        FairDay(w.Server, hive);
        w.Server.StepHivesForTest(120);
        Assert.Equal(SvGameServer.HiveFillSeconds - 120, w.Server.HiveRemainingForTest(hive));

        w.Restart();
        w.Server.World.GetBlock(hive); // the hive's chunk is loaded again

        Assert.Equal(SvGameServer.HiveFillSeconds - 120, w.Server.HiveRemainingForTest(hive));
        FairDay(w.Server, hive);
        w.Server.StepHivesForTest(SvGameServer.HiveFillSeconds - 120);
        Assert.Equal(w.Block(HiveRules.FullKey), w.Server.World.GetBlock(hive));
    }

    [Fact]
    public void AHiveFarFromFlowers_IsPlacedAnyway_AndVegaSaysWhatIsMissing_Once()
    {
        using var w = new NpcLifeWorld(_content, "hive_hint", padHalf: 12);
        w.Player.State.Inventory.Add(HiveRules.EmptyKey, 3, 16);
        int cx = NpcLifeWorld.Cx, cz = NpcLifeWorld.Cz;
        var flower = Flower(w, cx + 3, cz + 1);

        w.Server.PlaceBlock(NpcLifeWorld.Owner, cx + 1, w.Feet, cz, HiveRules.EmptyKey); // flowers near it: nothing to say
        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(new Vector3i(cx + 1, w.Feet, cz)));
        Assert.Equal(0, VegaHints(w));

        w.Server.RemoveBlockForTest(flower.X, flower.Y, flower.Z);
        w.Server.PlaceBlock(NpcLifeWorld.Owner, cx + 1, w.Feet, cz + 2, HiveRules.EmptyKey); // bare stone all around
        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(new Vector3i(cx + 1, w.Feet, cz + 2)));
        Assert.Equal(1, VegaHints(w));

        w.Server.PlaceBlock(NpcLifeWorld.Owner, cx + 2, w.Feet, cz + 2, HiveRules.EmptyKey); // the next one right away: no second line
        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(new Vector3i(cx + 2, w.Feet, cz + 2)));
        Assert.Equal(1, VegaHints(w));
    }
}
