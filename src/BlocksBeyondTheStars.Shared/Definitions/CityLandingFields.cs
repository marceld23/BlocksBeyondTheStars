// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The landing fields of a city's spaceport (terrain generation 51, #4190, #4191 — docs/developer/CITY_SERVICES.md). A
/// spaceport module marks the centre of each of its fields with a <see cref="Marker"/>; the server turns every marker of an
/// inhabited city into a public landing pad of the same square as a base landing pad
/// (<see cref="BasePadRules.HalfSize"/>), so every ship fits and the landing code needs no case of its own.
/// </summary>
public static class CityLandingFields
{
    /// <summary>The module marker at a field's centre, one block above the field's floor.</summary>
    public const string Marker = "landing_field";

    /// <summary>The fields of one spaceport (two rows of three).</summary>
    public const int PerSpaceport = 6;

    /// <summary>A field's edge length in blocks — a base landing pad's square.</summary>
    public const int Size = BasePadRules.Size;

    /// <summary>The prefix of a found spaceport's key in a player's discovered places (<see cref="KeyOf"/>).</summary>
    public const string KeyPrefix = "port|";

    /// <summary>The key a player keeps for a spaceport they have been to: the body and the city's box corner.</summary>
    public static string KeyOf(string body, int cornerX, int cornerZ)
        => KeyPrefix + body + "|" + cornerX.ToString(System.Globalization.CultureInfo.InvariantCulture)
           + "|" + cornerZ.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
