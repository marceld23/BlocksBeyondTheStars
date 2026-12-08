// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// A timing loop for the chunk mesher (#4298): builds the scenes of the tier goldens many times on Medium and reports
    /// the median time of one round — it asserts nothing, and it runs only when asked for by name or category
    /// (<c>-testFilter ChunkMesherTimingEditModeTests</c> or <c>-testCategory MesherTiming</c>), never with the suite.
    /// <para>For a before/after comparison of a change to the build loop, put a copy of the old method into
    /// <c>ChunkMesher</c> under the name <c>BuildGeometryReference</c> (same signature, never committed): the loop then
    /// alternates the two in the same Editor session and reports the ratio, which a busy machine cannot skew the way it
    /// skews two separate runs.</para>
    /// </summary>
    public sealed class ChunkMesherTimingEditModeTests
    {
        private const int WarmupRounds = 3;
        private const int Rounds = 21;
        private const int BuildsPerSceneAndRound = 3;

        private delegate ChunkMeshData BuildFn(ChunkData chunk, GameContent content, System.Func<int, int, int, BlockId> worldBlock,
            BlockTextureAtlas atlas, System.Func<BlockId, Color> floraTint, System.Func<BlockId, Color> paintTint,
            IReadOnlyList<(Vector3i Pos, int Rgb)> lights, System.Func<int, int, int, int> worldShape, System.Func<int, Rect?> designUv,
            System.Func<int, int, int, bool> worldLoaded, System.Func<int, int, int> biomePalette, bool terrainForms,
            System.Func<int, int, int, bool> worldDug);

        private static BuildFn Bind(string name)
        {
            var method = typeof(ChunkMesher).GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return method == null ? null : (BuildFn)System.Delegate.CreateDelegate(typeof(BuildFn), method);
        }

        private static double Round(BuildFn build, List<ChunkMesherTierGoldenEditModeTests.Scene> scenes, GameContent content,
            BlockTextureAtlas atlas, Stopwatch watch)
        {
            double ms = 0;
            foreach (var s in scenes)
            {
                for (int i = 0; i < BuildsPerSceneAndRound; i++)
                {
                    watch.Restart();
                    var data = build(s.Chunk, content, s.World, atlas, s.FloraTint, s.PaintTint, s.Lights, s.Shape, s.DesignUv,
                        s.Loaded, null, s.TerrainForms, s.Dug);
                    watch.Stop();
                    ms += watch.Elapsed.TotalMilliseconds;
                    data.Release();
                }
            }

            return ms;
        }

        private static double Median(List<double> values)
        {
            var sorted = new List<double>(values);
            sorted.Sort();
            return sorted[sorted.Count / 2];
        }

        [Test]
        [Explicit("Timing report only: run it by name or by its category.")]
        [Category("MesherTiming")]
        public void BuildGeometry_ReportsTheMedianRound()
        {
            var content = ChunkMesherGoldenEditModeTests.LoadContentOrIgnore();
            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            try
            {
                var scenes = ChunkMesherTierGoldenEditModeTests.BuildScenes(content);
                var current = Bind(nameof(ChunkMesher.BuildGeometry));
                var reference = Bind("BuildGeometryReference");
                var watch = new Stopwatch();
                var now = new List<double>();
                var before = new List<double>();
                var ratios = new List<double>();
                using (new ChunkMesherTierGoldenEditModeTests.TierScope(QualityPreset.Medium, true))
                {
                    for (int r = 0; r < WarmupRounds + Rounds; r++)
                    {
                        // Alternate which one goes first, so neither always meets the warmer caches.
                        bool referenceFirst = reference != null && (r & 1) == 1;
                        double b = referenceFirst ? Round(reference, scenes, content, atlas, watch) : 0;
                        double a = Round(current, scenes, content, atlas, watch);
                        if (reference != null && !referenceFirst)
                        {
                            b = Round(reference, scenes, content, atlas, watch);
                        }

                        if (r >= WarmupRounds)
                        {
                            now.Add(a);
                            before.Add(b);
                            ratios.Add(b > 0 ? a / b : 0);
                        }
                    }
                }

                int builds = scenes.Count * BuildsPerSceneAndRound;
                string line = $"[MesherTiming] {Rounds} rounds of {builds} builds: BuildGeometry median {Median(now):F2} ms per round";
                if (reference != null)
                {
                    line += $", BuildGeometryReference median {Median(before):F2} ms, ratio new/old {Median(now) / Median(before):F4} (median of the per-round ratios {Median(ratios):F4})";
                }

                UnityEngine.Debug.Log(line);
                TestContext.WriteLine(line);
            }
            finally
            {
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
