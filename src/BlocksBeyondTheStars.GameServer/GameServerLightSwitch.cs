// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The light switch (#4587) on the server: the facade of <see cref="LightSwitchSystem"/> (ADR 0019), which owns the links and
/// the rules. This partial keeps the entry points sibling partials call and the explicit <see cref="ILightSwitchHost"/>
/// implementation. A switch aboard a parked ship runs in that ship's frame, the one its Crystal Net uses
/// (GameServerCrystalShips.cs) — every parked own ship has one, with or without a net.
/// </summary>
public sealed partial class GameServer : ILightSwitchHost
{
    internal void HandleLightSwitch(PlayerSession session, LightSwitchIntent intent) => _lightSwitchSystem.Handle(session, intent);

    /// <summary>A block of the current frame was placed or is gone (called with every Crystal Net registration).</summary>
    private void OnLightSwitchCellChanged(Vector3i cell) => _lightSwitchSystem.OnCellChanged(cell);

    // ILightSwitchHost: cells of the current frame.
    bool ILightSwitchHost.InFrame(string frame, Action action)
    {
        if (frame.Length == 0)
        {
            action();
            return true;
        }

        if (FrameByTag(frame) is not { } ship)
        {
            return false;
        }

        InCrystalFrame(ship, action);
        return true;
    }

    string ILightSwitchHost.FrameStore => CrystalStoreId;

    Vector3i ILightSwitchHost.CanonicalCell(Vector3i cell)
        => _crystalFrame is null ? WorldConstants.CanonicalBlock(cell, _world.Circumference) : cell;

    Vector3i ILightSwitchHost.Step(Vector3i from, Vector3i to)
        => _crystalFrame is null
            ? new Vector3i(WorldConstants.WrapDeltaX(to.X - from.X, _world.Circumference), to.Y - from.Y,
                WorldConstants.WrapDeltaZ(to.Z - from.Z, _world.Circumference))
            : new Vector3i(to.X - from.X, to.Y - from.Y, to.Z - from.Z);

    bool ILightSwitchHost.CellLoaded(Vector3i cell)
        => _crystalFrame is not null || _world.IsChunkLoaded(WorldConstants.WorldToChunk(cell));

    BlockDefinition? ILightSwitchHost.BlockAt(Vector3i cell)
        => CrystalReadBlock(cell) is { IsAir: false } id ? _content.BlockById(id) : null;

    int ILightSwitchHost.TintAt(Vector3i cell) => CrystalReadModifier(cell).Tint;

    bool ILightSwitchHost.FollowsCrystalNet(Vector3i cell)
        => CrystalNet.Cells.TryGetValue(cell, out var c) && c.Kind == CrystalDeviceKind.Light && !c.Inert;

    bool ILightSwitchHost.InReach(PlayerSession session, Vector3i cell)
        => (_crystalFrame is not null || !InSpace(session.State.PlayerId)) && WithinReach(session.State, CrystalToWorld(cell));

    /// <summary>A ship is its owner's to build in; on a world the rules of a hand placement there decide.</summary>
    string? ILightSwitchHost.BuildRefusal(PlayerSession session, Vector3i cell)
    {
        if (_crystalFrame is { } ship)
        {
            return ship.OwnerId == session.State.PlayerId ? null : "@srv.light_switch.ship_owner";
        }

        return ProtectedCellRefusal(session, cell, padCounts: true)
            ?? (!session.State.IsAdmin && IsSettlementProtected(cell, _world.GetBlockIfLoaded(cell)) ? SettlementProtectRefusal(session) : null);
    }

    void ILightSwitchHost.SwapTwins(IReadOnlyList<(Vector3i Cell, BlockDefinition Twin)> swaps) => SwapTwinCells(swaps);

    void ILightSwitchHost.PlayAt(Vector3i cell, string soundId)
    {
        var at = CrystalWorldCentre(cell);
        BroadcastToWorld(new SoundFx { SoundId = soundId, X = at.X, Y = at.Y, Z = at.Z });
    }

    /// <summary>Test seam: the lamps a switch works — a world cell, or with <paramref name="shipOwner"/> a cell of that
    /// player's parked ship.</summary>
    internal IReadOnlyList<Vector3i> LightSwitchLampsForTest(Vector3i cell, string shipOwner = "")
        => shipOwner.Length > 0 && ShipFrameForTest(shipOwner) is { } ship
            ? InFrame(ship, () => _lightSwitchSystem.LampsOf(cell))
            : _lightSwitchSystem.LampsOf(cell);
}
