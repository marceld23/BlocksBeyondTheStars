// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>What a target of the guided path is.</summary>
public enum PathTargetKind
{
    /// <summary>Not a target word (or an empty one).</summary>
    None,

    /// <summary>A recipe key: this recipe is to be made.</summary>
    Craft,

    /// <summary>An item key: the player needs this item, however it is made.</summary>
    Item,

    /// <summary>A ship module key.</summary>
    Module,

    /// <summary>A ship type key.</summary>
    Ship,

    /// <summary>A blueprint key: this blueprint is to be researched.</summary>
    Research,
}

/// <summary>#4867: the words server, planner and menus use for a target of the guided path, such as
/// <c>module:radar_array</c>. One place, so that nobody spells them twice.</summary>
public static class PathTargets
{
    public static string Craft(string recipeKey) => "craft:" + recipeKey;

    public static string Item(string itemKey) => "item:" + itemKey;

    public static string Module(string moduleKey) => "module:" + moduleKey;

    public static string Ship(string shipType) => "ship:" + shipType;

    public static string Research(string blueprintKey) => "research:" + blueprintKey;

    /// <summary>Splits a target word. An unknown word (a newer server) is <see cref="PathTargetKind.None"/>, never an error.</summary>
    public static (PathTargetKind Kind, string Key) Parse(string? target)
    {
        int colon = target?.IndexOf(':') ?? -1;
        if (colon <= 0 || colon == target!.Length - 1)
        {
            return (PathTargetKind.None, string.Empty);
        }

        var kind = target.Substring(0, colon) switch
        {
            "craft" => PathTargetKind.Craft,
            "item" => PathTargetKind.Item,
            "module" => PathTargetKind.Module,
            "ship" => PathTargetKind.Ship,
            "research" => PathTargetKind.Research,
            _ => PathTargetKind.None,
        };
        return kind == PathTargetKind.None ? (kind, string.Empty) : (kind, target.Substring(colon + 1));
    }
}
