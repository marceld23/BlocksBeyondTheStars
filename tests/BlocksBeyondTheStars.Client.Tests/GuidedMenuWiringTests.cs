// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Unity side of #4861–#4869, read as text (no suite here starts Unity): the three production tabs draw the path pages from
/// <see cref="GuidedMenu"/>, keep the player's choices in <see cref="MenuChoices"/> and take every badge from
/// <see cref="CraftGate"/>.
/// </summary>
public sealed class GuidedMenuWiringTests
{
    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    [Theory]
    [InlineData("CraftingTechShipUI.Crafting.cs")]
    [InlineData("CraftingTechShipUI.Tech.cs")]
    [InlineData("CraftingTechShipUI.Ship.cs")]
    public void EachTab_DrawsThePathPage_FiltersByTheOneRule_AndSaysWhyItIsEmpty(string file)
    {
        string text = Script(file);

        Assert.Contains("BuildPathPage(", text);
        Assert.Contains("EmptyPageLine(", text);
        Assert.DoesNotContain("_craftableOnly", text); // FilterOn knows on which page the filter counts
        Assert.DoesNotContain("\"ui.craft.blocked\"", text); // no card words of its own
    }

    [Fact]
    public void OpeningATab_AsksTheChoices_AndASidebarClickKeepsItsPage()
    {
        string main = Script("CraftingTechShipUI.cs");
        Assert.Contains("StartPage(mode)", main);
        Assert.Contains("PickPage(k)", main);
        Assert.Contains("PathPageEntries()", main);
        Assert.Contains("PathHash()", main);

        string path = Script("CraftingTechShipUI.Path.cs");
        Assert.Contains("_choices.OnStep(GuidedMenu.StepKey(ActivePath))", path);
        Assert.Contains("RebuildSidebar(selectPicked: true)", path); // the highlight goes with the click
        Assert.Contains("KeepPage()", Script("CraftingTechShipUI.Categories.cs"));
    }

    /// <summary>A jump lands on "All" for once; it is not what the player picked.</summary>
    [Fact]
    public void AJump_IsNotRemembered()
    {
        Assert.DoesNotContain("_choices", Script("CraftingTechShipUI.Links.cs"));
        Assert.DoesNotContain("_choices", Script("CraftingTechShipUI.CrossTab.cs"));
    }

    [Fact]
    public void TheDotAsksForTheSteps_AndNextNamesOnlyWhatIsOnThePath()
    {
        string tech = Script("CraftingTechShipUI.Tech.cs");
        Assert.Contains("GuidedMenu.Asks(", tech);
        Assert.Contains("GuidedMenu.Announces(", tech);
        Assert.Contains("JumpToBlueprint(pre)", tech); // #4862: the prerequisites are buttons
    }

    /// <summary>The remembered hold is for the path's counting only; the gate behind badges and buttons keeps the live one.</summary>
    [Fact]
    public void ThePathCountsTheRememberedHold_TheGateTheLiveOne()
    {
        Assert.Contains("Hold = Game.PathCargo", Script("CraftingTechShipUI.Path.cs"));
        Assert.Contains("gate, _game.PathCargo)", Script("HudPinnedRecipe.cs"));
        Assert.Contains("_player.Hold.OnShips(m.Ships)", Script("GameBootstrap.Space.cs"));
        Assert.DoesNotContain("PathCargo", Script("CraftingTechShipUI.Recipes.cs"));
    }

    [Fact]
    public void TheMenu_WorksOutNoAmountsOfItsOwn()
    {
        string path = Script("CraftingTechShipUI.Path.cs") + Script("CraftingTechShipUI.Cards.cs");
        Assert.DoesNotContain("PathPlanner", path);
        Assert.DoesNotContain(".Inputs", path);
    }
}
