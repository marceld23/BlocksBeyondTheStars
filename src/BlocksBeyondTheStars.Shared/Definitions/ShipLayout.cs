// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// A voxel ship blueprint produced by the in-game ship editor (see docs/developer/SHIP_TYPE_EDITOR.md),
/// loaded from <c>data/ship_layouts/&lt;key&gt;.json</c>. A <see cref="ShipDefinition"/> may reference one
/// via <see cref="ShipDefinition.Layout"/>; when present the server stamps this exact design (hull,
/// viewports, stations, hatch, lights, engine) instead of the parametric box.
/// </summary>
public sealed class ShipLayout
{
    /// <summary>Set from the file name on load (matches the ship's <c>Layout</c> reference).</summary>
    public string Key { get; set; } = string.Empty;

    public int Width { get; set; }
    public int Height { get; set; }
    public int Length { get; set; }

    public List<ShipLayoutCell> Cells { get; set; } = new();

    /// <summary>#4433: whether the built ship gets the room accents — a 3 × 3 pad of an accent block in the floor under
    /// each station tile. Default true (every layout from the ship editor). A layout that authors its own deck (the two
    /// Guardian hulls: a dyed deck with cable trays, and stations stacked up a wall) switches them off with
    /// <c>"roomAccents": false</c>.</summary>
    public bool RoomAccents { get; set; } = true;

    /// <summary>
    /// The ship editor's build room (#1397): <see cref="EditorRoomWidth"/> × <see cref="EditorRoomHeight"/> ×
    /// <see cref="EditorRoomLength"/> room cells, with the layout's interior origin (0,0,0) placed at
    /// (<see cref="EditorOriginX"/>, 0, <see cref="EditorOriginZ"/>) so exterior cells at negative x/z (wings,
    /// engines, nav lights) have room. Every shipped layout must fit — <see cref="FitsEditorRoom"/> is the
    /// guard the content test runs, so a layout the editor could not load again never ships.
    /// </summary>
    public const int EditorOriginX = 8, EditorOriginZ = 8;
    public const int EditorRoomWidth = 48, EditorRoomHeight = 32, EditorRoomLength = 48;

    /// <summary>True when a layout cell lands inside the editor's build room after the origin shift.</summary>
    public static bool FitsEditorRoom(int x, int y, int z)
        => x + EditorOriginX >= 0 && x + EditorOriginX < EditorRoomWidth
        && y >= 0 && y < EditorRoomHeight
        && z + EditorOriginZ >= 0 && z + EditorOriginZ < EditorRoomLength;
}

/// <summary>One placed cell: position + what it is (a block, a station marker, or a special element).</summary>
public sealed class ShipLayoutCell
{
    /// <summary>The non-block ids a layout cell may carry (kind "block"/"element"): the ship editor's special
    /// palette entries the server stamps as something other than a plain content block. Anything else must be a
    /// real block key — <c>GameContent.Validate</c> fails the load on an unknown id (#427) instead of the server
    /// silently stamping hull there.</summary>
    private static readonly HashSet<string> ElementIds = new(System.StringComparer.Ordinal)
    {
        "hatch", "door_slide", "door_hinge", "door_energy", "glass", "light", "headlight", "light_red", "light_green", "engine",
    };

    /// <summary>True for a special (non-block) palette id — see <see cref="ElementIds"/>.</summary>
    public static bool IsElementId(string? id) => !string.IsNullOrEmpty(id) && ElementIds.Contains(id!);

    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }

    /// <summary>"block", "station" or "element".</summary>
    public string Kind { get; set; } = "block";

    /// <summary>The palette id: a block key (iron_wall/glass), a station type (cockpit/medbay/…) or an
    /// element (hatch/light/engine).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Per-cell dye colour (0xRRGGBB; 0 = none). Applied to tintable blocks like in-game dye.</summary>
    public int Tint { get; set; }

    /// <summary>Per-cell glow colour (0xRRGGBB; 0 = none) — the coloured-light blocks.</summary>
    public int Glow { get; set; }

    /// <summary>Packed shape + orientation (<c>ShapeCode.Pack(shape, facing)</c>; 0 = plain cube).</summary>
    public int Shape { get; set; }
}
