// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The menu tabs the guided path sorts (#4869).</summary>
    public enum MenuTab
    {
        Crafting,
        Tech,
        Ship,
    }

    /// <summary>The page keys a guided player has besides "all". The prefix keeps them apart from the tabs' own pages: the Ship
    /// tab has a page "build" already.</summary>
    public static class GuidedMenuPages
    {
        public const string Prefix = "path:";

        /// <summary>"My path": what to build now, and what helps.</summary>
        public const string Now = "path:now";

        /// <summary>Everything that needs no missing blueprint and is not on the path. In the Blueprints tab: what is
        /// researched.</summary>
        public const string Build = "path:build";

        /// <summary>Everything whose blueprint is missing, with the reason.</summary>
        public const string Later = "path:later";

        public static bool IsPathPage(string? page) => page != null && page.StartsWith(Prefix, StringComparison.Ordinal);
    }

    /// <summary>What a card stands for.</summary>
    public enum PathCardKind
    {
        Recipe,
        Blueprint,
        Module,
        Ship,
    }

    /// <summary>Why a card stands under "Later" — or, with <see cref="None"/>, that nothing but knowledge is missing.</summary>
    public enum PathReasonKind
    {
        None,

        /// <summary>VEGA hands it over in <see cref="PathReason.Chapter"/>.</summary>
        ComesInChapter,

        /// <summary>It is recommended from <see cref="PathReason.Chapter"/> on.</summary>
        HelpsFromChapter,

        /// <summary>It comes with the project <see cref="PathReason.NameKey"/>.</summary>
        ComesWith,

        /// <summary>It belongs to the theme <see cref="PathReason.NameKey"/>, which is not open yet.</summary>
        BelongsTo,

        /// <summary>The blueprint <see cref="PathReason.NameKey"/> has to be known first.</summary>
        NeedsFirst,
    }

    /// <summary>The line on a card under "Later". A chapter is a number only: its title would tell the story too early.</summary>
    public sealed class PathReason
    {
        public PathReason(PathReasonKind kind, int chapter, string nameKey, int knowledge)
        {
            Kind = kind;
            Chapter = chapter;
            NameKey = nameKey;
            Knowledge = knowledge;
        }

        public PathReasonKind Kind { get; }

        public int Chapter { get; }

        /// <summary>The locale key of the project, the theme or the blueprint.</summary>
        public string NameKey { get; }

        /// <summary>From how much knowledge on the player can research it: the highest threshold among the blueprint and what it
        /// builds on. Knowledge is never spent, so it is not a sum.</summary>
        public int Knowledge { get; }
    }

    /// <summary>One card of a path page.</summary>
    public sealed class PathCard
    {
        public PathCard(PathCardKind kind, string key, int need = 0, int have = 0, bool isTarget = false, PathReason? reason = null)
        {
            Kind = kind;
            Key = key;
            Need = need;
            Have = have;
            IsTarget = isTarget;
            Reason = reason;
        }

        public PathCardKind Kind { get; }

        /// <summary>The recipe, blueprint, module or ship key.</summary>
        public string Key { get; }

        /// <summary>For a part how many the plan needs, for a target how many are still to do; 0 on every other card.</summary>
        public int Need { get; }

        /// <summary>How many of a part the player has.</summary>
        public int Have { get; }

        /// <summary>The thing the step asks for, not a part of it.</summary>
        public bool IsTarget { get; }

        /// <summary>Why it is "Later". On "My path" set while the blueprint is missing, for the knowledge it takes; else null.</summary>
        public PathReason? Reason { get; }
    }

    public enum PathGroupKind
    {
        /// <summary>A running step. Always unfolded.</summary>
        Now,

        /// <summary>Parts of the running steps the player has enough of.</summary>
        Enough,

        Helpful,
        Theme,
        Earlier,

        /// <summary>A build category under "Build".</summary>
        Category,

        Later,
    }

    /// <summary>A group of cards with its heading.</summary>
    public sealed class PathGroup
    {
        public PathGroup(PathGroupKind kind, string key, string titleKey, IReadOnlyList<PathCard> cards)
        {
            Kind = kind;
            Key = key;
            TitleKey = titleKey;
            Cards = cards;
        }

        public PathGroupKind Kind { get; }

        /// <summary>Names the group for <see cref="MenuChoices"/>.</summary>
        public string Key { get; }

        /// <summary>The heading: {step}, {name} and {n} are filled from the properties below.</summary>
        public string TitleKey { get; }

        /// <summary>The locale key for {name}; empty = none.</summary>
        public string TitleNameKey { get; set; } = string.Empty;

        /// <summary>The chapter for {n}.</summary>
        public int Chapter { get; set; }

        /// <summary>The running step of a <see cref="PathGroupKind.Now"/> group.</summary>
        public NetPathOrder? Order { get; set; }

        public bool OpenByDefault { get; set; }

        public IReadOnlyList<PathCard> Cards { get; }

        /// <summary>What has to be found or bought for the step ("Still to collect: …").</summary>
        public IReadOnlyList<PathPart> Collect { get; set; } = Array.Empty<PathPart>();

        /// <summary>The stations the step needs and the player does not have in reach. They come before every part.</summary>
        public IReadOnlyList<CraftingStation> Stations { get; set; } = Array.Empty<CraftingStation>();
    }

    /// <summary>Where the player goes on.</summary>
    public sealed class PathPlace
    {
        public PathPlace(MenuTab tab, PathCardKind kind, string key)
        {
            Tab = tab;
            Kind = kind;
            Key = key;
        }

        public MenuTab Tab { get; }

        public PathCardKind Kind { get; }

        public string Key { get; }
    }

    /// <summary>What <see cref="GuidedMenu"/> reads about the player.</summary>
    public sealed class PathMenuInput
    {
        public PathMenuInput(GuidedPathState state, GameContent content, CraftGateInput gate, Func<BlueprintDefinition, bool> shown)
        {
            State = state;
            Content = content;
            Gate = gate;
            Shown = shown;
        }

        public GuidedPathState State { get; }

        public GameContent Content { get; }

        public CraftGateInput Gate { get; }

        /// <summary>The ship's hold as the path counts it (<see cref="PathHold"/>); null = the gate's.</summary>
        public NetItemStack[]? Hold { get; set; }

        /// <summary>The gate for "how many does the player have". What can be made right now asks <see cref="Gate"/>.</summary>
        internal CraftGateInput Counting => Hold == null ? Gate : Gate.WithCargo(Hold);

        /// <summary>Whether a hidden blueprint may be seen (<see cref="HiddenBlueprints"/>).</summary>
        public Func<BlueprintDefinition, bool> Shown { get; }

        /// <summary>The modules of the ship the player flies.</summary>
        public ICollection<string> FittedModules { get; set; } = Array.Empty<string>();

        /// <summary>That ship has no boost.</summary>
        public bool NoBoost { get; set; }

        /// <summary>The types of the ships the player owns.</summary>
        public ICollection<string> OwnedShips { get; set; } = Array.Empty<string>();
    }
}
