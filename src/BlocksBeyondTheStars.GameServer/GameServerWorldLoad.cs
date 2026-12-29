// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The load of a world as a list of steps (#4789). There is ONE list (<see cref="WorldLoadSteps"/>) and two drivers:
/// <see cref="LoadWorld"/> runs it at once — the start of the server, a landing, a join, a respawn — and
/// <see cref="WorldLoadSystem"/> runs it a few milliseconds per tick while the others play on. Both give the same world, bit for bit.
/// <para>What a step must keep to: the active cursor stands on the loading world while it runs and nowhere else, so whatever has to
/// live from one step to the next belongs into <see cref="LoadedWorld"/>, never into a field of the server — other worlds tick, and
/// may even be loaded, between two steps. Nobody else sees the world before its last step (<see cref="WorldManager.Adopt"/>).</para>
/// <para>A step that may take longer than a tick stops on its way and goes on in a later one; the same rules hold wherever it
/// stops (GameServerWorldLoadSlices.cs).</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Ensures the world for a body is resident (creating + initialising it the first time) and
    /// makes it the active cursor. Cached: a revisited world keeps its in-memory state. A load of the body that is running in
    /// steps is finished at once. Returns the world.</summary>
    private LoadedWorld LoadWorld(string planetTypeKey, string locationId)
    {
        var planet = _content.GetPlanet(planetTypeKey)
                     ?? throw new InvalidOperationException($"Unknown planet type '{planetTypeKey}'.");

        if (_worlds.Find(locationId) is { } resident)
        {
            _worlds.Active = resident;
            StampWorldModes(resident, planet);
            return resident; // already resident — keep its fauna/structures/edits
        }

        _bodyPrewarmSystem.FinishNow(locationId);
        return FinishWorldLoad(_worldLoadSystem.TakeRun(locationId) ?? new WorldLoadRun(locationId, null, _uptime), planet);
    }

    /// <summary>Runs everything a load has left, on this call. When a step throws, the half world is gone and the cursor is back
    /// where it was; the exception goes on to the caller.</summary>
    private LoadedWorld FinishWorldLoad(WorldLoadRun run, PlanetType planet)
    {
        var previous = _worlds.Active;
        run.Pace.RunThrough();
        try
        {
            if (run.World is null)
            {
                OpenWorldLoad(run, planet);
            }

            var world = run.World!;
            while (run.StepsLeft)
            {
                if (run.NextIsStructure)
                {
                    BootStage("structures", () => RunStructureSteps(run));
                }
                else
                {
                    _worldLoadSystem.RunStep(run);
                }
            }

            _worlds.Active = world;
            AdoptLoadedWorld(run);
            return world;
        }
        catch (Exception ex)
        {
            _worlds.Active = previous;
            DropHalfWorld(run, ex);
            throw;
        }
    }

    private void RunStructureSteps(WorldLoadRun run)
    {
        while (run.StepsLeft && run.NextIsStructure)
        {
            _worldLoadSystem.RunStep(run);
        }
    }

    /// <summary>Creates the world of a load — unseen by everybody else — with its list of steps, and makes it the active cursor.</summary>
    private void OpenWorldLoad(WorldLoadRun run, PlanetType planet)
    {
        // The walkable circumference varies by body: asteroids are tiny, moons small, planets large
        // (deterministic from the body id + its size class), and the noise/wrap/chunk keys all use it.
        var body = _galaxy?.FindBody(run.LocationId);
        // #549: the archetype's size bias stretches the band (lone giant up to 16000, swarm dwarf down to
        // 4000); bodies outside the galaxy (station interiors, ship worlds) carry no bias.
        // #2691: from terrain generation 26 the size is seeded by the world as well (older saves keep their classic sizes).
        int circumference = WorldCircumferenceOf(run.LocationId, SizeClassOf(body, planet), body?.SizeBias ?? 0f);
        var world = _worlds.CreateLoading(planet, run.LocationId, circumference);
        StampWorldModes(world, planet);
        run.Attach(world, WorldLoadSteps(world, planet));
    }

    private static WorldConstants.WorldSizeClass SizeClassOf(CelestialBody? body, PlanetType planet)
        => WorldConstants.SizeClassFor(body?.Kind ?? CelestialKind.Planet, planet.Key);

    /// <summary>The stamps a world's own generator is configured with.</summary>
    private void StampWorldModes(LoadedWorld world, PlanetType planet)
    {
        var body = _galaxy?.FindBody(world.LocationId);
        world.SizeClass = SizeClassOf(body, planet); // remembered for the per-world gravity band seeded in InitWeather
        // Airless MOONS get cratered regolith too (item 33) — even when their planet type normally has air on a
        // full planet. The asteroid type carries Cratered in data, so it's handled by the planet type itself.
        world.World.Cratered = IsAirlessMoon(body, planet); // stamped on the world so chunk gen re-configures fully (#424 S13)
        // Frontier scaling (#1122): outer systems generate richer rare-tier veins. Stamped like Cratered,
        // so every chunk generation re-configures the shared generator with it.
        world.World.FrontierOreBoost = FrontierOreBoostFor(FrontierTierForBody(world.LocationId));
        // Configure this world's own generator (#2235) with the stamps just set (size, cratering, pads —
        // LandingPadFlats is still empty for a brand-new world; BuildLandingPads refills it).
        // The location id salts the per-body identity (#478): terrain character, rosters, structures.
        world.World.ApplyGeneratorMode();
    }

    /// <summary>The last step is done: from here on the world is resident for everybody.</summary>
    private void AdoptLoadedWorld(WorldLoadRun run)
    {
        var world = run.World!;
        _unfinishedBodySystem.End(run.LocationId);
        _worlds.Adopt(world);
        world.IdleSince = _uptime;
        run.MarkReady(_uptime);
    }

    /// <summary>A step threw: the half world goes, and with it what the save already holds of a first load. The body can be loaded again.</summary>
    private void DropHalfWorld(WorldLoadRun run, Exception error)
    {
        _worlds.DropLoading(run.LocationId);
        run.MarkFailed(_uptime);
        _log.Error($"[world] '{run.LocationId}' could not be loaded, step '{run.StepName}': {error}");
        if (run.World is not { VirginAtLoad: true })
        {
            return; // never for a body somebody has built on: that load only read
        }

        try
        {
            _unfinishedBodySystem.Forget(run.LocationId);
        }
        catch (Exception again)
        {
            // The save cannot be written, which may be why the step threw. The record stays open: the next load, or the next start, tries it again.
            _log.Error($"[world] What the load of '{run.LocationId}' had written could not be taken back yet: {again}");
        }
    }

    // ------------------------------------------------------------------ the steps

    /// <summary>Everything a fresh world needs, in the order it is built. Building the list does nothing yet.</summary>
    private List<WorldLoadStep> WorldLoadSteps(LoadedWorld world, PlanetType planet)
    {
        // The player's own ship is stamped per-player on join/travel (not here), so each player gets their ship in their world.
        var steps = new List<WorldLoadStep>
        {
            new("state", false, ResetWorldRuntimeState),
            new("weather", false, () => BootStage("weather", InitWeather)),
            new("first visit", false, () => NoteFirstVisit(world)),
            // The flora registry is built on EVERY world, void or not (#628). A station grows nothing of its own,
            // but its hydroponics bay holds real crops — and without the registry the server would not recognise
            // them as flora at all, so harvesting one would not schedule a regrow and no seed could be planted
            // aboard. What keeps plants out of open space is the enclosure test in the regrow/plant paths, not
            // this registry. On a void world the species roster comes out empty, which is exactly right: crops
            // are cultivated, so they carry no world identity anyway.
            new("flora", false, () => BootStage("flora", () =>
            {
                InitFlora();
                LoadFloraRegrow(); // restore persisted harvest regrowths so a restart doesn't strand bare cells
                LoadWeatherDeposits(); // #900: restore settled snow so a restart doesn't strand cells that can never melt
            })),
            new("events", false, () => WireWorldEvents(world)),
            new("containers", false, () => BootStage("containers", LoadContainers)), // every world, void ones included: a station's placed crates persist like a planet's (#1562)
        };

        // A void world (an orbital station) has no terrain, so it gets none of the OTHER planet-surface
        // content — no fauna/fluids, no settlements/wrecks/landing zones. Only its stamped structure lives
        // there (the caller stamps it). Weather is initialised above so the env reads its space-sky settings.
        if (!planet.Void)
        {
            AddSurfaceSteps(steps);
            AddStructureSteps(steps, world, planet);
        }

        AddEntitySteps(steps);
        return steps;
    }

    /// <summary>#586: decides the placement mode BEFORE anything writes blocks. No persisted edits at all ⇒ the
    /// world was never materialised ⇒ the guaranteed (escalating) placement search may run; otherwise the
    /// frozen legacy search re-derives positions so structures stay attached to their stamped blocks.</summary>
    private void NoteFirstVisit(LoadedWorld world)
    {
        _unfinishedBodySystem.Forget(world.LocationId); // #4789: a load that broke off and could not be taken back then
        world.VirginAtLoad = !_repo.HasAnyBlockEdits(world.LocationId);
        world.StampReport.Clear();
        _unfinishedBodySystem.Begin(world);
    }

    /// <summary>What listens to the block changes of a world.</summary>
    private void WireWorldEvents(LoadedWorld world)
    {
        var resident = world.World;
        resident.BlockSet += cell => MarkBaseWallsDirty(resident, cell); // #1367: a build inside a base's box refreshes its wall fill
        resident.BlockSet += cell => MarkBaseAirDirty(resident, cell); // #2543: ...and its sealed-room air
        resident.PlayerBlockSet += cell => GrowBaseWallReach(resident, cell); // #1862: what a player builds sizes the base's fill box
        resident.PlayerBlockSet += cell => GrowBaseAirTop(resident, cell); // #2651: ...and lifts its sky line over the tallest build
        resident.PlayerBlockSet += cell => NoteBaseAnchorEdit(resident, cell); // #3211: ...and joins the base's anchored chunks
        resident.BlockSet += cell => MarkBaseIndexDirty(resident, cell); // #1865: a bed, a post or a crop changed near a base
        resident.BlockSet += cell => OnSentryChainCellSet(resident, cell); // #2879: a sentry post or power relay came or went
        resident.BlockSet += cell => MarkNpcPathsDirty(world, cell); // #1866: a wall built across a walking NPC's route
        resident.BlockSet += cell => OnFurnitureCellSet(world, cell); // #2655: a bed or seat went (its claim is released) or came
        resident.BlockSet += cell => MarkFarTileDirty(world, cell); // #1821: a far view sees builds change
        resident.BlockSet += cell => OnRealBlockSetOverSound(world, cell); // #3907: a real block hides the sound block in its cell, air shows it again
        resident.PlayerBlockSet += cell => OnPlayerBlockSetOverSound(world, cell); // #3907: the real side wins — a block a player built dissolves it
        resident.ShapedBlockReplaced += (cell, was, wasShape) => OnShapedBlockReplaced(resident, cell, was, wasShape); // #1961: a form over several blocks falls as one piece
        resident.BlockSet += cell => OnPosterCellSet(world, cell, byPlayer: false); // #4141: a poster whose wall went comes off
        resident.PlayerBlockSet += cell => OnPosterCellSet(world, cell, byPlayer: true); // … and one a player built in front of
        resident.BlockSet += cell => OnHiveCellSet(resident, cell); // #4270: an empty hive (placed or just harvested) starts gathering
        resident.BlockSet += cell => OnWeatherSnowCellSet(world, cell); // #4351: a shovelled drift leaves the thaw table
        resident.BlockSet += cell => OnSandDriftCellSet(world, cell, byPlayer: false); // #4677: … and so does a sand drift
        resident.PlayerBlockSet += cell => OnSandDriftCellSet(world, cell, byPlayer: true); // … or one a player dyed or painted: it is theirs now
    }

    private void AddSurfaceSteps(List<WorldLoadStep> steps)
    {
        steps.Add(new("landing pads", false, () => BootStage("landing pads", BuildLandingPads))); // FIRST: the pads must reach worldgen before any pad-area chunk generates
        steps.Add(new("fluids", false, () => BootStage("fluids", () =>
        {
            InitFluids();
            LoadFluidState(); // #657: restore flowing cells so a restart doesn't promote them to sources
        })));
        steps.Add(new("fire", false, () => BootStage("fire", () =>
        {
            InitFire();
            LoadFireState(); // #784: restore burn timers so a restart doesn't strand permanent, inert flames
        })));
        steps.Add(new("depth of the sea", false, SurveyDeepSea)); // the creatures ask for it
        steps.Add(new("creatures", false, () => BootStage("creatures", InitCreatures)));
    }

    private void AddStructureSteps(List<WorldLoadStep> steps, LoadedWorld world, PlanetType planet)
    {
        steps.Add(new("ground open", true, () => world.SiteGroundOpen = true)); // #3569: fresh stamps reserve their ground

        if (world.LocationId == GuardianCoreBodyId)
        {
            // The finale body is special: ONLY the Guardian-core chamber + its aperture are placed here.
            // No random settlements / wrecks / vaults / data cubes / net fragments — the procedural
            // structure generator never touches the finale area (by design), so nothing collides with it.
            steps.Add(new("core chamber", true, StampGuardianCoreChamber));
        }
        else
        {
            // 2026-09 (generation 8): a type with a structure whitelist (Titas, Valuma) stamps only what it names.
            // #3358: Soaniri on any save — the pack appends it to old galaxies too, and no town may stamp over Mirun.
            var permits = new StampPermits(this, planet, StructuresRestricted(planet)); // #3421: shared with the /ressaw prediction
            AddSettledSteps(steps, permits);
            AddLoneStructureSteps(steps, permits);
            AddRareStructureSteps(steps, permits);
            AddBuriedSteps(steps, permits, planet);
        }

        steps.Add(new("ground closed", true, () => world.SiteGroundOpen = false));
    }

    /// <summary>Which structure kinds may stand on a type. #3517: a kind's whitelist key and its data switch come from
    /// data/structure_types.json (the switch is read here for the kinds whose server switch is read here; the others read it
    /// beside theirs). Data and settings only, so it answers the same in every step.</summary>
    private readonly struct StampPermits
    {
        private readonly GameServer _server;
        private readonly PlanetType _planet;

        public StampPermits(GameServer server, PlanetType planet, bool restricted)
        {
            _server = server;
            _planet = planet;
            Restricted = restricted;
        }

        public bool Restricted { get; }

        public bool Settles => _server._config.PlaceSettlements && Stamps(StructureTypeRules.Settlement);

        public bool Allows(string kind) => _server.StructureKindAllowed(kind, _planet, Restricted);

        public bool Stamps(string kind) => _server.StructureType(kind).Enabled && Allows(kind);
    }

    /// <summary>One stamper with its condition, which is asked when its turn comes.</summary>
    private static WorldLoadStep Stamp(string name, Func<bool> when, Action run) => new(name, true, () =>
    {
        if (when())
        {
            run();
        }
    });

    private static WorldLoadStep Stamp(string name, Action run) => new(name, true, run);

    /// <summary>A stamper that can stop on its way, with its condition.</summary>
    private static WorldLoadStep Stamp(string name, Func<bool> when, Func<WorldLoadPace, IEnumerable<string>> run)
        => new(name, true, pace => when() ? run(pace) : null);

    private static WorldLoadStep Stamp(string name, Func<WorldLoadPace, IEnumerable<string>> run) => new(name, true, run);

    /// <summary>The ground that is spoken for, the places at given seats, and where people live.</summary>
    private void AddSettledSteps(List<WorldLoadStep> steps, StampPermits permits)
    {
        steps.Add(Stamp("footprints", RegisterBootFootprints)); // #3514: the pads and the planned crash site, before any stamper
        steps.Add(Stamp("given places", pace => BootDetail("given places", StampGivenPlaces(pace)))); // #3980: structures at given seats — before every rolled kind, which keeps clear of them

        // #3310 (generation 33): a type's stone text tablets (KuBa-W) — first, in front of their pads, on every
        // world of the type whatever the structure options say (self-skips on every other type).
        steps.Add(Stamp("text monuments", () => BootDetail("text monuments", StampTextMonuments)));

        // #3358 (the Sounders pack): Soaniri's village Mirun, the ruin city Ornasa and the Choir Tower — on the
        // sounder_world type only, right after the tablets and before the monuments (they reserve around them).
        steps.Add(Stamp("sounder world", pace => BootDetail("sounder world", StampSounderWorld(pace))));
        steps.Add(Stamp("civilizations", pace => BootDetail("civilizations", StampCivilizations(pace)))); // #3639 (generation 43): a lost civilization on its home body — before the settlements, which keep clear of it
        steps.Add(Stamp("settlements", () => permits.Settles, pace => BootDetail("settlements", StampSettlement(pace))));

        // #2125 (generation 19): right after the towns, before anything else reserves ground — the rolled line only
        // where the towns were stamped; #3985: a place list's lines on its cities' records whatever the options say.
        steps.Add(Stamp("intercity rail", pace => BootDetail("intercity rail", StampIntercityRail(rolled: permits.Settles, pace))));
    }

    /// <summary>The structures that stand alone in the land, in the order in which they keep clear of each other.</summary>
    private void AddLoneStructureSteps(List<WorldLoadStep> steps, StampPermits permits)
    {
        steps.Add(Stamp("ruins", () => _config.PlaceRuins && permits.Stamps(StructureTypeRules.Ruin),
            pace => BootDetail("ruins", StampRuins(pace)))); // standalone fallen-city ruins (unprotected) — after settlements so they avoid them
        steps.Add(Stamp("rail ruins", () => permits.Allows(StructureTypeRules.RailRuin),
            pace => BootDetail("rail ruins", StampRailRuins(pace)))); // #2166 (generation 20): an abandoned monorail station on some worlds — after the ruins, before every later structure
        steps.Add(Stamp("bandit camps", () => permits.Allows(StructureTypeRules.BanditCamp),
            pace => BootDetail("bandit camps", StampBanditCamps(pace)))); // small hostile outposts (unprotected; self-skips per config + Bandits rule)
        steps.Add(Stamp("lodges", () => permits.Allows(StructureTypeRules.Lodge),
            pace => BootDetail("lodges", StampLodges(pace)))); // #2640: wilderness huts and their residents (generation 25+; after the camps so it avoids them)
        steps.Add(Stamp("pioneer outposts", () => permits.Allows(StructureTypeRules.Outpost),
            pace => BootDetail("pioneer outposts", StampPioneerOutposts(pace)))); // #2681: the lodge variant a pioneer lives in (after the huts so it avoids them)
        steps.Add(Stamp("sps labs", pace => BootDetail("sps labs", StampSpsLabs(pace)))); // 2026-09: abandoned SPS research stations — only on a type that allows them (Titas)
        steps.Add(Stamp("monuments", () => _config.PlaceMonuments && permits.Stamps(StructureTypeRules.Monument), // #3358: a restricted type may keep its rune relics (Soaniri)
            pace => BootDetail("monuments", StampMonuments(pace)))); // eroded rune relics (unprotected) — the only surface feature airless bodies get
        steps.Add(Stamp("factories", () => _config.PlaceFactories && permits.Stamps(StructureTypeRules.Factory),
            pace => BootDetail("factories", StampFactories(pace)))); // rare industrial factories (protected until claimed) — avoid settlements
        steps.Add(Stamp("wreck", () => _config.PlaceWrecks && permits.Stamps(StructureTypeRules.Wreck),
            () => BootDetail("wreck", StampWreck)));
    }

    /// <summary>The giants, after everything else that stands on the ground, and the ruin under it.</summary>
    private void AddRareStructureSteps(List<WorldLoadStep> steps, StampPermits permits)
    {
        bool restricted = permits.Restricted;
        steps.Add(Stamp("landmarks", pace => BootDetail("landmarks", StampLandmarks(restricted, pace)))); // #3486 (generation 37): one giant authored building — after everything that stands on the ground, before what is buried
        steps.Add(Stamp("giant wrecks", pace => BootDetail("giant wrecks", StampGiantWrecks(restricted, pace)))); // #3610 (generation 42): a giant ship wreck — right after the landmark, which it keeps clear of
        steps.Add(Stamp("guardian giants", pace => BootDetail("guardian giants", StampGuardianGiants(restricted, pace)))); // #3680 (generation 44): fallen guardian giants — after every surface structure, which they keep clear of
        steps.Add(Stamp("sps towers", pace => BootDetail("sps towers", StampSpsTowers(restricted, pace)))); // #3893 (generation 47): the ruin of a guide tower where people live — after every surface structure, which it keeps clear of
        steps.Add(Stamp("ancient ruins", pace => BootDetail("ancient ruins", StampAncientRuins(restricted, pace)))); // #3334 (generation 35): the buried G.D.S. ruin — before the vaults, which keep clear of it
    }

    /// <summary>What is hidden or lies about.</summary>
    private void AddBuriedSteps(List<WorldLoadStep> steps, StampPermits permits, PlanetType planet)
    {
        steps.Add(Stamp("vaults", () => _config.PlaceVaults && permits.Stamps(StructureTypeRules.Vault),
            () => BootDetail("vaults", StampVaults))); // buried vault ruins ("Welten reicher" W-R3) — 0-2 per world, loot via containers
        steps.Add(Stamp("data cubes", () => _config.PlaceDataCubes && permits.Stamps(StructureTypeRules.DataCube),
            () => BootDetail("data cubes", StampDataCubes))); // minigame download cubes — 0-N per world (many bodies get none)
        steps.Add(Stamp("net fragments", () => NetFragmentsLieOn(planet, _world.LocationId), // #4727: shared with the landing map
            () => BootDetail("net fragments", StampNetFragments))); // story net fragments scattered on the surface (P2; self-skips when story off / Void)
        steps.Add(Stamp("chests", () => _config.PlaceChests && permits.Stamps(StructureTypeRules.Chest),
            () => BootDetail("chests", StampChests))); // rare standalone treasure caches (0-N per body)
        steps.Add(Stamp("unique sites", () => permits.Stamps(StructureTypeRules.UniqueSite),
            () => BootDetail("unique sites", StampUniqueSites))); // #1129: this body may carry one of the galaxy's one-of-a-kind places
    }

    /// <summary>What players and the settlements have put into the world, on every world (void or not, settlement or not).</summary>
    private void AddEntitySteps(List<WorldLoadStep> steps)
    {
        steps.Add(new("places", false, () =>
        {
            LoadPlayerDoors(); // persisted player-built doors load on every world
            LoadBeacons();     // placed radio beacons restore their label/owner entities (the blocks come back via edits)
            LoadPosters();     // #4141: the photos hung on this world's walls
            LoadBeams();       // placed beam blocks restore their name/owner entities (the blocks come back via edits)
        }));
        steps.Add(new("crystal net", false, () =>
        {
            LoadCrystalNet();                // #2046: conduits + devices rebuild their networks from their rows
            RegisterPendingWorldCircuits(); // #2260: the settlements' pre-built circuits (a reload finds their rows already)
        }));
        steps.Add(new("plants and rails", false, () =>
        {
            LoadBredPlants();  // #2209: which species stands in which cell of this world
            LoadRails();       // #2113: the monorail's pylons, links and trains from the metadata
        }));

        // P3: if a peaceful trader landed on this body while its world was unloaded, re-create its parked ship
        // + pilot now that the world is resident again (the registry is the source of truth, not world state).
        steps.Add(new("landed trader", false, () => MaterializeLandedTraderHere()));
    }
}
