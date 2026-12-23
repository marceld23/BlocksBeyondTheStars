// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Blocks a player switches by hand from one twin to another: a holo computer's next display (#4583) and the lamps of a light
/// switch (#4587). The new twin keeps the cell's form and front, its dye and its glow, and — unlike a Crystal Net's swap
/// aboard, which its net re-applies — it is saved with the world or the ship it stands in.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Swaps cells of the current frame (the world, or a parked ship's hull) for their twins.</summary>
    private void SwapTwinCells(IReadOnlyList<(Vector3i Cell, BlockDefinition Twin)> swaps)
    {
        if (swaps.Count == 0)
        {
            return;
        }

        if (_crystalFrame is { } ship)
        {
            SwapHullTwins(ship, swaps);
            return;
        }

        foreach (var (cell, twin) in swaps)
        {
            var (tint, glow) = _world.GetModifier(cell);
            CrystalWriteCell(cell, twin.NumericId, tint, glow, _world.GetShape(cell));
        }
    }

    /// <summary>
    /// The swap aboard. An authored ship keeps it as a cell edit, like everything its owner builds in. A self-built ship
    /// keeps its design in its cell blob (<see cref="ShipState.BuiltCells"/>), so the twin goes there — an edit row on such a
    /// cell would bring the block back after it was mined. Where that ship already has an edit row for the cell (a repair
    /// writes one), the row is kept in step, because it lies over the blob when the hull is built again.
    /// </summary>
    private void SwapHullTwins(CrystalShipFrame frame, IReadOnlyList<(Vector3i Cell, BlockDefinition Twin)> swaps)
    {
        var s = frame.Rec.Structure;
        ShipState? selfBuilt = FindSessionByPlayerId(frame.OwnerId) is { } owner
            && owner.Ships.TryGetValue(owner.ActiveShipId, out var ship) && ship.IsCustom ? ship : null;
        if (selfBuilt is null)
        {
            foreach (var (cell, twin) in swaps)
            {
                var look = HullCellLook.Of(s, cell);
                SetStructureCell(s, cell, twin.NumericId, look.Shape, look.Tint, look.Glow);
            }

            return;
        }

        var looks = new Dictionary<Vector3i, HullCellLook>();
        var design = ParseCustomCells(selfBuilt.BuiltCells, looks);
        var rows = _repo.LoadStructureEdits(StructureEditStoreId(s)).Select(e => e.WorldPosition).ToHashSet();
        bool designChanged = false;
        foreach (var (cell, twin) in swaps)
        {
            bool inDesign = design.ContainsKey(cell);
            if (inDesign)
            {
                design[cell] = twin.NumericId;
                designChanged = true;
            }

            var look = HullCellLook.Of(s, cell);
            if (!inDesign || rows.Contains(cell))
            {
                SetStructureCell(s, cell, twin.NumericId, look.Shape, look.Tint, look.Glow);
            }
            else
            {
                s.Set(cell, twin.NumericId, look.Tint, look.Glow, look.Shape);
                BroadcastToWorld(HullCellChanged(s, cell, twin.NumericId.Value));
            }
        }

        if (designChanged)
        {
            selfBuilt.BuiltCells = SerializeCustomCells(design, looks);
            PersistFleet(FindSessionByPlayerId(frame.OwnerId)!);
        }
    }

    // ---------------------------------------------------------------------------------- the holo computer (#4583)

    /// <summary>The use key at a holo computer of the world: the next display. Anybody in reach may, as with a door — a
    /// display is a picture, and pressing on brings every picture back.</summary>
    private void UseHoloComputer(PlayerSession session, Vector3i cell)
    {
        if (HoloComputer.NextKey(_content.BlockById(CrystalReadBlock(cell))?.Key) is { } next && _content.GetBlock(next) is { } twin)
        {
            SwapTwinCells(new[] { (cell, twin) });
        }
    }

    /// <summary>The use key at a block built into a parked ship (the intent names the ship, the cell is ship-local): the holo
    /// computer is the one block that has a use there.</summary>
    private void HandleUseHullBlock(PlayerSession session, UseBlockIntent intent)
    {
        if (FrameByTag(intent.Frame) is not { } ship)
        {
            return;
        }

        InCrystalFrame(ship, () =>
        {
            var cell = new Vector3i(intent.X, intent.Y, intent.Z);
            if (WrapDistSq(session.State.Position, CrystalWorldCentre(cell)) <= (double)BlockUseReach * BlockUseReach)
            {
                UseHoloComputer(session, cell);
            }
        });
    }
}
