// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using System.Threading.Tasks;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the landscape of the start film needs before its first block, on workers: the file, and the measures of the whole world
    /// the far land asks for first, and the pictures of the clouds. It starts under the studio logo, so that the film's opening does not
    /// wait for it.
    /// </summary>
    internal sealed class FilmSetReading
    {
        /// <param name="shell">Content and settings.</param>
        public FilmSetReading(AppShell shell)
        {
            Small = shell.Settings.Preset < QualityPreset.Medium;
            var content = shell.Content;
            string file = Path.Combine(Folder(), FilmSet.FileName);
            bool small = Small;
            Blocks = Task.Run(() => new FilmSetBlocks(FilmSetFile.Read(File.ReadAllBytes(file)), content, small));

            // They take a second or two and are kept for the whole run of the game.
            Measures = Blocks.ContinueWith(
                read =>
                {
                    var world = read.Result.Set.World;
                    FarTerrainSource.Create(content, world.Seed, WorldInfo(world))?.Sample((int)FilmViews.Landing.X, (int)FilmViews.Landing.Z, detail: true);
                },
                TaskScheduler.Default);
            Clouds.PaintAhead();
        }

        /// <summary>For the small set (Low) instead of the full one.</summary>
        public bool Small { get; }

        public Task<FilmSetBlocks> Blocks { get; }

        public Task Measures { get; }

        /// <summary>The set's world as the far land knows it.</summary>
        public static FarTerrainWorldInfo WorldInfo(FilmWorld world) => new FarTerrainWorldInfo
        {
            WorldId = 1,
            LocationId = world.BodyId,
            PlanetType = world.PlanetType,
            Circumference = world.Circumference,
            ContinentsEnabled = Showcase.ShowcaseMotif.Continents,
            TerrainGeneration = world.TerrainGeneration,
            StartBody = true,
        };

        private static string Folder()
        {
#if UNITY_EDITOR
            return Path.Combine(Application.dataPath, "..", FilmSet.SourceFolder); // the tracked file: a fresh checkout needs no sync
#else
            return Path.Combine(Application.streamingAssetsPath, FilmSet.StreamingFolder);
#endif
        }
    }
}
