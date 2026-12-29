// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Fixed, pre-planned landing pads (item 38). Each body has a deterministic set of landing pads — a
/// seeded-random count within its size-class range (asteroids fewest, moons more, planets most) scattered
/// across BOTH longitude and latitude, nudged onto dry land. Pads are <b>communal</b>: occupancy is
/// <b>live</b> — a pad counts as taken
/// only while a player is standing on the body (not flown off to space), so it frees the moment they leave.
/// Landing lets the player pick a free pad; a body whose pads are all occupied is <b>full</b> and refuses
/// landing. No one may build on a pad (the pad is reserved); the ship is PLACED on the player's pad as a
/// structure object (ship-as-object) and the pad terrain is levelled by worldgen.
/// </summary>
public sealed partial class GameServer
{
    private const int LandingPadRadius = 8;       // one generous size — a 17×17 square clears every ship (self-built up to 15×15)
    private const int PadClearanceHeight = 16;    // reserve only the landing volume above the pad, not the whole sky

    /// <summary>A fixed landing pad on a body. Deterministic from the body seed; no owner (communal).</summary>
    internal sealed class LandingPad
    {
        public int Index;
        public int CenterX;
        public int CenterZ;
        public int CenterY;                       // ground height at the pad (the reserved volume sits just above it)
        public int Radius = LandingPadRadius;

        /// <summary>The pad footprint lies under water — the seabed fallback (#1454): the ship parks in a dry
        /// shaft on the sea floor. The chooser marks these so a player can pick a dry pad instead.</summary>
        public bool Wet;

        /// <summary>Blocks of water above a <see cref="Wet"/> pad's ground (0 when dry) — the chooser shows
        /// it (#1622) so a 4-block wade and an 80-block shaft read differently.</summary>
        public int Depth;

        /// <summary>The generator raises an islet under this pad instead of sinking it to the seabed
        /// (#1453/#1619): every all-water pad in water deeper than <see cref="ShallowSeabedDepth"/>, on any
        /// world with a water sea. Only shallow water still parks the ship on the seabed.</summary>
        public bool Islet;

        /// <summary>A pad planned by the pre-generation-2 rules (#1665): the longitude-only march, the rolled
        /// ocean-world islet two blocks over the sea with the plain sand-mound shape. Saves created before the
        /// ocean-pad wave keep these, so their pads — and the ships and bases beside them — never move.</summary>
        public bool Classic;

        /// <summary>The footprint stands in lava and no islet covers it (terrain generation 7 and older, whose pads
        /// never move): the worldgen shear left a shaft with lava walls — "landed in the lava" (2026-09-15). Ranked
        /// last, refused as an explicit choice while another pad is free, and a ship parked on it moves on load.</summary>
        public bool Molten;

        /// <summary>A generation-8 islet raised over lava (built from basalt, see
        /// <see cref="BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten.Molten"/>).</summary>
        public bool LavaIslet;

        /// <summary>A metal deck over the gas sea (#2112, the gas giant): every pad of a gas world is one
        /// (see <see cref="BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten.Deck"/>).</summary>
        public bool Deck;

        /// <summary>A player-built base pad (#3069) handed out by <see cref="PlayerPad"/>: <see cref="Index"/> is -1, the
        /// centre is the pad block's cell and <see cref="CenterY"/> its height (the ship's floor stands one above).</summary>
        public bool BasePad;

        /// <summary>A spot a pilot chose in open land (#4795): <see cref="Index"/> is -1 and <see cref="CenterY"/> the deck
        /// height, one below the hull — the ship stands on legs there.</summary>
        public bool FreeSpot;

        /// <summary>A field-for-field copy (#4300): the process-wide pad results hand every server pads of its own.</summary>
        public LandingPad Copy() => (LandingPad)MemberwiseClone();
    }

    /// <summary>How far above the sea an islet pad's surface sits (a dry beach, not a tidal flat).</summary>
    private const int IsletRise = 3;

    /// <summary>The pre-generation-2 islet (#1453): two blocks over the sea, a 1:1 sand slope out to
    /// <see cref="ClassicIsletRadius"/>. Frozen for the saves created with it (#1665).</summary>
    private const int ClassicIsletRise = 2;
    private const int ClassicIsletRadius = LandingPadRadius + 8;

    /// <summary>Whether the active save plans its pads by the ocean-pad rules (#1618–#1622) — only worlds created
    /// with terrain generation 2 or later (#1665). The generator carries the save's generation from start-up.</summary>
    private bool OceanPadRules => _generator.TerrainGeneration >= WorldDescription.OceanPadsGeneration;

    /// <summary>Whether the active save plans its pads by the lava-pad rules (terrain generation 8): the full
    /// dry-footprint test and basalt islets over lava. Older saves keep their pads and only flag lava ones.</summary>
    private bool LavaPadRules => _generator.TerrainGeneration >= WorldDescription.LavaPadsGeneration;

    /// <summary>Roughly three of five all-water pads on a classic ocean-class world get an islet; the rest keep
    /// the seabed shaft (#1453, frozen for pre-generation-2 saves by #1665).</summary>
    private static bool ClassicIsletRoll(string locationId, int padIndex)
        => (WorldGenerator.StableHash("islet:" + locationId + ":" + padIndex) & 0xFF) < 154;

    /// <summary>Radius of the islet's level top (#1620) — wider than the reserved pad, so there is room to
    /// walk, build and dig beside the ship.</summary>
    private const int IsletPlateauRadius = LandingPadRadius + 4;

    /// <summary>Outer radius of the islet's beach slope (2:1, one block down per two blocks out).</summary>
    private const int IsletRadius = IsletPlateauRadius + 16;

    /// <summary>The deepest water a pad may still be sunk into as a seabed shaft (#1619): a wade with daylight
    /// above, never a well. Deeper all-water pads always get an islet, so seabed landings stay possible but
    /// rare (decision 2026-09-05, after Marie's 88-block shaft on the school playtest).</summary>
    private const int ShallowSeabedDepth = 8;

    /// <summary>How far the pad nudge searches for dry, flat ground around the planned position (#1618),
    /// in blocks, in BOTH X and Z. Ocean-class worlds get a larger budget: land is scarce there, and the
    /// probe (12 seeds) found real land within reach for 92 % of the all-water pads.</summary>
    private const int PadSearchBudget = 180;
    private const int PadSearchBudgetOcean = 300;

    private List<LandingPad> _landingPads => _worlds.Active.LandingPads;

    /// <summary>Pads computed per body (#1618): the 2-D nudge on an all-water pad walks tens of thousands of
    /// columns, and the chooser asks for a remote body's pads on every approach. Deterministic per body,
    /// so the first computation is the only one. Cleared with the galaxy (server start).</summary>
    private readonly Dictionary<string, List<LandingPad>> _padCache = new(System.StringComparer.Ordinal);

    // --- deterministic pad set ---

    /// <summary>The seeded RNG for a body's pads — stable per body, so the pad count + positions are the same
    /// every load and can be queried cheaply (e.g. for the star-map "full" signal) without loading the world.</summary>
    private System.Random PadRng(string locationId)
    {
        long seed = _meta.Seed ^ WorldGenerator.StableHash("landingpads:" + locationId);
        return new System.Random(unchecked((int)(seed ^ (seed >> 32))));
    }

    /// <summary>How many pads a body has: a seeded-random base count varying within its size-class range,
    /// DOUBLED so each body offers twice as many landing spots — asteroids 2–4, moons 4–8, planets 8–16
    /// (fewest → most by world size). The ×2 is applied AFTER the single deterministic draw, so the same
    /// seed still yields the same base count (determinism preserved) — only the multiplier scales it.
    /// This is the single source of truth for the pad count: BOTH BuildLandingPads (the in-world placement)
    /// and HandleRequestLandingPads (the approach landing map / pad chooser) derive their count from here,
    /// so the map always shows exactly the spots that exist in the world.
    /// <para>#4494: a body whose pads are already known — this server's memo or the save's pin (#1989) — has exactly
    /// that many. The roll below (with its per-player floor) only decides a body's count the first time its pads are
    /// searched; afterwards the pin holds the ground, and the count the claims, the star map and the traders use must
    /// not follow a player cap that changed since (a world hosted for friends with 12 and continued alone with 1 said 8
    /// pads over its 12 pinned ones, the reverse advertised pads that do not exist).</para></summary>
    private int PadCountFor(string locationId, string planetKey, CelestialKind kind)
    {
        if (KnownPadCount(locationId) is int known)
        {
            return known;
        }

        // #3981: a type whose place list names pads has exactly those (GameServerPlaceLists.cs).
        int listed = ListedPadCount(planetKey);
        if (listed > 0)
        {
            return listed;
        }

        // #3309: a type may fix its pad count (KuBa-W: two, one per text monument) — no roll, no per-player floor.
        if (_content.GetPlanet(planetKey) is { LandingPadCount: > 0 } fixedPads)
        {
            return fixedPads.LandingPadCount;
        }

        var cls = WorldConstants.SizeClassFor(kind, planetKey);
        (int lo, int hi) = cls switch
        {
            WorldConstants.WorldSizeClass.Asteroid => (1, 2),
            WorldConstants.WorldSizeClass.Moon => (2, 4),
            _ => (4, 8),
        };
        int baseCount = lo + PadRng(locationId).Next(hi - lo + 1);
        int count = baseCount * 2; // double the landing spots per world (kept consistent across both consumers)

        // Full-size planets must offer at least one pad per player, so a busy server with PersonalLandingZones
        // doesn't run out of free pads and cluster everyone onto pad 0 (spawn fallback). Moons/asteroids keep
        // their deliberately small set — players don't start there and en-masse landings on tiny bodies are rare.
        if (cls != WorldConstants.WorldSizeClass.Asteroid && cls != WorldConstants.WorldSizeClass.Moon)
        {
            count = System.Math.Max(count, _config.MaxPlayers);
        }
        return count;
    }

    /// <summary>How many pads a body has when its pad set is already known (#4494): this server's memo, else the save's
    /// pin (read once into the memo, as <see cref="ComputeLandingPads"/> does). Null for a body whose pads were never
    /// searched — then <see cref="PadCountFor"/> rolls the count the search will produce.</summary>
    private int? KnownPadCount(string locationId)
    {
        if (_padCache.TryGetValue(locationId, out var cached))
        {
            return cached.Count > 0 ? cached.Count : null;
        }

        if (TryReadPinnedPads(locationId) is { } pinned)
        {
            _padCache[locationId] = pinned;
            return pinned.Count;
        }

        return null;
    }

    /// <summary>(Re)builds the active world's deterministic pad set and hands it to worldgen for terrain
    /// levelling. Idempotent — called on every world load (the pads aren't persisted; they're recomputed from
    /// the body seed).</summary>
    private void BuildLandingPads()
    {
        var pads = _landingPads;
        pads.Clear();

        var body = _galaxy?.FindBody(_world.LocationId);
        var kind = body?.Kind ?? CelestialKind.Planet;
        pads.AddRange(ComputeLandingPads(_world.Planet, kind, _world.LocationId, _world.Circumference));

        // Hand the planned pads to worldgen so their terrain is levelled at generation time (ship-as-object:
        // the landed ship is a placed structure that needs flat, clear ground). Must run before any pad-area
        // chunk generates — ComputeLandingPads only needs noise queries, so it is safe this early.
        var flats = _world.LandingPadFlats;
        flats.Clear();
        flats.AddRange(PadFlats(pads));
        LoadPinnedSiteFlats(); // generation 40 (#3569): the ground the body's structures reserved, before any chunk generates
        _world.ApplyGeneratorMode(); // #2235: this world's own generator levels the new pads from the next query on
    }

    /// <summary>The worldgen levelling of a pad set — shared by the world load and the pad-weather queries (#2173),
    /// so a pad's weather is read on exactly the terrain the loaded world will have.</summary>
    private static List<BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten> PadFlats(IEnumerable<LandingPad> pads)
    {
        var flats = new List<BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten>();
        foreach (var pad in pads)
        {
            flats.Add(pad.Classic
                ? new BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten(pad.CenterX, pad.CenterZ, pad.CenterY, pad.Radius, pad.Islet, pad.Radius, ClassicIsletRadius, classicShape: true)
                : new BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten(pad.CenterX, pad.CenterZ, pad.CenterY, pad.Radius, pad.Islet, IsletPlateauRadius, IsletRadius,
                    molten: pad.LavaIslet, deck: pad.Deck));
        }

        return flats;
    }

    /// <summary>The single source of truth for a body's landing pads — usable for ANY body, loaded or not, so
    /// the in-world placement and the pre-landing pad-chooser map agree exactly. Pads are spread across BOTH
    /// longitude (X) and latitude (Z) — pad 0 is the prime-meridian/equator home touchdown, the rest are
    /// scattered with a golden-ratio latitude sequence + an even longitude spread — each nudged onto dry,
    /// reasonably flat ground. Deterministic from the body seed. Configures the shared generator for the target
    /// body (circumference + airless-moon cratering) and restores it afterwards.</summary>
    private List<LandingPad> ComputeLandingPads(PlanetType planet, CelestialKind kind, string locationId, int circ)
    {
        if (_padCache.TryGetValue(locationId, out var cached))
        {
            return cached;
        }

        // #1989: the save remembers what the search found last time — see WorldMetadata.BodyLandingPads.
        if (TryReadPinnedPads(locationId) is { } pinned)
        {
            _padCache[locationId] = pinned;
            return pinned;
        }

        var computed = ComputeLandingPadsShared(planet, kind, locationId, circ); // #4300: another server may have searched them
        _padCache[locationId] = computed;
        PinPads(locationId, computed);
        return computed;
    }

    /// <summary>The pads this save pinned for a body (#1989), or null when it never computed them (every save
    /// written before the pin, and every body visited for the first time). A malformed entry is ignored rather
    /// than thrown on: the search below re-derives exactly what the entry was meant to hold.</summary>
    private List<LandingPad>? TryReadPinnedPads(string locationId)
    {
        if (!_meta.BodyLandingPads.TryGetValue(locationId, out var text) || string.IsNullOrEmpty(text))
        {
            return null;
        }

        var pads = new List<LandingPad>();
        foreach (var entry in text.Split(';'))
        {
            var f = entry.Split(',');
            if (f.Length != 7
                || !int.TryParse(f[0], out int index) || !int.TryParse(f[1], out int x) || !int.TryParse(f[2], out int z)
                || !int.TryParse(f[3], out int y) || !int.TryParse(f[4], out int radius) || !int.TryParse(f[5], out int depth)
                || !int.TryParse(f[6], out int flags))
            {
                _log.Warn($"Pinned landing pads of '{locationId}' are malformed — searching for them again.");
                return null;
            }

            pads.Add(new LandingPad
            {
                Index = index,
                CenterX = x,
                CenterZ = z,
                CenterY = y,
                Radius = radius,
                Depth = depth,
                Wet = (flags & 1) != 0,
                Islet = (flags & 2) != 0,
                Classic = (flags & 4) != 0,
                Molten = (flags & 8) != 0,
                LavaIslet = (flags & 16) != 0,
                Deck = (flags & 32) != 0, // #2112
            });
        }

        return pads.Count > 0 ? pads : null;
    }

    /// <summary>Writes a body's freshly searched pads into the save (#1989) so the next load reads them back.
    /// The metadata is persisted by the callers that already save it (world load, travel).</summary>
    private void PinPads(string locationId, List<LandingPad> pads)
    {
        if (pads.Count == 0)
        {
            return;
        }

        var text = new System.Text.StringBuilder();
        foreach (var pad in pads)
        {
            if (text.Length > 0)
            {
                text.Append(';');
            }

            int flags = (pad.Wet ? 1 : 0) | (pad.Islet ? 2 : 0) | (pad.Classic ? 4 : 0)
                        | (pad.Molten ? 8 : 0) | (pad.LavaIslet ? 16 : 0) | (pad.Deck ? 32 : 0);
            text.Append(pad.Index).Append(',').Append(pad.CenterX).Append(',').Append(pad.CenterZ).Append(',')
                .Append(pad.CenterY).Append(',').Append(pad.Radius).Append(',').Append(pad.Depth).Append(',').Append(flags);
        }

        _meta.BodyLandingPads[locationId] = text.ToString();
    }

    private List<LandingPad> ComputeLandingPadsUncached(PlanetType planet, CelestialKind kind, string locationId, int circ)
    {
        bool airlessMoon = kind == CelestialKind.Moon
            && string.Equals(planet.Atmosphere, "none", System.StringComparison.OrdinalIgnoreCase);
        // A generator of its own in the target body's mode (#424 S13, #2235) — no pads: this computes WHERE the pads
        // go, so flattening must not apply, and the active world's pads must not leak into the noise queries. The
        // target's location id rides along (#478) so pad nudging sees the target's OWN terrain.
        var previousOverride = _bodyGeneratorOverride;
        _bodyGeneratorOverride = BodyGenerator(circ, airlessMoon, null, locationId);

        try
        {
            if (ListedPads(planet, circ) is { } listed)
            {
                return listed; // #3981: the place list's pads, never searched
            }

            int count = PadCountFor(locationId, planet.Key, kind);
            int latP = WorldConstants.LatitudePeriodFor(circ);
            // Keep pads inside a navigable mid-latitude band (so they spread well on the map without touching
            // the latitude wrap), and ensure the footprint fits.
            int latBand = System.Math.Min((int)(latP * 0.38), latP / 2 - LandingPadRadius - 8);
            if (latBand < 0)
            {
                latBand = 0;
            }

            // A stable per-body latitude offset so different bodies don't share the same scatter pattern.
            double latOffset = (WorldGenerator.StableHash("padlat:" + locationId) & 0x3FF) / 1024.0;

            var pads = new List<LandingPad>(count);
            for (int i = 0; i < count; i++)
            {
                int baseX, baseZ;
                if (i == 0)
                {
                    baseX = 0;
                    baseZ = 0; // home touchdown: prime meridian, equator
                }
                else
                {
                    baseX = WorldConstants.WrapX((int)((i / (double)count) * circ), circ);
                    double gz = (i * 0.61803398875 + latOffset) % 1.0; // golden-ratio stratified latitude
                    baseZ = (int)System.Math.Round((gz - 0.5) * 2.0 * latBand);
                }

                bool oceanClass = (planet.WaterAbundance ?? 0.0) >= 1.0;
                if (!OceanPadRules)
                {
                    // A save from before the ocean-pad wave (#1665): the longitude-only march and the rolled
                    // ocean-world islet it was created with, so its pads stay exactly where its ships and bases
                    // are. Pads are not persisted — the rule that re-derives them is the only thing holding
                    // them in place.
                    int classicX = ClassicNudgePadToDryAndFlat(planet, baseX, baseZ);
                    var classic = DecideClassicPad(planet, locationId, i, classicX, baseZ, oceanClass);
                    classic.Molten = !classic.Islet && FootprintLava(planet, classic.CenterX, classic.CenterZ, out _);
                    pads.Add(classic);
                    continue;
                }

                // Search around the planned position — longitude AND latitude (#1618) — for the nearest dry
                // + reasonably flat column, so a ship never lands in water (B36) or perches on a terrain
                // spike (dramatic-terrain worlds). Ocean-class worlds search further: land is scarce there.
                var (cx, cz) = NudgePadToDryAndFlat(planet, baseX, baseZ, latBand, oceanClass ? PadSearchBudgetOcean : PadSearchBudget);
                var decided = DecidePad(planet, i, cx, cz);
                decided.Molten = !decided.Islet && FootprintLava(planet, cx, cz, out _);
                pads.Add(decided);
            }

            return pads;
        }
        finally
        {
            _bodyGeneratorOverride = previousOverride;
        }
    }

    /// <summary>What a pad at its final column becomes (#1619): dry ground as it is; an all-water footprint in
    /// water deeper than <see cref="ShallowSeabedDepth"/> gets an islet raised to sea level + <see cref="IsletRise"/>
    /// (any world whose sea is water — not lava); shallow water, ponds and lava keep the seabed shaft and are
    /// flagged <see cref="LandingPad.Wet"/> with their depth so the chooser can say so (#1454/#1622).
    /// The generator must be configured for the pad's body.</summary>
    private LandingPad DecidePad(PlanetType planet, int index, int cx, int cz)
    {
        int groundY = PadGroundY(planet, cx, cz);
        if (planet.IsGasWorld && _generator.SeaIsGas(planet))
        {
            // #2112: a gas giant has no ground to land on — every pad is a metal deck hanging over the gas, three blocks
            // above its surface (the gas stands over the whole heightfield, so the pad can never be dry).
            return new LandingPad
            {
                Index = index,
                CenterX = cx,
                CenterZ = cz,
                CenterY = _generator.SeaLevel(planet) + IsletRise,
                Islet = true,
                Deck = true,
            };
        }

        if (LavaPadRules && FootprintLava(planet, cx, cz, out int lavaTop))
        {
            // Generation 8: lava anywhere under the footprint — sea, crater, river, caldera or shield lake — gets a
            // basalt islet over the melt, whatever its depth. A shaft cut into lava stands as molten walls until the
            // first mined block wakes them. The plateau never sits below the natural ground median, so a pad on a
            // shore does not carve the bank away.
            return new LandingPad
            {
                Index = index,
                CenterX = cx,
                CenterZ = cz,
                CenterY = System.Math.Max(lavaTop + IsletRise, groundY),
                Islet = true,
                LavaIslet = true,
            };
        }

        bool wet = LandingFootprintWet(planet, cx, cz);
        int seaLevel = PadWaterLevel(planet, cx, cz, out bool water);
        int seaDepth = wet && seaLevel != int.MinValue ? seaLevel - groundY : 0;
        bool islet = wet && seaDepth > ShallowSeabedDepth && water;
        int depth = 0;
        if (wet && !islet)
        {
            // A pond or river pad reports the water standing over its own ground, not the sea's.
            depth = _generator.TryGetWaterSurface(planet, cx, cz, out int waterTop, out _)
                ? System.Math.Max(0, waterTop - groundY)
                : System.Math.Max(0, seaDepth);
        }

        return new LandingPad
        {
            Index = index,
            CenterX = cx,
            CenterZ = cz,
            CenterY = islet ? seaLevel + IsletRise : groundY,
            Wet = wet && !islet,
            Depth = depth,
            Islet = islet,
        };
    }

    /// <summary>The level an islet pad at a column rises over, and whether that is water: the sea - or, in the middle of a wide
    /// crater lake (terrain generation 63, #4672), the LAKE, which is water whatever the world's sea is made of.</summary>
    private int PadWaterLevel(PlanetType planet, int cx, int cz, out bool water)
    {
        if (_generator.TryGetRimLake(planet, cx, cz, out int lakeTop, out _, out bool lavaLake) && !lavaLake)
        {
            water = true;
            return lakeTop;
        }

        water = _generator.SeaIsWater(planet);
        return _generator.SeaLevel(planet);
    }

    /// <summary>What a classic pad (pre-generation-2 save, #1665) becomes — the #1453/#1454 rule, frozen: still
    /// wet after the march = an all-sea band; an ocean-class world rolls an islet two blocks over the sea for
    /// roughly three pads in five, everything else keeps the seabed shaft and is flagged wet with its depth so
    /// the chooser can say so.</summary>
    private LandingPad DecideClassicPad(PlanetType planet, string locationId, int index, int cx, int cz, bool oceanClass)
    {
        bool wet = LandingFootprintWet(planet, cx, cz);
        int seaLevel = _generator.SeaLevel(planet);
        bool islet = wet && seaLevel != int.MinValue && oceanClass && ClassicIsletRoll(locationId, index);
        int groundY = PadGroundY(planet, cx, cz);
        int depth = 0;
        if (wet && !islet)
        {
            depth = _generator.TryGetWaterSurface(planet, cx, cz, out int waterTop, out _)
                ? System.Math.Max(0, waterTop - groundY)
                : System.Math.Max(0, seaLevel != int.MinValue ? seaLevel - groundY : 0);
        }

        return new LandingPad
        {
            Index = index,
            CenterX = cx,
            CenterZ = cz,
            CenterY = islet ? seaLevel + ClassicIsletRise : groundY,
            Wet = wet && !islet,
            Depth = depth,
            Islet = islet,
            Classic = true,
        };
    }

    /// <summary>The pre-#1618 pad nudge, frozen for pre-generation-2 saves (#1665): marches the pad LONGITUDE
    /// (at a fixed latitude) to the nearest column that is both dry and reasonably flat (footprint spread ≤ 5),
    /// preferring green ground where the world offers it. Falls back to the flattest dry candidate seen, then to
    /// the plain dry march. Byte-for-byte the rule those saves' pads were derived with.</summary>
    private int ClassicNudgePadToDryAndFlat(PlanetType planet, int baseX, int baseZ)
    {
        int circ = _generator.Circumference;
        bool seekEarthy = _generator.HasEarthySurfaceBiome(planet);
        int bestX = ClassicNudgePadToDry(planet, baseX, baseZ);
        int bestSpread = int.MaxValue;
        int earthyX = int.MinValue, earthySpread = int.MaxValue;

        void Consider(int x)
        {
            if (LandingFootprintWet(planet, x, baseZ))
            {
                return;
            }

            int spread = PadFootprintSpread(planet, x, baseZ);
            if (spread < bestSpread)
            {
                bestSpread = spread;
                bestX = x;
            }

            if (seekEarthy && spread < earthySpread && _generator.IsEarthySurface(planet, x, baseZ))
            {
                earthySpread = spread;
                earthyX = x;
            }
        }

        Consider(bestX);
        if (bestSpread <= 5 && (!seekEarthy || earthyX == bestX))
        {
            return bestX;
        }

        for (int step = 1; step <= 60; step++)
        {
            foreach (int x in new[] { WorldConstants.WrapX(baseX + step * 3, circ), WorldConstants.WrapX(baseX - step * 3, circ) })
            {
                Consider(x);
                if (earthySpread <= 5)
                {
                    return earthyX;
                }
            }
        }

        return earthyX != int.MinValue && earthySpread <= 10 ? earthyX : bestX;
    }

    /// <summary>The pre-#1618 dry nudge, frozen for pre-generation-2 saves (#1665): the nearest dry column along
    /// the latitude, ±120 blocks in steps of 3; the planned column itself on an all-ocean band.</summary>
    private int ClassicNudgePadToDry(PlanetType planet, int baseX, int baseZ)
    {
        int circ = _generator.Circumference;
        if (!LandingFootprintWet(planet, baseX, baseZ))
        {
            return baseX;
        }

        for (int step = 1; step <= 40; step++)
        {
            int xp = WorldConstants.WrapX(baseX + step * 3, circ);
            if (!LandingFootprintWet(planet, xp, baseZ))
            {
                return xp;
            }

            int xm = WorldConstants.WrapX(baseX - step * 3, circ);
            if (!LandingFootprintWet(planet, xm, baseZ))
            {
                return xm;
            }
        }

        return baseX;
    }

    /// <summary>The pad/ship ground height on the ACTIVE world: the MEDIAN surface height over the landing
    /// footprint (centre + four corners), not the centre column alone — one rocky spike no longer hoists the
    /// whole ship. Used by every ship-placement consumer.</summary>
    private int PadGroundY(int cx, int cz)
    {
        if (BasePadGroundAt(cx, cz) is int baseGround)
        {
            return baseGround; // #3069: a base pad's ground is the pad block the player set
        }

        if (FreeSpotGroundAt(cx, cz) is int deck)
        {
            return deck; // #4795: a free spot's deck height was settled when the ship was placed
        }

        // An islet pad's ground is the raised mound the generator built, not the noise seabed under it (#1453).
        foreach (var pad in _landingPads)
        {
            if (pad.Islet && pad.CenterX == cx && pad.CenterZ == cz)
            {
                return pad.CenterY;
            }
        }

        return PadGroundY(_world.Planet, cx, cz);
    }

    /// <summary>How far above the generated median the touchdown height looks for player-built ground: a
    /// paved yard or a raised platform over the pad, not a tower beside it.</summary>
    private const int PadRaiseScan = 8;

    /// <summary>The height a ship parks on and a player touches down at (#1318): the pad's generated median
    /// (<see cref="PadGroundY(int,int)"/>), RAISED to whatever has been built over the footprint since — the
    /// real blocks at the centre and the four corner columns, scanned from the median up to
    /// <see cref="PadRaiseScan"/> cells. Never lowered: a pit dug at the centre must not sink the hull, and the
    /// median stays the floor the pad was levelled to at generation. Lyxette paved his landing site with
    /// concrete walkways; the median ignored them, so every landing put the ship — and him — inside his own
    /// floor until the entombment rescue dug him out a second later. Weather snow does not count (#3135).</summary>
    private int PadSurfaceY(int cx, int cz)
    {
        if (BasePadGroundAt(cx, cz) is int baseGround)
        {
            return baseGround; // #3069: the ship stands on the pad block — the square above it is kept clear
        }

        if (FreeSpotGroundAt(cx, cz) is int deck)
        {
            return deck; // #4795: nothing to look for — the legs carry the ship over its ground
        }

        const int r = 4;
        int median = PadGroundY(cx, cz);
        int top = median;
        foreach (var (dx, dz) in new[] { (0, 0), (-r, -r), (r, -r), (-r, r), (r, r) })
        {
            top = System.Math.Max(top, BuiltColumnTop(cx + dx, cz + dz, median));
        }

        return top;
    }

    /// <summary>The highest real block standing 1–<see cref="PadRaiseScan"/> cells over the pad's generated
    /// <paramref name="median"/> in one column, or the median when there is none. Weather snow does not count
    /// (#3135). Shared by the touchdown height (<see cref="PadSurfaceY"/>) and the parked hull's height
    /// (<see cref="HullSurfaceY"/>).</summary>
    private int BuiltColumnTop(int x, int z, int median)
    {
        for (int dy = PadRaiseScan; dy >= 1; dy--)
        {
            if (IsBodyBlockingCell(x, median + dy, z) && !IsTransientDeposit(new Vector3i(x, median + dy, z)))
            {
                return median + dy;
            }
        }

        return median;
    }

    /// <summary>Test seam: a pad's centre column and generated ground height on the active world.</summary>
    public (int X, int Y, int Z) LandingPadForTest(int index)
    {
        if (_landingPads.Count == 0)
        {
            BuildLandingPads();
        }

        var pad = _landingPads[index];
        return (pad.CenterX, pad.CenterY, pad.CenterZ);
    }

    /// <summary>As <see cref="PadGroundY(int,int)"/> but for an explicit planet (the generator must already be
    /// configured for that body's circumference) — so pads can be computed for any body, loaded or not.</summary>
    private int PadGroundY(PlanetType planet, int cx, int cz)
    {
        const int r = 4;
        var h = new[]
        {
            _generator.SurfaceHeight(planet, cx, cz),
            _generator.SurfaceHeight(planet, cx - r, cz - r),
            _generator.SurfaceHeight(planet, cx + r, cz - r),
            _generator.SurfaceHeight(planet, cx - r, cz + r),
            _generator.SurfaceHeight(planet, cx + r, cz + r),
        };
        System.Array.Sort(h);
        return h[2];
    }

    /// <summary>The nine columns a pad's flatness is measured over — a static set, because the ring search
    /// asks for tens of thousands of candidates and allocating this array per call was pure garbage (#1989).</summary>
    private static readonly (int Dx, int Dz)[] PadSpreadSamples =
    {
        (0, 0), (-4, -4), (4, -4), (-4, 4), (4, 4), (-4, 0), (4, 0), (0, -4), (0, 4),
    };

    /// <summary>Height spread over the landing footprint — small = flat enough to set a ship down on. A pad search passes
    /// its column memo (#3068); the answer is the same with or without it.</summary>
    private int PadFootprintSpread(PlanetType planet, int cx, int cz, int cutoff = int.MaxValue, PadColumnMemo? memo = null)
    {
        int min = int.MaxValue, max = int.MinValue;
        foreach (var (dx, dz) in PadSpreadSamples)
        {
            int y = memo?.Height(cx + dx, cz + dz) ?? _generator.SurfaceHeight(planet, cx + dx, cz + dz);
            min = System.Math.Min(min, y);
            max = System.Math.Max(max, y);

            // #1989: once this candidate is already rougher than the best one found, the remaining samples
            // cannot change the outcome — every caller only ever asks "is this spread SMALLER". Stopping here
            // returns a value that is still ≥ cutoff, so the decision is bit-for-bit the one it was before.
            if (max - min >= cutoff)
            {
                return max - min;
            }
        }

        return max - min;
    }

    /// <summary>Moves a pad from its planned column to the nearest column that is both DRY and reasonably
    /// FLAT (footprint spread ≤ 5), searching outward in rings over X AND Z (#1618; step 3, up to
    /// <paramref name="budget"/> blocks, |Z| kept inside <paramref name="latBand"/>). Falls back to the
    /// flattest dry candidate seen, then to the nearest dry one, then to the planned column itself (an
    /// all-sea neighbourhood — the caller sinks or islets it). Uses the generator's currently-configured
    /// circumference for the wrap. Deterministic: fixed ring order, no randomness.</summary>
    private (int X, int Z) NudgePadToDryAndFlat(PlanetType planet, int baseX, int baseZ, int latBand, int budget)
    {
        int circ = _generator.Circumference;
        // Prefer WELCOMING ground: on worlds that have grass/dirt biomes at all, keep searching for a green
        // column instead of settling on the first flat one — since the altitude-biome pass, "flat + dry"
        // is often the mud marsh just above the sea, where a new player's first dig finds no visible
        // topsoil ore windows (user playtest 2026-07-26). Preference only: a desert world, or a world
        // whose whole neighbourhood is marsh, still gets the flattest dry spot as before.
        bool seekEarthy = _generator.HasEarthySurfaceBiome(planet);
        int bestX = baseX, bestZ = baseZ, bestSpread = int.MaxValue;
        int earthyX = int.MinValue, earthyZ = 0, earthySpread = int.MaxValue;
        bool anyDry = false;
        // #3068: neighbouring candidates share most footprint columns — ask the generator once per column.
        var memo = new PadColumnMemo(baseX, baseZ, budget + LandingPadRadius, circ, (x, z) => ColumnWetGen8(planet, x, z),
            (x, z) => _generator.ColumnHasBandAbove(planet, x, z), (x, z) => _generator.SurfaceHeight(planet, x, z));

        void Consider(int x, int z)
        {
            if (LandingFootprintWet(planet, x, z, memo) || PadFootprintCovered(planet, x, z, memo))
            {
                return;
            }

            anyDry = true;
            // #1989: the flatness scan may stop as soon as this candidate is rougher than everything kept so far.
            int cutoff = seekEarthy ? System.Math.Max(bestSpread, earthySpread) : bestSpread;
            int spread = PadFootprintSpread(planet, x, z, cutoff, memo);
            if (spread < bestSpread)
            {
                bestSpread = spread;
                bestX = x;
                bestZ = z;
            }

            if (seekEarthy && spread < earthySpread && _generator.IsEarthySurface(planet, x, z))
            {
                earthySpread = spread;
                earthyX = x;
                earthyZ = z;
            }
        }

        Consider(baseX, baseZ);
        if (anyDry && bestSpread <= 5 && (!seekEarthy || earthyX == bestX))
        {
            return (bestX, bestZ); // already flat + dry (+ green where the world offers green)
        }

        // Rings of step 3 (the old ±180 X march found its green column at 138 on the 2026-07-26 playtest
        // world; the 2-D probe of 2026-09-05 found land within 30–90 blocks for most all-water pads).
        // Cells on a ring are visited east/west first, then the rest of the perimeter, so a tie between
        // equidistant land keeps the pad on its planned latitude where possible.
        int rings = budget / 3;
        for (int ring = 1; ring <= rings; ring++)
        {
            for (int dz = -ring; dz <= ring; dz++)
            {
                int z = baseZ + dz * 3;
                if (System.Math.Abs(z) > latBand && latBand > 0)
                {
                    continue; // keep the pad inside the navigable latitude band (map + wrap safety)
                }

                if (latBand == 0 && dz != 0)
                {
                    continue;
                }

                if (dz == -ring || dz == ring)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        Consider(WorldConstants.WrapX(baseX + dx * 3, circ), z);
                    }
                }
                else
                {
                    Consider(WorldConstants.WrapX(baseX + ring * 3, circ), z);
                    Consider(WorldConstants.WrapX(baseX - ring * 3, circ), z);
                }

                if (earthySpread <= 5)
                {
                    return (earthyX, earthyZ); // green + flat + dry — done
                }
            }

            if (!seekEarthy && bestSpread <= 5)
            {
                return (bestX, bestZ); // flat + dry on a world without green — done
            }
        }

        // Green ground wins while it is still reasonably level; else the flattest dry spot found; else the
        // planned column (all sea within the budget).
        return earthyX != int.MinValue && earthySpread <= 10 ? (earthyX, earthyZ) : (bestX, bestZ);
    }

    /// <summary>True if the pad (its centre or any radius edge) sits over surface water/lava on the ACTIVE
    /// world.</summary>
    private bool LandingFootprintWet(int cx, int cz) => LandingFootprintWet(_world.Planet, cx, cz);

    /// <summary>As above but for an explicit planet (the generator must already be configured for that body's
    /// circumference) — so a ship never touches down in a sea or pond, on any body (B36/B54). A pad search passes its
    /// column memo (#3068); the answer is the same with or without it.</summary>
    private bool LandingFootprintWet(PlanetType planet, int cx, int cz, PadColumnMemo? memo = null)
    {
        if (LavaPadRules)
        {
            return LandingFootprintWetGen8(planet, cx, cz, memo);
        }

        int r = LandingPadRadius;
        bool Wet(int x, int z) => _generator.IsSurfaceWater(planet, x, z) || _generator.IsSurfaceLava(planet, x, z);
        return Wet(cx, cz) || Wet(cx - r, cz) || Wet(cx + r, cz) || Wet(cx, cz - r) || Wet(cx, cz + r);
    }

    /// <summary>The footprint samples of the generation-8 pad tests: the centre, the four rim points, four diagonal rim
    /// points and four points halfway out — a lava river or a small caldera lake passes between the old five.</summary>
    private static readonly (int Dx, int Dz)[] PadFootprintSamples =
    {
        (0, 0),
        (LandingPadRadius, 0), (-LandingPadRadius, 0), (0, LandingPadRadius), (0, -LandingPadRadius),
        (6, 6), (-6, 6), (6, -6), (-6, -6),
        (4, 0), (-4, 0), (0, 4), (0, -4),
    };

    /// <summary>Generation-8 dry test (2026-09): wet if ANY footprint sample stands in a body of water or lava the
    /// generator makes — the seas and craters of the old test plus rivers, generation-1 lakes and every lava lake or
    /// flow (<see cref="WorldGenerator.TryGetLavaSurface"/>). Short-circuits on the first wet sample.</summary>
    private bool LandingFootprintWetGen8(PlanetType planet, int cx, int cz, PadColumnMemo? memo = null)
    {
        int circ = _generator.Circumference;
        foreach (var (dx, dz) in PadFootprintSamples)
        {
            int x = WorldConstants.WrapX(cx + dx, circ);
            int z = cz + dz;
            if (memo is null ? ColumnWetGen8(planet, x, z) : memo.IsWet(x, z))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>One footprint column of the generation-8 dry test: a sea, pond, river, generation-1 lake or lava there.</summary>
    private bool ColumnWetGen8(PlanetType planet, int x, int z)
        => _generator.IsSurfaceWater(planet, x, z)
            || _generator.SurfaceGen1WaterDepth(planet, x, z) > 0
            || _generator.TryGetLavaSurface(planet, x, z, out _, out _);

    /// <summary>#2334: a band over any of the pad's five cardinal samples — an arch bar, a crown, a sky island — makes
    /// the column no seat for a ship. The generator answers false on every world of a generation before 21, so no
    /// pinned pad moves; on a new world the nudge walks on to the next dry, flat, uncovered column.</summary>
    private bool PadFootprintCovered(PlanetType planet, int cx, int cz, PadColumnMemo? memo = null)
    {
        int r = LandingPadRadius;
        int circ = _generator.Circumference;
        bool Band(int x, int z) => memo?.HasBand(x, z) ?? _generator.ColumnHasBandAbove(planet, x, z); // #3068: a search remembers
        return Band(cx, cz)
            || Band(WorldConstants.WrapX(cx - r, circ), cz)
            || Band(WorldConstants.WrapX(cx + r, circ), cz)
            || Band(cx, cz - r)
            || Band(cx, cz + r);
    }

    /// <summary>True if lava stands anywhere under a pad footprint (every lava body the generator makes), with the
    /// highest melt surface found. Used on every generation: generation 8 raises a basalt islet to it, older saves
    /// only flag the pad <see cref="LandingPad.Molten"/>. The generator must be configured for the pad's body.</summary>
    private bool FootprintLava(PlanetType planet, int cx, int cz, out int lavaTop)
    {
        lavaTop = int.MinValue;
        int circ = _generator.Circumference;
        foreach (var (dx, dz) in PadFootprintSamples)
        {
            if (_generator.TryGetLavaSurface(planet, WorldConstants.WrapX(cx + dx, circ), cz + dz, out int top, out _))
            {
                lavaTop = System.Math.Max(lavaTop, top);
            }
        }

        return lavaTop != int.MinValue;
    }

    // --- live occupancy (derived from sessions, never persisted) ---

    /// <summary>True if another player currently holds this pad on this body. A holder who is merely up in
    /// space still RESERVES their pad (#957): their session is alive and their AssignedPadIndex still points
    /// here, so treating the pad as free let a second player be assigned the same pad — two ships stamped on
    /// one origin when the holder came back. The exception is the player being served.</summary>
    private bool PadOccupiedByOther(string locationId, int padIndex, string exceptPlayerId)
    {
        // #2723: a ship interior (shipint:<owner>) holds exactly one hull, its owner's — a docked friend visiting it stands
        // in that world but parks nothing there. Counting the guest's pad index moved the host's hull to another pad when
        // the host came back in from a spacewalk, out from under the guest (and overwrote the host's saved pad).
        if (locationId.StartsWith("shipint:", System.StringComparison.Ordinal))
        {
            return false;
        }

        if (PadReservedByTrader(locationId, padIndex))
        {
            return true; // a landed NPC trader holds this pad (P3) — never assign it to a player
        }

        foreach (var s in _sessions.Values)
        {
            // An observer never HOLDS a pad (#487/#996): occupancy is derived live from AssignedPadIndex,
            // and the relocate path may stamp one on a spectating session — an invisible admin must not
            // block a communal pad for the players.
            if (!s.Joined || s.Spectating || s.State.PlayerId == exceptPlayerId)
            {
                continue;
            }

            if (s.AssignedPadIndex == padIndex && s.CurrentLocationId == locationId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The lowest free pad index on a body, or -1 if every pad is currently taken (the body is full).
    /// The plain rule — NPC traders use it. Players go through <see cref="PreferredFreePadIndex"/>.</summary>
    private int FirstFreePadIndex(string locationId, int total, string exceptPlayerId)
    {
        for (int i = 0; i < total; i++)
        {
            if (!PadOccupiedByOther(locationId, i, exceptPlayerId))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The free pad a PLAYER gets when they do not choose one (#1621) — first spawn, the safety-net
    /// assignment and an auto landing: natural dry ground first, then an islet, a seabed shaft last; ties by
    /// index, so pad 0 stays the home touchdown whenever it is dry. A pad somebody built over is skipped (#3146) unless
    /// it is the player's own. -1 when the body is full.</summary>
    private int PreferredFreePadIndex(string locationId, IReadOnlyList<LandingPad> pads, string exceptPlayerId)
    {
        int best = -1, bestRank = int.MaxValue;
        for (int i = 0; i < pads.Count; i++)
        {
            if (PadOccupiedByOther(locationId, pads[i].Index, exceptPlayerId))
            {
                continue;
            }

            int rank = PadRank(pads[i]);
            if (rank < bestRank && !CommunalPadClosed(locationId, pads[i], exceptPlayerId)) // the store is asked only for a better pad
            {
                bestRank = rank;
                best = pads[i].Index;
            }
        }

        return best;
    }

    /// <summary>Test/diagnostic: the landing pad a player currently holds (-1 when they hold none).</summary>
    public int AssignedPadForTest(string playerId)
        => FindSessionByPlayerId(playerId)?.AssignedPadIndex ?? -1;

    /// <summary>Test/diagnostic (#3139): whether the world of <paramref name="locationId"/> is built and resident.</summary>
    public bool WorldResidentForTest(string locationId) => _worlds.IsLoaded(locationId);

    /// <summary>0 = natural dry ground, 1 = generated islet, 2 = seabed shaft, 3 = a shaft in lava (old saves).</summary>
    private static int PadRank(LandingPad pad) => pad.Molten ? 3 : pad.Wet ? 2 : pad.Islet ? 1 : 0;

    /// <summary>
    /// Every pad index of the active world in the order a player would like it (#1678): free before reserved,
    /// then dry ground before an islet before a seabed shaft, then by index so pad 0 stays the home touchdown.
    /// Unlike <see cref="PreferredFreePadIndex"/> this never returns "none" — the caller re-homing a hull off an
    /// occupied footprint needs a full fallback order, and its own footprint test has the final say (the pad
    /// bookkeeping being wrong is exactly the situation it is recovering from).
    /// </summary>
    private List<LandingPad> PadsByPreference(string locationId, IReadOnlyList<LandingPad> pads, string exceptPlayerId)
    {
        var order = new List<LandingPad>(pads);
        order.Sort((a, b) =>
        {
            int ra = PadOccupiedByOther(locationId, a.Index, exceptPlayerId) ? 1 : 0;
            int rb = PadOccupiedByOther(locationId, b.Index, exceptPlayerId) ? 1 : 0;
            return ra != rb ? ra - rb
                : PadRank(a) != PadRank(b) ? PadRank(a) - PadRank(b)
                : a.Index - b.Index;
        });
        return order;
    }

    /// <summary>A body's pads: the active world's set, or the deterministic (cached) computation for a body
    /// that is not loaded — the auto-landing preference needs the Wet/Islet flags before the world exists.</summary>
    private IReadOnlyList<LandingPad> PadsForBody(string locationId)
    {
        if (_world != null && string.Equals(locationId, _world.LocationId, System.StringComparison.Ordinal) && _landingPads.Count > 0)
        {
            return _landingPads;
        }

        var body = _galaxy?.FindBody(locationId);
        return body != null ? ComputeLandingPadsForBody(body) : System.Array.Empty<LandingPad>();
    }

    /// <summary>How many of a body's pads are currently free (live occupancy). <paramref name="exceptPlayerId"/>
    /// is the player the count is FOR (#999): their own in-space reservation doesn't block them (#977), so it
    /// must not read as "occupied" either — or the star map said "pads full" while the chooser one screen
    /// later happily offered their own pad. Pass <see cref="string.Empty"/> for a neutral count (NPC traders).</summary>
    private int FreePadCount(string locationId, int total, string exceptPlayerId)
    {
        int free = 0;
        for (int i = 0; i < total; i++)
        {
            if (!PadOccupiedByOther(locationId, i, exceptPlayerId))
            {
                free++;
            }
        }

        return free;
    }

    /// <summary>The name of the player currently holding a pad on a body, or null if it's free.</summary>
    private string? PadOccupantName(string locationId, int padIndex)
    {
        if (TraderPadOccupant(locationId, padIndex) is { } traderName)
        {
            return traderName; // a landed NPC trader is parked on this pad (P3)
        }

        foreach (var s in _sessions.Values)
        {
            // A holder up in space still reserves the pad (#957) — the chooser shows it as taken.
            // Observers hold nothing (#487/#996), so their name must never label a pad.
            if (s.Joined && !s.Spectating && s.AssignedPadIndex == padIndex && s.CurrentLocationId == locationId)
            {
                return s.State.Name;
            }
        }

        return null;
    }

    /// <summary>The occupancy of a pad AS SEEN BY one player: who holds it, whether that blocks them, and
    /// whether the holder is themselves. The distinction matters because a player keeps their pad reserved
    /// while they are up in space (#957) — sending that back as plain "occupied" made the chooser grey out
    /// the very pad the player was trying to return to, labelled with their own name (#977). Blocking is
    /// therefore computed exactly like the landing itself does it, excluding the player being served.</summary>
    private NetLandingPad PadStatusFor(string locationId, int padIndex, PlayerSession receiver)
    {
        string occupant = PadOccupantName(locationId, padIndex) ?? string.Empty;
        bool mine = occupant.Length > 0 && !PadOccupiedByOther(locationId, padIndex, receiver.State.PlayerId);
        return new NetLandingPad
        {
            Index = padIndex,
            Occupied = occupant.Length > 0 && !mine,
            Occupant = occupant,
            Mine = mine,
        };
    }

    /// <summary>Picks the pad a landing player will touch down on: their requested pad if it's free, else (for an
    /// auto request, index &lt; 0) the first free pad. Returns -1 and a reason if the pad is taken or the body is
    /// full. Validates against the destination body's deterministic pad count (works before the world is loaded).</summary>
    private int TryClaimPad(PlayerSession session, string locationId, int total, int requestedIndex, out string reason)
    {
        reason = string.Empty;
        if (total <= 0)
        {
            return 0; // a body with no pads (shouldn't happen) — touch down at the origin pad
        }

        if (requestedIndex >= 0)
        {
            if (requestedIndex >= total)
            {
                reason = "@srv.land.no_pad";
                return -1;
            }

            if (PadOccupiedByOther(locationId, requestedIndex, session.State.PlayerId))
            {
                reason = "@srv.land.pad_taken";
                return -1;
            }

            // A pad standing in lava (old saves) is only taken when nothing better is free.
            var known = PadsForBody(locationId);
            if (known.Count == total && CommunalPadClosed(locationId, known[requestedIndex], session.State.PlayerId))
            {
                reason = "@srv.land.pad_built_over"; // #3146: somebody built on it — the hull would stand in the building
                return -1;
            }

            if (known.Count == total && known[requestedIndex].Molten)
            {
                int better = PreferredFreePadIndex(locationId, known, session.State.PlayerId);
                if (better >= 0 && !known[better].Molten)
                {
                    reason = "@srv.land.pad_lava";
                    return -1;
                }
            }

            return requestedIndex;
        }

        // An auto request prefers dry ground over an islet over the seabed (#1621); a body whose pads could
        // not be computed (no galaxy body) falls back to the plain lowest-free rule.
        var pads = PadsForBody(locationId);
        int free = pads.Count == total
            ? PreferredFreePadIndex(locationId, pads, session.State.PlayerId)
            : FirstFreePadIndex(locationId, total, session.State.PlayerId);
        if (free < 0)
        {
            // #3146: every pad nobody holds is built over — say that, not "full".
            reason = FreePadCount(locationId, total, session.State.PlayerId) > 0 ? "@srv.land.pad_built_over" : "@srv.land.full";
        }

        return free;
    }

    /// <summary>The active world's pad for a player (their assigned one; auto-assigns the first free pad as a
    /// safety net if somehow unassigned, e.g. an initial spawn). Used to stamp the ship + place the player.</summary>
    private LandingPad PlayerPad(PlayerSession session)
    {
        if (HeldBasePad(session) is { } basePad)
        {
            return basePad; // #3069: the session holds a base pad on this body
        }

        if (_landingPads.Count == 0)
        {
            BuildLandingPads();
        }

        if (session.AssignedBasePad is not null)
        {
            // #3069: the ship is placed on another world than the pad's body (the interior in orbit) — that world's first
            // pad carries it there, and the base pad claim on the body stays untouched.
            return _landingPads[0];
        }

        int idx = session.AssignedPadIndex;
        // An in-range index is NOT blindly trusted (#957): a stored/default index (fresh joiners carry 0)
        // may meanwhile be held by someone else — stamping there put two ships on one origin.
        if (idx < 0 || idx >= _landingPads.Count
            || PadOccupiedByOther(_world.LocationId, idx, session.State.PlayerId))
        {
            idx = PreferredFreePadIndex(_world.LocationId, _landingPads, session.State.PlayerId); // dry first (#1621)
            if (idx < 0)
            {
                idx = 0; // overflow: the body is full but an initial spawn must still place the player
            }

            session.HoldPad(idx);
        }

        return _landingPads[idx];
    }

    /// <summary>True if a cell falls within a pad's footprint columns (longitude-wrap aware).</summary>
    private bool OnPadColumn(LandingPad pad, int x, int z)
        => System.Math.Abs(WorldConstants.WrapDeltaX(x - pad.CenterX, _world.Circumference)) <= pad.Radius
            && System.Math.Abs(z - pad.CenterZ) <= pad.Radius;

    /// <summary>True if a cell lies in a landing pad's reserved <b>landing volume</b> — its footprint, from just
    /// below the ground up to the ship-clearance height. No one may build there (the pad is kept clear for ships);
    /// building high above the pad is fine. Mining is unaffected (only placing is blocked).</summary>
    private bool IsOnLandingPad(Vector3i pos)
    {
        foreach (var pad in _landingPads)
        {
            if (OnPadColumn(pad, pos.X, pos.Z) && pos.Y >= pad.CenterY - 2 && pos.Y <= pad.CenterY + PadClearanceHeight)
            {
                return true;
            }
        }

        return IsBasePadVolume(pos); // #3069: the landing volume of a base pad is kept clear the same way
    }

    // --- landing flow + networking ---

    /// <summary>Claims the player's chosen (or first free) pad on a body before committing a landing. Sends a
    /// reject + returns false if the pad is taken or the body is full (so the caller leaves the player in flight),
    /// else records the pad on the session and returns true. Validates against the body's deterministic pad count,
    /// so it works whether or not the destination world is loaded yet.</summary>
    private bool ClaimPadOrReject(PlayerSession session, string bodyId, int padIndex, Vector3i? baseCell = null)
    {
        // #3069: a base pad picked in the chooser — or, for a landing nobody picked by hand, the player's own free one (#3072).
        var basePad = baseCell ?? (padIndex < 0 ? OwnFreeBasePad(session, bodyId)?.Cell : null);
        if (basePad is { } cell)
        {
            if (!TryClaimBasePad(session, bodyId, cell, out string baseReason))
            {
                Reject(session, "land", baseReason);
                return false;
            }

            return true;
        }

        var body = _galaxy?.FindBody(bodyId);
        int total = body != null ? PadCountFor(bodyId, body.PlanetType ?? string.Empty, body.Kind) : 1;
        int chosen = TryClaimPad(session, bodyId, total, padIndex, out string reason);
        if (chosen < 0)
        {
            Reject(session, "land", reason);
            return false;
        }

        session.HoldPad(chosen); // a communal pad replaces a base pad held before (#3069)
        return true;
    }

    /// <summary>Sets a player (and re-stamps their ship) down on the pad they claimed, on the body they're already
    /// on — used when landing back on the current body (the cross-body case goes through travel).
    /// <paramref name="fromAir"/> (#4790): the pilot lands out of this world's sky.</summary>
    private void RelocateToAssignedPad(PlayerSession session, bool fromAir = false)
    {
        SetActiveWorld(session.CurrentLocationId);
        SetCurrent(session);
        MarkArrivedOnBody(session, session.CurrentLocationId); // touched down here → a quick-travel target
        if (_ship is not null)
        {
            _ship.CurrentLocationId = session.CurrentLocationId; // keep the ship's body in sync so a later launch rises off THIS body (mirrors HandleTravel; B48) — fixes launching off an asteroid landing you adrift in the wrong orbit
        }

        // An observer arrives with no ship, no pad and no respawn anchor (#487/#996) — mirrors HandleTravel,
        // which has exempted spectators from the pad/ship half of a landing since day one.
        if (_config.PlaceStarterShip && !session.Spectating)
        {
            PlaceLandedShip();
        }

        var pad = PlayerPad(session);
        int surfaceY = PadSurfaceY(pad.CenterX, pad.CenterZ); // the ship placement's height: median, raised over player builds (#1318)
        var spawn = _shipPlaced ? _healTank : new Vector3f(pad.CenterX + 0.5f, surfaceY + 2f, pad.CenterZ + 0.5f);
        session.State.Position = spawn;
        if (!session.Spectating)
        {
            session.State.RespawnPoint = _shipPlaced ? _healTank : spawn;
            session.State.AboardShip = true;
        }

        session.AwaitingSpawnAdopt = true; // #865: the client keeps streaming its pre-launch pose for a beat

        // While this player was away (space / a station world), block changes on THIS body were only
        // broadcast to the players present on it — their client's chunk view is stale now (the #957
        // "ghost blocks" / invisible-ship desync). Re-stream everything: chunk delivery is idempotent
        // client-side, so this self-heals whatever drifted, exactly like the cross-body travel path.
        session.Streaming.SentChunks.Clear();

        // The touchdown must ride the RespawnNotice snap channel (Died=false → no death feedback): the
        // client DISCARDS a position that arrives on PlayerStateUpdate (same rule as the suit teleporter,
        // #414 N17), and unlike the cross-body travel path there is no WorldReset here to re-arm its spawn
        // snap. Without this the body stayed at the pad it launched from while the ship parked on the pad
        // the player picked in the chooser — "I landed and my ship isn't there" (#971).
        SendLandedShips(session); // the landing world's parked ship objects (incl. the player's own) — before the snap (#1450)
        StreamFootingNow(session, spawn);
        Send(session, new RespawnNotice { X = spawn.X, Y = spawn.Y, Z = spawn.Z, Reason = "@srv.land.touchdown" });
        SendPlayerState(session);
        BroadcastLandingPads(session); // the touchdown claimed a pad — everyone's map must show it (#1020)
        SyncAppearance(session); // faces + body paintings both ways — the launch dropped them (#982)
        // Parity with the cross-body travel path (#957): without these the HUD compass ship blip and the
        // world-map marker kept pointing at the pad of the PREVIOUS landing.
        SendShipPlacement(session);
        SendShipStations(session);
        SendShipCombatStatus(session);
        SendEnvironment(session);
        SendDoors(session);
        QueueWorldPosters(session); // #4141: posters hung or taken down while this player was up in space
        SendShipRepairStatus(session); // the repair panel follows the ship, not the last console press (#1561)
        BroadcastShipTransit(session, session.CurrentLocationId, pad.CenterX + 0.5f, surfaceY, pad.CenterZ + 0.5f, landing: true); // others see the descent
    }

    /// <summary>Sends the active body's pads + live occupancy to a player (on world entry) — drives the pad
    /// markers on the world map.</summary>
    private void SendLandingPads(PlayerSession session)
    {
        var pads = new NetLandingPad[_landingPads.Count];
        for (int i = 0; i < _landingPads.Count; i++)
        {
            var p = _landingPads[i];
            pads[i] = PadStatusFor(_world.LocationId, p.Index, session);
            if (!pads[i].Mine && !pads[i].Occupied && PadBuiltOver(_world.LocationId, p))
            {
                MarkBuiltOver(pads[i]); // #3146
            }

            pads[i].X = p.CenterX;
            pads[i].Z = p.CenterZ;
            pads[i].Wet = p.Wet;
            pads[i].Depth = p.Depth;
            pads[i].Lava = p.Molten;
        }

        // This is the active body, so its day fraction is live (drives the world-map terminator client-side).
        Send(session, new LandingPadList { BodyId = _world.LocationId, Pads = WithBasePads(pads, _world.LocationId, session), TimeOfDay = (float)_dayFraction });
    }

    /// <summary>Re-sends the active body's pad list to everyone on it. The list is otherwise a world-entry
    /// snapshot: a pad claimed or released AFTER a bystander arrived stayed free/anonymous on their world
    /// map forever (#1020). Occupancy (<see cref="NetLandingPad.Mine"/>) is receiver-relative, so this must
    /// send per session rather than broadcast one message. Players up in space are skipped — their pad
    /// chooser owns the client's single pad-list slot and a fresh list arrives with their touchdown —
    /// except <paramref name="always"/>, the player whose arrival triggered the update. Whether a pad is built over
    /// (#3146) does not depend on the receiver, so the store is asked once per pad for the whole broadcast.</summary>
    private void BroadcastLandingPads(PlayerSession? always = null)
    {
        _padBuiltOverScope = new Dictionary<(string Body, int X, int Y, int Z), bool>();
        try
        {
            foreach (var s in JoinedInActiveWorld())
            {
                if (s != always && InSpace(s.State.PlayerId))
                {
                    continue;
                }

                SendLandingPads(s);
            }
        }
        finally
        {
            _padBuiltOverScope = null;
        }
    }

    /// <summary>The day fraction the player will arrive at when landing on <paramref name="bodyId"/>: the live time
    /// if it's the active body, else the activation default every world resets to. Lets the pad chooser draw the
    /// day/night terminator exactly where the surface will be on touchdown.</summary>
    private float BodyArrivalTimeOfDay(string bodyId)
        => (float)(_worlds.Find(bodyId)?.DayFraction ?? InitialDayFraction); // #2171: any loaded body, not only the active one

    /// <summary>Tells the players already on a body that another player's ship is arriving/departing at a pad, so
    /// they see a landing/launch animation (item 38). Sent only to the others on that body (not the mover, not
    /// anyone in space). Every landing and launch passes here, so its jets scare the animals off the pad too (#3149).</summary>
    private void BroadcastShipTransit(PlayerSession mover, string bodyId, float x, float y, float z, bool landing)
    {
        ScareAnimalsOffPad(bodyId, new Vector3f(x, y, z));
        ShipTransitFx? msg = null;
        SpaceStructure? design = null;
        foreach (var s in _sessions.Values)
        {
            if (!s.Joined || s == mover || s.CurrentLocationId != bodyId || InSpace(s.State.PlayerId))
            {
                continue;
            }

            msg ??= new ShipTransitFx
            {
                PlayerId = mover.State.PlayerId,
                Name = mover.State.Name,
                X = x,
                Y = y,
                Z = z,
                Landing = landing,
                Hull = mover.HullColor,
            };

            // The mover's REAL voxel ship design rides ahead of the FX, so the watcher's animation
            // shows the actual ship that is landing/launching, not a generic silhouette.
            design ??= BuildShipStructure(mover.State.PlayerId);
            SendShipDesign(s, design, "ship_remote");
            Send(s, msg);
        }
    }

    /// <summary>Replies to a client's request for a body's pads + occupancy (the pad chooser shown before landing).
    /// The body may be remote (not loaded), so positions are the deterministic base longitudes — exact dry-land
    /// positions arrive once the player is actually on the body; the chooser only needs index + occupancy.</summary>
    private void HandleRequestLandingPads(PlayerSession session, RequestLandingPadsIntent intent)
    {
        // Empty id = the body the player launched from (same convention HandleLeaveSpace resolves).
        // The reply must echo the REQUESTED id: the client gates its chooser on that exact string, so
        // answering with the resolved id (or not answering at all) froze the flight forever (#956).
        string requestedId = intent.BodyId ?? string.Empty;
        string resolvedId = requestedId.Length == 0 ? (session.CurrentLocationId ?? string.Empty) : requestedId;
        var body = _galaxy?.FindBody(resolvedId);
        if (body is null)
        {
            Send(session, new LandingPadList { BodyId = requestedId, Pads = System.Array.Empty<NetLandingPad>() });
            return;
        }

        // Compute the body's REAL pads (same source of truth as the in-world placement), so the chooser map
        // shows each pad exactly where the ship will touch down — including its true latitude (Z), not a line.
        var computed = ComputeLandingPadsForBody(body);
        var pads = new NetLandingPad[computed.Count];
        for (int i = 0; i < computed.Count; i++)
        {
            var p = computed[i];
            pads[i] = PadStatusFor(body.Id, p.Index, session);
            if (!pads[i].Mine && !pads[i].Occupied && PadBuiltOver(body.Id, p))
            {
                MarkBuiltOver(pads[i]); // #3146: the chooser shows it locked, with its reason
            }

            pads[i].X = p.CenterX;
            pads[i].Z = p.CenterZ;
            pads[i].Wet = p.Wet; // seabed pad (#1454) — the chooser says so before the player commits
            pads[i].Depth = p.Depth; // …and how deep (#1622)
            pads[i].Lava = p.Molten; // a pad standing in lava (old saves) — red, and only taken when nothing else is free
        }

        // #2173: the weather at each pad (the chooser shows it) and the system's weather (the map's weather layer).
        var padPlanet = _content.GetPlanet(body.PlanetType ?? string.Empty);
        if (padPlanet is not null)
        {
            int padCirc = WorldCircumferenceOf(body);
            FillPadWeather(body, padPlanet, padCirc, computed, pads);
        }

        SendSystemWeather(session);
        Send(session, new LandingPadList
        {
            BodyId = requestedId,
            Pads = WithBasePads(pads, body.Id, session),
            TimeOfDay = BodyArrivalTimeOfDay(body.Id),
            Sites = LandingSitesFor(session, body), // #4437: the Guardian scanner marks the settlements (information only)
            Signals = LandingSignalsFor(session, body), // #4727: the unread net fragments, so a near pad can be chosen
        });
    }

    /// <summary>The real pad set for a body (the chooser path). Resolves the body's planet type + circumference,
    /// then delegates to the shared <see cref="ComputeLandingPads"/>. Empty for a body with no surface (a
    /// station/wreck you dock with rather than land on).</summary>
    private List<LandingPad> ComputeLandingPadsForBody(CelestialBody body)
    {
        var planet = _content.GetPlanet(body.PlanetType ?? string.Empty);
        if (planet is null)
        {
            return new List<LandingPad>();
        }

        int circ = WorldCircumferenceOf(body);
        return ComputeLandingPads(planet, body.Kind, body.Id, circ);
    }

    // --- test hooks ---

    /// <summary>Number of pads on the active world.</summary>
    public int LandingPadCount => _landingPads.Count;

    /// <summary>Test hook: the pad centres (index, x, z) the approach landing map / pad chooser would advertise
    /// for the active body — i.e. what <see cref="HandleRequestLandingPads"/> derives. It MUST equal
    /// <see cref="LandingPadCenters"/>: the chooser map shows each pad exactly where the ship lands.</summary>
    public IReadOnlyList<(int Index, int X, int Z)> ApproachMapPadsForTest()
    {
        var body = _galaxy?.FindBody(_world.LocationId);
        if (body is null)
        {
            return System.Array.Empty<(int, int, int)>();
        }

        return ComputeLandingPadsForBody(body).ConvertAll(p => (p.Index, p.CenterX, p.CenterZ));
    }

    /// <summary>Test hook: the number of pads the approach landing map advertises for the active body.</summary>
    public int ApproachMapPadCountForTest() => ApproachMapPadsForTest().Count;

    /// <summary>Test hook (#4494): the pad count the claims, the star map and the traders use for a body.</summary>
    public int PadCountForTest(string bodyId)
    {
        var body = _galaxy?.FindBody(bodyId);
        return body is null ? 0 : PadCountFor(bodyId, body.PlanetType ?? _meta.DefaultPlanetType, body.Kind);
    }

    /// <summary>Pad centres (index, x, z) on the active world, for tests/inspection.</summary>
    public IReadOnlyList<(int Index, int X, int Z)> LandingPadCenters
        => _landingPads.ConvertAll(p => (p.Index, p.CenterX, p.CenterZ));

    /// <summary>Test hook (#4672): what a pad whose place is decided at a column of the active world becomes.</summary>
    public (int CenterY, bool Islet, bool Wet, bool Molten) DecidePadForTest(int x, int z)
    {
        var pad = DecidePad(_world.Planet, 0, x, z);
        return (pad.CenterY, pad.Islet, pad.Wet, pad.LavaIslet);
    }

    /// <summary>Test hook: the active world's sea level (int.MinValue on a dry world).</summary>
    public int SeaLevelForTest() => _generator.SeaLevel(_world.Planet);

    /// <summary>Test hook: the 2-D dry-and-flat nudge from a planned column on the active world (#1618) —
    /// where the pad would end up, and whether that footprint is dry.</summary>
    public (int X, int Z, bool Dry) NudgePadForTest(int baseX, int baseZ, int budget)
    {
        int latP = WorldConstants.LatitudePeriodFor(_world.Circumference);
        int latBand = System.Math.Max(0, System.Math.Min((int)(latP * 0.38), latP / 2 - LandingPadRadius - 8));
        var (x, z) = NudgePadToDryAndFlat(_world.Planet, baseX, baseZ, latBand, budget);
        return (x, z, !LandingFootprintWet(_world.Planet, x, z));
    }

    /// <summary>Test hook: the player pad preference (#1621) over synthetic pads (wet, islet) with the given
    /// occupied indices — dry &gt; islet &gt; seabed, ties by index.</summary>
    public static int PreferredPadIndexForTest(IReadOnlyList<(bool Wet, bool Islet)> pads, IReadOnlyCollection<int> occupied)
    {
        int best = -1, bestRank = int.MaxValue;
        for (int i = 0; i < pads.Count; i++)
        {
            if (occupied.Contains(i))
            {
                continue;
            }

            int rank = PadRank(new LandingPad { Index = i, Wet = pads[i].Wet, Islet = pads[i].Islet });
            if (rank < bestRank)
            {
                bestRank = rank;
                best = i;
            }
        }

        return best;
    }

    /// <summary>Test hook: a pad's centre, levelled ground height and its seabed/islet flags (#1453/#1454)
    /// plus the water depth over a seabed pad (#1622).</summary>
    public (int X, int Y, int Z, bool Wet, bool Islet, int Depth) LandingPadInfoForTest(int index)
    {
        if (_landingPads.Count == 0)
        {
            BuildLandingPads();
        }

        var pad = _landingPads[index];
        return (pad.CenterX, pad.CenterY, pad.CenterZ, pad.Wet, pad.Islet, pad.Depth);
    }

    /// <summary>Test hook: a pad's lava flags — standing in lava (<see cref="LandingPad.Molten"/>) and a generation-8
    /// basalt islet (<see cref="LandingPad.LavaIslet"/>).</summary>
    public (bool Molten, bool LavaIslet) LandingPadLavaForTest(int index)
    {
        if (_landingPads.Count == 0)
        {
            BuildLandingPads();
        }

        var pad = _landingPads[index];
        return (pad.Molten, pad.LavaIslet);
    }

    /// <summary>Test hook: the player pad preference over synthetic pads including lava pads — molten ranks last.</summary>
    public static int PreferredPadIndexWithLavaForTest(IReadOnlyList<(bool Wet, bool Islet, bool Molten)> pads, IReadOnlyCollection<int> occupied)
    {
        int best = -1, bestRank = int.MaxValue;
        for (int i = 0; i < pads.Count; i++)
        {
            if (occupied.Contains(i))
            {
                continue;
            }

            int rank = PadRank(new LandingPad { Index = i, Wet = pads[i].Wet, Islet = pads[i].Islet, Molten = pads[i].Molten });
            if (rank < bestRank)
            {
                bestRank = rank;
                best = i;
            }
        }

        return best;
    }

    /// <summary>Test hook: true if the active world's pad at this index sits on dry land (B36).</summary>
    public bool LandingPadIsDry(int index)
        => index >= 0 && index < _landingPads.Count && !LandingFootprintWet(_landingPads[index].CenterX, _landingPads[index].CenterZ);

    /// <summary>Test hook: true if a cell column lies on a reserved pad (checked at the pad's ground level).</summary>
    public bool IsOnLandingPadForTest(int x, int z)
    {
        foreach (var pad in _landingPads)
        {
            if (OnPadColumn(pad, x, z))
            {
                return IsOnLandingPad(new Vector3i(x, pad.CenterY + 1, z));
            }
        }

        return false;
    }

    /// <summary>Test hook: how many of the active world's pads are currently free.</summary>
    public int FreePadCountForTest(string exceptPlayerId = "") => FreePadCount(_world.LocationId, _landingPads.Count, exceptPlayerId);

    /// <summary>Test hook: runs the landing-pad claim for a player (mirrors a landing). Returns the chosen pad
    /// index (or -1 with a reason if the pad is taken / the body is full).</summary>
    public (int Chosen, string Reason) TryClaimPadForTest(PlayerSession session, int padIndex)
    {
        int chosen = TryClaimPad(session, _world.LocationId, _landingPads.Count, padIndex, out string reason);
        return (chosen, reason);
    }

    /// <summary>Test hook: routes a pad-list request through the real chooser handler (the E-landing path, #956).</summary>
    public void RequestLandingPadsForTest(PlayerSession session, string bodyId)
    {
        Serve(session);
        HandleRequestLandingPads(session, new RequestLandingPadsIntent { BodyId = bodyId });
    }

    /// <summary>Test hook: lands a pilot back on the body they launched from (the same-body chooser path, #957).</summary>
    public void LandOnCurrentBodyForTest(PlayerSession session, int padIndex = -1)
    {
        Serve(session);
        HandleLeaveSpace(session, new LeaveSpaceIntent { DestinationBodyId = string.Empty, PadIndex = padIndex });
    }
}
