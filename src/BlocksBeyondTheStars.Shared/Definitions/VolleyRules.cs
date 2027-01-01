// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4929: whom one press of a weapon with several shots hits (<see cref="ToolProperties.MaxTargets"/>, the Aquaris Stone
/// Triangle). The target the player aims at always comes first and is chosen as for every weapon; the others are the nearest
/// hostile machines and robbers within <see cref="ConeHalfAngleDegrees"/> of the aim, in range and in clear sight. Never an
/// animal, a pet, a companion, a resident or a player: a shot nobody aimed must not hit somebody who did nothing. The server
/// hits by this rule and the shooter's client draws by it, so both name the same targets.
/// </summary>
public static class VolleyRules
{
    /// <summary>How far from the aim (degrees) a further target may stand.</summary>
    public const float ConeHalfAngleDegrees = 30f;

    /// <summary>The eye above the shooter's feet, as in the server's aim check.</summary>
    public const float EyeHeight = 1.5f;

    /// <summary>The middle of a target's body above its feet, as in the server's aim check.</summary>
    public const float BodyHeight = 0.9f;

    private const float MinAimSquared = 0.0001f;

    /// <summary>Whether one press of this tool sends several shots.</summary>
    public static bool FiresVolley(ToolProperties? tool) => tool is { Kind: ToolKind.Weapon, MaxTargets: > 1 };

    /// <summary>Whether a machine or a robber may be a further target. A guardian giant is not: it has its own armour and is
    /// aimed at on purpose.</summary>
    /// <param name="hostile">It fights (a robber who still talks, a beaten training robot or a fleeing one does not).</param>
    /// <param name="giant">A guardian giant.</param>
    /// <param name="down">It lies on the ground or is powered down.</param>
    public static bool MayBeExtra(bool hostile, bool giant, bool down) => hostile && !giant && !down;

    /// <summary>Which target the shot with this number flies to: one each, and the shots left over go to the first again.</summary>
    public static int TargetOfShot(int shot, int targets) => shot < targets ? shot : 0;

    /// <summary>The further targets of one press, the nearest first, at most <see cref="ToolProperties.MaxTargets"/> − 1.</summary>
    /// <param name="tool">The weapon.</param>
    /// <param name="shooter">The shooter's feet.</param>
    /// <param name="aim">Where the shooter looks (any length). Without an aim the line to the first target counts.</param>
    /// <param name="first">The feet of the target the player aimed at.</param>
    /// <param name="candidates">Everything that may be hit (<see cref="MayBeExtra"/>) without the first target, feet positions in
    /// the shooter's frame: the short way round the world's seam.</param>
    /// <param name="inSight">Whether a shot reaches the candidate. Asked last and only for those that fit, because it walks
    /// through the blocks.</param>
    public static List<T> PickExtras<T>(ToolProperties tool, Vector3f shooter, Vector3f aim, Vector3f first,
        IEnumerable<(T Target, Vector3f Feet)> candidates, Func<T, bool> inSight)
    {
        var picked = new List<T>();
        if (!FiresVolley(tool))
        {
            return picked;
        }

        var eye = new Vector3f(shooter.X, shooter.Y + EyeHeight, shooter.Z);
        var look = LengthSquared(aim) >= MinAimSquared ? aim : Body(first) - eye;
        double minCos = Math.Cos(ConeHalfAngleDegrees * Math.PI / 180.0);
        double lookLength = Math.Sqrt(LengthSquared(look));
        var fitting = new List<(T Target, float DistSq)>();
        foreach (var (target, feet) in candidates)
        {
            if (shooter.DistanceSquared(feet) > tool.Range * tool.Range)
            {
                continue;
            }

            var to = Body(feet) - eye;
            double length = Math.Sqrt(LengthSquared(to));
            double dot = (look.X * to.X) + (look.Y * to.Y) + (look.Z * to.Z);
            if (lookLength > 0.0 && dot >= minCos * length * lookLength)
            {
                fitting.Add((target, shooter.DistanceSquared(feet)));
            }
        }

        fitting.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));
        foreach (var (target, _) in fitting)
        {
            if (picked.Count >= tool.MaxTargets - 1)
            {
                break;
            }

            if (inSight(target))
            {
                picked.Add(target);
            }
        }

        return picked;
    }

    private static Vector3f Body(Vector3f feet) => new(feet.X, feet.Y + BodyHeight, feet.Z);

    private static float LengthSquared(Vector3f v) => (v.X * v.X) + (v.Y * v.Y) + (v.Z * v.Z);
}
