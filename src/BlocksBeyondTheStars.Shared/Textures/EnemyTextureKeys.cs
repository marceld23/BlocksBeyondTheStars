// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Textures;

/// <summary>
/// The texture keys of the Guardian's machines on the ground (#4902, Justus: "one should be able to edit the solid enemies
/// too"): <c>enemy_&lt;look&gt;_&lt;surface&gt;</c>. A <b>look</b> is a machine with plates of its own, named after its enemy key;
/// machines that wear the same plates share one (<see cref="LookOf"/>). A <b>surface</b> is what those plates are made of:
/// plates, joints, trim, on some red stripes, on the spider its tank. The build ships no tile for them — a machine without one
/// keeps its look, which starts from the shared circuit plating <see cref="AllPlating"/>. The client draws them
/// (<c>EnemyTextures</c>), the texture editor lists them, the server lets a world publish them.
/// </summary>
public static class EnemyTextureKeys
{
    public const string Prefix = "enemy_";

    /// <summary>The circuit plating every Guardian machine starts from — the one tile the build ships (#1338).</summary>
    public const string AllPlating = "enemy_robot";

    public const string Plates = "plates";
    public const string Joints = "joints";
    public const string Trim = "trim";
    public const string Stripe = "stripe";
    public const string Tank = "tank";

    private static readonly string[] Body = { Plates, Joints, Trim };
    private static readonly string[] Striped = { Plates, Joints, Trim, Stripe };
    private static readonly string[] Tanked = { Plates, Joints, Trim, Tank };

    /// <summary>The machines with plates of their own, in the editor's order.</summary>
    public static readonly IReadOnlyList<string> Looks = new[]
    {
        EnemyCatalog.GuardianRobot, EnemyCatalog.GuardianJetpack, EnemyCatalog.Hunter, EnemyCatalog.CoreGuard,
        EnemyCatalog.TrainingGuardian, EnemyCatalog.ScanDrone, EnemyCatalog.ScanDroneCommander, EnemyCatalog.TankSpider,
    };

    /// <summary>The look an enemy wears: the laser robot the robot's, the legionary the hunter's, the Archive Guardian the core
    /// guard's, every other machine its own.</summary>
    public static string LookOf(string enemyKey) => enemyKey switch
    {
        EnemyCatalog.GuardianLaser => EnemyCatalog.GuardianRobot,
        EnemyCatalog.Legionary => EnemyCatalog.Hunter,
        EnemyCatalog.ArchiveGuard => EnemyCatalog.CoreGuard,
        _ => enemyKey,
    };

    /// <summary>The surfaces of a look (empty for anything else).</summary>
    public static IReadOnlyList<string> SurfacesOf(string look)
        => !IsLook(look) ? Array.Empty<string>()
            : look is EnemyCatalog.GuardianJetpack or EnemyCatalog.TrainingGuardian ? Striped
            : look == EnemyCatalog.TankSpider ? Tanked
            : Body;

    public static string KeyOf(string look, string surface) => Prefix + look + "_" + surface;

    /// <summary>Every key, the shared plating first.</summary>
    public static IEnumerable<string> All
    {
        get
        {
            yield return AllPlating;
            foreach (string look in Looks)
            {
                foreach (string surface in SurfacesOf(look))
                {
                    yield return KeyOf(look, surface);
                }
            }
        }
    }

    /// <summary>The look and the surface a key names; false for the shared plating and for any other key.</summary>
    public static bool TryParse(string? key, out string look, out string surface)
    {
        foreach (string l in Looks)
        {
            foreach (string s in SurfacesOf(l))
            {
                if (key == KeyOf(l, s))
                {
                    look = l;
                    surface = s;
                    return true;
                }
            }
        }

        look = surface = string.Empty;
        return false;
    }

    /// <summary>A key of this family, the shared plating included.</summary>
    public static bool IsKey(string? key) => key == AllPlating || TryParse(key, out _, out _);

    private static bool IsLook(string look)
    {
        foreach (string l in Looks)
        {
            if (l == look)
            {
                return true;
            }
        }

        return false;
    }
}
