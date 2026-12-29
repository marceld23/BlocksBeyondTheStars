// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What stands behind and in the air of a world, and the flight over a planet. The landscape of the start film
    /// (<see cref="FilmLandscape"/>) builds its own from the same methods.</summary>
    public static partial class WorldRig
    {
        /// <summary>Far terrain (#1820): the low-resolution horizon beyond the streamed chunks, and the haze that reaches it (#1822).</summary>
        internal static FarTerrainView AddFarTerrain(AppShell shell, GameObject root, GameBootstrap boot, Camera cam)
        {
            var farView = root.AddComponent<FarTerrainView>();
            farView.Game = boot;
            farView.Camera = cam;
            farView.RangeSetting = shell.Settings.FarViewBlocks;
            boot.FarView = farView;
            boot.FarViewBlocks = shell.Settings.FarViewBlocks;
            return farView;
        }

        /// <summary>Flying over a planet (#4790): the ways between space, air and ground, the land far away, the ships in the air and
        /// everything around a landing. The film landscape has none of it.</summary>
        private static void AddAirViews(AppShell shell, GameObject root, GameBootstrap boot, Camera cam, PlayerController pc)
        {
            var entry = root.AddComponent<AtmosphereEntry>();
            entry.Game = boot;
            entry.Camera = cam;
            boot.Views.Entry = entry;

            var land = root.AddComponent<FarLandApproach>();
            land.Game = boot;
            land.Camera = cam;
            boot.Views.FarLand = land;

            var sight = root.AddComponent<FarSightView>();
            sight.Game = boot;
            sight.Camera = cam;
            boot.Views.FarSight = sight;

            var flight = pc.gameObject.AddComponent<AtmosphereFlight>(); // on the body, which goes with the ship
            flight.Game = boot;
            flight.Player = pc;
            flight.Camera = cam;
            boot.Views.AirFlight = flight;

            var ships = root.AddComponent<FlyingShipView>();
            ships.Game = boot;
            boot.Views.FlyingShips = ships;

            var hud = root.AddComponent<FlightHud>();
            hud.Game = boot;
            boot.Views.FlightHud = hud;

            var dive = root.AddComponent<DiveRing>();
            dive.Game = boot;
            boot.Views.DiveRing = dive;

            var pads = root.AddComponent<LandingPadChooser>();
            pads.Game = boot;
            boot.Views.PadChooser = pads;

            var ring = root.AddComponent<LandingRingView>();
            ring.Game = boot;
            boot.Views.LandingRing = ring;

            var gear = root.AddComponent<LandingGearView>();
            gear.Game = boot;
            boot.Views.LandingGear = gear;

            var rumble = root.AddComponent<AirRumble>();
            rumble.Game = boot;
            boot.Views.AirRumble = rumble;
        }

        /// <summary>The nebula, the mountains on the horizon, the atmosphere glow, the air motes and the micro-fauna.</summary>
        internal static void AddAirFx(AppShell shell, GameObject root, GameBootstrap boot, Camera cam)
        {
            // Procedural nebula backdrop behind the stars in deep space (colour + depth instead of flat black).
            var nebula = root.AddComponent<NebulaField>();
            nebula.Game = boot;
            nebula.Camera = cam;

            var ranges = root.AddComponent<FarRanges>(); // block mountains on the horizon behind the last land
            ranges.Game = boot;
            ranges.Camera = cam;

            // Additive atmosphere glow on planets: horizon brightening + warm dawn/dusk sun scattering.
            var atmosphere = root.AddComponent<AtmosphereDome>();
            atmosphere.Game = boot;
            atmosphere.Camera = cam;

            // Slow ambient air motes (dust/pollen/embers) in the open air, warm lamplight motes at home (#2808, #2818).
            // Density and Reduced effects are read live from FxKit.
            var ambientDust = root.AddComponent<AmbientParticles>();
            ambientDust.Game = boot;
            ambientDust.Camera = cam;

            // Tiny cosmetic micro-fauna ("Kleinstlebewesen") — fluttering / crawling / swimming critters + cave
            // glow-worms that make planets feel alive. Client-only, biome + day/night gated, never attack.
            var microFauna = root.AddComponent<MicroFaunaView>();
            boot.Views.MicroFauna = microFauna; // even when the shaders are stripped: an empty view just reports no critters
            microFauna.Game = boot;
            microFauna.Camera = cam;
            microFauna.ReducedEffects = shell.Settings.ReducedEffects;
        }
    }
}
