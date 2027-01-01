// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The residents switch of a base core (#4901, Justus: "you cannot switch off the NPCs in the base"): one per base, on unless the
/// owner says otherwise, saved with the core's store (<see cref="BaseYieldStore.ResidentsOff"/>) like the focus.
/// <list type="bullet">
/// <item><b>Off:</b> everybody who lives at the base goes at once, and no bed or machine brings anybody. The saved plan
/// (<c>WorldMetadata.BaseResidents</c> — who lives there, in which bed, at which job) stays untouched, but it counts nobody:
/// not for the yield's helpers, not for the room of the owner's other bases on the world, not in the readouts.</item>
/// <item><b>On again:</b> the next scan reads the same plan, so the same people are back in their beds and jobs, with their
/// names, faces and what they remember.</item>
/// </list>
/// Visitors (<c>FriendlyVisitors</c>, <c>BaseVisitors</c>), villagers and station crews have nothing to do with it.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Whether the owner switched the residents of this base off.</summary>
    private bool BaseResidentsOff(ServerBase b)
        => _meta.BaseYields.TryGetValue(BaseYieldKey(b), out var store) && store.ResidentsOff;

    /// <summary>The owner switches the residents of one of their bases on or off — any time, for free.</summary>
    private void SetBaseResidents(PlayerSession session, string? bodyId, Vector3i cell, bool on)
    {
        string body = string.IsNullOrEmpty(bodyId) ? session.CurrentLocationId : bodyId!;
        var b = FindOwnBase(session.State.PlayerId, body, true, cell);
        if (b is null)
        {
            Reject(session, "base", "@srv.base.none_here");
            return;
        }

        var store = AccrueBaseYield(b, out _); // the helpers so far are paid for the time they were there
        if (store.ResidentsOff != on)
        {
            return; // already so
        }

        store.ResidentsOff = !on;
        _repo.SaveMetadata(_meta);
        if (b.Planet == _world.LocationId)
        {
            UpdateBaseResidents(b); // at once, not at the next scan
        }

        BroadcastBasesOn(body);
        Send(session, new ServerMessage { Text = on ? "@srv.base.residents_on" : "@srv.base.residents_off" });
        Send(session, BaseResidentListFor(session.State.PlayerId, body, true, b.Cell));
    }

    /// <summary>The scan of a base whose residents are switched off: whoever still stands there goes — the plan stays.</summary>
    private void SendResidentsAway(ServerBase b)
    {
        _baseMarkers.RemoveAll(m => m.BaseId == b.Id); // nobody stands at the trading post or the board any more
        var here = new HashSet<int>(ResidentNpcs(b).Select(n => n.Id));
        if (_baseResidents.TryGetValue(b.Id, out var list))
        {
            list.RemoveAll(r => r.WorldId == _world.LocationId);
        }

        if (here.Count == 0)
        {
            return;
        }

        _npcs.RemoveAll(n => n.BaseId == b.Id && here.Contains(n.Id));
        BroadcastNpcs();
    }

    /// <summary>Test seam: the residents button of the core's screen.</summary>
    public void SetBaseResidentsForTest(PlayerSession session, Vector3i core, bool on)
        => HandleYield(session, new YieldIntent
        {
            Action = YieldIntent.ActionResidents,
            Kind = YieldIntent.KindBase,
            BodyId = session.CurrentLocationId,
            CellX = core.X,
            CellY = core.Y,
            CellZ = core.Z,
            ResidentsOn = on,
        });
}
