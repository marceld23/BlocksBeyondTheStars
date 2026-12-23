// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Photo frames (#4584): a poster whose picture carries a frame style (<see cref="PhotoFrameStyles"/>) — the same picture,
    /// drawn a little smaller, behind four bars that lie inside its own cells, so framed photos fit side by side. The bars
    /// are primitive boxes on the lit prop material, one shared material per style; the same on every tier and in the browser.
    /// </summary>
    public sealed partial class PosterView
    {
        /// <summary>How far the bars stand out in front of the picture.</summary>
        private const float FrameBarProud = 0.035f;

        private static readonly Material[] _photoFrameMaterials = new Material[PhotoFrameStyles.Count];

        /// <summary>True for a picture that hangs in a frame.</summary>
        private static bool IsFramedPhoto(BlocksBeyondTheStars.Networking.Messages.NetPoster p)
            => p.Kind == PosterKinds.Picture && PhotoFrameStyles.IsFramed(p.Style);

        /// <summary>The frame's colour as it should look.</summary>
        internal static Color PhotoFrameColour(int style) => RgbColour(PhotoFrameStyles.Rgb(style));

        /// <summary>0xRRGGBB as a colour.</summary>
        internal static Color RgbColour(int rgb)
            => new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 255);

        /// <summary>Hangs the decoded picture (<see cref="Hung.Texture"/>) in its frame. The root sits in the middle of the
        /// picture, +Z into the wall.</summary>
        private void BuildFramedPhoto(Hung hung, Transform parent)
        {
            var p = hung.Poster;
            float w = p.W, h = p.H;
            const float rim = PhotoFrameStyles.Rim;
            hung.Go = NewFurnishingRoot(hung, parent, "PhotoFrame " + p.Id, p.Face);
            hung.Material = new Material(LitShader()) { mainTexture = hung.Texture };
            hung.Mesh = FrontQuad(w - (2f * rim), h - (2f * rim));
            hung.Go.AddComponent<MeshFilter>().sharedMesh = hung.Mesh;
            var renderer = hung.Go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = hung.Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var bars = LitMaterial(ref _photoFrameMaterials[p.Style - 1], PhotoFrameColour(p.Style));
            float depth = FrameBarProud + Lift, z = (Lift - FrameBarProud) * 0.5f; // from the wall to a little in front of the picture
            float x = (w - rim) * 0.5f, y = (h - rim) * 0.5f;
            var root = hung.Go.transform;
            AddBox(root, "Top", new Vector3(0f, y, z), new Vector3(w, rim, depth), bars);
            AddBox(root, "Bottom", new Vector3(0f, -y, z), new Vector3(w, rim, depth), bars);
            AddBox(root, "Left", new Vector3(-x, 0f, z), new Vector3(rim, h - (2f * rim), depth), bars);
            AddBox(root, "Right", new Vector3(x, 0f, z), new Vector3(rim, h - (2f * rim), depth), bars);
        }

        /// <summary>A picture quad around the origin that looks along −Z (toward the reader of a furnishing root).</summary>
        private static Mesh FrontQuad(float w, float h)
        {
            float x = w * 0.5f, y = h * 0.5f;
            var mesh = new Mesh { name = "PhotoQuad" };
            mesh.vertices = new[] { new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f), new Vector3(-x, y, 0f), new Vector3(x, y, 0f) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
