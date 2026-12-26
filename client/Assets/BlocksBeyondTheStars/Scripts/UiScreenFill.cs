// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The dim or backdrop behind a menu, on a screen of any shape. A menu canvas is 1920×1080 units only on a 16:9 screen: on 16:10 it
    /// is 1920×1200, on 3:2 1920×1280, on 21:9 2520×1080 (<see cref="UiKit.CreateCanvas"/>). A backdrop built as 1920×1080 left a
    /// strip along the bottom or the right undimmed, as if a filter were missing there, and clicks went through it.
    /// <para>The rect stays the 1920×1080 stage, so what is laid out on it keeps its coordinates; only the drawn quad and the area that
    /// catches clicks reach beyond it, further than any screen does.</para>
    /// </summary>
    public sealed class UiScreenFill : Image
    {
        /// <summary>How far the fill reaches beyond its rect on every side, in canvas units: twice the stage's width.</summary>
        public const float Reach = 3840f;

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastPadding = new Vector4(-Reach, -Reach, -Reach, -Reach); // negative = larger
        }

        protected override void OnPopulateMesh(VertexHelper toFill)
        {
            toFill.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector4 uv = overrideSprite != null ? UnityEngine.Sprites.DataUtility.GetOuterUV(overrideSprite) : new Vector4(0f, 0f, 1f, 1f);
            var middle = new Vector2((uv.x + uv.z) * 0.5f, (uv.y + uv.w) * 0.5f); // one flat colour
            Color32 tint = color;
            toFill.AddVert(new Vector3(rect.xMin - Reach, rect.yMin - Reach), tint, middle);
            toFill.AddVert(new Vector3(rect.xMin - Reach, rect.yMax + Reach), tint, middle);
            toFill.AddVert(new Vector3(rect.xMax + Reach, rect.yMax + Reach), tint, middle);
            toFill.AddVert(new Vector3(rect.xMax + Reach, rect.yMin - Reach), tint, middle);
            toFill.AddTriangle(0, 1, 2);
            toFill.AddTriangle(2, 3, 0);
        }
    }
}
