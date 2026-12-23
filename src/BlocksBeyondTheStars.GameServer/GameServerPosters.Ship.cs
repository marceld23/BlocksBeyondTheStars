// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Posters aboard the own ship (#4142), modelled on the Crystal Net's ship frame (<c>GameServerCrystalShips.cs</c>). A ship
/// is a structure OBJECT parked at an origin, not cells of the world grid, so its posters live in ship-LOCAL cells and are
/// stored under the ship's store id (<c>ship:&lt;pid&gt;</c> / <c>ship:&lt;pid&gt;#&lt;shipId&gt;</c>) — they travel with the
/// ship. Each parked own ship (landed, or the walkable interior out in space) gets a board when it is parked and loses it
/// when it leaves; the wire names the ship's structure id as the frame, and the client hangs the pictures under the
/// ship's root.
/// <para>Only the owner hangs and takes down (the ship's own edit rule; a visiting guest is refused at the guest gate and
/// here). A wall cell removed or a front cell filled on foot hands the poster back to the owner; a wall gone any other
/// way (combat damage, a repair, a redesign) is noticed when the ship is next parked, and the poster is pruned.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Posters one ship holds at most.</summary>
    internal const int MaxPostersPerShip = 16;

    /// <summary>One parked own ship's posters: the ship, its owner, its store id (persistence) and its structure id (the
    /// wire), and the world it is parked on.</summary>
    internal sealed class ShipPosterFrame
    {
        public string OwnerId = string.Empty;
        public string StoreId = string.Empty;
        public string StructureId = string.Empty;
        public LandedShip Rec = null!;
        public LoadedWorld World = null!;
        public PosterBoard Board { get; } = new();
    }

    /// <summary>A ship-local cell as a world cell (the ship's origin added, wrapped).</summary>
    private Vector3i ShipCellToWorld(LandedShip rec, Vector3i local)
        => new(WorldConstants.WrapX(rec.Origin.X + local.X, _world.Circumference), rec.Origin.Y + local.Y, rec.Origin.Z + local.Z);

    // ------------------------------------------------------------------------------------------------------
    // Life cycle: a board comes with the parked ship and goes with it
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A player's own ship was parked on the active world (landing, joining, stepping inside in space,
    /// commissioning): its posters come back from their rows, and every client of the world gets the list right after the
    /// ship. With <paramref name="prune"/> a poster whose wall or front no longer fits the ship's cells is dropped for good
    /// (nothing is returned — the wall went in a fight or a redesign, not by the owner's hand; a screen likewise). An item
    /// frame is the exception (#4338): it holds a real item, so the frame and the item go back to the owner — online into
    /// the inventory, offline at the next login (<see cref="ReturnItemFrameToOwner"/>).</summary>
    private void LoadShipPosters(string ownerId, LandedShip rec, bool prune)
    {
        if (ownerId.Length == 0 || IsConstructionKey(ownerId) || ownerId.StartsWith("npc:", StringComparison.Ordinal))
        {
            return;
        }

        var frame = new ShipPosterFrame
        {
            OwnerId = ownerId,
            StoreId = StructureEditStoreId(rec.Structure),
            StructureId = rec.Structure.Id,
            Rec = rec,
            World = _worlds.Active,
        };
        foreach (var row in _repo.ListPosters(frame.StoreId))
        {
            frame.Board.NextId = Math.Max(frame.Board.NextId, row.Id + 1);
            if (!IsLoadablePoster(row))
            {
                continue;
            }

            var cells = PosterCellsOf(frame.Board, row);
            if (prune && (!ShipPosterCellsFit(rec, cells) || PosterFaceTaken(frame.Board, cells, row.Face)))
            {
                if (row.Kind == PosterKinds.ItemFrame)
                {
                    row.OwnerId = string.IsNullOrEmpty(row.OwnerId) ? ownerId : row.OwnerId;
                    ReturnItemFrameToOwner(row, fallback: null); // kept for the owner before the row goes
                }

                _repo.DeletePoster(frame.StoreId, row.Id);
                continue;
            }

            AddToBoard(frame.Board, row);
        }

        _worlds.Active.Posters.Ships[ownerId] = frame;
        QueueShipPostersToWorld(ownerId);
    }

    /// <summary>A player's ship left the active world (launch, logout, a ship switch): its board goes, and the clients drop
    /// its pictures. The rows stay under the ship's store id.</summary>
    private void DropShipPosters(string ownerId)
    {
        var world = _worlds.Active;
        if (!world.Posters.Ships.Remove(ownerId, out var frame))
        {
            return;
        }

        var empty = new PosterList { Frame = frame.StructureId, Reset = true, Final = true };
        foreach (var session in _sessions.Values)
        {
            if (session.Joined && session.CurrentLocationId == world.LocationId)
            {
                session.Throttles.PosterPages.RemoveAll(p => p.Frame == frame.StructureId);
                Send(session, empty);
            }
        }
    }

    /// <summary>A parked ship's posters for one client — sent wherever the ship itself is sent (<c>SendLandedShips</c>).</summary>
    private void QueueShipPosters(PlayerSession session, string ownerId)
    {
        if (_worlds.Active.Posters.Ships.TryGetValue(ownerId, out var frame) && frame.Rec.Placed)
        {
            QueuePosterPages(session, frame.StructureId, PosterPagesOf(frame.StructureId, frame.Board));
        }
    }

    /// <summary>A parked ship's posters for every client of the active world — after the ship was broadcast.</summary>
    private void QueueShipPostersToWorld(string ownerId)
    {
        foreach (var session in JoinedInActiveWorld().ToList())
        {
            QueueShipPosters(session, ownerId);
        }
    }

    // ------------------------------------------------------------------------------------------------------
    // The ship's cells
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A ship cell a poster can lie on: a solid full cube, not a door.</summary>
    private bool IsShipPosterWall(LandedShip rec, Vector3i local)
    {
        var id = rec.Structure.Get(local);
        int shape = rec.Structure.Shapes.TryGetValue(local, out int s) ? s : 0;
        return !id.IsAir
               && _content.BlockById(id) is { Solid: true } def
               && !DoorBlocks.IsDoorBlock(def.Key)
               && ShapeCode.IsCube(shape);
    }

    /// <summary>Room in front of a ship poster: an air cell of the ship that no door hangs in.</summary>
    private static bool IsShipPosterFrontOpen(LandedShip rec, Vector3i local)
        => rec.Structure.Get(local).IsAir
           && PlacedDoorCovering(rec.Structure, local) is null
           && !DoorOpeningCells(rec.Structure).Contains(local);

    private bool ShipPosterCellsFit(LandedShip rec, List<(Vector3i Backing, Vector3i Front)> cells)
        => cells.TrueForAll(c => IsShipPosterWall(rec, c.Backing) && IsShipPosterFrontOpen(rec, c.Front));

    /// <summary>The board of the player's OWN ship parked on the active world, when the client named it — or null (a
    /// guest naming the host's ship, a keel site, a ship that is not parked here).</summary>
    private ShipPosterFrame? OwnShipPosterFrame(PlayerSession session, string structureId)
    {
        string ownerId = session.State.PlayerId;
        var world = _worlds.Active;
        if (!world.LandedShips.TryGetValue(ownerId, out var rec) || !rec.Placed || rec.Structure.Id != structureId)
        {
            return null;
        }

        return world.Posters.Ships.TryGetValue(ownerId, out var frame) && ReferenceEquals(frame.Rec, rec) ? frame : null;
    }

    // ------------------------------------------------------------------------------------------------------
    // Hanging and taking down aboard
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A poster aboard the own parked ship (the rule, payload and pace were checked by the caller).</summary>
    private void HandlePlaceShipPoster(PlayerSession session, PlacePosterIntent intent)
    {
        if (OwnShipPosterFrame(session, intent.Frame) is not { } frame)
        {
            Reject(session, "poster", "@srv.poster.not_your_ship");
            return;
        }

        var anchor = new Vector3i(intent.X, intent.Y, intent.Z);
        var cells = PosterCellsOf(frame.Board, anchor, intent.Face, intent.W, intent.H);
        if (ShipPosterRefusal(session, frame, cells, intent.Face) is { } refusal)
        {
            Reject(session, "poster", refusal);
            return;
        }

        if (!TryTakeBoardItem(session, PosterKinds.Picture, PhotoFrameStyles.Normalize(intent.Style)))
        {
            return;
        }

        var poster = NewPoster(session, frame.Board, frame.StoreId, anchor, intent);
        _repo.SavePoster(poster);
        AddToBoard(frame.Board, poster);
        session.Throttles.NextPosterAt = _uptime + PosterPlaceCooldownSeconds;
        SendInventoryIfCharged(session);
        SendPosterDelta(frame.World, frame.StructureId, frame.Board, new PosterAdded { Frame = frame.StructureId, Poster = ToNetPoster(poster) });
    }

    private string? ShipPosterRefusal(PlayerSession session, ShipPosterFrame frame, List<(Vector3i Backing, Vector3i Front)> cells, int face)
    {
        if (!cells.Exists(c => WithinReach(session.State, ShipCellToWorld(frame.Rec, c.Backing))))
        {
            return "@srv.poster.out_of_reach";
        }

        if (!cells.TrueForAll(c => IsShipPosterWall(frame.Rec, c.Backing)))
        {
            return "@srv.poster.no_wall";
        }

        if (!cells.TrueForAll(c => IsShipPosterFrontOpen(frame.Rec, c.Front)))
        {
            return "@srv.poster.blocked";
        }

        if (PosterFaceTaken(frame.Board, cells, face))
        {
            return "@srv.poster.occupied";
        }

        return CountPictures(frame.Board) >= MaxPostersPerShip ? "@srv.poster.cap" : null; // photo screens count too (#4337)
    }

    private void HandleRemoveShipPoster(PlayerSession session, RemovePosterIntent intent)
    {
        if (OwnShipPosterFrame(session, intent.Frame) is not { } frame)
        {
            Reject(session, "poster", "@srv.poster.not_your_ship");
            return;
        }

        if (!frame.Board.ById.TryGetValue(intent.Id, out var poster))
        {
            Reject(session, "poster", "@srv.poster.gone");
            return;
        }

        if (!PosterCellsOf(frame.Board, poster).Exists(c => WithinReach(session.State, ShipCellToWorld(frame.Rec, c.Backing))))
        {
            Reject(session, BoardCategory(poster.Kind), BoardKey(poster.Kind, "out_of_reach"));
            return;
        }

        if (TryGivePosterBack(session, poster))
        {
            RemoveShipPoster(frame, poster);
        }
    }

    /// <summary>Removes a ship poster for good: the row, the board, every client of the ship's world.</summary>
    private void RemoveShipPoster(ShipPosterFrame frame, StoredPoster poster)
    {
        TakeFromBoard(frame.Board, poster.Id);
        _repo.DeletePoster(frame.StoreId, poster.Id);
        SendPosterDelta(frame.World, frame.StructureId, frame.Board, new PosterRemoved { Frame = frame.StructureId, Id = poster.Id });
    }

    // ------------------------------------------------------------------------------------------------------
    // Edits on foot: a wall taken out or a front cell filled hands the poster back
    // ------------------------------------------------------------------------------------------------------

    /// <summary>A cell of the player's own parked ship was mined or built on foot. A poster whose wall it was (and that wall
    /// is gone) or whose front it fills (a block or a door) comes off and goes back into the player's inventory — onto the
    /// ground in front of it when the inventory is full, nothing in creative mode.</summary>
    private void OnShipPosterCellChanged(PlayerSession session, LandedShip rec, Vector3i local)
    {
        if (!_worlds.Active.Posters.Ships.TryGetValue(session.State.PlayerId, out var frame) || !ReferenceEquals(frame.Rec, rec))
        {
            return;
        }

        var board = frame.Board;
        if (board.Count == 0 || !board.ByCell.TryGetValue(local, out var ids))
        {
            return;
        }

        foreach (int id in ids.ToList())
        {
            if (!board.ById.TryGetValue(id, out var poster) || ShipPosterStillHangs(rec, board, poster, local))
            {
                continue;
            }

            var front = PosterCellsOf(board, poster)[0].Front;
            RemoveShipPoster(frame, poster);
            HandPosterBack(session, ShipCellToWorld(rec, front), poster);
        }
    }

    private bool ShipPosterStillHangs(LandedShip rec, PosterBoard board, StoredPoster poster, Vector3i local)
    {
        foreach (var (backing, front) in PosterCellsOf(board, poster))
        {
            if ((backing == local && !IsShipPosterWall(rec, backing)) || (front == local && !IsShipPosterFrontOpen(rec, front)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The blank poster (the sign, #4249; the holo sign, #4258) of one that came off under the player's hands: into
    /// the inventory, or spilled at <paramref name="worldCell"/> when it is full.</summary>
    private void HandPosterBack(PlayerSession session, Vector3i worldCell, StoredPoster poster)
    {
        if (poster.Kind == PosterKinds.ItemFrame)
        {
            GiveItemFrameBack(session, poster, worldCell); // #4338: the frame and what it shows
            return;
        }

        if (!PosterCostsItem(session))
        {
            return;
        }

        string item = ItemOf(poster);
        if (session.State.Inventory.Add(item, 1, _content.MaxStackOf(item)) > 0)
        {
            SpillToGround(worldCell, item, 1);
            return;
        }

        SendInventory(session);
    }

    /// <summary>A self-built ship's edit rebuilt its hull from the stored blob. A hull grown toward −X / −Y / −Z moved every
    /// cell by <paramref name="shift"/>: the poster rows move with it and the board is rebuilt; a hull that changed its
    /// bounds was re-sent, so its posters follow it. Then the edited cell is checked like any edit on foot.</summary>
    private void OnCustomShipPosterCells(PlayerSession session, LandedShip rec, Vector3i shift, Vector3i editedCell, bool boundsChanged)
    {
        string ownerId = session.State.PlayerId;
        if (!_worlds.Active.Posters.Ships.TryGetValue(ownerId, out var frame) || !ReferenceEquals(frame.Rec, rec))
        {
            return;
        }

        if (shift != Vector3i.Zero)
        {
            foreach (var row in _repo.ListPosters(frame.StoreId))
            {
                row.X += shift.X;
                row.Y += shift.Y;
                row.Z += shift.Z;
                _repo.SavePoster(row); // keyed by (scope, id): an upsert moves it, no row can overwrite another
            }

            LoadShipPosters(ownerId, rec, prune: false); // the edited wall is judged below, with the poster handed back
        }
        else if (boundsChanged)
        {
            QueueShipPostersToWorld(ownerId);
        }

        OnShipPosterCellChanged(session, rec, editedCell + shift);
    }

    // ------------------------------------------------------------------------------------------------------
    // Test seams
    // ------------------------------------------------------------------------------------------------------

    /// <summary>Test seam: the posters aboard a player's parked ship on their world (ship-local anchors), by id.</summary>
    internal IReadOnlyList<StoredPoster> ShipPostersForTest(string ownerId)
    {
        if (FindSessionByPlayerId(ownerId) is { } session)
        {
            Serve(session);
        }

        return _worlds.Active.Posters.Ships.TryGetValue(ownerId, out var frame)
            ? frame.Board.ById.Values.OrderBy(p => p.Id).ToList()
            : Array.Empty<StoredPoster>();
    }

    /// <summary>Test seam: every ship-local (cell, face) of a player's parked ship a 1×1 poster could hang on, with the
    /// world cell in front of it.</summary>
    internal List<(Vector3i Cell, int Face, Vector3i FrontWorld)> ShipPosterSpotsForTest(string ownerId)
    {
        var spots = new List<(Vector3i, int, Vector3i)>();
        if (FindSessionByPlayerId(ownerId) is { } session)
        {
            Serve(session);
        }

        if (!_worlds.Active.LandedShips.TryGetValue(ownerId, out var rec) || !rec.Placed)
        {
            return spots;
        }

        foreach (var cell in rec.Structure.Cells.Keys.OrderBy(c => c.Y).ThenBy(c => c.Z).ThenBy(c => c.X))
        {
            for (int face = 2; face <= 5; face++)
            {
                var front = PosterGeometry.Front(cell, face, 0, 0);
                if (IsShipPosterWall(rec, cell) && IsShipPosterFrontOpen(rec, front))
                {
                    spots.Add((cell, face, ShipCellToWorld(rec, front)));
                }
            }
        }

        return spots;
    }
}
