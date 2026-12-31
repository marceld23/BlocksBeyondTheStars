// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4863: the research tree kept the hidden blueprints secret, but the crafting list, the search, "Needed for" and
/// the Codex named what they make. A recipe and its product are now as secret as the blueprint.</summary>
public sealed class HiddenRecipeTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly string[] Nobody = Array.Empty<string>();

    [Fact]
    public void RecipesOfHiddenBlueprints_AreHidden_AndNoOthers()
    {
        var hidden = Content.Recipes.Values.Where(r => !HiddenBlueprints.IsRecipeShown(r, Content, Nobody, Nobody)).ToList();

        Assert.NotEmpty(hidden);
        Assert.Contains(hidden, r => r.Key == "guardian_speeder");
        Assert.All(hidden, r => Assert.Contains(r.RequiredBlueprint!, Content.GuidedPath.Secret));
        Assert.Equal(Content.Recipes.Values.Count(r => Content.GuidedPath.Secret.Contains(r.RequiredBlueprint ?? string.Empty)), hidden.Count);
    }

    [Fact]
    public void ARecipe_Shows_OnceItsBlueprintIsAnnouncedOrKnown()
    {
        var recipe = Content.GetRecipe("song_spindle")!;
        string[] its = { recipe.RequiredBlueprint! };

        Assert.False(HiddenBlueprints.IsRecipeShown(recipe, Content, Nobody, Nobody));
        Assert.True(HiddenBlueprints.IsRecipeShown(recipe, Content, its, Nobody));
        Assert.True(HiddenBlueprints.IsRecipeShown(recipe, Content, Nobody, its));
    }

    [Fact]
    public void AnItem_IsSecret_OnlyWhileNothingElseMakesIt()
    {
        Assert.False(HiddenBlueprints.IsItemShown("song_spindle", Content, Nobody, Nobody));
        Assert.True(HiddenBlueprints.IsItemShown("song_spindle", Content, new[] { Content.GetRecipe("song_spindle")!.RequiredBlueprint! }, Nobody));
        Assert.True(HiddenBlueprints.IsItemShown("iron_plate", Content, Nobody, Nobody));
        Assert.True(HiddenBlueprints.IsItemShown("iron_ore", Content, Nobody, Nobody)); // found, no recipe at all
    }

    [Fact]
    public void TheCount_LeavesTheSecretsOut()
    {
        int shown = Content.Blueprints.Values.Count(b => HiddenBlueprints.IsShown(b, Nobody, Nobody));

        Assert.Equal(Content.Blueprints.Count - Content.GuidedPath.Secret.Count, shown);
    }

    /// <summary>The Unity side asks the rule wherever it names a recipe or its product.</summary>
    [Theory]
    [InlineData("CraftingTechShipUI.Crafting.cs", "RecipeShown(")]
    [InlineData("CraftingTechShipUI.Categories.cs", "RecipeShown(")]
    [InlineData("CraftingTechShipUI.CrossTab.cs", "RecipeShown(")]
    [InlineData("CraftingTechShipUI.Links.cs", "RecipeShown(")]
    [InlineData("CraftingTechShipUI.Achievements.cs", "BlueprintShown")]
    [InlineData("WikiUI.cs", "IsItemShown(")]
    public void TheMenus_AskTheRule(string file, string call)
        => Assert.Contains(call, File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file)));
}
