// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The trade machines of the city services (#4194–#4196): a block with a <see cref="BlockDefinition.TradeTheme"/> — the
/// vending machine (<c>grocer</c>), the return machine (<c>returns</c>), the poster machine (<c>posters</c>) — sells its
/// theme's market trades to a player standing within <see cref="MarketStock.MachineInReach"/> of it: no vendor NPC, no shop
/// rule, any time of day. <c>HandleCraft</c> asks <see cref="TradeMachineServes"/> before its station and vendor checks; the
/// recipe's rotation, the materials and the room for the result are checked as for every other trade. Scanned only when the
/// player trades — never per tick.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The numeric block ids of the trade machines, by id → theme (built on first use from the block table).</summary>
    private Dictionary<ushort, string>? _tradeMachineThemes;

    /// <summary>Whether a trade machine sells <paramref name="recipe"/> to <paramref name="player"/> right now: a themed market
    /// trade and a machine of exactly that theme within <see cref="MarketStock.MachineInReach"/> (the rotation is the caller's
    /// check). Off the ship only — aboard, the ship's own console trades.</summary>
    private bool TradeMachineServes(PlayerState player, RecipeDefinition recipe)
        => recipe.Station == CraftingStation.Market && !string.IsNullOrEmpty(recipe.MarketTheme) && !player.AboardShip
           && TradeMachineNear(player, recipe.MarketTheme);

    /// <summary>Whether this trade is the MACHINE's: one of the theme is in reach and no vendor in reach would serve it. A
    /// vendor who sells it comes first — the supermarket's grocer stands a few steps from the vending machine, and a trade at
    /// the till is a trade with the grocer (remembered, counted for the standing) whatever stands beside it.</summary>
    private bool TradeGoesOverAMachine(PlayerState player, RecipeDefinition recipe)
        => TradeMachineServes(player, recipe)
           && !(StationAvailable(player, recipe.Station) && ThemedMarketRefusal(player, recipe).Length == 0);

    /// <summary>Whether a trade machine of <paramref name="theme"/> stands within the machine reach of the player — the box of
    /// <see cref="MarketStock.MachineReach"/> cells sideways and <see cref="MarketStock.MachineReachUp"/> up and down around the
    /// player's cell (the crafting stations' box).</summary>
    private bool TradeMachineNear(PlayerState player, string theme) => TradeMachineCellNear(player, theme) is not null;

    /// <summary>The first trade machine of <paramref name="theme"/> (case ignored) in the machine box around the player
    /// (scan order x, y, z ascending) — its CANONICAL cell (the credit market's place key, #4233) and its theme as the data
    /// spells it — or null.</summary>
    private (Vector3i Cell, string Theme)? TradeMachineCellNear(PlayerState player, string theme)
    {
        var themes = TradeMachineThemes();
        if (themes.Count == 0)
        {
            return null;
        }

        int px = (int)Math.Floor(player.Position.X);
        int py = (int)Math.Floor(player.Position.Y);
        int pz = (int)Math.Floor(player.Position.Z);
        for (int dx = -MarketStock.MachineReach; dx <= MarketStock.MachineReach; dx++)
        {
            for (int dy = -MarketStock.MachineReachUp; dy <= MarketStock.MachineReachUp; dy++)
            {
                for (int dz = -MarketStock.MachineReach; dz <= MarketStock.MachineReach; dz++)
                {
                    var cell = new Vector3i(px + dx, py + dy, pz + dz);
                    ushort id = _world.GetBlock(cell).Value;
                    if (id != 0 && themes.TryGetValue(id, out var t) && string.Equals(t, theme, StringComparison.OrdinalIgnoreCase))
                    {
                        int circumference = _world.Circumference;
                        return (circumference > 0 ? WorldConstants.CanonicalBlock(cell, circumference) : cell, t);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>The trade machines of the block table, id → theme.</summary>
    private Dictionary<ushort, string> TradeMachineThemes()
    {
        if (_tradeMachineThemes is { } known)
        {
            return known;
        }

        var map = new Dictionary<ushort, string>();
        foreach (var def in _content.Blocks.Values)
        {
            if (!string.IsNullOrEmpty(def.TradeTheme) && def.NumericId.Value != 0)
            {
                map[def.NumericId.Value] = def.TradeTheme!;
            }
        }

        _tradeMachineThemes = map;
        return map;
    }

    /// <summary>Test seam (#4194–#4196): whether a trade machine would sell <paramref name="recipeKey"/> to the player now.</summary>
    public bool TradeMachineServesForTest(string playerId, string recipeKey)
        => FindSessionByPlayerId(playerId) is { } s && _content.GetRecipe(recipeKey) is { } r && TradeMachineServes(s.State, r);
}
