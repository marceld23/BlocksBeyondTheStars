// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What lies under the marks of the planet map (#4799), from below: the picture of the whole planet, the loaded land block by
    /// block, the two kinds of fog, the weather. The planet's picture is one texture that only its window moves over; it belongs
    /// to <see cref="WorldMinimap"/>. The textures made here go with the map.
    /// </summary>
    public sealed partial class PlanetMapView
    {
        private const int CoarseWidth = 256;
        private const float SharpBelow = 1300f; // blocks across from which on single blocks are too small to see
        private const float SharpMoved = 48f;
        private const float SharpAgainSeconds = 3f;

        /// <summary>Ground the player has been to, before its picture is there and in places that have none.</summary>
        private static readonly Color PlainGround = new Color(0.14f, 0.19f, 0.28f, 1f);

        private readonly List<MapGroundRect> _cover = new List<MapGroundRect>();
        private readonly List<MapGroundRect> _borders = new List<MapGroundRect>();
        private readonly List<(RectTransform Rt, float X)> _fronts = new List<(RectTransform Rt, float X)>();
        private readonly LoadedGroundPicture _loaded = new LoadedGroundPicture();

        private RectTransform _band; // the planet's share of the map's height
        private RawImage _picture;
        private Text _note;
        private bool _sharpPicture;
        private bool _asked;
        private bool _noPicture; // a station or a ship's deck: there is no planet to draw
        private float _askAt;
        private PlanetType _planet;

        private MapGround _ground;
        private int _groundSeen = -1;
        private int _sessionSeen = -1;
        private ExploredMapData _walkedSeen;
        private PlanetMapFog _veil;
        private PlanetMapFog _haze;

        private RawImage _land;
        private Texture2D _landTex;
        private Vector2 _landCentre;
        private int _landSide;
        private int _landStep = 1;
        private bool _landDue = true;
        private float _landAt = float.NegativeInfinity;

        private RawImage _weather;
        private Texture2D _weatherTex;
        private Color32[] _weatherBuf;
        private WeatherMapPixels _weatherPixels;
        private PlanetMapData _weatherMap;
        private int _weatherSeen = -1;

        /// <summary>The width of the planet's sharp picture; it is half as high.</summary>
        internal static int PictureWidth(FlightTier tier) => tier == FlightTier.Desktop ? 1000 : 512;

        /// <summary>Shows or hides the weather after its switch was used.</summary>
        public void ApplyWeatherSwitch() => RefreshWeather();

        private void BuildLayers(RectTransform parent)
        {
            _ground = new MapGround(Circumference);
            _band = Child(parent, "Planet");
            _picture = Layer("Picture");
            _picture.color = PlainGround;
            _picture.enabled = true;
            _land = Layer("LoadedLand");
            _veil = PlanetMapFog.Create(parent, MapGroundKind.Unknown);
            _haze = PlanetMapFog.Create(parent, MapGroundKind.SeenFromAir);
            _weather = Layer("Weather", Child(parent, "WeatherBand"));
            float size = _rt.rect.width;
            _note = UiKit.AddText(parent, 0f, size - 26f, size - 8f, 22f, _game.Localizer?.Get("ui.map.mapping_surface") ?? string.Empty, 14,
                UiKit.TextCol, TextAnchor.MiddleRight);
        }

        private RawImage Layer(string name, RectTransform band = null)
        {
            var raw = Child(band != null ? band : _band, name).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.enabled = false;
            return raw;
        }

        /// <summary>Lays every layer to the window.</summary>
        private void MoveLayers()
        {
            float half = _view.HeightShare * 0.5f;
            foreach (var band in new[] { _band, (RectTransform)_weather.transform.parent })
            {
                band.anchorMin = new Vector2(0f, 0.5f - half);
                band.anchorMax = new Vector2(1f, 0.5f + half);
            }

            var (x, y, w, h) = _view.PictureRect;
            _picture.uvRect = _weather.uvRect = new Rect(x, y, w, h);
            MoveLand();
            MoveFronts();

            _ground.Cover(_view, _cover);
            _ground.Borders(_view, _borders);
            float unitsPerBlock = _rt.rect.width / _view.BlocksAcross;
            var shift = new Vector2(_view.CentreX, _view.CentreZ) * unitsPerBlock;
            _veil.Show(_cover, _borders, shift);
            _haze.Show(_cover, _borders, shift);
        }

        /// <summary>What changes while the map is open: the picture arrives, the ground gets known, the land loads, the weather turns.</summary>
        private void WatchLayers()
        {
            if (!_asked && Time.unscaledTime >= _askAt)
            {
                _askAt = Time.unscaledTime + 1f; // the star map may come later
                AskForPicture();
            }

            int session = _game.SessionExploredCells.Count;
            if (_groundSeen != _game.GroundVersion || _sessionSeen != session)
            {
                _game.ExploredMaps.TryGetValue(BodyId, out var walked);
                _game.SeenFromAir.TryGetValue(BodyId, out var seen);
                _landDue |= _sessionSeen != session || !ReferenceEquals(walked, _walkedSeen);
                _groundSeen = _game.GroundVersion;
                _sessionSeen = session;
                _walkedSeen = walked;
                _ground.Set(walked?.Cells, _game.SessionExploredCells, seen);
                _dirty = true;
            }

            WatchLand();
            if (_weatherMap != null && _game.SystemWeather.Version != _weatherSeen)
            {
                RefreshWeather();
            }
        }

        // ---- the planet ----

        private void AskForPicture()
        {
            if (_game.Content == null || !TryFindBody(out var body, out string system))
            {
                return;
            }

            _asked = true;
            _planet = _game.Content.GetPlanet(body.PlanetType ?? string.Empty);
            if (_planet == null || _planet.Void)
            {
                _noPicture = true;
                _landDue = true;
                _landAt = float.NegativeInfinity;
                _note.gameObject.SetActive(false);
                return;
            }

            bool cratered = body.Kind == "Moon" && _planet.IsAirless;
            PlanetMapRequest Of(int width) => WorldMinimap.MakeRequest(_game.Content, _game.Atlas, _game.WorldSeed,
                PlanetOrbitLook.LocationKeyFor(system, body.Name), body.PlanetType, BodySize.CircumferenceOf(body), width, width / 2, body.Id,
                _game.Terrain, cratered);
            WorldMinimap.Request(Of(CoarseWidth), (tex, data) =>
            {
                if (this != null) // the map was closed meanwhile
                {
                    ShowPicture(tex, sharp: false);
                    _weatherMap = data;
                }
            }, PlanetMapSchedule.InteractivePriority + 1);
            WorldMinimap.Request(Of(PictureWidth(_game.FlightTier)), (tex, _) =>
            {
                if (this != null)
                {
                    ShowPicture(tex, sharp: true);
                }
            }, PlanetMapSchedule.InteractivePriority);
        }

        private bool TryFindBody(out NetBody body, out string system)
        {
            foreach (var sys in _game.StarMap?.Systems ?? System.Array.Empty<NetStarSystem>())
            {
                foreach (var b in sys.Bodies ?? System.Array.Empty<NetBody>())
                {
                    if (b.Id == BodyId)
                    {
                        body = b;
                        system = sys.Name;
                        return true;
                    }
                }
            }

            body = null;
            system = null;
            return false;
        }

        private void ShowPicture(Texture2D tex, bool sharp)
        {
            if (_sharpPicture)
            {
                return;
            }

            _sharpPicture = sharp;
            _picture.texture = tex;
            _picture.color = Color.white;
            _note.gameObject.SetActive(!sharp);
        }

        // ---- the loaded land ----

        private void WatchLand()
        {
            bool wanted = _view.BlocksAcross < SharpBelow;
            _land.enabled = wanted && _landTex != null;
            if (!wanted)
            {
                return;
            }

            if (_loaded.Busy)
            {
                if (_loaded.Work(_game.World, LandColour, _game.FlightTier == FlightTier.Desktop ? 3.0 : 2.0))
                {
                    UploadLand();
                }

                return;
            }

            var p = _game.PlayerPosition;
            float dx = (float)WorldConstants.WrapDeltaX((double)p.x - _loaded.CentreX, Circumference);
            float dz = (float)WorldConstants.WrapDeltaZ((double)p.z - _loaded.CentreZ, Circumference);
            bool moved = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) > SharpMoved + WorldConstants.ChunkSize;
            if ((moved || _landDue) && Time.unscaledTime - _landAt > SharpAgainSeconds)
            {
                _landAt = Time.unscaledTime;
                _landDue = false;
                System.Func<int, int, bool> walked = (x, z) => _ground.AtBlock(x, z) == MapGroundKind.Walked;
                _loaded.Begin(_game.World, Circumference, p.x, p.z, _noPicture ? null : walked);
            }
        }

        private int LandColour(ushort block)
        {
            Color32 c = _game.Atlas != null
                ? _game.Atlas.AverageColor(block)
                : WorldMap.MapColor(_game.Content?.BlockById(new BlocksBeyondTheStars.Shared.Primitives.BlockId(block))?.Key);
            return (c.r << 16) | (c.g << 8) | c.b;
        }

        private void UploadLand()
        {
            if (_landTex == null || _landTex.width != _loaded.Size)
            {
                if (_landTex != null)
                {
                    Destroy(_landTex);
                }

                _landTex = new Texture2D(_loaded.Size, _loaded.Size, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp, // its outermost pixels are clear
                    name = "PlanetMapLoadedLand",
                };
            }

            _landTex.SetPixelData(_loaded.Rgba, 0);
            _landTex.Apply(false);
            _land.texture = _landTex;
            _land.enabled = true;
            _landCentre = new Vector2(_loaded.CentreX, _loaded.CentreZ);
            _landSide = _loaded.Side;
            _landStep = _loaded.Step;
            MoveLand();
        }

        /// <summary>Lays the picture of the loaded land on its place in the world.</summary>
        private void MoveLand()
        {
            if (_landTex == null)
            {
                return;
            }

            float dx = (float)WorldConstants.WrapDeltaX((double)_landCentre.x - _view.CentreX, Circumference);
            float dz = (float)WorldConstants.WrapDeltaZ((double)_landCentre.y - _view.CentreZ, Circumference);
            float width = _view.BlocksAcross, height = width * _view.HeightShare;
            float texture = _landTex.width * _landStep;
            _land.uvRect = new Rect(((_landSide - width) * 0.5f - dx) / texture, ((_landSide - height) * 0.5f - dz) / texture,
                width / texture, height / texture);
        }

        // ---- the weather ----

        /// <summary>The weather over the whole planet, from the server's last word; its picture moves like the planet's.</summary>
        private void RefreshWeather()
        {
            foreach (var (rt, _) in _fronts)
            {
                if (rt != null)
                {
                    Destroy(rt.gameObject);
                }
            }

            _fronts.Clear();
            _weather.enabled = false;
            if (_weatherMap == null)
            {
                return;
            }

            _weatherSeen = _game.SystemWeather.Version;
            if (!MapWeatherLayer.On || !PlanetWeatherVisuals.TryBodyWeather(_game, BodyId, out var bw))
            {
                return;
            }

            var air = OrbitLook.For(_planet, _game.WorldSeed, BodyId, _game.TerrainGeneration);
            _weatherPixels ??= new WeatherMapPixels();
            PlanetWeatherVisuals.Project(_game, bw, _weatherMap, _planet, air.CloudDensity, _weatherPixels);
            if (_weatherTex == null)
            {
                _weatherTex = new Texture2D(_weatherMap.Width, _weatherMap.Height, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear,
                    name = "PlanetMapWeather",
                };
                _weatherBuf = new Color32[_weatherMap.Width * _weatherMap.Height];
            }

            PlanetWeatherVisuals.ComposeMapLayer(_weatherTex, _weatherBuf, _weatherMap, _weatherPixels,
                PlanetWeatherVisuals.Noise(OrbitBodyBuilder.CloudSeed(BodyId)), air.CloudRgb);
            _weather.texture = _weatherTex;
            _weather.enabled = true;
            AddFronts(bw);
        }

        /// <summary>A drift arrow at the top of the map for every front.</summary>
        private void AddFronts(NetBodyWeather bw)
        {
            string word = _game.Localizer?.Get("ui.map.weather_front") ?? string.Empty;
            foreach (var f in _game.SystemWeather.Fronts(bw, Time.realtimeSinceStartupAsDouble, _weatherMap.Circumference))
            {
                var t = UiKit.AddText(_weather.transform, 0f, 4f, 120f, 22f, f.Drift < 0 ? $"◀ {word}" : $"{word} ▶", 15,
                    new Color(1f, 1f, 1f, 0.92f), TextAnchor.UpperCenter, FontStyle.Bold);
                t.rectTransform.pivot = new Vector2(0.5f, 1f);
                _fronts.Add((t.rectTransform, (float)f.CenterX));
            }

            MoveFronts();
        }

        private void MoveFronts()
        {
            foreach (var (rt, x) in _fronts)
            {
                bool shown = _view.ToView(x, _view.CentreZ, out float u, out _);
                rt.gameObject.SetActive(shown);
                rt.anchorMin = rt.anchorMax = new Vector2(Mathf.Clamp(u, 0.07f, 0.93f), 1f);
                rt.anchoredPosition = new Vector2(0f, -4f);
            }
        }

        private void ReleaseLayers()
        {
            if (_landTex != null)
            {
                Destroy(_landTex);
            }

            if (_weatherTex != null)
            {
                Destroy(_weatherTex);
            }
        }
    }
}
