// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// Whether a ship's nose points at the escort cruiser's hull (#4739). The cruiser is a long ship: a shot at its bow or its stern
/// passes far from its centre, where every other hostile is measured. Client (which target the trigger picks) and server (which
/// shot it accepts) ask the same question here: does the line from the nose pass the ship's keel line — from stern to bow —
/// within half its width?
/// </summary>
public static class EscortCruiserAim
{
    /// <summary>Extra reach per unit of distance the server allows on top of the hull (the shooter and the cruiser both move
    /// while the shot is on its way). The client allows none. It also covers the drawn model, which eases after the direction the
    /// server has at once: at the stand-off, up to 20 degrees behind, no shot at the visible hull is refused. A model that lags
    /// further (somebody flew past fast) can cost a shot at its outermost ends, and only without auto-aim.</summary>
    public const float CorridorPerDistance = 0.1f;

    /// <summary>Half the flying cruiser's width, height and length in flight units.</summary>
    public static Vector3f HalfSize(StructureTemplate template)
    {
        const float half = EscortCruiserRules.FlightScale * 0.5f;
        return new Vector3f(template.Width * half, template.Height * half, template.Length * half);
    }

    /// <summary>Whether the line from <paramref name="nose"/> along <paramref name="aim"/> meets the hull at
    /// <paramref name="centre"/> whose bow points along <paramref name="facing"/>. <paramref name="corridor"/> is the extra
    /// reach per unit of distance (0 for the hull alone). <paramref name="along"/> is how far ahead the line is nearest to the
    /// keel. False without a direction or a facing.</summary>
    public static bool NoseMeetsHull(Vector3f nose, Vector3f aim, Vector3f centre, Vector3f facing, Vector3f halfSize, float corridor,
        out float along)
    {
        along = 0f;
        float aimLength = Length(aim), faceLength = Length(facing);
        if (aimLength < 1e-3f || faceLength < 1e-3f)
        {
            return false;
        }

        var d = Scale(aim, 1f / aimLength);
        var f = Scale(facing, 1f / faceLength);
        float keel = System.Math.Max(0f, halfSize.Z - halfSize.X); // round ends: the reach carries it to the bow and the stern
        var r = centre - nose;
        float df = Dot(d, f), dr = Dot(d, r), fr = Dot(f, r);

        // The nearest points of the line (t ≥ 0) and the keel (|s| ≤ keel).
        float across = 1f - (df * df);
        float s = across > 1e-5f ? Clamp(((df * dr) - fr) / across, keel) : 0f;
        float t = dr + (df * s);
        if (t <= 0f)
        {
            t = 0f;
            s = Clamp(-fr, keel);
        }

        var gap = new Vector3f(r.X + (f.X * s) - (d.X * t), r.Y + (f.Y * s) - (d.Y * t), r.Z + (f.Z * s) - (d.Z * t));
        along = t;
        return t > 0f && Length(gap) <= halfSize.X + (corridor * Length(r));
    }

    private static float Dot(Vector3f a, Vector3f b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    private static float Length(Vector3f a) => (float)System.Math.Sqrt(Dot(a, a));

    private static Vector3f Scale(Vector3f a, float k) => new(a.X * k, a.Y * k, a.Z * k);

    private static float Clamp(float v, float limit) => System.Math.Max(-limit, System.Math.Min(limit, v));
}
