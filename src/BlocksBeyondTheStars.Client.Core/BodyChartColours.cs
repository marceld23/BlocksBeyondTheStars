// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>
/// The colours the system charts paint a hand-made system's bodies in (#4726): the real ones of Sol. A rolled planet type keeps
/// the colour the charts derive from its name. Worlds wrapped in cloud take the <c>cloudColor</c> of their type, which is what
/// they show in the flight view; no single field of a planet type says what the others look like from afar, hence this table.
/// </summary>
public static class BodyChartColours
{
    private static readonly Dictionary<string, int> ByType = new(StringComparer.Ordinal)
    {
        ["sol_mercury"] = 0x9A8C82,
        ["sol_venus"] = 0xE8C870,
        ["sol_earth"] = 0x3F8AE6,
        ["sol_moon"] = 0xBDBDC0,
        ["sol_mars"] = 0xD2502C,
        ["sol_phobos"] = 0x8A7A6C,
        ["sol_deimos"] = 0xA39280,
        ["sol_vesta"] = 0xB2B0AA,
        ["sol_ceres"] = 0x85868C,
        ["sol_jupiter"] = 0xD8B48A,
        ["sol_io"] = 0xE8D64E,
        ["sol_europa"] = 0xDCD2C2,
        ["sol_ganymede"] = 0x9E9284,
        ["sol_callisto"] = 0x766C64,
        ["sol_saturn"] = 0xE6D29A,
        ["sol_titan"] = 0xD0903E,
        ["sol_uranus"] = 0xAEE6E8,
        ["sol_neptune"] = 0x3F5ED9,
        ["sol_triton"] = 0xD8C4C0,
        ["sol_pluto"] = 0xCBAA8C,
        ["sol_charon"] = 0x8E8C90,
    };

    /// <summary>The body's own colour as 0xRRGGBB; false = the charts' colour for its type stands.</summary>
    public static bool TryGet(string? planetType, out int rgb)
    {
        rgb = 0;
        return planetType != null && ByType.TryGetValue(planetType, out rgb);
    }
}
