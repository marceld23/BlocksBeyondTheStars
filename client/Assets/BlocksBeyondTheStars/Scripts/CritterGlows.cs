// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The balls of lit air round the micro-fauna's lights on desktop Medium and High: all of them in one mesh and one draw, so a swarm of
    /// fireflies costs one more draw call and not one each. The light is the glow the plants and crystals have
    /// (<see cref="GlowHalos"/>, the ball in ParticleAlpha.shader): soft to its rim, and it ends at what stands in it.
    /// Without the player's soft particles there is no ball (it needs the depth of the scene); the lamp in the body shines all the same.
    /// </summary>
    internal static class CritterGlows
    {
        private const int Most = 160;      // more than the micro-fauna ever has alive
        private const float Farthest = 40f; // beyond the ring the critters live in

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
        };

        private static Vertex[] _corners;
        private static Mesh _mesh;
        private static Material _material;
        private static Vector3 _eye;
        private static int _count;

        /// <summary>0 at night and in a cave .. 1 in full daylight, which leaves next to nothing of a small light.</summary>
        public static float Day { get; private set; }

        /// <summary>A new frame.</summary>
        public static void Begin(Vector3 eye, bool underSky)
        {
            _eye = eye;
            _count = 0;
            Day = underSky ? Mathf.Clamp01(Shader.GetGlobalVector(LookIds.Day).x) : 0f;
        }

        /// <summary>One light at a place in the scene. <paramref name="air"/> is its colour in the air (linear).</summary>
        public static void Add(Vector3 at, Vector3 air, float radius, float strength, float heart)
        {
            float distance = Vector3.Distance(at, _eye);
            var seen = CritterLamp.From(distance, strength, heart);
            if (_count >= Most || distance > Farthest || seen.Strength < 0.01f)
            {
                return;
            }

            _corners ??= new Vertex[Most * 4];
            var colour = new Color(air.x, air.y, air.z, seen.Strength);
            for (int k = 0; k < 4; k++)
            {
                ref Vertex corner = ref _corners[(_count * 4) + k];
                corner.Position = at;
                corner.Colour = colour;
                corner.Ball = new Vector4(k == 1 || k == 2 ? 1f : 0f, k >= 2 ? 1f : 0f, radius, seen.Heart);
            }

            _count++;
        }

        /// <summary>Draws what the frame has collected.</summary>
        public static void Draw()
        {
            if (_count == 0 || LookProbe.GlowsOff || Shader.GetGlobalFloat(LookIds.SoftParticles) < 0.5f || !Ready())
            {
                return;
            }

            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            var bounds = new Bounds(_eye, Vector3.one * (2f * (Farthest + 2f)));
            _mesh.SetVertexBufferData(_corners, 0, 0, _count * 4, 0, quiet);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, _count * 6) { bounds = bounds, vertexCount = _count * 4 }, quiet);
            Graphics.RenderMesh(
                new RenderParams(_material)
                {
                    worldBounds = bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.Off,
                },
                _mesh, 0, Matrix4x4.identity);
        }

        private static bool Ready()
        {
            if (_material == null)
            {
                var shader = Shader.Find("BlocksBeyondTheStars/ParticleAlpha");
                if (shader == null)
                {
                    return false;
                }

                // After the water, like the glow of the plants.
                _material = new Material(shader) { name = "CritterGlows", mainTexture = FxKit.SoftDot, renderQueue = 3010, hideFlags = HideFlags.HideAndDontSave };
                _material.SetFloat("_KeepSharp", 0f);
                _material.SetFloat("_Glow", 2f);
                _material.SetFloat("_SrcBlend", (float)BlendMode.One);
                _material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }

            if (_mesh == null)
            {
                _mesh = NewMesh();
            }

            return true;
        }

        private static Mesh NewMesh()
        {
            var indices = new ushort[Most * 6];
            for (int q = 0; q < Most; q++)
            {
                int v = q * 4, i = q * 6;
                indices[i] = (ushort)v;
                indices[i + 1] = (ushort)(v + 1);
                indices[i + 2] = (ushort)(v + 2);
                indices[i + 3] = (ushort)v;
                indices[i + 4] = (ushort)(v + 2);
                indices[i + 5] = (ushort)(v + 3);
            }

            var mesh = new Mesh { name = "CritterGlows", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(Most * 4, Layout);
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length, MeshUpdateFlags.DontRecalculateBounds);
            return mesh;
        }

        private static class LookIds
        {
            public static readonly int Day = Shader.PropertyToID("_Sc_LookDay");
            public static readonly int SoftParticles = Shader.PropertyToID("_Sc_SoftParticles");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 Position;
            public Color Colour;
            public Vector4 Ball; // xy = which corner of the card, z = the ball's radius, w = the point of light in its middle
        }
    }
}
