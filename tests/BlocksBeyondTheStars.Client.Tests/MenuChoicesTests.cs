// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4862: the production tabs forgot page and filter with every opening. They stay for the session now; a new step of
/// the guided path (#4869) brings the tabs back to "My path".</summary>
public sealed class MenuChoicesTests
{
    [Fact]
    public void PageFilterAndGroups_StayPerTab()
    {
        var choices = new MenuChoices();
        choices.Pick("Crafting", "building");
        choices.SetFilter("Crafting", true);
        choices.Toggle("later:section:ch2", byDefault: true);

        Assert.Equal("building", choices.Start("Crafting", "all"));
        Assert.Equal("all", choices.Start("Tech", "all"));
        Assert.True(choices.Filter("Crafting"));
        Assert.False(choices.Filter("Ship"));
        Assert.False(choices.IsOpen("later:section:ch2", byDefault: true));
        Assert.True(choices.IsOpen("later:section:ch3", byDefault: true));

        choices.SetFilter("Crafting", false);
        choices.Toggle("later:section:ch2", byDefault: true);
        Assert.False(choices.Filter("Crafting"));
        Assert.True(choices.IsOpen("later:section:ch2", byDefault: true));
    }

    [Fact]
    public void ANewStep_StartsOver_TheSameStepDoesNot()
    {
        var choices = new MenuChoices();
        choices.OnStep("path:quests/ship/build");
        choices.Pick("Ship", "all");
        choices.SetFilter("Ship", true);

        choices.OnStep("path:quests/ship/build");
        Assert.Equal("all", choices.Start("Ship", GuidedMenuPages.Now));
        Assert.True(choices.Filter("Ship"));

        choices.OnStep("path:quests/ship/fly");
        Assert.Equal(GuidedMenuPages.Now, choices.Start("Ship", GuidedMenuPages.Now));
        Assert.False(choices.Filter("Ship"));
    }

    [Fact]
    public void AFreePlayer_NeverLosesTheirPage()
    {
        var choices = new MenuChoices();
        choices.Pick("Crafting", "tools");
        choices.OnStep(GuidedMenu.StepKey(null));
        choices.OnStep(GuidedMenu.StepKey(new Networking.Messages.GuidedPathState { Available = true }));

        Assert.Equal("tools", choices.Start("Crafting", "all"));
    }
}
