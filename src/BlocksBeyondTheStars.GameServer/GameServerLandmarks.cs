// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// LANDMARKS (#3483, the school club's giant buildings): at most ONE giant authored building per planet, on about every
/// third planet — a leaning tower, a city gate, a mine — most of them ruins the shared ruin pass derives from the intact
/// design with the instance's seed, so no two look alike.
/// <list type="bullet">
/// <item><b>The gate.</b> <see cref="WorldDescription.LandmarkGeneration"/> (37). A server-side stamp: every chunk of every
/// generation stays bit-identical, the gate only keeps a landmark out of worlds created before it. Never on an asteroid,
/// an airless, gas or void world or the finale body; a type with a structure whitelist carries only landmarks that name it.</item>
/// <item><b>The roll and the pick.</b> <see cref="LandmarkRolls"/>: a pure hash of seed and body below
/// <c>ServerConfig.LandmarkChance</c> × the structures frequency. Then one of the planet's candidates
/// (<c>GameContent.LandmarksFor</c>: pack, planet type, <c>atmosphere</c>, <c>inhabited</c> = the body carries an inhabited
/// settlement) by weight, a quarter turn and the instance seed — each a hash of its own. Terrain generation 39: a candidate
/// that finds no seat gives way to another one (up to <see cref="LandmarkPickAttempts"/>), a span template seats across water
/// or a valley, and a type with fixed landmarks gets those instead of the roll (GameServerLandmarkSeats.cs).</item>
/// <item><b>Pinned, stamped once.</b> One placement record (<see cref="LandmarkRules.RecordKind"/>, index 0) holds the
/// template key, the seat, the turn, the seed and the ruin pass revision; the blocks are written once (feature
/// <c>landmark:&lt;index&gt;</c>) and a ruin stays as the players leave it. Every later load re-derives the layout from the record for
/// the markers — chests (once ever), doors, sound emitters, dens, residents. A body that was visited before the feature
/// gets a pinned skip: nothing ever grows next to a base after the fact.</item>
/// </list>
/// The stamp itself is in GameServerLandmarkStamp.cs, what the markers become in GameServerLandmarkLife.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The stamped-feature key of landmark <paramref name="index"/> of a body (0 = the rolled one; an admin's
    /// <c>/landmark</c> stamps take the next free index).</summary>
    private static string LandmarkFeature(int index) => LandmarkRules.RecordKind + ":" + index.ToString(CultureInfo.InvariantCulture);

    /// <summary>How far a landmark keeps from the pads' levelled ground beyond its own footprint.</summary>
    private const int LandmarkPadMargin = 16;

    /// <summary>One landmark of the active world.</summary>
    internal sealed partial class LandmarkInstance
    {
        public required StructureTemplate Template { get; init; }

        public required LandmarkLayout Layout { get; init; }

        /// <summary>World cell of structure-local (0, 0, 0) — Y is the world row of template row 0.</summary>
        public required Vector3i Origin { get; init; }

        /// <summary>World Y of the ground row (the seat).</summary>
        public required int GroundY { get; init; }

        public required long Seed { get; init; }

        /// <summary>#3986: the index of the landmark's placement record (<see cref="LandmarkRules.RecordKind"/>) — set for a
        /// landmark proper, null for the other kinds built on the landmark stack (giant wrecks, civilization sites, guide
        /// towers). Its fallen guardian giants are numbered from it (GameServerLandmarkGiants.cs).</summary>
        public int? RecordIndex { get; init; }

        public string Key => Template.Key;

        public SettlementStructure Structure => Layout.Structure;

        /// <summary>Exclusive upper corner of the box.</summary>
        public Vector3i Max => new(Origin.X + Structure.Width, Origin.Y + Structure.Height, Origin.Z + Structure.Length);

        /// <summary>Whether its box is read-only for players. Below terrain generation 39 an inhabited landmark (#3499: the
        /// template's <c>protected</c> flag on an intact one, through <see cref="IsLandmarkBlock"/>); from 39 the template's
        /// <see cref="StructureTemplate.Protection"/> (auto = while intact), held in the footprint registry
        /// (<see cref="IsProtectedStructureCell(Vector3i)"/>). Set when the instance is committed.</summary>
        public bool Protected { get; init; }

        /// <summary>Whether the world keeps the landmark rules from before terrain generation 39: the box guarded by
        /// <see cref="IsLandmarkBlock"/>, residents only in a protected landmark.</summary>
        public bool LegacyRules { get; init; }

        /// <summary>Whether its posts are staffed (residents at every profession, vendor and npc marker): below generation 39 a
        /// protected landmark; from 39 every intact one, whatever its protection.</summary>
        public bool Staffed => Civilization.Length == 0 && (LegacyRules ? Protected : !Layout.Ruined); // #3639: a lost civilization is never staffed

        public (int Cx, int Cz, int Hw, int Hl) Rect
            => (Origin.X + (Structure.Width / 2), Origin.Z + (Structure.Length / 2), (Structure.Width / 2) + 1, (Structure.Length / 2) + 1);

        /// <summary>The world cell of a structure-local cell (X not yet wrapped).</summary>
        public Vector3i Cell(Vector3i local) => new(Origin.X + local.X, Origin.Y + local.Y, Origin.Z + local.Z);

        /// <summary>The centre of the footprint at the seat.</summary>
        public Vector3f Center => new(Origin.X + (Structure.Width / 2f), GroundY + 1, Origin.Z + (Structure.Length / 2f));
    }

    /// <summary>What the stamp needs to know about one landmark: the pick, the seat and whether it is new.</summary>
    private sealed partial class LandmarkPlan
    {
        public required StructureTemplate Template;
        public required long Seed;
        public required int Turns;
        public int OriginX, OriginZ, GroundY;
        public string Seat = "flat";
        public int Index;
        public bool Fresh;
        public LandmarkLayout? Layout;

        /// <summary>The seat search found a place (the origin, the ground and the seat above are it).</summary>
        public bool Seated;

        /// <summary>The ruin-pass revision the landmark is built with (#3515): its world's for a fresh one
        /// (<see cref="LandmarkGenerator.RuinRevisionFor"/>), the pinned <c>rev</c> for a record (1 when a record carries none).</summary>
        public int Revision = LandmarkGenerator.RuinRevision;

        /// <summary>Stores the cells as a structure overlay even on a world below generation 39 — an admin's hand stamp of a
        /// template made for a newer generation (one of the school club's giants: millions of cells as block edits would
        /// stall the tick and bloat the save).</summary>
        public bool ForceOverlay;

        /// <summary>#4819: a landmark, a civilization's site or a guide tower of a world of refined structures (its record's
        /// <c>look=1</c>): its cells are written with their look. A record without the pin stays plain for ever.</summary>
        public bool Look;

        /// <summary>#4766: a giant wreck built with its ship's trim (its record's <c>trim=1</c>).</summary>
        public bool Trimmed;

        /// <summary>#4890: the ships parked in a giant wreck wear their own trim (its record's <c>trim=2</c>).</summary>
        public bool ParkedTrimmed;

        /// <summary>Whether a giant wreck lies under a sky with air (its record's <c>air</c>): plants, no ice.</summary>
        public bool Atmosphere;
    }

    private List<LandmarkInstance> _landmarks => _worlds.Active.Landmarks;

    /// <summary>Test seam: the landmarks of the active world.</summary>
    internal IReadOnlyList<LandmarkInstance> LandmarksForTest => _landmarks;

    /// <summary>Whether body <paramref name="locationId"/> of the world <paramref name="worldSeed"/> rolls a landmark.</summary>
    internal static bool LandmarkRolls(long worldSeed, string locationId, double chance)
        => LaneRoll(worldSeed, "landmark:" + locationId) < System.Math.Clamp(chance, 0.0, 1.0);

    /// <summary>Whether the active world may carry a landmark at all (the gate, the kind of body, the whitelist).</summary>
    private bool LandmarksAllowed(PlanetType planet, bool restricted)
        => _config.PlaceLandmarks && StructureType(StructureTypeRules.Landmark) is { Enabled: true } rules // #3517: data/structure_types.json
           && _generator.TerrainGeneration >= rules.MinGeneration
           && StructureConditionsHold(StructureTypeRules.Landmark, planet) // not void, gas, airless or an asteroid, as shipped
           && StructureKindAllowed(StructureTypeRules.Landmark, planet, restricted);

    /// <summary>An asteroid: a body of the asteroid-field kind, or a type of the asteroid family (the school club's KuBa-W too).</summary>
    private bool IsAsteroidBody(PlanetType planet)
        => planet.Key.StartsWith("asteroid", System.StringComparison.Ordinal)
           || _galaxy?.Systems.SelectMany(s => s.Bodies).FirstOrDefault(b => b.Id == _world.LocationId)?.Kind == CelestialKind.AsteroidField;

    /// <summary>The boot stamp (one line in the structure chain, before the buried ruins so the vaults, cubes, chests and
    /// unique sites stamped after it keep clear): replay the record, or — on a body untouched at load — roll, pick, seat and
    /// stamp.</summary>
    private IEnumerable<string> StampLandmarks(bool restricted, WorldLoadPace pace)
    {
        var loaded = _worlds.Active;
        if (loaded.LandmarksStamped)
        {
            yield break;
        }

        loaded.LandmarksStamped = true;
        var planet = _world.Planet;
        if (planet is null || !LandmarksAllowed(planet, restricted))
        {
            yield break;
        }

        var records = LandmarkRecordsHere();
        if (records.Count > 0)
        {
            foreach (string cut in ReplayLandmarks(planet, records, pace))
            {
                yield return cut;
            }

            yield break;
        }

        // The school club's landmarks (generation 39): a type with fixed landmarks gets every one of them, never a roll.
        if (SchoolClubLandmarkWorld && FixedLandmarksHere(planet) is { Count: > 0 } fixedOnes)
        {
            foreach (string cut in StampFixedLandmarks(fixedOnes, pace))
            {
                yield return cut;
            }

            yield break;
        }

        var found = new Outcome<LandmarkPlan>();
        if (loaded.VirginAtLoad && !CivilizationSuppresses(StructureTypeRules.Landmark)) // #3639
        {
            foreach (string cut in PlanLandmark(planet, restricted, found, pace))
            {
                yield return cut;
            }
        }

        if (found.Value is not { } plan)
        {
            RecordPlacementSkip(LandmarkRules.RecordKind, 0); // decided once: none here (no roll, no fit, or a visited body)
            SavePlacementRecords();
            yield break;
        }

        foreach (string cut in CommitLandmark(plan, pace))
        {
            yield return cut;
        }
    }

    /// <summary>The body's landmark records, every one of which is replayed: index 0 is the rolled landmark, higher ones an admin
    /// stamped by hand. #3980: the given places' records (GivenLandmarkIndexBase on) are the structures stage's first stamper's
    /// (GameServerGivenPlaces.cs).</summary>
    private List<StructurePlacementRecord> LandmarkRecordsHere()
        => _meta.Placements.Where(r => r.LocationId == _world.LocationId && r.Kind == LandmarkRules.RecordKind && !IsGivenLandmarkIndex(r.Index))
            .OrderBy(r => r.Index).ToList();

    /// <summary>Puts back every landmark the body has a record of, and plans what a crash left unrecorded.</summary>
    private IEnumerable<string> ReplayLandmarks(PlanetType planet, List<StructurePlacementRecord> records, WorldLoadPace pace)
    {
        foreach (var rec in records)
        {
            if (rec.Placed && LandmarkPlanFromRecord(rec) is { } pinned)
            {
                foreach (string cut in CommitLandmark(pinned, pace))
                {
                    yield return cut;
                }
            }
        }

        if (SchoolClubLandmarkWorld && FixedLandmarksHere(planet) is { Count: > 0 } pending)
        {
            foreach (string cut in StampMissingFixedLandmarks(pending, records, pace))
            {
                yield return cut;
            }
        }
    }

    /// <summary>A fresh plan: the roll, the weighted pick among the planet's candidates that fit the body, the turn and the
    /// seat. Nothing found when the body carries none.</summary>
    private IEnumerable<string> PlanLandmark(PlanetType planet, bool restricted, Outcome<LandmarkPlan> found, WorldLoadPace pace)
    {
        double factor = System.Math.Clamp(_meta.Description.Settlements.StructureFactor(), 0.0, 2.0);
        if (factor <= 0 || !LandmarkRolls(_meta.Seed, _world.LocationId, StructureChance(StructureTypeRules.Landmark, _config.LandmarkChance) * factor))
        {
            yield break;
        }

        var candidates = LandmarkCandidates(planet, restricted);
        if (candidates.Count == 0)
        {
            yield break;
        }

        string body = _world.LocationId;
        for (int attempt = 0; candidates.Count > 0; attempt++)
        {
            if (pace.Due)
            {
                yield return "planning a landmark";
            }

            var template = PickLandmark(candidates, attempt == 0 ? "landmark:pick:" + body
                : "landmark:pick:" + body + ":" + attempt.ToString(CultureInfo.InvariantCulture));
            var plan = FreshLandmarkPlan(body, template);
            foreach (string cut in BuildLandmarkLayout(plan, pace))
            {
                yield return cut;
            }

            if (plan.Layout is not null)
            {
                foreach (string cut in TrySeatLandmark(plan, avoidPlayerEdits: false, pace))
                {
                    yield return cut;
                }
            }

            if (plan.Seated)
            {
                found.Value = plan;
                yield break;
            }

            // Generation 39: a candidate with no seat on this body (a bridge without a river) gives way to another one; an
            // older world keeps its one pick.
            if (!SchoolClubLandmarkWorld || attempt + 1 >= LandmarkPickAttempts)
            {
                break;
            }

            candidates.Remove(template);
        }

        ReportStamp(LandmarkRules.RecordKind, 1, 0);
    }

    /// <summary>The plan of a landmark picked now, with the body's own seed and turn; it has no layout and no seat yet.</summary>
    private LandmarkPlan FreshLandmarkPlan(string body, StructureTemplate template) => new()
    {
        Template = template,
        Seed = unchecked((long)StableHashing.Mixed("landmark:" + body, _meta.Seed)),
        Turns = template.IsSource ? 0 : StableHashing.Index("landmark:turn:" + body, _meta.Seed, 4), // #3518: an entry stands as built
        Fresh = true,
    };

    /// <summary>The landmarks the body may carry: those of its type that fit it, then the generator entries.</summary>
    private List<StructureTemplate> LandmarkCandidates(PlanetType planet, bool restricted)
    {
        var candidates = _content.LandmarksFor(_meta.Description.EnabledStructurePacks, planet.Key, atmosphere: !planet.IsAirless,
                inhabited: InhabitedSettlementCount > 0, namedTypeOnly: restricted)
            .Where(t => LandmarkFitsBody(t, _world.Circumference)).ToList();
        if (TemplatePipelineWorld)
        {
            // #3518: the generator entries after the authored landmarks (none: the same pick as before). Their size is the
            // source's — the seat search decides whether one fits.
            candidates.AddRange(_content.LandmarksFor(_meta.Description.EnabledStructurePacks, planet.Key, atmosphere: !planet.IsAirless,
                inhabited: InhabitedSettlementCount > 0, namedTypeOnly: restricted, sources: true));
        }

        // The school club's landmarks name minTerrainGeneration 39: an older world never rolls them (none of its candidates
        // moves — a template without the field is offered as before).
        RemoveYoungerLandmarks(candidates, _generator.TerrainGeneration); // GameServerLandmarkGate.cs (#4216: the restaurant is 52)
        return candidates;
    }

    /// <summary>How many candidates a generation-39 body tries before it carries none (each try is a full seat search).</summary>
    private const int LandmarkPickAttempts = 4;

    /// <summary>One of the candidates by weight (clamped to ≥ 1), drawn by a hash of the lane and the world seed.</summary>
    private StructureTemplate PickLandmark(List<StructureTemplate> candidates, string lane)
    {
        int total = candidates.Sum(t => System.Math.Max(1, t.Weight));
        int at = (int)(StableHashing.Unit(lane, _meta.Seed) * total);
        foreach (var t in candidates)
        {
            at -= System.Math.Max(1, t.Weight);
            if (at < 0)
            {
                return t;
            }
        }

        return candidates[candidates.Count - 1];
    }

    /// <summary>A body carries a landmark only when it is several footprints around and a latitude band is left over — a
    /// giant on a small moon would wrap half of it.</summary>
    internal static bool LandmarkFitsBody(StructureTemplate t, int circumference)
    {
        int size = System.Math.Max(t.Width, t.Length);
        return circumference >= LandmarkRules.MinCircumferenceFootprints * size
               && (WorldConstants.LatitudePeriodFor(circumference) / 2) - (size / 2) - 16 >= 16;
    }

    private string LandmarkSurfaceBlock()
    {
        var planet = _world.Planet;
        return planet.Biomes.Count > 0 ? planet.Biomes[0].SurfaceBlock : planet.SurfaceBlock;
    }

    /// <summary>Builds the plan's layout: the authored body, or (#3518) a generator entry's build — none (warned) when its source can
    /// no longer build it. A fresh plan first takes its world's ruin revision (generation 39: revision 2, the lattice breaks;
    /// an older world: revision 1, as it always stamped; a map world at least its pipeline generation's, #3981).</summary>
    private IEnumerable<string> BuildLandmarkLayout(LandmarkPlan plan, WorldLoadPace pace)
    {
        if (plan.Fresh)
        {
            plan.Revision = LandmarkGenerator.RuinRevisionFor(PipelineGeneration(_generator.TerrainGeneration));
            plan.Look = RefinedWorld; // the save's own generation: a map world in an old save stays plain
        }

        bool look = BuildsLook(plan, LandmarkFeature(plan.Index));
        if (plan.Template.IsSource)
        {
            plan.Layout = BuildSourceLandmark(plan.Template, plan.Seed, plan.Revision, look);
            yield break;
        }

        var into = new LandmarkBuild();
        foreach (string cut in Raise(LandmarkGenerator.BuildInSlices(plan.Template, plan.Seed, plan.Turns, _content, LandmarkSurfaceBlock(), into,
                     ruin: null, plan.Revision, look: look), pace))
        {
            yield return cut;
        }

        plan.Layout = into.Layout;
    }

    /// <summary>#4819: whether a plan's layout is built with its look now — only while its cells are still to be written. Later loads
    /// need the markers alone, which the look never moves, and are spared the time.</summary>
    private bool BuildsLook(LandmarkPlan plan, string feature) => plan.Look && !FeatureStamped(feature);

    /// <summary>What a landmark keeps clear of: every pad (with a wide margin), the wreck site, the settlements, the rail
    /// line and its ruin, the lodges, the Sounder sites, the fallen ruins, the monuments, the camps, the factories, the labs.</summary>
    private List<(int Cx, int Cz, int Hw, int Hl)> LandmarkReserved()
    {
        var reserved = new List<(int Cx, int Cz, int Hw, int Hl)>();
        foreach (var pad in _landingPads)
        {
            reserved.Add((pad.CenterX, pad.CenterZ, LandingPadRadius + LandmarkPadMargin, LandingPadRadius + LandmarkPadMargin));
        }

        var (wreckX, wreckZ) = WreckAnchorFor(_landingPads);
        reserved.Add((wreckX, wreckZ, WreckReservedHalfExtent + 2, WreckReservedHalfExtent + 2));
        void Box(Vector3i min, Vector3i max) => reserved.Add(((min.X + max.X) / 2, (min.Z + max.Z) / 2, ((max.X - min.X) / 2) + 1, ((max.Z - min.Z) / 2) + 1));
        _settlements.ForEach(s => Box(s.Min, s.Max));
        AppendIntercityReservations(reserved);
        AppendRailRuinReservations(reserved);
        AppendLodgeReservations(reserved);
        AppendSounderWorldReservations(reserved);
        reserved.AddRange(_worlds.Active.RuinFootprints);
        _monuments.ForEach(m => Box(m.Min, m.Max));
        _banditCamps.ForEach(c => Box(c.Min, c.Max));
        _factories.ForEach(f => Box(f.Min, f.Max));
        _spsLabs.ForEach(l => Box(l.Min, l.Max));
        return reserved;
    }

    /// <summary>Seats the planned landmark with the guaranteed search (#586). A landmark that only stands on the ground may
    /// stand in water on its piers (a bridge, a drowned gate); one with an underground part needs dry, even ground for its
    /// way in, and nothing may stand in lava. The plan says whether it is seated.</summary>
    private IEnumerable<string> TrySeatLandmark(LandmarkPlan plan, bool avoidPlayerEdits, WorldLoadPace pace)
    {
        if (SchoolClubLandmarkWorld && LandmarkRules.IsSpanSeat(plan.Template))
        {
            foreach (string cut in TrySeatLandmarkSpan(plan, pace)) // generation 39: a span across water or a valley (GameServerLandmarkSeats.cs)
            {
                yield return cut;
            }

            yield break;
        }

        var layout = plan.Layout!;
        bool buried = layout.GroundRow > 0;
        var policy = new SeatPolicy(AllowStilts: !buried, AllowLava: false, PreferRugged: false);
        var seats = buried ? SeatStyles.Flat | SeatStyles.Slope : SeatStyles.Any;
        var find = new SeatSearch(layout.Structure, RngFor(plan.Seed, "search"),
            KeepClearFor(StructureTypeRules.Landmark, LandmarkReserved()), policy) // #3514: generation 38: the registry
        {
            AvoidPlayerEdits = avoidPlayerEdits,
            SiteKind = StructureTypeRules.Landmark,
            AllowedSeats = seats,
        };
        foreach (string cut in SeekSeat(find, pace))
        {
            yield return cut;
        }

        TakeSeat(plan, find);
    }

    /// <summary>Gives a plan the seat its search found, if it found one.</summary>
    private static void TakeSeat(LandmarkPlan plan, SeatSearch find)
    {
        if (find.Found)
        {
            plan.Seated = true;
            (plan.OriginX, plan.OriginZ, plan.GroundY, plan.Seat) = (find.Origin.X, find.Origin.Z, find.GroundY, find.Seat);
        }
    }

    // ---------------------------------------------------------------- the record

    /// <summary>The pin of a landmark's, a civilization site's or a guide tower's record that was stamped with its look (#4819).</summary>
    internal const string LandmarkLookPin = "look";

    private string LandmarkPin(LandmarkPlan plan)
    {
        var pin = new MarkerSettings()
            .Set("turns", plan.Turns)
            .Set("rev", plan.Revision)
            .Set("seed", plan.Seed.ToString(CultureInfo.InvariantCulture));
        if (plan.Template.IsSource)
        {
            pin.Set(SourceTemplates.PinKey, plan.Template.Source); // #3518: built by a source — replayed only through one
        }

        if (LandmarkOverlayWorld || plan.ForceOverlay)
        {
            pin.Set(LandmarkStoragePin, LandmarkOverlayStorage); // generation 39: its cells are one structure overlay (GameServerLandmarkOverlay.cs)
        }

        if (plan.Look)
        {
            pin.Set(LandmarkLookPin, 1);
        }

        return pin.ToString();
    }

    /// <summary>The plan a placed record pins — null when its template is gone (the blocks stay, nothing is re-derived). #3518:
    /// a record pinned to a generator entry (<c>src=…</c>) replays only through that entry's source, an authored record only
    /// through an authored landmark — a key that changed sides is gone too. Its layout is built by the commit.</summary>
    private LandmarkPlan? LandmarkPlanFromRecord(StructurePlacementRecord rec)
    {
        var template = _content.LandmarkByKey(rec.Template);
        if (template is null)
        {
            _log.Warn($"Landmark '{rec.Template}' on '{_world.LocationId}' is no longer in the content — its blocks stay, nothing else is restored.");
            return null;
        }

        var pin = MarkerSettings.Parse(rec.KitLayout);
        string pinnedSource = pin.Get(SourceTemplates.PinKey);
        if (!string.Equals(pinnedSource, template.IsSource ? template.Source.Trim() : string.Empty, System.StringComparison.Ordinal))
        {
            _log.Warn($"Landmark '{rec.Template}' on '{_world.LocationId}' was built {(pinnedSource.Length > 0 ? "by the source '" + pinnedSource + "'" : "from its authored body")}, " +
                      "which the content no longer holds under that key — its blocks stay, nothing else is restored.");
            return null;
        }

        long seed = long.TryParse(pin.Get("seed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long s)
            ? s
            : unchecked((long)StableHashing.Mixed("landmark:" + _world.LocationId, _meta.Seed));
        return new LandmarkPlan
        {
            Template = template,
            Seed = seed,
            Turns = pin.GetInt("turns", 0),
            Revision = pin.GetInt("rev", 1), // #3515: replay through the revision it was stamped with
            Look = pin.GetInt(LandmarkLookPin, 0) != 0,
            OriginX = rec.X,
            OriginZ = rec.Z,
            GroundY = rec.GroundY,
            Seat = rec.Seat,
            Index = rec.Index,
        };
    }

    /// <summary>Pins a fresh landmark, stamps its blocks once, then builds the runtime instance and what its markers become.</summary>
    private IEnumerable<string> CommitLandmark(LandmarkPlan plan, WorldLoadPace pace)
    {
        if (plan.Layout is null) // a replayed record's plan: only now, so that the building of it can stop on its way too
        {
            foreach (string cut in BuildLandmarkLayout(plan, pace))
            {
                yield return cut;
            }
        }

        if (plan.Layout is not { } layout)
        {
            yield break; // its source no longer builds it: its blocks stay, nothing else is restored
        }

        if (plan.Fresh)
        {
            RecordPlacement(LandmarkRules.RecordKind, plan.Index, new Vector3i(plan.OriginX, plan.GroundY, plan.OriginZ), plan.GroundY, false, plan.Seat,
                plan.Template.Name, plan.Template.Key, kitLayout: LandmarkPin(plan), hashRevision: StructurePlacementRecord.MixedHashRevision);
            SavePlacementRecords();
            // #3571: a fresh landmark of the boot's structures stage reserves its ground (an admin placement does not — the
            // stage flag is down then); a span across water seats "span" and reserves none.
            ReserveSiteGround(StructureTypeRules.Landmark, layout.Structure.Width, layout.Structure.Length,
                new Vector3i(plan.OriginX, plan.GroundY, plan.OriginZ), plan.GroundY, plan.Seat);
        }

        bool legacy = !SchoolClubLandmarkWorld;
        var instance = new LandmarkInstance
        {
            Template = plan.Template,
            Layout = layout,
            Origin = new Vector3i(plan.OriginX, plan.GroundY - layout.GroundRow, plan.OriginZ),
            GroundY = plan.GroundY,
            Seed = plan.Seed,
            RecordIndex = plan.Index,
            LegacyRules = legacy,
            Protected = legacy ? plan.Template.Protected && !layout.Ruined : LandmarkRules.IsProtected(plan.Template, byKind: !layout.Ruined),
        };

        string how = (layout.Ruined ? "ruin" : "intact") + ", seat " + plan.Seat;
        foreach (string cut in StampLandmarkCells(instance, LandmarkFeature(plan.Index), "landmark", how, plan.Seat, pace))
        {
            yield return cut;
        }

        if (pace.Due)
        {
            yield return "a landmark's life";
        }

        _landmarks.Add(instance);
        PinLandmarkGiants(instance); // #3986: the records of the fallen giants it carries (none for almost every landmark)
        RegisterLandmarkGround(instance, plan.Seat);
        MaterializeLandmark(instance);
        if (plan.Fresh)
        {
            ReportStamp(LandmarkRules.RecordKind, 1, 1);
        }
    }

    /// <summary>Stamps the cells of a landmark, a giant wreck or a guide tower once in the life of the save.</summary>
    private IEnumerable<string> StampLandmarkCells(LandmarkInstance instance, string feature, string what, string how, string seat, WorldLoadPace pace)
    {
        if (FeatureStamped(feature))
        {
            yield break;
        }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var cells = new Outcome<int>();
        foreach (string cut in InTransactions(WriteLandmark(instance, seat, cells, pace)))
        {
            yield return cut;
        }

        MarkFeatureStamped(feature); // after the commit: a crash mid-stamp re-stamps, never half-marks
        var s = instance.Structure;
        _log.Info($"Stamped {what} '{instance.Key}' ({s.Width}×{s.Height}×{s.Length}, {how}) on '{_world.LocationId}': " +
                  $"{cells.Value} cells in {clock.ElapsedMilliseconds} ms.");
    }

    private void RegisterLandmarkGround(LandmarkInstance instance, string seat)
    {
        if (instance.Protected && !instance.LegacyRules)
        {
            // generation 39: the box, down through the plinth (or the piles), is protected through the footprint registry
            int foot = seat is "stilts" or LandmarkRules.SeatSpan ? LandmarkPileDepth : LandmarkPlinthDepth;
            RegisterProtectedFootprint(StructureTypeRules.Landmark, instance.Rect, new StructureFootprints.GuardBox(
                instance.Origin.X, instance.Origin.Y - foot, instance.Origin.Z,
                instance.Max.X - 1, instance.Max.Y - 1, instance.Max.Z - 1));
        }
        else
        {
            RegisterFootprint(StructureTypeRules.Landmark, instance.Rect); // #3514
        }
    }

    // ---------------------------------------------------------------- keeping clear

    /// <summary>Whether a point (or a small area around it) lies in a landmark's footprint — the stampers that ask
    /// <see cref="OverlapsAnySettlement"/> (the vaults, the cubes, the chests, the unique sites) keep clear of it. #3610: a
    /// giant wreck's footprint counts too (none stands on a world without one).</summary>
    private bool OverlapsLandmark(int x, int z, int halfExtent)
    {
        foreach (var lm in _landmarks)
        {
            var (cx, cz, hw, hl) = lm.Rect;
            int dx = System.Math.Abs(WorldConstants.WrapDeltaX(x - cx, _world.Circumference));
            if (dx < hw + halfExtent + SettlementCollisionMargin && System.Math.Abs(z - cz) < hl + halfExtent + SettlementCollisionMargin)
            {
                return true;
            }
        }

        return OverlapsGiantWreck(x, z, halfExtent) || OverlapsCivilizationSite(x, z, halfExtent)
               || OverlapsSpsTower(x, z, halfExtent); // #3893: a guide tower's footprint too
    }

    /// <summary>The landmark whose box holds the cell, or null.</summary>
    private LandmarkInstance? LandmarkAt(Vector3i cell)
    {
        foreach (var lm in _landmarks)
        {
            int dx = WorldConstants.WrapDeltaX(cell.X - lm.Origin.X, _world.Circumference);
            if (dx >= 0 && dx < lm.Structure.Width && cell.Y >= lm.Origin.Y && cell.Y < lm.Max.Y
                && cell.Z >= lm.Origin.Z && cell.Z < lm.Max.Z)
            {
                return lm;
            }
        }

        return null;
    }
}
