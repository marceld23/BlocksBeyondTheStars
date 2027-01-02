// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>
/// Server → client (#4869, tag 404): the player's guided path — whether it is on, and what the menu, the HUD and the toasts
/// show for it. Sent only to a client with <see cref="ClientFeatures.Path1"/>: once after the join, then when it changes.
/// Properties with initialisers only: the browser's codec path reads no fields.
/// </summary>
public sealed class GuidedPathState
{
    /// <summary>This world has the path to offer (the story runs, blueprints are not free) — the Journal shows the switch.</summary>
    public bool Available { get; set; }

    /// <summary>The path is on for this player now.</summary>
    public bool Guided { get; set; }

    /// <summary>The player decided; false = the world's default counts.</summary>
    public bool Chosen { get; set; }

    /// <summary>The player's section of <c>data/guided_path.json</c>; empty while the path is off.</summary>
    public string Section { get; set; } = string.Empty;

    /// <summary>What to do now: first the step on the objective line, then the other running steps that ask for something to be
    /// built.</summary>
    public NetPathOrder[] Orders { get; set; } = Array.Empty<NetPathOrder>();

    /// <summary>The section's gear, in the file's order, each as <c>research:&lt;blueprint&gt;</c>: suggestions. What the blueprint
    /// opens and whether the player has it already the client works out itself — it knows both.</summary>
    public string[] Helpful { get; set; } = Array.Empty<string>();

    /// <summary>The earlier sections' gear, written the same way.</summary>
    public string[] Earlier { get; set; } = Array.Empty<string>();

    /// <summary>The ids of the themes the player opened with a finished project.</summary>
    public string[] OpenThemes { get; set; } = Array.Empty<string>();

    /// <summary>The ids of the projects that are over for this player: done, skipped, or not to be had in this world.</summary>
    public string[] QuestsThrough { get; set; } = Array.Empty<string>();

    /// <summary>The player is not aboard and <see cref="Hold"/> says what lies in their ship: the path counts it wherever they
    /// stand. False aboard, where the <see cref="InventoryUpdate"/> says it.</summary>
    public bool HoldTold { get; set; }

    public NetItemStack[] Hold { get; set; } = Array.Empty<NetItemStack>();

    /// <summary>#4908: <see cref="Stations"/> is filled. False from an older server.</summary>
    public bool StationsTold { get; set; }

    /// <summary>#4908: the crafting stations the player made once or has as a module in their ship, as the server's lower-case
    /// names ("refinery"): one of them stands somewhere, so the pinned card does not ask for another.</summary>
    public string[] Stations { get; set; } = Array.Empty<string>();
}

/// <summary>One thing the player works on (<see cref="GuidedPathState.Orders"/>), with what has to be built for it.</summary>
public sealed class NetPathOrder
{
    public string PackId { get; set; } = string.Empty;

    public string ChapterId { get; set; } = string.Empty;

    /// <summary>Empty for a line without a step of its own (a chapter's lead, the next goal).</summary>
    public string StepId { get; set; } = string.Empty;

    /// <summary>The locale key of the group's name (the order's or the project's title); empty = the step's text stands alone.</summary>
    public string TitleKey { get; set; } = string.Empty;

    /// <summary>The locale key of the step's text, as on the objective line.</summary>
    public string TextKey { get; set; } = string.Empty;

    public string[] TextArgs { get; set; } = Array.Empty<string>();

    /// <summary>Target words of everything the step still needs; empty for a step that needs nothing built.</summary>
    public string[] Targets { get; set; } = Array.Empty<string>();

    /// <summary>Parallel to <see cref="Targets"/>: how many are still to do — runs of a recipe for <c>craft:</c>, pieces for
    /// <c>item:</c>, otherwise 1.</summary>
    public int[] Counts { get; set; } = Array.Empty<int>();
}
