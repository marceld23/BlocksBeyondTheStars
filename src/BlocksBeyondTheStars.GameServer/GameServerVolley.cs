// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// A weapon that fires several shots with one press (#4929, <see cref="ToolProperties.MaxTargets"/>): the first shot is the
/// ordinary attack with all its checks; the others go to the nearest hostile machines and robbers near the aim
/// (<see cref="VolleyRules"/>). One press costs the energy and the cooldown once. The shooter's client draws all shots itself
/// by the same rule and relays only the first one, so the server shows the others to everybody nearby.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Where a relayed shot starts above the shooter's feet: about the hand.</summary>
    private const float VolleyMuzzleHeight = 1.4f;

    private readonly record struct VolleyTarget(CombatEntity Entity, List<CombatEntity> List, Vector3f Feet);

    /// <summary>The further targets of this press. Asked before the first shot lands: a kill changes the lists.</summary>
    private List<VolleyTarget> VolleyExtras(PlayerSession session, ToolProperties tool, Vector3f first, string firstId, Vector3f aimDir)
    {
        if (!VolleyRules.FiresVolley(tool))
        {
            return [];
        }

        var p = session.State;
        var candidates = new List<(VolleyTarget Target, Vector3f Feet)>();
        foreach (var list in new[] { _planetEnemies, _bandits, TrainingGuardiansHere, GuardianTrainHere })
        {
            foreach (var e in list)
            {
                if (e.Id != firstId && e.Hull > 0f
                    && VolleyRules.MayBeExtra(e.Hostile, e.Kind == CombatEntityKind.GuardianGiant,
                        down: PoseOnWire(e) is GuardianPose.PoweredDown or GuardianPose.KnockedDown))
                {
                    var feet = Unwrapped(p.Position, e.Position);
                    candidates.Add((new VolleyTarget(e, list, feet), feet));
                }
            }
        }

        return VolleyRules.PickExtras(tool, p.Position, aimDir, Unwrapped(p.Position, first), candidates,
            t => HasAttackLineOfSight(p.Position, t.Feet));
    }

    /// <summary>The shots after the first: each further target takes the full damage, and the others see the shots fly.</summary>
    private void LandVolley(PlayerSession session, ToolProperties tool, Vector3f first, List<VolleyTarget> extras, float damage, Vector3f aimDir)
    {
        if (!VolleyRules.FiresVolley(tool))
        {
            return;
        }

        foreach (var extra in extras)
        {
            LandHit(session, extra.Entity, extra.List, isCreature: false, damage, tool, aimDir);
        }

        var p = session.State;
        var from = new Vector3f(p.Position.X, p.Position.Y + VolleyMuzzleHeight, p.Position.Z);
        for (int shot = 1; shot < tool.MaxTargets; shot++)
        {
            int at = VolleyRules.TargetOfShot(shot, extras.Count + 1);
            var feet = at == 0 ? first : extras[at - 1].Feet;
            var to = new Vector3f(feet.X, feet.Y + VolleyRules.BodyHeight, feet.Z);
            SendFxNearby(NewActionFx(session, FxActionKinds.Shot, HeldItemKey(p), from, to, hit: true, outcome: false),
                from, session, includeActor: false, DeliveryMode.Unreliable);
        }
    }
}
