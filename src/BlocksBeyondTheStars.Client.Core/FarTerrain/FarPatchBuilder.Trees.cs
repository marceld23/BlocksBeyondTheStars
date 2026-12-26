// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    /// <summary>What the far view needs to know about a world's trees: how many stand on a block column, on which ground,
    /// and in which colours. The far trees are silhouettes for the horizon, not the world's real trees — the streamed
    /// chunks draw those, and the column mask hides the silhouettes where they stand.</summary>
    public sealed class FarTreePlan
    {
        public FarTreePlan(double perColumn, IReadOnlyCollection<ushort> ground, uint crown, uint trunk, int seed, bool umbrellas = false,
            bool inWoods = false)
        {
            PerColumn = perColumn;
            Ground = new HashSet<ushort>(ground ?? throw new ArgumentNullException(nameof(ground)));
            Crown = crown;
            Trunk = trunk;
            Seed = seed;
            Umbrellas = umbrellas;
            InWoods = inWoods;
        }

        /// <summary>Trees per block column of growing ground (the generator's own density).</summary>
        public double PerColumn { get; }

        /// <summary>The surface blocks trees grow on.</summary>
        public HashSet<ushort> Ground { get; }

        /// <summary>The crowns' and the trunks' colour (0xAABBGGRR, alpha 0 = land).</summary>
        public uint Crown { get; }
        public uint Trunk { get; }
        public int Seed { get; }

        /// <summary>The wood is giant mushrooms: a wide cap on a tall bare stem instead of a leafy crown.</summary>
        public bool Umbrellas { get; }

        /// <summary>The trees gather where the generator's woods and stands are. Otherwise they lie evenly over the land: on a mushroom
        /// world, whose caps do not follow the woods, and with the look switch <c>fargroves=off</c>.</summary>
        public bool InWoods { get; }

        public bool Any => PerColumn > 0.0 && Ground.Count > 0;

        /// <summary>Whether a world's wood is giant mushrooms.</summary>
        public static bool IsMushroomWorld(PlanetType planet) => planet.SurfaceBlock == "mycelium";

        /// <summary>The surface blocks a world's trees grow on: what the generator's wood stamps ask for, and on a mushroom world
        /// the mycelium under the giant mushrooms.</summary>
        public static string[] GroundKeys(PlanetType planet)
            => IsMushroomWorld(planet) ? new[] { "grass", "dirt", "mud", "alien_grass", "mycelium" } : new[] { "grass", "dirt", "mud", "alien_grass" };
    }

    /// <summary>The trees on the horizon: a crown of two or three boxes on a stem per tree in the fine level, one low box
    /// per grove in the coarse one, appended to the patch's mesh — no draw call of their own.</summary>
    public sealed partial class FarPatchBuilder
    {
        /// <summary>At most this share of the fine cells carries a tree: a forest reads as one long before every tree stands.</summary>
        public const double MaxTreeShare = 0.55;

        /// <summary>Trees a cell shows per tree on a column of growing ground, in the fine level: 0.7 for each of its 64 columns. In the
        /// woods the coarse level uses the same number, so open land keeps its few trees where the levels meet and a grove there
        /// stands for as much of a crown cover as the single trees of its cell.</summary>
        private const double TreesPerCell = 64 * 0.7;

        /// <summary>How much wider the crowns grow in the thick of a wood. A cell there holds far more trees than the one it may show,
        /// and without this a closed wood turned thin where the real chunks end. No triangle more.</summary>
        private const float WoodCrownSpread = 0.3f;

        /// <summary>From this many times <see cref="MaxTreeShare"/> on a cell counts as the thick of a wood.</summary>
        private const double ThickWood = 7.0;

        private readonly FarTreePlan? _woodPlan; // the plan whose woods are sampled, null = the trees lie evenly
        private readonly float[]? _woods;        // how much of the planet's tree density a cell has, 0 = no tree can stand there

        /// <summary>Asks the generator how wooded a cell is, at the spot its tree would stand on: a group of trees is no wider than a
        /// cell. Only a cell whose roll can win a tree asks.</summary>
        private void SampleWood(FarTreePlan plan, int s)
        {
            int i = (s % _side) - 1, j = (s / _side) - 1;
            uint roll = TreeRoll(plan, i, j);
            if ((roll & 0xFFFF) >= MaxTreeShare * 65536.0)
            {
                return;
            }

            int x = Key.OriginX + (i * _cell), z = Key.OriginZ + (j * _cell);
            double growth = _source.TreeGrowth(x, z, _samples[s], plan.Ground);
            if (growth <= 0.0)
            {
                return;
            }

            int tx = x + (int)(SpotX(roll) * _cell), tz = z + (int)(SpotZ(roll) * _cell);
            _woods![s] = (float)(growth * _source.TreeFactor(tx, tz, woodsOnly: Key.Level > 0));
            if (Wins(roll, TreesWanted(plan, s)) && !_source.RootsAt(tx, tz, plan.Ground, detail: Key.Level == 0))
            {
                _woods[s] = 0f; // the cell's corner is land, the spot is a pond, a beach or a bare rock
            }
        }

        private bool GrowsTrees(FarTreePlan plan, int s)
            => _woods != null ? _woods[s] > 0f : _samples[s].Surface == FarSurface.Ground && plan.Ground.Contains(_samples[s].Block);

        private uint TreeRoll(FarTreePlan plan, int i, int j) => Mix(Key.OriginX + (i * _cell), Key.OriginZ + (j * _cell), plan.Seed);

        private static bool Wins(uint roll, double wanted) => (roll & 0xFFFF) < Math.Min(MaxTreeShare, wanted) * 65536.0;

        private static float SpotX(uint roll) => ((roll >> 16) & 0xFF) / 256f;

        private static float SpotZ(uint roll) => ((roll >> 24) & 0xFF) / 256f;

        /// <summary>The trees a cell has room and reason for; more than <see cref="MaxTreeShare"/> are never drawn.</summary>
        private double TreesWanted(FarTreePlan plan, int s)
            => _woods != null ? plan.PerColumn * TreesPerCell * _woods[s] : plan.PerColumn * _cell * _cell * (Key.Level == 0 ? 0.7 : 0.12);

        private float CrownSpread(double wanted)
            => _woods == null ? 1f : 1f + (WoodCrownSpread * (float)Math.Max(0.0, Math.Min(1.0, ((wanted / MaxTreeShare) - 1.0) / (ThickWood - 1.0))));

        private void AppendTrees(FarPatchGeometry geo, FarTreePlan plan)
        {
            FloatMesh? mesh = null;
            bool fine = Key.Level == 0;
            for (int j = 0; j < _n; j++)
                for (int i = 0; i < _n; i++)
                {
                    int s = (j + 1) * _side + (i + 1);
                    if (_edited[s] || !GrowsTrees(plan, s))
                    {
                        continue;
                    }

                    uint roll = TreeRoll(plan, i, j);
                    double wanted = TreesWanted(plan, s);
                    if (!Wins(roll, wanted) || TooSteep(s))
                    {
                        continue;
                    }

                    mesh ??= NewMesh(geo.VertexCount);
                    float fx = SpotX(roll), fz = SpotZ(roll), spread = CrownSpread(wanted);
                    float y = GroundAt(s, fx, fz) + FarTerrainLayout.HeightOffset(Key.Level) - 0.6f;
                    uint look = Mix((int)roll, i, j);
                    if (fine)
                    {
                        AddTree(mesh, (i + fx) * _cell, y, (j + fz) * _cell, look, plan, spread);
                    }
                    else
                    {
                        AddGrove(mesh, (i + fx) * _cell, y, (j + fz) * _cell, look, plan, spread);
                    }
                }

            if (mesh != null)
            {
                Merge(geo, mesh);
                NoteOverhang(geo, mesh);
            }
        }

        /// <summary>True on a slope steeper than about 50 degrees: no tree stands on a cliff.</summary>
        private bool TooSteep(int s)
            => Math.Abs(_top[s] - _top[s + 1]) > _cell * 1.2f || Math.Abs(_top[s] - _top[s + _side]) > _cell * 1.2f;

        private float GroundAt(int s, float fx, float fz)
        {
            if (_stepped)
            {
                return ColumnTop((s % _side) - 1, (s / _side) - 1, (int)(fx * ColumnsPerCell), (int)(fz * ColumnsPerCell));
            }

            float near = _top[s] + ((_top[s + 1] - _top[s]) * fx);
            float far = _top[s + _side] + ((_top[s + _side + 1] - _top[s + _side]) * fx);
            return near + ((far - near) * fz);
        }

        private static void AddTree(FloatMesh mesh, float x, float y, float z, uint look, FarTreePlan plan, float spread)
        {
            float h = 6f + ((look & 0xF) * 0.3f);              // 6 … 10.5 blocks
            float r = (2.1f + (((look >> 4) & 0xF) * 0.09f)) * spread; // the crown's half width
            uint crown = Shade(plan.Crown, 0.82f + (((look >> 8) & 0xF) * 0.025f));
            uint top = Shade(crown, 1.14f);
            if (plan.Umbrellas)
            {
                Stem(mesh, x, y, z, 0.7f, h * 0.72f, plan.Trunk);
                Box(mesh, x, y + (h * 0.68f), z, r * 1.35f, h * 0.13f, Shade(crown, 0.9f), top);
                Box(mesh, x, y + (h * 0.81f), z, r * 0.85f, h * 0.12f, crown, top);
                return;
            }

            Stem(mesh, x, y, z, 0.5f, h * 0.62f, plan.Trunk);
            if (((look >> 12) & 3) == 0)
            {
                Box(mesh, x, y + (h * 0.28f), z, r, h * 0.26f, crown, crown);
                Box(mesh, x, y + (h * 0.54f), z, r * 0.7f, h * 0.24f, crown, top);
                Box(mesh, x, y + (h * 0.78f), z, r * 0.38f, h * 0.26f, crown, top);
                return;
            }

            float lean = (((look >> 14) & 0xF) - 7.5f) * 0.08f;
            Box(mesh, x, y + (h * 0.5f), z, r, h * 0.3f, crown, top);
            Box(mesh, x + lean, y + (h * 0.8f), z - lean, r * 0.62f, h * 0.22f, Shade(crown, 1.06f), top);
        }

        private static void AddGrove(FloatMesh mesh, float x, float y, float z, uint look, FarTreePlan plan, float spread)
        {
            uint crown = Shade(plan.Crown, 0.78f + (((look >> 8) & 0xF) * 0.025f));
            float r = (5f + ((look & 0xF) * 0.5f)) * spread;
            float h = 5f + (((look >> 4) & 0xF) * 0.35f);
            Box(mesh, x, y, z, r, h * 0.7f, crown, Shade(crown, 1.12f));
            Box(mesh, x + (r * 0.2f), y + (h * 0.7f), z - (r * 0.15f), r * 0.6f, h * 0.45f, Shade(crown, 1.05f), Shade(crown, 1.16f)); // the taller middle
        }

        /// <summary>Two crossed upright faces: a stem is a line at this distance.</summary>
        private static void Stem(FloatMesh mesh, float x, float y, float z, float half, float height, uint color)
        {
            mesh.Quad((x - half, y, z), (x - half, y + height, z), (x + half, y + height, z), (x + half, y, z), (0f, 0f, -1f), color);
            mesh.Quad((x, y, z - half), (x, y, z + half), (x, y + height, z + half), (x, y + height, z - half), (-1f, 0f, 0f), color);
        }

        /// <summary>A box standing at <paramref name="y"/>: four sides and the top (nobody sees its underside from afar).</summary>
        private static void Box(FloatMesh mesh, float x, float y, float z, float half, float height, uint side, uint top)
        {
            float x0 = x - half, x1 = x + half, z0 = z - half, z1 = z + half, b = y + height;
            mesh.Quad((x0, b, z0), (x0, b, z1), (x1, b, z1), (x1, b, z0), (0f, 1f, 0f), top);
            mesh.Quad((x0, y, z0), (x0, y, z1), (x0, b, z1), (x0, b, z0), (-1f, 0f, 0f), side);
            mesh.Quad((x1, y, z0), (x1, b, z0), (x1, b, z1), (x1, y, z1), (1f, 0f, 0f), side);
            mesh.Quad((x0, y, z0), (x0, b, z0), (x1, b, z0), (x1, y, z0), (0f, 0f, -1f), side);
            mesh.Quad((x0, y, z1), (x1, y, z1), (x1, b, z1), (x0, b, z1), (0f, 0f, 1f), side);
        }

        private static uint Shade(uint color, float by)
        {
            uint r = (uint)Math.Min(255f, (color & 0xFF) * by);
            uint g = (uint)Math.Min(255f, ((color >> 8) & 0xFF) * by);
            uint b = (uint)Math.Min(255f, ((color >> 16) & 0xFF) * by);
            return (color & 0xFF000000u) | (b << 16) | (g << 8) | r;
        }

        private static uint Mix(int a, int b, int c)
        {
            unchecked
            {
                uint h = ((uint)a * 0x9E3779B1u) ^ ((uint)b * 0x85EBCA77u) ^ ((uint)c * 0xC2B2AE3Du);
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                return h ^ (h >> 15);
            }
        }
    }
}
