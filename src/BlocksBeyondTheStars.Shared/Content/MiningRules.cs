// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>
/// The one place that decides whether a held tool may break a block (#1686). Server and client both need
/// the rule — the server to accept or reject a swing, the client to say what a block wants BEFORE the swing
/// and to aim the fluid cursor — and it used to live as two hand-copied twins that could drift apart.
/// </summary>
public static class MiningRules
{
    /// <summary>Seconds between two hits of a drill or a pickaxe while the button is held; the bare hand has its own rhythm
    /// (<see cref="BareFistRules.HitSeconds"/>). The client keeps it — the server counts effort, not time.</summary>
    public const float ToolHitSeconds = 0.28f;

    /// <summary>
    /// Whether <paramref name="tool"/> may mine <paramref name="block"/>: the right KIND first (a drill is
    /// no machete), then the tier. A block with <see cref="ToolKind.None"/> takes any tool, bare hands
    /// included; tier 0 likewise. Mineability itself is the caller's check — a wall you may not break at all
    /// gets its own message.
    /// </summary>
    public static bool ToolCanMine(ToolProperties tool, BlockDefinition block)
    {
        if (block.RequiredTool != ToolKind.None && tool.Kind != block.RequiredTool)
        {
            return false;
        }

        return tool.Tier >= block.MinToolTier;
    }

    /// <summary>
    /// Whether <paramref name="tool"/> fails on <paramref name="block"/> only because its tier is too low (#2525): it is
    /// a real tool of the kind the block wants (or the block takes any kind), and a stronger one of the same sort would
    /// do. An empty hand, a block or a weapon in the hand is a kind mismatch instead: "your tool is not strong enough"
    /// is wrong for it, and so are VEGA's tier-gate tip and the tutorial's tier-gate moment.
    /// </summary>
    public static bool IsTierGate(ToolProperties tool, BlockDefinition block)
        => tool.Kind != ToolKind.None
           && (block.RequiredTool == ToolKind.None || tool.Kind == block.RequiredTool)
           && tool.Tier < block.MinToolTier;

    /// <summary>The gadget that draws a liquid into the pack, one cell at a time.</summary>
    public const string FluidPump = "fluid_pump";

    /// <summary>Whether the fluid pump draws <paramref name="block"/>: any liquid that gives something. For the still ones (oil,
    /// Ressaw) it is the only way; water and lava also give way to a tier-3 drill, but the pump comes first.</summary>
    public static bool IsPumpable(BlockDefinition block) => block.Drops.Count > 0 && (block.Liquid || block.Key is "water" or "lava");

    /// <summary>The first tool a player can get that yields <paramref name="block"/>: the pump for a liquid, else
    /// <see cref="CheapestToolFor"/>.</summary>
    public static ItemDefinition? FirstToolFor(GameContent content, BlockDefinition block)
        => IsPumpable(block) ? content.GetItem(FluidPump) : CheapestToolFor(content, block);

    /// <summary>
    /// The cheapest tool in the content set that WOULD break <paramref name="block"/>, or null when nothing
    /// does. "Cheapest" = the lowest tier that clears the gate, then the lowest mining power, then the item
    /// key — so a tier-2 wall names the Titanium Drill rather than whichever tier-3 laser happens to sort
    /// first, and a dead heat resolves the same way on every machine instead of following dictionary order
    /// (this is player-facing text; it must not flip between runs). The hint names a concrete tool on
    /// purpose: "a drill of tier 2" tells a new player nothing they can act on.
    /// </summary>
    public static ItemDefinition? CheapestToolFor(GameContent content, BlockDefinition block)
    {
        ItemDefinition? best = null;
        foreach (var item in content.Items.Values)
        {
            if (item.Tool is not { } tool || !ToolCanMine(tool, block))
            {
                continue;
            }

            if (best is null || Cheaper(item, tool, best))
            {
                best = item;
            }
        }

        return best;

        static bool Cheaper(ItemDefinition item, ToolProperties tool, ItemDefinition best)
        {
            var incumbent = best.Tool!;
            if (tool.Tier != incumbent.Tier)
            {
                return tool.Tier < incumbent.Tier;
            }

            if (tool.MiningPower != incumbent.MiningPower)
            {
                return tool.MiningPower < incumbent.MiningPower;
            }

            return string.CompareOrdinal(item.Key, best.Key) < 0;
        }
    }
}
