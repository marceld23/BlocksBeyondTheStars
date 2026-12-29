// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The cloud the start film's camera flies through between its two halves: puffs of three sizes that come toward the eye, and behind
    /// them a plain cover that closes last and opens first. It lies under the frame's bars, so they stay black, and it is the only white
    /// in the film: with "reduce flashes" the same shapes are grey.
    /// </summary>
    internal sealed class FilmCloud
    {
        /// <summary>The size of the puffs at the beginning and at the end, in heights of the picture, layer by layer, the far one first.</summary>
        private static readonly (float From, float To)[] Layers = { (1.0f, 1.6f), (1.3f, 2.2f), (1.7f, 3.0f) };

        private const int PuffsPerLayer = 5;
        private const float PictureHeight = 1080f;

        private readonly Texture2D _texture;
        private readonly RectTransform _root;
        private readonly Image _cover;
        private readonly RawImage[] _puffs = new RawImage[Layers.Length * PuffsPerLayer];

        /// <param name="canvas">The canvas of the film's frame; the cloud becomes its lowest child.</param>
        public FilmCloud(Transform canvas)
        {
            _texture = PuffTexture();
            _root = Child("FilmCloud", canvas);
            _root.SetAsFirstSibling();
            _cover = Child("Cover", _root).gameObject.AddComponent<Image>();
            _cover.sprite = UiKit.SolidSprite;
            _cover.raycastTarget = false;
            for (int i = 0; i < _puffs.Length; i++)
            {
                var puff = Child("Puff", _root).gameObject.AddComponent<RawImage>();
                puff.texture = _texture;
                puff.uvRect = new Rect((i % 2) * 0.5f, (i / 2 % 2) * 0.5f, 0.5f, 0.5f);
                puff.raycastTarget = false;
                puff.rectTransform.anchorMin = puff.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                puff.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 137.5f);
                _puffs[i] = puff;
            }

            _root.gameObject.SetActive(false);
        }

        /// <summary>One frame of it.</summary>
        /// <param name="white">How much of the picture it hides, 0 to 1; at 1 nothing shows through.</param>
        /// <param name="share">How far the camera is through it, 0 to 1.</param>
        public void Draw(float white, float share)
        {
            bool on = white > 0.002f;
            if (_root.gameObject.activeSelf != on)
            {
                _root.gameObject.SetActive(on);
            }

            if (!on)
            {
                return;
            }

            _cover.color = Tint(0.5f, Mathf.Clamp01((white - 0.35f) / 0.6f)); // the puffs come first, the cover closes what is left
            for (int i = 0; i < _puffs.Length; i++)
            {
                int layer = i / PuffsPerLayer, n = i % PuffsPerLayer;
                float size = Mathf.Lerp(Layers[layer].From, Layers[layer].To, share) * PictureHeight;
                float late = 0.12f * ((n * 2 + layer) % PuffsPerLayer) / PuffsPerLayer; // not all of them at once
                var puff = _puffs[i];
                puff.color = Tint((layer + 1f) / Layers.Length, Mathf.Clamp01((white - late) / 0.55f) * 0.85f);
                puff.rectTransform.sizeDelta = new Vector2(size, size);

                // They stand side by side over the widest screen and drift apart as they come near.
                float away = 1f + (0.5f * share);
                puff.rectTransform.anchoredPosition = new Vector2((n - 2f) * 560f + ((layer - 1f) * 210f), ((n % 2) - 0.5f) * 420f + ((layer - 1f) * 120f)) * away;
            }
        }

        public void Dispose()
        {
            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
            }

            Object.Destroy(_texture);
        }

        /// <summary>The far puffs are bluer and darker than the near ones, so the white has a shape.</summary>
        private static Color Tint(float near, float alpha)
        {
            var hue = Color.Lerp(new Color(0.80f, 0.85f, 0.92f), new Color(0.95f, 0.96f, 0.98f), near);
            if (FxKit.ReduceFlashes)
            {
                hue = new Color(hue.r * 0.49f, hue.g * 0.51f, hue.b * 0.55f);
            }

            return new Color(hue.r, hue.g, hue.b, alpha);
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var place = (RectTransform)go.transform;
            place.anchorMin = Vector2.zero;
            place.anchorMax = Vector2.one;
            place.offsetMin = place.offsetMax = Vector2.zero;
            return place;
        }

        /// <summary>The game's smoke puffs (<see cref="SmokePuffs"/>) as a picture the canvas can tint: white with shaded creases.</summary>
        private static Texture2D PuffTexture()
        {
            byte[] atlas = SmokePuffs.BuildAtlas();
            for (int i = 0; i < atlas.Length; i += 4)
            {
                byte shade = (byte)(190 + (atlas[i + 1] * 65 / 255));
                atlas[i] = atlas[i + 1] = atlas[i + 2] = shade;
            }

            var texture = new Texture2D(SmokePuffs.AtlasSize, SmokePuffs.AtlasSize, TextureFormat.RGBA32, false) { name = "FilmCloud", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixelData(atlas, 0);
            texture.Apply(false, true);
            return texture;
        }
    }
}
