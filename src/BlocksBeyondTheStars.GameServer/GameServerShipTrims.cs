// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The trim of the ready-made hulls in the server (#4762, docs/developer/SHIP_TRIMS.md): which trim a hull gets,
/// what its owner has in the way, and who hears about a cell that gives way. The rules are <see cref="ShipTrimOverlay"/>'s.</summary>
public sealed partial class GameServer
{
    /// <summary>Test hook: carves a player's lost ship, as the loss itself does.</summary>
    internal void WreckShipHullForTest(string ownerId) => WreckShipHull(ownerId);

    /// <summary>The key of a design's trim: the ship type's, or the box ship's for a design without a layout.</summary>
    private static string TrimKeyOf(ShipDefinition? design)
        => string.IsNullOrEmpty(design?.Key) ? Shared.Content.GameContent.StarterTrimKey : design!.Key;

    /// <summary>Lays the design's trim over a freshly built plain hull. The served player's own ship, and the design their
    /// repair compares it with, respect what the owner built and hung; every other hull shows the whole trim.</summary>
    private void LayShipTrim(SpaceStructure s, ShipDefinition? design)
    {
        if (_content.GetShipTrim(TrimKeyOf(design)) is not { } trim)
        {
            return;
        }

        bool own = s.OwnerId.Length > 0 && design is not null && design.Key == _ship.ShipType;
        ShipTrimOverlay.Lay(s, trim, _content, own ? OwnerCellsOf(s) : null);
    }

    private ShipOwnerCells OwnerCellsOf(SpaceStructure s)
    {
        var owner = new ShipOwnerCells();
        string store = StructureEditStoreId(s);
        foreach (var edit in _repo.LoadStructureEdits(store))
        {
            var pos = edit.WorldPosition;
            if (HullHatches.IsRecord(pos))
            {
                continue;
            }

            if (edit.Block == BlockId.AirValue)
            {
                owner.Rows[pos] = default;
                continue;
            }

            owner.Rows[pos] = new HullLook(edit.Block, edit.Tint, edit.Glow, edit.Shape);
            if (_content.BlockById(new BlockId(edit.Block)) is { } def && DoorBlocks.IsDoorBlock(def.Key))
            {
                owner.Rows[pos] = default; // a doorway: the cell is empty, the door hangs in it
                for (int dy = 0; dy <= 2; dy++)
                {
                    owner.DoorCells.Add(new Vector3i(pos.X, pos.Y + dy, pos.Z));
                }
            }
        }

        var board = new PosterBoard();
        foreach (var (backing, front) in _repo.ListPosters(store).Where(IsLoadablePoster).SelectMany(p => PosterCellsOf(board, p)))
        {
            owner.PosterWalls.Add(backing);
            owner.PosterFronts.Add(front);
        }

        return owner;
    }

    /// <summary>The owner hung a door: the trim gives way along its three cells. The parked ship's viewers are told here; a
    /// hull out in space is sent whole by the caller.</summary>
    private void GiveShipTrimWayToDoor(SpaceStructure s, Vector3i door)
    {
        for (int dy = 0; dy <= 2; dy++)
        {
            GiveShipTrimWay(s, new Vector3i(door.X, door.Y + dy, door.Z), instance: null);
        }
    }

    /// <summary>The owner built into a cell of their ship or emptied it: the trim gives way, and everybody who sees the ship
    /// is told. A no-op for a hull without a trim.</summary>
    private void GiveShipTrimWay(SpaceStructure s, Vector3i edited, SpaceInstance? instance)
        => TellShipTrim(s, s.Trim?.GiveWay(s, edited), instance);

    /// <summary>After a repair: the small parts on the plates that stand again.</summary>
    private void PutShipPartsBack(SpaceStructure s, SpaceInstance? instance)
        => TellShipTrim(s, s.Trim?.PutPartsBack(s, () => OwnerCellsOf(s)), instance);

    /// <summary>Whether the owner may build into this cell: it is empty, or only a small part of the trim is in it.</summary>
    private static bool IsFreeShipCell(SpaceStructure s, Vector3i cell) => s.Get(cell).IsAir || s.Trim?.HoldsPart(s, cell) == true;

    private void TellShipTrim(SpaceStructure s, List<Vector3i>? cells, SpaceInstance? instance)
    {
        foreach (var cell in cells ?? new List<Vector3i>())
        {
            var look = s.LookAt(cell);
            var msg = new StructureBlockChanged
            {
                StructureId = s.Id,
                X = cell.X,
                Y = cell.Y,
                Z = cell.Z,
                Block = look.Block,
                Tint = look.Tint,
                Glow = look.Glow,
                Shape = look.Shape,
            };
            if (instance != null)
            {
                BroadcastToInstance(instance, msg);
            }
            else
            {
                BroadcastToWorld(msg);
            }
        }
    }
}
