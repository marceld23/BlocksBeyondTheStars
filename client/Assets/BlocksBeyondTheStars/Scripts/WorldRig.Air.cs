// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What stands behind and in the air of a world. The landscape of the start film (<see cref="FilmLandscape"/>) builds its
    /// own from the same methods.</summary>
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
