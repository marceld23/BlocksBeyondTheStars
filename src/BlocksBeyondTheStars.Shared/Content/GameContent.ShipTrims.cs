// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The hull trims (#4762, <c>data/ship_trims/&lt;key&gt;.json</c>, <see cref="ShipTrim"/>) and their checks: a trim that
/// no longer fits its layout would change a hull in the wrong place, so the load names every such cell.</summary>
public sealed partial class GameContent
{
    /// <summary>The key of the box ship's trim: the start ship has no layout file. In a content that gives it one, that trim
    /// belongs to no hull and rests.</summary>
    public const string StarterTrimKey = "starter";

    private Dictionary<string, ShipTrim> _shipTrims = new();

    /// <summary>Every loaded trim by its hull's key.</summary>
    public IReadOnlyDictionary<string, ShipTrim> ShipTrims => _shipTrims;

    /// <summary>The trim of a hull (a ship type's key, <see cref="StarterTrimKey"/>, or the key of a layout that is no ship
    /// type); null when it has none.</summary>
    public ShipTrim? GetShipTrim(string? key)
        => !string.IsNullOrEmpty(key) && _shipTrims.TryGetValue(key!, out var trim) && !RestingStarterTrim(key!) ? trim : null;

    private bool RestingStarterTrim(string key)
        => key == StarterTrimKey && _ships.TryGetValue(key, out var ship) && !string.IsNullOrEmpty(ship.Layout);

    /// <summary>Replaces the hull trims (null = none).</summary>
    public void SetShipTrims(IEnumerable<ShipTrim>? trims)
        => _shipTrims = (trims ?? Enumerable.Empty<ShipTrim>()).ToDictionary(t => t.Key);

    /// <summary>#427: authored voxel ship layouts: a typo in a cell id once became hull silently (`?? iron_wall`), so it is
    /// named here.</summary>
    private void ValidateShipLayouts(List<string> problems)
    {
        foreach (var layout in _shipLayouts.Values)
        {
            foreach (var cell in layout.Cells)
            {
                if (!IsKnownLayoutCell(cell)) // the same check drops a user ship's unknown cell (#3520)
                {
                    problems.Add($"Ship layout '{layout.Key}' cell ({cell.X},{cell.Y},{cell.Z}) references unknown block or element '{cell.Id}'.");
                }
            }
        }
    }

    private void ValidateShipTrims(List<string> problems)
    {
        foreach (var trim in _shipTrims.Values)
        {
            string ctx = $"Ship trim '{trim.Key}'";
            var layout = trim.Key == StarterTrimKey ? null : TrimmedLayout(trim.Key);
            if (layout == null && trim.Key != StarterTrimKey)
            {
                problems.Add($"{ctx}: no ship type or ship layout of that key has a layout.");
                continue;
            }

            var seen = new HashSet<(int X, int Y, int Z)>();
            var hull = layout == null ? null : new TrimHull(layout);
            foreach (var cell in trim.Cells)
            {
                string at = $"{ctx} cell ({cell.X},{cell.Y},{cell.Z})";
                if (!seen.Add((cell.X, cell.Y, cell.Z)))
                {
                    problems.Add($"{at} is listed twice.");
                }

                ValidateTrimLook(problems, at, cell);
                if (hull != null && hull.Problem(cell) is { } misfit)
                {
                    problems.Add($"{at} {misfit}.");
                }
            }
        }
    }

    /// <summary>The layout a trim key names: the ship type's own, else the layout of that key.</summary>
    private ShipLayout? TrimmedLayout(string key)
        => _ships.TryGetValue(key, out var ship) && !string.IsNullOrEmpty(ship.Layout)
            ? _shipLayouts.GetValueOrDefault(ship.Layout!)
            : _shipLayouts.GetValueOrDefault(key);

    private void ValidateTrimLook(List<string> problems, string at, ShipTrimCell cell)
    {
        if (cell.Block != null && !_blocks.ContainsKey(cell.Block))
        {
            problems.Add($"{at} names the unknown block '{cell.Block}'.");
        }

        if (cell.Form is { } form && ((form != 0 && !ShapeCode.IsBuiltIn(form)) || cell.Yaw is < 0 or > 3 || !ShapeCode.IsValidUpFace(cell.Up)))
        {
            problems.Add($"{at} has an unknown form or turn ({form}, yaw {cell.Yaw}, up {cell.Up}).");
        }

        if (cell.Part && (cell.Block == null || cell.Form is null or 0))
        {
            problems.Add($"{at} is a part and needs a block and a form.");
        }

        if (!cell.Part && cell.Block == null && cell.Form == null && cell.Tint == null && cell.Glow == null)
        {
            problems.Add($"{at} changes nothing.");
        }
    }

    /// <summary>What a trim is checked against: the layout's cells, its floor and its extent.</summary>
    private sealed class TrimHull
    {
        private readonly Dictionary<(int X, int Y, int Z), ShipLayoutCell> _cells = new();
        private readonly HashSet<(int X, int Z)> _floor = new();
        private readonly (int X, int Y, int Z) _min;
        private readonly (int X, int Y, int Z) _max;

        public TrimHull(ShipLayout layout)
        {
            foreach (var c in layout.Cells)
            {
                _cells[(c.X, c.Y, c.Z)] = c;
                if ((c.Y == 0 || c.Y == layout.Height) && c.X >= 0 && c.X < layout.Width && c.Z >= 0 && c.Z < layout.Length)
                {
                    _floor.Add((c.X, c.Z));
                }
            }

            if (layout.Cells.Count > 0)
            {
                _min = (layout.Cells.Min(c => c.X), layout.Cells.Min(c => c.Y), layout.Cells.Min(c => c.Z));
                _max = (layout.Cells.Max(c => c.X), layout.Cells.Max(c => c.Y), layout.Cells.Max(c => c.Z));
            }
        }

        public string? Problem(ShipTrimCell cell)
        {
            var p = (cell.X, cell.Y, cell.Z);
            bool floor = cell.Y == 0 && _floor.Contains((cell.X, cell.Z));
            if (!cell.Part)
            {
                bool open = _cells.TryGetValue(p, out var c) && c.Id is "hatch" or "door_slide" or "door_hinge" or "door_energy";
                return (c == null && !floor) || (open && !floor) ? "is no cell of the hull"
                    : c != null && c.Kind == "station" ? "is a station"
                    : null;
            }

            return _cells.ContainsKey(p) || floor ? "is a part on a cell the hull already uses"
                : cell.X < _min.X || cell.Y < _min.Y || cell.Z < _min.Z || cell.X > _max.X || cell.Y > _max.Y || cell.Z > _max.Z
                    ? "is a part outside the hull's extent"
                    : null;
        }
    }
}
