// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4587: the rows of the light switch's list — where a lamp hangs, what its button says, and that a row keeps its
/// place while lamps are picked — and the wiring of the panel, the second key and the Actions list.</summary>
public sealed class LightSwitchRowsTests
{
    private static LightSwitchLamps List(int picked, params NetSwitchLamp[] lamps)
        => new() { X = 10, Y = 20, Z = 30, Picked = picked, Lamps = lamps };

    /// <summary>A lamp <paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/> cells from the switch.</summary>
    private static NetSwitchLamp Lamp(int dx, int dy, int dz, bool picked = false, bool on = true, bool net = false)
        => new() { X = 10 + dx, Y = 20 + dy, Z = 30 + dz, Block = "table_lamp", Picked = picked, On = on, Networked = net };

    private static LightSwitchRow One(NetSwitchLamp lamp, float yaw = 0f, int circumference = 0)
        => Assert.Single(LightSwitchRows.Build(List(0, lamp), yaw, circumference));

    [Theory]
    [InlineData(0, 5, 0f, "ahead")]    // looking along +Z
    [InlineData(0, -5, 0f, "behind")]
    [InlineData(5, 0, 0f, "right")]
    [InlineData(-5, 0, 0f, "left")]
    [InlineData(5, 0, 90f, "ahead")]   // looking along +X
    [InlineData(0, 5, 90f, "left")]
    [InlineData(0, 5, 180f, "behind")]
    [InlineData(-5, 0, -90f, "ahead")]
    public void TheSide_IsTheWayThePlayerLooks(int dx, int dz, float yaw, string side)
        => Assert.Equal("ui.light_switch." + side, One(Lamp(dx, 0, dz), yaw).SideKey);

    [Theory]
    [InlineData(0, 3, 0, "", "above")]       // straight above: no side
    [InlineData(0, -1, 0, "", "below")]
    [InlineData(1, 6, 0, "", "above")]       // almost straight above
    [InlineData(4, 2, 0, "right", "above")]
    [InlineData(4, 1, 0, "right", "")]       // about level
    [InlineData(4, -3, 0, "right", "below")]
    public void TheHeight_IsNamedOnlyWhenItHelps(int dx, int dy, int dz, string side, string height)
    {
        var row = One(Lamp(dx, dy, dz));
        Assert.Equal(side.Length == 0 ? "" : "ui.light_switch." + side, row.SideKey);
        Assert.Equal(height.Length == 0 ? "" : "ui.light_switch." + height, row.HeightKey);
    }

    [Fact]
    public void TheDistance_IsMeasuredTheShortWayRoundTheWorld()
    {
        const int size = 512;
        var list = new LightSwitchLamps { X = 1, Y = 20, Z = 0, Lamps = new[] { new NetSwitchLamp { X = size - 2, Y = 20, Z = 0, Block = "table_lamp" } } };
        var row = Assert.Single(LightSwitchRows.Build(list, 0f, size));
        Assert.Equal(3, row.Distance);
        Assert.Equal("ui.light_switch.left", row.SideKey);
        Assert.Equal(3, Math.Abs(WorldConstants.WrapDeltaX(size - 3, size)));
    }

    [Fact]
    public void TheButton_ConnectsWhileThereIsRoom_AndAlwaysDisconnects()
    {
        var rows = LightSwitchRows.Build(List(LightSwitchRules.MaxLamps, Lamp(1, 0, 0, picked: true), Lamp(2, 0, 0)), 0f, 0);
        Assert.Equal(("ui.light_switch.drop", true), (rows[0].ActionKey, rows[0].CanToggle));
        Assert.Equal(("ui.light_switch.pick", false), (rows[1].ActionKey, rows[1].CanToggle));
        Assert.True(One(Lamp(2, 0, 0)).CanToggle);
    }

    [Fact]
    public void TheState_SaysOnOff_OrThatTheNetDecides()
    {
        Assert.Equal("ui.light_switch.on", One(Lamp(1, 0, 0)).StateKey);
        Assert.Equal("ui.light_switch.off", One(Lamp(1, 0, 0, on: false)).StateKey);
        Assert.Equal("ui.light_switch.networked", One(Lamp(1, 0, 0, net: true)).StateKey);
    }

    [Fact]
    public void ARow_KeepsItsPlace_WhenItsLampWasPicked()
    {
        var first = LightSwitchRows.Build(List(0, Lamp(1, 0, 0), Lamp(2, 0, 0), Lamp(3, 0, 0)), 0f, 0);
        // The server lists picked lamps first: the third one now leads its answer, and a new lamp has joined.
        var second = LightSwitchRows.Build(List(1, Lamp(3, 0, 0, picked: true), Lamp(1, 0, 0), Lamp(0, 0, 1), Lamp(2, 0, 0)), 0f, 0, first);
        Assert.Equal(new[] { 11, 12, 13, 10 }, second.Select(r => r.Lamp.X));
        Assert.True(second[2].Lamp.Picked);
        Assert.Empty(LightSwitchRows.Build(null, 0f, 0));
    }

    [Theory]
    [InlineData("en", "5 blocks · left, above")]
    [InlineData("de", "5 Blöcke · links, oben")]
    public void TheWords_AreInTheGamesLanguages(string language, string expected)
        => Assert.Equal(expected, One(Lamp(-4, 3, 0)).Where(Text(language)));

    [Fact]
    public void EveryKeyTheRowsUse_HasAText()
    {
        foreach (string language in new[] { "en", "de" })
        {
            var loc = Text(language);
            foreach (string key in new[] { "ahead", "behind", "left", "right", "above", "below", "on", "off", "networked", "pick", "drop",
                         "where", "where_one", "title", "hint", "count", "none", "interact", "connect",
                         "point", "point_hint", "point_done" })
            {
                Assert.True(loc.Has("ui.light_switch." + key), language + ": ui.light_switch." + key);
            }
        }
    }

    [Fact]
    public void ThePanel_TheSecondKey_AndTheActionsList_AreWired()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string Script(string file) => File.ReadAllText(Path.Combine(scripts, file));
        Assert.Contains("root.AddComponent<LightSwitchUi>().Game = boot;", Script("WorldRig.cs"));
        Assert.Contains("TryConnectLamps()", Script("PlayerController.cs"));

        // Pad and touch have no X: the Actions list offers it, before the entry of the same key for a parked vehicle.
        string actions = Script("ContextActionsUi.cs");
        int connect = actions.IndexOf("u.Player.CanConnectLamps, \"ui.light_switch.connect\"", StringComparison.Ordinal);
        Assert.InRange(connect, 0, actions.IndexOf("u.Player.NearOwnParkedSpeeder", StringComparison.Ordinal));
    }

    private static Localizer Text(string language)
        => TestContent.Shared.CreateLocalizer(language == "de" ? GameLocale.German : GameLocale.English);
}
