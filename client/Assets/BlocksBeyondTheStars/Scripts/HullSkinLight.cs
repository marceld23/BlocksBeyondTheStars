// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Vec = System.Numerics.Vector3;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The light of <see cref="HullLight"/> on a big hull: in the colours of its far skin, where every vertex is lit by the hull's own form
    /// and a narrow strip shines on every wall that ends against the star, and as globals for its blocks near by. For the presets
    /// <see cref="SpaceLook"/> draws for; the others keep the plain skin (<c>SpaceView.HullLod.cs</c>) and the plain blocks. The skin
    /// is built once per hull and drawn like the plain one.
    /// </summary>
    internal static class HullSkinLight
    {
        /// <summary>A strip lies this far over its wall, in blocks: seen from afar still in front of it.</summary>
        private const float StripLift = 0.06f;

        /// <summary>No colour of the skin goes over this: a painted mark in full light is bright, not a lamp.</summary>
        private const float Brightest = 1.3f;

        /// <summary>One hull's blocks have the light at a time; it goes from one to the next in twice this many seconds.</summary>
        private const float HandOver = 0.4f;

        private static readonly int BlocksId = Shader.PropertyToID("_Sc_HullLight"); // the slots: FxCommon.hlsl
        private static readonly Vector4[] Slots = new Vector4[11];
        private static string _lit; // the hull whose blocks have the light
        private static float _amount;

        /// <summary>Once per frame in flight: the light on the blocks of the big hull nearest to the ship. <paramref name="middle"/> is in
        /// <paramref name="scene"/>'s frame, like the ways of <paramref name="light"/>; without an <paramref name="id"/> no hull is near.</summary>
        public static void OnBlocks(string id, HullLight light, Transform scene, Vector3 middle, Vector3 half)
        {
            if (_lit != id)
            {
                if (_amount > 0f)
                {
                    Publish(Mathf.MoveTowards(_amount, 0f, Time.deltaTime / HandOver));
                    return;
                }

                _lit = id;
            }

            if (id == null)
            {
                return;
            }

            float reach = light.Reach(new Vec(half.x, half.y, half.z));
            Slots[0] = scene.TransformPoint(middle);
            Slots[1] = new Vector4(1f / half.x, 1f / half.y, 1f / half.z, HullLight.Round);
            Slots[2] = Way(scene, light.ToStar, 1f / reach);
            Slots[3] = Way(scene, light.ToGas, 0f);
            Slots[4] = Way(scene, light.ToWorld, 0f);
            Slots[5] = ToUnity(light.Haze);
            Slots[6] = ToUnity(light.Gas);
            Slots[7] = ToUnity(light.World);
            Slots[8] = ToUnity(HullLight.Rest);
            Slots[9] = ToUnity(HullLight.FarEnd);
            Slots[10] = ToUnity(HullLight.NearEnd);
            Publish(Mathf.MoveTowards(_amount, 1f, Time.deltaTime / HandOver));
        }

        /// <summary>The flight is over, or the preset no longer draws this light.</summary>
        public static void Leave()
        {
            _lit = null;
            if (_amount > 0f)
            {
                Publish(0f);
            }
        }

        private static void Publish(float amount)
        {
            _amount = amount;
            Slots[0].w = amount;
            Shader.SetGlobalVectorArray(BlocksId, Slots);
        }

        private static Vector4 Way(Transform scene, Vec way, float w)
        {
            Vector4 at = scene.TransformDirection(ToUnity(way));
            at.w = w;
            return at;
        }

        /// <summary>The skin of <paramref name="hull"/> in the linear colours of <paramref name="palette"/>, one per kind of block.</summary>
        public static Mesh Build(HullSilhouette hull, string id, Color[] palette, HullLight light)
        {
            var geo = hull.Mesh;
            var form = hull.Form;
            int n = geo.VertexCount, room = n + (form.Edges.Count * 4);
            var positions = new List<Vector3>(room);
            var normals = new List<Vector3>(room);
            var colors = new List<Color>(room); // not Color32: its few steps showed as bands in the shade
            var triangles = new List<int>(geo.Triangles);
            var size = new Vector3(hull.Model.Width, hull.Model.Height, hull.Model.Length) * hull.Step;
            var half = new Vec(size.x, size.y, size.z) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vec at = Read(geo.Positions, i), face = Read(geo.Normals, i);
                positions.Add(ToUnity(at));
                normals.Add(ToUnity(face));
                colors.Add(Lit(BlockOf(palette, geo.Palette[i]), light.On(face, form.Bulge[i], form.Open[i], at - half, half)));
            }

            foreach (var edge in form.Edges)
            {
                Vec face = Read(geo.Normals, edge.From);
                Vec from = light.AtEdge(face, edge.Over, form.Open[edge.From]), to = light.AtEdge(face, edge.Over, form.Open[edge.To]);
                if (from.X + to.X > 0.05f)
                {
                    Color block = BlockOf(palette, geo.Palette[edge.From]);
                    AddStrip(edge, HullLight.RimWidth / hull.Step, Lit(block, from), Lit(block, to), positions, normals, colors, triangles);
                }
            }

            var mesh = new Mesh { name = "HullSkin " + id, indexFormat = positions.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, calculateBounds: false);
            mesh.bounds = new Bounds(size * 0.5f, size + (Vector3.one * (StripLift * 2f)));
            return mesh;
        }

        /// <summary>A strip along one free edge: the edge's own light on top at the outside, the wall's light at the inside, so that it
        /// fades into the wall.</summary>
        private static void AddStrip(HullForm.Edge edge, float share, Color from, Color to, List<Vector3> positions,
            List<Vector3> normals, List<Color> colors, List<int> triangles)
        {
            int first = positions.Count;
            Vector3 face = normals[edge.From], lift = face * StripLift;
            positions.Add(positions[edge.From] + lift);
            positions.Add(positions[edge.To] + lift);
            positions.Add(Vector3.Lerp(positions[edge.To], positions[edge.InnerTo], share) + lift);
            positions.Add(Vector3.Lerp(positions[edge.From], positions[edge.InnerFrom], share) + lift);
            colors.Add(Capped(colors[edge.From] + from));
            colors.Add(Capped(colors[edge.To] + to));
            colors.Add(Color.Lerp(colors[edge.To], colors[edge.InnerTo], share));
            colors.Add(Color.Lerp(colors[edge.From], colors[edge.InnerFrom], share));
            for (int i = 0; i < 4; i++)
            {
                normals.Add(face);
            }

            foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 })
            {
                triangles.Add(first + corner);
            }
        }

        private static Color BlockOf(Color[] palette, byte cell)
            => cell >= 1 && cell <= palette.Length ? palette[cell - 1] : new Color(0.17f, 0.16f, 0.15f);

        private static Color Lit(Color block, Vec light) => Capped(new Color(block.r * light.X, block.g * light.Y, block.b * light.Z));

        private static Color Capped(Color c)
        {
            float over = Mathf.Max(1f, c.maxColorComponent / Brightest);
            return new Color(c.r / over, c.g / over, c.b / over, 1f);
        }

        private static Vec Read(float[] values, int vertex) => new Vec(values[vertex * 3], values[(vertex * 3) + 1], values[(vertex * 3) + 2]);

        private static Vector3 ToUnity(Vec v) => new Vector3(v.X, v.Y, v.Z);
    }
}
