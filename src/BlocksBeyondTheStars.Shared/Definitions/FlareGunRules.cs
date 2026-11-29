// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4104–#4108: the Signal Pistol's fixed rules, shared by the server (which aims, checks and rolls the firework) and the
/// client (which flies the rocket and draws the burst). The tunable numbers of the pistol itself — its suit energy per shot
/// and its reload — are the item's tool data in <c>data/items.json</c>.
/// </summary>
public static class FlareGunRules
{
    /// <summary>The Signal Pistol's item key. It ends in <c>_gun</c>, so the hand holds and draws it like a gun.</summary>
    public const string ItemKey = "flare_gun";

    /// <summary>The reload when the item data carries no <c>cooldownSeconds</c>.</summary>
    public const double DefaultCooldownSeconds = 10.0;

    /// <summary>A shot never leaves flatter than this above the horizon: aimed lower, it keeps its heading and rises at
    /// this angle — nobody fires a firework into somebody's face.</summary>
    public const float MinElevationDegrees = 60f;

    /// <summary>The random spread of a shot around the clamped direction, in degrees.</summary>
    public const float SpreadDegrees = 4f;

    /// <summary>The burst point lies this far along the path at the least …</summary>
    public const float BurstMinDistance = 36f;

    /// <summary>… and at the most (the server picks between them).</summary>
    public const float BurstMaxDistance = 46f;

    /// <summary>How far below a roof that stopped the rocket it pops (a fraction of a block, so the pop is in the air).</summary>
    public const float CeilingClearance = 0.6f;

    /// <summary>The rocket's speed in blocks per second — the client's flight time is the path length over this.</summary>
    public const float RocketSpeed = 30f;

    /// <summary>The shortest flight the client draws (a pop right under a low roof still shows the rocket leave).</summary>
    public const float MinFlightSeconds = 0.15f;

    /// <summary>Every player on the body within this many blocks of the burst gets the firework drawn — wider than the
    /// 96-block reach of other effects, because it is a signal meant to be seen from afar.</summary>
    public const float AudienceRadius = 320f;

    /// <summary>#4107: awake villagers within this many blocks of a burst look up at it.</summary>
    public const float NpcLookRange = 64f;

    /// <summary>#4107: at most this many villagers look up at one burst, the nearest first.</summary>
    public const int NpcLookMax = 12;

    /// <summary>#4107: how long a villager stands and looks up.</summary>
    public const double NpcLookSeconds = 4.0;

    /// <summary>#4107: a villager looks up at most once in this many seconds (a show does not freeze a village).</summary>
    public const double NpcLookGapSeconds = 10.0;

    /// <summary>The launch whistle (<c>Resources/audio</c>).</summary>
    public const string LaunchCue = "flare_launch";

    /// <summary>The burst's boom.</summary>
    public const string BurstCue = "firework_burst";

    /// <summary>The crackle of the glitter stage.</summary>
    public const string CrackleCue = "firework_crackle";

    /// <summary>The flight time of a rocket over <paramref name="distance"/> blocks.</summary>
    public static float FlightSeconds(float distance)
        => System.Math.Max(MinFlightSeconds, distance / RocketSpeed);

    /// <summary>
    /// The direction a shot aimed along (<paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>) leaves in:
    /// the aim itself (normalised) when it is at least <see cref="MinElevationDegrees"/> above the horizon, else the
    /// same heading raised to that angle; straight up for a zero aim or one straight down.
    /// </summary>
    public static (float X, float Y, float Z) LaunchDirection(float dx, float dy, float dz)
    {
        double h = System.Math.Sqrt(((double)dx * dx) + ((double)dz * dz));
        double len = System.Math.Sqrt((h * h) + ((double)dy * dy));
        if (len < 1e-5 || !double.IsFinite(len))
        {
            return (0f, 1f, 0f);
        }

        double min = MinElevationDegrees * System.Math.PI / 180.0;
        if (System.Math.Atan2(dy, h) >= min - 1e-6)
        {
            return ((float)(dx / len), (float)(dy / len), (float)(dz / len));
        }

        if (h < 1e-5)
        {
            return (0f, 1f, 0f); // aimed straight down: up it goes
        }

        double cos = System.Math.Cos(min), sin = System.Math.Sin(min);
        return ((float)(dx / h * cos), (float)sin, (float)(dz / h * cos));
    }
}
