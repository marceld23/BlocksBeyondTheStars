// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    /// <summary>
    /// The mushroom rocks, hoodoos, sea stacks, pillar islands and rock arches of the far terrain (<see cref="FarCap"/>): a narrow stem
    /// from the land up into the cap, and the cap itself where it is smaller than a far cell. A wide crown keeps the slabs its
    /// cells draw and only gets its stems.
    /// </summary>
    public sealed partial class FarPatchBuilder
    {
        /// <summary>The stem stands in the shade of its cap.</summary>
        private const float StemShade = 0.88f;

        /// <summary>From this half-width on a round shape is drawn as two crossed boxes, so its corners are cut.</summary>
        private const int RoundFrom = 4;

        /// <summary>Half the width of an arch's bar (5 to 9 blocks in the world), also the step between its blocks.</summary>
        private const int BarHalfWidth = 3;

        private readonly List<(FarCap Cap, int X, int Z, FarEditTop Build)> _capBuilds = new List<(FarCap, int, int, FarEditTop)>(); // #3960: the builds that stand on caps

        private void AppendCaps(FarPatchGeometry geo, Func<FarSample, bool, FarEditTop, uint> colorOf)
        {
            FloatMesh? mesh = null;
            foreach (var cap in _caps)
            {
                if (!cap.Drawn)
                {
                    continue; // only the border points met it: the neighbour patch draws it
                }

                mesh ??= NewMesh(geo.VertexCount);
                uint side = colorOf(new FarSample(cap.Body.Top, FarSurface.Ground, cap.Body.SideBlock), false, default);
                AddStem(mesh, cap.First, cap.OnGround, side);
                AddStem(mesh, cap.Second, cap.OnGround, side);
                if (cap.Bar)
                {
                    AddBar(mesh, cap, colorOf(cap.Body.Surface, false, default), side);
                }
                else if (cap.Own)
                {
                    AddCap(mesh, cap, colorOf(cap.Body.Surface, false, default), side);
                }
            }

            foreach (var (cap, x, z, build) in _capBuilds)
            {
                mesh ??= NewMesh(geo.VertexCount);
                uint side = colorOf(new FarSample(cap.Body.Top, FarSurface.Ground, cap.Body.SideBlock), false, default);
                AddCapBuild(mesh, cap, x, z, build.Top, colorOf(cap.Body.Surface, true, build), side);
            }

            if (mesh != null)
            {
                Merge(geo, mesh);
                NoteOverhang(geo, mesh);
            }
        }

        /// <summary>The highest cap drawn at its own size that a build stands on or in. Such a cap is no slab of the point, and
        /// without it the build would raise the land under the cap.</summary>
        private bool TryCapUnder(int x, int z, int buildTop, out FarCap under)
        {
            under = default;
            bool any = false;
            foreach (var cap in _caps)
            {
                if (cap.Own && cap.Body.Bottom < buildTop && (!any || cap.Body.Bottom > under.Body.Bottom) && cap.IsOver(x, z))
                {
                    under = cap;
                    any = true;
                }
            }

            return any;
        }

        /// <summary>A build on a cap: as wide as its cell, but no wider than the cap.</summary>
        private void AddCapBuild(FloatMesh mesh, in FarCap cap, int x, int z, int buildTop, uint top, uint side)
        {
            float half = cap.Bar ? BarHalfWidth : _cell * 0.5f;
            if (buildTop > cap.Body.Top)
            {
                AddRound(mesh, Math.Max(x - half, cap.West), Math.Min(x + half, cap.East + 1), Math.Max(z - half, cap.South), Math.Min(z + half, cap.North + 1),
                    cap.Body.Top, buildTop, false, top, side);
            }
        }

        /// <summary>Notes how far these shapes stand out over the patch square.</summary>
        private void NoteOverhang(FarPatchGeometry geo, FloatMesh mesh)
        {
            float size = _n * _cell, past = geo.Overhang;
            for (int i = 0; i < mesh.Positions.Count; i += 3)
            {
                float x = mesh.Positions[i], z = mesh.Positions[i + 2];
                past = Math.Max(past, Math.Max(Math.Max(-x, x - size), Math.Max(-z, z - size)));
            }

            geo.Overhang = past;
        }

        /// <summary>A stem, sunk into the height field: a coarse cell can lie lower than the true ground at the stem's foot.</summary>
        private void AddStem(FloatMesh mesh, in FarStem stem, bool onGround, uint side)
        {
            if (stem.HalfX == 0)
            {
                return;
            }

            float foot = onGround ? Math.Min(stem.Foot, LowestTopAround(stem.X, stem.Z)) - StepHeight(Key.Level) : stem.Foot;
            uint color = Shade(side, StemShade);
            if (Math.Min(stem.HalfX, stem.HalfZ) < RoundFrom)
            {
                AddStemPart(mesh, stem, 1f, foot, stem.Top, false, null, color);
                return;
            }

            // A pillar wears away toward its top: narrower there, so its crown stands out over it.
            float shoulder = foot + ((stem.Top - foot) * 0.55f);
            AddStemPart(mesh, stem, 0.92f, foot, shoulder, true, color, color);
            AddStemPart(mesh, stem, 0.72f, shoulder - 1f, stem.Top, true, null, color);
        }

        private void AddStemPart(FloatMesh mesh, in FarStem stem, float share, float y0, float y1, bool round, uint? top, uint color)
        {
            float x = stem.X + 0.5f, z = stem.Z + 0.5f, halfX = (stem.HalfX + 0.5f) * share, halfZ = (stem.HalfZ + 0.5f) * share;
            AddRound(mesh, x - halfX, x + halfX, z - halfZ, z + halfZ, y0, y1, round, top, color);
        }

        /// <summary>The bar of a rock arch as a row of blocks from leg to leg, whatever its bearing.</summary>
        private void AddBar(FloatMesh mesh, in FarCap cap, uint top, uint side)
        {
            int dx = cap.Second.X - cap.First.X, dz = cap.Second.Z - cap.First.Z;
            int steps = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dz)) / BarHalfWidth);
            for (int k = 0; k <= steps; k++)
            {
                float x = cap.First.X + 0.5f + (float)Math.Round(dx * k / (float)steps), z = cap.First.Z + 0.5f + (float)Math.Round(dz * k / (float)steps);
                AddRound(mesh, x - BarHalfWidth, x + BarHalfWidth, z - BarHalfWidth, z + BarHalfWidth, cap.Body.Bottom, cap.Body.Top, false, top, side);
            }
        }

        /// <summary>A cap at its own size. A thick crown narrows toward its stem.</summary>
        private void AddCap(FloatMesh mesh, in FarCap cap, uint top, uint side)
        {
            float x0 = cap.West, x1 = cap.East + 1, z0 = cap.South, z1 = cap.North + 1;
            float y0 = cap.Body.Bottom, y1 = cap.Body.Top;
            bool round = Math.Min(x1 - x0, z1 - z0) >= 2 * RoundFrom;
            if (y1 - y0 >= 5f)
            {
                float waist = y1 - (float)Math.Ceiling((y1 - y0) * 0.55f), inX = (x1 - x0) * 0.22f, inZ = (z1 - z0) * 0.22f;
                uint belly = Shade(side, 0.8f);
                AddRound(mesh, x0 + inX, x1 - inX, z0 + inZ, z1 - inZ, y0, waist, round, belly, belly);
                y0 = waist;
            }

            AddRound(mesh, x0, x1, z0, z1, y0, y1, round, top, side);
        }

        /// <summary>An upright body between two heights, given in the samples' frame: one box, or two crossed ones for a round
        /// outline. Without a <paramref name="top"/> colour its upper face stays open (it is inside the cap).</summary>
        private void AddRound(FloatMesh mesh, float x0, float x1, float z0, float z1, float y0, float y1, bool round, uint? top, uint side)
        {
            float offset = FarTerrainLayout.HeightOffset(Key.Level);
            x0 -= Key.OriginX;
            x1 -= Key.OriginX;
            z0 -= Key.OriginZ;
            z1 -= Key.OriginZ;
            if (!round)
            {
                AddBox(mesh, x0, x1, z0, z1, y0 + offset, y1 + offset, top, side);
                return;
            }

            float cutX = (x1 - x0) * 0.18f, cutZ = (z1 - z0) * 0.18f;
            AddBox(mesh, x0, x1, z0 + cutZ, z1 - cutZ, y0 + offset, y1 + offset, top, side);
            AddBox(mesh, x0 + cutX, x1 - cutX, z0, z1, y0 + offset, y1 + offset, top, side);
        }

        private static void AddBox(FloatMesh mesh, float x0, float x1, float z0, float z1, float y0, float y1, uint? top, uint side)
        {
            if (top is { } color)
            {
                mesh.Quad((x0, y1, z0), (x0, y1, z1), (x1, y1, z1), (x1, y1, z0), (0f, 1f, 0f), color);
                mesh.Quad((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), (0f, -1f, 0f), side);
            }

            mesh.Quad((x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0), (-1f, 0f, 0f), side);
            mesh.Quad((x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1), (1f, 0f, 0f), side);
            mesh.Quad((x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (0f, 0f, -1f), side);
            mesh.Quad((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), (0f, 0f, 1f), side);
        }

        /// <summary>The lowest height-field point of the cell a column lies in (the nearest sampled cell beyond the border).</summary>
        private int LowestTopAround(int x, int z)
        {
            int i = Math.Max(0, Math.Min(_side - 2, FloorDiv(x - Key.OriginX, _cell) + 1));
            int j = Math.Max(0, Math.Min(_side - 2, FloorDiv(z - Key.OriginZ, _cell) + 1));
            int s = (j * _side) + i;
            return Math.Min(Math.Min(_top[s], _top[s + 1]), Math.Min(_top[s + _side], _top[s + _side + 1]));
        }

        private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((b - 1 - a) / b);
    }
}
