// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// The growth forms (crystal group, ball plant, thick tuft, ledge vine, finger coral, blossom vine) are drawn three ways: the
    /// body near the eye, the picture beyond it, and the shipped tile where no picture is baked. All three have to end at the height
    /// the server's rule gives the cell (<see cref="GrowthForms.Height"/>), or a plant jumps when one takes the other's place.
    /// </summary>
    public sealed class GrowthFormsEditModeTests
    {
        private const int C = 8;               // the layer of the chunk the plants stand in
        private const int MostTriangles = 948; // the richest plants before them: sunblossom, rockflower, coral

        /// <summary>One bundle's buffers.</summary>
        private sealed class Bundle
        {
            public readonly List<Vector3> Verts = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Tones = new List<Color>();
            public readonly List<Vector4> Parts = new List<Vector4>();
            public readonly List<int> Tris = new List<int>();

            public Bundle(string key, long seed, string location, int step)
            {
                PlantForms.Geometry(PlantForms.FamilyOf(key), key, false, false, seed, location, step, Verts, Normals, Tones, Parts, Tris, out _);
            }
        }

        [Test]
        public void EveryBody_IsExactlyAsHighAsItsStep_StaysInItsCell_AndKeepsTheBudget(
            [ValueSource(typeof(GrowthForms), nameof(GrowthForms.Keys))] string key)
        {
            int family = PlantForms.FamilyOf(key);
            for (long seed = 1; seed <= 12; seed++)
            {
                for (int step = 0; step < PlantForms.VariantsOf(family); step++)
                {
                    var bundle = new Bundle(key, seed, "planet", step);
                    float top = 0f, reach = 0f, back = 0f;
                    foreach (var v in bundle.Verts)
                    {
                        top = Mathf.Max(top, v.y);
                        reach = Mathf.Max(reach, family == PlantForms.WallVine ? Mathf.Abs(v.x) : new Vector2(v.x, v.z).magnitude);
                        back = Mathf.Max(back, v.z);
                    }

                    string at = $"{key}, seed {seed}, step {step}";
                    Assert.That(top, Is.EqualTo(LengthOf(key, step)).Within(family == PlantForms.WallVine ? 0.03f : 1e-3f), at);
                    Assert.That(reach, Is.LessThanOrEqualTo(PlantForms.ReachOf(family) + 1e-3f), at);
                    Assert.That(back, Is.LessThan(0.5f), $"{at}: nothing grows into the wall behind it");
                    Assert.That(bundle.Tris.Count / 3, Is.LessThanOrEqualTo(MostTriangles), at);
                }
            }
        }

        /// <summary>How far an individual reaches from its root: the height of its step, or the longest strand of a ledge vine.</summary>
        private static float LengthOf(string key, int step)
        {
            if (key != GrowthForms.LedgeVineKey)
            {
                return GrowthForms.HeightOfStep(key, step);
            }

            float longest = 0f;
            for (int i = 0; i < PlantForms.WallVineStrands; i++)
            {
                longest = Mathf.Max(longest, PlantForms.WallVineLength(step, i));
            }

            return longest;
        }

        /// <summary>A curtain is one strand from its top to its ragged end: where a piece goes on, its stems end exactly where those of
        /// the piece below begin. The topmost piece comes out of the wall instead.</summary>
        [Test]
        public void TheLedgeVine_JoinsFromCellToCell()
        {
            for (long seed = 1; seed <= 12; seed++)
            {
                var upper = new Bundle(GrowthForms.LedgeVineKey, seed, "planet", PlantForms.WallVineGoesOn | PlantForms.WallVineStarts);
                var lower = new Bundle(GrowthForms.LedgeVineKey, seed, "planet", PlantForms.WallVineOtherEnds);
                for (int i = 0; i < PlantForms.WallVineStrands; i++)
                {
                    var end = StemAt(upper, i, 1f);
                    var begin = StemAt(lower, i, 0f);
                    Assert.That(Vector2.Distance(end, begin), Is.LessThan(0.004f), $"seed {seed}, strand {i}: {end} and {begin}");
                    Assert.That(StemAt(upper, i, 0f).y, Is.GreaterThan(0.47f), $"seed {seed}, strand {i}: it comes out of the wall");
                }
            }
        }

        /// <summary>The middle of a strand's stem (x and the way to the wall) at one end of its cell. Only a stem does not flutter.</summary>
        private static Vector2 StemAt(Bundle bundle, int strand, float y)
        {
            var sum = Vector2.zero;
            int count = 0;
            for (int i = 0; i < bundle.Verts.Count; i++)
            {
                var v = bundle.Verts[i];
                if (bundle.Parts[i].w == 0f && Mathf.Abs(v.y - y) < 0.02f && Mathf.Abs(v.x - PlantForms.WallVinePlace(strand)) < 0.09f)
                {
                    sum += new Vector2(v.x, v.z);
                    count++;
                }
            }

            Assert.That(count, Is.GreaterThan(2), $"strand {strand} has no stem at {y}");
            return sum / count;
        }

        [Test]
        public void TheCrossedPicture_IsAsHighAsTheCellsBundle_StandsInItsCell_AndHasNoCollider(
            [ValueSource(typeof(GrowthForms), nameof(GrowthForms.Keys))] string key)
        {
            WithField(key, (chunk, data) =>
            {
                int family = PlantForms.FamilyOf(key);
                bool hangs = GrowthForms.Hangs(key), vine = family == PlantForms.WallVine; // no wall here: it hangs free, a crossed picture
                float code = PlantForms.IsStill(family) || vine ? ChunkMesher.LeafCodeStone : ChunkMesher.LeafCodePlant;
                float most = code + (key == GrowthForms.BlossomVineKey ? 0.35f : 0.05f); // the blossoms' colour stands in the tenths
                var tops = new Dictionary<Vector2Int, float>();
                foreach (int i in data.OpaqueTris)
                {
                    var v = data.Verts[i];
                    var cell = new Vector2Int(Mathf.FloorToInt(v.x), Mathf.FloorToInt(v.z));
                    Assert.That(chunk.Get(cell.x, C, cell.y).IsAir, Is.False, $"{key}: a corner at {v} stands outside its cell");
                    Assert.That(data.LeafUv[i].x, Is.InRange(code - 1e-3f, most), $"{key}: the cutout code");
                    tops[cell] = Mathf.Max(tops.TryGetValue(cell, out float top) ? top : 0f, hangs ? C + 1 - v.y : v.y - C);
                }

                Assert.That(tops.Count, Is.EqualTo(25), "every plant of the field is drawn");
                Assert.That(data.ColliderTris.Count, Is.Zero, $"{key}: one walks through it");
                foreach (var pair in tops)
                {
                    float height = GrowthForms.Height(key, pair.Key.x, C, pair.Key.y);
                    Assert.That(pair.Value, Is.EqualTo(height * PlantForms.GrowthPictureRoom).Within(1e-3f), $"{key} at {pair.Key}");
                }

                Assert.That(data.PlantCells.Count, Is.EqualTo(GameLook.RecordPlantCells ? 25 : 0), "a tier with bodies records every plant");
                foreach (var plant in data.PlantCells)
                {
                    if (vine)
                    {
                        break; // its individual is the piece of the curtain, not a height
                    }

                    int x = Mathf.RoundToInt(plant.Local.x), z = Mathf.RoundToInt(plant.Local.z);
                    Assert.That((int)plant.Step, Is.EqualTo(GrowthForms.StepAt(key, x, C, z)), $"{key} at {x},{z}: the body is the picture's individual");
                }
            });
        }

        /// <summary>A bred plant asks for a height of its own: near and far it has to be the same plant.</summary>
        [Test]
        public void AsPartOfABredPlant_TheBodyEndsWhereItsPictureEnds(
            [ValueSource(typeof(GrowthForms), nameof(GrowthForms.Keys))] string key, [Values(0.65f, 1f, 1.3f)] float height)
        {
            int family = PlantForms.FamilyOf(key);
            float size = ChunkMesher.BredGrowthSize(family, height, out byte step);
            float body = size * (family == PlantForms.WallVine ? 1f : GrowthForms.HeightOfStep(key, step) * PlantForms.GrowthPictureRoom);
            Assert.That(body, Is.EqualTo(height).Within(1e-3f));
            Assert.That((int)step, Is.LessThan(GrowthForms.Steps));
        }

        /// <summary>Before a wall the ledge vine's picture is one card flat on it — the way the body hangs there, seen from the
        /// front, and in the lowest cell as long as the body's strands. The wall may stand on any of the four sides.</summary>
        [Test]
        public void TheLedgeVinesPicture_HangsFlatBeforeItsWall([Values(2, 3, 4, 5)] int side)
        {
            const int Middle = 8, Cells = 3;
            var into = ChunkMesher.WallInto(side);
            void Curtain(GameContent content, ChunkData chunk)
            {
                for (int y = C; y < C + Cells; y++)
                {
                    chunk.Set(Middle, y, Middle, content.GetBlock(GrowthForms.LedgeVineKey).NumericId);
                    chunk.Set(Middle + (int)into.x, y, Middle + (int)into.z, content.GetBlock("stone").NumericId);
                }
            }

            WithChunk(Curtain, (chunk, data) =>
            {
                var centre = new Vector3(Middle + 0.5f, 0f, Middle + 0.5f);
                int cards = 0;
                float lowest = float.MaxValue;
                for (int i = 0; i < data.OpaqueTris.Count; i += 3)
                {
                    int a = data.OpaqueTris[i], b = data.OpaqueTris[i + 1], c = data.OpaqueTris[i + 2];
                    if (Mathf.Abs(data.LeafUv[a].x - ChunkMesher.LeafCodeStone) > 0.05f)
                    {
                        continue; // the wall
                    }

                    cards++;
                    foreach (int corner in new[] { a, b, c })
                    {
                        Assert.That(Vector3.Dot(data.Verts[corner] - centre, into), Is.EqualTo(PlantForms.WallVineDepth).Within(1e-3f));
                        lowest = Mathf.Min(lowest, data.Verts[corner].y);
                    }

                    var normal = Vector3.Cross(data.Verts[b] - data.Verts[a], data.Verts[c] - data.Verts[a]);
                    Assert.That(Vector3.Dot(normal, into), Is.LessThan(0f), "it is seen from its open side");
                    Vector3 tangent = data.Tangents[a];
                    Assert.That(Vector3.Cross(-into, tangent).y * data.Tangents[a].w, Is.GreaterThan(0f), "the tile stands upright on it");
                }

                Assert.That(cards, Is.EqualTo(((Cells - 1) * 2) + (PlantForms.WallVineStrands * 3)));
                Assert.That(C + 1 - lowest, Is.EqualTo(LengthOf(GrowthForms.LedgeVineKey, 0)).Within(1e-3f)
                    .Or.EqualTo(LengthOf(GrowthForms.LedgeVineKey, PlantForms.WallVineOtherEnds)).Within(1e-3f));
            });
        }

        /// <summary>The tiles Potato and the browser show are exported from the bodies (<see cref="ExportTiles"/>). A changed form
        /// needs a new export, or those tiers show another plant than the desktop.</summary>
        [Test]
        public void TheShippedTile_IsThePictureOfTheBody([ValueSource(typeof(GrowthForms), nameof(GrowthForms.Keys))] string key)
        {
            byte[] shipped = File.ReadAllBytes(TilePath(key)), baked = TileOf(key);
            Assert.That(shipped.Length, Is.EqualTo(baked.Length));
            int cut = 0, colour = 0;
            for (int i = 0; i < baked.Length; i += 4)
            {
                bool body = baked[i + 3] >= 128;
                cut += body != shipped[i + 3] >= 128 ? 1 : 0;
                for (int k = 0; k < 3 && body; k++)
                {
                    colour += Mathf.Abs(baked[i + k] - shipped[i + k]) > 3 ? 1 : 0;
                }
            }

            // Not to the bit: two runtimes round the raster's edges differently.
            Assert.That(cut, Is.LessThan(20), $"{key}: texels cut differently - run ExportTiles");
            Assert.That(colour, Is.LessThan(60), $"{key}: channels of another colour - run ExportTiles");
        }

        [Test]
        [Explicit("Writes the six tiles into the project; run it after a form was changed.")]
        public void ExportTiles()
        {
            foreach (string key in GrowthForms.Keys)
            {
                File.WriteAllBytes(TilePath(key), TileOf(key));
            }
        }

        private static string TilePath(string key) => Path.Combine(Application.dataPath, "Resources", "textures", key + ".bytes");

        // The individual every tile shows and its colours: pale, because the block shader takes a saturated texel that is not green for
        // a blossom. Only the blossom vine has some.
        private static (long Seed, System.Numerics.Vector3 Main) TileLook(string key)
        {
            var green = new System.Numerics.Vector3(0.30f, 0.47f, 0.14f);
            switch (key)
            {
                case GrowthForms.PrismClusterKey: return (4L, new System.Numerics.Vector3(0.42f, 0.36f, 0.50f));
                case GrowthForms.OrbClusterKey: return (3L, new System.Numerics.Vector3(0.34f, 0.42f, 0.52f));
                case GrowthForms.FingerCoralKey: return (3L, new System.Numerics.Vector3(0.52f, 0.40f, 0.36f));
                case GrowthForms.BlossomVineKey: return (0L, green);
                default: return (1L, green); // the thick tuft and the ledge vine
            }
        }

        /// <summary>The body's side view as a tile (64 × 64 RGBA, bottom row first).</summary>
        private static byte[] TileOf(string key)
        {
            var (seed, main) = TileLook(key);
            int family = PlantForms.FamilyOf(key);
            var bundle = new Bundle(key, seed, "tile", PlantForms.GrowthFarStep);
            PlantForms.CutFacets(bundle.Normals, bundle.Tones, bundle.Parts);
            var frame = PlantForms.GrowthFrame(family, bundle.Verts); // moves the ledge vine's corners, so it stands before their copy
            var points = new List<System.Numerics.Vector3>();
            var weights = new List<System.Numerics.Vector4>();
            for (int i = 0; i < bundle.Verts.Count; i++)
            {
                points.Add(new System.Numerics.Vector3(bundle.Verts[i].x, bundle.Verts[i].y, bundle.Verts[i].z));
                weights.Add(new System.Numerics.Vector4(bundle.Tones[i].r, bundle.Tones[i].g, bundle.Tones[i].b, bundle.Parts[i].y));
            }

            var second = main * (family == PlantForms.FingerCoral ? 1.6f : 1.25f); // the coral's light tips
            var accent = family == PlantForms.BlossomStrand ? new System.Numerics.Vector3(0.80f, 0.12f, 0.55f) : second;
            byte[] tile = PlantFarBake.Bake(points, weights, bundle.Tris, frame, new PlantFarBake.Colours(main, second, accent, main * 0.6f), true).Rgba;
            const int Row = PlantFarBake.Size * 4;
            System.Array.Copy(tile, Row, tile, 0, Row); // the bake's clear border row: a tile touches the ground
            if (family == PlantForms.WallVine)
            {
                PlantBodies.CloseWallVineBorder(tile);
            }

            return GrowthForms.Hangs(key) ? TurnedOver(tile, Row) : tile;
        }

        // A hanging plant's tile is painted as it hangs: its root is the top row.
        private static byte[] TurnedOver(byte[] tile, int row)
        {
            var turned = new byte[tile.Length];
            for (int y = 0; y < PlantFarBake.Size; y++)
            {
                System.Array.Copy(tile, y * row, turned, (PlantFarBake.Size - 1 - y) * row, row);
            }

            return turned;
        }

        /// <summary>Meshes one chunk with 25 plants of a kind, two free cells between them.</summary>
        private static void WithField(string key, System.Action<ChunkData, ChunkMeshData> body)
            => WithChunk((content, chunk) =>
            {
                for (int n = 0; n < 25; n++)
                {
                    chunk.Set(1 + (n % 5 * 3), C, 1 + (n / 5 * 3), content.GetBlock(key).NumericId);
                }
            }, body);

        private static void WithChunk(System.Action<GameContent, ChunkData> fill, System.Action<ChunkData, ChunkMeshData> body)
        {
            string dataDir = Path.Combine(Application.streamingAssetsPath, "data");
            if (!File.Exists(Path.Combine(dataDir, "blocks.json")))
            {
                Assert.Ignore("StreamingAssets/data not present — run scripts/sync-client-libs.ps1 first.");
            }

            var content = ContentLoader.LoadFromDirectory(dataDir);
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            fill(content, chunk);
            const int size = WorldConstants.ChunkSize;
            LogAssert.ignoreFailingMessages = true; // the atlas' per-tile Object.Destroy logs an error outside play mode
            var atlas = new BlockTextureAtlas(content);
            var data = ChunkMesher.BuildGeometry(chunk, content,
                (x, y, z) => x >= 0 && y >= 0 && z >= 0 && x < size && y < size && z < size ? chunk.Get(x, y, z) : BlockId.Air, atlas,
                floraTint: _ => new Color(0.3f, 0.5f, 0.2f)); // as on a planet: without a tint the mesher records no bodies
            try
            {
                body(chunk, data);
            }
            finally
            {
                data.Release();
                Object.DestroyImmediate(atlas.NormalTexture);
                Object.DestroyImmediate(atlas.Texture);
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
