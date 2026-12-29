// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Players lying in a bed (#4573). The rest itself is the client's (#2823: the pillow view, the dim, getting up); the server
/// only learns the bed (<see cref="SetSeatedIntent.Lying"/>), checks it, and shows the body lying in it to everyone else.
/// One bed, one sleeper: a bed a settler or another player lies in is not lain into, and a settler rests beside its bed
/// while a player lies there. A refusal is silent — the player rests all the same, as before; the others just see them
/// standing.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The place in the bed the intent names, or null when no usable bed is there, it is out of reach or taken.</summary>
    private BedPlace? BedPlaceFor(PlayerState p, SetSeatedIntent intent)
    {
        if (!intent.HasCell || OffGround(p.PlayerId))
        {
            return null;
        }

        var cell = WorldConstants.CanonicalBlock(new Vector3i(intent.X, intent.Y, intent.Z), _world.Circumference);
        if (!TryBedForm(cell, out int descriptor))
        {
            return null;
        }

        var place = BedPlace.At(cell, descriptor, p.Yaw);
        return WithinBedReach(p, place) && !NpcLiesIn(place) && !PlayerLiesIn(place, p.PlayerId) ? place : null;
    }

    /// <summary>The bed <paramref name="p"/> lies in as the others see it, or null. The body never moves while lying, so a
    /// player who is no longer beside the bed was taken away by something else (a respawn, a teleport, a vehicle, space) —
    /// checked here instead of in every one of those places.</summary>
    private BedPlace? LyingIn(PlayerState p)
        => p.RestPlace is { } place && p.Health > 0f && !p.InEva && p.InTrain.Length == 0 && p.InSpeeder.Length == 0
           && WithinBedReach(p, place) && !OffGround(p.PlayerId) ? place : null;

    private bool WithinBedReach(PlayerState p, BedPlace place) => WrapDistSq(p.Position, place.Middle) <= SeatReach * SeatReach;

    /// <summary>The form of the bed or crew bunk in a world cell or in the cell of a landed ship's hull; false when there is
    /// none (a ruin's abandoned bed is no bed to lie in).</summary>
    private bool TryBedForm(Vector3i cell, out int descriptor)
    {
        if (_content.BlockById(_world.GetBlock(cell))?.Key is BedBlock or "crew_bunk")
        {
            descriptor = _world.GetShape(cell);
            return true;
        }

        foreach (var (key, rec) in _worlds.Active.LandedShips)
        {
            if (!rec.Placed || IsIncidentObjectKey(key))
            {
                continue;
            }

            var local = rec.ToLocal(cell, _world.Circumference);
            if (rec.Structure.Cells.TryGetValue(local, out var block) && _content.BlockById(block)?.Key is BedBlock or "crew_bunk")
            {
                descriptor = rec.Structure.Shapes.TryGetValue(local, out int shape) ? shape : 0;
                return true;
            }
        }

        descriptor = 0;
        return false;
    }

    private bool PlayerLiesIn(BedPlace place, string? exceptPlayer = null)
    {
        foreach (var s in JoinedInActiveWorld())
        {
            if (s.State.PlayerId != exceptPlayer && LyingIn(s.State) is { } other
                && (HasCell(place, other.Cell) || HasCell(place, other.Partner)))
            {
                return true;
            }
        }

        return false;
    }

    private bool NpcLiesIn(BedPlace place)
    {
        foreach (var n in _npcs)
        {
            if (n.Pose == 2 && n.Bed is { } bed && HasCell(place, bed))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the bed of <paramref name="place"/> covers a cell — its other half may lie across the world's seam.</summary>
    private bool HasCell(BedPlace place, Vector3i cell)
    {
        var at = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        return at == WorldConstants.CanonicalBlock(place.Cell, _world.Circumference)
               || at == WorldConstants.CanonicalBlock(place.Partner, _world.Circumference);
    }

    /// <summary>Test seam (#4573): a player lies down in the bed at <paramref name="cell"/> (null = gets up) as the intent would.</summary>
    public void SetLyingForTest(string playerId, Vector3i? cell)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleSetSeated(session, new SetSeatedIntent
            {
                Lying = cell.HasValue,
                HasCell = cell.HasValue,
                X = cell?.X ?? 0,
                Y = cell?.Y ?? 0,
                Z = cell?.Z ?? 0,
            });
        }
    }

    /// <summary>Test seam (#4573): the presence the other players get of <paramref name="playerId"/> right now.</summary>
    public PlayerPresence PresenceForTest(string playerId) => PresenceOf(FindSessionByPlayerId(playerId)!);
}
