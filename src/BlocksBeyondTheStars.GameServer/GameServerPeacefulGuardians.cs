// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

public sealed partial class CombatEntity
{
    /// <summary>#4675: the velocity of a Guardian machine that keeps its distance from a pilot it leaves alone.</summary>
    public Vector3f PeacefulVelocity { get; set; }
}

/// <summary>The server's side of <see cref="PeacefulGuardianSystem"/> (#4675): its host. No state here (ADR 0019).</summary>
public sealed partial class GameServer : IPeacefulGuardianHost
{
    /// <summary>The hint VEGA gives a Sandbox pilot when a Guardian ship first comes near (<c>vega.hint.guardians_sandbox</c>).</summary>
    internal const string SandboxGuardiansHint = "guardians_sandbox";

    bool IPeacefulGuardianHost.MayHunt(string pilotId, CombatEntity hostile) => SpaceQuarry(pilotId, hostile);

    float IPeacefulGuardianHost.ShipLength(SpaceInstance instance, string pilotId) => LongestSide(instance, "ship:" + pilotId);

    float IPeacefulGuardianHost.HullLength(SpaceInstance instance, CombatEntity machine)
        => LongestSide(instance, RaiderStructureId(machine.Id));

    void IPeacefulGuardianHost.AddBodies(SpaceInstance instance, List<KeepAwaySolid> into)
    {
        if (_galaxy?.FindBody(InstanceBodyId(instance)) is not { } home)
        {
            return;
        }

        foreach (var body in _galaxy.AllBodies())
        {
            if (body.SystemId == home.SystemId && body.Kind is CelestialKind.Planet or CelestialKind.Moon
                && TraderBodyInScene(instance, body.Id, out var centre, out float radius))
            {
                into.Add(new KeepAwaySolid(new Vector3(centre.X, centre.Y, centre.Z), radius + SystemBodyLayout.KeepOutMargin, Vector3.Zero));
            }
        }
    }

    void IPeacefulGuardianHost.ExplainPeace(string pilotId, CombatEntity machine)
    {
        if (FindSessionByPlayerId(pilotId) is not { } pilot)
        {
            return;
        }

        if (InSandbox(pilot))
        {
            ShipAiHintOnce(pilot, SandboxGuardiansHint);
        }
        else if (_guardianTruceSystem.Spares(pilot, machine))
        {
            _guardianTruceSystem.NoteSpared(pilot);
        }
    }

    private bool InSandbox(PlayerSession pilot) => Rules.ModeFor(pilot.State.ModeOverride) == GameMode.Creative;

    private static float LongestSide(SpaceInstance instance, string structureId)
        => instance.Structures.TryGetValue(structureId, out var hull) ? System.Math.Max(hull.Width, hull.Length) : 0f;
}
