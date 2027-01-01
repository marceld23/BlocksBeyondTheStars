// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The data fields of #4917 (<c>thrust</c>, <c>wing</c>, <c>gravBoots</c>, <c>heldFloat</c>, <c>aquarisSuit</c>,
/// <c>lightStones</c>, <c>holdToFire</c>, <c>maxTargets</c>, <c>mineReach</c>): how they read from the data, what the content
/// check refuses, and that the bio lab's changes keep them.
/// </summary>
public sealed class FloatAndGravFieldsTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static IReadOnlyList<string> Problems(ItemDefinition item)
    {
        try
        {
            new GameContent(
                blocks: Array.Empty<BlockDefinition>(),
                items: new[] { item },
                recipes: Array.Empty<RecipeDefinition>(),
                blueprints: Array.Empty<BlueprintDefinition>(),
                shipModules: Array.Empty<ShipModuleDefinition>(),
                locales: new Dictionary<GameLocale, Dictionary<string, string>>()).Validate();
        }
        catch (ContentValidationException e)
        {
            return e.Problems.Where(p => p.Contains("'" + item.Key + "'")).ToList();
        }

        return Array.Empty<string>();
    }

    // ---------------- The data ----------------

    [Fact]
    public void TheFields_ReadFromTheirJsonNames_AndDefaultToNothing()
    {
        var item = JsonSerializer.Deserialize<ItemDefinition>(
            """
            { "key": "x", "thrust": true, "wing": true, "aquarisSuit": true, "lightStones": true,
              "gravBoots": { "lift": 3, "jumpLimit": 7, "bounceShare": 0.3, "bounceFrom": 5, "push": 6, "bounceLimit": 9 },
              "heldFloat": { "pattern": "cone", "place": "side", "stones": 13, "radius": 0.115, "size": 0.04 },
              "tool": { "holdToFire": true, "maxTargets": 3, "mineReach": 12 } }
            """, Json)!;
        Assert.True(item.Thrust && item.Wing && item.AquarisSuit && item.LightStones);
        var boots = item.GravBoots!;
        Assert.Equal((3f, 7f, 0.3f, 5f, 6f, 9f), (boots.Lift, boots.JumpLimit, boots.BounceShare, boots.BounceFrom, boots.Push, boots.BounceLimit));
        var held = item.HeldFloat!;
        Assert.Equal(("cone", "side", 13, 0.115f, 0.04f), (held.Pattern, held.Place, held.Stones, held.Radius, held.Size));
        Assert.Equal((true, 3, 12f), (item.Tool!.HoldToFire, item.Tool.MaxTargets, item.Tool.MineReach));

        var plain = JsonSerializer.Deserialize<ItemDefinition>("""{ "key": "y", "tool": {} }""", Json)!;
        Assert.False(plain.Thrust || plain.Wing || plain.AquarisSuit || plain.LightStones);
        Assert.Null(plain.GravBoots);
        Assert.Null(plain.HeldFloat);
        Assert.Equal((false, 1, 0f), (plain.Tool!.HoldToFire, plain.Tool.MaxTargets, plain.Tool.MineReach));
    }

    [Fact]
    public void GravBootsWithoutNumbers_GetTheGamesOwn()
    {
        var boots = JsonSerializer.Deserialize<GravBootsProperties>("{}", Json)!;
        Assert.Equal((2f, 8f, 0.4f, 4f, 9f, 10f), (boots.Lift, boots.JumpLimit, boots.BounceShare, boots.BounceFrom, boots.Push, boots.BounceLimit));
    }

    // ---------------- The worn rocket and wing ----------------

    [Fact]
    public void TheJetpackHasTheRocket_AndTheGliderTheWing()
    {
        Assert.True(Content.GetItem("jetpack")!.Thrust);
        Assert.False(Content.GetItem("jetpack")!.Wing);
        Assert.True(Content.GetItem("glider")!.Wing);
        Assert.False(Content.GetItem("glider")!.Thrust);

        Assert.True(SuitEquipment.WearsThrust(new[] { null, "helmet", "jetpack" }, Content.GetItem));
        Assert.True(SuitEquipment.WearsThrust(new[] { "jetpack#u110000" }, Content.GetItem)); // changed in the bio lab: still the jetpack
        Assert.False(SuitEquipment.WearsWing(new[] { null, "helmet", "jetpack" }, Content.GetItem));
        Assert.True(SuitEquipment.WearsWing(new[] { "glider" }, Content.GetItem));
        Assert.False(SuitEquipment.WearsThrust(new[] { "glider", "", null, "no_such_item" }, Content.GetItem));

        var both = new ItemDefinition { Key = "both", Thrust = true, Wing = true };
        Assert.True(SuitEquipment.WearsThrust(new[] { "both" }, _ => both) && SuitEquipment.WearsWing(new[] { "both" }, _ => both));
    }

    // ---------------- The content check ----------------

    private static ItemDefinition Floating(Action<HeldFloatProperties>? change = null, ToolProperties? tool = null)
    {
        var held = new HeldFloatProperties { Pattern = HeldFloatProperties.Ring, Place = HeldFloatProperties.Front, Stones = 8, Radius = 0.3f, Size = 0.045f };
        change?.Invoke(held);
        return new ItemDefinition { Key = "stones", HeldFloat = held, Tool = tool };
    }

    [Fact]
    public void EveryAgreedPattern_PassesTheCheck()
    {
        foreach (var (pattern, place, stones, radius, size) in new[]
        {
            ("ring", "front", 8, 0.30f, 0.045f), ("triangle", "front", 3, 0.28f, 0.068f), ("cone", "side", 13, 0.115f, 0.04f),
            ("pump", "side", 6, 0.10f, 0.04f), ("eye", "side", 7, 0.11f, 0.035f), ("orbit", "side", 3, 0.50f, 0.05f),
        })
        {
            var held = new HeldFloatProperties { Pattern = pattern, Place = place, Stones = stones, Radius = radius, Size = size };
            Assert.Empty(Problems(new ItemDefinition { Key = "stones", HeldFloat = held }));
        }

        Assert.Empty(Problems(Floating(h => h.Size = HeldFloatProperties.MinSize)));
        Assert.Empty(Problems(Floating(h => h.Size = HeldFloatProperties.MaxSize)));
        Assert.Empty(Problems(Floating(tool: new ToolProperties { Fx = new FxDefinition() })));
    }

    [Fact]
    public void HeldFloat_RefusesWhatTheClientCannotDraw()
    {
        foreach (var (word, item) in new[]
        {
            ("pattern", Floating(h => h.Pattern = "spiral")), ("pattern", Floating(h => h.Pattern = string.Empty)),
            ("place", Floating(h => h.Place = "behind")),
            ("size", Floating(h => h.Size = 0.019f)), ("size", Floating(h => h.Size = 0.21f)), ("size", Floating(h => h.Size = float.NaN)),
            ("stones", Floating(h => h.Stones = 0)), ("stones", Floating(h => h.Stones = HeldFloatProperties.MaxStones + 1)),
            ("radius", Floating(h => h.Radius = 0f)), ("radius", Floating(h => h.Radius = 1.5f)),
            ("fx", Floating(tool: new ToolProperties())),
        })
        {
            Assert.Contains(word, Assert.Single(Problems(item)));
        }
    }

    [Fact]
    public void GravBoots_AreWornOnTheFeet_AndTheirBouncingEnds()
    {
        static ItemDefinition Boots(Action<GravBootsProperties>? change = null, string? slot = EquipSlots.Feet)
        {
            var boots = new GravBootsProperties();
            change?.Invoke(boots);
            return new ItemDefinition { Key = "springy", EquipSlot = slot, GravBoots = boots };
        }

        Assert.Empty(Problems(Boots()));
        Assert.Empty(Problems(Boots(b => b.BounceShare = 0f))); // boots that only jump
        foreach (var (word, item) in new[]
        {
            ("feet", Boots(slot: EquipSlots.Head)), ("feet", Boots(slot: null)),
            ("bounceShare", Boots(b => b.BounceShare = 1f)), ("bounceShare", Boots(b => b.BounceShare = -0.1f)),
            ("lift", Boots(b => b.Lift = 0f)), ("jumpLimit", Boots(b => b.JumpLimit = -1f)), ("bounceFrom", Boots(b => b.BounceFrom = 0f)),
            ("push", Boots(b => b.Push = float.NaN)), ("bounceLimit", Boots(b => b.BounceLimit = 1000f)),
        })
        {
            Assert.Contains(word, Assert.Single(Problems(item)));
        }
    }

    // ---------------- The bio lab ----------------

    [Fact]
    public void AChangedTool_KeepsHowItFires_HowManyItHits_AndHowFarItMines()
    {
        var tool = new ToolProperties { HoldToFire = true, MaxTargets = 3, MineReach = 12f, Damage = 10f };
        var changed = ToolMods.Apply(tool, new ItemMods(ModStat.Power, 3, ModStat.Range, 3, ModStat.Cooldown, 2));
        Assert.Equal((true, 3, 12f), (changed.HoldToFire, changed.MaxTargets, changed.MineReach));
        Assert.True(changed.Damage > tool.Damage);
    }

    /// <summary>A field left out of <see cref="ToolMods.Apply"/> is lost on every changed tool, whoever adds it.</summary>
    [Fact]
    public void NoToolField_IsLostByAChange()
    {
        var tool = new ToolProperties();
        var fields = typeof(ToolProperties).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        foreach (var field in fields)
        {
            field.SetValue(tool, field.PropertyType switch
            {
                var t when t == typeof(bool) => true,
                var t when t == typeof(int) => 7,
                var t when t == typeof(float) => 0.75f,
                var t when t == typeof(ToolKind) => ToolKind.Weapon,
                var t when t == typeof(FxDefinition) => new FxDefinition(),
                _ => throw new InvalidOperationException($"{field.Name}: give this test a value for {field.PropertyType.Name}"),
            });
        }

        var changed = ToolMods.Apply(tool, default);
        Assert.All(fields, field => Assert.Equal(field.GetValue(tool), field.GetValue(changed)));
    }
}
