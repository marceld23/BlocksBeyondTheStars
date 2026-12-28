// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// A guardian giant taking damage (#3676, #4738). Hull comes off it in ONE place, <see cref="HitGuardianGiant"/>, which a
/// player's blow (<c>LandHit</c>), a sentry post and the hunter robot all call:
/// <list type="bullet">
/// <item><b>Armoured</b> while it rises and while it flies into its rage (<see cref="GuardianGiantRules.IsArmoured"/>): every
/// hit bounces off.</item>
/// <item><b>The rage</b> is started by the hit that takes it to half its hull, whatever it is doing — also on its way home or
/// lying down, and also when it cannot aim at the attacker. That hit takes it to exactly half, so no blow skips the rage and
/// nothing can leave it waiting there.</item>
/// <item><b>At zero</b> it collapses.</item>
/// </list>
/// A player's hit is asked first, before the shot is paid (<see cref="GuardianGiantShrugsOff"/>): one that bounces off costs
/// no suit energy. There a gun without a cooldown of its own also counts at most once per
/// <see cref="GuardianGiantRules.GunInterval"/> and player; blades, slower guns and the held beam keep their own pace. The
/// Guardian speeder's laser pays nothing for a bounce either (<c>LandVehicleWeaponHit</c>). A bounce is a
/// <see cref="GuardianGiantRules.BounceFx"/> for the players near and now and then one short hint for the shooter, both paced
/// by <see cref="GuardianGiantArmour"/>: free shots must not flood anyone with effects.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The hint a player reads when a hit bounces off (paced by <see cref="GuardianGiantArmour.HintSeconds"/>).</summary>
    internal const string GuardianGiantBounceHint = "@srv.giant.bounce";

    /// <summary>The fight of an awake giant entity on the active world, or null.</summary>
    private GuardianGiantFight? GuardianGiantFightOf(CombatEntity e)
        => _guardianGiantWorlds.TryGetValue(_world.LocationId, out var gw) && gw.Fight is { } f && ReferenceEquals(f.Entity, e) ? f : null;

    /// <summary>Whether this player's hit (checked: reach, sightline, aim) bounces off a guardian giant — asked before the
    /// shot is paid. True = it did, with its sign: the caller stops, nothing is paid and nothing is hurt.</summary>
    private bool GuardianGiantShrugsOff(PlayerSession session, CombatEntity target, ToolProperties tool, Vector3f aimAt)
    {
        if (target.Kind != CombatEntityKind.GuardianGiant || GuardianGiantFightOf(target) is not { } f
            || f.Move == GuardianGiantMove.Collapse // it is beaten: no sign, no "strike again"
            || (tool.Kind == ToolKind.Weapon && session.State.SuitEnergy < tool.EnergyPerUse)) // PayShot refuses that one
        {
            return false;
        }

        string id = session.State.PlayerId;
        var beam = _beamTick is { } held && ReferenceEquals(held.Session, session) ? held : null;
        bool counts = !GuardianGiantRules.IsArmoured(f.Move)
                      && (beam is not null || !GuardianGiantRules.IsRapidGun(tool) || f.Armour.GunShotCounts(id, _uptime));
        if (counts)
        {
            return false;
        }

        if (beam is not null)
        {
            beam.Bounced = true; // the tick met it and costs nothing (ResolveBeamTick)
        }

        NoteCombat(session); // it is a fight all the same
        ShowGuardianGiantBounce(f, aimAt, session);
        return true;
    }

    /// <summary>Whether <paramref name="target"/> is a guardian giant that nothing can hurt right now.</summary>
    private bool IsArmouredGuardianGiant(CombatEntity target)
        => target.Kind == CombatEntityKind.GuardianGiant && GuardianGiantFightOf(target) is { } f && GuardianGiantRules.IsArmoured(f.Move);

    /// <summary>The sign of a hit that bounced off, for the players near the giant, and the hint for the player who struck
    /// (null: a machine did). Both only when due. <paramref name="aimAt"/> is an aim point of
    /// <see cref="GuardianGiantAimPoint"/> (lowered by the eye height).</summary>
    private void ShowGuardianGiantBounce(GuardianGiantFight f, Vector3f aimAt, PlayerSession? striker)
    {
        if (f.Armour.SignDue(_uptime))
        {
            var fx = new WorldFx { Kind = GuardianGiantRules.BounceFx, X = aimAt.X, Y = aimAt.Y + SightEyeHeight, Z = aimAt.Z, Strength = 1f };
            foreach (var s in GuardianGiantAudience(aimAt))
            {
                Send(s, fx);
            }
        }

        if (striker is not null && f.Armour.HintDue(striker.State.PlayerId, _uptime))
        {
            Send(striker, new ServerMessage { Text = GuardianGiantBounceHint });
        }
    }

    /// <summary>Takes hull off a guardian giant — the one way for every attacker. False when <paramref name="target"/> is none;
    /// otherwise the hit is done with and the caller stops: no push, no loot, no removal. An attacker within its fight range
    /// becomes one of its fighters — a player with every hit, the owner of a machine (<paramref name="byMachine"/>: a sentry
    /// post, the hunter robot) with the finishing shot. <paramref name="from"/> is where the hit came from.</summary>
    private bool HitGuardianGiant(CombatEntity target, float damage, string attackerId, Vector3f from, Vector3f aimDir = default, bool byMachine = false)
    {
        if (target.Kind != CombatEntityKind.GuardianGiant)
        {
            return false;
        }

        if (GuardianGiantFightOf(target) is not { } f)
        {
            return true;
        }

        if (GuardianGiantRules.IsArmoured(f.Move))
        {
            ShowGuardianGiantBounce(f, GuardianGiantAimPoint(target, from, aimDir), byMachine ? null : FindSessionByPlayerId(attackerId));
            return true;
        }

        float half = target.HullMax * GuardianGiantRules.RageAt;
        bool enrages = !f.Rage && target.Hull - damage <= half;
        target.Hull = enrages ? half : System.Math.Max(0f, target.Hull - damage);

        const float r = GuardianGiantRules.FightRange;
        if (attackerId.Length > 0 && (!byMachine || target.Hull <= 0f)
            && FindSessionByPlayerId(attackerId) is { } who && FlatDistSq(who.State.Position, target.Position) <= r * r)
        {
            f.Fighters.Add(attackerId);
        }

        if (enrages)
        {
            EnrageGuardianGiant(f, SnapshotTime);
        }
        else if (target.Hull <= 0f && f.Move != GuardianGiantMove.Collapse)
        {
            StartGuardianGiantCollapse(f, SnapshotTime);
        }

        BroadcastPlanetEnemies();
        return true;
    }

    /// <summary>Half its hull is gone: the rage, now — whatever move runs is cut off. Out of a hop or a leap it comes down
    /// first: on the ground under it, else where it took off.</summary>
    private void EnrageGuardianGiant(GuardianGiantFight f, double now)
    {
        var e = f.Entity!;
        if (f.Move is GuardianGiantMove.Hop or GuardianGiantMove.JumpAttack && !f.Landed)
        {
            int x = (int)System.Math.Floor(e.Position.X), z = (int)System.Math.Floor(e.Position.Z);
            bool ground = GuardianGiantFloor(x, z, (int)System.Math.Floor(f.From.Y), GuardianGiantRules.HopHeight, out int feet)
                          && !GuardianGiantWet(x, z, feet);
            e.Position = ground ? new Vector3f(e.Position.X, feet, e.Position.Z) : f.From;
            f.Moved = true;
        }

        f.Rage = true;
        f.StuckSince = -1;
        StartGuardianGiantMove(f, GuardianGiantMove.Enrage, e.Position, now);
        foreach (var s in GuardianGiantAudience(e.Position))
        {
            SendGuardianGiantVega(s, GuardianGiantVegaMoment.Rage);
        }
    }
}
