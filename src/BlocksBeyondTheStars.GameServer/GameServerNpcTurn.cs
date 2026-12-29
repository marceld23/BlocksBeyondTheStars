// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// How a person turns the whole body (#4780). Whoever speaks with somebody, greets, was startled or serves a customer turns to them
/// at once. A player who only comes near is worth a look, and looks are the client's: the body follows late, calmly and not all the
/// way, and only when the head could not reach the player any more. Somebody on a chair keeps the direction of the chair.
/// </summary>
public sealed class NpcBodyTurn
{
    /// <summary>The body turns after a passer-by only when they are further round than this (radians, 60 degrees) …</summary>
    public const float FollowFrom = 60f * MathF.PI / 180f;

    /// <summary>… for this long (seconds) …</summary>
    public const double FollowAfter = 0.6;

    /// <summary>… and stops this far short of them (20 degrees): the head does the rest.</summary>
    public const float FollowTo = 20f * MathF.PI / 180f;

    /// <summary>How fast it turns then (rad/s); a turn to somebody it speaks with is <c>NpcFaceTurnRate</c>.</summary>
    public const float FollowRate = 2.5f;

    private double _offSince = -1;

    /// <summary>The direction of the chair it sits on; null on a crate or on its feet, where the body is free to turn.</summary>
    public float? SeatFacing { get; set; }

    /// <summary>The body follows a passer-by now, at <see cref="FollowRate"/>.</summary>
    public bool Following { get; private set; }

    /// <summary>
    /// Where the body turns for a passer-by at <paramref name="bearing"/>, or null to stay as it is. Once a turn has begun it goes on
    /// until the player is <see cref="FollowTo"/> off, so a player who walks round somebody is not answered with one step at a time.
    /// </summary>
    public float? Follow(double now, float facing, float bearing)
    {
        float off = (float)Math.IEEERemainder(bearing - facing, 2 * Math.PI);
        float far = Math.Abs(off);
        if (!Following)
        {
            if (far <= FollowFrom)
            {
                _offSince = -1;
                return null;
            }

            _offSince = _offSince < 0 ? now : _offSince;
            Following = now - _offSince >= FollowAfter;
        }

        if (Following && far <= FollowTo + 0.01f)
        {
            Rest();
        }

        return Following ? bearing - (Math.Sign(off) * FollowTo) : null;
    }

    /// <summary>Nobody to follow (any more).</summary>
    public void Rest()
    {
        Following = false;
        _offSince = -1;
    }
}

public sealed partial class GameServer
{
    /// <summary>#2666: turns an NPC's body toward its <see cref="ServerNpc.FaceGoal"/> at <see cref="NpcFaceTurnRate"/> — a look at a
    /// visitor, a neighbour or the way it walks used to snap the body round in one tick. #4780: calmly after a passer-by.</summary>
    private static void TurnNpcToFaceGoal(ServerNpc npc, double dt)
    {
        if (npc.FaceGoal is not { } goal)
        {
            return;
        }

        float diff = (float)Math.IEEERemainder(goal - npc.Facing, 2 * Math.PI);
        float step = (npc.Turn.Following ? NpcBodyTurn.FollowRate : NpcFaceTurnRate) * (float)dt;
        npc.Facing = Math.Abs(diff) <= step ? goal : npc.Facing + (Math.Sign(diff) * step);
    }

    /// <summary>#4780: somebody standing about, or strolling, near a player: whoever walks looks ahead (only the head goes to the
    /// player), whoever stands turns late and calmly (<see cref="NpcBodyTurn"/>).</summary>
    private void FaceWhileIdling(ServerNpc npc, BlocksBeyondTheStars.Shared.Geometry.Vector3f? player, bool walking, double heading)
    {
        if (walking)
        {
            // controller heading is math-convention (dirX=cos, dirZ=sin); NPC facing yaw is atan2(dirX, dirZ).
            npc.Turn.Rest();
            npc.FaceGoal = (float)Math.Atan2(Math.Cos(heading), Math.Sin(heading));
        }
        else if (player is { } at && WrapDistSq(at, npc.Pos) <= NpcFaceRange * NpcFaceRange)
        {
            npc.FaceGoal = npc.Turn.Follow(_uptime, npc.Facing, BearingTo(npc, at)) ?? npc.FaceGoal;
        }
        else
        {
            npc.Turn.Rest();
        }
    }

    /// <summary>The yaw from an NPC to a position, the short way round the east-west seam.</summary>
    private float BearingTo(ServerNpc npc, BlocksBeyondTheStars.Shared.Geometry.Vector3f at)
        => (float)Math.Atan2(BlocksBeyondTheStars.Shared.World.WorldConstants.WrapDeltaX((double)at.X - npc.Pos.X, _world.Circumference), at.Z - npc.Pos.Z);

    /// <summary>Turns an NPC toward a position at once (at a person's pace; <see cref="TurnNpcToFaceGoal"/> does it). Somebody on a
    /// chair stays square to it, or the legs would go through the seat and the back through the backrest (#4780): head and upper body
    /// look round by themselves (the client). Whoever sits on a crate turns with everything.</summary>
    private void FaceTowards(ServerNpc npc, BlocksBeyondTheStars.Shared.Geometry.Vector3f at)
    {
        npc.Turn.Rest();
        if (npc.Pose != 1 || (!npc.IsChild && npc.Turn.SeatFacing is null))
        {
            npc.FaceGoal = BearingTo(npc, at);
        }
    }

    /// <summary>Test seam (#4780): how an NPC's body stands: its facing, the chair's direction and whether it follows a passer-by.</summary>
    internal (float Facing, float? Seat, bool Following) NpcBodyForTest(int npcId)
    {
        var npc = _npcs.Find(n => n.Id == npcId)!;
        return (npc.Facing, npc.Turn.SeatFacing, npc.Turn.Following);
    }
}
