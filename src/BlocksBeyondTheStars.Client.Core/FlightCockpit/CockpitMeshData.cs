// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.FlightCockpit
{
    /// <summary>What a part of the cockpit is (<see cref="CockpitLayout"/>).</summary>
    public enum CockpitPartKind
    {
        Strut,
        Gusset,
        UpperFrame,
        Coaming,
        SidePanel,
        Console,
        Bezel,
        Button,
        Lamp,
    }

    /// <summary>One part: a run of flat faces in a <see cref="CockpitMeshData"/>.</summary>
    public readonly struct CockpitPart
    {
        public CockpitPart(CockpitPartKind kind, int firstFace, int faceCount)
        {
            Kind = kind;
            FirstFace = firstFace;
            FaceCount = faceCount;
        }

        public CockpitPartKind Kind { get; }

        public int FirstFace { get; }

        public int FaceCount { get; }
    }

    /// <summary>One flat face of four corners: its normal, its colour and whether it glows (a glowing face takes no light).</summary>
    public readonly struct CockpitFace
    {
        public CockpitFace(Vector3 normal, int rgb, bool glows)
        {
            Normal = normal;
            Rgb = rgb;
            Glows = glows;
        }

        public Vector3 Normal { get; }

        public int Rgb { get; }

        public bool Glows { get; }
    }

    /// <summary>
    /// The cockpit's mesh as plain numbers: four corners per flat face, clockwise from outside (Unity's front side). Eye
    /// space: x right, y up, z ahead, the eye in the origin — with x and y for a view whose half height is 1 at depth 1.
    /// The view stretches x and y by the tangent of half its field of view, so one mesh fits every field of view.
    /// </summary>
    public sealed class CockpitMeshData
    {
        /// <summary>Faces turned away from the eye by more than this (cosine) are never seen and are left out.</summary>
        private const float AwayFromEye = -0.2f;

        private readonly Vector3[] _box = new Vector3[8];

        public List<Vector3> Vertices { get; } = new List<Vector3>();

        public List<CockpitFace> Faces { get; } = new List<CockpitFace>();

        public List<CockpitPart> Parts { get; } = new List<CockpitPart>();

        /// <summary>The place at (<paramref name="hx"/>, <paramref name="v"/>) of the picture — both in half picture heights
        /// from the middle — at depth <paramref name="z"/>.</summary>
        public static Vector3 At(float hx, float v, float z) => new Vector3(hx * z, v * z, z);

        /// <summary>Adds a box with six free sides. <paramref name="near"/> and <paramref name="far"/> hold four corners each
        /// in the same order round the box; the near side gets <paramref name="rgb"/>, the others <paramref name="sideRgb"/>.</summary>
        public void Box(CockpitPartKind kind, IReadOnlyList<Vector3> near, IReadOnlyList<Vector3> far, int rgb, int sideRgb, bool glows = false)
        {
            var centre = Vector3.Zero;
            for (int i = 0; i < 4; i++)
            {
                _box[i] = near[i];
                _box[i + 4] = far[i];
                centre += near[i] + far[i];
            }

            centre /= 8f;
            int first = Faces.Count;
            Face(0, 1, 2, 3, centre, rgb, glows);
            Face(4, 5, 6, 7, centre, sideRgb, glows);
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                Face(i, next, next + 4, i + 4, centre, sideRgb, glows);
            }

            Parts.Add(new CockpitPart(kind, first, Faces.Count - first));
        }

        private void Face(int a, int b, int c, int d, Vector3 centre, int rgb, bool glows)
        {
            Vector3 pa = _box[a], pb = _box[b], pc = _box[c], pd = _box[d];
            var middle = (pa + pb + pc + pd) / 4f;
            var normal = Vector3.Cross(pc - pa, pd - pb);
            if (normal.LengthSquared() < 1e-12f)
            {
                return;
            }

            normal = Vector3.Normalize(normal);
            bool turned = Vector3.Dot(normal, middle - centre) < 0f;
            if (turned)
            {
                normal = -normal;
            }

            if (Vector3.Dot(normal, Vector3.Normalize(-middle)) < AwayFromEye)
            {
                return;
            }

            Vertices.Add(pa);
            Vertices.Add(turned ? pd : pb);
            Vertices.Add(pc);
            Vertices.Add(turned ? pb : pd);
            Faces.Add(new CockpitFace(normal, rgb, glows));
        }
    }
}
