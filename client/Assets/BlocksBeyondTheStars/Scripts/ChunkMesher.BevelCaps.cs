// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- bevel caps (#4358)
    //
    // A chamfer strip (EmitBevel) cuts the corner off its cube along an exposed convex edge. Where the strip ends flush
    // against a covering neighbour, that cut leaves a right triangle (legs BevelAmount) of the neighbour's face
    // uncovered — and the neighbour does not draw that face, because this cube counts as a full opaque cube. Through
    // the triangle the camera's background colour showed (the sky colour, underground too): small bright triangles at
    // the foot and head of block edges, most visible in a dark cave.
    //
    // A cap triangle in the neighbour's plane closes the cut. It is left out where the neighbour carries the same
    // chamfer on (a beveled cube with both faces of the edge open): there the two strips meet, and a cap would stand
    // between them as a fin. A terrain step carries the chamfer on too: its missing piece never reaches the border it shares
    // with a block that does not have it (TerrainSteps), so the corner there is a cube's. One of the older terrain forms
    // (LookProbe.BevelOff) has no chamfer; the cap closes the cut where the form's corner is filled and stays away where the
    // form left that corner open.
    public static partial class ChunkMesher
    {
        [System.ThreadStatic] private static bool[] _bevelCapVox;

        /// <summary>The light of one chamfer strip or corner of the cube at <paramref name="w"/>: the brightest daylight and the
        /// brightest lamp light of the cells its own <paramref name="faces"/> (one bit each) look into. The cell above is solid for
        /// every block inside a wall, and the strips stood there as black outlines; one cell for the whole cube would carry the
        /// day of one side to the strips of the other.</summary>
        private static void ChamferLight(MeshLight light, int faces, Vector3i w, out float sky, out Vector3 bl, out Vector3 blDir)
        {
            sky = 0f;
            bl = Vector3.zero;
            blDir = Vector3.zero;
            for (int f = 0; f < Faces.Length; f++)
            {
                if ((faces & (1 << f)) == 0)
                {
                    continue;
                }

                var dir = Faces[f];
                sky = Mathf.Max(sky, light.Skylight(w.X + dir.X, w.Y + dir.Y, w.Z + dir.Z));
                Vector3 lamp = light.BlockLightAt(w.X + dir.X, w.Y + dir.Y, w.Z + dir.Z);
                if (lamp.sqrMagnitude > bl.sqrMagnitude)
                {
                    bl = lamp;
                    blDir = light.BlockLightDirAt(w.X + dir.X, w.Y + dir.Y, w.Z + dir.Z);
                }
            }
        }

        /// <summary>Index 0–11 of the cube edge between the faces (<paramref name="axisA"/>, <paramref name="sa"/>) and
        /// (<paramref name="axisB"/>, <paramref name="sb"/>), <paramref name="axisA"/> &lt; <paramref name="axisB"/>.</summary>
        internal static int BevelEdgeIndex(int axisA, int axisB, int sa, int sb)
            => ((axisA + axisB - 1) * 4) + (sa > 0 ? 2 : 0) + (sb > 0 ? 1 : 0);

        /// <summary>Which chamfer strip ends of the cube need a cap: bit (edge * 2) = the strip's low end, bit
        /// (edge * 2 + 1) = its high end (<see cref="BevelEdgeIndex"/>). <paramref name="openMask"/> is the cube's
        /// open faces as the bevel reads them.</summary>
        private static int BevelCapMask(MeshBuild build, TerrainFormContext terrain, System.Func<int, Rect?> designUv,
            int wx, int wy, int wz, int openMask)
        {
            int mask = 0;
            for (int axisA = 0; axisA < 3; axisA++)
            for (int axisB = axisA + 1; axisB < 3; axisB++)
            {
                int axisC = 3 - axisA - axisB;
                bool loClosed = (openMask & (1 << FaceIndexFor(axisC, -1))) == 0;
                bool hiClosed = (openMask & (1 << FaceIndexFor(axisC, 1))) == 0;
                if (!loClosed && !hiClosed)
                {
                    continue; // both ends meet a corner triangle
                }

                for (int sa = -1; sa <= 1; sa += 2)
                for (int sb = -1; sb <= 1; sb += 2)
                {
                    if ((openMask & (1 << FaceIndexFor(axisA, sa))) == 0 || (openMask & (1 << FaceIndexFor(axisB, sb))) == 0)
                    {
                        continue; // no strip on this edge
                    }

                    int bit = BevelEdgeIndex(axisA, axisB, sa, sb) * 2;
                    if (loClosed && BevelEndNeedsCap(build, terrain, designUv, wx, wy, wz, axisA, sa, axisB, sb, axisC, -1))
                    {
                        mask |= 1 << bit;
                    }

                    if (hiClosed && BevelEndNeedsCap(build, terrain, designUv, wx, wy, wz, axisA, sa, axisB, sb, axisC, 1))
                    {
                        mask |= 2 << bit;
                    }
                }
            }

            return mask;
        }

        /// <summary>Whether the strip along <paramref name="axisC"/> on the edge (<paramref name="axisA"/>,
        /// <paramref name="sa"/>)/(<paramref name="axisB"/>, <paramref name="sb"/>) of the cube at the world cell ends
        /// against a neighbour (the cell at <paramref name="sc"/> along the strip) that does not carry the chamfer on.</summary>
        private static bool BevelEndNeedsCap(MeshBuild build, TerrainFormContext terrain, System.Func<int, Rect?> designUv,
            int wx, int wy, int wz, int axisA, int sa, int axisB, int sb, int axisC, int sc)
        {
            int nx = wx + (axisC == 0 ? sc : 0), ny = wy + (axisC == 1 ? sc : 0), nz = wz + (axisC == 2 ? sc : 0);

            // A slope or a slab closes this end (ChunkMesher.FormSides.cs): the cap fills in for the side it leaves out toward the
            // cube, and stays away where the form draws that side.
            int end = FaceIndexFor(axisC, sc);
            if (build.FormSeals(nx, ny, nz, end))
            {
                return build.SealingSideIsHidden(nx, ny, nz, end);
            }

            // One of the edge's two faces is covered on the neighbour: no convex edge there, so no chamfer — the ground
            // or the wall runs on beside the cap.
            if (!BevelFaceOpen(build, nx, ny, nz, axisA, sa) || !BevelFaceOpen(build, nx, ny, nz, axisB, sb))
            {
                return true;
            }

            // Cubes that keep hard edges (the bevel rule of the build loop): fluids and fire, a trunk on a planet, a
            // painted cube, a crown body.
            uint f = build.Traits.FlagsOf(build.World(nx, ny, nz));
            if ((f & (TraitWater | TraitLava | TraitFire)) != 0 || (build.FloraTint != null && (f & TraitWood) != 0)
                || (designUv != null && build.Shape != null && ShapeCode.DesignOf(build.Shape(nx, ny, nz)) is var did && did != 0
                    && designUv(did) != null)
                || build.CrownBodyAt(nx, ny, nz) != CrownBodyKind.None)
            {
                return true;
            }

            if (terrain == null || terrain.Steps)
            {
                return false; // a beveled cube or a terrain step: its strip meets this one
            }

            // A terrain form has no chamfer. A cell of another chunk is read as the form a natural cell takes there (its
            // edited marks are not known here) — the terrain forms' own rule: a face too many, never a hole.
            var vox = _bevelCapVox ??= new bool[TerrainForms.Cells];
            if (!terrain.FormAt(nx, ny, nz, vox, out _, guessOutside: true))
            {
                return false; // no form there: a beveled cube, as above
            }

            // The form's corner micro cell under the cut: filled = the cut shows the form's culled side; empty = open air.
            return vox[BevelCornerCell(axisA, sa, axisB, sb, sc)];
        }

        /// <summary>The index of a terrain form's corner micro cell that lies under the cut of a strip end: at the
        /// cube's edge (<paramref name="sa"/>, <paramref name="sb"/>) and on the form's side that faces the cube
        /// (the form is the neighbour at <paramref name="sc"/> along the strip, so its near side is the opposite end).</summary>
        internal static int BevelCornerCell(int axisA, int sa, int axisB, int sb, int sc)
        {
            int g = TerrainForms.G - 1;
            int ma = sa > 0 ? g : 0, mb = sb > 0 ? g : 0, mc = sc > 0 ? 0 : g;
            int mx = axisA == 0 ? ma : axisB == 0 ? mb : mc;
            int my = axisA == 1 ? ma : axisB == 1 ? mb : mc;
            int mz = axisA == 2 ? ma : axisB == 2 ? mb : mc;
            return TerrainForms.Index(mx, my, mz);
        }

        /// <summary>The bevel's "open" test for the face (<paramref name="axis"/>, <paramref name="sign"/>) of the cell —
        /// the rule of the build loop's open mask.</summary>
        private static bool BevelFaceOpen(MeshBuild build, int x, int y, int z, int axis, int sign)
        {
            return BevelFaceOpen(build, x + (axis == 0 ? sign : 0), y + (axis == 1 ? sign : 0), z + (axis == 2 ? sign : 0),
                FaceIndexFor(axis, sign));
        }

        /// <summary>Whether the cell a cube's face (<paramref name="face"/>, an index of <see cref="Faces"/>) looks into leaves
        /// the face open.</summary>
        private static bool BevelFaceOpen(MeshBuild build, int x, int y, int z, int face)
            => build.Traits.ExposesOpaqueFace(build.World(x, y, z))
               || (build.ShapedNeighbourOpens(x, y, z) && !build.FormSeals(x, y, z, face));
    }
}
