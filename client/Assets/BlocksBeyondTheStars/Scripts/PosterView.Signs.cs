// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Wooden signs (#4249): a plank board with the player's text, flat against the wall it hangs on or on a post on top of
    /// the block it stands on. Built from three primitive boxes and a <see cref="TextMesh"/> (the world-text material the
    /// station boards use, <see cref="WorldTextMaterial"/>) — no collider, no new shader, the same on every graphics tier and
    /// in the browser. The board's plank texture is drawn in code once (<see cref="BoardMaterial"/>), so a sign costs no
    /// download. The root sits at the bottom centre of the sign's cell with its +Z pointing away from the reader, so the text
    /// faces whoever stands in front of it; world signs follow the player round the seam like the posters.
    /// A sign of a holo style (#4258) is built by <c>PosterView.HoloSigns.cs</c> instead.
    /// </summary>
    public sealed partial class PosterView
    {
        /// <summary>The board: width, height and thickness in blocks, and where its middle sits up the cell.</summary>
        private const float BoardW = 0.9f, BoardH = 0.56f, BoardD = 0.06f, WallBoardMid = 0.5f, StandBoardMid = 0.7f;

        /// <summary>The post of a standing sign.</summary>
        private const float PostW = 0.1f;

        /// <summary>The text area inside the board's frame.</summary>
        private const float TextW = 0.78f, TextH = 0.44f;

        /// <summary>The largest and smallest character size the text is scaled between (TextMesh units).</summary>
        private const float MaxCharSize = 0.034f, MinCharSize = 0.004f;

        private const int SignFontSize = 64;

        /// <summary>The ink on wood as it should look (sRGB): almost black with a trace of brown. A TextMesh's colour goes
        /// into the mesh as it is, so the sign converts it for the Linear pipeline (<see cref="ShaderColor.Srgb"/>). Before,
        /// a dark brown went in unconverted and came out nearly as light as the board's darker plank.</summary>
        private static readonly Color SignTextColour = new Color(0.08f, 0.05f, 0.03f, 1f);
        private static readonly Color PostColour = new Color(0.36f, 0.24f, 0.13f, 1f);

        private static Material _boardMaterial, _postMaterial;

        /// <summary>The bottom centre of the sign's cell, in its frame's cells.</summary>
        private static Vector3 SignCornerOf(NetPoster p)
        {
            var cell = SignFormat.Front(new BlocksBeyondTheStars.Shared.Geometry.Vector3i(p.X, p.Y, p.Z), p.Face);
            return new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f);
        }

        /// <summary>Builds one sign under <paramref name="parent"/> (false for a shape the server never sends).</summary>
        private bool BuildSign(Hung hung, Transform parent)
        {
            var p = hung.Poster;
            int facing = SignFormat.Facing(p.Face, p.Dir);
            if (!SignFormat.IsSignFace(p.Face) || !PosterFormat.IsWallFace(facing))
            {
                return false;
            }

            hung.Go = new GameObject("Sign " + p.Id);
            hung.Go.transform.SetParent(parent, false);
            if (hung.Frame.Length > 0)
            {
                hung.Go.transform.localPosition = hung.Corner;
            }
            else
            {
                hung.Go.transform.position = Game.ScenePos(hung.Corner.x, hung.Corner.y, hung.Corner.z);
            }

            var n = PosterGeometry.Normal(facing);
            hung.Go.transform.localRotation = Quaternion.LookRotation(new Vector3(-n.X, 0f, -n.Z), Vector3.up);

            bool standing = SignFormat.IsStanding(p.Face);
            float mid = standing ? StandBoardMid : WallBoardMid;
            float boardZ = standing ? 0f : 0.5f - (BoardD * 0.5f); // a hung board lies against the wall (+Z = into it)
            if (SignStyles.IsHolo(p.Style))
            {
                // #4258: the same board in light — a dark plate, a glowing frame and text, a projector instead of the post.
                BuildHoloSign(hung.Go.transform, p, standing, mid, boardZ);
                return true;
            }

            AddBox(hung.Go.transform, "Board", new Vector3(0f, mid, boardZ), new Vector3(BoardW, BoardH, BoardD), BoardMaterial());
            if (standing)
            {
                float postH = mid - (BoardH * 0.5f) + 0.02f;
                AddBox(hung.Go.transform, "Post", new Vector3(0f, postH * 0.5f, 0f), new Vector3(PostW, postH, PostW), PostMaterial());
            }

            var textAt = new Vector3(0f, mid, boardZ - (BoardD * 0.5f) - 0.004f);
            AddSignText(hung.Go.transform, p.Text, textAt, ShaderColor.Srgb(SignTextColour));
            return true;
        }

        private static void AddBox(Transform parent, string name, Vector3 at, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            if (box.TryGetComponent<Collider>(out var col))
            {
                Destroy(col); // a sign is no block: nothing collides with it, the aim finds it by its cell
            }

            box.transform.SetParent(parent, false);
            box.transform.localPosition = at;
            box.transform.localScale = size;
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The text, broken into the board's lines (<see cref="SignFormat.Wrap"/>) and scaled so the longest line and
        /// all lines together fit the board — a short word is big, sixty letters still fit. <paramref name="colour"/> is the
        /// ink as the mesh takes it: almost black on wood (converted by the caller), the glow colour on a holo sign (#4258;
        /// the world-text material is unlit, so it shines).</summary>
        private static void AddSignText(Transform parent, string text, Vector3 at, Color colour)
            => AddBoardText(parent, SignFormat.Wrap(text), at, colour, new Vector2(TextW, TextH), MinCharSize, MaxCharSize);

        /// <summary>Lines of world text centred at <paramref name="at"/>, scaled between the two character sizes so they fill
        /// <paramref name="area"/> — a sign's board, or a pinboard's note (#4585).</summary>
        private static void AddBoardText(Transform parent, System.Collections.Generic.List<string> lines, Vector3 at, Color colour,
            Vector2 area, float minCharSize, float maxCharSize)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var tm = go.AddComponent<TextMesh>();
            tm.font = UiKit.Font;
            if (go.TryGetComponent<MeshRenderer>(out var mr))
            {
                if (UiKit.Font != null)
                {
                    mr.sharedMaterial = WorldTextMaterial.Shared;
                }

                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            tm.richText = false; // a player's "<color>" is text, not markup
            tm.fontSize = SignFontSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = colour;
            tm.text = string.Join("\n", lines);

            float widest = 0f;
            foreach (string line in lines)
            {
                widest = Mathf.Max(widest, AdvanceOf(tm, line));
            }

            // At character size 1 a line is fontSize·0.1 units high and its width the advance·0.1 (TextMesh units).
            float byWidth = widest > 0f ? area.x / (widest * 0.1f) : maxCharSize;
            float byHeight = area.y / (Mathf.Max(1, lines.Count) * SignFontSize * 0.1f * Mathf.Max(0.5f, tm.lineSpacing));
            tm.characterSize = Mathf.Clamp(Mathf.Min(byWidth, byHeight), minCharSize, maxCharSize);
        }

        /// <summary>A line's advance at character size 1, from the font's own glyphs (a missing glyph counts as half an em).</summary>
        private static float AdvanceOf(TextMesh tm, string line)
        {
            var font = tm.font;
            if (string.IsNullOrEmpty(line))
            {
                return 0f;
            }

            if (font == null)
            {
                return line.Length * tm.fontSize * 0.55f;
            }

            font.RequestCharactersInTexture(line, tm.fontSize, tm.fontStyle);
            float advance = 0f;
            foreach (char c in line)
            {
                advance += font.GetCharacterInfo(c, out var info, tm.fontSize, tm.fontStyle) ? info.advance : tm.fontSize * 0.5f;
            }

            return advance;
        }

        /// <summary>The board's material: the lit prop shader with a small plank texture drawn in code (two planks, a
        /// darker frame, a little grain), point-filtered like the blocks. Built once and shared by every sign.</summary>
        private static Material BoardMaterial()
        {
            if (_boardMaterial == null)
            {
                _boardMaterial = new Material(LitShader()) { mainTexture = PlankTexture() };
            }

            return _boardMaterial;
        }

        private static Material PostMaterial()
        {
            if (_postMaterial == null)
            {
                _postMaterial = new Material(LitShader()) { color = ShaderColor.Srgb(PostColour) };
            }

            return _postMaterial;
        }

        private static Texture2D PlankTexture()
        {
            const int w = 32, h = 20;
            var light = new Color32(176, 128, 78, 255);
            var dark = new Color32(132, 92, 52, 255);
            var frame = new Color32(98, 64, 34, 255);
            var pixels = new Color32[w * h];
            var rng = new System.Random(4249); // the same grain on every machine
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                    bool seam = y == h / 2;
                    bool grain = !edge && !seam && rng.Next(9) == 0;
                    pixels[(y * w) + x] = edge ? frame : seam || grain ? dark : light;
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "SignPlanks" };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
