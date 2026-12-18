// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4444: the FAILING LAMPS of the ship wrecks — <c>&lt;lamp&gt;_flicker</c>, one twin for each lamp a wreck carries (white,
/// red and green light, warm and cyan strip light). A failing lamp is a dead lamp in every respect (category
/// <c>building</c>, the <c>_off</c> twin's shape, hardness and tool, the lit lamp's item as its drop) but for a constant dim
/// block light of its own colour (<c>lightColor</c> in <c>data/blocks.json</c>, about a third of the lit lamp's) and a face
/// that stutters in the block shader. It is no Crystal Net light (it is no <c>light</c> category and has no <c>_off</c>
/// suffix), so nothing switches it: mining it gives the ordinary lamp, and placing that again is the repair. Only the ruin of
/// a ship wreck in a world of terrain generation 56 or later lays one (<c>RuinOptions.FailingLampShare</c>).
/// </summary>
public static class FailingLamps
{
    /// <summary>The suffix of a failing lamp's key.</summary>
    public const string Suffix = "_flicker";

    /// <summary>The five lit lamp keys that have a failing twin.</summary>
    public static readonly string[] LitKeys = { "light_white", "light_red", "light_green", "strip_light_warm", "strip_light_cyan" };

    /// <summary>True for a failing lamp's key (<c>light_red_flicker</c>).</summary>
    public static bool IsFailingKey(string? key) => key is not null && key.EndsWith(Suffix, StringComparison.Ordinal);

    /// <summary>The failing twin of a lit lamp key: <c>light_red</c> → <c>light_red_flicker</c>.</summary>
    public static string FailingKeyOf(string litKey) => litKey + Suffix;

    /// <summary>The lit lamp a failing lamp belongs to (<c>light_red_flicker</c> → <c>light_red</c>); any other key as it is.</summary>
    public static string LitKeyOf(string key)
        => IsFailingKey(key) ? key.Substring(0, key.Length - Suffix.Length) : key;
}
