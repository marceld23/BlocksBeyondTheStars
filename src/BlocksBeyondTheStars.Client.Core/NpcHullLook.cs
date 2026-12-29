// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>
/// The flight view's rules for the hostile ships that fly a real voxel hull (<see cref="SpaceTargeting.IsVoxelHullShipKind"/>:
/// the raider #2357, the hunter shuttle #3097, and since #4435 the Guardian's drones and UFOs, which fly the hulls of the two
/// Guardian ships a player can claim). Presentation only — the hull arrives as the server's "ship_remote" design; without it
/// the entity keeps its hand-built model, and every rule here falls back to what that model always had.
/// </summary>
public static class NpcHullLook
{
    /// <summary>The server's aim check (<c>GameServer.ValidateSpaceAim</c>, boresight): the nose ray may miss a target's
    /// centre by this body radius times its scale…</summary>
    public const float AimBodyRadius = 2.5f;

    /// <summary>…plus this much per unit of distance…</summary>
    public const float AimCorridorPerDistance = 0.1f;

    /// <summary>…and it does not check at all closer than this (point-blank).</summary>
    public const float AimPointBlank = 3f;

    /// <summary>The smallest bracket radius of a hull in the flight frame — the hand-built models' 2.5.</summary>
    public const float MinFrameRadius = 2.5f;

    /// <summary>Whether the entity's model turns to the server's heading (<see cref="NetCombatEntity.Yaw"/>). The raider and
    /// the hunter shuttle always did, their hand-built placeholders too. A drone or UFO only while it shows its hull: the
    /// hand-built drone and saucer spin on their own, and a heading would fight that spin.</summary>
    public static bool FacesCourse(string? kind, bool hullShown)
        => kind == SpaceTargeting.BanditShip || kind == SpaceTargeting.HunterShuttle
           || (hullShown && (kind == SpaceTargeting.Drone || kind == SpaceTargeting.Ufo));

    /// <summary>The explosion size of a destroyed drone or UFO: the hand-built models' 0.9 and 1.2, a little bigger for the
    /// hulls (the drone's is 2.5 flight units across instead of 2.2, the UFO's 4.5 instead of 2.9 — about a raider's size,
    /// whose explosion is 1.5). 0 for every other kind (the flight view keeps its own table for those).</summary>
    public static float ExplosionScale(string? kind, bool hullShown)
    {
        if (kind == SpaceTargeting.Drone)
        {
            return hullShown ? 1.0f : 0.9f;
        }

        return kind == SpaceTargeting.Ufo ? (hullShown ? 1.5f : 1.2f) : 0f;
    }

    /// <summary>The bracket radius of a hull (the target frame, the "target ahead" cone, the scan box): half its longest side
    /// with a little air, at <paramref name="blockScale"/> flight units per block, never below <see cref="MinFrameRadius"/>.
    /// The longest side counts the design's box and the cells themselves — a hull may carry pods outside its box, as the
    /// Guardian drone does.</summary>
    public static float FrameRadius(SpaceShipDesign? design, float blockScale)
    {
        if (design == null)
        {
            return MinFrameRadius;
        }

        var (sx, sy, sz) = CellSpan(design);
        int longest = System.Math.Max(System.Math.Max(design.Width, design.Height), design.Length);
        longest = System.Math.Max(longest, System.Math.Max(sx, System.Math.Max(sy, sz)));
        return System.Math.Max(MinFrameRadius, longest * blockScale * 0.55f);
    }

    /// <summary>The radius of the sphere round a hull's mesh: the farthest cell corner from the middle of its cells' box (the
    /// mesher centres the hull there), at <paramref name="blockScale"/> flight units per block. 0 without cells.</summary>
    public static float HullRadius(SpaceShipDesign? design, float blockScale)
    {
        if (design == null || !TryCellBox(design, out var min, out var max))
        {
            return 0f;
        }

        // The box's middle in cell units (cell x spans x..x+1), as ShipMeshBuilder centres the mesh.
        double cx = (min.X + max.X + 1) * 0.5, cy = (min.Y + max.Y + 1) * 0.5, cz = (min.Z + max.Z + 1) * 0.5;
        double farSq = 0.0;
        for (int i = 0; i < design.X.Length; i++)
        {
            double dx = System.Math.Abs(design.X[i] + 0.5 - cx) + 0.5;
            double dy = System.Math.Abs(design.Y[i] + 0.5 - cy) + 0.5;
            double dz = System.Math.Abs(design.Z[i] + 0.5 - cz) + 0.5;
            farSq = System.Math.Max(farSq, (dx * dx) + (dy * dy) + (dz * dz));
        }

        return (float)(System.Math.Sqrt(farSq) * blockScale);
    }

    /// <summary>How far the nose ray may pass from a target's centre for the client to pick it (boresight, AutoAim off). The
    /// body radius the server checks, grown to the hull's own radius (<see cref="HullRadius"/>; 0 = no hull) — but never past
    /// what the server still takes at its nearest checked distance, so the client never picks a shot the server refuses.</summary>
    public static float AimPickRadius(float scale, float hullRadius)
    {
        float body = AimBodyRadius * System.Math.Max(1f, scale);
        float ceiling = body + (AimCorridorPerDistance * AimPointBlank);
        return System.Math.Max(body, System.Math.Min(hullRadius, ceiling));
    }

    /// <summary>#4435: the Codex portrait's hull of a space enemy that flies a Guardian ship (<see cref="GuardianShips.ForEnemy"/>),
    /// built from the client's own content the way the server builds the flying one (<see cref="ShowcaseMotif.DesignFromLayout"/>);
    /// null for every other enemy and for content without the ship or its layout — the portrait keeps the hand-built model.
    /// #4449: the commander space drone's hull is a layout that is no ship (<see cref="GuardianShips.EnemyOnlyHull"/>).</summary>
    public static SpaceShipDesign? PortraitDesign(GameContent? content, string? enemyKey)
    {
        if (content == null)
        {
            return null;
        }

        if (GuardianShips.EnemyOnlyHull(enemyKey) is { } own)
        {
            var hull = content.GetShipLayout(own);
            return hull == null ? null : ShowcaseMotif.DesignFromLayout(content, hull, "codex:" + own, own);
        }

        string? shipKey = GuardianShips.ForEnemy(enemyKey);
        if (shipKey == null || content.GetShip(shipKey) is not { } ship)
        {
            return null;
        }

        var layout = content.GetShipLayout(ship.Layout);
        return layout == null ? null : ShowcaseMotif.DesignFromLayout(content, layout, "codex:" + shipKey, shipKey);
    }

    /// <summary>The size of the box the cells fill, in blocks per axis (0 without cells).</summary>
    private static (int X, int Y, int Z) CellSpan(SpaceShipDesign design)
        => TryCellBox(design, out var min, out var max)
            ? (max.X - min.X + 1, max.Y - min.Y + 1, max.Z - min.Z + 1)
            : (0, 0, 0);

    /// <summary>The lowest and highest cell of a design on each axis; false without cells (or with broken arrays).</summary>
    private static bool TryCellBox(SpaceShipDesign design, out (int X, int Y, int Z) min, out (int X, int Y, int Z) max)
    {
        min = (int.MaxValue, int.MaxValue, int.MaxValue);
        max = (int.MinValue, int.MinValue, int.MinValue);
        int[]? xs = design.X, ys = design.Y, zs = design.Z; // a design off the wire may carry null arrays
        if (xs is null || ys is null || zs is null || xs.Length == 0 || ys.Length != xs.Length || zs.Length != xs.Length)
        {
            return false;
        }

        for (int i = 0; i < xs.Length; i++)
        {
            min = (System.Math.Min(min.X, xs[i]), System.Math.Min(min.Y, ys[i]), System.Math.Min(min.Z, zs[i]));
            max = (System.Math.Max(max.X, xs[i]), System.Math.Max(max.Y, ys[i]), System.Math.Max(max.Z, zs[i]));
        }

        return true;
    }
}
