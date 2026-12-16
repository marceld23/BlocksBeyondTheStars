// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4421: a village stays protected in Sandbox too (the player report "in Sandbox you should be able to mine all blocks",
/// 2026-12-16, after a child failed on a settlement's blocks). The rule does not change — only the refusal says so to a
/// player whose effective mode is creative: the world's Sandbox mode or a per-player creative override.
/// </summary>
public sealed class SandboxSettlementRefusalTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private const int Cx = NpcLifeWorld.Cx, Cz = NpcLifeWorld.Cz;

    /// <summary>A hand-made inhabited template, 9 × 6 × 9.</summary>
    private const string Roundhouse = "stone_roundhouse_home";

    [Theory]
    [InlineData("survival", "@srv.protect.settlement")]
    [InlineData("player_creative", "@srv.protect.settlement_sandbox")]
    [InlineData("world_sandbox", "@srv.protect.settlement_sandbox")]
    public void AVillageWall_StaysStanding_AndTheRefusalNamesSandbox_ForACreativePlayer(string mode, string refusal)
    {
        using var w = new NpcLifeWorld(Content, "sandbox_village_" + mode,
            configure: mode == "world_sandbox" ? c => c.Rules.GameMode = GameMode.Creative : null);
        int ox = Cx + 4, oz = Cz - 4;
        w.Server.StampSettlementForTest(Roundhouse, ox, w.PadY, oz);
        var p = w.Player.State;
        if (mode == "player_creative")
        {
            p.ModeOverride = PlayerModeOverride.Creative;
        }

        p.Inventory.SetSlot(0, new ItemStack("basic_drill", 1));
        var wall = VillageWall(w, ox, oz);
        p.Position = new Vector3f(wall.X + 0.5f, w.Feet, wall.Z + 0.5f) + new Vector3f(wall.X < ox + 4 ? -1.5f : 1.5f, 0f, 0f);
        ushort block = w.Server.World.GetBlock(wall).Value;

        w.Server.MineBlock(NpcLifeWorld.Owner, wall.X, wall.Y, wall.Z);

        Assert.Equal(block, w.Server.World.GetBlock(wall).Value);
        Assert.Equal(refusal, LastRejection(w));
    }

    [Fact]
    public void TheSandboxRefusal_ReadsInBothMandatoryLanguages_AndNamesTheMode()
    {
        string en = Content.CreateLocalizer(GameLocale.English).Get("srv.protect.settlement_sandbox");
        string de = Content.CreateLocalizer(GameLocale.German).Get("srv.protect.settlement_sandbox");
        Assert.Contains("Sandbox", en, StringComparison.Ordinal);
        Assert.Contains("Sandbox", de, StringComparison.Ordinal);
        Assert.NotEqual(en, de);
    }

    /// <summary>A standing wall cell of the roundhouse one above its floor.</summary>
    private static Vector3i VillageWall(NpcLifeWorld w, int ox, int oz)
    {
        for (int x = ox; x < ox + 9; x++)
            for (int z = oz; z < oz + 9; z++)
            {
                var c = new Vector3i(x, w.Feet, z);
                if (w.Server.IsSettlementLayoutCellForTest(c) && !w.Server.World.GetBlock(c).IsAir)
                {
                    Assert.True(w.Server.IsSettlementProtectedForTest(c));
                    return c;
                }
            }

        throw new InvalidOperationException("the roundhouse has no wall one above its floor");
    }

    private static string? LastRejection(NpcLifeWorld w)
        => w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
}
