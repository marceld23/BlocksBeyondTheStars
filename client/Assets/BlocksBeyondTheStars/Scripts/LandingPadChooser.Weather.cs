// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The weather on the chooser's map (#2176): its layer, the switch for it and the captions of the pads.</summary>
    public sealed partial class LandingPadChooser
    {
        private LandMapWeather _landWeather;

        /// <summary>The weather layer state of the open pad chooser (#2176).</summary>
        private sealed class LandMapWeather
        {
            public RawImage Raw;
            public string BodyId = string.Empty;
            public PlanetType Planet;
            public OrbitAtmosphere Atmosphere;
            public PlanetMapData Map;
            public WeatherMapPixels Pixels;
            public Texture2D Tex;
            public Color32[] Buffer;
            public float MapW;
            public float MapH;
            public int Seed;
            public int SeenVersion = -1;
            public double NextRefresh;
            public readonly List<GameObject> FrontMarks = new List<GameObject>();
        }

        /// <summary>The weather layer (#2176): over the terrain, under the day/night band and the pad markers. The pads' own
        /// weather comes from the server (exact); the layer is the shared projection, fronts drawn wider.</summary>
        private LandMapWeather AddWeatherLayer(Transform map, string bodyId, PlanetType planet, float mapW, float mapH)
        {
            var go = new GameObject("WeatherLayer", typeof(RectTransform));
            go.transform.SetParent(map, false);
            UiKit.Place(go, 0, 0, mapW, mapH);
            var raw = go.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.enabled = false;
            _landWeather = new LandMapWeather
            {
                Raw = raw,
                BodyId = bodyId,
                Planet = planet,
                MapW = mapW,
                MapH = mapH,
                Atmosphere = OrbitLook.For(planet, Game?.WorldSeed ?? 0L, bodyId, Game?.TerrainGeneration ?? 0),
                Seed = OrbitBodyBuilder.CloudSeed(bodyId),
            };
            return _landWeather;
        }

        /// <summary>Weather layer toggle (remembered — the same switch as the M map's layer).</summary>
        private void AddLandMapWeatherToggle(Image panel, float pw)
        {
            Button weatherBtn = null;
            weatherBtn = UiKit.AddButton(panel.transform, pw - 24 - 170, 18, 170, 30, WeatherToggleLabel(), () =>
            {
                MapWeatherLayer.On = !MapWeatherLayer.On;
                if (weatherBtn != null && weatherBtn.GetComponentInChildren<Text>() is { } t)
                {
                    t.text = WeatherToggleLabel();
                }

                RefreshLandWeather(force: true);
            });
        }

        private string WeatherToggleLabel()
            => "☁ " + (MapWeatherLayer.On ? Loc("ui.map.weather_on", "Weather: on") : Loc("ui.map.weather_off", "Weather: off"));

        /// <summary>A pad's weather caption: glyph + name, in the HUD's warning colour for violent/exotic weather.</summary>
        private void AddPadWeatherCaption(Transform parent, float mx, float y, float marker, string state)
        {
            if (string.IsNullOrEmpty(state))
            {
                return; // an older server sends no pad weather
            }

            string family = WeatherLook.Family(state);
            Color col = WeatherLook.FamilyColorHex(family) is { } hex && ColorUtility.TryParseHtmlString(hex, out var c)
                ? c
                : new Color(0.85f, 0.92f, 1f);
            UiKit.AddText(parent, mx - 50, y, marker + 100, 18, $"{WeatherLook.Glyph(state)} {Loc("weather." + state, state)}",
                12, col, TextAnchor.UpperCenter);
        }

        /// <summary>Re-projects the chooser's weather layer when a snapshot arrived (and every 2 s as fronts drift).</summary>
        private void RefreshLandWeather(bool force)
        {
            var lw = _landWeather;
            if (lw == null || lw.Raw == null || Game == null)
            {
                return;
            }

            bool on = MapWeatherLayer.On;
            foreach (var mark in lw.FrontMarks)
            {
                if (mark != null)
                {
                    mark.SetActive(on);
                }
            }

            if (lw.Map == null || !PlanetWeatherVisuals.TryBodyWeather(Game, lw.BodyId, out var bw))
            {
                lw.Raw.enabled = false;
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            int version = Game.SystemWeather.Version;
            if (!force && lw.SeenVersion == version && now < lw.NextRefresh)
            {
                lw.Raw.enabled = on && lw.Tex != null;
                return;
            }

            lw.Pixels ??= new WeatherMapPixels();
            PlanetWeatherVisuals.Project(Game, bw, lw.Map, lw.Planet, lw.Atmosphere.CloudDensity, lw.Pixels);
            if (lw.Tex == null)
            {
                lw.Tex = new Texture2D(lw.Map.Width, lw.Map.Height, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear,
                    name = "LandMapWeather",
                };
                lw.Buffer = new Color32[lw.Map.Width * lw.Map.Height];
            }

            PlanetWeatherVisuals.ComposeMapLayer(lw.Tex, lw.Buffer, lw.Map, lw.Pixels, PlanetWeatherVisuals.Noise(lw.Seed), lw.Atmosphere.CloudRgb);
            lw.Raw.texture = lw.Tex;
            lw.Raw.enabled = on;

            DrawFrontMarks(lw, bw, now, on);
            lw.SeenVersion = version;
            lw.NextRefresh = now + 2.0;
        }

        /// <summary>A drift arrow at the top of each front's band ("◀ front" moving west, "front ▶" moving east).</summary>
        private void DrawFrontMarks(LandMapWeather lw, NetBodyWeather bw, double now, bool on)
        {
            foreach (var mark in lw.FrontMarks)
            {
                if (mark != null)
                {
                    Destroy(mark);
                }
            }

            lw.FrontMarks.Clear();
            string frontWord = Loc("ui.map.weather_front", "front");
            foreach (var f in Game.SystemWeather.Fronts(bw, now, lw.Map.Circumference))
            {
                float x = (float)(f.CenterX / lw.Map.Circumference) * lw.MapW;
                string text = f.Drift < 0 ? $"◀ {frontWord}" : $"{frontWord} ▶";
                var t = UiKit.AddText(lw.Raw.transform, Mathf.Clamp(x - 50f, 0f, lw.MapW - 100f), 2f, 100f, 18f, text, 12,
                    new Color(1f, 1f, 1f, 0.9f), TextAnchor.UpperCenter, FontStyle.Bold);
                t.raycastTarget = false;
                t.gameObject.SetActive(on);
                lw.FrontMarks.Add(t.gameObject);
            }
        }
    }
}
