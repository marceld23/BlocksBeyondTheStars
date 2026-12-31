// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>#4438: what a claimable wreck in space carries on its voxel structure.</summary>
public sealed partial class SpaceStructure
{
    /// <summary>#4438: the intact hull of a CLAIMABLE space wreck — a wreck of a wreck-only ship (the Guardian drone, the
    /// Guardian UFO) — that its cells are repaired toward. Hull-local: structure cell = hull cell − half the hull's size (the
    /// centring of <c>MakeSpaceWreckStructure</c>). Null for every other structure, a normal wreck included.</summary>
    public WreckStructure? WreckMask { get; set; }

    /// <summary>#4438: the ship a claimable wreck becomes once it is repaired and claimed; set with <see cref="WreckMask"/>.</summary>
    public ShipDefinition? WreckShip { get; set; }
}

/// <summary>#4438: which wreck's repair card each pilot in the instance is shown.</summary>
public sealed partial class SpaceInstance
{
    /// <summary>#4438: player id → the body id of the claimable wreck whose repair card that player was sent (one at a time).
    /// Cleared for a player when they enter the instance, so a new flight shows the card again.</summary>
    public Dictionary<string, string> WreckCards { get; } = new();
}

/// <summary>
/// #4438: a Guardian wreck drifting in space is repaired on a spacewalk and claimed. A space wreck is CLAIMABLE when the
/// ship it is a wreck of is wreck-only (<see cref="ShipDefinition.WreckOnly"/>); every other space wreck stays the salvage it
/// always was (refuses every block, keeps the count ledger of #2354).
/// <list type="bullet">
/// <item><b>Repair</b>: the spacewalk's place path (<c>HandleStructureEdit</c>) takes a block on a claimable wreck only into
/// an empty cell of the intact hull, and only the block that belongs there; the cell comes back with the intact dye, glow
/// and shape. Paid like every spacewalk build (backpack + hold; free in creative / instant build).</item>
/// <item><b>Persistence</b>: per cell, as structure edits under <see cref="SpaceWreckStoreId"/> — a cell the laser or the
/// pick took out is stored as air, a repaired one with its block and look — re-applied on top of the regenerated hull on
/// every entry. The count ledger stays what it was for every other wreck; "salvaged to nothing" (ledger 0) is shared.</item>
/// <item><b>Status</b>: a <see cref="WreckRepairStatus"/> with <see cref="WreckRepairStatus.WreckId"/> set — on coming
/// within <see cref="SpaceWreckApproachRange"/>, after every repair and carve, on a claim attempt — and one with
/// <see cref="WreckRepairStatus.Closed"/> when the pilot flies off.</item>
/// <item><b>Claim</b>: <see cref="ClaimWreckIntent"/> in a flight instance claims the repaired claimable wreck within
/// <see cref="SpaceWreckApproachRange"/> of the pilot (ship or suit): the price (<see cref="WreckClaimPrice"/>) is taken, the
/// ship joins the fleet, the claim is recorded (<c>_meta.Claims</c>) and the salvage ledger reads 0, so the wreck is gone
/// from every instance for good.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>#4438: the structure-edit row set of a claimable space wreck's cells.</summary>
    internal static string SpaceWreckStoreId(string bodyId) => "spacewreck:" + bodyId;

    /// <summary>#4438: the claim record of a space wreck (<c>WorldMetadata.Claims</c>).</summary>
    internal static string SpaceWreckClaimKey(string bodyId) => "spacewreck|" + bodyId;

    /// <summary>The ship a wreck hull becomes when it is claimable (a wreck-only ship), else null.</summary>
    private ShipDefinition? ClaimableWreckShip(WreckStructure hull)
        => _content.GetShip(hull.ShipType) is { WreckOnly: true } def ? def : null;

    private bool SpaceWreckClaimed(string bodyId)
    {
        string key = SpaceWreckClaimKey(bodyId);
        return _meta.Claims.Exists(c => c.Key == key);
    }

    /// <summary>Makes a freshly generated wreck structure claimable: its repair mask and ship, then the stored cells on top
    /// of the generated hull. False when the wreck was claimed already or nothing of it is left — it is not parked then.</summary>
    private bool ArmClaimableSpaceWreck(SpaceStructure s, WreckStructure hull, ShipDefinition ship)
    {
        if (SpaceWreckClaimed(s.Id))
        {
            return false;
        }

        s.WreckMask = hull;
        s.WreckShip = ship;
        foreach (var edit in _repo.LoadStructureEdits(SpaceWreckStoreId(s.Id)))
        {
            bool air = edit.Block == BlockId.AirValue;
            int shape = air ? 0 : edit.Shape;
            if (shape == 0 && TrySpaceWreckMaskCell(s, edit.WorldPosition, out var intact, out var look)
                && intact.Key == BedBlock && intact.NumericId.Value == edit.Block)
            {
                shape = look.Shape; // a bed repaired while the mask still held it as a bare cube
            }

            s.Set(edit.WorldPosition, new BlockId(edit.Block), air ? 0 : edit.Tint, air ? 0 : edit.Glow, shape);
        }

        return s.Cells.Count > 0;
    }

    /// <summary>A claimable wreck's hull follows its cells, and repaired cells may outnumber the decayed hull it began as.</summary>
    private static void SetClaimableWreckHull(CombatEntity wreck, int cells)
    {
        wreck.HullMax = Math.Max(wreck.HullMax, cells);
        wreck.Hull = Math.Min(wreck.HullMax, Math.Max(1, cells));
    }

    /// <summary>Stores one cell of a claimable wreck as it is now (air, or the block with its look). No-op for every other
    /// structure.</summary>
    private void PersistSpaceWreckCell(SpaceStructure s, Vector3i cell)
    {
        if (s.WreckMask is null)
        {
            return;
        }

        var block = s.Get(cell);
        if (block.IsAir)
        {
            _repo.SetStructureBlock(SpaceWreckStoreId(s.Id), cell, BlockId.AirValue);
            return;
        }

        var (tint, glow) = s.Mods.TryGetValue(cell, out var mod) ? mod : (0, 0);
        _repo.SetStructureBlock(SpaceWreckStoreId(s.Id), cell, block.Value, s.Shapes.TryGetValue(cell, out int shape) ? shape : 0, tint, glow);
    }

    /// <summary>The block a cell of a claimable wreck's intact hull holds, with its dye, glow and shape. False for a cell
    /// outside the hull or one that is air in the intact hull.</summary>
    private bool TrySpaceWreckMaskCell(SpaceStructure s, Vector3i cell, out BlockDefinition required, out (int Tint, int Glow, int Shape) look)
    {
        required = null!;
        look = default;
        var mask = s.WreckMask;
        if (mask is null)
        {
            return false;
        }

        int x = cell.X + mask.Width / 2, y = cell.Y + mask.Height / 2, z = cell.Z + mask.Length / 2;
        if (!mask.InBounds(x, y, z))
        {
            return false;
        }

        ushort intact = mask.IntactAt(x, y, z);
        if (intact == 0 || _content.BlockById(new BlockId(intact)) is not { } def)
        {
            return false;
        }

        var (tint, glow) = mask.IntactModifierAt(x, y, z);
        required = def;
        look = (tint, glow, mask.IntactShapeAt(x, y, z));
        return true;
    }

    /// <summary>The cells of a claimable wreck that differ from its intact hull (missing, or holding another block) and the
    /// block each needs, in mask order.</summary>
    private IEnumerable<(Vector3i Cell, BlockDefinition Block)> SpaceWreckRepairCells(SpaceStructure s)
    {
        var mask = s.WreckMask;
        if (mask is null)
        {
            yield break;
        }

        int ox = mask.Width / 2, oy = mask.Height / 2, oz = mask.Length / 2;
        for (int x = 0; x < mask.Width; x++)
            for (int y = 0; y < mask.Height; y++)
                for (int z = 0; z < mask.Length; z++)
                {
                    ushort intact = mask.IntactAt(x, y, z);
                    var cell = new Vector3i(x - ox, y - oy, z - oz);
                    if (intact != 0 && s.Get(cell).Value != intact && _content.BlockById(new BlockId(intact)) is { } block)
                    {
                        yield return (cell, block);
                    }
                }
    }

    /// <summary>The repair card of a claimable wreck: progress, the blocks still missing per kind, and the claim price for
    /// <paramref name="session"/>.</summary>
    private WreckRepairStatus SpaceWreckStatus(PlayerSession session, SpaceStructure s, string name)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = new List<string>();
        int remaining = 0;
        foreach (var (_, block) in SpaceWreckRepairCells(s))
        {
            remaining++;
            if (counts.TryGetValue(block.Key, out int n))
            {
                counts[block.Key] = n + 1;
            }
            else
            {
                counts[block.Key] = 1;
                order.Add(block.Key);
            }
        }

        return new WreckRepairStatus
        {
            WreckId = s.Id,
            WreckName = name,
            ShipType = s.WreckMask?.ShipType ?? string.Empty,
            Remaining = remaining,
            Total = s.WreckMask?.IntactHullCount() ?? 0,
            Claimable = remaining == 0,
            Needs = string.Join(",", order),
            NeedCounts = string.Join(",", order.Select(k => k + ":" + counts[k].ToString(CultureInfo.InvariantCulture))),
            Price = ShownWreckPrice(session, s.WreckShip),
        };
    }

    private static string SpaceWreckName(SpaceInstance instance, string id)
        => instance.Entities.FirstOrDefault(e => e.Id == id)?.Name ?? id;

    /// <summary>Sends a claimable wreck's card to <paramref name="actor"/> (when given) and to every pilot of the instance who
    /// is shown that wreck's card — two players repairing together both see the progress.</summary>
    private void RefreshSpaceWreckCards(SpaceInstance instance, SpaceStructure s, PlayerSession? actor)
    {
        string name = SpaceWreckName(instance, s.Id);
        if (actor is not null)
        {
            Send(actor, SpaceWreckStatus(actor, s, name));
        }

        foreach (var (pid, wreckId) in instance.WreckCards)
        {
            if (wreckId == s.Id && pid != actor?.State.PlayerId && FindSessionByPlayerId(pid) is { } other)
            {
                Send(other, SpaceWreckStatus(other, s, name));
            }
        }
    }

    /// <summary>On every pose: the first time a pilot (ship or suit) comes within <see cref="SpaceWreckApproachRange"/> of a
    /// claimable wreck they are sent its card; flying off (a quarter beyond the range) closes it. A card of a wreck that was
    /// claimed stays recorded, so a late claim attempt there is told it is taken. No claimable wreck, no work beyond one pass.</summary>
    private void UpdateSpaceWreckCards(SpaceInstance instance, string playerId, Vector3f pos)
    {
        const float showSq = SpaceWreckApproachRange * SpaceWreckApproachRange;
        const float hideSq = showSq * 1.5625f; // (1.25 × range)²
        instance.WreckCards.TryGetValue(playerId, out string? shown);
        string? nearest = null;
        float best = showSq;
        foreach (var e in instance.Entities)
        {
            if (e.Kind != CombatEntityKind.Wreck || !instance.Structures.TryGetValue(e.Id, out var s) || s.WreckMask is null)
            {
                continue;
            }

            float d = e.Position.DistanceSquared(pos);
            if (e.Id == shown && d <= hideSq)
            {
                return; // still at the wreck whose card shows
            }

            if (d <= best)
            {
                best = d;
                nearest = e.Id;
            }
        }

        if (nearest == shown || (nearest is null && shown is not null && SpaceWreckClaimed(shown)))
        {
            return;
        }

        if (FindSessionByPlayerId(playerId) is not { } session)
        {
            return;
        }

        if (nearest is null)
        {
            instance.WreckCards.Remove(playerId);
            Send(session, new WreckRepairStatus { WreckId = shown!, Closed = true });
            return;
        }

        instance.WreckCards[playerId] = nearest;
        Send(session, SpaceWreckStatus(session, instance.Structures[nearest], SpaceWreckName(instance, nearest)));
    }

    /// <summary>The spacewalk's place path on a claimable wreck: the block that belongs in an empty cell of the intact hull
    /// goes in with the intact look, paid like any spacewalk build, stored per cell and shown to the whole instance.</summary>
    private void RepairSpaceWreckCell(PlayerSession session, SpaceInstance instance, SpaceStructure s, Vector3i pos, string itemKey)
    {
        if (!TrySpaceWreckMaskCell(s, pos, out var required, out var look))
        {
            Reject(session, "structure", "@srv.wreck.not_mask");
            RefreshSpaceWreckCards(instance, s, session); // the card lists what IS missing
            return;
        }

        var have = s.Get(pos);
        if (have == required.NumericId)
        {
            Reject(session, "structure", "@srv.wreck.cell_done");
            return;
        }

        if (!have.IsAir)
        {
            Reject(session, "structure", "@srv.place.not_empty");
            return;
        }

        if (_content.GetItem(itemKey) is not { } item || item.PlacesBlock != required.Key)
        {
            Reject(session, "structure", Localize(session.Locale, "srv.wreck.need_block")
                .Replace("{name}", LocalizedName(session.Locale, required.NameKey, required.Key)));
            return;
        }

        if (!PayOneBlock(session, itemKey))
        {
            Reject(session, "structure", "@srv.wreck.no_block");
            return;
        }

        s.Set(pos, required.NumericId, look.Tint, look.Glow, look.Shape);
        PersistSpaceWreckCell(s, pos);
        BroadcastToInstance(instance, new StructureBlockChanged
        {
            StructureId = s.Id,
            X = pos.X,
            Y = pos.Y,
            Z = pos.Z,
            Block = required.NumericId.Value,
            Tint = look.Tint,
            Glow = look.Glow,
            Shape = look.Shape,
        });

        if (instance.Entities.FirstOrDefault(e => e.Id == s.Id) is { } wreck)
        {
            SetClaimableWreckHull(wreck, s.Cells.Count);
            NoteWreckHull(instance, wreck);
        }

        RefreshSpaceWreckCards(instance, s, session);
    }

    /// <summary>Takes one <paramref name="itemKey"/> from the builder's backpack + hold, as every spacewalk build does; free
    /// where crafting costs nothing or instant build is on. False when there is none.</summary>
    private bool PayOneBlock(PlayerSession session, string itemKey)
    {
        var p = session.State;
        if (!Rules.CraftingCostsMaterialsFor(p.ModeOverride) || p.InstantBuild)
        {
            return true;
        }

        var pool = new MaterialPool(_content, p, _ship);
        if (pool.Count(itemKey) < 1)
        {
            return false;
        }

        pool.Remove(new[] { new ItemAmount(itemKey, 1) });
        SendInventory(session);
        return true;
    }

    /// <summary>The claimable wreck nearest to <paramref name="pos"/> within <see cref="SpaceWreckApproachRange"/>, or null.</summary>
    private static (SpaceStructure Structure, CombatEntity Entity)? NearestClaimableSpaceWreck(SpaceInstance instance, Vector3f pos)
    {
        (SpaceStructure, CombatEntity)? found = null;
        float best = SpaceWreckApproachRange * SpaceWreckApproachRange;
        foreach (var e in instance.Entities)
        {
            if (e.Kind == CombatEntityKind.Wreck && instance.Structures.TryGetValue(e.Id, out var s) && s.WreckMask is not null
                && e.Position.DistanceSquared(pos) is var d && d <= best)
            {
                best = d;
                found = (s, e);
            }
        }

        return found;
    }

    /// <summary>
    /// #4438: claims the repaired claimable wreck near the pilot (ship or suit) in their flight instance: refused while a cell
    /// differs from the intact hull (with the card), while the price is short (naming what is missing), and for a wreck
    /// that is taken. Otherwise the price is paid, the ship joins the claimer's fleet, the claim is recorded and the wreck
    /// leaves every instance for good.
    /// </summary>
    public (bool Ok, string ShipId) ClaimSpaceWreck(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is not { } session
            || !_playerInstance.TryGetValue(playerId, out var iid) || !_spaceInstances.TryGetValue(iid, out var instance))
        {
            return (false, string.Empty);
        }

        Serve(session);
        if (NearestClaimableSpaceWreck(instance, PilotPositionIn(instance, playerId)) is not { } target)
        {
            bool taken = instance.WreckCards.TryGetValue(playerId, out string? card) && SpaceWreckClaimed(card);
            Reject(session, "wreck_claim", taken ? "@srv.wreck.claimed" : "@srv.wreck.nothing_claim");
            return (false, string.Empty);
        }

        var (s, wreck) = target;
        var status = SpaceWreckStatus(session, s, wreck.Name);
        if (status.Remaining > 0)
        {
            Reject(session, "wreck_claim", "@srv.wreck.incomplete");
            Send(session, status);
            return (false, string.Empty);
        }

        var def = s.WreckShip!;
        if (!PayWreckClaimPrice(session, def, "wreck_claim"))
        {
            Send(session, status);
            return (false, string.Empty);
        }

        string id = AddOwnedShipFromDefinition(def, "wreck");
        _meta.Claims.RemoveAll(c => c.Key == SpaceWreckClaimKey(s.Id));
        _meta.Claims.Add(new Shared.State.StructureClaim { Key = SpaceWreckClaimKey(s.Id), OwnerId = playerId, Name = wreck.Name });
        CompleteWreckSalvage(s.Id); // the ledger reads 0 (never parked again, not as salvage either) and the save is written
        RemoveClaimedSpaceWreck(s.Id, wreck.Name);
        instance.WreckCards[playerId] = s.Id; // a second claim here is told the wreck is taken
        Send(session, new ServerMessage
        {
            Text = Localize(session.Locale, "srv.wreck.claim_done")
                .Replace("{name}", def.DisplayName ?? LocalizedName(session.Locale, def.NameKey, def.Key)),
        });
        return (true, id);
    }

    /// <summary>Takes a claimed wreck out of every flight instance that holds it (a system's wreck floats in each of its
    /// launch bodies' instances) and closes its card for everyone who is shown it.</summary>
    private void RemoveClaimedSpaceWreck(string bodyId, string name)
    {
        foreach (var inst in _spaceInstances.Values)
        {
            if (!inst.Structures.ContainsKey(bodyId))
            {
                continue;
            }

            inst.Entities.RemoveAll(e => e.Id == bodyId);
            RemoveAsteroidStructure(inst, bodyId);
            foreach (var (pid, wreckId) in inst.WreckCards)
            {
                if (wreckId == bodyId && FindSessionByPlayerId(pid) is { } holder)
                {
                    Send(holder, new WreckRepairStatus { WreckId = bodyId, WreckName = name, Claimed = true });
                }
            }

            BroadcastSpaceState(inst);
        }
    }

    /// <summary>#4438: the claim intent goes to the wreck where the player is — in a flight instance the repaired wreck in
    /// space nearby, everywhere else the planet's wreck (unchanged).</summary>
    private void HandleClaimWreckAnywhere(PlayerSession session)
    {
        if (InSpace(session.State.PlayerId))
        {
            ClaimSpaceWreck(session.State.PlayerId);
            return;
        }

        HandleClaimWreck(session);
    }

    /// <summary>Test seam (#4438): the cells of a claimable space wreck that still need a block, with that block's key
    /// (structure-local cells); empty for an unknown or normal wreck.</summary>
    public IReadOnlyList<(Vector3i Cell, string BlockKey)> SpaceWreckRepairCellsForTest(string bodyId)
    {
        foreach (var inst in _spaceInstances.Values)
        {
            if (inst.Structures.TryGetValue(bodyId, out var s))
            {
                return SpaceWreckRepairCells(s).Select(c => (c.Cell, c.Block.Key)).ToList();
            }
        }

        return Array.Empty<(Vector3i, string)>();
    }

    /// <summary>Test seam (#4438): whether the space wreck in a flight instance is claimable (has a repair mask).</summary>
    public bool SpaceWreckClaimableForTest(string bodyId)
        => _spaceInstances.Values.Any(i => i.Structures.TryGetValue(bodyId, out var s) && s.WreckMask is not null);

    /// <summary>Test seam (#4438): a structure cell's block with its dye, glow and shape, from any flight instance (air and
    /// zeros when there is no such structure or cell).</summary>
    public (ushort Block, int Tint, int Glow, int Shape) StructureCellLookForTest(string structureId, Vector3i cell)
    {
        foreach (var inst in _spaceInstances.Values)
        {
            if (inst.Structures.TryGetValue(structureId, out var s))
            {
                var (tint, glow) = s.Mods.TryGetValue(cell, out var mod) ? mod : (0, 0);
                return (s.Get(cell).Value, tint, glow, s.Shapes.TryGetValue(cell, out int shape) ? shape : 0);
            }
        }

        return (BlockId.AirValue, 0, 0, 0);
    }
}
