// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>Authoritative day/night + weather + sun colour for the current planet (World systems).</summary>
public sealed class WorldEnvironment
{
    /// <summary>Time of day, 0..1 (0 = midnight, 0.5 = noon).</summary>
    public float TimeOfDay { get; set; }

    /// <summary>Full day length in seconds (the client advances time locally between updates).</summary>
    public float DayLengthSeconds { get; set; } = 600f;

    /// <summary>Monotonic total elapsed in-game days since world start — the shared, authoritative clock the
    /// client uses to place orbital bodies and compute their sun-lit phase (θ = 2π·SystemTimeDays/OrbitPeriodDays).
    /// Unlike <see cref="TimeOfDay"/> (which wraps 0..1 per day) this keeps counting, so phases drift over days.</summary>
    public double SystemTimeDays { get; set; }

    /// <summary>The active weather state. Ladder: clear / clouds / rain / storm. Events (#900): fog /
    /// ground_fog / drizzle / gale / blizzard / heatwave / acid_rain / ion_storm / meteor_shower /
    /// ember_fall / spore_bloom.</summary>
    public string Weather { get; set; } = "clear";

    /// <summary>0..1 weather strength. Since #900 a continuous envelope (attack → plateau → decay) around a
    /// per-episode peak, not a constant per state — so no two storms come out equally strong.</summary>
    public float Intensity { get; set; }

    /// <summary>How fast <see cref="Intensity"/> is changing, per second. The client extrapolates with it
    /// between the 5 s environment broadcasts, so a swelling storm ramps instead of stepping.</summary>
    public float IntensityRate { get; set; }

    /// <summary>Coarse grouping of <see cref="Weather"/> — "calm", "cloudy", "wet", "violent", "obscuring",
    /// "windy", "exotic". One switch for screen washes, audio beds and the HUD icon.</summary>
    public string WeatherFamily { get; set; } = "calm";

    /// <summary>Wind strength 0..1 (#900): cloud speed, precipitation slant, flora sway, the wind audio bed
    /// and the jetpack drift all scale with it.</summary>
    public float WindSpeed { get; set; }

    /// <summary>Wind direction in radians on the world XZ plane, drifting slowly. Precipitation and blown
    /// dust travel this way.</summary>
    public float WindDirection { get; set; }

    /// <summary>Where this world's season currently sits: 0 = dry season, 1 = wet season. A slow swing over
    /// the shared clock, seeded per world; biases storm likelihood and how fast planted flora regrows.</summary>
    public float SeasonWetness { get; set; } = 0.5f;

    /// <summary>#3041: the world's season (<c>PlanetSeasons</c>: spring, summer, autumn, winter; empty = a world without seasons),
    /// how far into it the year is (0..1) and its warmth in °C (already part of <see cref="Temperature"/>). The client tints
    /// the leaves, frosts the tops and names the season. Additive (contractless): an older client ignores them.</summary>
    public string Season { get; set; } = string.Empty;
    public float SeasonProgress { get; set; }
    public float SeasonWarmth { get; set; }

    /// <summary>#3994: how strongly the player's place feels its season, 0..1 — 1 on a planet without hemispheres, fading to 0
    /// in the tropics and at the torus seam of a planet with them (<c>PlanetSeasons.HemisphereStrength</c>). An older server
    /// sends none, which reads as the default 1.</summary>
    public float SeasonStrength { get; set; } = 1f;

    /// <summary>#3994: <c>north</c> or <c>south</c> on a planet with opposite hemispheres, empty otherwise.</summary>
    public string SeasonHemisphere { get; set; } = string.Empty;

    /// <summary>#3993: the planet's season cycle (<c>SeasonProfiles</c>: four, two, rain, one; empty = none or an older
    /// server, read as four).</summary>
    public string SeasonCycle { get; set; } = string.Empty;

    /// <summary>Air temperature at the player, in °C (base per world + weather + day/night). Shown in the HUD.</summary>
    public float Temperature { get; set; } = 15f;

    /// <summary>Active precipitation form: none / rain / drizzle / sleet / snow / hail / ash / sandstorm /
    /// dust / acid / meteor / spores (climate- and event-driven).</summary>
    public string Precipitation { get; set; } = "none";

    /// <summary>Sun/star light colour, packed 0xRRGGBB.</summary>
    public int SunColor { get; set; } = 0xFFF6E8;

    /// <summary>#4720: how bright this world's day is by its distance from the star (<c>Shared.World.SunDistance</c>), a factor on
    /// the linear light: above 1 near the star, below 1 far out. Display only. Additive: an older client ignores it, an older
    /// server sends none, which reads as 1 — every world as bright as before.</summary>
    public float DayLevel { get; set; } = 1f;

    /// <summary>Base cloud tint for this planet, packed 0xRRGGBB (storms darken it on the client).</summary>
    public int CloudColor { get; set; } = 0xEDEFF2;

    /// <summary>This world's daytime sky/atmosphere base hue, packed 0xRRGGBB. Worlds WITH an atmosphere
    /// (not <see cref="SpaceSky"/>) get a seeded per-world colour spanning blue→green→yellow→red, so the sky
    /// isn't always blue. The client uses it as the daytime sky base (and thus fog/ambient/reflections follow).
    /// Airless bodies show a space sky and ignore this.</summary>
    public int SkyColor { get; set; } = 0x8CBFF2;

    /// <summary>The planet's uniform flora base hue, packed 0xRRGGBB. All flora on the planet is desaturated
    /// to its texture luminance and re-tinted by this colour, so a world's plant life shares one base colour
    /// (green / brown / pink / purple …) regardless of the underlying tile. White = no tint.</summary>
    public int FloraTint { get; set; } = 0xFFFFFF;

    /// <summary>This world's water colour, packed 0xRRGGBB (#1758, school club wave 3), read only when
    /// <see cref="WaterTintMode"/> is 1. Additive: an older client ignores it, an older server sends the default.</summary>
    public int WaterTint { get; set; } = 0x336BD9;

    /// <summary>How the client colours the water (#1758): 0 = the classic blue (every existing world), 1 = multiply
    /// <see cref="WaterTint"/> in, 2 = static rainbow bands by position (the rainbow planet). Additive.</summary>
    public int WaterTintMode { get; set; }

    /// <summary>This world's walkable east–west circumference in blocks (longitude wrap + day/night span).
    /// Varies by body size — asteroids small, planets large — so the client wraps/renders at the right size.</summary>
    public int Circumference { get; set; } = 6000;

    /// <summary>Latitude (Z) bound from the equator (the invisible pole barrier), = Circumference / 4.</summary>
    public int LatitudeLimit { get; set; } = 1500;

    /// <summary>0..1 cloud cover for this planet (frequency + thickness; 0 = clear skies).</summary>
    public float CloudDensity { get; set; } = 0.45f;

    /// <summary>0..1 how thick/hazy the air is — drives the volumetric fog density (denser air → shorter view
    /// distance) and, server-side, the chance of fog weather. 0 on airless bodies.</summary>
    public float AtmosphereDensity { get; set; } = 0.4f;

    /// <summary>#3269: this world's mist profile (<c>Shared.World.MistProfiles</c>) — how much valley mist it breeds at its
    /// best hour, 0..1 (0 = none; airless and space-sky worlds). Seeded per world from the type's <c>mist</c> value, so two
    /// worlds of one type differ. Additive (contractless): an older server sends the default, the old general value.</summary>
    public float MistAmount { get; set; } = 0.45f;

    /// <summary>#3269: the colour of this world's mist and cloud fog, packed 0xRRGGBB; −1 = no colour of its own, the mist
    /// takes the sky colour (what every world did before, and what an older server sends).</summary>
    public int MistColor { get; set; } = -1;

    /// <summary>#3269/#3271: 0..1 how torn the mist is — 0 a smooth blanket, 1 ragged wisps with clear gaps between them.</summary>
    public float MistWispiness { get; set; } = 0.5f;

    /// <summary>#3269/#3272: the cloud band at altitude, absolute world Y. Between <see cref="CloudBaseY"/> and
    /// <see cref="CloudTopY"/> the camera stands inside the clouds when the weather brings them; above the top a sea of
    /// clouds lies below. <see cref="CloudTopY"/> ≤ <see cref="CloudBaseY"/> = no band (airless worlds, an older server).</summary>
    public float CloudBaseY { get; set; }

    /// <summary>The top of the cloud band, see <see cref="CloudBaseY"/>.</summary>
    public float CloudTopY { get; set; }

    /// <summary>#3269 follow-up: 0..1 the share of <see cref="MistAmount"/> that never burns off — the world is always hazy,
    /// the haze swelling and thinning slowly and the view kept short (the gas giants). 0 = the mist comes and goes with the
    /// hour and the weather (every other world, and what an older server sends).</summary>
    public float MistFloor { get; set; }

    /// <summary>Whether the planet's atmosphere is breathable (no suit-oxygen drain on the surface).</summary>
    public bool Breathable { get; set; }

    /// <summary>Space sky on the surface (black + stars) — landable asteroids / airless bodies.</summary>
    public bool SpaceSky { get; set; }

    /// <summary>Active planet/biome key (e.g. "jungle", "desert", "ice", "lava") for client ambience.</summary>
    public string Biome { get; set; } = "rock";

    /// <summary>This world's gravity multiplier (1.0 = Earth-like baseline). Seeded per world from its size class
    /// (asteroids feather-light, moons low, planets full — occasionally heavy), so worlds feel physically
    /// different. The client scales jump height, walk speed, jetpack thrust and the fall-damage threshold from
    /// it; a ≥1-block jump is always preserved (lighter worlds jump higher, heavier worlds walk slower).</summary>
    public float GravityFactor { get; set; } = 1.0f;

    /// <summary>#4760: the world's total play time in seconds as the server counts it, so the client's HUD total cannot
    /// drift from the one the save keeps. 0 from an older server: the client then counts on its own from the join.</summary>
    public long PlaytimeSeconds { get; set; }
}

/// <summary>One predicted weather episode: what is coming, when it starts and how long it holds.</summary>
public sealed class WeatherForecastEntry
{
    /// <summary>The predicted state key (same vocabulary as <see cref="WorldEnvironment.Weather"/>).</summary>
    public string State { get; set; } = "clear";

    /// <summary>Seconds from now until this episode begins.</summary>
    public float StartsInSeconds { get; set; }

    /// <summary>How long the episode is expected to hold, in seconds.</summary>
    public float DurationSeconds { get; set; }
}

/// <summary>
/// Server → client: the sky ahead (#900), as read by the weather scanner. Carries what is happening now,
/// the next few episodes, and how far off the nearest front is — enough to decide whether to set out or
/// sit this one out.
/// </summary>
public sealed class WeatherForecast
{
    /// <summary>The state right where the player is standing.</summary>
    public string Current { get; set; } = "clear";

    /// <summary>Seconds until the current episode gives way to the next.</summary>
    public float CurrentEndsInSeconds { get; set; }

    /// <summary>The coming episodes, soonest first.</summary>
    public List<WeatherForecastEntry> Upcoming { get; set; } = new();

    /// <summary>Blocks to the nearest weather front's edge, or −1 when this world carries none.</summary>
    public float FrontDistance { get; set; } = -1f;

    /// <summary>Where this world's season sits, 0 (dry) .. 1 (wet).</summary>
    public float SeasonWetness { get; set; } = 0.5f;
}
