// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>A landing pad of the active world: an old one by its <paramref name="Index"/>, a base pad or a city's field by its
/// <paramref name="Cell"/> (then the index is -1). <paramref name="Y"/> is its ground, <paramref name="Half"/> half its square.</summary>
internal readonly record struct PadPlace(int Index, Vector3i? Cell, int X, int Y, int Z, int Half);

/// <summary>What speaks against a pad for one pilot: the number for the ring and the text of a refusal.</summary>
internal readonly record struct PadRefusal(LandingRefusal Refusal, string Text)
{
    public static readonly PadRefusal None = new(LandingRefusal.None, string.Empty);
}

/// <summary>
/// The pads under and beside a ship. No open ground is ever good so close to a pad, and a city's fields lie in the box of the city, so
/// the check of open ground refuses a pilot right over a free pad: "too close to a building". Who is over a pad means the pad, and the
/// ring and "land here" lead there.
/// </summary>
internal sealed partial class LandingSpotSystem
{
    /// <summary>The pads within <see cref="LandingSpotRules.NearRadius"/> of a ship over this column, the nearest first.</summary>
    /// <param name="ship">The ship.</param>
    /// <param name="x">Its middle.</param>
    /// <param name="z">Its middle.</param>
    /// <param name="over">Whether it is over one of them, or too close to it for open ground; that one comes first.</param>
    private List<PadPlace> PadsNear(LandingShip ship, int x, int z, out bool over)
    {
        var hull = BoxAt(ship, x, z, 0);
        var near = _host.Pads.Where(pad => IsNear(hull, pad, LandingSpotRules.NearRadius))
            .OrderBy(pad => IsNear(hull, pad, LandingSpotRules.PadMargin) ? 0 : 1).ThenBy(pad => Distance(x, z, pad.X, pad.Z))
            .ThenBy(pad => pad.X).ThenBy(pad => pad.Z).ToList();
        over = near.Count > 0 && IsNear(hull, near[0], LandingSpotRules.PadMargin);
        return near;
    }

    private bool NearPad(LandingBox box, int margin) => _host.Pads.Any(pad => IsNear(box, pad, margin));

    private bool IsNear(LandingBox box, PadPlace pad, int margin)
        => box.Near(pad.X - pad.Half, pad.Z - pad.Half, pad.X + pad.Half, pad.Z + pad.Half, margin, _host.World.Circumference);

    /// <summary>The first of these pads the pilot can land on, or null; <paramref name="why"/> then says what is wrong with the first
    /// one.</summary>
    private PadPlace? FirstFree(PlayerSession session, ILandingGroundReader ground, List<PadPlace> pads, bool forRing, out PadRefusal why)
    {
        why = PadRefusal.None;
        foreach (var pad in pads)
        {
            var against = AgainstPad(session, ground, pad, forRing);
            if (against.Refusal == LandingRefusal.None)
            {
                return pad;
            }

            why = why.Refusal == LandingRefusal.None ? against : why;
        }

        return null;
    }

    private PadRefusal AgainstPad(PlayerSession session, ILandingGroundReader ground, PadPlace pad, bool forRing)
    {
        var against = forRing ? KnownAgainst(session, pad) : _host.AgainstPad(session, pad);
        if (against.Refusal != LandingRefusal.None)
        {
            return against;
        }

        var ship = ShipOf(session);
        var hull = BoxAt(ship, pad.X, pad.Z, pad.Y + LandingSpotRules.StrutClearance);
        var refusal = NearShip(session, hull, 0, null) ? LandingRefusal.Ship
            : BesidePad(ground, pad, hull) ? LandingRefusal.Structure
            : forRing && _host.SomebodyIn(session, hull with { MinY = pad.Y - LandingSpotRules.MaxStep }) ? LandingRefusal.People
            : LandingRefusal.None;
        return refusal == LandingRefusal.None ? PadRefusal.None : new PadRefusal(refusal, TextOf(refusal));
    }

    /// <summary>The server's word about a pad, for the ring: it asks the save, so the answer is good for
    /// <see cref="BuiltAskSeconds"/>.</summary>
    private PadRefusal KnownAgainst(PlayerSession session, PadPlace pad)
    {
        var known = MemoryOf(session).Pads;
        var key = (_host.World.LocationId, pad);
        if (!known.TryGetValue(key, out var answer) || _host.Uptime - answer.At >= BuiltAskSeconds)
        {
            known[key] = answer = (_host.AgainstPad(session, pad), _host.Uptime);
        }

        return answer.Against;
    }

    /// <summary>Whether a hull that sticks out over the square of its pad — a self-built one with a long wing — would be in something
    /// there. The square itself is kept clear.</summary>
    private static bool BesidePad(ILandingGroundReader ground, PadPlace pad, LandingBox hull)
    {
        for (int x = hull.MinX; x <= hull.MaxX; x++)
        {
            for (int z = hull.MinZ; z <= hull.MaxZ; z++)
            {
                bool onPad = System.Math.Abs(x - pad.X) <= pad.Half && System.Math.Abs(z - pad.Z) <= pad.Half;
                if (!onPad && !IsClear(ground, x, z, hull.MinY, hull.MaxY))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private PadPlace? ReservedPad(PlayerSessionFlight flight)
    {
        foreach (var pad in _host.Pads)
        {
            if (pad.Cell is { } cell ? cell == flight.ReservedBasePad : pad.Index == flight.ReservedPadIndex)
            {
                return pad;
            }
        }

        return null;
    }

    /// <summary>Reserves a pad and leads the ship there; false when it cannot be had after all.</summary>
    private bool LeadTo(PlayerSession session, PadPlace pad, string why)
    {
        if (_host.GuideTo(session, pad) is not { } guide)
        {
            return false;
        }

        guide.Reason = why;
        _host.Send(session, guide);
        return true;
    }

    private static LandingSpotState StateOf(PadPlace pad)
        => new() { X = pad.X, Z = pad.Z, DeckY = pad.Y + LandingSpotRules.StrutClearance, Grade = LandingGrades.Good };
}
