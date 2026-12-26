// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Taking blocks back out of a self-built ship (#948) — and its doors with them (#4430). A door of such a ship is a
/// <b>door cell</b>: the cell blob holds the door block, the structure holds air with a server door in it. Until #4430
/// that made a door permanent once it was built in. The construction site refused to mine a door entry (written when
/// the aim ray could not target a door at all); since #1746 the client aims at doors and sends a WORLD mine for the
/// door's cell, which no branch took for a self-built ship; and the commissioned ship's mine was gated on the repair
/// baseline, which lists solid cells only. So a misplaced door stayed for good, its item was gone, and a site that
/// ever held a door could no longer be cancelled — with one site per player, no new keel anywhere else.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Mines one cell of the player's construction site: the block leaves the ship's cell blob and comes back
    /// to the builder, and the last block out cancels the build. #4430: a door comes out like every other block.</summary>
    private void MineConstructionCell(PlayerSession session, LandedShip rec, (string Id, ShipState Ship) uc, Vector3i pos)
    {
        var cells = ParseCustomCells(uc.Ship.BuiltCells);
        if (!cells.TryGetValue(pos, out var existing) || existing.IsAir)
        {
            // A hole a removed block type left behind (#2221) is nothing to mine.
            Reject(session, "structure", "@srv.structure.nothing");
            return;
        }

        cells.Remove(pos);
        if (_content.BlockById(existing) is { } def && def.Drops.Count > 0)
        {
            var pool = new MaterialPool(_content, session.State, _ship);
            BankLoot(session, pool, HullCellDrops(def, CustomCellLook(uc.Ship.BuiltCells, pos))); // #4344: shaped and dyed
            SendInventory(session);
        }

        if (HullCellCount(cells) == 0)
        {
            // The last block came out (holes of removed block types do not count, #2221): the construction is
            // dismantled and the fleet entry goes with it
            // (the persisted ship row is orphaned — RestoreFleet only loads ids in the fleet index).
            session.Ships.Remove(uc.Id);
            PersistFleet(session);
            BroadcastOwnedShips();
            RemoveConstructionSite(session);
            Send(session, new ServerMessage { Text = "@srv.ship.core_removed" });
            return;
        }

        CommitCustomShipCells(session, uc.Ship, rec, commissioned: false, cells, pos, BlockId.AirValue);
    }

    /// <summary>#4430: a world mine aimed at a door of the player's own self-built ship — on its construction site, on
    /// the commissioned ship parked on a world, or inside it in flight — takes the door out of the design and hands the
    /// door block back. The client aims at the door (an entity in an air cell) and names the cell of its doorway centre,
    /// so the door is found through the doorway it fills, not through one cell. True when it handled the mine.</summary>
    private bool TryTakeSelfBuiltShipDoor(PlayerSession session, Vector3i worldCell)
    {
        string playerId = session.State.PlayerId;
        foreach (var door in _doors)
        {
            if (door.ShipCell is not { } cell || !DoorwayHolds(door, worldCell))
            {
                continue;
            }

            if (door.ShipOwner == ConstructionKey(playerId) && ConstructionFor(playerId) is { } site
                && UnderConstructionShip(session) is { } uc)
            {
                if (DoorFitsBack(session, uc.Ship, cell))
                {
                    MineConstructionCell(session, site, uc, cell);
                }

                return true;
            }

            // The parked ship is the active one. A door hung on a spacewalk is a placed door (#2119) — picked up before this.
            if (door.ShipOwner == playerId && _ship is { IsCustom: true, Commissioned: true }
                && _worlds.Active.LandedFor(playerId) is { Placed: true } rec && !rec.Structure.PlacedDoorAxes.ContainsKey(cell))
            {
                if (DoorFitsBack(session, _ship, cell))
                {
                    HandleCustomShipMine(session, rec, cell);
                }

                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the door block at a cell of a self-built hull fits into the builder's pockets — asked before the
    /// door leaves the hull, so a full inventory refuses the mine instead of losing the door (the rule of every other
    /// door that is picked up). False, with the refusal sent, when it does not fit or no door stands there.</summary>
    private bool DoorFitsBack(PlayerSession session, ShipState ship, Vector3i cell)
    {
        if (!ParseCustomCells(ship.BuiltCells).TryGetValue(cell, out var block) || !IsDoorBlockId(block)
            || _content.BlockById(block) is not { } def)
        {
            Reject(session, "mine", "@srv.structure.nothing");
            return false;
        }

        if (!new MaterialPool(_content, session.State, _ship).CanFit(HullCellDrops(def, CustomCellLook(ship.BuiltCells, cell))))
        {
            Reject(session, "mine", "@inventory_full");
            return false;
        }

        return true;
    }

    /// <summary>#4430/#4431: what a spacewalk mine aimed at a doorway of the ship's own design is answered with — the
    /// cell is air, so the answer used to be "nothing to mine here". A self-built ship's door comes out from inside the
    /// ship (the hull out here is edited as per-cell deltas, the door is part of the design). #4669: so does the hatch of a
    /// ready-made ship — it stands open while its pilot is outside, and a button held on the block beside it must not take
    /// it out by accident. Null when the cell is no such doorway.</summary>
    private static string? SpacewalkDesignDoorRefusal(SpaceStructure s, Vector3i pos)
        => s.Kind == "ship" && DoorOpeningCells(s).Contains(pos) ? "@srv.structure.door_from_inside" : null;
}
