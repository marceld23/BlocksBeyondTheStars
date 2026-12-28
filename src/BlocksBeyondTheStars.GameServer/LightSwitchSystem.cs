// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What the light switch asks of the server beyond <see cref="IServerHost"/> (ADR 0019). Every cell is a cell of the
/// current <b>frame</b>: the world, or a parked ship's hull (ship-local cells, <see cref="InFrame"/>).
/// </summary>
internal interface ILightSwitchHost : IServerHost
{
    /// <summary>Runs <paramref name="action"/> in the frame the client named (empty = the world); false for a ship that is
    /// not parked here.</summary>
    bool InFrame(string frame, Action action);

    /// <summary>The scope the current frame's switches are stored under: the location id, or the ship's store id.</summary>
    string FrameStore { get; }

    /// <summary>The cell every copy of <paramref name="cell"/> round the world's seams shares (unchanged aboard a ship).</summary>
    Vector3i CanonicalCell(Vector3i cell);

    /// <summary>The step from one cell to another, the short way round the world's seams.</summary>
    Vector3i Step(Vector3i from, Vector3i to);

    /// <summary>Whether the cell can be read right now (its chunk is loaded; always aboard a ship).</summary>
    bool CellLoaded(Vector3i cell);

    /// <summary>The block of a cell, or null for air and for a cell that is not loaded.</summary>
    BlockDefinition? BlockAt(Vector3i cell);

    /// <summary>The dye of a cell (0xRRGGBB, 0 = none).</summary>
    int TintAt(Vector3i cell);

    /// <summary>Whether a Crystal Net works the lamp in this cell.</summary>
    bool FollowsCrystalNet(Vector3i cell);

    /// <summary>Whether the player stands close enough to the cell to work it.</summary>
    bool InReach(PlayerSession session, Vector3i cell);

    /// <summary>Why the player may not build at this cell (a refusal token), or null.</summary>
    string? BuildRefusal(PlayerSession session, Vector3i cell);

    /// <summary>Swaps blocks for their twins, each keeping its form, dye and glow; the change is saved.</summary>
    void SwapTwins(IReadOnlyList<(Vector3i Cell, BlockDefinition Twin)> swaps);

    /// <summary>Plays a sound at a cell for everyone in the world.</summary>
    void PlayAt(Vector3i cell, string soundId);
}

/// <summary>
/// The light switch (#4587): a block on the wall that turns up to <see cref="LightSwitchRules.MaxLamps"/> picked lamps on
/// and off, in the world and aboard a parked ship.
/// <list type="bullet">
/// <item><b>The lamps decide.</b> A switch has no state of its own: when any of its lamps is lit, a press turns them all
/// off, else all on. So a lamp on two switches, or one switched some other way, never gets out of step.</item>
/// <item><b>A lamp on a Crystal Net</b> keeps following its net: the switch leaves it alone and does not count it.</item>
/// <item><b>A lamp that is gone</b> drops out — at once when it is mined, and at the next press when it went some other way.
/// A lamp in a part of the world that is not loaded keeps its link and its light.</item>
/// <item><b>Who may what.</b> Anyone in reach may press a switch, like opening a door. Only who may build at the switch and at
/// the lamp may connect it; disconnecting needs the switch only.</item>
/// <item><b>From where.</b> A lamp may also be connected or disconnected from beside the lamp (#4745): the player points it
/// out in the next room. It has to be within the switch's range, as always.</item>
/// </list>
/// The links are saved per switch (<see cref="StoredLightSwitch"/>), aboard in ship-local cells under the ship's store id.
/// </summary>
internal sealed class LightSwitchSystem
{
    private const string Verb = "light_switch";

    private readonly ILightSwitchHost _host;
    private readonly GameContent _content;
    private readonly IWorldRepository _repo;

    /// <summary>The switches with lamps, by scope and cell; a scope is read from the save on first use.</summary>
    private readonly Dictionary<string, Dictionary<Vector3i, Links>> _scopes = new(StringComparer.Ordinal);

    internal LightSwitchSystem(ILightSwitchHost host, GameContent content, IWorldRepository repo)
    {
        _host = host;
        _content = content;
        _repo = repo;
    }

    /// <summary>One switch's lamps and when it answers the next press.</summary>
    private sealed class Links
    {
        public List<Vector3i> Lamps { get; set; } = new();
        public double ReadyAt { get; set; }
    }

    /// <summary>The intent: finds the frame, checks the switch and the reach, then does what was asked.</summary>
    internal void Handle(PlayerSession session, LightSwitchIntent intent)
    {
        if (session.Spectating)
        {
            return;
        }

        if (!_host.InFrame(intent.Frame ?? string.Empty, () => HandleInFrame(session, intent)))
        {
            _host.Reject(session, Verb, "@srv.light_switch.gone");
        }
    }

    private void HandleInFrame(PlayerSession session, LightSwitchIntent intent)
    {
        var cell = _host.CanonicalCell(new Vector3i(intent.X, intent.Y, intent.Z));
        if (_host.BlockAt(cell)?.Key != LightSwitchRules.BlockKey)
        {
            _host.Reject(session, Verb, "@srv.light_switch.gone");
            return;
        }

        var lamp = _host.CanonicalCell(new Vector3i(intent.LampX, intent.LampY, intent.LampZ));
        if (!_host.InReach(session, cell) && LampReachRefusal(session, cell, lamp, intent.Action) is { } refusal)
        {
            _host.Reject(session, Verb, refusal);
            return;
        }

        switch (intent.Action)
        {
            case LightSwitchIntent.ActionFlip:
                Flip(session, cell, intent.Frame);
                return;
            case LightSwitchIntent.ActionList:
                if (MayConnect(session, cell))
                {
                    SendList(session, cell, intent.Frame);
                }

                return;
            case LightSwitchIntent.ActionPick:
                Pick(session, cell, lamp, intent.Frame);
                return;
            case LightSwitchIntent.ActionDrop:
                Drop(session, cell, lamp, intent.Frame);
                return;
        }
    }

    /// <summary>#4745: why somebody away from the switch may not do this either, or null: a lamp in their reach and in the
    /// switch's range may be connected and disconnected.</summary>
    private string? LampReachRefusal(PlayerSession session, Vector3i cell, Vector3i lamp, int action)
    {
        if (action is not (LightSwitchIntent.ActionPick or LightSwitchIntent.ActionDrop) || !_host.InReach(session, lamp))
        {
            return "@out_of_reach";
        }

        var step = _host.Step(cell, lamp);
        return LightSwitchRules.InRange(step.X, step.Y, step.Z) ? null : "@srv.light_switch.too_far";
    }

    // ---------------------------------------------------------------------------------------------- the press

    private void Flip(PlayerSession session, Vector3i cell, string? frame)
    {
        ForgetGoneLamps(cell);
        if (LinksOf(cell) is not { } links)
        {
            // Nothing connected yet: whoever may connect lamps gets the list, anybody else hears why nothing happens.
            if (_host.BuildRefusal(session, cell) is null)
            {
                SendList(session, cell, frame);
            }
            else
            {
                _host.Reject(session, Verb, "@srv.light_switch.no_lamps");
            }

            return;
        }

        if (_host.Uptime < links.ReadyAt)
        {
            return;
        }

        var lamps = new List<(Vector3i Cell, BlockDefinition Def)>();
        bool networked = false;
        foreach (var at in links.Lamps)
        {
            if (_host.BlockAt(at) is not { } def)
            {
                continue; // not loaded: it keeps its link and its light
            }

            if (_host.FollowsCrystalNet(at))
            {
                networked = true;
                continue;
            }

            lamps.Add((at, def));
        }

        if (lamps.Count == 0)
        {
            if (networked)
            {
                _host.Reject(session, Verb, "@srv.light_switch.all_networked");
            }

            return;
        }

        links.ReadyAt = _host.Uptime + LightSwitchRules.FlipSeconds;
        bool turnOn = !lamps.Any(l => LightSwitchRules.IsLit(l.Def));
        _host.SwapTwins(lamps
            .Where(l => LightSwitchRules.IsLit(l.Def) != turnOn)
            .Select(l => (l.Cell, LightSwitchRules.TwinOf(_content, l.Def)!))
            .ToList());
        _host.PlayAt(cell, "crystal_switch");
    }

    /// <summary>Drops the links whose cell is loaded and holds no switchable lamp any more.</summary>
    private void ForgetGoneLamps(Vector3i cell)
    {
        if (LinksOf(cell) is not { } links)
        {
            return;
        }

        int before = links.Lamps.Count;
        links.Lamps.RemoveAll(at => _host.CellLoaded(at) && !LightSwitchRules.IsSwitchable(_content, _host.BlockAt(at)));
        if (links.Lamps.Count != before)
        {
            Save(cell, links);
        }
    }

    // ---------------------------------------------------------------------------------------------- the links

    private bool MayConnect(PlayerSession session, Vector3i cell)
    {
        if (_host.BuildRefusal(session, cell) is not { } refusal)
        {
            return true;
        }

        _host.Reject(session, Verb, refusal);
        return false;
    }

    private void Pick(PlayerSession session, Vector3i cell, Vector3i lamp, string? frame)
    {
        if (!MayConnect(session, cell) || !MayConnect(session, lamp))
        {
            return;
        }

        ForgetGoneLamps(cell);
        var links = LinksOf(cell) ?? new Links();
        var step = _host.Step(cell, lamp);
        if (!links.Lamps.Contains(lamp))
        {
            string? refusal = !LightSwitchRules.IsSwitchable(_content, _host.BlockAt(lamp)) ? "@srv.light_switch.lamp_gone"
                : !LightSwitchRules.InRange(step.X, step.Y, step.Z) ? "@srv.light_switch.too_far"
                : links.Lamps.Count >= LightSwitchRules.MaxLamps ? "@srv.light_switch.full"
                : null;
            if (refusal is not null)
            {
                _host.Reject(session, Verb, refusal);
            }
            else
            {
                links.Lamps.Add(lamp);
                Save(cell, links);
            }
        }

        SendList(session, cell, frame);
    }

    private void Drop(PlayerSession session, Vector3i cell, Vector3i lamp, string? frame)
    {
        if (!MayConnect(session, cell))
        {
            return;
        }

        if (LinksOf(cell) is { } links && links.Lamps.Remove(lamp))
        {
            Save(cell, links);
        }

        SendList(session, cell, frame);
    }

    /// <summary>Sends the lamps around the switch: the picked ones first, then the nearest, up to
    /// <see cref="LightSwitchRules.MaxListed"/>.</summary>
    private void SendList(PlayerSession session, Vector3i cell, string? frame)
    {
        ForgetGoneLamps(cell);
        var picked = LinksOf(cell)?.Lamps ?? new List<Vector3i>();
        var lamps = new List<(NetSwitchLamp Lamp, int Distance)>();
        const int R = LightSwitchRules.Range;
        for (int y = -R; y <= R; y++)
        {
            for (int z = -R; z <= R; z++)
            {
                for (int x = -R; x <= R; x++)
                {
                    if (!LightSwitchRules.InRange(x, y, z))
                    {
                        continue;
                    }

                    var at = _host.CanonicalCell(new Vector3i(cell.X + x, cell.Y + y, cell.Z + z));
                    if (_host.BlockAt(at) is { } def && LightSwitchRules.IsSwitchable(_content, def))
                    {
                        lamps.Add((Describe(at, def, picked.Contains(at)), (x * x) + (y * y) + (z * z)));
                    }
                }
            }
        }

        _host.Send(session, new LightSwitchLamps
        {
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            Frame = frame ?? string.Empty,
            Picked = picked.Count,
            Lamps = lamps.OrderByDescending(l => l.Lamp.Picked).ThenBy(l => l.Distance).ThenBy(l => l.Lamp.Y).ThenBy(l => l.Lamp.X)
                .ThenBy(l => l.Lamp.Z).Take(LightSwitchRules.MaxListed).Select(l => l.Lamp).ToArray(),
        });
    }

    private NetSwitchLamp Describe(Vector3i at, BlockDefinition def, bool picked) => new()
    {
        X = at.X,
        Y = at.Y,
        Z = at.Z,
        Block = CrystalNetRules.LightOnKey(def.Key),
        Tint = _host.TintAt(at),
        On = LightSwitchRules.IsLit(def),
        Picked = picked,
        Networked = _host.FollowsCrystalNet(at),
    };

    // ---------------------------------------------------------------------------------------------- the store

    private Dictionary<Vector3i, Links> Scope(string store)
    {
        if (!_scopes.TryGetValue(store, out var scope))
        {
            scope = new Dictionary<Vector3i, Links>();
            foreach (var row in _repo.ListLightSwitches(store))
            {
                scope[new Vector3i(row.X, row.Y, row.Z)] = new Links { Lamps = StoredLightSwitch.Unpack(row.Lamps) };
            }

            _scopes[store] = scope;
        }

        return scope;
    }

    /// <summary>The links of the switch at <paramref name="cell"/> of the current frame, or null when it has no lamp.</summary>
    private Links? LinksOf(Vector3i cell) => Scope(_host.FrameStore).TryGetValue(cell, out var links) ? links : null;

    private void Save(Vector3i cell, Links links) => Save(_host.FrameStore, cell, links);

    private void Save(string store, Vector3i cell, Links links)
    {
        if (links.Lamps.Count == 0)
        {
            Scope(store).Remove(cell);
            _repo.DeleteLightSwitch(store, cell);
            return;
        }

        Scope(store)[cell] = links;
        _repo.SaveLightSwitch(new StoredLightSwitch
        {
            Planet = store,
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            Lamps = StoredLightSwitch.Pack(links.Lamps),
        });
    }

    /// <summary>A block of the current frame is gone, or a new block took its cell: a switch forgets its lamps, a lamp drops
    /// out of every switch.</summary>
    internal void OnCellChanged(Vector3i cell)
    {
        string store = _host.FrameStore;
        var scope = Scope(store);
        if (scope.Count == 0)
        {
            return;
        }

        if (scope.Remove(cell))
        {
            _repo.DeleteLightSwitch(store, cell);
        }

        foreach (var (at, links) in scope.Where(kv => kv.Value.Lamps.Contains(cell)).ToList())
        {
            links.Lamps.Remove(cell);
            Save(store, at, links);
        }
    }

    /// <summary>A self-built ship's hull grew toward −X / −Y / −Z: every cell of it moved by <paramref name="shift"/>, and the
    /// switches and their lamps with it.</summary>
    internal void Shift(string store, Vector3i shift)
    {
        var old = Scope(store).ToList();
        Scope(store).Clear();
        foreach (var (cell, _) in old)
        {
            _repo.DeleteLightSwitch(store, cell);
        }

        foreach (var (cell, links) in old)
        {
            links.Lamps = links.Lamps.Select(l => l + shift).ToList();
            Save(store, cell + shift, links);
        }
    }

    /// <summary>The lamps a switch of the current frame works (tests).</summary>
    internal IReadOnlyList<Vector3i> LampsOf(Vector3i cell) => LinksOf(cell)?.Lamps ?? new List<Vector3i>();
}
