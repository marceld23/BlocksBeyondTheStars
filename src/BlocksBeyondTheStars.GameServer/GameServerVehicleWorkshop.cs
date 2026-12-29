// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The vehicle workshop (#4260): a player builds their own speeder or boat from blocks. The <c>vehicle_workshop</c> block
/// marks a build box behind it (<see cref="VehicleDesign"/>: 3 wide, 3 high, 5 long); the player builds in it with
/// ordinary blocks and asks, at the block, to have the box built into their design for one vehicle kind.
/// <para>
/// Every fact is the server's own: the client names the workshop's cell and the kind, the server reads the box. A build
/// <b>uses the blocks up</b> — they leave the world and are held by the design, which is stored in the player record
/// (<see cref="PlayerState.VehicleDesigns"/>) and copied onto the player's deployed vehicles of that kind. The blocks the
/// previous design held come back into the inventory (what does not fit lands on the ground), and so do the current
/// design's on a reset. The design is cosmetic: speed, hull, energy and handling stay the kind's.
/// </para>
/// <para>
/// <b>What may go into a vehicle.</b> Whole, unpainted building and terrain blocks a player placed — never natural ground
/// or a generated building (a build would otherwise mine them without a tool), never a protected block, never a machine,
/// lamp, container or anything else that registers with a world system. The build is refused as a whole, naming the block
/// in the way, or carried out as a whole: nothing is ever lost.
/// </para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The block that marks a build box.</summary>
    internal const string VehicleWorkshopBlock = VehicleDesign.WorkshopBlock;

    /// <summary>Seconds between two build or reset requests of one player — a build reads 45 cells and asks the save for
    /// each filled one.</summary>
    private const double VehicleWorkshopCooldown = 1.0;

    private void HandleBuildVehicleDesign(PlayerSession session, BuildVehicleDesignIntent intent)
    {
        var p = session.State;
        if (_uptime < session.Throttles.NextVehicleWorkshopAt)
        {
            return; // a double click — the first one answers
        }

        session.Throttles.NextVehicleWorkshopAt = _uptime + VehicleWorkshopCooldown;
        var workshop = WorldConstants.CanonicalBlock(new Vector3i(intent.X, intent.Y, intent.Z), _world.Circumference);
        if (session.OtherSide || p.AboardShip || OffGround(p.PlayerId) || !WithinBuildHeight(workshop.Y)
            || !WithinReach(p, workshop) || _content.BlockById(_world.GetBlock(workshop))?.Key != VehicleWorkshopBlock)
        {
            Reject(session, "vehicle_workshop", "@srv.vehicle_workshop.away");
            return;
        }

        string kind = VehicleDesign.NormalizeKind(intent.Kind);
        if (intent.Reset)
        {
            ResetVehicleDesign(session, kind, workshop);
        }
        else
        {
            BuildVehicleDesign(session, kind, workshop);
        }
    }

    /// <summary>Reads the box behind <paramref name="workshop"/>, and — when every cell passes — uses its blocks up and
    /// makes them the player's design for <paramref name="kind"/>.</summary>
    private void BuildVehicleDesign(PlayerSession session, string kind, Vector3i workshop)
    {
        if (!TryReadVehicleBox(session, workshop, out var cells, out var taken))
        {
            return; // refused, with the reason
        }

        if (taken.Count < VehicleDesign.MinBlocks)
        {
            Reject(session, "vehicle_workshop", Localize(session.Locale, "srv.vehicle_workshop.too_few")
                .Replace("{count}", VehicleDesign.MinBlocks.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            return;
        }

        if (cells[VehicleDesign.Index(1, 0, 2)].IsEmpty)
        {
            Reject(session, "vehicle_workshop", "@srv.vehicle_workshop.floor");
            return;
        }

        string code = VehicleDesign.Encode(cells);
        if (code.Length == 0)
        {
            Reject(session, "vehicle_workshop", "@srv.vehicle_workshop.away"); // unreachable: 45 cells never outrun the symbols
            return;
        }

        var p = session.State;
        var pool = new MaterialPool(_content, p, _ship);
        RefundVehicleDesign(p, kind, pool); // the blocks the previous design held
        foreach (var (pos, def) in taken)
        {
            ConsumeVehicleBoxBlock(p.PlayerId, pos, def);
        }

        p.VehicleDesigns[kind] = code;
        FinishVehicleDesignChange(session, kind, code, pool, workshop);
        var centre = VehicleDesign.BoxCell(workshop.X, workshop.Y, workshop.Z, CubeFacing.FrontOf(_world.GetShape(workshop)), 1, 1, 2);
        BroadcastToWorld(new SpeederFx { X = centre.X + 0.5f, Y = centre.Y, Z = centre.Z + 0.5f, Kind = "deploy" });
        Send(session, new ServerMessage
        {
            Text = kind == VehicleDesign.BoatKind ? "@srv.vehicle_workshop.built_boat" : "@srv.vehicle_workshop.built_speeder",
        });
        _log.Info($"Vehicle workshop at ({workshop.X},{workshop.Y},{workshop.Z}) built a {kind} design of {taken.Count} blocks for {p.Name}.");
    }

    /// <summary>Gives <paramref name="kind"/> its standard design back and hands the player the blocks their design held.</summary>
    private void ResetVehicleDesign(PlayerSession session, string kind, Vector3i workshop)
    {
        var p = session.State;
        if (!p.VehicleDesigns.ContainsKey(kind))
        {
            Reject(session, "vehicle_workshop", kind == VehicleDesign.BoatKind
                ? "@srv.vehicle_workshop.standard_boat" : "@srv.vehicle_workshop.standard_speeder");
            return;
        }

        var pool = new MaterialPool(_content, p, _ship);
        RefundVehicleDesign(p, kind, pool);
        p.VehicleDesigns.Remove(kind);
        FinishVehicleDesignChange(session, kind, string.Empty, pool, workshop);
        Send(session, new ServerMessage
        {
            Text = kind == VehicleDesign.BoatKind ? "@srv.vehicle_workshop.reset_boat" : "@srv.vehicle_workshop.reset_speeder",
        });
    }

    /// <summary>The shared tail of a build and a reset: the deployed vehicles take the design, the player is saved, the
    /// inventory and the designs go out, and what the inventory could not take lands on the ground at the workshop.</summary>
    private void FinishVehicleDesignChange(PlayerSession session, string kind, string code, MaterialPool pool, Vector3i workshop)
    {
        _vehicleSystem.ApplyDesign(session.State, kind, code);
        _repo.SavePlayer(session.State);
        SendInventory(session);
        SpillPoolOverflow(session, pool, workshop);
        SendVehicleDesigns(session);
    }

    /// <summary>
    /// Reads the build box into <paramref name="cells"/> (<see cref="VehicleDesign.Index"/> order) and lists the world
    /// cells a build would use up. Air and fluid are empty cells. False — with the reason sent — as soon as one filled
    /// cell may not go into a vehicle.
    /// </summary>
    private bool TryReadVehicleBox(PlayerSession session, Vector3i workshop, out VehicleDesignCell[] cells,
        out List<(Vector3i Pos, BlockDefinition Def)> taken)
    {
        cells = new VehicleDesignCell[VehicleDesign.CellCount];
        taken = new List<(Vector3i Pos, BlockDefinition Def)>();
        int front = CubeFacing.FrontOf(_world.GetShape(workshop));
        for (int z = 0; z < VehicleDesign.Length; z++)
        {
            for (int y = 0; y < VehicleDesign.Height; y++)
            {
                for (int x = 0; x < VehicleDesign.Width; x++)
                {
                    var (wx, wy, wz) = VehicleDesign.BoxCell(workshop.X, workshop.Y, workshop.Z, front, x, y, z);
                    var pos = WorldConstants.CanonicalBlock(new Vector3i(wx, wy, wz), _world.Circumference);
                    if (!WithinBuildHeight(pos.Y))
                    {
                        continue;
                    }

                    var block = _world.GetBlock(pos);
                    if (block.IsAir || IsFluid(block.Value))
                    {
                        continue;
                    }

                    var def = _content.BlockById(block);
                    if (VehicleBoxCellRefusal(session, pos, block, def, VehicleDesign.IsSeat(x, y, z)) is { } refusal)
                    {
                        Reject(session, "vehicle_workshop", refusal);
                        return false;
                    }

                    var (tint, glow) = _world.GetModifier(pos);
                    cells[VehicleDesign.Index(x, y, z)] = new VehicleDesignCell(def!.Key, tint, glow);
                    taken.Add((pos, def));
                }
            }
        }

        return true;
    }

    /// <summary>Why the block in a box cell stops the build — the text to send, already in the player's language where
    /// it names the block — or null when the block may become part of the vehicle.</summary>
    private string? VehicleBoxCellRefusal(PlayerSession session, Vector3i pos, BlockId block, BlockDefinition? def, bool seat)
    {
        if (seat)
        {
            return "@srv.vehicle_workshop.seat";
        }

        if (IsBreakProtected(pos, block, session.State.PlayerId, session.State.IsAdmin))
        {
            return "@srv.vehicle_workshop.protected";
        }

        if (def is null || !def.Mineable)
        {
            return "@srv.vehicle_workshop.protected";
        }

        string name = LocalizedName(session.Locale, def.NameKey, def.Key);
        if (!_repo.HasPlayerBlockEdits(_world.LocationId, pos, pos))
        {
            return Localize(session.Locale, "srv.vehicle_workshop.natural").Replace("{block}", name);
        }

        int descriptor = _world.GetShape(pos);
        if (!ShapeCode.IsCube(descriptor) || ShapeCode.DesignOf(descriptor) != 0)
        {
            return Localize(session.Locale, "srv.vehicle_workshop.shaped").Replace("{block}", name);
        }

        return IsVehicleMaterial(def) ? null : Localize(session.Locale, "srv.vehicle_workshop.not_allowed").Replace("{block}", name);
    }

    /// <summary>Whether a block is plain building material: a building or terrain block that an item places, that does
    /// not glow, has no front, holds nothing and registers nowhere (a conduit, a beacon, a base core, a Blast Cube).</summary>
    private bool IsVehicleMaterial(BlockDefinition def)
        => def.Category is "building" or "terrain"
           && (def.Emission ?? 0f) <= 0f
           && def.Facing is null
           && def.Blast is null
           && !IsContainerBlock(def.Key)
           && !IsBlueprintSpecialBlock(def.Key)
           && VehicleBlockItem(def.Key) is not null;

    /// <summary>The item that places <paramref name="blockKey"/> — what a design hands back for one of its blocks. The
    /// item of the same name when it places the block, else the first that does; null when no item places it.</summary>
    private string? VehicleBlockItem(string blockKey)
    {
        if (_content.GetItem(blockKey)?.PlacesBlock == blockKey)
        {
            return blockKey;
        }

        return _content.Items.Values.FirstOrDefault(i => i.PlacesBlock == blockKey)?.Key;
    }

    /// <summary>Banks the blocks the player's design for <paramref name="kind"/> holds — each as the item that places it,
    /// with its dye. A block the content no longer has yields nothing.</summary>
    private void RefundVehicleDesign(PlayerState p, string kind, MaterialPool pool)
    {
        if (!p.VehicleDesigns.TryGetValue(kind, out var code) || !VehicleDesign.TryDecode(code, out var cells))
        {
            return;
        }

        foreach (var cell in cells)
        {
            if (!cell.IsEmpty && _content.GetBlock(cell.Key!) is not null && VehicleBlockItem(cell.Key!) is { } item)
            {
                pool.Add(ItemKey.Compose(item, cell.Tint, cell.Glow), 1);
            }
        }
    }

    /// <summary>Takes one block of the box out of the world without a drop (the design holds it): the cell is cleared and
    /// broadcast, and everything a removed block leaves behind is dealt with as for a mined one.</summary>
    private void ConsumeVehicleBoxBlock(string playerId, Vector3i pos, BlockDefinition def)
    {
        _world.SetBlock(pos, BlockId.Air, owner: playerId);
        _miningProgress.Remove(pos);
        BroadcastToWorld(new BlockChanged { X = pos.X, Y = pos.Y, Z = pos.Z, Block = BlockId.AirValue });
        WriteBackStationCell(pos, BlockId.Air);
        ForgetBlockRegistrations(pos, def);
        if (HasFluidNeighbor(pos))
        {
            OnFluidRemoved(pos); // water beside the box flows into the freed cell
        }

        OnSupportRemoved(pos); // sand resting on a box block settles
    }

    /// <summary>Sends the player their own vehicle designs — on join and after every build or reset.</summary>
    private void SendVehicleDesigns(PlayerSession session)
    {
        var designs = session.State.VehicleDesigns.Where(kv => !string.IsNullOrEmpty(kv.Value)).OrderBy(kv => kv.Key, System.StringComparer.Ordinal).ToList();
        Send(session, new VehicleDesignList
        {
            Kinds = designs.Select(kv => kv.Key).ToArray(),
            Codes = designs.Select(kv => kv.Value).ToArray(),
        });
    }

    /// <summary>Test seam (#4260): the build / reset intent as the dispatch table would hand it over.</summary>
    internal void BuildVehicleDesignForTest(PlayerSession session, BuildVehicleDesignIntent intent)
        => HandleBuildVehicleDesign(session, intent);

    /// <summary>Test seam (#4260): the player's design code for <paramref name="kind"/>, or an empty string.</summary>
    public string VehicleDesignForTest(string playerId, string kind)
        => FindSessionByPlayerId(playerId) is { } s && s.State.VehicleDesigns.TryGetValue(VehicleDesign.NormalizeKind(kind), out var code)
            ? code
            : string.Empty;
}
