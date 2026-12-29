// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One kind of ground drawn over the planet's picture (#4799), as plain geometry from <see cref="MapGround"/>: a dark veil where
    /// nobody has looked yet, or a light haze with a pattern of dots where the player has only flown. The dots keep their size at
    /// every zoom, so the two read apart without their colours. The veil also draws the edge of the ground the player has been to.
    /// </summary>
    public sealed class PlanetMapFog : MaskableGraphic
    {
        private const int Tile = 16;
        private const float LineWidth = 2f;

        private static readonly Color32 VeilCol = new Color32(4, 9, 20, 222);
        private static readonly Color32 HazeCol = new Color32(255, 255, 255, 255);
        private static readonly Color32 LineCol = new Color32(150, 215, 255, 190);

        private MapGroundKind _kind;
        private Texture2D _dots;
        private Vector2 _shift;
        private IReadOnlyList<MapGroundRect> _cover = System.Array.Empty<MapGroundRect>();
        private IReadOnlyList<MapGroundRect> _borders = System.Array.Empty<MapGroundRect>();

        public override Texture mainTexture => _dots != null ? _dots : s_WhiteTexture;

        /// <summary>A layer for <paramref name="kind"/> that fills <paramref name="parent"/>.</summary>
        public static PlanetMapFog Create(Transform parent, MapGroundKind kind)
        {
            var go = new GameObject("Fog_" + kind, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var fog = go.AddComponent<PlanetMapFog>();
            fog._kind = kind;
            fog.raycastTarget = false;
            if (kind == MapGroundKind.SeenFromAir)
            {
                fog._dots = Dots();
            }

            return fog;
        }

        /// <summary>Shows what <see cref="MapGround.Cover"/> and <see cref="MapGround.Borders"/> found. <paramref name="shift"/> is
        /// how far the world has moved under the window, in the layer's units: the dots lie on the ground, not on the screen.</summary>
        public void Show(IReadOnlyList<MapGroundRect> cover, IReadOnlyList<MapGroundRect> borders, Vector2 shift)
        {
            _cover = cover;
            _borders = borders;
            _shift = new Vector2(Mathf.Repeat(shift.x / Tile, 1f), Mathf.Repeat(shift.y / Tile, 1f));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            foreach (var r in _cover)
            {
                if (r.Kind == _kind)
                {
                    Quad(vh, rect, At(rect, r.U0, r.V0), At(rect, r.U1, r.V1), _dots != null ? HazeCol : VeilCol);
                }
            }

            if (_dots != null)
            {
                return;
            }

            const float half = LineWidth * 0.5f;
            foreach (var l in _borders)
            {
                Quad(vh, rect, At(rect, l.U0, l.V0) - new Vector2(half, half), At(rect, l.U1, l.V1) + new Vector2(half, half), LineCol);
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_dots != null)
            {
                Destroy(_dots);
                _dots = null;
            }
        }

        private static Vector2 At(Rect rect, float u, float v) => new Vector2(rect.xMin + (u * rect.width), rect.yMin + (v * rect.height));

        private void Quad(VertexHelper vh, Rect rect, Vector2 low, Vector2 high, Color32 tint)
        {
            int at = vh.currentVertCount;
            Vector2 Uv(float x, float y) => new Vector2(((x - rect.xMin) / Tile) + _shift.x, ((y - rect.yMin) / Tile) + _shift.y);
            vh.AddVert(new Vector3(low.x, low.y), tint, Uv(low.x, low.y));
            vh.AddVert(new Vector3(low.x, high.y), tint, Uv(low.x, high.y));
            vh.AddVert(new Vector3(high.x, high.y), tint, Uv(high.x, high.y));
            vh.AddVert(new Vector3(high.x, low.y), tint, Uv(high.x, low.y));
            vh.AddTriangle(at, at + 1, at + 2);
            vh.AddTriangle(at + 2, at + 3, at);
        }

        /// <summary>The haze: a faint light with two staggered dots a tile.</summary>
        private static Texture2D Dots()
        {
            var tex = new Texture2D(Tile, Tile, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = "PlanetMapHaze",
            };
            var px = new Color32[Tile * Tile];
            for (int i = 0; i < px.Length; i++)
            {
                int x = i % Tile, y = i / Tile;
                bool dot = InDot(x - 3, y - 3) || InDot(x - 11, y - 11);
                px[i] = dot ? new Color32(235, 247, 255, 175) : new Color32(175, 205, 235, 46);
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static bool InDot(int dx, int dy) => (dx * dx) + (dy * dy) <= 2;
    }
}
