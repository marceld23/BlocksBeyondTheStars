// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // The daylight of a cube face, corner by corner. A face took the skylight of the one cell it looks into: under a palm or a loose
    // crown, where open and covered columns alternate, the ground stood in light and dark squares, most of all at night. On Medium
    // and High (GameLook.SmoothLampLight) a corner takes the mean of the open cells that meet there, by the rule of the lamp light
    // (MeshAo.FaceCornerBlockLight), so neighbours agree along their shared edge.
    public static partial class ChunkMesher
    {
        private sealed partial class MeshAo
        {
            /// <summary>The skylight at the four corners of side <paramref name="f"/> (FaceQuad order) into <paramref name="sky"/>
            /// from <paramref name="first"/> on; <paramref name="own"/> = the value of the cell the side looks into. False when
            /// all four equal it.</summary>
            public bool FaceCornerSky(float[] sky, int first, int bx, int by, int bz, int f, float own)
            {
                bool varies = false;
                var dir = Faces[f];
                int cx = bx + dir.X, cy = by + dir.Y, cz = bz + dir.Z; // the outward (air) layer
                for (int i = 0; i < 4; i++)
                {
                    float value = CornerSky(cx, cy, cz, FaceCorners.Probe(f, i), own);
                    sky[first + i] = value;
                    varies |= value != own;
                }

                return varies;
            }

            private float CornerSky(int cx, int cy, int cz, in FaceCorners.CornerProbe p, float own)
            {
                float sum = own;
                int count = 1;
                bool s1 = _window.IsOccluder(cx + p.E1X, cy + p.E1Y, cz + p.E1Z);
                bool s2 = _window.IsOccluder(cx + p.E2X, cy + p.E2Y, cz + p.E2Z);
                if (!s1)
                {
                    sum += _light.Skylight(cx + p.E1X, cy + p.E1Y, cz + p.E1Z);
                    count++;
                }

                if (!s2)
                {
                    sum += _light.Skylight(cx + p.E2X, cy + p.E2Y, cz + p.E2Z);
                    count++;
                }

                if (!(s1 && s2) && !_window.IsOccluder(cx + p.E1X + p.E2X, cy + p.E1Y + p.E2Y, cz + p.E1Z + p.E2Z))
                {
                    sum += _light.Skylight(cx + p.E1X + p.E2X, cy + p.E1Y + p.E2Y, cz + p.E1Z + p.E2Z);
                    count++;
                }

                return sum / count;
            }
        }

        /// <summary>The skylight of a cut between faces (a strip, a corner) at a point of it: that of the brightest of its
        /// <paramref name="faces"/> (one bit each).</summary>
        private static float CutSky(DeviceCell c, int faces, Vector3 p)
        {
            float sky = 0f;
            for (int f = 0; f < 6; f++)
            {
                if ((faces & (1 << f)) != 0)
                {
                    sky = Mathf.Max(sky, c.SkyAt(f, p));
                }
            }

            return sky;
        }

        /// <summary>The daylight on the strips and corners of one whole cube, point by point, so that an edge runs from block to block
        /// like the faces beside it. A side is worked out when the first strip asks for it: most cubes have one or two.</summary>
        private sealed class ChamferSky
        {
            [System.ThreadStatic] private static ChamferSky _scratch;
            private readonly float[] _corner = new float[24], _own = new float[6];
            private int _known, _varies; // one bit per side
            private MeshLight _light;
            private MeshAo _ao;
            private Vector3i _cell;

            /// <summary>The scratch of this thread for the cube at a world cell; null where a face keeps one value.</summary>
            public static ChamferSky For(MeshBuild build, MeshLight light, int wx, int wy, int wz)
            {
                if (!build.SmoothLamp)
                {
                    return null;
                }

                var s = _scratch ??= new ChamferSky();
                (s._light, s._ao, s._cell, s._known, s._varies) = (light, build.Ao, new Vector3i(wx, wy, wz), 0, 0);
                return s;
            }

            /// <summary>The brightest of the <paramref name="faces"/> (one bit each) at the cube's corner a strip's vertex belongs to:
            /// a face's own vertices stand a little inside and carry that corner's whole value, so the two meet.</summary>
            public float At(int faces, Vector3 p)
            {
                float sky = 0f;
                for (int f = 0; f < 6; f++)
                {
                    int bit = 1 << f;
                    if ((faces & bit) == 0)
                    {
                        continue;
                    }

                    if ((_known & bit) == 0)
                    {
                        Learn(f, bit);
                    }

                    sky = Mathf.Max(sky, (_varies & bit) == 0 ? _own[f] : _corner[(f * 4) + CornerNear(CubeFaceFraction(f, p))]);
                }

                return sky;
            }

            /// <summary>The nearest corner of a face, in FaceQuad order: (0,0), (0,1), (1,1), (1,0).</summary>
            private static int CornerNear(Vector2 at) => at.x < 0.5f ? (at.y < 0.5f ? 0 : 1) : at.y < 0.5f ? 3 : 2;

            private void Learn(int f, int bit)
            {
                var dir = Faces[f];
                _known |= bit;
                _own[f] = _light.Skylight(_cell.X + dir.X, _cell.Y + dir.Y, _cell.Z + dir.Z);
                _varies |= _ao.FaceCornerSky(_corner, f * 4, _cell.X, _cell.Y, _cell.Z, f, _own[f]) ? bit : 0;
            }
        }

        [System.ThreadStatic] private static float[] _faceSkyScratch;

        /// <summary>The skylight of a cube face for its four vertices, with the face mode in the second channel.</summary>
        private static void AddFaceSky(List<Vector2> skyUv, MeshBuild build, bool opaque, int wx, int wy, int wz, int f, float sky, float mode)
        {
            var corners = _faceSkyScratch ??= new float[4];
            bool varies = opaque && build.SmoothLamp && build.Ao.FaceCornerSky(corners, 0, wx, wy, wz, f, sky);
            for (int i = 0; i < 4; i++)
            {
                skyUv.Add(new Vector2(varies ? corners[i] : sky, mode));
            }
        }
    }
}
