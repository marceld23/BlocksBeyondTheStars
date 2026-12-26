// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The hatch of a ready-made ship and the players (#4669). <see cref="HullHatches"/> measures the doorways whenever the
/// hull changes near them; this partial tells the world about it, and lets the owner take the hatch out and hang it again.
/// The note that a hatch was taken out or hung somewhere else is one row among the ship's own cell edits, so it goes
/// wherever they go: through a restart, into flight and back, into the walkable interior, and it stays with this ship when
/// the player flies another.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>How long a hatch that just moved, came back or was hung cannot be taken out (see
    /// <see cref="HullHatches.TakeableFrom"/>): longer than two swings of a held mining button.</summary>
    private const double HatchSettleSeconds = 1.0;

    /// <summary>After a write into a ship's hull: when that changed how a hatch hangs, everybody who sees the ship gets its
    /// doors anew — the world it is parked in, or the pilots of the orbit it flies in. A no-op in every other case, so
    /// every path that writes hull cells may call it.</summary>
    private void PublishShipHatches(SpaceStructure s)
    {
        if (s.Hatches is not { Changed: true })
        {
            return;
        }

        TakeHatchChanges(s);
        if (_worlds.Active.LandedShips.Values.FirstOrDefault(r => r.Placed && ReferenceEquals(r.Structure, s)) is { } rec)
        {
            RefreshParkedShipDoors(rec);
        }

        foreach (var instance in _spaceInstances.Values)
        {
            if (instance.Structures.TryGetValue(s.Id, out var flying) && ReferenceEquals(flying, s))
            {
                ResendShipDesignToInstance(instance, s, s.OwnerId);
            }
        }
    }

    /// <summary>The caller is about to show the ship's doors anew. Tells the owner when a hatch is gone that they did not
    /// take out — also when a door they built or picked up did it.</summary>
    private void TakeHatchChanges(SpaceStructure s)
    {
        if (s.Hatches?.TakeChanges() == true && FindSessionByPlayerId(s.OwnerId) is { } owner)
        {
            Send(owner, new ServerMessage { Text = "@srv.ship.hatch_gone" });
        }
    }

    /// <summary>What keeps a block, in the form it would take there, out of a doorway of the served player's own ship (see
    /// <see cref="ShipExtensionGeometry.ShipDoorwayRefusal"/>); null = nothing.</summary>
    private string? OwnShipDoorwayRefusal(PlayerSession session, SpaceStructure s, Vector3i cell, BlockDefinition block, int shape)
        => ShipExtensionGeometry.ShipDoorwayRefusal(
            s, cell, _ship.IsCustom, block, shape, () => OwnShipDesignReference(session.State.PlayerId));

    /// <summary>The owner takes the hatch out of their ready-made ship: they get an energy door for it, the doorway is a
    /// plain opening, and a hint says what that means. Refused (with a message) when the door does not fit into the
    /// backpack.</summary>
    private void TakeShipHatch(PlayerSession session, LandedShip rec, HullHatch hatch)
    {
        var s = rec.Structure;
        if (_uptime < s.Hatches!.TakeableFrom)
        {
            return;
        }

        string item = DoorBlocks.ItemFor(DoorBlocks.Energy);
        var pool = new MaterialPool(_content, session.State, _ship);
        if (!pool.CanFit(new[] { new ItemAmount(item, 1) }))
        {
            Reject(session, "mine", "@inventory_full");
            return;
        }

        s.Hatches.Take(hatch);
        StoreHatchNote(s, hatch);
        pool.Add(item, 1);
        SendInventory(session);
        PublishShipHatches(s);
        Send(session, new ServerMessage { Text = "@srv.ship.hatch_taken" });
    }

    /// <summary>While a hatch of the ship is missing, an energy door built into a doorway is that hatch again: it closes the
    /// whole doorway, instead of one cell of it. False when no such doorway is at the cell.</summary>
    private bool RehangShipHatch(SpaceStructure s, Vector3i cell, string doorKind, bool axisX)
    {
        if (doorKind != DoorBlocks.Energy || s.Hatches?.RehangAt(cell, axisX) is not { } hatch)
        {
            return false;
        }

        StoreHatchNote(s, hatch);
        return true;
    }

    private void StoreHatchNote(SpaceStructure s, HullHatch hatch)
    {
        var (shape, tint) = HullHatches.Record(hatch);
        _repo.SetStructureBlock(StructureEditStoreId(s), HullHatches.RecordCell(hatch), BlockId.AirValue, shape, tint);
    }

    /// <summary>Test/inspection: the doorways of a player's parked ship that hold a hatch of its design — the cell it hangs
    /// at and its reach along the wall.</summary>
    internal IReadOnlyList<(Vector3i Cell, int Lo, int Hi)> ShipHatchesForTest(string playerId)
    {
        var s = _worlds.Active.LandedFor(playerId).Structure;
        return s.DoorCells.Select(c => s.Hatches?.At(c)).OfType<HullHatch>()
            .Select(h => (h.Cell!.Value, h.Fit.Lo, h.Fit.Hi)).ToList();
    }
}
