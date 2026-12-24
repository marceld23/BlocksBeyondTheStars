// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The heading at the top of the screen: a short scale that slides under a fixed mark as the player turns, with
    /// the four points of the compass on it, on a dark plate that fades toward both ends. The round compass keeps the ship,
    /// the waypoint and the contacts.</summary>
    public sealed class HudCompassStrip : MonoBehaviour
    {
        private const float StripW = 440f, StripH = 40f, Top = 10f, PxPerDegree = 2.3f;
        private const int Step = 15, Marks = 360 / Step;
        private const float FadeSeconds = 0.25f;
        private static readonly string[] PointKeys = { "ui.compass.n", "ui.compass.e", "ui.compass.s", "ui.compass.w" };

        private readonly Image[] _marks = new Image[Marks];
        private readonly TMP_Text[] _points = new TMP_Text[4];
        private GameBootstrap _game;
        private CanvasGroup _fade;
        private object _loc;
        private float _yaw = float.NaN;
        private static Sprite _plate;

        public static HudCompassStrip Create(Transform root, GameBootstrap game, float width)
        {
            var go = new GameObject("CompassStrip", typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rt = UiKit.Place(go, (width - StripW) / 2f, Top, StripW, StripH);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f); // the screen's centre like the crosshair, not the HUD frame's
            rt.anchoredPosition = new Vector2(0f, -Top);
            var strip = go.AddComponent<HudCompassStrip>();
            strip._game = game;
            strip.Build();
            strip._fade = go.AddComponent<CanvasGroup>();
            strip._fade.alpha = 0f; // it fades in where it may show
            strip._fade.blocksRaycasts = false;
            UiKit.AddSubCanvas(go); // moves every frame: a batch of its own
            return strip;
        }

        /// <summary>A white bar whose ends fade out (tinted by the image).</summary>
        private static Sprite PlateSprite()
        {
            if (_plate != null)
            {
                return _plate;
            }

            const int n = 64;
            var tex = new Texture2D(n, 1, TextureFormat.RGBA32, false) { name = "CompassPlate", wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < n; x++)
            {
                float edge = Mathf.Min(x, n - 1 - x) / (n * 0.3f);
                tex.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, edge)));
            }

            tex.Apply(false, true);
            _plate = Sprite.Create(tex, new Rect(0f, 0f, n, 1f), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            return _plate;
        }

        private void Build()
        {
            UiKit.AddImage(transform, 0f, -3f, StripW, StripH + 1f, PlateSprite(), new Color(0.01f, 0.03f, 0.07f, 0.4f)).raycastTarget = false;
            UiKit.AddImage(transform, 0f, 26f, StripW, 1f, UiKit.SolidSprite, new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, 0.45f)).raycastTarget = false;
            for (int i = 0; i < Marks; i++)
            {
                bool point = i % (Marks / 4) == 0, half = i % (Marks / 8) == 0;
                float h = point ? 9f : half ? 7f : 4f;
                _marks[i] = UiKit.AddImage(transform, 0f, 26f - h, point ? 2f : 1f, h, UiKit.SolidSprite, UiKit.Cyan);
                _marks[i].raycastTarget = false;
            }

            for (int i = 0; i < _points.Length; i++)
            {
                _points[i] = UiText.Add(transform, 0f, -2f, 30f, 18f, string.Empty, i == 0 ? 17 : 15, i == 0 ? Color.white : UiKit.Cyan,
                    TextAnchor.MiddleCenter, FontStyle.Bold, UiText.Look.Outline);
            }

            var pointer = UiKit.AddImage(transform, (StripW / 2f) - 4.5f, 29f, 9f, 7f, UiKit.TriangleSprite, Color.white);
            pointer.raycastTarget = false;
        }

        /// <summary>True while the admin cue's pill stands in this place (<see cref="AdminModeCue"/>).</summary>
        private bool AdminPillShows()
            => AdminModeCueRules.Kind(_game.Network != null ? _game.Network.AdminMode : AdminModes.Off, _game.Spectating, _game.WatchingFallen)
                != AdminCueKind.None;

        /// <summary>Slides the scale to the player's heading; hidden wherever the round compass has nothing to say (flying,
        /// in space) and while an admin cue takes the place. It fades out while <paramref name="free"/> is false (switched
        /// off, played by touch, a message is up) and comes back after.</summary>
        public void Turn(bool free, float dt)
        {
            bool here = _game != null && !_game.SpaceViewActive && !_game.InSpace && !_game.Spectating && !AdminPillShows();
            float step = UiKit.ReducedMotion ? 1f : dt / FadeSeconds;
            _fade.alpha = here ? Mathf.MoveTowards(_fade.alpha, free ? 1f : 0f, step) : 0f;
            bool show = _fade.alpha > 0f;
            if (gameObject.activeSelf != show)
            {
                gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            if (!ReferenceEquals(_loc, _game.Localizer))
            {
                _loc = _game.Localizer;
                _yaw = float.NaN;
                for (int i = 0; i < _points.Length; i++)
                {
                    _points[i].text = _game.Localizer.Get(PointKeys[i]);
                }
            }

            if (Mathf.Abs(Mathf.DeltaAngle(_yaw, _game.PlayerYaw)) < 0.15f)
            {
                return; // under a third of a pixel
            }

            _yaw = _game.PlayerYaw;
            for (int i = 0; i < Marks; i++)
            {
                float x = Place(i * Step, out float seen);
                var rt = _marks[i].rectTransform;
                rt.anchoredPosition = new Vector2(x - (rt.sizeDelta.x / 2f), rt.anchoredPosition.y);
                _marks[i].color = new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, 0.8f * seen);
            }

            for (int i = 0; i < _points.Length; i++)
            {
                float x = Place(i * 90, out float seen);
                var rt = _points[i].rectTransform;
                rt.anchoredPosition = new Vector2(x - (rt.sizeDelta.x / 2f), rt.anchoredPosition.y);
                _points[i].alpha = seen;
            }
        }

        /// <summary>Where a bearing stands on the strip, and how much of it shows: it fades toward both ends.</summary>
        private float Place(float bearing, out float seen)
        {
            float off = Mathf.DeltaAngle(_game.PlayerYaw, bearing) * PxPerDegree;
            seen = Mathf.Clamp01((StripW / 2f - Mathf.Abs(off)) / 60f);
            return (StripW / 2f) + off;
        }
    }
}
