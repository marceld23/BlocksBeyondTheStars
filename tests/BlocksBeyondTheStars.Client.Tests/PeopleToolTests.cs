// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4758 and #4759 — what people carry at work. They held one to three plain boxes while the player's tools have had real
/// models for months. Now every hint the server sends has a row in <see cref="PeopleTools"/>: four show a player's item, eight
/// a model from <c>data/people_tools.json</c>. These tests keep the table, the data and the drawing code together.
/// </summary>
public sealed class PeopleToolTests
{
    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>The eight tools with a model of their own.</summary>
    public static readonly string[] OwnModels =
    {
        "npc_hammer", "npc_hoe", "npc_broom", "npc_basket", "npc_book", "npc_leash", "npc_microphone", "npc_lantern",
    };

    public static IEnumerable<object[]> OwnModelKeys => OwnModels.Select(k => new object[] { k });

    /// <summary>The ids the server's code writes that start like a hint but are sounds.</summary>
    private static readonly string[] NoHints = { NpcWorkTools.BowShotClip };

    [Fact]
    public void EveryHintTheServerCanSend_IsInTheTable()
    {
        var sent = NpcProfessions.All.Select(p => p.Held)
            .Concat(CityPosts.All.SelectMany(p => p.HeldChoices.Append(p.Held)))
            .Concat(Content.Lodges.Select(l => l.Held))
            .Append("blade") // GameServerBaseLife: the base guard
            .Concat(Directory.GetFiles(Path.Combine(ClientTestPaths.RepoRoot(), "src", "BlocksBeyondTheStars.GameServer"), "*.cs")
                .SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"npc_[a-z_]+\"", RegexOptions.None, TimeSpan.FromSeconds(5)))
                .Select(m => m.Value.Trim('"')))
            .Where(h => h.Length > 0 && !NoHints.Contains(h))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Assert.True(sent.Count >= 15, "the hints are collected");

        foreach (string held in sent)
        {
            // The police officer's Guardian weapons are drawn by EscortGuardLook, everything else by the table.
            Assert.True(PeopleTools.Hints.Contains(held) || EscortGuardLook.WeaponItemFor(EscortGuardLook.PoliceLookKey, held) != null,
                $"'{held}': the client draws nothing for it. Add a row to PeopleTools");
        }

        Assert.All(PeopleTools.Hints, h => Assert.Contains(h, sent));
    }

    [Theory]
    [InlineData("blade", "machete")]
    [InlineData("npc_medkit", "field_medkit")]
    [InlineData("npc_pickaxe", "wood_pickaxe")]
    [InlineData("npc_camera", "camera")]
    public void FourHints_ShowThePlayersOwnItem(string held, string item)
    {
        Assert.Equal(item, PeopleTools.For(held).Item);
        var model = PeopleTools.ModelFor(Content, held);
        Assert.NotNull(model);
        Assert.Equal(Content.GetItem(item)!.HeldModel!.Count, model!.Count);
        Assert.True(model.Count >= 8, $"{item}: a real model, not a few boxes");
    }

    [Fact]
    public void EveryItemInTheTable_ExistsAndHasAModel_AndEveryOtherToolItsOwn()
    {
        foreach (string held in PeopleTools.Hints)
        {
            var entry = PeopleTools.For(held);
            bool ownShape = held is NpcWorkTools.Axe or NpcWorkTools.Bow or NpcWorkTools.CrateSeat;
            Assert.Equal(!ownShape, PeopleTools.ModelFor(Content, held) != null);
            Assert.Equal(OwnModels.Contains(held), Content.GetPeopleTool(held) != null);
            Assert.Equal(!ownShape && entry.Item == null, OwnModels.Contains(held));
        }

        Assert.Equal(OwnModels.Length, Content.PeopleTools.Count);
    }

    [Fact]
    public void ThePeoplesTools_AreNoItems()
    {
        foreach (string key in OwnModels)
        {
            Assert.Null(Content.GetItem(key));
            Assert.Null(Content.GetBlock(key));
        }
    }

    /// <summary>The simple shapes stay what they were: Potato draws them, and so does a content without the data.</summary>
    [Theory]
    [InlineData("npc_hoe", "Hoe", 0.62f)]
    [InlineData("npc_hammer", "Hammer", 0.50f)]
    [InlineData("blade", "Blade", 0.80f)]
    [InlineData("npc_medkit", "Gadget", 0.35f)]
    [InlineData("npc_basket", "Tool", 0.72f)]
    [InlineData("npc_book", "Tool", 0.45f)]
    [InlineData("npc_leash", "Tool", 0.50f)]
    [InlineData("npc_pickaxe", "Hammer", 0.55f)]
    [InlineData("npc_camera", "Gadget", 0.95f)]
    [InlineData("npc_microphone", "Scanner", 0.45f)]
    [InlineData("npc_axe", "Axe", 0.62f)]
    [InlineData("npc_bow", "Bow", 0.58f)]
    [InlineData("npc_lantern", "Gadget", 1f)]
    [InlineData("npc_broom", "Hoe", 0.78f)]
    [InlineData("npc_crate_seat", "None", 1f)]
    [InlineData("something_new", "None", 1f)]
    [InlineData("", "None", 1f)]
    [InlineData(null, "None", 1f)]
    public void TheSimpleShape_IsTheOneFromBefore(string? held, string kind, float red)
    {
        Assert.Equal(kind, PeopleTools.For(held).Kind);
        Assert.Equal(red, PeopleTools.For(held).Tint.R, 3);
        Assert.Null(PeopleTools.ModelFor(null, held));
        Assert.Null(PeopleTools.ModelFor(EmptyContent(), held));
    }

    [Theory]
    [MemberData(nameof(OwnModelKeys))]
    public void EachOwnModel_HasTheDetailOfAPlayersTool(string key)
    {
        var data = Content.GetPeopleTool(key)!.HeldModel;
        Assert.InRange(data.Count, 8, 14);
        Assert.All(data, p =>
        {
            Assert.True(p.IsValid());
            Assert.True(HeldMaterials.IsKnown(p.M), $"{key}: material '{p.M}'");
            Assert.True(HeldFormWord.TryParse(p.F, out _), $"{key}: form '{p.F}'");
        });

        // One mesh is drawn per colour, material and glow: that is what a tool costs.
        int looks = data.Select(p => (p.C, p.M, p.G)).Distinct().Count();
        Assert.InRange(looks, 3, 5);

        var parts = Drawn(key);
        Assert.Equal(data.Count, parts.Count);
        Assert.Empty(HeldGadgetModelTests.SharedFaces(parts)); // no flicker
        Assert.True(data.Count >= 2 * SimpleParts(key).Count, $"{key}: more than the simple shape");
    }

    [Fact]
    public void TheEightTools_AllLookDifferent()
    {
        var seen = OwnModels.Select(k => string.Join("|", Drawn(k).Select(p => $"{p.Position}{p.Size}{p.Color.R}{p.Color.G}{p.Color.B}"))).ToList();
        Assert.Equal(seen.Count, seen.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void OnlyTheLanternShines_AndTheMicrophoneHasItsLittleLight()
    {
        var glowing = OwnModels.Where(k => Drawn(k).Exists(p => p.Glow)).ToList();
        Assert.Equal(new[] { "npc_microphone", "npc_lantern" }, glowing);
    }

    [Fact]
    public void ABrokenEntry_IsReportedAndDropped_TheRestStays()
    {
        var good = new PeopleToolDefinition { Key = "npc_hammer", HeldModel = { new HeldModelPart { P = new[] { 0f, 0f, 0f }, S = new[] { 0.1f, 0.1f, 0.1f } } } };
        var content = EmptyContent();
        var said = new List<string>();
        content.SetPeopleTools(new[]
        {
            good, null!, good,
            new PeopleToolDefinition { Key = "npc_hoe" },
            new PeopleToolDefinition { HeldModel = good.HeldModel },
            new PeopleToolDefinition { Key = "npc_broom", HeldModel = { new HeldModelPart() } },
        }, said.Add);
        Assert.Equal(new[] { "npc_hammer" }, content.PeopleTools.Keys);
        Assert.Equal(5, said.Count);
        Assert.NotNull(PeopleTools.ModelFor(content, "npc_hammer"));
        Assert.Null(PeopleTools.ModelFor(content, "npc_hoe"));
    }

    [Fact]
    public void AWideModel_IsCarriedFurtherOut_ANarrowOneAsItIs()
    {
        var medkit = Content.GetItem("field_medkit")!.HeldModel!;
        Assert.True(medkit.Min(Inner) < -PeopleTools.ReachInwards, "the medkit is the wide one; without it this rule is idle");
        var carried = PeopleTools.ModelFor(Content, "npc_medkit")!;
        Assert.Equal(-PeopleTools.ReachInwards, carried.Min(Inner), 4);
        Assert.Equal(medkit.Select(p => (p.P[1], p.P[2], p.C, p.M, p.F, p.G)), carried.Select(p => (p.P[1], p.P[2], p.C, p.M, p.F, p.G)));
        Assert.Same(Content.GetItem("machete")!.HeldModel, PeopleTools.ModelFor(Content, "blade"));
    }

    /// <summary>The Unity side, read as text: the hint picks the model, Potato keeps the simple shape, the hint itself stays
    /// (the pace, the sounds, the sparks and the lantern's light go by it).</summary>
    [Fact]
    public void TheNpcView_DrawsThem()
    {
        string view = ClientTestPaths.ScriptPartsText("NpcView");
        Assert.Contains("HoldPeopleTool(n, held);", view, StringComparison.Ordinal);
        Assert.Contains("GameLook.PlainFigures ? null : PeopleTools.ModelFor(content, held)", view, StringComparison.Ordinal);
        Assert.Contains("n.Avatar.SetHeldItem(kind, tint, null, item, model);", view, StringComparison.Ordinal);
        Assert.Contains("n.Held = held;", view, StringComparison.Ordinal);
        Assert.Contains("SetLantern(n, held == NpcWorkTools.Lantern);", view, StringComparison.Ordinal);
        Assert.Contains("n.Held == \"npc_hammer\"", view, StringComparison.Ordinal);

        string held = ClientTestPaths.ScriptPartsText("HeldItem");
        Assert.Contains("PeopleTools.For(held)", held, StringComparison.Ordinal);
        Assert.Contains("?? PeopleTools.Parts(kind.ToString(), rgb, model)", held, StringComparison.Ordinal);
        foreach (string hint in PeopleTools.Hints)
        {
            string kind = PeopleTools.For(hint).Kind;
            Assert.Matches($@"enum Kind \{{[^}}]*\b{kind}\b", held);
        }
    }

    /// <summary>The parts a hint draws (with its model), the way <c>HeldItem.Build</c> picks them.</summary>
    internal static List<HeldItemShapes.Part> Drawn(string held)
    {
        var entry = PeopleTools.For(held);
        var model = PeopleTools.ModelFor(Content, held);
        string kind = entry.Item != null ? "Gadget" : entry.Kind;
        return HeldItemShapes.Parts(kind, entry.Tint, model)
            ?? HeldItemShapes.NpcToolParts(kind, entry.Tint)
            ?? PeopleTools.Parts(kind, entry.Tint, model)!;
    }

    private static List<HeldItemShapes.Part> SimpleParts(string held)
    {
        var entry = PeopleTools.For(held);
        return HeldItemShapes.Parts(entry.Kind, entry.Tint) ?? HeldWorkTools.Parts(entry.Kind, entry.Tint) ?? new List<HeldItemShapes.Part> { default };
    }

    /// <summary>A content without any data (an older or a broken install).</summary>
    private static GameContent EmptyContent()
        => new(Array.Empty<BlockDefinition>(), Array.Empty<ItemDefinition>(), Array.Empty<RecipeDefinition>(),
            Array.Empty<BlueprintDefinition>(), Array.Empty<ShipModuleDefinition>(), new Dictionary<GameLocale, Dictionary<string, string>>());

    private static float Inner(HeldModelPart p) => p.P[0] - (p.S[0] * 0.5f);
}
