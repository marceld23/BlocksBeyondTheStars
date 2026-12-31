// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Resolves bundled StreamingAssets content for native and WebGL builds.
    /// WebGL exposes StreamingAssets through HTTP, while the shared content loader expects a filesystem tree.
    /// </summary>
    public static class StreamingAssetsCache
    {
        private const string DataFolder = "data";
        private const string CacheFolder = "streaming-assets-cache";
        private const string StampFile = "cache.stamp";

        /// <summary>How many data files are fetched at once. The browser caps concurrent requests per host
        /// at ~6 anyway, and the old one-at-a-time loop paid a full round-trip per file — with 30+ files
        /// that pushed the localizer past the splash/intro screens, which then showed raw keys (#831).</summary>
        private const int MaxConcurrentDownloads = 6;

        /// <summary>The build-time copy of the data file list (#2462, B71): <c>BuildScript.EnsureStreamingAssetsManifest</c>
        /// writes it next to <c>manifest.json</c> as a Resources text asset (one path per line), so a deployment that lost
        /// <c>manifest.json</c> still knows every file of THIS build — story packs and their files included — without a
        /// hand-kept list. Git-ignored; absent in a build made without the BuildScript.</summary>
        public const string GeneratedFallbackResource = "streaming_data_files";

        /// <summary>The last resort when neither <c>data/manifest.json</c> nor the generated
        /// <see cref="GeneratedFallbackResource"/> is there. The real list is generated at build time by
        /// <c>BuildScript.EnsureStreamingAssetsManifest</c>, which enumerates the folder and therefore picks up new
        /// files on its own. This copy drifted once (#2462, B71: <c>lore_sites.json</c> and six more were missing), so a
        /// Client.Tests check now compares it with <c>data/</c>, and the build still warns when the two differ.</summary>
        private static readonly string[] FallbackManifest =
        {
            "achievements.json",
            "blocks.json",
            "blueprints.json",
            "board_stories.json", // #3180
            "categories.json", // #3102
            "civilizations/gds.json", // #3639: the civilizations (each file and its folder of templates)
            "civilizations/grosstechniker.json",
            "civilizations/grosstechniker/gt_fallen_technician.json",
            "civilizations/grosstechniker/gt_giant_dwelling.json",
            "civilizations/grosstechniker/gt_glyph_pillar.json",
            "civilizations/grosstechniker/gt_red_basin.json",
            "civilizations/grosstechniker/gt_remains_resting.json",
            "civilizations/grosstechniker/gt_remains_scattered.json",
            "civilizations/grosstechniker/gt_remains_stacked.json",
            "civilizations/grosstechniker/gt_remains_upturned.json",
            "civilizations/grosstechniker/gt_sunken_city_grid.json",
            "civilizations/grosstechniker/gt_sunken_city_ring.json",
            "civilizations/labyrinth_builders.json",
            "civilizations/labyrinth_builders/lb_maze_l.json",
            "civilizations/labyrinth_builders/lb_maze_m.json",
            "civilizations/labyrinth_builders/lb_maze_s.json",
            "civilizations/labyrinth_builders/lb_statue_arms_raised.json",
            "civilizations/labyrinth_builders/lb_statue_kneeling.json",
            "civilizations/labyrinth_builders/lb_statue_large.json",
            "civilizations/labyrinth_builders/lb_statue_large_raised.json",
            "civilizations/labyrinth_builders/lb_statue_pointing.json",
            "civilizations/labyrinth_builders/lb_statue_sitting.json",
            "civilizations/labyrinth_builders/lb_statue_standing.json",
            "civilizations/sounders.json",
            "civilizations/sps.json",            "creatures.json",
            "derelict_logs.json",
            "dialogs.json",
            "enemies.json", // #2971
            "festival_calendars.json", // #3315
            "festivals.json", // #3001
            "gds_logs.json", // #3341
            "giant_ships/ark.json", // #3607: the giant ships (one file per ship, the folder read whole)
            "giant_ships/battleship.json",
            "giant_ships/carrier.json",
            "giant_ships/escort_cruiser.json", // #3902: the escort cruiser's wreck (pin-only)
            "giant_ships/liner.json",
            "giant_ships/sample_hulk.json",
            "giant_ships/squid.json",
            "growth.json", // the growth forms (terrain generation 62)
            "guided_path.json", // #4867
            "hud_frames.json", // #3317
            "incidents.json", // #4152: the random mini events
            "items.json",
            "landmarks/blocks_king.json", // the school club's landmarks (terrain generation 39)
            "landmarks/blocks_restaurant.json", // #4216: the bag of fries (terrain generation 52)
            "landmarks/distru_filter_plant.json", // #4446: the DISTRU plants on Toxica-Maxima (terrain generation 56)
            "landmarks/distru_reactor_plant.json",
            "landmarks/earth_berlin_tv_tower.json", // #3982: Earth's place-only landmarks
            "landmarks/earth_brandenburg_gate.json",
            "landmarks/earth_eiffel_tower.json",
            "landmarks/earth_gds_tower.json",
            "landmarks/earth_london_clock_tower.json",
            "landmarks/earth_new_york_statue.json",
            "landmarks/earth_pyramid_great.json",
            "landmarks/earth_pyramid_second.json",
            "landmarks/earth_pyramid_third.json",
            "landmarks/earth_rio_statue.json",
            "landmarks/earth_sps_hq_core.json", // #3986: the SPS headquarters
            "landmarks/earth_sps_hq_hall.json",
            "landmarks/earth_sps_hq_hangar.json",
            "landmarks/earth_sps_hq_main.json",
            "landmarks/earth_sps_hq_servers.json",
            "landmarks/earth_sydney_opera.json",
            "landmarks/earth_tokyo_tower.json",
            "landmarks/earth_toronto_tower.json",
            "landmarks/eifelnyde.json",
            "landmarks/golden_bird_gate.json",
            "landmarks/leaning_tower.json",
            "landmarks/old_mine.json",
            "landmarks/porta_nigra.json",
            "landmarks/portasseum.json",
            "landmarks/sample_mine.json", // #3483
            "landmarks/sample_store.json", // #3483
            "landmarks/sample_tower.json", // #3483
            "landmarks/singer_statue.json",
            "landmarks/soaniri_castle.json",
            "landmarks/soundi_statue.json",
            "landmarks/sps_garage.json", // #4504: the old SPS garage with the Guardian speeder plan (terrain generation 58)
            "landmarks/suspension_bridge.json",
            "locale_coverage.json",
            "locales/de.json",
            "locales/en.json",
            "locales/es.json",
            "locales/fr.json",
            "locales/it.json",
            "locales/ja.json",
            "locales/ko.json",
            "locales/nl.json",
            "locales/pl.json",
            "locales/pt.json",
            "locales/ru.json",
            "locales/tr.json",
            "locales/uk.json",
            "locales/zh.json",
            "lodges.json",
            "loot_tables.json", // #3488
            "market.json", // #4228: the credit market
            "minigames/catalog.json",
            "missions.json",
            "people_tools.json", // #4759: the tools only people carry
            "pioneer_skins.json",
            "places/sol_earth.json", // #3981: the fixed places of a map planet type
            "planets.json",
            "recipes.json",
            "relay.json",
            "scan_structures.json", // #4437: what the Guardian scanner counts
            "settlement_templates.json",
            "ship_layouts/ship_corvette.json",
            "ship_layouts/ship_courier.json",
            "ship_layouts/ship_deathblock.json",
            "ship_layouts/ship_guardian_drone.json",
            "ship_layouts/ship_guardian_drone_commander.json", // #4449: an enemy's hull, no ship
            "ship_layouts/ship_guardian_ufo.json",
            "ship_layouts/ship_hammerhead.json",
            "ship_layouts/ship_hauler.json",
            "ship_layouts/ship_scout.json",
            "ship_layouts/ship_star_dart.json", // #4783: the open jet; its forms stand in the layout, it has no trim
            "ship_layouts/ship_thunderbolt.json",
            "ship_modules.json",
            "ship_trims/corvette.json", // #4762: the forms, dye and small parts laid over a hull
            "ship_trims/courier.json",
            "ship_trims/deathblock.json",
            "ship_trims/guardian_drone.json",
            "ship_trims/guardian_ufo.json",
            "ship_trims/hammerhead.json",
            "ship_trims/hauler.json",
            "ship_trims/scout.json",
            "ship_trims/ship_guardian_drone_commander.json",
            "ship_trims/starter.json",
            "ship_trims/thunderbolt.json",
            "ships.json",
            "skins.json", // #3321
            "space_salvage.json",
            "sps_towers/sps_tower_broken.json", // #3893: the guide tower ruins (one file per ruin, the folder read whole)
            "sps_towers/sps_tower_leaning.json",
            "sps_towers/sps_tower_stump.json",
            "station_templates.json",
            "stories/festival_blossoms/locales/de.json",
            "stories/festival_blossoms/locales/en.json",
            "stories/festival_blossoms/locales/es.json",
            "stories/festival_blossoms/locales/fr.json",
            "stories/festival_blossoms/locales/it.json",
            "stories/festival_blossoms/locales/ja.json",
            "stories/festival_blossoms/locales/ko.json",
            "stories/festival_blossoms/locales/nl.json",
            "stories/festival_blossoms/locales/pl.json",
            "stories/festival_blossoms/locales/pt.json",
            "stories/festival_blossoms/locales/ru.json",
            "stories/festival_blossoms/locales/tr.json",
            "stories/festival_blossoms/locales/uk.json",
            "stories/festival_blossoms/locales/zh.json",
            "stories/festival_blossoms/story.json",
            "stories/festival_children/locales/de.json",
            "stories/festival_children/locales/en.json",
            "stories/festival_children/locales/es.json",
            "stories/festival_children/locales/fr.json",
            "stories/festival_children/locales/it.json",
            "stories/festival_children/locales/ja.json",
            "stories/festival_children/locales/ko.json",
            "stories/festival_children/locales/nl.json",
            "stories/festival_children/locales/pl.json",
            "stories/festival_children/locales/pt.json",
            "stories/festival_children/locales/ru.json",
            "stories/festival_children/locales/tr.json",
            "stories/festival_children/locales/uk.json",
            "stories/festival_children/locales/zh.json",
            "stories/festival_children/story.json",
            "stories/festival_christmas/locales/de.json",
            "stories/festival_christmas/locales/en.json",
            "stories/festival_christmas/locales/es.json",
            "stories/festival_christmas/locales/fr.json",
            "stories/festival_christmas/locales/it.json",
            "stories/festival_christmas/locales/ja.json",
            "stories/festival_christmas/locales/ko.json",
            "stories/festival_christmas/locales/nl.json",
            "stories/festival_christmas/locales/pl.json",
            "stories/festival_christmas/locales/pt.json",
            "stories/festival_christmas/locales/ru.json",
            "stories/festival_christmas/locales/tr.json",
            "stories/festival_christmas/locales/uk.json",
            "stories/festival_christmas/locales/zh.json",
            "stories/festival_christmas/story.json",
            "stories/festival_colours/locales/de.json",
            "stories/festival_colours/locales/en.json",
            "stories/festival_colours/locales/es.json",
            "stories/festival_colours/locales/fr.json",
            "stories/festival_colours/locales/it.json",
            "stories/festival_colours/locales/ja.json",
            "stories/festival_colours/locales/ko.json",
            "stories/festival_colours/locales/nl.json",
            "stories/festival_colours/locales/pl.json",
            "stories/festival_colours/locales/pt.json",
            "stories/festival_colours/locales/ru.json",
            "stories/festival_colours/locales/tr.json",
            "stories/festival_colours/locales/uk.json",
            "stories/festival_colours/locales/zh.json",
            "stories/festival_colours/story.json",
            "stories/festival_halloween/locales/de.json",
            "stories/festival_halloween/locales/en.json",
            "stories/festival_halloween/locales/es.json",
            "stories/festival_halloween/locales/fr.json",
            "stories/festival_halloween/locales/it.json",
            "stories/festival_halloween/locales/ja.json",
            "stories/festival_halloween/locales/ko.json",
            "stories/festival_halloween/locales/nl.json",
            "stories/festival_halloween/locales/pl.json",
            "stories/festival_halloween/locales/pt.json",
            "stories/festival_halloween/locales/ru.json",
            "stories/festival_halloween/locales/tr.json",
            "stories/festival_halloween/locales/uk.json",
            "stories/festival_halloween/locales/zh.json",
            "stories/festival_halloween/story.json",
            "stories/festival_harvest/locales/de.json",
            "stories/festival_harvest/locales/en.json",
            "stories/festival_harvest/locales/es.json",
            "stories/festival_harvest/locales/fr.json",
            "stories/festival_harvest/locales/it.json",
            "stories/festival_harvest/locales/ja.json",
            "stories/festival_harvest/locales/ko.json",
            "stories/festival_harvest/locales/nl.json",
            "stories/festival_harvest/locales/pl.json",
            "stories/festival_harvest/locales/pt.json",
            "stories/festival_harvest/locales/ru.json",
            "stories/festival_harvest/locales/tr.json",
            "stories/festival_harvest/locales/uk.json",
            "stories/festival_harvest/locales/zh.json",
            "stories/festival_harvest/story.json",
            "stories/festival_lights/locales/de.json",
            "stories/festival_lights/locales/en.json",
            "stories/festival_lights/locales/es.json",
            "stories/festival_lights/locales/fr.json",
            "stories/festival_lights/locales/it.json",
            "stories/festival_lights/locales/ja.json",
            "stories/festival_lights/locales/ko.json",
            "stories/festival_lights/locales/nl.json",
            "stories/festival_lights/locales/pl.json",
            "stories/festival_lights/locales/pt.json",
            "stories/festival_lights/locales/ru.json",
            "stories/festival_lights/locales/tr.json",
            "stories/festival_lights/locales/uk.json",
            "stories/festival_lights/locales/zh.json",
            "stories/festival_lights/story.json",
            "stories/festival_midsummer/locales/de.json",
            "stories/festival_midsummer/locales/en.json",
            "stories/festival_midsummer/locales/es.json",
            "stories/festival_midsummer/locales/fr.json",
            "stories/festival_midsummer/locales/it.json",
            "stories/festival_midsummer/locales/ja.json",
            "stories/festival_midsummer/locales/ko.json",
            "stories/festival_midsummer/locales/nl.json",
            "stories/festival_midsummer/locales/pl.json",
            "stories/festival_midsummer/locales/pt.json",
            "stories/festival_midsummer/locales/ru.json",
            "stories/festival_midsummer/locales/tr.json",
            "stories/festival_midsummer/locales/uk.json",
            "stories/festival_midsummer/locales/zh.json",
            "stories/festival_midsummer/story.json",
            "stories/festival_newyear/locales/de.json",
            "stories/festival_newyear/locales/en.json",
            "stories/festival_newyear/locales/es.json",
            "stories/festival_newyear/locales/fr.json",
            "stories/festival_newyear/locales/it.json",
            "stories/festival_newyear/locales/ja.json",
            "stories/festival_newyear/locales/ko.json",
            "stories/festival_newyear/locales/nl.json",
            "stories/festival_newyear/locales/pl.json",
            "stories/festival_newyear/locales/pt.json",
            "stories/festival_newyear/locales/ru.json",
            "stories/festival_newyear/locales/tr.json",
            "stories/festival_newyear/locales/uk.json",
            "stories/festival_newyear/locales/zh.json",
            "stories/festival_newyear/story.json",
            "stories/festival_stars/locales/de.json",
            "stories/festival_stars/locales/en.json",
            "stories/festival_stars/locales/es.json",
            "stories/festival_stars/locales/fr.json",
            "stories/festival_stars/locales/it.json",
            "stories/festival_stars/locales/ja.json",
            "stories/festival_stars/locales/ko.json",
            "stories/festival_stars/locales/nl.json",
            "stories/festival_stars/locales/pl.json",
            "stories/festival_stars/locales/pt.json",
            "stories/festival_stars/locales/ru.json",
            "stories/festival_stars/locales/tr.json",
            "stories/festival_stars/locales/uk.json",
            "stories/festival_stars/locales/zh.json",
            "stories/festival_stars/story.json", // #3007: the festival challenge packs
            "stories/quests/locales/de.json", "stories/quests/locales/en.json", "stories/quests/locales/es.json", "stories/quests/locales/fr.json", "stories/quests/locales/it.json",
            "stories/quests/locales/ja.json", "stories/quests/locales/ko.json", "stories/quests/locales/nl.json", "stories/quests/locales/pl.json", "stories/quests/locales/pt.json",
            "stories/quests/locales/ru.json", "stories/quests/locales/tr.json", "stories/quests/locales/uk.json", "stories/quests/locales/zh.json",
            "stories/quests/story.json", // #4876: VEGA's projects
            "stories/sounders/cutscenes.json",
            "stories/sounders/locales/de.json",
            "stories/sounders/locales/en.json",
            "stories/sounders/locales/es.json",
            "stories/sounders/locales/fr.json",
            "stories/sounders/locales/it.json",
            "stories/sounders/locales/ja.json",
            "stories/sounders/locales/ko.json",
            "stories/sounders/locales/nl.json",
            "stories/sounders/locales/pl.json",
            "stories/sounders/locales/pt.json",
            "stories/sounders/locales/ru.json",
            "stories/sounders/locales/tr.json",
            "stories/sounders/locales/uk.json",
            "stories/sounders/locales/zh.json",
            "stories/sounders/lore_sites.json",
            "stories/sounders/story.json", // #3368: the Sounders' Song
            "stories/tutorial/cutscenes.json",
            "stories/tutorial/locales/de.json",
            "stories/tutorial/locales/en.json",
            "stories/tutorial/locales/es.json",
            "stories/tutorial/locales/fr.json",
            "stories/tutorial/locales/it.json",
            "stories/tutorial/locales/ja.json",
            "stories/tutorial/locales/ko.json",
            "stories/tutorial/locales/nl.json",
            "stories/tutorial/locales/pl.json",
            "stories/tutorial/locales/pt.json",
            "stories/tutorial/locales/ru.json",
            "stories/tutorial/locales/tr.json",
            "stories/tutorial/locales/uk.json",
            "stories/tutorial/locales/zh.json",
            "stories/tutorial/story.json",
            "stories/vega_protocol/cutscenes.json",
            "stories/vega_protocol/locales/de.json",
            "stories/vega_protocol/locales/en.json",
            "stories/vega_protocol/locales/es.json",
            "stories/vega_protocol/locales/fr.json",
            "stories/vega_protocol/locales/it.json",
            "stories/vega_protocol/locales/ja.json",
            "stories/vega_protocol/locales/ko.json",
            "stories/vega_protocol/locales/nl.json",
            "stories/vega_protocol/locales/pl.json",
            "stories/vega_protocol/locales/pt.json",
            "stories/vega_protocol/locales/ru.json",
            "stories/vega_protocol/locales/tr.json",
            "stories/vega_protocol/locales/uk.json",
            "stories/vega_protocol/locales/zh.json",
            "stories/vega_protocol/lore_sites.json",
            "stories/vega_protocol/story.json",
            "structure_kits.json",
            "structure_trims/blocks_king.json", // #4806: what the look of refined structures leaves alone or sets by hand
            "structure_trims/blocks_restaurant.json",
            "structure_trims/city_clock_tower_1.json",
            "structure_trims/city_clock_tower_1_alien.json",
            "structure_trims/city_town_hall_1.json",
            "structure_trims/city_town_hall_1_alien.json",
            "structure_trims/distru_filter_plant.json",
            "structure_trims/distru_reactor_plant.json",
            "structure_trims/earth_berlin_tv_tower.json",
            "structure_trims/earth_brandenburg_gate.json",
            "structure_trims/earth_civic_square_1.json",
            "structure_trims/earth_gds_tower.json",
            "structure_trims/earth_new_york_statue.json",
            "structure_trims/earth_pyramid_great.json",
            "structure_trims/earth_pyramid_second.json",
            "structure_trims/earth_pyramid_third.json",
            "structure_trims/earth_rio_statue.json",
            "structure_trims/earth_sps_hq_core.json",
            "structure_trims/earth_sps_hq_hall.json",
            "structure_trims/earth_sps_hq_hangar.json",
            "structure_trims/earth_sps_hq_main.json",
            "structure_trims/earth_sps_hq_servers.json",
            "structure_trims/earth_sydney_opera.json",
            "structure_trims/earth_toronto_tower.json",
            "structure_trims/eifelnyde.json",
            "structure_trims/golden_bird_gate.json",
            "structure_trims/leaning_tower.json",
            "structure_trims/lively_village_depot_1.json",
            "structure_trims/lively_village_market_1.json",
            "structure_trims/lively_village_quarry_2.json",
            "structure_trims/lively_village_stable_2.json",
            "structure_trims/lively_village_workshop_2.json",
            "structure_trims/old_mine.json",
            "structure_trims/porta_nigra.json",
            "structure_trims/portasseum.json",
            "structure_trims/sample_mine.json",
            "structure_trims/sample_store.json",
            "structure_trims/sample_tower.json",
            "structure_trims/singer_statue.json",
            "structure_trims/soaniri_castle.json",
            "structure_trims/soundi_statue.json",
            "structure_trims/sps_garage.json",
            "structure_trims/suspension_bridge.json",
            "structure_types.json", // #3517
            "systems/sol.json", // #3970: the hand-made star systems
            "village_life.json",
            "whatsnew.json",
            "wiki/articles.json",
            "wiki/img/circuit_airlock.png",
            "wiki/img/circuit_doorbell.png",
            "wiki/img/circuit_lift.png",
            "wiki/img/circuit_lucky_dice.png",
            "wiki/img/circuit_night_light.png",
            "wiki/img/circuit_secret_door.png",
            "wiki/locales/de.json",
            "wiki/locales/en.json",
            "wiki/locales/es.json",
            "wiki/locales/fr.json",
            "wiki/locales/it.json",
            "wiki/locales/ja.json",
            "wiki/locales/ko.json",
            "wiki/locales/nl.json",
            "wiki/locales/pl.json",
            "wiki/locales/pt.json",
            "wiki/locales/ru.json",
            "wiki/locales/tr.json",
            "wiki/locales/uk.json",
            "wiki/locales/zh.json",
            "wishes.json",
            "wormholes.json",
        };

        private static bool _ready;
        private static bool _loading;
        private static string _dataDir;
        private static int _remoteFileCount;
        private static int _remoteFileTotal;

        [Serializable]
        private sealed class Manifest
        {
            public string[] files;
        }

        public static bool UsesRemoteStreamingAssets => IsHttpUrl(Application.streamingAssetsPath);
        public static bool IsReady => _ready;
        public static int RemoteFileCount => _remoteFileCount;

        /// <summary>How many files the remote download fetches in total (0 until the manifest is read) — with
        /// <see cref="RemoteFileCount"/> the progress the browser loading screen shows while it waits (#2186).</summary>
        public static int RemoteFileTotal => _remoteFileTotal;

        /// <summary>The built-in file list, for the build-time staleness check in <c>BuildScript</c>.</summary>
        public static IReadOnlyList<string> FallbackManifestFiles => FallbackManifest;

        public static string DataDir
        {
            get
            {
                if (!string.IsNullOrEmpty(_dataDir))
                {
                    return _dataDir;
                }

                return Path.Combine(Application.streamingAssetsPath, DataFolder);
            }
        }

        public static void EnsureLocalReady()
        {
            if (_ready)
            {
                return;
            }

            if (UsesRemoteStreamingAssets)
            {
                throw new InvalidOperationException("Remote StreamingAssets must be prepared with EnsureReady().");
            }

            _dataDir = Path.Combine(Application.streamingAssetsPath, DataFolder);
            _ready = true;
        }

        public static IEnumerator EnsureReady(Action<Exception> onError = null)
        {
            if (_ready)
            {
                yield break;
            }

            if (!UsesRemoteStreamingAssets)
            {
                EnsureLocalReady();
                yield break;
            }

            if (_loading)
            {
                while (_loading)
                {
                    yield return null;
                }

                if (!_ready)
                {
                    onError?.Invoke(new InvalidOperationException("Remote StreamingAssets cache did not complete."));
                }

                yield break;
            }

            _loading = true;
            Exception failure = null;
            string cacheDir = Path.Combine(AppPaths.Root, CacheFolder, DataFolder);
            yield return DownloadRemoteData(cacheDir, ex => failure = ex);

            if (failure == null)
            {
                _dataDir = cacheDir;
                _ready = true;
                Debug.Log($"StreamingAssets data cached at '{_dataDir}' ({_remoteFileCount} files).");
            }
            else
            {
                Debug.LogError($"StreamingAssets data cache failed: {failure.Message}");
                onError?.Invoke(failure);
            }

            _loading = false;
        }

        /// <summary>
        /// Fetches ONE data file as text, ahead of (or independently of) the full cache. Used by the
        /// browser startup to pull the locale tables first, so the splash/intro screens localize while the
        /// rest of the content is still streaming in (#831). Best-effort: <paramref name="onText"/> simply
        /// isn't invoked when the file is missing or the request fails — the caller keeps its fallback.
        /// </summary>
        public static IEnumerator FetchDataText(string relativePath, Action<string> onText)
        {
            string file = NormalizeRelativePath(relativePath);
            if (string.IsNullOrEmpty(file) || onText == null)
            {
                yield break;
            }

            // Cache (or a native install) already on disk: read it instead of re-fetching.
            if (_ready)
            {
                string path = Path.Combine(DataDir, file.Replace('/', Path.DirectorySeparatorChar));
                string text = null;
                try
                {
                    if (File.Exists(path))
                    {
                        text = File.ReadAllText(path);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Could not read '{path}': {ex.Message}");
                }

                if (text != null)
                {
                    onText(text);
                }

                yield break;
            }

            if (!UsesRemoteStreamingAssets)
            {
                yield break; // native, but not prepared yet — the caller's own load path handles it
            }

            string url = JoinUrl(Application.streamingAssetsPath, DataFolder + "/" + file);
            using (var request = UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();
                if (RequestSucceeded(request))
                {
                    onText(request.downloadHandler.text);
                }
                else
                {
                    Debug.LogWarning($"Could not fetch '{url}': {RequestError(request)}");
                }
            }
        }

        /// <summary>#3979: whether a data file stays out of the eager download (the manifest, both fallback lists) and is
        /// fetched by <see cref="FetchOnDemand"/> when needed — the planet maps under <c>maps/</c>. The rule itself is
        /// <see cref="PlanetMapDemand.IsOnDemandDataFile"/>; this forwards it for the editor's build script.</summary>
        public static bool IsOnDemandDataFile(string relativePath) => PlanetMapDemand.IsOnDemandDataFile(relativePath);

        /// <summary>#3979: fetches one on-demand data file (a planet map) over HTTP from the remote StreamingAssets, keeps
        /// a copy in the data cache (so this build fetches it once per browser — a new build clears the cache) and hands
        /// the bytes on. Remote StreamingAssets only: a native install reads the file from disk. Exactly one of the two
        /// callbacks runs, on the main thread.</summary>
        public static void FetchOnDemand(string relativePath, Action<byte[]> onBytes, Action<string> onFailure)
        {
            string file = NormalizeRelativePath(relativePath);
            if (string.IsNullOrEmpty(file) || !UsesRemoteStreamingAssets)
            {
                onFailure?.Invoke($"'{relativePath}' is no remote data file.");
                return;
            }

            string url = JoinUrl(Application.streamingAssetsPath, DataFolder + "/" + file);
            var request = UnityWebRequest.Get(url);
            request.SendWebRequest().completed += _ =>
            {
                try
                {
                    if (!RequestSucceeded(request))
                    {
                        onFailure?.Invoke($"Could not fetch '{url}': {RequestError(request)}");
                        return;
                    }

                    byte[] bytes = request.downloadHandler.data;
                    KeepOnDemandCopy(file, bytes);
                    onBytes?.Invoke(bytes);
                }
                finally
                {
                    request.Dispose();
                }
            };
        }

        /// <summary>Writes a fetched on-demand file into the data cache (best effort: a failed write only costs a fetch
        /// next session).</summary>
        private static void KeepOnDemandCopy(string file, byte[] bytes)
        {
            if (!_ready || string.IsNullOrEmpty(_dataDir))
            {
                return;
            }

            try
            {
                string path = Path.Combine(_dataDir, file.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? _dataDir);
                File.WriteAllBytes(path, bytes);
                WebGlStorage.Sync();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Could not keep '{file}' in the data cache: {ex.Message}");
            }
        }

        private static IEnumerator DownloadRemoteData(string cacheDir, Action<Exception> onFailure)
        {
            string[] files = null;
            string manifestText = null;
            string manifestUrl = JoinUrl(Application.streamingAssetsPath, DataFolder + "/manifest.json");
            using (var request = UnityWebRequest.Get(manifestUrl))
            {
                yield return request.SendWebRequest();
                if (RequestSucceeded(request))
                {
                    manifestText = request.downloadHandler.text;
                    files = ParseManifest(manifestText);
                }
                else
                {
                    Debug.LogWarning($"StreamingAssets manifest not found at '{manifestUrl}'; using built-in fallback list.");
                }
            }

            if (files == null || files.Length == 0)
            {
                files = FallbackFiles();
                manifestText = null; // stamp the fallback list, not a half-read response
            }

            var wanted = new List<string>(files.Length);
            foreach (string rawFile in files)
            {
                string file = NormalizeRelativePath(rawFile);
                if (!string.IsNullOrEmpty(file))
                {
                    wanted.Add(file);
                }
            }

            _remoteFileTotal = wanted.Count;

            // The content only changes with a new build, so a cache that already matches this build is
            // reused as-is. Before that every startup deleted and re-downloaded the whole tree.
            string stamp = BuildStamp(manifestText, wanted);
            if (CacheMatches(cacheDir, stamp, wanted))
            {
                _remoteFileCount = wanted.Count;
                Debug.Log($"StreamingAssets cache reused ({wanted.Count} files, stamp {stamp}).");
                yield break;
            }

            try
            {
                // Drop the stamp first: a download that dies halfway must not leave a stamp claiming a
                // complete cache (the per-file existence check would catch it, but this is the honest state).
                string stampPath = StampPath(cacheDir);
                if (File.Exists(stampPath))
                {
                    File.Delete(stampPath);
                }

                if (Directory.Exists(cacheDir))
                {
                    Directory.Delete(cacheDir, true);
                }

                Directory.CreateDirectory(cacheDir);
            }
            catch (Exception ex)
            {
                onFailure(ex);
                yield break;
            }

            _remoteFileCount = 0;
            Exception failure = null;
            yield return DownloadFiles(wanted, cacheDir, ex => failure = ex);
            if (failure != null)
            {
                onFailure(failure);
                yield break;
            }

            WriteStamp(cacheDir, stamp);
        }

        /// <summary>The file list when <c>manifest.json</c> could not be read (#2462, B71): the build-time list from
        /// <see cref="GeneratedFallbackResource"/> when the build wrote one, otherwise the built-in
        /// <see cref="FallbackManifest"/>.</summary>
        private static string[] FallbackFiles()
        {
            try
            {
                var generated = Resources.Load<TextAsset>(GeneratedFallbackResource);
                if (generated != null && !string.IsNullOrEmpty(generated.text))
                {
                    var files = new List<string>();
                    foreach (string line in generated.text.Split('\n'))
                    {
                        string file = line.Trim();
                        if (file.Length > 0)
                        {
                            files.Add(file);
                        }
                    }

                    if (files.Count > 0)
                    {
                        Debug.Log($"StreamingAssets: using the build-time file list ({files.Count} files).");
                        return files.ToArray();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"StreamingAssets: the build-time file list could not be read: {ex.Message}");
            }

            return FallbackManifest;
        }

        /// <summary>Downloads the manifest's files, up to <see cref="MaxConcurrentDownloads"/> at a time.</summary>
        private static IEnumerator DownloadFiles(List<string> files, string cacheDir, Action<Exception> onFailure)
        {
            var inFlight = new List<UnityWebRequest>();
            var targets = new List<string>();
            Exception failure = null;
            int next = 0;

            try
            {
                while (failure == null && (next < files.Count || inFlight.Count > 0))
                {
                    while (failure == null && inFlight.Count < MaxConcurrentDownloads && next < files.Count)
                    {
                        string file = files[next++];
                        var request = UnityWebRequest.Get(JoinUrl(Application.streamingAssetsPath, DataFolder + "/" + file));
                        request.SendWebRequest();
                        inFlight.Add(request);
                        targets.Add(Path.Combine(cacheDir, file.Replace('/', Path.DirectorySeparatorChar)));
                    }

                    yield return null;

                    for (int i = inFlight.Count - 1; i >= 0 && failure == null; i--)
                    {
                        var request = inFlight[i];
                        if (!request.isDone)
                        {
                            continue;
                        }

                        if (!RequestSucceeded(request))
                        {
                            failure = new IOException($"Could not download '{request.url}': {RequestError(request)}");
                            break;
                        }

                        try
                        {
                            string parent = Path.GetDirectoryName(targets[i]);
                            if (!string.IsNullOrEmpty(parent))
                            {
                                Directory.CreateDirectory(parent);
                            }

                            File.WriteAllBytes(targets[i], request.downloadHandler.data);
                            _remoteFileCount++;
                        }
                        catch (Exception ex)
                        {
                            failure = ex;
                            break;
                        }

                        request.Dispose();
                        inFlight.RemoveAt(i);
                        targets.RemoveAt(i);
                    }
                }
            }
            finally
            {
                // Whatever is still open when we stop (failure, or the caller stopping the coroutine)
                // must not leak a native request handle.
                foreach (var request in inFlight)
                {
                    request.Abort();
                    request.Dispose();
                }
            }

            if (failure != null)
            {
                onFailure(failure);
            }
        }

        /// <summary>Identifies the cached content: build version plus the manifest itself, so a rebuilt
        /// player (or edited content served under the same version) invalidates the cache.</summary>
        private static string BuildStamp(string manifestText, List<string> files)
        {
            string source = manifestText ?? string.Join("\n", files.ToArray());
            return Application.version + "-" + files.Count + "-" + Fnv1a(source).ToString("x8");
        }

        /// <summary>FNV-1a over the manifest text — a content fingerprint, not a security hash;
        /// hand-rolled so it needs no crypto assembly in a stripped WebGL build.</summary>
        private static uint Fnv1a(string value)
        {
            uint hash = 2166136261;
            foreach (char c in value)
            {
                hash = (hash ^ c) * 16777619;
            }

            return hash;
        }

        private static string StampPath(string cacheDir)
            => Path.Combine(Path.GetDirectoryName(cacheDir) ?? cacheDir, StampFile);

        private static bool CacheMatches(string cacheDir, string stamp, List<string> files)
        {
            try
            {
                string stampPath = StampPath(cacheDir);
                if (!File.Exists(stampPath) || File.ReadAllText(stampPath).Trim() != stamp)
                {
                    return false;
                }

                foreach (string file in files)
                {
                    if (!File.Exists(Path.Combine(cacheDir, file.Replace('/', Path.DirectorySeparatorChar))))
                    {
                        return false; // a partial cache (interrupted download) re-downloads in full
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"StreamingAssets cache check failed: {ex.Message}");
                return false;
            }
        }

        private static void WriteStamp(string cacheDir, string stamp)
        {
            try
            {
                File.WriteAllText(StampPath(cacheDir), stamp);
            }
            catch (Exception ex)
            {
                // A missing stamp only costs one extra download next time.
                Debug.LogWarning($"Could not write the StreamingAssets cache stamp: {ex.Message}");
            }
        }

        private static string[] ParseManifest(string json)
        {
            try
            {
                var manifest = JsonUtility.FromJson<Manifest>(json);
                return manifest?.files ?? Array.Empty<string>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"StreamingAssets manifest parse failed: {ex.Message}");
                return Array.Empty<string>();
            }
        }

        private static string NormalizeRelativePath(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            string normalized = value.Replace('\\', '/').Trim().TrimStart('/');
            if (normalized.Contains(".."))
            {
                Debug.LogWarning($"Skipping unsafe StreamingAssets path '{value}'.");
                return string.Empty;
            }

            return normalized;
        }

        private static string JoinUrl(string baseUrl, string relative)
            => baseUrl.TrimEnd('/') + "/" + relative.Replace('\\', '/').TrimStart('/');

        private static bool IsHttpUrl(string value)
            => value != null
               && (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                   || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        private static bool RequestSucceeded(UnityWebRequest request)
        {
#if UNITY_2020_2_OR_NEWER
            return request.result == UnityWebRequest.Result.Success;
#else
            return !request.isNetworkError && !request.isHttpError;
#endif
        }

        private static string RequestError(UnityWebRequest request)
        {
#if UNITY_2020_2_OR_NEWER
            return string.IsNullOrEmpty(request.error) ? request.result.ToString() : request.error;
#else
            return string.IsNullOrEmpty(request.error) ? "request failed" : request.error;
#endif
        }
    }
}
