// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One kind of "Kleinstlebewesen" (micro-fauna) as the Unity side draws it: the Unity-free <see cref="CritterSpec"/>
    /// (Client.Core's <see cref="MicroFaunaKinds"/> — motion, hours, size, body build) plus its palette as colours. Defined
    /// entirely client-side (no server/netcode) — the world VFX views own these the same way
    /// <see cref="AmbientParticles"/> owns drifting dust. They never attack and aren't synced between players.
    /// </summary>
    public sealed class CritterKind
    {
        public readonly CritterSpec Spec;
        public readonly string Key;
        public readonly int Tile;             // index into the micro-fauna atlas grid
        public readonly CritterMotion Motion;
        public readonly CritterTime Time;
        public readonly bool Glow;            // a sprite kind is drawn additively; a body carries the glow in its colours
        public readonly float Size;           // world-space half-extent of the critter (~0.06..0.30)
        public readonly float Speed;          // cruise speed, blocks/s
        public readonly bool Groups;          // tends to appear in swarms / schools rather than singly
        public readonly CritterBuild Build;   // the body it is drawn as; None = a light that stays a sprite
        public readonly Color[] Palette;      // per-instance tint is chosen from here

        public CritterKind(CritterSpec spec)
        {
            Spec = spec;
            Key = spec.Key;
            Tile = spec.Tile;
            Motion = spec.Motion;
            Time = spec.Time;
            Glow = spec.Glow;
            Size = spec.Size;
            Speed = spec.Speed;
            Groups = spec.Groups;
            Build = spec.Build;
            Palette = new Color[spec.Palette.Count];
            for (int i = 0; i < Palette.Length; i++)
            {
                Palette[i] = MicroFauna.Rgb(spec.Palette[i]);
            }
        }
    }

    /// <summary>
    /// The micro-fauna kinds for the Unity side — one <see cref="CritterKind"/> per <see cref="MicroFaunaKinds.All"/> entry, in
    /// the same order, so the rosters' indices (<see cref="MicroFaunaRules"/>, <see cref="MicroFaunaWater"/>) index this array
    /// too. The rules themselves (which kinds live where, the column probes) are in Client.Core since #4150, where the
    /// headless tests pin them.
    /// </summary>
    public static class MicroFauna
    {
        public static readonly CritterKind[] Kinds = BuildKinds();

        private static CritterKind[] BuildKinds()
        {
            var kinds = new CritterKind[MicroFaunaKinds.All.Count];
            for (int i = 0; i < kinds.Length; i++)
            {
                kinds[i] = new CritterKind(MicroFaunaKinds.All[i]);
            }

            return kinds;
        }

        /// <summary>Deterministic FNV-1a string hash for per-planet cosmetic seeds. Never use
        /// <see cref="string.GetHashCode"/> here — it differs between runtimes/runs.</summary>
        public static int StableHash(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                for (int i = 0; i < (s?.Length ?? 0); i++) h = (h ^ s[i]) * 16777619;
                return h;
            }
        }

        /// <summary>An sRGB-authored 0xRRGGBB as an opaque colour.</summary>
        public static Color Rgb(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }

    /// <summary>
    /// Builds the single micro-fauna sprite atlas (one texture → one draw material, so the sprite kinds batch cheaply).
    /// Prefers generated sprites bundled as <c>Resources/textures/microfauna_&lt;key&gt;.bytes</c> (raw 64×64 RGBA32 with
    /// alpha, decoded via <see cref="Texture2D.LoadRawTextureData(byte[])"/> like the block atlas), and falls back to a
    /// procedurally-painted little silhouette per kind so the system works without any art. Most kinds are drawn as bodies
    /// (<see cref="CritterBodies"/>) and show their tile only if the body shader is missing from a build — the kinds added by
    /// #4148/#4149 have no bundled sprite for that reason. Mirrors <see cref="BlockTextureAtlas"/>'s asset-or-procedural
    /// approach.
    /// </summary>
    public static class MicroFaunaAtlas
    {
        public const int Tile = 64;
        public const int Cols = MicroFaunaKinds.AtlasColumns;
        public const int Rows = MicroFaunaKinds.AtlasRows; // #4150: 8 × 8 = 64 tile slots ≥ Kinds.Length (it was 6 × 5)

        private static Texture2D _tex;

        public static Texture2D Texture => _tex != null ? _tex : (_tex = Build());

        /// <summary>UV rect (in 0..1) of a kind's tile in the atlas, for baking into its billboard quad.</summary>
        public static Rect UvRect(int tile)
        {
            int cx = tile % Cols, cy = tile / Cols;
            float w = 1f / Cols, h = 1f / Rows;
            return new Rect(cx * w, cy * h, w, h);
        }

        private static Texture2D Build()
        {
            var tex = new Texture2D(Cols * Tile, Rows * Tile, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "MicroFaunaAtlas",
            };

            // Transparent background everywhere first.
            var clear = new Color[tex.width * tex.height];
            tex.SetPixels(clear);

            foreach (var k in MicroFauna.Kinds)
            {
                int ox = (k.Tile % Cols) * Tile, oy = (k.Tile / Cols) * Tile;
                if (!TryBlitAsset(k.Key, tex, ox, oy))
                {
                    PaintFallback(k, tex, ox, oy);
                }
            }

            tex.Apply();
            return tex;
        }

        private static bool TryBlitAsset(string key, Texture2D dst, int ox, int oy)
        {
            // The winning layer of the texture source (#1952): world texture, local pack, or the bundled sprite.
            byte[] raw = GameTextures.TileBytes("microfauna_" + key);
            if (raw == null || raw.Length != Tile * Tile * 4)
            {
                return false;
            }

            var src = new Texture2D(Tile, Tile, TextureFormat.RGBA32, false);
            src.LoadRawTextureData(raw);
            src.Apply();
            dst.SetPixels(ox, oy, Tile, Tile, src.GetPixels());
            Object.Destroy(src);
            return true;
        }

        /// <summary>A simple recognisable silhouette on a transparent tile when no sprite is bundled: a body
        /// blob, plus wings for flyers, a tail for swimmers, or a soft radial glow for the glowing kinds.</summary>
        private static void PaintFallback(CritterKind k, Texture2D dst, int ox, int oy)
        {
            const float c = (Tile - 1) * 0.5f;
            for (int y = 0; y < Tile; y++)
            for (int x = 0; x < Tile; x++)
            {
                float a = FallbackAlpha(k, (x - c) / c, (y - c) / c);
                if (a > 0.001f)
                {
                    dst.SetPixel(ox + x, oy + y, new Color(1f, 1f, 1f, a)); // white: tinted per instance via the vertex colour
                }
            }
        }

        /// <summary>The fallback silhouette's coverage at a point of the tile (-1..1 on both axes).</summary>
        private static float FallbackAlpha(CritterKind k, float dx, float dy)
        {
            if (k.Glow && k.Build == CritterBuild.None)
            {
                // Soft round glow that fades to the rim (additive at render time).
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                return Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
            }

            switch (k.Motion)
            {
                case CritterMotion.Fly:
                {
                    // Slim central body + two rounded wings.
                    float bodyShape = (dx * dx) / 0.05f + (dy * dy) / 0.5f;     // vertical capsule
                    float wL = ((dx + 0.42f) * (dx + 0.42f)) / 0.10f + (dy * dy) / 0.22f;
                    float wR = ((dx - 0.42f) * (dx - 0.42f)) / 0.10f + (dy * dy) / 0.22f;
                    return bodyShape < 1f ? 1f : (wL < 1f || wR < 1f ? 0.9f : 0f);
                }

                case CritterMotion.Swim:
                {
                    // Teardrop body + a small tail fin to the left.
                    float bodyShape = (dx * dx) / 0.34f + (dy * dy) / 0.16f;
                    float tail = ((dx + 0.55f) * (dx + 0.55f)) / 0.05f + (dy * dy) / 0.05f;
                    return bodyShape < 1f || tail < 1f ? 1f : 0f;
                }

                case CritterMotion.Drift:
                case CritterMotion.Pulse:
                {
                    // Round balloon dome up top + a few thin dangling tendrils below.
                    float dome = (dx * dx) / 0.22f + ((dy - 0.25f) * (dy - 0.25f)) / 0.22f;
                    if (dome < 1f && dy > 0.05f) return 1f;
                    bool thread = Mathf.Abs(dx) < 0.035f || Mathf.Abs(dx + 0.22f) < 0.035f || Mathf.Abs(dx - 0.22f) < 0.035f;
                    return dy <= 0.1f && dy > -0.75f && thread ? 0.85f : 0f;
                }

                default:
                {
                    // Crawl, Hop, Skate, BedCrawl, Cling: a horizontal oval body.
                    float bodyShape = (dx * dx) / 0.4f + (dy * dy) / 0.14f;
                    return bodyShape < 1f ? 1f : 0f;
                }
            }
        }
    }
}
