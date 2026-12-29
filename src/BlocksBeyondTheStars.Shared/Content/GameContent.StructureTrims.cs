// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The hand lists of the refined structures (#4806, <c>data/structure_trims/&lt;template key&gt;.json</c>,
/// <see cref="StructureTrim"/>) and their checks.</summary>
public sealed partial class GameContent
{
    private Dictionary<string, StructureTrim> _structureTrims = new();

    /// <summary>Every loaded hand list by its template's key.</summary>
    public IReadOnlyDictionary<string, StructureTrim> StructureTrims => _structureTrims;

    /// <summary>The hand list of a template; null when it has none.</summary>
    public StructureTrim? GetStructureTrim(string? key)
        => !string.IsNullOrEmpty(key) && _structureTrims.TryGetValue(key!, out var trim) ? trim : null;

    /// <summary>Replaces the hand lists (null = none).</summary>
    public void SetStructureTrims(IEnumerable<StructureTrim>? trims)
        => _structureTrims = (trims ?? Enumerable.Empty<StructureTrim>()).ToDictionary(t => t.Key);

    private void ValidateStructureTrims(List<string> problems)
    {
        if (_structureTrims.Count == 0)
        {
            return;
        }

        var templates = new Dictionary<string, StructureTemplate>();
        foreach (var t in SettlementTemplates.Concat(StationTemplates).Concat(Landmarks).Concat(CivilizationTemplates).Concat(SpsTowers))
        {
            templates[t.Key] = t;
        }

        foreach (var trim in _structureTrims.Values)
        {
            string ctx = $"Structure trim '{trim.Key}'";
            if (!templates.TryGetValue(trim.Key, out var template))
            {
                problems.Add($"{ctx}: no structure template of that key.");
                continue;
            }

            if (trim.Cells.Count > StructureTrim.MaxCells)
            {
                problems.Add($"{ctx} has {trim.Cells.Count} cells, at most {StructureTrim.MaxCells} are allowed.");
            }

            problems.AddRange(trim.Joints.Where(j => !StructureTrim.SideNames.Contains(j)).Select(j => $"{ctx} names the unknown side '{j}'."));
            problems.AddRange(trim.Masks.Where(m => m.Count != 6).Select(_ => $"{ctx} has a mask that is not six numbers."));
            var seen = new HashSet<(int X, int Y, int Z)>();
            foreach (var cell in trim.Cells)
            {
                string at = $"{ctx} cell ({cell.X},{cell.Y},{cell.Z})";
                if (!seen.Add((cell.X, cell.Y, cell.Z)))
                {
                    problems.Add($"{at} is listed twice.");
                }

                ValidateStructureTrimCell(problems, at, cell, template);
            }
        }
    }

    private void ValidateStructureTrimCell(List<string> problems, string at, StructureTrimCell cell, StructureTemplate t)
    {
        if (cell.X < 0 || cell.Y < 0 || cell.Z < 0 || cell.X >= t.Width || cell.Y >= t.Height || cell.Z >= t.Length)
        {
            problems.Add($"{at} lies outside the template's {t.Width} x {t.Height} x {t.Length}.");
        }

        bool added = cell.Expect == StructureTrim.FreeCell;
        foreach (string? key in new[] { added ? null : cell.Expect, cell.Block })
        {
            // A template's cell may hold a wildcard (@wall), but a list names what stands in the finished building.
            if (!string.IsNullOrEmpty(key) && !_blocks.ContainsKey(key!))
            {
                problems.Add($"{at} names the unknown block '{key}'.");
            }
        }

        if ((cell.Form != 0 && !ShapeCode.IsBuiltIn(cell.Form)) || cell.Yaw is < 0 or > 3 || !ShapeCode.IsValidUpFace(cell.Up))
        {
            problems.Add($"{at} has an unknown form or turn ({cell.Form}, yaw {cell.Yaw}, up {cell.Up}).");
        }

        if (added && (string.IsNullOrEmpty(cell.Block) || cell.Form == 0))
        {
            problems.Add($"{at} is an added part and needs a block and a form.");
        }
    }
}
