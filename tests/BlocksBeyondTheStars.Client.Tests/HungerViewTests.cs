// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4834: the one place the client asks whether an empty food bar is a danger, and the two places of the HUD that do.</summary>
public sealed class HungerViewTests
{
    [Theory]
    [InlineData(HungerRule.On, true)]
    [InlineData(HungerRule.Off, true)] // the bar is full there, nothing warns anyway
    [InlineData("", true)]            // an older server does not say, and there it hurts
    [InlineData(HungerRule.Harmless, false)]
    public void OnlyTheHarmlessRule_TakesTheDangerAway(string word, bool hurts)
        => Assert.Equal(hurts, HungerView.EmptyStomachHurts(new ServerRules { Hunger = word }));

    [Fact]
    public void BeforeTheRulesArrive_HungerCountsAsDangerous() => Assert.True(HungerView.EmptyStomachHurts(null));

    /// <summary>#4847: how the stomach is heard. Before the rules arrive it is quiet: the bar may not matter here.</summary>
    [Theory]
    [InlineData(HungerRule.On, StomachMode.Warns)]
    [InlineData("", StomachMode.Warns)]
    [InlineData(HungerRule.Harmless, StomachMode.Harmless)]
    [InlineData(HungerRule.Off, StomachMode.Silent)]
    public void TheStomach_GrowlsByTheRule(string word, StomachMode mode)
    {
        Assert.Equal(mode, HungerView.Stomach(new ServerRules { Hunger = word }));
        Assert.Equal(StomachMode.Silent, HungerView.Stomach(null));
    }

    [Fact]
    public void TheFoodBar_StaysButNeverWarns_AndNoHitIsCalledStarving()
    {
        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        // The row is still drawn; only its warning (the blinking reads v.Warn) is switched off.
        Assert.Contains("SetVital(3, loc.Get(\"ui.hud.hunger\"), Game.Hunger, Game.Hunger / 100f, Hunger, true, warns: HungerView.EmptyStomachHurts(Game.Rules));", hud);
        Assert.Contains("v.Warn = warns && active &&", hud);
        Assert.Contains("if (Game.Hunger <= 0.5f && HungerView.EmptyStomachHurts(Game.Rules)) { return \"ui.hud.dmg_starve\"; }", hud);
    }
}
