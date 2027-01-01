// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The Signal Pistol (#4104): a hand gadget that fires a firework rocket steeply into the sky. A toy and a signal, never
/// a weapon — it hurts nobody, burns nothing and changes no block.
/// <list type="bullet">
/// <item><b>The shot</b> leaves in the look direction, never flatter than <see cref="FlareGunRules.MinElevationDegrees"/>,
/// with a little spread, and bursts <see cref="FlareGunRules.BurstMinDistance"/>–<see cref="FlareGunRules.BurstMaxDistance"/>
/// blocks along that path. The path is walked through the voxel world: a roof or a cave ceiling stops the rocket, which
/// then pops just below it (<c>ActionFx.Hit</c> = false).</item>
/// <item><b>The firework</b> is the server's roll (<c>ActionFx.Seed</c>), so every player draws the same pattern and
/// colours (#4105). It goes to every player on the body within <see cref="FlareGunRules.AudienceRadius"/> blocks of the
/// burst and to the shooter's allies and crew anywhere on the body.</item>
/// <item><b>The signal</b> (#4106): the allies and crew mates on the same body get a ping at the shooter's spot (the
/// marker system's 30-second compass/map ping) and a VEGA line naming the shooter.</item>
/// <item><b>The villagers</b> near a burst look up at it (#4107, <see cref="LookUpAtFirework"/>); the New Year village
/// fireworks (#4108, <c>GameServerFestivalFireworks.cs</c>) launch through the same <see cref="LaunchFirework"/>.</item>
/// </list>
/// Costs: the item's suit energy and its reload (<c>cooldownSeconds</c>, default
/// <see cref="FlareGunRules.DefaultCooldownSeconds"/>), both charged by <see cref="HandleUseGadget"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The VEGA line an ally gets when a friend fires a signal ({0} = the shooter's name).</summary>
    internal const string FlareFriendLine = "vega.flare.friend";

    /// <summary>VEGA's system channel: a friend's signal is never muted with the hints.</summary>
    private const byte FlareFriendLineKind = 3;

    /// <summary>The step of the path walk, in blocks (fine enough not to slip through the corner of a one-block roof).</summary>
    private const float FireworkPathStep = 0.25f;

    private readonly System.Random _fireworkRng = new();
    private readonly List<(ServerNpc Npc, double DistSq)> _lookUpCandidates = new();
    private int _fireworksLaunched;

    /// <summary>Test hook: how many fireworks this server has launched (players' and villages').</summary>
    internal int FireworksLaunchedForTest => _fireworksLaunched;

    /// <summary>The reload of the Signal Pistol from its item data.</summary>
    private double FlareGunCooldown(ItemDefinition item)
        => item.Tool is { CooldownSeconds: > 0f } tool ? tool.CooldownSeconds : FlareGunRules.DefaultCooldownSeconds;

    /// <summary>
    /// A Signal Pistol shot aimed at <paramref name="target"/> (the client's aim point: the block under the crosshair, or
    /// a point a few metres ahead). False refuses with a reason and leaves energy and reload untouched.
    /// </summary>
    private bool UseFlareGun(PlayerSession session, Vector3f target)
    {
        var p = session.State;
        if (!FlareGunAllowed(session))
        {
            Reject(session, "gadget", "@srv.flare.not_here");
            return false;
        }

        if (HeadUnderwater(p))
        {
            Reject(session, "gadget", "@srv.flare.underwater");
            return false;
        }

        var eye = new Vector3f(p.Position.X, p.Position.Y + SightEyeHeight, p.Position.Z);
        var aim = float.IsFinite(target.X) && float.IsFinite(target.Y) && float.IsFinite(target.Z)
            ? Unwrapped(eye, target) - eye
            : new Vector3f(0f, 1f, 0f);
        var dir = SpreadFlareDirection(FlareGunRules.LaunchDirection(aim.X, aim.Y, aim.Z));
        float reach = FlareGunRules.BurstMinDistance
                      + ((float)_fireworkRng.NextDouble() * (FlareGunRules.BurstMaxDistance - FlareGunRules.BurstMinDistance));
        var (burst, openSky) = FireworkPath(eye, dir, reach);
        LaunchFirework(session, eye, burst, openSky, NewFireworkSeed());
        SignalFriends(session);
        return true;
    }

    /// <summary>Where the pistol may be fired: on foot on a body, like the rope gun's rule — not aboard, in a ship's
    /// interior, on a spacewalk, seated, on a train or a speeder, above the air, in flight — and never on a station.</summary>
    private bool FlareGunAllowed(PlayerSession session)
        => RopeAllowed(session.State) && !InStation(session.State.PlayerId);

    /// <summary>The clamped direction turned by up to <see cref="FlareGunRules.SpreadDegrees"/>, then clamped again (a
    /// shot at the lowest angle may not dip below it).</summary>
    private (float X, float Y, float Z) SpreadFlareDirection((float X, float Y, float Z) d)
    {
        double spread = System.Math.Tan(FlareGunRules.SpreadDegrees * System.Math.PI / 180.0);
        double jx = ((_fireworkRng.NextDouble() * 2.0) - 1.0) * spread;
        double jy = ((_fireworkRng.NextDouble() * 2.0) - 1.0) * spread;
        double jz = ((_fireworkRng.NextDouble() * 2.0) - 1.0) * spread;
        return FlareGunRules.LaunchDirection((float)(d.X + jx), (float)(d.Y + jy), (float)(d.Z + jz));
    }

    /// <summary>
    /// Walks a rocket's path from <paramref name="from"/> along <paramref name="dir"/> for <paramref name="reach"/> blocks.
    /// Returns the burst point and whether it is in the open sky — false when a solid block came first: then the point is
    /// <see cref="FlareGunRules.CeilingClearance"/> short of it. Unloaded cells read as air (the walk never loads a chunk).
    /// </summary>
    internal (Vector3f At, bool OpenSky) FireworkPath(Vector3f from, (float X, float Y, float Z) dir, float reach)
    {
        for (float t = FireworkPathStep; t <= reach; t += FireworkPathStep)
        {
            var cell = new Vector3i(
                (int)System.Math.Floor(from.X + (dir.X * t)),
                (int)System.Math.Floor(from.Y + (dir.Y * t)),
                (int)System.Math.Floor(from.Z + (dir.Z * t)));
            if (IsSolidBlock(_world.GetBlockIfLoaded(cell)))
            {
                float back = System.Math.Max(0f, t - FlareGunRules.CeilingClearance);
                return (new Vector3f(from.X + (dir.X * back), from.Y + (dir.Y * back), from.Z + (dir.Z * back)), false);
            }
        }

        return (new Vector3f(from.X + (dir.X * reach), from.Y + (dir.Y * reach), from.Z + (dir.Z * reach)), true);
    }

    /// <summary>A fresh firework roll — never 0, which reads as "no seed" on an older path.</summary>
    private int NewFireworkSeed() => _fireworkRng.Next(1, int.MaxValue);

    /// <summary>
    /// Sends one firework — a rocket from <paramref name="from"/> bursting at <paramref name="burst"/> — to everybody who
    /// should see it, and lets the villagers near the burst look up. <paramref name="shooter"/> null = a village's own
    /// rocket (#4108). Reliable: the burst is the gadget's confirmed outcome, and the user's own client plays it on this.
    /// </summary>
    internal void LaunchFirework(PlayerSession? shooter, Vector3f from, Vector3f burst, bool openSky, int seed)
    {
        _fireworksLaunched++;
        var fx = FireworkFx(shooter?.State.PlayerId ?? string.Empty, from, burst, openSky, seed);
        byte[]? payload = null;
        double rangeSq = (double)FlareGunRules.AudienceRadius * FlareGunRules.AudienceRadius;
        foreach (var s in JoinedInActiveWorld())
        {
            bool self = shooter is not null && s.ConnectionId == shooter.ConnectionId;
            if (!self && (InSpace(s.State.PlayerId) || (shooter is not null && HiddenFrom(s, shooter))))
            {
                continue;
            }

            bool sees = WrapDistSq(burst, s.State.Position) <= rangeSq;
            bool friend = shooter is not null && AreAllied(s.State.PlayerId, shooter.State.PlayerId);
            if (self || sees || friend)
            {
                SendFxTo(s, fx, DeliveryMode.ReliableOrdered, ref payload);
            }
        }

        LookUpAtFirework(burst);
    }

    /// <summary>The firework's effect message: canonical From, To the short way round the seam (as
    /// <see cref="NewActionFx"/> lays out a surface effect).</summary>
    private ActionFx FireworkFx(string playerId, Vector3f from, Vector3f to, bool openSky, int seed)
    {
        int circ = _world.Circumference;
        double fromX = WorldConstants.WrapX((double)from.X, circ);
        double fromZ = WorldConstants.WrapZ((double)from.Z, circ);
        return new ActionFx
        {
            PlayerId = playerId,
            Kind = FxActionKinds.Gadget,
            ItemKey = FlareGunRules.ItemKey,
            FromX = (float)fromX,
            FromY = from.Y,
            FromZ = (float)fromZ,
            ToX = (float)(fromX + WorldConstants.WrapDeltaX((double)to.X - from.X, circ)),
            ToY = to.Y,
            ToZ = (float)(fromZ + WorldConstants.WrapDeltaZ((double)to.Z - from.Z, circ)),
            Hit = openSky,
            Outcome = true,
            Seed = seed,
        };
    }

    /// <summary>#4106: the shooter's allies and crew mates on this body get a ping at the shooter's spot and VEGA's
    /// line. The ping keeps the marker system's audience (the shooter's own circle) and lifetime.</summary>
    private void SignalFriends(PlayerSession shooter)
    {
        RaisePingAt(shooter, shooter.State.Position);
        string me = shooter.State.PlayerId;
        string where = shooter.CurrentLocationId;
        foreach (var s in JoinedInActiveWorld())
        {
            if (s.ConnectionId != shooter.ConnectionId && s.CurrentLocationId == where && !HiddenFrom(s, shooter)
                && AreAllied(s.State.PlayerId, me))
            {
                SendVegaLine(s, FlareFriendLine, FlareFriendLineKind, shooter.State.Name);
            }
        }
    }

    /// <summary>
    /// #4107: the awake villagers within <see cref="FlareGunRules.NpcLookRange"/> of a burst stop, face it and look up
    /// (the <see cref="NpcGestures.LookUp"/> gesture) for <see cref="FlareGunRules.NpcLookSeconds"/> — at most
    /// <see cref="FlareGunRules.NpcLookMax"/>, nearest first, each once per <see cref="FlareGunRules.NpcLookGapSeconds"/>.
    /// Never a sleeper, a G.D.S. guardian, one away on a visit or one in a talk with a player; children do look up
    /// (this is wonder, not fright). Returns how many looked up.
    /// </summary>
    internal int LookUpAtFirework(Vector3f burst)
    {
        if (_npcs.Count == 0)
        {
            return 0;
        }

        _lookUpCandidates.Clear();
        double rangeSq = (double)FlareGunRules.NpcLookRange * FlareGunRules.NpcLookRange;
        foreach (var npc in _npcs)
        {
            double d = WrapDistSq(burst, npc.Pos);
            if (d <= rangeSq && _uptime >= npc.LookUpReadyAt && MayLookUp(npc))
            {
                _lookUpCandidates.Add((npc, d));
            }
        }

        _lookUpCandidates.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
        int looked = 0;
        for (int i = 0; i < _lookUpCandidates.Count && looked < FlareGunRules.NpcLookMax; i++)
        {
            var npc = _lookUpCandidates[i].Npc;
            npc.LookUpReadyAt = _uptime + FlareGunRules.NpcLookGapSeconds;
            npc.StartledUntil = System.Math.Max(npc.StartledUntil, _uptime + FlareGunRules.NpcLookSeconds); // a walker waits too
            npc.AttendUntil = System.Math.Max(npc.AttendUntil, _uptime + FlareGunRules.NpcLookSeconds);
            npc.AttendPos = burst;
            SendNpcLookUp(npc);
            looked++;
        }

        return looked;
    }

    /// <summary>Whether a villager may stop to look up: awake, no guardian, at home, not talking with a player.</summary>
    private bool MayLookUp(ServerNpc npc)
        => npc.Pose != 2 && npc.Role != "guardian" && !npc.VisitingAway && !npc.OtherSideOnly && !NpcInPlayerDialog(npc)
           && !AquarisSystem.IsTechnician(npc); // #4924: no neck to look up with

    /// <summary>The look-up gesture to every player on foot who can see the villager — the firework's watchers stand
    /// farther off than a greeting's, so the reach is the NPC list's own rather than <c>NpcEmoteRange</c>.</summary>
    private void SendNpcLookUp(ServerNpc npc)
    {
        const double reachSq = (double)FlareGunRules.NpcLookRange * 2 * FlareGunRules.NpcLookRange * 2;
        NpcEmote? message = null;
        foreach (var s in JoinedInActiveWorld())
        {
            if (OnFootHere(s) && !s.OtherSide && WrapDistSq(s.State.Position, npc.Pos) <= reachSq)
            {
                Send(s, message ??= new NpcEmote { NpcId = npc.Id, Gesture = NpcGestures.LookUp });
            }
        }
    }

    /// <summary>Test seam: a villager's look-up state — until when it holds, and where it looks.</summary>
    internal (double Until, Vector3f At) NpcLookUpForTest(int id)
    {
        foreach (var npc in _npcs)
        {
            if (npc.Id == id)
            {
                return (npc.StartledUntil, npc.AttendPos);
            }
        }

        return (0, default);
    }
}
