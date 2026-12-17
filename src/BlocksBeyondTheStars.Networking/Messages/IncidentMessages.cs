// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>
/// Server → client (#4152, the random mini events — "incidents"): an incident needs something from the client that a VEGA
/// line, a marker or an NPC cannot carry. Sent to every player the incident concerns when it switches such an effect on
/// (<see cref="Active"/> true) and again when it ends (false). The effects are named by <see cref="Kind"/>
/// (<see cref="IncidentEffects"/>); a client that does not know a kind ignores the message, and an older client drops the
/// tag altogether — the incident then runs without that effect (the drive still restarts through VEGA's button).
/// </summary>
public sealed class IncidentState
{
    /// <summary>The incident's id on the server (unique while the server runs).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The effect — one of <see cref="IncidentEffects"/>.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>True while the effect holds, false when it ends.</summary>
    public bool Active { get; set; }
}

/// <summary>The values of <see cref="IncidentState.Kind"/> (#4152). Strings, not an enum, so a later effect reaches an older
/// client as an unknown word it ignores.</summary>
public static class IncidentEffects
{
    /// <summary>The ship's main drive is down (#4155): no thrust until the start sequence is done. The client plays the
    /// alarm when it starts and the spool-up when it ends.</summary>
    public const string ShipFault = "ship_fault";

    /// <summary>A night of shooting stars (#4165): many more shooting stars cross the sky while it holds.</summary>
    public const string Starfall = "starfall";
}

/// <summary>The words the random mini events share between server and client (#4152).</summary>
public static class IncidentWire
{
    /// <summary>The prefix of a <see cref="StoryMinigameStart.Context"/> that belongs to an incident
    /// (<c>incident:&lt;id&gt;</c>) — the window then runs any registered minigame in story mode, not only the note key.</summary>
    public const string MinigameContextPrefix = "incident:";

    /// <summary>The <see cref="StoryPackIntent"/> action of a VEGA button that answers an incident: the pack id carries the
    /// incident's id, the chapter id the chosen answer.</summary>
    public const string ChoiceAction = "incident";

    /// <summary>Failed tries of an incident's minigame after which the server accepts a skip (VEGA does it herself).</summary>
    public const int FailuresBeforeSkip = 2;

    /// <summary>The client look key of a Tumbli (#4153): a small body with a big head, mint skin and a painted face.</summary>
    public const string TumbliLook = "tumbli";

    /// <summary>The client look key of ML11 (#4407), the visitor from Banana Planet: green, a big head with two striped
    /// antennae and big slanted eyes, a grey spacesuit with purple bands.</summary>
    public const string Ml11Look = "ml11";

    /// <summary>The client look key of Zorby (#4407), the visitor from Zorbon: small and bright green all over, a wide head
    /// with a pointed tip on each side, one short antenna, huge round eyes, three-toed feet.</summary>
    public const string ZorbyLook = "zorby";

    /// <summary>The <see cref="WorldFx.Kind"/> of an alien visitor appearing or vanishing at X/Y/Z (#4409): a sparkle pop.</summary>
    public const string VisitorPopFx = "visitor_pop";

    /// <summary>The <see cref="WorldFx.Kind"/> of an alien visitor's dash (#4409): a green streak along the ground from X/Y/Z
    /// to <see cref="WorldFx.ToX"/>/<see cref="WorldFx.ToY"/>/<see cref="WorldFx.ToZ"/>, <see cref="WorldFx.Strength"/> its seconds.</summary>
    public const string VisitorDashFx = "visitor_dash";

    /// <summary>The <see cref="WorldFx.Kind"/> of an alien visitor's flight (#4409): a small green figure flies an arc from
    /// X/Y/Z to <see cref="WorldFx.ToX"/>/<see cref="WorldFx.ToY"/>/<see cref="WorldFx.ToZ"/> in <see cref="WorldFx.Strength"/>
    /// seconds; a target far above the start is the flight away into the sky.</summary>
    public const string VisitorFlyFx = "visitor_fly";

    /// <summary>Whether a look is one of the alien visitors an English class designed (#4406). They speak English only
    /// (#4410) and have voices of their own: no passing greeting, no startled call-out, no villager babble.</summary>
    public static bool IsAlienVisitorLook(string? look) => look is Ml11Look or ZorbyLook;

    /// <summary>Whether a minigame context belongs to an incident.</summary>
    public static bool IsIncidentContext(string? context)
        => context is not null && context.StartsWith(MinigameContextPrefix, System.StringComparison.Ordinal);
}
