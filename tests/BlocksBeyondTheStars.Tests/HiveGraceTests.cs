// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The harvest grace of a hive (#4270): the client sends a mine hit every 0.22–0.28 s while the button is held, and an
/// empty hive breaks by hand in one hit — so a just-harvested hive ignores players' hits for a moment, and every ignored
/// hit keeps the grace running. One continuous hold never picks the hive up; a new press after a pause does. The grace is
/// per cell: another player's hits during it are ignored too.
/// </summary>
public sealed class HiveGraceTests
{
    private const double HoldInterval = 0.25;
    private const string Visitor = "Visitor";
    private readonly GameContent _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    /// <summary>A held button: <paramref name="hits"/> hits <see cref="HoldInterval"/> apart on the server's clock.</summary>
    private static void Hold(NpcLifeWorld w, string player, Vector3i cell, int hits)
    {
        for (int i = 0; i < hits; i++)
        {
            w.Server.AdvanceUptimeForTest(HoldInterval);
            w.Server.MineBlockOnce(player, cell.X, cell.Y, cell.Z);
        }
    }

    [Fact]
    public void AHeldButton_AfterTheHarvest_LeavesTheEmptyHiveStanding_AndANewPressPicksItUp()
    {
        using var w = new NpcLifeWorld(_content, "hive_grace_hold", padHalf: 12);
        var hive = HiveTests.Hive(w, NpcLifeWorld.Cx + 1, NpcLifeWorld.Cz, HiveRules.FullKey);
        HiveTests.HitUntilChanged(w, NpcLifeWorld.Owner, hive);
        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        int sentBefore = w.Transport.Sent.Count;

        Hold(w, NpcLifeWorld.Owner, hive, 16); // four seconds of holding on

        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.Equal(0, w.Player.State.Inventory.CountOf(HiveRules.EmptyKey));
        Assert.Equal(2, w.Player.State.Inventory.CountOf("honey") + w.Player.State.Inventory.CountOf("toxic_honey"));
        // The swallowed hits answer like a hard block's hit that does not break it yet — with no effort counted — and
        // nothing else (no rejection, no ghost heal, no chunk).
        var answers = w.Transport.Sent.Skip(sentBefore).Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).ToList();
        Assert.All(answers, m => Assert.True(m is MiningProgress { Fraction: 0f }, $"a swallowed hit answered with {m.GetType().Name}"));
        Assert.Equal(16, answers.Count);

        w.Server.AdvanceUptimeForTest(1.0); // let go …
        w.Server.MineBlockOnce(NpcLifeWorld.Owner, hive.X, hive.Y, hive.Z); // … and press again

        Assert.True(w.Server.World.GetBlock(hive).IsAir, "a new press after a pause did not pick the hive up");
        Assert.Equal(1, w.Player.State.Inventory.CountOf(HiveRules.EmptyKey));
    }

    [Fact]
    public void AnotherPlayersHits_DuringTheGrace_AreIgnoredToo()
    {
        using var w = new NpcLifeWorld(_content, "hive_grace_other", padHalf: 12);
        var hive = HiveTests.Hive(w, NpcLifeWorld.Cx + 1, NpcLifeWorld.Cz + 1, HiveRules.FullKey);
        var visitor = w.Server.AddLocalPlayer(Visitor);
        visitor.State.AboardShip = false;
        visitor.State.Position = new Vector3f(NpcLifeWorld.Cx + 2.5f, w.Feet, NpcLifeWorld.Cz - 0.5f);
        HiveTests.HitUntilChanged(w, NpcLifeWorld.Owner, hive);

        Hold(w, Visitor, hive, 3);

        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.Equal(0, visitor.State.Inventory.CountOf(HiveRules.EmptyKey));
    }

    [Fact]
    public void AHiveThatWasNeverHarvested_BreaksAtOnce_AsBefore()
    {
        using var w = new NpcLifeWorld(_content, "hive_grace_none", padHalf: 12);
        var hive = HiveTests.Hive(w, NpcLifeWorld.Cx + 1, NpcLifeWorld.Cz); // placed empty

        w.Server.MineBlockOnce(NpcLifeWorld.Owner, hive.X, hive.Y, hive.Z);

        Assert.True(w.Server.World.GetBlock(hive).IsAir, "an empty hive that was never harvested did not break in one hit");
        Assert.Equal(1, w.Player.State.Inventory.CountOf(HiveRules.EmptyKey));
    }

    [Fact]
    public void AHiveFullAgainDuringTheGrace_IsHarvestedAtOnce()
    {
        // A full hive refilled during the grace is harvested again at once: the grace ends when the cell is no longer the
        // empty hive.
        using var w = new NpcLifeWorld(_content, "hive_grace_refill", padHalf: 12);
        var hive = HiveTests.Hive(w, NpcLifeWorld.Cx + 1, NpcLifeWorld.Cz, HiveRules.FullKey);
        HiveTests.HitUntilChanged(w, NpcLifeWorld.Owner, hive);
        w.Server.World.SetBlock(hive, w.Block(HiveRules.FullKey)); // full again within the grace

        HiveTests.HitUntilChanged(w, NpcLifeWorld.Owner, hive);

        Assert.Equal(w.Block(HiveRules.EmptyKey), w.Server.World.GetBlock(hive));
        Assert.Equal(4, w.Player.State.Inventory.CountOf("honey") + w.Player.State.Inventory.CountOf("toxic_honey"));
    }
}
