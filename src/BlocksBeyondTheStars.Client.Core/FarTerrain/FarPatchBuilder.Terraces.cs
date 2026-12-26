// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    /// <summary>
    /// The far hills in steps, like the blocks they stand for. Every cell of the height field is split into columns with a
    /// flat top at a whole step of height, and wherever a column stands higher than its neighbour an upright side closes the
    /// gap — so a far slope has lit tops and dark sides instead of one smooth shade. Flat ground (the sea, a plain) keeps its
    /// exact height and stays one quad per cell.
    /// </summary>
    public sealed partial class FarPatchBuilder
    {
        /// <summary>The columns along one side of a far cell: 4 m wide in the near level, 16 m in the far one.</summary>
        public const int ColumnsPerCell = 2;

        /// <summary>The side of a step is earth or rock in its own shade, not the grass on top.</summary>
        private const float RiserShade = 0.74f;

        private bool _stepped; // this geometry is built in steps

        /// <summary>The height of one step in blocks: a few pixels at the distance the level begins.</summary>
        public static int StepHeight(int level) => level == 0 ? 2 : 4;

        /// <summary>The height field as columns: tops, the sides between them, and a skirt around the patch.</summary>
        private FarPatchGeometry BuildTerraces(Func<FarSample, bool, FarEditTop, uint> colorOf)
        {
            var mesh = NewMesh(0);
            var colors = VertexColors(colorOf);
            var rocks = RockColors(colorOf, colors);
            for (int j = 0; j < _n; j++)
                for (int i = 0; i < _n; i++)
                {
                    AddCell(mesh, i, j, colors, rocks);
                }

            var geo = new FarPatchGeometry
            {
                Stepped = true,
                InnerRadius = FarTerrainLayout.InnerRadius(Key.Level, Range),
                FloatInnerRadius = Key.Level == 0 ? 0f : FarTerrainLayout.NearReach(Range),
                MinY = float.MaxValue,
                MaxY = float.MinValue,
            };
            Merge(geo, mesh);
            geo.GridVertexCount = geo.VertexCount;
            return geo;
        }

        private uint[] VertexColors(Func<FarSample, bool, FarEditTop, uint> colorOf)
        {
            int vs = _n + 1;
            var colors = new uint[vs * vs];
            for (int j = 0; j < vs; j++)
                for (int i = 0; i < vs; i++)
                {
                    int s = PointIndex(i, j);
                    colors[(j * vs) + i] = colorOf(_samples[s], _edited[s], _edits[s]);
                }

            return colors;
        }

        /// <summary>What a steep side shows at every corner: the rock under a thin cover of snow, elsewhere the ground itself (then it
        /// is <paramref name="colors"/>, not a copy).</summary>
        private uint[] RockColors(Func<FarSample, bool, FarEditTop, uint> colorOf, uint[] colors)
        {
            int vs = _n + 1;
            uint[] rocks = colors;
            for (int j = 0; j < vs; j++)
                for (int i = 0; i < vs; i++)
                {
                    int s = PointIndex(i, j);
                    if (_samples[s].Under == 0 || _edited[s])
                    {
                        continue;
                    }

                    if (ReferenceEquals(rocks, colors))
                    {
                        rocks = (uint[])colors.Clone();
                    }

                    rocks[(j * vs) + i] = colorOf(new FarSample(_samples[s].Top, FarSurface.Ground, _samples[s].Under), false, default);
                }

            return rocks;
        }

        private int PointIndex(int i, int j) => ((j + 1) * _side) + (i + 1);

        /// <summary>One cell: a single top where all its columns stand level, otherwise a top per column; then the sides.</summary>
        private void AddCell(FloatMesh mesh, int i, int j, uint[] colors, uint[] rocks)
        {
            float offset = FarTerrainLayout.HeightOffset(Key.Level);
            float width = (float)_cell / ColumnsPerCell;
            float level = ColumnTop(i, j, 0, 0);
            bool flat = true;
            for (int k = 1; k < ColumnsPerCell * ColumnsPerCell && flat; k++)
            {
                flat = ColumnTop(i, j, k % ColumnsPerCell, k / ColumnsPerCell) == level;
            }

            if (flat)
            {
                AddTop(mesh, i, j, 0f, 0f, 1f, level + offset, colors);
            }

            int high = HighestCorner(i, j);
            uint cover = SideOf(colors[high]), rock = SideOf(rocks[high]);
            for (int b = 0; b < ColumnsPerCell; b++)
                for (int a = 0; a < ColumnsPerCell; a++)
                {
                    float top = ColumnTop(i, j, a, b);
                    if (!flat)
                    {
                        AddTop(mesh, i, j, (float)a / ColumnsPerCell, (float)b / ColumnsPerCell, 1f / ColumnsPerCell, top + offset, colors);
                    }

                    float x0 = (i * _cell) + (a * width), z0 = (j * _cell) + (b * width);
                    float x1 = x0 + width, z1 = z0 + width, y = top + offset;
                    if (SideFoot(i, j, a, b, -1, 0, top, out float west, out float drop)) { mesh.Quad((x0, west + offset, z0), (x0, west + offset, z1), (x0, y, z1), (x0, y, z0), (-1f, 0f, 0f), SideColor(cover, rock, drop)); }
                    if (SideFoot(i, j, a, b, 1, 0, top, out float east, out drop)) { mesh.Quad((x1, east + offset, z0), (x1, y, z0), (x1, y, z1), (x1, east + offset, z1), (1f, 0f, 0f), SideColor(cover, rock, drop)); }
                    if (SideFoot(i, j, a, b, 0, -1, top, out float south, out drop)) { mesh.Quad((x0, south + offset, z0), (x0, y, z0), (x1, y, z0), (x1, south + offset, z0), (0f, 0f, -1f), SideColor(cover, rock, drop)); }
                    if (SideFoot(i, j, a, b, 0, 1, top, out float north, out drop)) { mesh.Quad((x0, north + offset, z1), (x1, north + offset, z1), (x1, y, z1), (x0, y, z1), (0f, 0f, 1f), SideColor(cover, rock, drop)); }
                }
        }

        /// <summary>Where the side of a column toward its neighbour (da, db) ends: at the neighbour's top — and a skirt lower at the
        /// patch's border, where the ground beyond may be another level's or not there yet. <paramref name="drop"/> = how deep it goes down
        /// without that skirt. False when nothing is to be drawn.</summary>
        private bool SideFoot(int i, int j, int a, int b, int da, int db, float top, out float foot, out float drop)
        {
            int na = a + da, nb = b + db, ni = i, nj = j;
            if (na < 0) { ni--; na = ColumnsPerCell - 1; }
            if (na >= ColumnsPerCell) { ni++; na = 0; }
            if (nb < 0) { nj--; nb = ColumnsPerCell - 1; }
            if (nb >= ColumnsPerCell) { nj++; nb = 0; }

            foot = ColumnTop(ni, nj, na, nb);
            drop = top - foot;
            if (ni < 0 || nj < 0 || ni >= _n || nj >= _n)
            {
                foot = Math.Min(foot, top) - (_cell * 1.5f) - 8f;
                return true;
            }

            return foot < top;
        }

        /// <summary>The top of column (a, b) of cell (i, j), without the level's offset. Cells from -1 to _n are known (the
        /// sampled border), so a patch and its neighbour agree on the columns along their seam.</summary>
        private float ColumnTop(int i, int j, int a, int b)
        {
            int s = PointIndex(i, j);
            int t00 = _top[s], t10 = _top[s + 1], t01 = _top[s + _side], t11 = _top[s + _side + 1];
            int low = Math.Min(Math.Min(t00, t10), Math.Min(t01, t11));
            if (low == t00 && t00 == t10 && t10 == t01 && t01 == t11)
            {
                return low;
            }

            float fx = (a + 0.5f) / ColumnsPerCell, fz = (b + 0.5f) / ColumnsPerCell;
            float near = t00 + ((t10 - t00) * fx), far = t01 + ((t11 - t01) * fx);
            int step = StepHeight(Key.Level);
            return Math.Max(low, (float)Math.Floor((near + ((far - near) * fz)) / step) * step);
        }

        /// <summary>A flat top over the part of the cell that starts at (u, v) and is <paramref name="size"/> wide (cell units).</summary>
        private void AddTop(FloatMesh mesh, int i, int j, float u, float v, float size, float y, uint[] colors)
        {
            float x0 = (i + u) * _cell, z0 = (j + v) * _cell, w = size * _cell;
            mesh.Quad((x0, y, z0), (x0, y, z0 + w), (x0 + w, y, z0 + w), (x0 + w, y, z0), (0f, 1f, 0f),
                CellColor(i, j, u, v, colors), CellColor(i, j, u, v + size, colors), CellColor(i, j, u + size, v + size, colors), CellColor(i, j, u + size, v, colors));
        }

        /// <summary>The ground colour inside a cell, blended from its four corners — the flags in the alpha (sea, lava) with it.</summary>
        private uint CellColor(int i, int j, float fx, float fz, uint[] colors)
        {
            int at = (j * (_n + 1)) + i;
            uint c00 = colors[at], c10 = colors[at + 1], c01 = colors[at + _n + 1], c11 = colors[at + _n + 2];
            uint result = 0;
            for (int shift = 0; shift < 32; shift += 8)
            {
                float near = ((c00 >> shift) & 0xFF) + ((((c10 >> shift) & 0xFF) - (float)((c00 >> shift) & 0xFF)) * fx);
                float far = ((c01 >> shift) & 0xFF) + ((((c11 >> shift) & 0xFF) - (float)((c01 >> shift) & 0xFF)) * fx);
                result |= (uint)(near + ((far - near) * fz) + 0.5f) << shift;
            }

            return result;
        }

        /// <summary>The colour of a side that goes <paramref name="drop"/> blocks down. The steps of a gentle slope are snow all over; the
        /// higher a side, the more of it is the rock under the snow. (White from top to foot, a far mountain was a pale slab.)</summary>
        private uint SideColor(uint cover, uint rock, float drop)
        {
            float step = StepHeight(Key.Level);
            if (cover == rock || drop <= step)
            {
                return cover;
            }

            uint result = 0;
            for (int shift = 0; shift < 24; shift += 8)
            {
                float snow = (cover >> shift) & 0xFF, stone = (rock >> shift) & 0xFF;
                result |= (uint)(stone + ((snow - stone) * (step / drop)) + 0.5f) << shift;
            }

            return result;
        }

        /// <summary>A ground colour as the side of a step wears it, without its flag: the sides belong to the land, not to the sea at its foot.</summary>
        private static uint SideOf(uint color) => Shade(color & 0x00FFFFFFu, RiserShade);

        /// <summary>The place of a cell's highest corner in the vertex colours: its ground is what the cell's sides are made of.</summary>
        private int HighestCorner(int i, int j)
        {
            int best = 0;
            for (int k = 1; k < 4; k++)
            {
                if (_top[PointIndex(i + (k & 1), j + (k >> 1))] > _top[PointIndex(i + (best & 1), j + (best >> 1))])
                {
                    best = k;
                }
            }

            return ((j + (best >> 1)) * (_n + 1)) + i + (best & 1);
        }

        /// <summary>A floating slab as rock that hangs: under its upper part it narrows in two stages toward the sides that face
        /// open air, so an island has a belly instead of a flat underside. The inner walls of the lower stages are drawn too —
        /// the neighbour's stage may be narrower than this one.</summary>
        private void AddHangingSlab(FloatMesh mesh, int s, in FarFloat f, float cx, float cz, uint topColor, uint sideColor)
        {
            int height = f.Top - f.Bottom;
            if (height < 3)
            {
                AddSlab(mesh, s, f, cx, cz, topColor, sideColor);
                return;
            }

            int waist = f.Top - Math.Max(1, (int)(height * 0.45f)), knee = f.Top - Math.Max(2, (int)(height * 0.75f));
            var upper = new FarFloat(waist, f.Top, f.Kind, f.Surface, f.SideBlock);
            AddSlab(mesh, s, upper, cx, cz, topColor, sideColor);

            Span<int> lo = stackalloc int[FarTerrainSource.MaxFloats + 1];
            Span<int> hi = stackalloc int[FarTerrainSource.MaxFloats + 1];
            bool west = ExposedSpans(f, s - 1, lo, hi) > 0, east = ExposedSpans(f, s + 1, lo, hi) > 0;
            bool south = ExposedSpans(f, s - _side, lo, hi) > 0, north = ExposedSpans(f, s + _side, lo, hi) > 0;
            float half = _cell * 0.5f, offset = FarTerrainLayout.HeightOffset(Key.Level);
            for (int stage = 1; stage <= 2; stage++)
            {
                float inset = _cell * 0.17f * stage;
                float x0 = cx - half + (west ? inset : 0f), x1 = cx + half - (east ? inset : 0f);
                float z0 = cz - half + (south ? inset : 0f), z1 = cz + half - (north ? inset : 0f);
                float y0 = (stage == 1 ? knee : f.Bottom) + offset, y1 = (stage == 1 ? waist : knee) + offset;
                uint color = Shade(sideColor, stage == 1 ? 0.9f : 0.78f);
                mesh.Quad((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), (0f, -1f, 0f), color);
                mesh.Quad((x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0), (-1f, 0f, 0f), color);
                mesh.Quad((x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1), (1f, 0f, 0f), color);
                mesh.Quad((x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (0f, 0f, -1f), color);
                mesh.Quad((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), (0f, 0f, 1f), color);
            }
        }
    }
}
