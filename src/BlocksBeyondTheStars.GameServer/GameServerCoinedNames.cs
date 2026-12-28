// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Names the server coins and stores in English, in the language of the player they are sent to (#4732): a base nobody
/// renamed ("Marcel's Base") and the wreck on a planet ("Wreck of the SC-123"). The stored text stays as it is, because
/// saves and other rules read it. A cruiser's wreck in space has <c>CruiserWreckNameFor</c>, a ruined settlement
/// <c>SettlementNameFor</c>; the names of living settlements are proper names and stay.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>A base's name as <paramref name="locale"/> reads it. A name the owner typed comes back unchanged.</summary>
    private string BaseNameFor(ServerBase b, string locale) => BaseNameFor(b.Name, b.OwnerId, locale);

    /// <summary>The same for a stored name and its owner. Only the owner's own name makes it a default name: "Dragon's Base",
    /// typed by somebody else, stays as it is.</summary>
    private string BaseNameFor(string stored, string ownerId, string locale)
        => CoinedNames.OwnerOfDefaultBase(stored) is { } owner
            && (stored == CoinedNames.DefaultBase(ownerId) || stored == CoinedNames.DefaultBase(NameOf(ownerId)))
                ? Localize(locale, CoinedNames.BaseKey).Replace("{name}", owner)
                : stored;

    /// <summary>The same for a place name kept without its owner (where an acquaintance lives, the home spawn): the receiver's
    /// own base, or the base that has this name today. Any other text comes back as stored.</summary>
    private string PlaceNameFor(PlayerSession receiver, string? stored)
    {
        if (CoinedNames.OwnerOfDefaultBase(stored) is null)
        {
            return stored ?? string.Empty;
        }

        string own = BaseNameFor(stored!, receiver.State.PlayerId, receiver.Locale);
        return own != stored ? own
            : _bases.Where(b => b.Name == stored).Select(b => BaseNameFor(b, receiver.Locale)).FirstOrDefault(n => n != stored) ?? stored!;
    }

    /// <summary>The name of a wreck on a planet as <paramref name="locale"/> reads it.</summary>
    private string WreckNameFor(string stored, string locale)
        => CoinedNames.SplitWreck(stored) is { } wreck ? Localize(locale, wreck.Key).Replace("{id}", wreck.Id) : stored;

    /// <summary>A station's name for a player: a cruiser's wreck in their language, every other station by its own name.</summary>
    private string StationNameFor(PlayerSession receiver, BoardableStation station)
        => CruiserWreckNameFor(receiver, station.Id, station.Name);

    /// <summary>Where something was found, for a player: a cruiser's wreck in their language, every other body as stored.</summary>
    private string SiteNameFor(PlayerSession receiver, Shared.State.ScanSite? site)
        => site is null ? string.Empty : CruiserWreckNameFor(receiver, site.BodyId, site.BodyName);

    /// <summary>The name in a Codex entry: the place entry of a cruiser's wreck in the player's language, else as stored.</summary>
    private string LedgerNameFor(PlayerSession receiver, string ledgerKey, string stored)
        => ledgerKey.StartsWith(PlaceLedgerPrefix, StringComparison.Ordinal)
            ? CruiserWreckNameFor(receiver, ledgerKey.Substring(PlaceLedgerPrefix.Length), stored)
            : stored;
}
