// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Pinboards on the wall (#4585): a cork plate in a wooden rim, the notes as coloured papers with a pin and their text,
    /// the strings as thin red bars from pin to pin. Everything but the texts is one mesh with one shared material, whose
    /// small texture (cork and a row of plain colours) is drawn in code — so a full board costs one draw call and its
    /// texts, no collider, no new shader, the same on every graphics tier and in the browser. A changed board arrives as a
    /// new entry and is built anew; an unchanged one costs nothing.
    /// </summary>
    public sealed partial class PosterView
    {
        /// <summary>The wooden rim's width.</summary>
        private const float PinRim = 0.06f;

        /// <summary>One place's size: the cork inside the rim, divided by the grid.</summary>
        private const float PinCellW = (PinboardFormat.Width - (2f * PinRim)) / PinboardFormat.Columns;
        private const float PinCellH = (PinboardFormat.Height - (2f * PinRim)) / PinboardFormat.Rows;

        private const float PinNoteW = 0.41f, PinNoteH = 0.39f, PinSize = 0.03f, PinDrop = 0.035f;

        /// <summary>How far each layer stands out from the root (minus is toward the reader).</summary>
        private const float CorkZ = -0.02f, RimZ = -0.045f, ShadowZ = -0.024f, NoteZ = -0.028f, NoteTextZ = -0.033f,
            StringBackZ = -0.038f, StringZ = -0.045f, PinZ = -0.055f;

        private const float StringWidth = 0.012f;

        /// <summary>A note's text: its area, the shortest line it is broken into and the most lines.</summary>
        private const float NoteTextW = 0.37f, NoteTextH = 0.28f, NoteTextDrop = 0.04f, NoteMaxChar = 0.013f, NoteMinChar = 0.002f;
        private const int NoteLineChars = 8, NoteLines = 6;

        /// <summary>The texture: 48 × 32 pixels of cork, and to its right a column of plain swatches of 4 × 4 pixels.</summary>
        private const int CorkW = 48, CorkH = 32, SwatchPx = 4, PinTexW = CorkW + SwatchPx;

        private const int WoodSwatch = 5, StringSwatch = 6, ShadowSwatch = 7; // 0..4 are the note colours

        private static readonly Color32[] _pinSwatches =
        {
            RgbColour(PinboardFormat.ColourRgb(1)), RgbColour(PinboardFormat.ColourRgb(2)), RgbColour(PinboardFormat.ColourRgb(3)),
            RgbColour(PinboardFormat.ColourRgb(4)), RgbColour(PinboardFormat.ColourRgb(5)),
            new Color32(98, 64, 34, 255), new Color32(196, 44, 44, 255), new Color32(132, 94, 56, 255),
        };

        private static Material _pinboardMaterial;

        /// <summary>Builds one pinboard (false for a shape or a content the server never sends).</summary>
        private bool BuildPinboard(Hung hung, Transform parent)
        {
            var p = hung.Poster;
            if (!PinboardFormat.IsShape(p.Face, p.W, p.H) || !PinboardFormat.TryParse(p.Text, out var board))
            {
                return false;
            }

            hung.Go = NewFurnishingRoot(hung, parent, "Pinboard " + p.Id, p.Face);
            hung.Mesh = PinboardMesh(board);
            hung.Go.AddComponent<MeshFilter>().sharedMesh = hung.Mesh;
            var renderer = hung.Go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = PinboardMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var ink = ShaderColor.Srgb(SignTextColour);
            foreach (var note in board.Notes)
            {
                var c = NoteCentre(note);
                AddBoardText(hung.Go.transform, SignFormat.Wrap(note.Text, NoteLineChars, NoteLines),
                    new Vector3(c.x, c.y - NoteTextDrop, NoteTextZ), ink, new Vector2(NoteTextW, NoteTextH), NoteMinChar, NoteMaxChar);
            }

            return true;
        }

        /// <summary>The middle of a note on the board, from the board's middle.</summary>
        private static Vector2 NoteCentre(PinNote note)
            => new Vector2((note.Column + 0.5f - (PinboardFormat.Columns * 0.5f)) * PinCellW, ((PinboardFormat.Rows * 0.5f) - note.Row - 0.5f) * PinCellH);

        /// <summary>Where a note's pin sticks — and its strings end.</summary>
        private static Vector2 PinOf(PinNote note) => NoteCentre(note) + new Vector2(0f, (PinNoteH * 0.5f) - PinDrop);

        private static Mesh PinboardMesh(Pinboard board)
        {
            var m = new PinMesh();
            float w = PinboardFormat.Width, h = PinboardFormat.Height;
            float x = (w - PinRim) * 0.5f, y = (h - PinRim) * 0.5f;
            var cork = new Rect(0f, 0f, (CorkW - 0.25f) / PinTexW, 1f);
            m.Front(Vector2.zero, new Vector2(w - (2f * PinRim), h - (2f * PinRim)), CorkZ, cork);
            var wood = SwatchUv(WoodSwatch);
            m.Box(new Vector2(0f, y), new Vector2(w, PinRim), Lift, RimZ, 0f, wood);
            m.Box(new Vector2(0f, -y), new Vector2(w, PinRim), Lift, RimZ, 0f, wood);
            m.Box(new Vector2(-x, 0f), new Vector2(PinRim, h - (2f * PinRim)), Lift, RimZ, 0f, wood);
            m.Box(new Vector2(x, 0f), new Vector2(PinRim, h - (2f * PinRim)), Lift, RimZ, 0f, wood);

            var paper = new Vector2(PinNoteW, PinNoteH);
            foreach (var note in board.Notes)
            {
                var c = NoteCentre(note);
                m.Front(c + new Vector2(0.012f, -0.012f), paper, ShadowZ, SwatchUv(ShadowSwatch));
                m.Front(c, paper, NoteZ, SwatchUv(PinboardFormat.NormalizeColour(note.Colour) - 1));
                m.Box(PinOf(note), new Vector2(PinSize, PinSize), NoteZ, PinZ, 0f, SwatchUv(StringSwatch));
            }

            foreach (var (a, b) in board.Strings)
            {
                Vector2 from = PinOf(board.Note(a)), to = PinOf(board.Note(b));
                var d = to - from;
                m.Box((from + to) * 0.5f, new Vector2(d.magnitude, StringWidth), StringBackZ, StringZ, Mathf.Atan2(d.y, d.x), SwatchUv(StringSwatch));
            }

            return m.Build("Pinboard");
        }

        /// <summary>The middle of a plain swatch, as a rectangle without size: every corner samples the one colour.</summary>
        private static Rect SwatchUv(int swatch)
            => new Rect((CorkW + (SwatchPx * 0.5f)) / PinTexW, ((swatch * SwatchPx) + (SwatchPx * 0.5f)) / CorkH, 0f, 0f);

        private static Material PinboardMaterial()
        {
            if (_pinboardMaterial == null)
            {
                _pinboardMaterial = new Material(LitShader()) { mainTexture = PinboardTexture() };
            }

            return _pinboardMaterial;
        }

        /// <summary>Cork — a warm brown with darker and lighter crumbs — and the swatches, point-filtered like the blocks.</summary>
        private static Texture2D PinboardTexture()
        {
            var crumbs = new[] { new Color32(193, 148, 96, 255), new Color32(170, 125, 76, 255), new Color32(208, 166, 114, 255), new Color32(146, 103, 60, 255) };
            var pixels = new Color32[PinTexW * CorkH];
            var rng = new System.Random(4585); // the same cork on every machine
            for (int y = 0; y < CorkH; y++)
            {
                for (int x = 0; x < CorkW; x++)
                {
                    int roll = rng.Next(20);
                    pixels[(y * PinTexW) + x] = crumbs[roll < 11 ? 0 : roll < 15 ? 1 : roll < 18 ? 2 : 3];
                }

                for (int x = CorkW; x < PinTexW; x++)
                {
                    pixels[(y * PinTexW) + x] = _pinSwatches[y / SwatchPx];
                }
            }

            var tex = new Texture2D(PinTexW, CorkH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PinboardCork" };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Collects the board's quads into one mesh. Front faces look along −Z; clockwise is the front (Unity).</summary>
        private sealed class PinMesh
        {
            private readonly List<Vector3> _at = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _tris = new List<int>();

            /// <summary>A flat rectangle around <paramref name="centre"/> at depth <paramref name="z"/>.</summary>
            public void Front(Vector2 centre, Vector2 size, float z, Rect uv)
            {
                float x = size.x * 0.5f, y = size.y * 0.5f;
                Quad(new Vector3(centre.x - x, centre.y - y, z), new Vector3(centre.x - x, centre.y + y, z),
                    new Vector3(centre.x + x, centre.y + y, z), new Vector3(centre.x + x, centre.y - y, z), Vector3.back, uv);
            }

            /// <summary>A plain-coloured box from depth <paramref name="back"/> to <paramref name="front"/>, turned by
            /// <paramref name="angle"/> (radians) in the board's plane: its front and its four sides, never the back.</summary>
            public void Box(Vector2 centre, Vector2 size, float back, float front, float angle, Rect uv)
            {
                var right = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var up = new Vector2(-right.y, right.x);
                Vector2 rx = right * (size.x * 0.5f), uy = up * (size.y * 0.5f);
                var corners = new[] { centre - rx - uy, centre - rx + uy, centre + rx + uy, centre + rx - uy }; // clockwise for the reader
                var normals = new[] { -right, up, right, -up };
                Quad(At(corners[0], front), At(corners[1], front), At(corners[2], front), At(corners[3], front), Vector3.back, uv);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 a = corners[i], b = corners[(i + 1) % 4];
                    Quad(At(a, back), At(b, back), At(b, front), At(a, front), new Vector3(normals[i].x, normals[i].y, 0f), uv);
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_at);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }

            private static Vector3 At(Vector2 p, float z) => new Vector3(p.x, p.y, z);

            private void Quad(Vector3 bottomLeft, Vector3 topLeft, Vector3 topRight, Vector3 bottomRight, Vector3 normal, Rect uv)
            {
                int i = _at.Count;
                _at.Add(bottomLeft);
                _at.Add(topLeft);
                _at.Add(topRight);
                _at.Add(bottomRight);
                for (int n = 0; n < 4; n++)
                {
                    _normals.Add(normal);
                }

                _uv.Add(new Vector2(uv.xMin, uv.yMin));
                _uv.Add(new Vector2(uv.xMin, uv.yMax));
                _uv.Add(new Vector2(uv.xMax, uv.yMax));
                _uv.Add(new Vector2(uv.xMax, uv.yMin));
                _tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
        }
    }
}
