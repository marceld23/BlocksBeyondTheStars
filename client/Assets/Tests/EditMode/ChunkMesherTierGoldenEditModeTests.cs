// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Reflection;
using System.Text;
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
    /// Golden checksums of the chunk mesher on every graphics tier (#4298): the synthetic world of
    /// <see cref="ChunkMesherGoldenEditModeTests"/> and the hand-placed <see cref="ChunkMesherFeatureWorld"/> (every rare
    /// cell kind: vents, spires, palms, vines, bred plants, pots, shapes, designs, device and terrain forms, gas, Ressaw,
    /// hull paint and greebles) are meshed on Potato, Low, Medium and High as a desktop client, and two checksums are
    /// pinned per scene and tier: the geometry (every mesh stream, as the classic golden) and the records (crown cells,
    /// plant cells, grass tops and edges, scrub, scatter light, relief runs, connectivity, collider hash) the near
    /// drawers and the streamer read. The browser runs Potato and Low; there the desktop class changes nothing the mesher
    /// reads (the near drawers and the terrain forms need Medium), so its build equals the desktop rows below.
    /// <para>The pins were taken from the mesher as it was before #4298 split its build loop, so any later change must
    /// reproduce them bit for bit or re-pin on purpose. A crown cell's yaw comes from an arc tangent and is hashed at
    /// 1/64 degree; every other value is hashed bit for bit, as in the classic golden.</para>
    /// </summary>
    public sealed class ChunkMesherTierGoldenEditModeTests
    {
        // Pinned 2026-12-07 on Windows, Unity 6000.6.8f1, from the mesher before #4298. A missing key fails the test, which
        // then prints the whole table to paste here. Like the classic golden, these move whenever a block is added or
        // removed (the synthetic worlds are built from block ids, and the ids follow the sorted keys): re-pin then.
        // Potato and Low agree on every scene but the feature world's crowns (Low draws the outer far forms, Potato the
        // shell); Medium and High mesh alike (High's extras are drawn, not meshed). The Potato and Low rows of the synthetic
        // deep and surface chunks equal the classic golden's pins.
        // Re-pinned 2026-12-11 (the furnishings, #4332): fifteen more blocks (the cushion, the four furniture lamps and their
        // unlit twins, the stove, fridge, wardrobe, toilet, sink and bathtub) shifted the block ids and atlas slots, which
        // every scene hashes. The mesher treats the cells of these scenes as before: the classic golden's vertex and
        // triangle counts are unchanged, and the one collider rule that changed (#4339: the face beside a walk-through
        // device form keeps its collider) reads only the furniture lamps, which no scene here places.
        // Re-pinned 2026-12-13 (the bevel caps, #4358): every scene gained the triangles that close its chamfer strips
        // (1164 and 849 in the synthetic chunks, 32 to 44 in the feature scenes: 3 vertices and 1 opaque triangle each),
        // and the relief runs record a later first vertex behind them. With the caps switched off the mesher reproduces
        // every pin of 2026-12-11 bit for bit; the collider triangles are unchanged.
        // Re-pinned 2026-12-18 (the wreck signs, #4444 and #4445): six more blocks (the five failing lamps and the alien
        // slime) shifted the block ids and atlas slots, as in the classic golden (whose vertex and triangle counts did not
        // move). The mesher itself changed in one place only: a failing lamp's face carries tint mode 8.
        // Re-pinned 2026-12-21 (the real flames, #4519 and #4521): four more tiles in the atlas's face band (`fire_charred`,
        // `fire_charred_leaves`, `fire_embers`, `torch_stick`) moved the slots of the face tiles that sort after them, so
        // the planet feature scene's texture coordinates changed (its record checksums did not; the ship scene and the
        // synthetic chunks wear no such tile). With the four tiles switched off the mesher reproduces every pin of
        // 2026-12-18 bit for bit: without the flame look (`flameLook` 0, as here) it treats every cell as before.
        // Re-pinned 2026-12-23 (the restaurant and furnishings, #4594): eleven more blocks (four holo computer displays, three
        // lamps with their unlit twins, the light switch) shifted the block ids and atlas slots, as in the classic golden,
        // whose vertex and triangle counts did not move. No line of the mesher changed.
        // Re-pinned 2026-12-24 (the look package): the vertex data changed, the shape did not. Lamp light on formed cells is a
        // mean per corner instead of one value per cell, a chamfer takes the brightest light of the open sides it lies between, a
        // lamp shines through a pane, a shaped one too, blades under water know the surface above them, a hanging
        // plant's planes have the handedness of their turned-over picture, and the gloss values of the materials moved.
        // With these six switched off the mesher reproduces every pin of 2026-12-23 bit for bit; the record checksums stayed.
        // Re-pinned 2026-12-25 (the second look round), Medium and High only: natural rock, earth and sand take their steps from
        // TerrainSteps instead of the random dents, crystals have their own far form, and the panes a lamp reaches light the wall
        // before them. With `bevel` and `brightglows` switched off (LookProbe) the old values come back bit for bit. The synthetic
        // surface has no edge two blocks long and so no step any more: its two rows are alike.
        // Re-pinned 2026-12-26 (the third look round): six more blocks (the growth forms) shifted the block ids and atlas slots, a
        // plant's crossed picture states the colour of its body on every tier, and on Medium and High the direction of the lamp
        // light runs from corner to corner. With the content of 2026-12-25 and these two switched off the mesher reproduces every
        // pin of 2026-12-25 bit for bit. After that the daylight went from corner to corner as well, along the edges' strips too (ChunkMesher.SkyCorners.cs):
        // only the geometry sums of Medium and High moved.
        // Re-pinned 2026-12-26 (water around building forms, #4708; the geysers' opening, #4709): the synthetic scenes hold formed cells
        // beside water, as in the classic golden, and the vent of the planet scene has a rim, a shaft and a frame of ground instead of
        // the flat picture. The relief and cut runs behind them start at other vertices, so the record sums moved as well. The ship
        // scene has neither and kept its pins on every tier.
        // Re-pinned 2026-12-28 (the lower layers of open water, #4728): the synthetic scenes gained the water sides named in the classic
        // golden, on every tier. The records behind the new sides start at other vertices. Both feature scenes kept their pins.
        // Re-pinned 2026-12-28 (hull paint on formed cells, #4761): the slopes and other formed cells of a ship wear the hull paint,
        // so the geometry sums of the ship scene moved. Its vertex and triangle counts and its record sums are unchanged, the planet
        // scenes kept their pins, and taking the thirteen slope entries out of the content changes no sum.
        // Re-pinned 2026-12-29 (calm tiles and light on formed cells, merged colliders, #4808): every scene contains forms, so all
        // twenty entries moved. The feature scenes kept their vertex and triangle counts; the synthetic ones lost the same hidden
        // faces and collider triangles as the classic golden.
        internal static readonly Dictionary<string, (ulong Geometry, ulong Records)> Pinned = new Dictionary<string, (ulong Geometry, ulong Records)>
        {
            ["synthetic deep @ Potato"] = (0x4746ffc8c5fb4771UL, 0x0a114bfbb61f7ae8UL),
            ["synthetic surface @ Potato"] = (0xbe9215e429f2dcbfUL, 0x329b42d8df507515UL),
            ["synthetic surface, terrain forms @ Potato"] = (0xbe9215e429f2dcbfUL, 0x329b42d8df507515UL),
            ["features, planet @ Potato"] = (0x0c16a61484c2bd4fUL, 0x9118f75ac4c46622UL),
            ["features, ship @ Potato"] = (0xc8fc6de17a0ed030UL, 0x8d727d8a06fa9eb7UL),
            ["synthetic deep @ Low"] = (0x4746ffc8c5fb4771UL, 0x0a114bfbb61f7ae8UL),
            ["synthetic surface @ Low"] = (0xbe9215e429f2dcbfUL, 0x329b42d8df507515UL),
            ["synthetic surface, terrain forms @ Low"] = (0xbe9215e429f2dcbfUL, 0x329b42d8df507515UL),
            ["features, planet @ Low"] = (0x3bcd53b55d0107f0UL, 0x7bf3abc411769dadUL),
            ["features, ship @ Low"] = (0xc8fc6de17a0ed030UL, 0x8d727d8a06fa9eb7UL),
            ["synthetic deep @ Medium"] = (0x4746ffc8c5fb4771UL, 0x0a114bfbb61f7ae8UL),
            ["synthetic surface @ Medium"] = (0xb50f2958474cd7eaUL, 0x3862b4813c76b298UL),
            ["synthetic surface, terrain forms @ Medium"] = (0xb50f2958474cd7eaUL, 0x3862b4813c76b298UL),
            ["features, planet @ Medium"] = (0xf7ade6b225d56013UL, 0xcacade8bb0ba4120UL),
            ["features, ship @ Medium"] = (0x6d019c4232ac2017UL, 0x19c9e9ef7fe63949UL),
            ["synthetic deep @ High"] = (0x4746ffc8c5fb4771UL, 0x0a114bfbb61f7ae8UL),
            ["synthetic surface @ High"] = (0xb50f2958474cd7eaUL, 0x3862b4813c76b298UL),
            ["synthetic surface, terrain forms @ High"] = (0xb50f2958474cd7eaUL, 0x3862b4813c76b298UL),
            ["features, planet @ High"] = (0xf7ade6b225d56013UL, 0xcacade8bb0ba4120UL),
            ["features, ship @ High"] = (0x6d019c4232ac2017UL, 0x19c9e9ef7fe63949UL),
        };

        internal static readonly QualityPreset[] Tiers = { QualityPreset.Potato, QualityPreset.Low, QualityPreset.Medium, QualityPreset.High };

        /// <summary>One mesher call of a scene: the chunk and the arguments the caller passes.</summary>
        internal sealed class Scene
        {
            public string Name;
            public ChunkData Chunk;
            public System.Func<int, int, int, BlockId> World;
            public System.Func<BlockId, Color> FloraTint;
            public System.Func<BlockId, Color> PaintTint;
            public IReadOnlyList<(Vector3i Pos, int Rgb)> Lights;
            public System.Func<int, int, int, int> Shape;
            public System.Func<int, Rect?> DesignUv;
            public System.Func<int, int, int, bool> Loaded;
            public bool TerrainForms;
            public System.Func<int, int, int, bool> Dug;
            public bool LinearColour;
        }

        /// <summary>Every scene of the tier goldens (also the timing loop's set).</summary>
        internal static List<Scene> BuildScenes(GameContent content)
        {
            var scenes = new List<Scene>();
            var synthetic = new ChunkMesherGoldenEditModeTests.SyntheticWorld(content);
            var center = new ChunkCoord(5, 2, 7);
            Preload(c => synthetic.ChunkAt(c), center);
            BlockId SynBlock(int x, int y, int z) => ReadBlock(synthetic.Chunks, x, y, z);
            bool SynLoaded(int x, int y, int z) => synthetic.Chunks.ContainsKey(WorldConstants.WorldToChunk(new Vector3i(x, y, z)));
            var synLights = new List<(Vector3i Pos, int Rgb)>
            {
                (new Vector3i(82, 40, 114), 0xFFFFFF), (new Vector3i(90, 30, 118), 0xFF4020), (new Vector3i(75, 45, 125), 0x2080FF),
            };
            foreach (var (name, coord, forms) in new[] { ("synthetic deep", new ChunkCoord(5, 1, 7), false), ("synthetic surface", center, false), ("synthetic surface, terrain forms", center, true) })
            {
                scenes.Add(new Scene
                {
                    Name = name, Chunk = synthetic.ChunkAt(coord), World = SynBlock, FloraTint = SyntheticTint, Lights = synLights,
                    Shape = synthetic.ShapeAt, Loaded = SynLoaded, TerrainForms = forms,
                });
            }

            var features = new ChunkMesherFeatureWorld(content);
            Preload(c => features.ChunkAt(c), ChunkMesherFeatureWorld.Center);
            BlockId FeatBlock(int x, int y, int z) => ReadBlock(features.Chunks, x, y, z);
            bool FeatLoaded(int x, int y, int z) => features.Chunks.ContainsKey(WorldConstants.WorldToChunk(new Vector3i(x, y, z)));
            var featChunk = features.ChunkAt(ChunkMesherFeatureWorld.Center);
            scenes.Add(new Scene
            {
                Name = "features, planet", Chunk = featChunk, World = FeatBlock, FloraTint = SyntheticTint,
                Lights = ChunkMesherFeatureWorld.Lights, Shape = features.ShapeAt, DesignUv = ChunkMesherFeatureWorld.DesignUv,
                Loaded = FeatLoaded, TerrainForms = true, Dug = features.DugAt, LinearColour = true,
            });
            scenes.Add(new Scene
            {
                Name = "features, ship", Chunk = featChunk, World = FeatBlock, PaintTint = HullPaint,
                Lights = ChunkMesherFeatureWorld.Lights, Shape = features.ShapeAt, DesignUv = ChunkMesherFeatureWorld.DesignUv,
                LinearColour = true,
            });
            return scenes;
        }

        private static void Preload(System.Func<ChunkCoord, ChunkData> chunkAt, ChunkCoord center)
        {
            // the mesher's neighbourhood (GameBootstrap snapshots dx/dz ∈ [-2,2], dy ∈ [-2,4] around the chunk)
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -3; dy <= 5; dy++)
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        chunkAt(new ChunkCoord(center.X + dx, center.Y + dy, center.Z + dz));
                    }
        }

        private static BlockId ReadBlock(Dictionary<ChunkCoord, ChunkData> chunks, int x, int y, int z)
            => chunks.TryGetValue(WorldConstants.WorldToChunk(new Vector3i(x, y, z)), out var ch)
                ? ch.Get(((x % 16) + 16) % 16, ((y % 16) + 16) % 16, ((z % 16) + 16) % 16)
                : BlockId.Air;

        private static Color SyntheticTint(BlockId id) => new Color(0.2f + (id.Value % 7) * 0.1f, 0.6f, 0.1f + (id.Value % 3) * 0.2f);

        /// <summary>A ship's hull paint: every third block id painted, the rest bare.</summary>
        private static Color HullPaint(BlockId id) => id.Value % 3 == 0 ? new Color(0.7f, 0.25f, 0.1f) : Color.black;

        internal static ChunkMeshData Build(Scene s, GameContent content, BlockTextureAtlas atlas)
            => ChunkMesher.BuildGeometry(s.Chunk, content, s.World, atlas, s.FloraTint, s.PaintTint, s.Lights, s.Shape, s.DesignUv,
                s.Loaded, null, s.TerrainForms, s.Dug);

        /// <summary>
        /// Puts the static state the mesher reads by tier — <see cref="FxKit.Preset"/>, the desktop-class flag behind the
        /// near drawers and the terrain forms, the colour space, the terrain forms' salt — and puts it all back on
        /// <see cref="System.IDisposable.Dispose"/>, so no other EditMode test sees a changed tier.
        /// </summary>
        internal sealed class TierScope : System.IDisposable
        {
            private static readonly FieldInfo DesktopClass = typeof(GameLook).GetField("_desktopClass", BindingFlags.NonPublic | BindingFlags.Static);
            private static readonly FieldInfo Linear = typeof(ChunkMesher).GetField("LinearColorSpace", BindingFlags.NonPublic | BindingFlags.Static);
            private readonly QualityPreset _preset = FxKit.Preset;
            private readonly bool _reduced = FxKit.ReducedEffects, _flashes = FxKit.ReduceFlashes, _motion = FxKit.CameraMotion;
            private readonly float _shake = FxKit.ScreenShake;
            private readonly int _maxLights = FxLights.MaxLights;
            private readonly bool _desktop, _linear;
            private readonly long _salt = GameLook.TerrainFormsSalt;

            public TierScope(QualityPreset preset, bool linearColour)
            {
                Assert.IsNotNull(DesktopClass, "GameLook._desktopClass not found — the tier goldens set it by reflection.");
                Assert.IsNotNull(Linear, "ChunkMesher.LinearColorSpace not found — the tier goldens set it by reflection.");
                _desktop = (bool)DesktopClass.GetValue(null);
                _linear = (bool)Linear.GetValue(null);
                FxKit.Configure(preset, false, 0.7f, false, true);
                DesktopClass.SetValue(null, true);
                Linear.SetValue(null, linearColour);
                GameLook.TerrainFormsSalt = 0x5EED_4298L;
            }

            public void Dispose()
            {
                FxKit.Configure(_preset, _reduced, _shake, _flashes, _motion);
                FxLights.MaxLights = _maxLights;
                DesktopClass.SetValue(null, _desktop);
                Linear.SetValue(null, _linear);
                GameLook.TerrainFormsSalt = _salt;
            }
        }

        /// <summary>FNV-1a over everything a build records beside the mesh streams.</summary>
        internal static ulong HashRecords(ChunkMeshData d)
        {
            ulong h = ChunkMesherGoldenEditModeTests.FnvOffset;
            foreach (var c in d.CrownCells)
            {
                h = MixV3(h, c.Local); h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)(uint)c.Hash); h = ChunkMesherGoldenEditModeTests.Mix(h, c.Inner ? 1UL : 0UL);
                h = MixColor(h, c.Tint); h = F(h, c.TintMode); h = F(h, c.Sky); h = MixV3(h, c.Light); h = MixV3(h, c.LightDir);
                h = F(h, c.Tile.x); h = F(h, c.Tile.y); h = F(h, c.Metal); h = F(h, c.Emission);
                h = ChunkMesherGoldenEditModeTests.Mix(h, c.Form); h = ChunkMesherGoldenEditModeTests.Mix(h, c.Variant);
                h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)(uint)Mathf.RoundToInt(c.Yaw * 64f)); // an arc tangent: 1/64 degree
            }

            foreach (var p in d.PlantCells)
            {
                h = MixV3(h, p.Local); h = ChunkMesherGoldenEditModeTests.Mix(h, p.Block); h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)(uint)p.Hash);
                h = MixColor(h, p.Tint); h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)(uint)p.Accent); h = F(h, p.Size); h = F(h, p.Width);
                h = F(h, p.Lean.x); h = F(h, p.Lean.y); h = F(h, p.Jitter.x); h = F(h, p.Jitter.y); h = F(h, p.Sky); h = MixV3(h, p.Light);
                h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)(uint)p.Column); h = F(h, p.Emission); h = ChunkMesherGoldenEditModeTests.Mix(h, p.Flags);
            }

            foreach (int e in d.GrassEdges) h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)(uint)e);
            foreach (var v in d.GrassTops) h = MixV4(h, v);
            foreach (var v in d.GrassLight) h = MixV3(h, v);
            for (int i = 0; i < d.GrassNotches.Count; i++)
            {
                if (d.GrassNotches[i] != 0) // #4615: only broken tops, so a tier without terrain forms keeps its pin
                {
                    h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)(uint)i << 32 | (uint)d.GrassNotches[i]);
                }
            }

            foreach (var v in d.ScrubTops) h = MixV4(h, v);
            foreach (var v in d.ScrubLight) h = MixV4(h, v);
            foreach (var v in d.ScatterLight) h = MixV4(h, v);
            foreach (int r in d.ReliefRuns) h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)(uint)r);
            h = ChunkMesherGoldenEditModeTests.Mix(h, d.Connectivity);
            h = ChunkMesherGoldenEditModeTests.Mix(h, d.ColliderHash);
            h = ChunkMesherGoldenEditModeTests.Mix(h, (ulong)d.CrownCells.Count << 32 | (uint)d.PlantCells.Count);
            return h;
        }

        private static ulong F(ulong h, float f) => ChunkMesherGoldenEditModeTests.MixF(h, f);
        private static ulong MixV3(ulong h, Vector3 v) => F(F(F(h, v.x), v.y), v.z);
        private static ulong MixV4(ulong h, Vector4 v) => F(F(F(F(h, v.x), v.y), v.z), v.w);
        private static ulong MixColor(ulong h, Color c) => F(F(F(F(h, c.r), c.g), c.b), c.a);

        private static string Summary(ChunkMeshData d)
            => $"{d.Verts.Count} verts, {d.OpaqueTris.Count / 3}+{d.TransparentTris.Count / 3}+{d.PaintTris.Count / 3} tris, "
               + $"{d.ColliderTris.Count / 3} collider tris, {d.CrownCells.Count} crown, {d.PlantCells.Count} plant, "
               + $"{d.GrassTops.Count} grass ({d.GrassEdges.Count} edges), {d.ScrubTops.Count} scrub, {d.Scatter.Count} scatter";

        private static ChunkMeshData BuildAt(Scene s, QualityPreset tier, GameContent content, BlockTextureAtlas atlas)
        {
            using (new TierScope(tier, s.LinearColour))
            {
                return Build(s, content, atlas);
            }
        }

        private static bool AnyLeaf(ChunkMeshData d, float code)
        {
            foreach (var l in d.LeafUv)
            {
                if (Mathf.Abs(l.x - code) < 0.01f)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AnyPlant(ChunkMeshData d, byte flag)
        {
            foreach (var p in d.PlantCells)
            {
                if ((p.Flags & flag) == flag)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The pins only guard what the scenes reach: this names the rare sections the feature world must keep
        /// reaching on Medium (and what a lower tier turns off), so a renamed block or a moved rule cannot quietly empty a
        /// scene.</summary>
        [Test]
        public void FeatureScenes_ReachTheRareSections()
        {
            var content = ChunkMesherGoldenEditModeTests.LoadContentOrIgnore();
            LogAssert.ignoreFailingMessages = true;
            var atlas = new BlockTextureAtlas(content);
            var built = new List<ChunkMeshData>();
            try
            {
                var scenes = BuildScenes(content);
                Scene Named(string name) => scenes.Find(s => s.Name == name);
                var planet = BuildAt(Named("features, planet"), QualityPreset.Medium, content, atlas);
                var planetLow = BuildAt(Named("features, planet"), QualityPreset.Low, content, atlas);
                var ship = BuildAt(Named("features, ship"), QualityPreset.Medium, content, atlas);
                var plain = BuildAt(Named("synthetic surface"), QualityPreset.Medium, content, atlas);
                var formed = BuildAt(Named("synthetic surface, terrain forms"), QualityPreset.Medium, content, atlas);
                var level = Named("features, planet");
                level.TerrainForms = false;
                var planetPlain = BuildAt(level, QualityPreset.Medium, content, atlas);
                built.AddRange(new[] { planet, planetLow, ship, plain, formed, planetPlain });

                Assert.IsTrue(planet.CrownCells.Exists(c => c.Form == BlockShapeGeometryForms.NeedleTip), "no conifer spire recorded");
                Assert.IsTrue(planet.CrownCells.Exists(c => c.Form == BlockShapeGeometryForms.Frond), "no palm frond recorded");
                Assert.IsTrue(planet.CrownCells.Exists(c => c.Form == 0), "no broad-leaf crown cell recorded");
                Assert.IsTrue(planet.PlantCells.Exists(p => (p.Flags & PlantCell.Hanging) != 0 && p.Emission == 0.25f), "no crown vine recorded");
                Assert.IsTrue(AnyPlant(planet, PlantCell.Exact), "no pot flower recorded");
                Assert.IsTrue(AnyPlant(planet, PlantCell.Solid), "no solid plant recorded");
                Assert.IsTrue(AnyPlant(planet, PlantCell.Aquatic), "no kelp in water recorded");
                Assert.IsTrue(AnyPlant(planet, PlantCell.DyedBlossom), "no dyed flower recorded");
                Assert.IsTrue(planet.PlantCells.Count > ship.PlantCells.Count, "bred plants record no bodies");
                Assert.IsNotEmpty(planet.GrassEdges, "no grass edges recorded");
                Assert.IsNotEmpty(planet.PaintTris, "no painted design face");
                Assert.IsTrue(AnyLeaf(planet, 5f) && AnyLeaf(planet, 6f), "no gas or dense-gas face");
                Assert.IsTrue(AnyLeaf(planet, ChunkMesher.MilkyLiquidMode), "no Ressaw face");
                Assert.IsEmpty(planetLow.CrownCells, "Low records crown cells");
                Assert.IsEmpty(planetLow.PlantCells, "Low records plant cells");
                // Not on the synthetic surface: its random blocks have no edge two blocks long, and only such an edge takes a step.
                Assert.AreNotEqual(ChunkMesherGoldenEditModeTests.HashData(planet), ChunkMesherGoldenEditModeTests.HashData(planetPlain), "the terrain forms changed nothing");
                Assert.IsTrue(planet.GrassNotches.Exists(n => n != 0), "no grass top with a broken edge"); // #4615
                Assert.IsFalse(planetLow.GrassNotches.Exists(n => n != 0), "Low has no terrain forms, so no broken edge");
                Assert.AreEqual(planet.GrassTops.Count, planet.GrassNotches.Count, "tops and notches out of step");
                Assert.AreEqual(plain.GrassTops.Count, formed.GrassTops.Count, "a terrain form took a cell's grass away");
                Assert.AreNotEqual(planet.Verts.Count, planetLow.Verts.Count, "Medium and Low mesh the same");
                Assert.IsNotEmpty(ship.PaintTris, "no painted design face aboard");
                foreach (var d in new[] { planet, planetLow, planetPlain }) // #4709: one form on every preset
                {
                    Assert.IsTrue(InVent(d, 5.12f, 5.26f), "no stone rim on the vent's ground");
                    Assert.IsTrue(InVent(d, 4.24f, 4.26f), "no floor in the vent's shaft");
                    Assert.IsFalse(InVent(d, 5.001f, 5.01f), "the flat picture still lies on the vent");
                    Assert.IsFalse(VentTopIsWhole(d), "the vent's ground still covers the shaft");
                }

                Assert.IsFalse(InVent(ship, 5.12f, 5.26f) || InVent(ship, 4.24f, 4.26f), "an opening without a flora tint");
                Assert.IsTrue(VentTopIsWhole(ship), "a vent without a flora tint is no whole cube");
            }
            finally
            {
                foreach (var d in built)
                {
                    d.Release();
                }

                Object.DestroyImmediate(atlas.NormalTexture);
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>Whether a vertex lies inside the vent's cell at this height. The feature world's vent stands at (1, 36, 1), so its
        /// ground's top is at y = 5 in the chunk.</summary>
        private static bool InVent(ChunkMeshData d, float low, float high)
            => d.Verts.Exists(v => v.x > 1.1f && v.x < 1.9f && v.z > 1.1f && v.z < 1.9f && v.y > low && v.y < high);

        /// <summary>Whether a triangle of the vent's ground top lies over a point of its shaft (off the diagonals of the cell).
        /// (<paramref name="x"/>, <paramref name="top"/>, <paramref name="z"/>) = the low corner of that top in the chunk.</summary>
        internal static bool VentTopIsWhole(ChunkMeshData d, int x = 1, int top = 5, int z = 1)
        {
            var p = new Vector2(x + 0.52f, z + 0.47f);
            for (int t = 0; t + 2 < d.OpaqueTris.Count; t += 3)
            {
                Vector3 a = d.Verts[d.OpaqueTris[t]], b = d.Verts[d.OpaqueTris[t + 1]], c = d.Verts[d.OpaqueTris[t + 2]];
                if (Mathf.Abs(a.y - top) + Mathf.Abs(b.y - top) + Mathf.Abs(c.y - top) < 0.001f
                    && Side(a, b, p) == Side(b, c, p) && Side(b, c, p) == Side(c, a, p))
                {
                    return true;
                }
            }

            return false;

            static bool Side(Vector3 a, Vector3 b, Vector2 p) => ((b.x - a.x) * (p.y - a.z)) - ((b.z - a.z) * (p.x - a.x)) > 0f;
        }

        /// <summary>The crown form codes of <c>BlockShapeGeometry</c> (internal to the client assembly).</summary>
        private static class BlockShapeGeometryForms
        {
            public const byte NeedleTip = 2;
            public const byte Frond = 3;
        }

        [Test]
        public void Scenes_MeshToThePinnedChecksums_OnEveryTier()
        {
            var content = ChunkMesherGoldenEditModeTests.LoadContentOrIgnore();
            LogAssert.ignoreFailingMessages = true; // BlockTextureAtlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            var failures = new List<string>();
            var report = new List<string>();
            var table = new StringBuilder();
            try
            {
                var scenes = BuildScenes(content);
                foreach (var tier in Tiers)
                {
                    foreach (var scene in scenes)
                    {
                        string key = $"{scene.Name} @ {tier}";
                        ulong geometry, records;
                        string summary;
                        using (new TierScope(tier, scene.LinearColour))
                        {
                            var data = Build(scene, content, atlas);
                            try
                            {
                                geometry = ChunkMesherGoldenEditModeTests.HashData(data);
                                records = HashRecords(data);
                                summary = Summary(data);
                            }
                            finally
                            {
                                data.Release();
                            }
                        }

                        report.Add($"{key}: 0x{geometry:x16} / 0x{records:x16} ({summary})");
                        table.AppendLine($"            [\"{key}\"] = (0x{geometry:x16}UL, 0x{records:x16}UL),");
                        if (!Pinned.TryGetValue(key, out var pin) || pin.Geometry != geometry || pin.Records != records)
                        {
                            failures.Add(Pinned.TryGetValue(key, out pin)
                                ? $"{key}: pinned 0x{pin.Geometry:x16} / 0x{pin.Records:x16}, actual 0x{geometry:x16} / 0x{records:x16}"
                                : $"{key}: not pinned");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(atlas.NormalTexture); // EditMode: Object.Destroy logs an error outside play mode
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }

            TestContext.WriteLine(string.Join("\n", report));
            Assert.IsEmpty(failures, "Mesher output changed:\n" + string.Join("\n", failures) + "\n\nThe whole table:\n" + table);
        }
    }
}
