// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Film;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The ship's trail in the sky of the film's shore and meadow: a soft line along the course it has flown, laid from the shot's
    /// data every frame. So it is as long at the first picture of a shot as at its last one, and the same at every frame rate.</summary>
    internal sealed class FilmShipTrail
    {
        private const int Points = 28;

        /// <summary>The line begins this many seconds behind the ship's middle: behind its engines.</summary>
        private const float Behind = 0.1f;

        /// <summary>Its width in blocks at the ship and at its far end, where the wind has pulled it apart.</summary>
        private const float Narrow = 2f, Wide = 5f;

        private static readonly Color Lit = new Color(1f, 0.93f, 0.84f); // the low sun is on it

        private readonly LineRenderer _line;
        private readonly Texture2D _soft;
        private readonly Material _material;

        public FilmShipTrail(Transform film)
        {
            var plain = FxKit.SoftAlphaMaterial();
            if (plain == null)
            {
                return; // the shader is not in this build: no line rather than a pink one
            }

            _soft = SoftLine();
            _material = new Material(plain) { name = "FilmTrail", mainTexture = _soft };
            var go = new GameObject("FilmTrail");
            go.transform.SetParent(film, false);
            _line = go.AddComponent<LineRenderer>();
            _line.sharedMaterial = _material;
            _line.useWorldSpace = true;
            _line.textureMode = LineTextureMode.Stretch; // once along the whole line
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.positionCount = Points;
            _line.widthCurve = AnimationCurve.Linear(0f, Narrow, 1f, Wide);
            var color = FxKit.Lin(Lit);
            _line.startColor = new Color(color.r, color.g, color.b, 1f);
            _line.endColor = new Color(color.r, color.g, color.b, 0f);
            _line.enabled = false;
        }

        /// <summary>One frame of any shot on the ground.</summary>
        public void Draw(FilmShot shot, float time)
        {
            if (_line == null)
            {
                return;
            }

            _line.enabled = shot.Trail > 0f && shot.Ship != null;
            if (!_line.enabled)
            {
                return;
            }

            for (int i = 0; i < Points; i++)
            {
                float ago = Behind + (shot.Trail * i / (Points - 1));
                _line.SetPosition(i, IntroFilmSet.U(shot.Ship.Before(shot.From + time - ago)));
            }
        }

        public void Leave()
        {
            if (_line != null)
            {
                Object.Destroy(_line.gameObject);
                Object.Destroy(_material);
                Object.Destroy(_soft);
            }
        }

        /// <summary>Soft across the line, whole along most of it: the game's round dot, drawn out over the length, thins the line right
        /// behind the ship, where it is wanted most.</summary>
        private static Texture2D SoftLine()
        {
            const int along = 32, across = 16;
            var texture = new Texture2D(along, across, TextureFormat.RGBA32, false) { name = "FilmTrail", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[along * across];
            for (int i = 0; i < pixels.Length; i++)
            {
                float u = (i % along + 0.5f) / along, v = Mathf.Abs(((i / along + 0.5f) * 2f / across) - 1f);
                float strength = CinematicTimeline.EaseInOut((1f - v) / 0.85f) * CinematicTimeline.EaseInOut((1f - u) / 0.3f) * Mathf.Clamp01(u * 20f);
                pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * strength));
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
