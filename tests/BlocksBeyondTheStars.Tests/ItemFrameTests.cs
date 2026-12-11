// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4338: item frames — the poster board's fourth kind, showing one real item. The arena of <see cref="SignTests"/>. What is
/// pinned here: putting one up takes the frame and exactly one piece of the item; another item swaps (the old one comes
/// back); taking the item out or the frame down returns it — a full inventory drops it at the feet, nothing is ever lost;
/// only the owner or an admin changes a frame; frames share their cap with the channel screens; a frame survives a
/// restart with its item, and losing its block — whoever mined it — sends both back to the owner, at the next login when
/// they are away. The poster wipe never touches a frame.
/// </summary>
public sealed class ItemFrameTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private const int Cx = NpcLifeWorld.Cx, Cz = NpcLifeWorld.Cz;
    private const int WallX = Cx + 3;
    private const int West = 3; // the wall face toward −X
    private const string Iron = "iron_ingot", Gold = "gold_ingot", Dirt = "dirt";

    private static NpcLifeWorld Arena(string name)
    {
        var w = new NpcLifeWorld(Content, name);
        for (int z = Cz - 8; z <= Cz + 8; z++)
        {
            for (int y = 0; y < 3; y++)
            {
                w.Set(WallX, w.Feet + y, z, "stone");
            }
        }

        Stand(w.Player, w, Cz);
        w.Player.State.Inventory.Add(SvGameServer.ItemFrameItem, 2, 16);
        w.Player.State.Inventory.Add(Iron, 5, 64);
        for (int i = 0; i < 3; i++)
        {
            w.Server.Tick(0.05);
        }

        return w;
    }

    private static void Stand(PlayerSession who, NpcLifeWorld w, int z) => who.State.Position = new Vector3f(WallX - 1.5f, w.Feet, z + 0.5f);

    private static PlacePosterIntent OnWall(int y, int z, string item) => new()
    {
        X = WallX,
        Y = y,
        Z = z,
        Face = West,
        W = 1,
        H = 1,
        Kind = PosterKinds.ItemFrame,
        Text = item,
        Style = ItemFrameStyles.Wall,
    };

    private static PlacePosterIntent OnPedestal(int x, int y, int z, string item) => new()
    {
        X = x,
        Y = y,
        Z = z,
        Face = SignFormat.TopFace,
        W = 1,
        H = 1,
        Kind = PosterKinds.ItemFrame,
        Text = item,
        Dir = West,
        Style = ItemFrameStyles.Pedestal,
    };

    private static string? Put(NpcLifeWorld w, PlayerSession who, PlacePosterIntent intent)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        w.Server.PlacePosterForTest(who, intent);
        return LastRefusal(w, who, before);
    }

    private static string? Show(NpcLifeWorld w, PlayerSession who, int id, string item)
    {
        int before = w.Transport.Sent.Count;
        who.Throttles.NextPosterAt = 0;
        w.Server.EditSignForTest(who, new EditSignIntent { Id = id, Text = item });
        return LastRefusal(w, who, before);
    }

    private static string? TakeDown(NpcLifeWorld w, PlayerSession who, int id)
    {
        int before = w.Transport.Sent.Count;
        w.Server.RemovePosterForTest(who, new RemovePosterIntent { Id = id });
        return LastRefusal(w, who, before);
    }

    private static string? LastRefusal(NpcLifeWorld w, PlayerSession who, int before)
        => w.Transport.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;

    private static StoredPoster[] Frames(NpcLifeWorld w) => w.Server.WorldPostersForTest().Where(p => p.Kind == PosterKinds.ItemFrame).ToArray();

    private static int Count(PlayerSession who, string item) => who.State.Inventory.CountOf(item);

    private static int Dropped(NpcLifeWorld w, string item) => w.Server.DropPackets.Sum(d => d.Items.Where(s => s.Item == item).Sum(s => s.Count));

    // ---------------------------------------------------------------- putting one up

    [Fact]
    public void PuttingUpAFrame_TakesTheFrame_AndExactlyOnePieceOfTheItem()
    {
        using var w = Arena("frame_put");
        Assert.Null(Put(w, w.Player, OnWall(w.Feet + 1, Cz, Iron)));
        Assert.Null(Put(w, w.Player, OnPedestal(WallX - 2, w.Feet - 1, Cz - 2, string.Empty))); // an empty one is fine

        Assert.Equal(new[] { Iron, string.Empty }, Frames(w).OrderBy(f => f.Id).Select(f => f.Text));
        Assert.Equal(new[] { ItemFrameStyles.Wall, ItemFrameStyles.Pedestal }, Frames(w).OrderBy(f => f.Id).Select(f => f.Style));
        Assert.Equal((0, 4), (Count(w.Player, SvGameServer.ItemFrameItem), Count(w.Player, Iron)));
    }

    [Fact]
    public void AnItemThePlayerDoesNotHave_IsRefused_AndNothingIsTaken()
    {
        using var w = Arena("frame_missing");
        Assert.Equal("@srv.item_frame.missing_item", Put(w, w.Player, OnWall(w.Feet, Cz, Gold)));
        Assert.Equal("@srv.item_frame.missing_item", Put(w, w.Player, OnWall(w.Feet, Cz, "no_such_item")));
        Assert.Empty(Frames(w));
        Assert.Equal(2, Count(w.Player, SvGameServer.ItemFrameItem));

        // A filled storage bag keeps its contents elsewhere: it never goes into a frame.
        string bag = CarriedContents.WithRecord(CarriedContents.Bag, "0123456789abcdef");
        w.Player.State.Inventory.Add(bag, 1, 1);
        Assert.Equal("@srv.item_frame.not_showable", Put(w, w.Player, OnWall(w.Feet, Cz, bag)));
        Assert.Equal(1, Count(w.Player, bag));

        w.Player.State.Inventory.Remove(SvGameServer.ItemFrameItem, 2);
        Assert.Equal("@srv.item_frame.no_item", Put(w, w.Player, OnWall(w.Feet, Cz, Iron)));
        Assert.Equal(5, Count(w.Player, Iron));
    }

    // ---------------------------------------------------------------- the item

    [Fact]
    public void AnotherItem_SwapsIt_AndTakingItOut_GivesItBack()
    {
        using var w = Arena("frame_swap");
        w.Player.State.Inventory.Add(Dirt, 3, 64);
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, Iron)));
        int id = Frames(w).Single().Id;

        Assert.Null(Show(w, w.Player, id, Dirt));
        Assert.Equal(Dirt, Frames(w).Single().Text);
        Assert.Equal((5, 2), (Count(w.Player, Iron), Count(w.Player, Dirt)));

        Assert.Null(Show(w, w.Player, id, string.Empty));
        Assert.Equal(string.Empty, Frames(w).Single().Text);
        Assert.Equal((5, 3), (Count(w.Player, Iron), Count(w.Player, Dirt)));

        Assert.Equal("@srv.item_frame.missing_item", Show(w, w.Player, id, Gold));
        Assert.Equal(string.Empty, Frames(w).Single().Text);
    }

    [Fact]
    public void TakingTheFrameDown_ReturnsFrameAndItem_AFullInventoryDropsThemAtTheFeet()
    {
        using var w = Arena("frame_down");
        var p = w.Player;
        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, Iron)));
        Assert.Null(TakeDown(w, p, Frames(w).Single().Id));
        Assert.Empty(Frames(w));
        Assert.Equal((2, 5), (Count(p, SvGameServer.ItemFrameItem), Count(p, Iron)));

        // Hang it with the last frame and the last iron, then fill the inventory to the brim.
        p.State.Inventory.Remove(SvGameServer.ItemFrameItem, 1);
        p.State.Inventory.Remove(Iron, 4);
        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, Iron)));
        Assert.Equal((0, 0), (Count(p, SvGameServer.ItemFrameItem), Count(p, Iron)));
        while (p.State.Inventory.Add(Dirt, 64, 64) == 0)
        {
        }

        Assert.Null(TakeDown(w, p, Frames(w).Single().Id));
        Assert.Empty(Frames(w));
        Assert.Equal((1, 1), (Dropped(w, SvGameServer.ItemFrameItem), Dropped(w, Iron)));
    }

    [Fact]
    public void AStranger_CannotChangeOrTakeDownAFrame_AnAdminCan()
    {
        using var w = Arena("frame_stranger");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        visitor.State.Role = PlayerRole.Player;
        visitor.State.Inventory.Add(Dirt, 1, 64);
        Stand(visitor, w, Cz + 1);
        var admin = w.Server.AddLocalPlayer("Admin");
        admin.State.Role = PlayerRole.WorldAdmin;
        Stand(admin, w, Cz - 1);
        w.Server.Tick(0.05);
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, Iron)));
        int id = Frames(w).Single().Id;

        Assert.Equal("@srv.furnish.not_yours", Show(w, visitor, id, Dirt));
        Assert.Equal("@srv.furnish.not_yours", TakeDown(w, visitor, id));
        Assert.Equal(Iron, Frames(w).Single().Text);
        Assert.Equal((0, 1), (Count(visitor, Iron), Count(visitor, Dirt)));

        // An admin may — but the frame and what it held are the owner's: both go back to the owner, none to the admin.
        Assert.Null(TakeDown(w, admin, id));
        Assert.Empty(Frames(w));
        Assert.Equal((0, 0), (Count(admin, SvGameServer.ItemFrameItem), Count(admin, Iron)));
        Assert.Equal((2, 5), (Count(w.Player, SvGameServer.ItemFrameItem), Count(w.Player, Iron)));
    }

    [Fact]
    public void AnAdminChangingAForeignFrame_SendsTheOldItemToItsOwner()
    {
        using var w = Arena("frame_admin_swap");
        var admin = w.Server.AddLocalPlayer("Admin");
        admin.State.Role = PlayerRole.WorldAdmin;
        admin.State.Inventory.Add(Dirt, 1, 64);
        Stand(admin, w, Cz - 1);
        w.Server.Tick(0.05);
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, Iron)));
        int id = Frames(w).Single().Id;

        Assert.Null(Show(w, admin, id, Dirt));

        Assert.Equal(Dirt, Frames(w).Single().Text);
        Assert.Equal((0, 0), (Count(admin, Iron), Count(admin, Dirt))); // the admin's own piece went in, nothing came out to them
        Assert.Equal(5, Count(w.Player, Iron)); // the owner has the iron back
    }

    // ---------------------------------------------------------------- support, caps, save

    [Fact]
    public void LosingItsBlock_GivesTheFrameAndTheItemBackToTheOwner()
    {
        using var w = Arena("frame_support");
        int x = WallX - 2;
        Assert.Null(Put(w, w.Player, OnPedestal(x, w.Feet - 1, Cz - 2, Iron)));
        w.Server.MineBlock(w.Player.State.PlayerId, x, w.Feet - 1, Cz - 2);
        Assert.Empty(Frames(w));
        Assert.Equal((2, 5), (Count(w.Player, SvGameServer.ItemFrameItem), Count(w.Player, Iron)));
        Assert.Equal((0, 0), (Dropped(w, SvGameServer.ItemFrameItem), Dropped(w, Iron)));
    }

    [Fact]
    public void AnotherPlayerMiningTheBlock_GetsNothing_TheOwnerGetsFrameAndItem()
    {
        using var w = Arena("frame_support_stranger");
        var visitor = w.Server.AddLocalPlayer("Visitor");
        visitor.State.Role = PlayerRole.Player;
        int x = WallX - 2;
        visitor.State.Position = new Vector3f(x - 1.5f, w.Feet, Cz - 1.5f);
        w.Server.Tick(0.05);
        Assert.Null(Put(w, w.Player, OnPedestal(x, w.Feet - 1, Cz - 2, Iron)));

        w.Server.MineBlock(visitor.State.PlayerId, x, w.Feet - 1, Cz - 2);

        Assert.Empty(Frames(w));
        Assert.Equal((2, 5), (Count(w.Player, SvGameServer.ItemFrameItem), Count(w.Player, Iron)));
        Assert.Equal((0, 0), (Count(visitor, SvGameServer.ItemFrameItem), Count(visitor, Iron)));
        Assert.Equal((0, 0), (Dropped(w, SvGameServer.ItemFrameItem), Dropped(w, Iron))); // nothing lies there to pick up
    }

    [Fact]
    public void AnOwnerWhoIsAway_LosesNothing_AndFindsFrameAndItemAtTheNextLogin()
    {
        using var w = Arena("frame_support_offline");
        var visitor = w.Server.AddLocalPlayer("Visitor"); // keeps the world loaded while the owner is away
        visitor.State.Role = PlayerRole.Player;
        int x = WallX - 2;
        visitor.State.Position = new Vector3f(x - 1.5f, w.Feet, Cz - 1.5f);
        w.Server.Tick(0.05);
        Assert.Null(Put(w, w.Player, OnPedestal(x, w.Feet - 1, Cz - 2, Iron)));
        string owner = w.Player.State.PlayerId;
        w.Server.DisconnectLocalPlayerForTest(owner);

        w.Server.MineBlock(visitor.State.PlayerId, x, w.Feet - 1, Cz - 2);

        Assert.Empty(Frames(w));
        Assert.Equal((1, 1), (w.Server.WaitingFurnishingItemsForTest(owner, SvGameServer.ItemFrameItem), w.Server.WaitingFurnishingItemsForTest(owner, Iron)));
        Assert.Equal((0, 0), (Dropped(w, SvGameServer.ItemFrameItem), Dropped(w, Iron)));

        var back = w.Server.AddLocalPlayer(NpcLifeWorld.Owner);
        Assert.Equal(owner, back.State.PlayerId);
        Assert.Equal((2, 5), (Count(back, SvGameServer.ItemFrameItem), Count(back, Iron)));
        Assert.Equal(0, w.Server.WaitingFurnishingItemsForTest(owner, Iron));
    }

    [Fact]
    public void ThePosterWipe_LeavesItemFramesAndChannelScreensAlone()
    {
        using var w = Arena("frame_wipe");
        var p = w.Player;
        p.State.Role = PlayerRole.WorldAdmin;
        p.State.Inventory.Add(SvGameServer.FlatScreenItem, 1, 16);
        Assert.Null(Put(w, p, OnWall(w.Feet, Cz, Iron)));
        Assert.Null(Put(w, p, ScreenTests.OnWall(w.Feet + 1, Cz, ScreenStyles.Flat, ScreenChannels.Clock)));

        w.Server.HandlePayloadForTest(p.ConnectionId, NetCodec.Encode(new AdminCommandIntent { Command = "posterwipe", StringArg = "all" }));

        Assert.Equal(Iron, Assert.Single(Frames(w)).Text);
        Assert.Contains(w.Server.WorldPostersForTest(), s => s.Kind == PosterKinds.Screen && s.Text == ScreenChannels.Clock);
    }

    [Fact]
    public void FramesAndChannelScreens_ShareTheirCap_PhotoScreensDoNot()
    {
        using var w = Arena("frame_cap");
        var p = w.Player;
        p.State.InstantBuild = true; // no items needed: the cap is what this is about
        int placed = 0;
        for (int x = Cx - 22; x < Cx - 2 && placed < SvGameServer.MaxFurnishingsPerWorld - 1; x++)
        {
            for (int z = Cz - 20; z < Cz - 8 && placed < SvGameServer.MaxFurnishingsPerWorld - 1; z++)
            {
                p.State.Position = new Vector3f(x + 0.5f, w.Feet, z + 0.5f);
                Assert.Null(Put(w, p, OnPedestal(x, w.Feet - 1, z, string.Empty)));
                placed++;
            }
        }

        Stand(p, w, Cz);
        Assert.Null(Put(w, p, ScreenTests.OnWall(w.Feet, Cz, ScreenStyles.Flat, ScreenChannels.Clock)));
        Assert.Equal("@srv.furnish.cap", Put(w, p, OnWall(w.Feet + 1, Cz, string.Empty)));
        Assert.Equal("@srv.furnish.cap", Put(w, p, ScreenTests.OnWall(w.Feet + 1, Cz, ScreenStyles.Holo, ScreenChannels.Weather)));
        Assert.Null(Put(w, p, ScreenTests.OnWall(w.Feet + 1, Cz, ScreenStyles.Holo, string.Empty))); // a photo counts with the posters
        Assert.Equal(SvGameServer.MaxFurnishingsPerWorld - 1, Frames(w).Length);
    }

    [Fact]
    public void AFrame_SurvivesARestart_WithItsItem()
    {
        using var w = Arena("frame_restart");
        Assert.Null(Put(w, w.Player, OnWall(w.Feet, Cz, Iron)));
        Assert.Null(Put(w, w.Player, OnPedestal(WallX - 2, w.Feet - 1, Cz, string.Empty)));

        w.Restart();

        Assert.Equal(new[] { (Iron, ItemFrameStyles.Wall), (string.Empty, ItemFrameStyles.Pedestal) },
            Frames(w).OrderBy(f => f.Id).Select(f => (f.Text, f.Style)));
        var list = w.Server.WorldPosterPagesForTest().SelectMany(page => page.Posters).OrderBy(s => s.Id).ToArray();
        Assert.Equal(new[] { Iron, string.Empty }, list.Select(s => s.Text));
    }

    [Theory]
    [InlineData(ItemFrameStyles.Wall, West, 0, true)]
    [InlineData(ItemFrameStyles.Pedestal, SignFormat.TopFace, West, true)]
    [InlineData(ItemFrameStyles.Wall, SignFormat.TopFace, West, false)] // a wall frame does not stand
    [InlineData(ItemFrameStyles.Pedestal, West, 0, false)] // and a pedestal does not hang
    [InlineData(3, West, 0, false)]
    public void TheShape_IsAWallFrameOrAPedestal(int style, int face, int dir, bool ok)
        => Assert.Equal(ok, BoardFurnishing.IsItemFrameShape(style, face, 1, 1, dir));

    [Theory]
    [InlineData("", true)]
    [InlineData("iron_ingot", true)]
    [InlineData("stone#t3f6fb0", true)]
    [InlineData("two words", false)]
    [InlineData("tab\there", false)]
    public void AStoredItemKey_IsOneWordWithoutControlCharacters(string key, bool ok)
        => Assert.Equal(ok, BoardFurnishing.IsStorableItemKey(key));

    [Fact]
    public void TheItemFrameTexts_AreInBothLanguages()
    {
        string[] keys =
        {
            "item.item_frame.name", "item.item_frame.desc", "srv.item_frame.no_item", "srv.item_frame.missing_item",
            "srv.item_frame.not_showable", "ui.item_frame.title_new", "ui.item_frame.title", "ui.item_frame.hint",
            "ui.item_frame.shows", "ui.item_frame.shows_nothing", "ui.item_frame.put_in", "ui.item_frame.take_out",
            "ui.item_frame.interact", "ui.item_frame.no_room", "ui.item_frame.no_ceiling",
        };
        foreach (string language in new[] { "en", "de" })
        {
            var table = TestLocales.Load(language);
            foreach (string key in keys)
            {
                Assert.True(table.TryGetValue(key, out var text) && text.Length > 0, $"{language}: {key}");
            }
        }
    }
}
