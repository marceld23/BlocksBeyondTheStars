// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4901: the residents switch of a base core — off sends everybody away at once and nobody moves in, whatever beds the
/// player places; on again brings the same people back to their beds and jobs. Saved with the core; only the owner may.</summary>
public sealed class BaseResidentSwitchTests
{
    private const int X = NpcLifeWorld.Cx, Z = NpcLifeWorld.Cz;
    private readonly GameContent _content = TestContent.Shared;

    private static Vector3i Core(NpcLifeWorld w) => new(X, w.Feet, Z);

    /// <summary>A base with two beds and a trading post, its three residents moved in.</summary>
    private NpcLifeWorld World(string name)
    {
        var w = new NpcLifeWorld(_content, name);
        w.FoundBase();
        w.Bed(X - 5, Z + 1);
        w.Bed(X - 3, Z + 1);
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(3, Count(w));
        return w;
    }

    private static int Count(NpcLifeWorld w) => w.Server.BaseResidentsForTest(w.BaseId).Count;

    private static string[] Names(NpcLifeWorld w)
        => w.Server.BaseResidentNamesForTest(w.BaseId).OrderBy(r => r.Slot).Select(r => r.Slot + ":" + r.Name).ToArray();

    private static BaseResidentList Switch(NpcLifeWorld w, bool on)
    {
        w.Transport.Sent.Clear();
        w.Server.SetBaseResidentsForTest(w.Player, Core(w), on);
        return w.Transport.To<BaseResidentList>(w.Player).Last();
    }

    [Fact]
    public void Off_EverybodyGoesAtOnce_AndTheSamePeopleComeBack()
    {
        using var w = World("switch_back");
        var names = Names(w);
        var beds = w.Server.BaseResidentsForTest(w.BaseId).OrderBy(r => r.Slot).Select(r => r.Bed).ToArray();

        var list = Switch(w, on: false);
        Assert.True(list.CanSwitch);
        Assert.True(list.SwitchedOff);
        Assert.Empty(list.People);
        Assert.Equal(0, Count(w));
        Assert.Equal(3, w.Server.BasePlanForTest(Core(w)).Count); // the plan waits
        Assert.Contains("@srv.base.residents_off", w.MessagesToPlayer());

        list = Switch(w, on: true);
        Assert.False(list.SwitchedOff);
        Assert.Equal(3, list.People.Length);
        Assert.Equal(names, Names(w));
        Assert.Equal(beds, w.Server.BaseResidentsForTest(w.BaseId).OrderBy(r => r.Slot).Select(r => r.Bed).ToArray());
    }

    [Fact]
    public void WhileOff_NobodyMovesIn_AndTheBedSaysWhy()
    {
        using var w = World("switch_bed");
        Switch(w, on: false);
        w.Transport.Sent.Clear();
        w.Player.State.Inventory.Add("bed", 1, 16);
        w.Server.PlaceBlock(NpcLifeWorld.Owner, X - 1, w.Feet, Z + 2, "bed");
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(0, Count(w));
        Assert.Contains(_content.CreateLocalizer(GameLocale.English).Get("srv.base.bed_residents_off"), w.MessagesToPlayer());
        Assert.Equal(3, w.Server.BasePlanForTest(Core(w)).Count);

        Switch(w, on: true);
        Assert.Equal(4, Count(w)); // the new bed counts from now on
    }

    [Fact]
    public void TheSwitch_SurvivesARestart()
    {
        using var w = World("switch_saved");
        var names = Names(w);
        Switch(w, on: false);
        w.Restart();
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(0, Count(w));
        Assert.Equal(names, (Switch(w, on: true), Names(w)).Item2);
    }

    [Fact]
    public void NobodyHelps_AndNobodyStandsAtTheTradingPost()
    {
        using var w = new NpcLifeWorld(_content, "switch_posts");
        w.FoundBase();
        w.Set(X + 2, w.Feet, Z + 2, "station_vendor");
        w.Server.ScanBaseLifeForTest();
        w.Player.State.Position = new Vector3f(X + 2.5f, w.Feet, Z + 1.5f);
        Assert.True(w.Server.NearBaseVendor(w.Player.State));
        Assert.True(w.Server.BaseYieldStatusForTest(w.Player, Core(w)).Helpers > 0);

        Switch(w, on: false);
        Assert.False(w.Server.NearBaseVendor(w.Player.State));
        Assert.Equal(0, w.Server.BaseYieldStatusForTest(w.Player, Core(w)).Helpers);

        Switch(w, on: true);
        Assert.True(w.Server.NearBaseVendor(w.Player.State));
    }

    [Fact]
    public void OnlyTheOwner_MaySwitch()
    {
        using var w = World("switch_owner");
        var guest = w.Server.AddLocalPlayer("Guest");
        guest.State.Position = w.Player.State.Position;
        w.Server.SetBaseResidentsForTest(guest, Core(w), on: false);
        Assert.Equal(3, Count(w));
    }
}
