// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Aquaris;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The look every stone of the Aquaris shares (#4924, #4929, #4930): one texture with the ruins' stone and its signs in red
    /// (<see cref="GlyphStoneTile"/>), and white <c>LitColor</c> materials on it whose <c>_Glow</c> lights the signs alone. No shader and
    /// no keyword of its own. A texture pack that paints <c>glyph_stone</c> repaints the texture in place.
    /// </summary>
    public static class GlyphStones
    {
        /// <summary>The cut edges of a stone where there is room for them (a share of its thinnest side).</summary>
        public const float RoundCut = 0.18f;

        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly Color32 PlainStone = new Color32(150, 141, 126, 255);

        private static Texture2D _texture;
        private static Shader _shader;
        private static bool _subscribed;

        /// <summary>Whether stones have cut edges here: a desktop from Medium up. Everywhere else they are plain boxes.</summary>
        public static bool Rounded => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>The <see cref="StoneMesh"/> cut for this client.</summary>
        public static float Cut => Rounded ? RoundCut : 0f;

        /// <summary>The stones' texture, shared by all of them.</summary>
        public static Texture2D Texture
        {
            get
            {
                if (_texture == null)
                {
                    _texture = NewTexture("GlyphStones", GlyphStoneTile.Size, TextureWrapMode.Repeat);
                    Paint();
                }

                if (!_subscribed)
                {
                    _subscribed = true;
                    GameTextures.Changed += OnTexturesChanged;
                }

                return _texture;
            }
        }

        /// <summary>A new material of the stones with their signs at <paramref name="glow"/>. Whoever asks for it destroys it.</summary>
        public static Material NewMaterial(float glow) => NewLit("GlyphStone", Texture, glow);

        /// <summary>A new white material on <paramref name="texture"/>, whose texels with alpha 0 shine at <paramref name="glow"/>.</summary>
        public static Material NewLit(string name, Texture2D texture, float glow)
        {
            if (_shader == null)
            {
                _shader = Shader.Find("BlocksBeyondTheStars/LitColor") ?? Shader.Find("Unlit/Texture"); // always in the build
            }

            var mat = new Material(_shader) { name = name, color = Color.white, mainTexture = texture };
            if (mat.HasProperty(GlowId))
            {
                mat.SetFloat("_Floor", 0.5f); // the stones hang in dark halls: none sinks to a black shape
                mat.SetFloat("_Fill", 0.3f);
                mat.SetFloat(GlowId, glow);
            }

            return mat;
        }

        /// <summary>Sets how bright the signs of <paramref name="material"/> are.</summary>
        public static void SetGlow(Material material, float glow)
        {
            if (material != null)
            {
                material.SetFloat(GlowId, glow);
            }
        }

        /// <summary>The same for one renderer out of many on a shared material.</summary>
        public static void SetGlow(Renderer renderer, float glow)
        {
            var block = FxKit.Block;
            block.Clear();
            block.SetFloat(GlowId, glow);
            renderer.SetPropertyBlock(block);
        }

        /// <summary>A small empty picture, hard-edged like every texture of the game.</summary>
        public static Texture2D NewTexture(string name, int size, TextureWrapMode wrap)
            => new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = wrap, filterMode = FilterMode.Point };

        /// <summary>The mesh of <paramref name="stones"/>. Whoever asks for it destroys it.</summary>
        public static Mesh ToMesh(StoneMesh stones, string name)
        {
            int n = stones.Positions.Count;
            var at = new Vector3[n];
            var normals = new Vector3[n];
            var uvs = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                at[i] = ToUnity(stones.Positions[i]);
                normals[i] = ToUnity(stones.Normals[i]);
                uvs[i] = new Vector2(stones.Uvs[i].X, stones.Uvs[i].Y);
            }

            var triangles = new int[stones.Triangles.Count];
            for (int i = 0; i < triangles.Length; i++)
            {
                triangles[i] = stones.Triangles[i];
            }

            var mesh = new Mesh { name = name, vertices = at, normals = normals, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A child of <paramref name="parent"/> that draws <paramref name="mesh"/>.</summary>
        public static MeshRenderer Part(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        public static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        public static Quaternion ToUnity(System.Numerics.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);

        private static void OnTexturesChanged(IReadOnlyCollection<string> keys)
        {
            if (_texture == null)
            {
                return;
            }

            bool ours = keys == null || keys.Count == 0;
            foreach (string key in keys ?? Array.Empty<string>())
            {
                ours |= key == GlyphStoneTile.SourceKey;
            }

            if (ours)
            {
                Paint();
            }
        }

        private static void Paint()
        {
            byte[] pixels = GlyphStoneTile.Paint(GameTextures.TileBytes(GlyphStoneTile.SourceKey));
            if (pixels != null)
            {
                _texture.LoadRawTextureData(pixels);
            }
            else
            {
                var plain = new Color32[GlyphStoneTile.Size * GlyphStoneTile.Size];
                Array.Fill(plain, PlainStone);
                _texture.SetPixels32(plain);
            }

            _texture.Apply();
        }
    }
}
