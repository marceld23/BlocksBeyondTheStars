// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Flight;

/// <summary>Which machine flies: it decides cruise height and speed. The server always checks with <see cref="Desktop"/>.</summary>
public enum FlightTier : byte
{
    /// <summary>Graphics High and Medium.</summary>
    Desktop,

    /// <summary>Graphics Low and Potato.</summary>
    DesktopLow,

    /// <summary>The browser, phones and tablets.</summary>
    Browser,
}

/// <summary>The heights and speeds one flight is held to (<see cref="AtmosphereFlightRules.LimitsFor"/>).</summary>
public readonly struct AirFlightLimits
{
    public AirFlightLimits(float cruiseTop, float fast, float slow, float cap)
    {
        CruiseTop = cruiseTop;
        Fast = fast;
        Slow = slow;
        Cap = cap;
    }

    /// <summary>The top of the cruise height over ground (blocks); it begins at <see cref="AtmosphereFlightRules.CruiseBottom"/>.</summary>
    public float CruiseTop { get; }

    /// <summary>Top speed with boost at <see cref="AtmosphereFlightRules.FastFrom"/> and higher (blocks per second).</summary>
    public float Fast { get; }

    /// <summary>Top speed with boost at <see cref="AtmosphereFlightRules.SlowBelow"/> and lower.</summary>
    public float Slow { get; }

    /// <summary>What no ship passes here: <see cref="AtmosphereFlightRules.SmallBodyMaxSpeed"/> over a small body, else
    /// <see cref="float.MaxValue"/>.</summary>
    public float Cap { get; }
}

/// <summary>
/// The rules of flying over a planet (#4790) that the server checks and the client's flight model follows. Heights are blocks
/// over the ground unless a name says otherwise, speeds are blocks per second.
/// </summary>
public static class AtmosphereFlightRules
{
    // ---- Speed ----

    /// <summary>At this height over ground and lower the slow top speed counts.</summary>
    public const float SlowBelow = 30f;

    /// <summary>From this height over ground on the fast top speed counts; between the two it grows evenly.</summary>
    public const float FastFrom = 60f;

    /// <summary>The bottom of the cruise height over ground.</summary>
    public const float CruiseBottom = 60f;

    /// <summary>Bodies with a smaller circumference are small bodies.</summary>
    public const int SmallBodyCircumference = 2000;

    /// <summary>The top speed over a small body, whatever the ship.</summary>
    public const float SmallBodyMaxSpeed = 25f;

    // ---- Heights ----

    /// <summary>The ceiling lies this far above the atmosphere line or the highest terrain, whichever is higher.</summary>
    public const float CeilingMargin = 60f;

    /// <summary>A dive starts this far below the ceiling.</summary>
    public const float EntryBelowCeiling = 40f;

    /// <summary>The speed a dive starts with.</summary>
    public const float EntrySpeed = 30f;

    /// <summary>The way into orbit is open from this far below the ceiling on.</summary>
    public const float ClimbBand = 10f;

    /// <summary>The pose check lets a ship this far above the ceiling.</summary>
    public const float OverCeiling = 40f;

    /// <summary>No ship comes lower than this over the ground. It wins over the ceiling.</summary>
    public const float MinOverGround = 3f;

    /// <summary>Within this distance (on the map) of the pilot's own place, held spot or reserved pad the server does not check
    /// <see cref="MinOverGround"/>: a ship on a pad in a pit is lower than that.</summary>
    public const float FloorFreeRange = 48f;

    // ---- Dive and climb ----

    /// <summary>The highest latitude a dive arrives at.</summary>
    public const float MaxEntryLatitudeDegrees = 60f;

    /// <summary>A dive whose world makes no progress for this long goes back to orbit.</summary>
    public const double EntryStallSeconds = 60;

    /// <summary>The server waits this long after the dive intent for the client's clouds to close, then it moves the player.
    /// Longer than the longest glow and the closing clouds together, with room for a slow machine.</summary>
    public const double CoverWaitSeconds = 14;

    /// <summary>A climb comes out at least this far above the radius of the home body in the space scene.</summary>
    public const float OrbitShellMin = 10f;

    /// <summary>A climb comes out at most this far above the radius of the home body in the space scene.</summary>
    public const float OrbitShellMax = 50f;

    // ---- Pose messages and their check ----

    /// <summary>Pose messages per second while the ship moves.</summary>
    public const double PoseHz = 10;

    /// <summary>Pose messages per second while the ship hovers.</summary>
    public const double HoverPoseHz = 2;

    /// <summary>Lists of the flying ships per second.</summary>
    public const double FlyingShipsHz = 10;

    /// <summary>A pose may be as far from the last one as the top speed times this times the time between them …</summary>
    public const float PoseSpeedFactor = 1.5f;

    /// <summary>… plus this many blocks.</summary>
    public const float PoseSlack = 24f;

    /// <summary>The shortest time between two poses the check counts with.</summary>
    public const double PoseMinSeconds = 0.05;

    /// <summary>The longest time between two poses the check counts with.</summary>
    public const double PoseMaxSeconds = 2;

    /// <summary>The server corrects a pilot at most once in this time.</summary>
    public const double CorrectionMinSeconds = 0.5;

    // ---- Landing ----

    /// <summary>The landing ring shows below this height over ground …</summary>
    public const float RingHeight = 60f;

    /// <summary>… and below this speed.</summary>
    public const float RingSpeed = 20f;

    /// <summary>The ring changes at most this often per second.</summary>
    public const double RingHz = 4;

    /// <summary>How far (on the map) a ship may be from its free spot when it touches down.</summary>
    public const float SpotTouchdownRange = 24f;

    /// <summary>How far (on the map) a ship may be from its landing pad when it touches down.</summary>
    public const float PadTouchdownRange = 48f;

    /// <summary>How far above its rest place a ship may be when it touches down: the landing film of a tall hull starts higher
    /// than 60 blocks.</summary>
    public const float TouchdownHeight = 160f;

    /// <summary>How long a held spot or a reserved pad stays the pilot's.</summary>
    public const double ReservationSeconds = 90;

    /// <summary>The client renews a held spot or a reserved pad this often.</summary>
    public const double ReservationRenewSeconds = 30;

    // ---- Map ----

    /// <summary>The map is uncovered this far around a ship at <see cref="CruiseBottom"/> and lower.</summary>
    public const int SeeRadiusLow = 128;

    /// <summary>The map is uncovered this far around a ship at <see cref="SeeRadiusFullHeight"/> and higher.</summary>
    public const int SeeRadiusHigh = 384;

    /// <summary>The height over ground from which <see cref="SeeRadiusHigh"/> counts.</summary>
    public const float SeeRadiusFullHeight = 250f;

    /// <summary>The map is uncovered from the air this often per second.</summary>
    public const double SeeHz = 1;

    /// <summary>The heights and speeds of a machine, over a small body or not.</summary>
    public static AirFlightLimits LimitsFor(FlightTier tier, bool smallBody)
    {
        float cap = smallBody ? SmallBodyMaxSpeed : float.MaxValue;
        return tier switch
        {
            FlightTier.Browser => new AirFlightLimits(120f, 45f, 25f, cap),
            FlightTier.DesktopLow => new AirFlightLimits(200f, 80f, 40f, cap),
            _ => new AirFlightLimits(250f, 100f, 40f, cap),
        };
    }

    /// <summary>The top speed with boost: slow at <see cref="SlowBelow"/> and lower, fast at <see cref="FastFrom"/> and higher,
    /// even in between; times the ship factor and never over the cap.</summary>
    public static float MaxSpeed(in AirFlightLimits limits, float heightOverGround, float shipFactor)
    {
        float share = Math.Clamp((heightOverGround - SlowBelow) / (FastFrom - SlowBelow), 0f, 1f);
        return Math.Min((limits.Slow + (limits.Fast - limits.Slow) * share) * shipFactor, limits.Cap);
    }

    /// <summary>What a ship's flight speed (<c>data/ships.json</c>, 1 = ordinary) makes of the top speed in the air: 0.8 to 1.2.</summary>
    public static float ShipFactor(float flightSpeed) => Math.Clamp(1f + (flightSpeed - 1f) * 0.4f, 0.8f, 1.2f);

    /// <summary>Whether a body of this circumference is flown over slowly.</summary>
    public static bool IsSmallBody(int circumference) => circumference < SmallBodyCircumference;

    /// <summary>The highest a ship flies over a body (a world height, not a height over ground).</summary>
    public static float Ceiling(float atmosphereHeight, int highestTerrain)
        => Math.Max(atmosphereHeight, highestTerrain) + CeilingMargin;

    /// <summary>The latitude a dive arrives at: <paramref name="z"/> on the canonical band, held within
    /// <see cref="MaxEntryLatitudeDegrees"/> of the equator (the band spans 180 degrees).</summary>
    public static int ClampEntryZ(int z, int circumference)
    {
        int period = WorldConstants.LatitudePeriodFor(circumference);
        if (period <= 0)
        {
            return 0;
        }

        int limit = (int)(period * (MaxEntryLatitudeDegrees / 180f));
        return Math.Clamp(WorldConstants.WrapZ(z, circumference), -limit, limit);
    }

    /// <summary>How far around the ship the map is uncovered: <see cref="SeeRadiusLow"/> to <see cref="SeeRadiusHigh"/>, growing
    /// evenly with the height over ground.</summary>
    public static int SeeRadius(float heightOverGround)
    {
        float share = Math.Clamp((heightOverGround - CruiseBottom) / (SeeRadiusFullHeight - CruiseBottom), 0f, 1f);
        return (int)Math.Round(SeeRadiusLow + (SeeRadiusHigh - SeeRadiusLow) * share);
    }

    /// <summary>Whether a ship can dive into a body: a planet, a moon or a landable asteroid whose world has ground, but never the
    /// Guardian core. <paramref name="kind"/> is a <see cref="CelestialKind"/> as text; stations, wrecks and debris fields are
    /// flown to, not into.</summary>
    public static bool CanDiveInto(string? bodyId, string? kind, PlanetType? planet)
        => planet is { Void: false }
           && FixedSystemRules.KindOf(kind) is not null
           && !string.Equals(bodyId, FixedSystemRules.GuardianCoreBodyId, StringComparison.Ordinal);
}
