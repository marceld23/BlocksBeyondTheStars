// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4867: the guided path along training and story, loaded from <c>data/guided_path.json</c>. It gives every blueprint one
/// place: recommended in a section, given by VEGA, part of a quest, or in a theme that opens later. It only sorts and
/// recommends — no rule reads it to forbid anything. See docs/developer/GUIDED_PATH.md.
/// </summary>
public sealed class GuidedPathDefinition
{
    /// <summary>The stretches of the path, in story order. The first one is the training.</summary>
    public List<GuidedPathSection> Sections { get; set; } = new();

    /// <summary>The optional projects, in the order VEGA starts them. One runs at a time.</summary>
    public List<GuidedPathQuest> Quests { get; set; } = new();

    /// <summary>Everything that is on no one's way: groups of blueprints that open with a section or a quest.</summary>
    public List<GuidedPathTheme> Themes { get; set; } = new();

    /// <summary>Hidden blueprints (<see cref="BlueprintDefinition.HiddenUntil"/>): never named under "Later".</summary>
    public List<string> Secret { get; set; } = new();

    /// <summary>VEGA's once-only hints that wait: hint id -> the section or quest that has to be reached first.</summary>
    public Dictionary<string, string> HoldHints { get; set; } = new();

    /// <summary>Training courses whose offer waits: course id -> the section or quest that has to be reached first.</summary>
    public Dictionary<string, string> HoldCourses { get; set; } = new();
}

/// <summary>One stretch of the path: the chapters it covers, its order and the gear that helps there.</summary>
public sealed class GuidedPathSection
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Chapter ids of the world story; empty for the training.</summary>
    public List<string> Chapters { get; set; } = new();

    /// <summary>The chapter number the menus name ("Comes in chapter 5"); 0 for the training.</summary>
    public int Number { get; set; }

    /// <summary>Recommended blueprints. The player researches these as usual.</summary>
    public List<string> Gear { get; set; } = new();

    /// <summary>Blueprints VEGA hands over when the section begins.</summary>
    public List<string> Gifts { get; set; } = new();

    /// <summary>The story mission that belongs to the gifts; on the path it does not lapse. Null = none.</summary>
    public string? Order { get; set; }

    /// <summary>What VEGA adds once the <see cref="Order"/> is played (without an order: once the section is behind the player).</summary>
    public List<ItemAmount> Reward { get; set; } = new();
}

/// <summary>An optional project of the path: a chapter of a story pack.</summary>
public sealed class GuidedPathQuest
{
    public string Id { get; set; } = string.Empty;
    public string Pack { get; set; } = string.Empty;
    public string Chapter { get; set; } = string.Empty;

    /// <summary>The section from which VEGA starts it.</summary>
    public string From { get; set; } = string.Empty;

    /// <summary>Every blueprint the project hands over, in that order.</summary>
    public List<string> Blueprints { get; set; } = new();

    /// <summary>Blueprints given at the start because the project cannot begin without them (they have their place elsewhere).</summary>
    public List<string> StartGifts { get; set; } = new();

    /// <summary>For a project made of a mission chain: which blueprint belongs to which mission.</summary>
    public List<GuidedPathWorkOrder> Orders { get; set; } = new();
}

/// <summary>One mission of a quest's chain and what it needs.</summary>
public sealed class GuidedPathWorkOrder
{
    public string Mission { get; set; } = string.Empty;

    /// <summary>The blueprint this mission needs. The first one comes with the quest, each next one with the hand-in before it.</summary>
    public string Gives { get; set; } = string.Empty;

    /// <summary>Recipe keys of what the player builds for it (a circuit has no item of its own to aim at).</summary>
    public List<string> Build { get; set; } = new();
}

/// <summary>A group of blueprints that opens later.</summary>
public sealed class GuidedPathTheme
{
    public const string SectionPrefix = "section:";
    public const string QuestPrefix = "quest:";

    /// <summary>Also names it: <c>path.theme.&lt;id&gt;</c>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary><c>section:&lt;id&gt;</c> (that section is reached) or <c>quest:&lt;id&gt;</c> (that quest is behind the player).</summary>
    public string Opens { get; set; } = string.Empty;

    public List<string> Blueprints { get; set; } = new();
}
