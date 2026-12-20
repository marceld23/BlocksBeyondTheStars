// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A toggleable (key <b>M</b>) full-screen planet map, distinct from the star map (Tab→Map). Renders a
    /// player-centred top-down view of the streamed terrain — only loaded chunks are drawn, so it reveals
    /// as you explore (fog-of-war). Shows the player (with heading), the ship, ship stations and a
    /// click-to-set waypoint (which the HUD compass then points to). uGUI on a DPI-independent canvas.
    /// </summary>
    public sealed partial class WorldMap : MonoBehaviour
    {
        public GameBootstrap Game;

        private Canvas _canvas;
        private RectTransform _mapRt;   // the terrain RawImage (markers anchor inside it)

        // #2178: the weather layer over the shown region — the shared projection on the body's planet map (baked once,
        // off the main thread), refreshed when the server's weather snapshot changes.
        private const string WeatherLayerName = "WeatherLayer";
        private const int WeatherCells = 64;
        private RawImage _weatherRaw;
        private Texture2D _weatherTex;
        private Color32[] _weatherBuf;
        private PlanetMapData _bodyMap;
        private string _bodyId;
        private int _weatherSeen = -1;
        private float _mapSize;
        private readonly List<GameObject> _frontMarks = new List<GameObject>();
        private Text _info;
        private bool _open;
        private int _radius = 180;      // half-side of the shown square, in blocks (zoomable)
        private float _ox, _oz, _side;  // region origin (world) + side, for marker mapping

        // Markers scale with the player's UI-scale setting (#592). The CANVAS must stay absolute-1920
        // (a scaled full-screen layout would run off-screen, #483) — marker size is not layout though,
        // so it alone follows the accessibility setting.
        private static float MarkerScale => UiKit.UserScale;

        /// <summary>The dark backing disc behind every marker icon — the contrast separation that keeps
        /// a marker readable over any terrain colour (#592).</summary>
        private static readonly Color DiscCol = new Color(0.01f, 0.03f, 0.07f, 0.78f);

        // Named markers + ping (#1217): the icon sprite per icon index, the editor drafts, and the panel the
        // per-marker rows rebuild into on every Refresh.
        private static readonly string[] MarkerIcons =
        {
            "map_mark_flag", "map_mark_home", "map_mark_ore", "map_mark_danger",
            "map_mark_water", "map_mark_star", "map_mark_heart", "map_mark_question",
        };

        private RectTransform _markerPanel;
        private string _markerDraft = string.Empty;
        private int _markerIcon;
        private int _markerColor;
        private bool _markerShared = true;

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            // Esc closes the map like every other panel — before this, the map set MenuOpen (so the app
            // shell left Esc alone) but had no handler of its own, leaving Esc swallowed-but-dead (#413 N6).
            // Pad B backs out too (#1043) — the map is stick-navigable, so the pad needs an exit besides
            // re-pressing its (unbound by default) map control.
            if (_open && InputMap.Down(InputAction.UiCancel) && !Game.ChatTyping)
            {
                Game.MarkMenuInputHandled(); // consumed — don't also pop the quit prompt
                Close();
            }

            // Not while the death/ship-destruction prompt is up — confirming it would otherwise reveal a
            // still-open map (#413 N6). The toggle is the rebindable PlanetMap action (default M) so the
            // touch MAP button and the context-actions list reach it as well (#1042).
            if (_open && _weatherRaw != null && Game.SystemWeather.Version != _weatherSeen)
            {
                RefreshWeatherLayer(); // #2178: a new weather snapshot arrived while the map is open
            }

            if (_open && Game.LandingPadBook.Version != _padsSeen)
            {
                Refresh(); // #3070: a pad was built, renamed, locked or taken while the map is open
            }

            if (InputMap.Down(InputAction.PlanetMap) && !Game.ChatTyping && !Game.AwaitingRespawnConfirm)
            {
                if (_open)
                {
                    Close();
                }
                else if (!Game.MenuOpen && !Game.InSpace)
                {
                    Open();
                }
            }

            // Clicking the map sets a waypoint (and lets the compass guide you there).
            if (_open && Input.GetMouseButtonDown(0) && _mapRt != null)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(_mapRt, Input.mousePosition, null)
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle(_mapRt, Input.mousePosition, null, out var lp))
                {
                    var rect = _mapRt.rect;
                    float u = (lp.x - rect.xMin) / rect.width;
                    float v = (lp.y - rect.yMin) / rect.height;
                    Game.Waypoint = new Vector3(_ox + u * _side, 0f, _oz + v * _side);
                    Refresh();
                }
            }
        }

        private void Open()
        {
            _open = true;
            Game.SetMenuOwner(this, true); // the cursor arbiter frees/locks from the owner set (#413)
            Build();
        }

        private void Close()
        {
            _open = false;
            _weatherRaw = null;
            _frontMarks.Clear();
            Game.SetMenuOwner(this, false); // arbiter re-locks only once NO other panel is open (#413)
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }
        }

        private void Build()
        {
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }

            _canvas = UiKit.CreateCanvas("WorldMapUI");
            _canvas.sortingOrder = 60;
            UiNav.Enable(_canvas.gameObject); // pad: auto-focus the zoom / waypoint / close buttons (#1043)
            var root = _canvas.transform;

            UiKit.AddImage(root, 0, 0, 1920, 1080, UiKit.SolidSprite, new Color(0.02f, 0.04f, 0.08f, 0.92f));
            UiKit.AddLogo(root, 40, 24, 700, 40, L("ui.map.planet").ToUpperInvariant() + "  —  " + (string.IsNullOrEmpty(Game.LocationName) ? "?" : Game.ShownLocationName), 26);

            AddMapArea(root);
            var (ix, iy) = AddInfoPanel(root);
            AddMarkerEditor(root, ix, iy);
            AddIconLegend(root, ix);

            const float buttonsY = 938f;
            UiKit.AddButton(root, ix, buttonsY, 120, 50, "−", () => { _radius = Mathf.Min(640, _radius + 90); Build(); });
            UiKit.AddButton(root, ix + 140, buttonsY, 120, 50, "+", () => { _radius = Mathf.Max(60, _radius - 90); Build(); });
            UiKit.AddButton(root, ix + 300, buttonsY, 240, 50, L("ui.map.clear_waypoint"), () => { Game.Waypoint = null; Refresh(); });
            UiKit.AddButton(root, ix + 560, buttonsY, 200, 50, L("ui.action.close"), Close);

            Refresh();
        }

        /// <summary>The square map area on the left (the rendered texture) and the weather layer over it (#2178).</summary>
        private void AddMapArea(Transform root)
        {
            // Square map area on the left.
            const float A = 900f, ax = 40f, ay = 100f;
            UiKit.AddPanel(root, ax - 6, ay - 6, A + 12, A + 12, UiKit.Panel);
            var tex = BuildTexture();
            var go = new GameObject("Map", typeof(RectTransform));
            go.transform.SetParent(root, false);
            UiKit.Place(go, ax, ay, A, A);
            var raw = go.AddComponent<RawImage>();
            raw.texture = tex;
            _mapRt = go.GetComponent<RectTransform>();
            _mapSize = A;

            // #2178: the weather layer — the map's FIRST child, so every marker added by Refresh draws above it
            // (Refresh keeps it when it clears the markers).
            var wgo = new GameObject(WeatherLayerName, typeof(RectTransform));
            wgo.transform.SetParent(go.transform, false);
            UiKit.Place(wgo, 0, 0, A, A);
            _weatherRaw = wgo.AddComponent<RawImage>();
            _weatherRaw.raycastTarget = false;
            _weatherRaw.enabled = false;
            _frontMarks.Clear();
            _weatherSeen = -1;
            RequestBodyMap();
        }

        /// <summary>The info / legend panel on the right: its title, the weather switch and the truncating info text. Returns the panel's
        /// x and the y below the title.</summary>
        private (float ix, float iy) AddInfoPanel(Transform root)
        {
            // Info / legend panel on the right.
            UiKit.AddPanel(root, 980, 100, 900, 900, UiKit.Panel);
            float ix = 1010f, iy = 130f;
            UiKit.AddText(root, ix, iy, 840, 28, L("ui.map.legend"), 22, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Button weatherBtn = null;
            weatherBtn = UiKit.AddButton(root, ix + 640, iy - 4, 200, 36, WeatherToggleLabel(), () =>
            {
                MapWeatherLayer.On = !MapWeatherLayer.On; // #2178: the same remembered switch as the landing map
                if (weatherBtn != null && weatherBtn.GetComponentInChildren<Text>() is { } t)
                {
                    t.text = WeatherToggleLabel();
                }

                RefreshWeatherLayer();
            });
            iy += 40f;
            // Truncate (not Overflow): a long POI/beacon list must not run through the legend and buttons
            // below — the last visible line simply cuts off (#592; the layout-overflow class of bug).
            _info = UiKit.AddText(root, ix, iy, 840, 330, string.Empty, 20, UiKit.TextCol, TextAnchor.UpperLeft);
            _info.horizontalOverflow = HorizontalWrapMode.Wrap;
            _info.verticalOverflow = VerticalWrapMode.Truncate;
            return (ix, iy);
        }

        /// <summary>#1217: the named-marker editor row (label, icon, colour, shared, save here) and the panel of the marker rows.</summary>
        private void AddMarkerEditor(Transform root, float ix, float iy)
        {
            // Named markers (#1217): the editor row (save the current waypoint as a marker) and the per-marker
            // rows below it. The rows live in their own panel so Refresh can rebuild them without touching the
            // rest of the screen.
            float my = iy + 340f;
            UiKit.AddText(root, ix, my, 400, 26, L("ui.marker.title"), 20, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddText(root, ix + 400, my, 440, 26, L("ui.marker.full_hint"), 13, UiKit.CyanDim, TextAnchor.MiddleRight);
            my += 32f;
            UiKit.AddInput(root, ix, my, 250, 42, _markerDraft, v => _markerDraft = v, L("ui.marker.label_placeholder"));
            Button iconBtn = null;
            iconBtn = UiKit.AddButton(root, ix + 258, my, 130, 42, L("ui.marker.icon_" + _markerIcon), () =>
            {
                _markerIcon = (_markerIcon + 1) % MarkerIcons.Length;
                var t = iconBtn.GetComponentInChildren<Text>();
                if (t != null) { t.text = L("ui.marker.icon_" + _markerIcon); }
            });
            Button colBtn = null;
            colBtn = UiKit.AddButton(root, ix + 396, my, 130, 42, L(BlocksBeyondTheStars.Client.PlanetMarkerPalette.NameKeys[_markerColor]), () =>
            {
                _markerColor = (_markerColor + 1) % BlocksBeyondTheStars.Client.PlanetMarkerPalette.Colors.Length;
                var t = colBtn.GetComponentInChildren<Text>();
                if (t != null)
                {
                    t.text = L(BlocksBeyondTheStars.Client.PlanetMarkerPalette.NameKeys[_markerColor]);
                    t.color = BlocksBeyondTheStars.Client.PlanetMarkerPalette.Colors[_markerColor];
                }
            });
            {
                var t0 = colBtn.GetComponentInChildren<Text>();
                if (t0 != null) { t0.color = BlocksBeyondTheStars.Client.PlanetMarkerPalette.Colors[_markerColor]; }
            }

            Button sharedBtn = null;
            sharedBtn = UiKit.AddButton(root, ix + 534, my, 170, 42, L(_markerShared ? "ui.marker.shared" : "ui.marker.private"), () =>
            {
                _markerShared = !_markerShared;
                var t = sharedBtn.GetComponentInChildren<Text>();
                if (t != null) { t.text = L(_markerShared ? "ui.marker.shared" : "ui.marker.private"); }
            });
            var save = UiKit.AddButton(root, ix + 712, my, 128, 42, L("ui.marker.save_here"), SaveMarkerAtWaypoint);
            save.GetComponent<Image>().color = new Color(0.2f, 0.5f, 0.36f);
            my += 50f;

            var panelGo = new GameObject("MarkerRows", typeof(RectTransform));
            panelGo.transform.SetParent(root, false);
            UiKit.Place(panelGo, ix, my, 840, 210);
            _markerPanel = panelGo.GetComponent<RectTransform>();
        }

        /// <summary>The icon legend: every marker type the map draws, tinted its on-map colour (#592), six slots per row.</summary>
        private void AddIconLegend(Transform root, float ix)
        {
            // Icon legend — every marker type the map actually draws, each tinted its ON-MAP colour so the
            // legend explains the map instead of showing everything cyan (#592). Two rows; a fixed slot
            // width keeps DE labels from pushing the row past the panel.
            (string icon, string key, Color col)[] entries =
            {
                ("map_player", "ui.map.you", UiKit.Cyan),
                ("map_ship", "ui.hud.ship", new Color(0.5f, 0.9f, 1f)),
                ("map_waypoint", "ui.map.waypoint", new Color(1f, 0.85f, 0.3f)),
                ("map_beacon", "ui.beacon.default", new Color(1f, 0.72f, 0.2f)),
                ("map_base", "ui.base.default", new Color(0.36f, 0.82f, 0.86f)),
                ("map_pad", "ui.map.pad", new Color(0.5f, 0.9f, 0.6f)),
                ("map_settlement", "ui.map.settlement", new Color(0.5f, 0.95f, 0.6f)),
                ("map_ruin", "ui.map.ruin", new Color(0.65f, 0.6f, 0.55f)),
                ("map_lodge", "ui.map.kind_lodge", LodgeCol), // #2647: a wilderness hut
                ("map_ruin", "ui.map.kind_landmark", LandmarkCol), // #3496: a landmark
                ("map_base", "ui.map.kind_outpost", OutpostCol), // #2681: a pioneer's outpost (an NPC's base — the base icon in khaki gold)
                ("map_wreck", "ui.map.wreck", new Color(1f, 0.55f, 0.3f)),
                ("map_wreck", "ui.map.kind_giant_wreck", GiantWreckCol), // #3611: a giant ship wreck
                ("map_ruin", "ui.map.kind_civilization", CivilizationCol), // #3642: a lost civilization's site (WorldMap.Civilizations.cs)
                ("map_mark_danger", GuardianGiantKindKey, GuardianGiantCol), // #3676: a guardian giant (WorldMap.GuardianGiants.cs)
                ("map_station", "ui.map.other", new Color(0.8f, 0.8f, 0.9f)),
                (null, "poi.fragment", new Color(0.45f, 0.95f, 1f)), (null, "poi.guardian_core", GuardianCoreCol), // glyph-only rows (⦿, ◎ #1792)
                ("map_beacon", SpsTowerKindKey, SpsTowerCol), // #3893: a guide tower (WorldMap.SpsTowers.cs)
            };
            // Six slots per row of 140 px (the longest label at 15 px, "Netzfragment-Signal", wraps nowhere). The third row
            // (y 863–893) was full since #3676; #3893 opened a fourth (y 897–927), which moved the buttons below from
            // y=904 to y=938 — they end at y=988, still inside the panel (it ends at y=1000). A fifth row does not fit.
            const int perRow = 6;
            const float slotW = 140f, rowH = 34f;
            for (int li = 0; li < entries.Length; li++)
            {
                float lx = ix + (li % perRow) * slotW;
                float ly = 795f + (li / perRow) * rowH;
                var sprite = entries[li].icon != null ? UiKit.Icon(entries[li].icon) : null;
                if (sprite != null)
                {
                    UiKit.AddImage(root, lx, ly + 2f, 26, 26, UiKit.DiscSprite, DiscCol);
                    UiKit.AddImage(root, lx + 3f, ly + 5f, 20, 20, sprite, entries[li].col);
                    lx += 32f;
                }

                string legendLabel = entries[li].icon == null ? PoiLook(entries[li].key == "poi.guardian_core" ? "guardian_core" : "fragment_signal").glyph + " " + L(entries[li].key) : L(entries[li].key);
                UiKit.AddText(root, lx, ly, slotW - 36f, 30, legendLabel, 15, UiKit.CyanDim, TextAnchor.MiddleLeft);
            }
        }

        /// <summary>Player-centred surface render of the loaded chunks (fog where nothing is streamed).</summary>
        private Texture2D BuildTexture()
        {
            int r = _radius;
            _ox = Game.PlayerPosition.x - r;
            _oz = Game.PlayerPosition.z - r;
            _side = r * 2f;

            int step = Mathf.Max(1, Mathf.CeilToInt(_side / 360f));
            int size = Mathf.Clamp(Mathf.RoundToInt(_side / step), 16, 512);

            var height = new int[size * size];
            var block = new ushort[size * size];
            for (int i = 0; i < height.Length; i++)
            {
                height[i] = int.MinValue;
            }

            int n = WorldConstants.ChunkSize;
            int minY = int.MaxValue, maxY = int.MinValue;
            foreach (var kv in Game.World.Chunks)
            {
                var o = WorldConstants.ChunkOrigin(kv.Key);
                var c = kv.Value;
                // Round worlds: place the chunk at the scene X AND Z nearest the player so the map has no seam.
                float sxo = Game.SceneX(o.X);
                float szo = Game.SceneZ(o.Z);
                for (int lx = 0; lx < n; lx++)
                for (int lz = 0; lz < n; lz++)
                {
                    float wx = sxo + lx;
                    float wz = szo + lz;
                    int px = Mathf.FloorToInt((wx - _ox) / step), py = Mathf.FloorToInt((wz - _oz) / step);
                    if (px < 0 || px >= size || py < 0 || py >= size)
                    {
                        continue;
                    }

                    for (int ly = n - 1; ly >= 0; ly--)
                    {
                        if (!c.Get(lx, ly, lz).IsAir)
                        {
                            int wy = o.Y + ly, idx = py * size + px;
                            if (wy > height[idx])
                            {
                                height[idx] = wy;
                                block[idx] = c.Get(lx, ly, lz).Value;
                                if (wy < minY) minY = wy;
                                if (wy > maxY) maxY = wy;
                            }

                            break;
                        }
                    }
                }
            }

            float span = Mathf.Max(1, maxY - minY);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px2 = new Color[size * size];
            var fog = new Color(0.06f, 0.09f, 0.16f, 1f);

            // #1113: where the player HAS been but no chunk is loaded any more, the fog lifts to a
            // "remembered" tone instead of going dark — from the server's persisted bitmap (survives a
            // reload) plus the cells streamed live this session (chunks unload behind the player).
            var exploredFog = new Color(0.14f, 0.19f, 0.28f, 1f);
            int circ = Game.Circumference;
            BlocksBeyondTheStars.Networking.Messages.ExploredMapData explored = null;
            if (Game.StarMap != null && !string.IsNullOrEmpty(Game.StarMap.ActiveLocationId))
            {
                Game.ExploredMaps.TryGetValue(Game.StarMap.ActiveLocationId, out explored);
            }

            for (int i = 0; i < px2.Length; i++)
            {
                if (height[i] == int.MinValue)
                {
                    int cell = -1;
                    if (circ > 0)
                    {
                        float wx = _ox + ((i % size) + 0.5f) * step;
                        float wz = _oz + ((i / size) + 0.5f) * step;
                        cell = BlocksBeyondTheStars.Shared.World.ExploredMap.CellIndex(
                            WorldConstants.CanonicalChunkX(Mathf.FloorToInt(wx / WorldConstants.ChunkSize), circ),
                            WorldConstants.CanonicalChunkZ(Mathf.FloorToInt(wz / WorldConstants.ChunkSize), circ),
                            circ);
                    }

                    bool seen = cell >= 0
                        && (Game.SessionExploredCells.Contains(cell)
                            || (explored != null && BlocksBeyondTheStars.Shared.World.ExploredMap.GetBit(explored.Cells, cell)));
                    px2[i] = seen ? exploredFog : fog;
                    continue;
                }

                var col = MapColor(Game.Content.BlockById(new BlocksBeyondTheStars.Shared.Primitives.BlockId(block[i]))?.Key);
                float shade = Mathf.Lerp(0.55f, 1.1f, (height[i] - minY) / span);
                px2[i] = new Color(Mathf.Clamp01(col.r * shade), Mathf.Clamp01(col.g * shade), Mathf.Clamp01(col.b * shade), 1f);
            }

            tex.SetPixels(px2);
            tex.Apply();
            return tex;
        }

        private void Refresh()
        {
            if (_mapRt == null)
            {
                return;
            }

            // Clear old markers (children of the map) — the weather layer stays (#2178).
            for (int i = _mapRt.childCount - 1; i >= 0; i--)
            {
                if (_mapRt.GetChild(i).name == WeatherLayerName)
                {
                    continue;
                }

                Destroy(_mapRt.GetChild(i).gameObject);
            }

            // Ship + stations + waypoint as icons; player as a heading arrow. Sizes were 20–28 px before
            // #592 — with 1–10 % ink line icons that lit a handful of pixels; the bold set at ~1.5× reads.
            if (Game.ShipPosition.HasValue)
            {
                Marker(Game.ShipPosition.Value.x, Game.ShipPosition.Value.z, 32f, new Color(0.5f, 0.9f, 1f), "▣", "map_ship");
            }

            if (Game.Waypoint.HasValue)
            {
                Marker(Game.Waypoint.Value.x, Game.Waypoint.Value.z, 36f, new Color(1f, 0.85f, 0.3f), "✛", "map_waypoint");
            }

            // World POIs (settlements, …) from the server.
            var poiLines = new System.Text.StringBuilder();
            if (Game.PlanetPois != null)
            {
                foreach (var p in Game.PlanetPois)
                {
                    var (glyph, col, icon) = PoiLook(p.Type);
                    col = GuardianGiantTint(p, col); // #3676: a giant lying, awake or defeated (WorldMap.GuardianGiants.cs)
                    if (p.Type != TraderShipPoi)
                    {
                        Marker(p.X, p.Z, 36f, col, glyph, icon); // a landed trader's marker is drawn after the pads (#1904)
                    }

                    float d = GroundDistance(p.X, p.Z);
                    poiLines.Append($"\n{glyph} {p.Name}  —  {Mathf.RoundToInt(d)} m");
                }
            }

            // Player-placed radio beacons (item 37): a distinct amber star + the typed label beside it.
            if (Game.Beacons != null)
            {
                var beaconCol = new Color(1f, 0.72f, 0.2f);
                foreach (var b in Game.Beacons)
                {
                    var bc = b.Alarm ? new Color(1f, 0.25f, 0.2f) : beaconCol; // #2053: an alarmed beacon reads red on the map too
                    Marker(b.X, b.Z, 32f, bc, "✦", "map_beacon");
                    string name = string.IsNullOrEmpty(b.Label) ? L("ui.beacon.default") : b.Label;
                    MarkerLabel(b.X, b.Z, name, bc);
                    float bd = GroundDistance(b.X, b.Z);
                    poiLines.Append($"\n✦ {name}  —  {Mathf.RoundToInt(bd)} m");
                }
            }

            // Named markers + pings (#1217): own + shared, icon in its palette colour, label beside it.
            if (Game.Markers != null)
            {
                foreach (var m in Game.Markers)
                {
                    if (m == null)
                    {
                        continue;
                    }

                    if (StoryMarkerText.IsStory(m))
                    {
                        // #2570: VEGA's help marker of an open story step — a steady goal flag (it stays until the step is
                        // done or skipped), labelled with the step's objective and listed with its distance.
                        string goal = StoryMarkerLabel(m);
                        Marker(m.X, m.Z, 38f, StoryTargetCol, "⚑", "map_mark_flag");
                        MarkerLabel(m.X, m.Z, goal, StoryTargetCol);
                        poiLines.Append($"\n⚑ {goal}  —  {Mathf.RoundToInt(GroundDistance(m.X, m.Z))} m");
                        continue;
                    }

                    if (WishPlaceText.IsWish(m))
                    {
                        // #2714: the village of a held wish — where it is handed over: a heart in the gold of the wish marks,
                        // "Wish · Testville", listed with its distance until the wish is handed over.
                        string wishPlace = WishPlaceText.MapLabel(m, L);
                        Marker(m.X, m.Z, 34f, WishVillageCol, "♥", "map_mark_heart");
                        MarkerLabel(m.X, m.Z, wishPlace, WishVillageCol);
                        poiLines.Append($"\n♥ {wishPlace}  —  {Mathf.RoundToInt(GroundDistance(m.X, m.Z))} m");
                        continue;
                    }

                    if (m.Ping)
                    {
                        // A ping pulses: it must jump out for its 30 seconds, then it is gone.
                        float pulse = 34f + 6f * Mathf.Sin(Time.time * 6f);
                        Marker(m.X, m.Z, pulse, new Color(1f, 0.9f, 0.4f), "✹", "map_mark_star");
                        MarkerLabel(m.X, m.Z, StoryMarkerText.PingLabel(m.OwnerId, L), new Color(1f, 0.9f, 0.4f)); // #2570: localized
                        continue;
                    }

                    var mc = BlocksBeyondTheStars.Client.PlanetMarkerPalette.Colors[Mathf.Clamp(m.Color, 0, BlocksBeyondTheStars.Client.PlanetMarkerPalette.Colors.Length - 1)];
                    string micon = MarkerIcons[Mathf.Clamp(m.Icon, 0, MarkerIcons.Length - 1)];
                    Marker(m.X, m.Z, 32f, mc, "◆", micon);
                    string mname = string.IsNullOrEmpty(m.Label) ? L("ui.marker.default") : m.Label;
                    MarkerLabel(m.X, m.Z, mname, mc);
                }
            }

            RefreshMarkerRows();

            // Player-placed beam blocks (teleporter pads): a cyan ring + the typed name beside it.
            if (Game.Beams != null)
            {
                var beamCol = new Color(0.28f, 0.85f, 1f);
                foreach (var b in Game.Beams)
                {
                    Marker(b.X, b.Z, 32f, beamCol, "⊕", "map_beacon");
                    string name = string.IsNullOrEmpty(b.Name) ? L("ui.beam.default") : b.Name;
                    MarkerLabel(b.X, b.Z, name, beamCol);
                    float bd = GroundDistance(b.X, b.Z);
                    poiLines.Append($"\n⊕ {name}  —  {Mathf.RoundToInt(bd)} m");
                }
            }

            // Player-founded bases (Grundstein): a house glyph at the base core + the base name beside it. #2997: the server
            // sends own and allied bases and the ones this player discovered — teal = own, green = an ally's, amber = someone
            // else's (with the owner's name, so a found base says whose it is).
            if (Game.Bases != null)
            {
                foreach (var bp in Game.Bases)
                {
                    bool own = bp.OwnerId == Game.LocalPlayerId; // (an older server sends relation 0 for every base)
                    var baseCol = own ? new Color(0.36f, 0.82f, 0.86f)
                        : bp.Relation == BlocksBeyondTheStars.Networking.Messages.NetBase.RelationAlly ? new Color(0.45f, 0.9f, 0.5f)
                        : new Color(1f, 0.72f, 0.3f);
                    Marker(bp.X, bp.Z, 36f, baseCol, "⌂", "map_base");
                    string name = string.IsNullOrEmpty(bp.Name) ? L("ui.base.default") : bp.Name;
                    if (!own && !string.IsNullOrEmpty(bp.OwnerId))
                    {
                        name += " (" + bp.OwnerId + ")";
                    }

                    MarkerLabel(bp.X, bp.Z, name, baseCol);
                    float bd = GroundDistance(bp.X, bp.Z);
                    poiLines.Append($"\n⌂ {name}  —  {Mathf.RoundToInt(bd)} m");
                }
            }

            // Landing pads: the body's communal pads and the pads built at its bases (#3070) — WorldMap.BasePads.cs.
            DrawLandingPads(poiLines);

            // A landed trader ship (#1904): live while it is parked here, at its pilot. Drawn after the pads so its
            // own (red, occupied) pad marker a few blocks away never covers it, and named like a beacon — the ship
            // icon alone would read as your own ship in another colour.
            if (Game.PlanetPois != null)
            {
                foreach (var p in Game.PlanetPois)
                {
                    if (p.Type == TraderShipPoi)
                    {
                        var (tglyph, tcol, ticon) = PoiLook(p.Type);
                        Marker(p.X, p.Z, 36f, tcol, tglyph, ticon);
                        MarkerLabel(p.X, p.Z, p.Name, tcol);
                    }
                }
            }

            // Ship station tiles (workshop / lab / medbay / …) as small dots.
            if (Game.Stations != null)
            {
                foreach (var s in Game.Stations)
                {
                    Marker(s.X, s.Z, 14f, new Color(0.55f, 0.8f, 1f, 0.85f), "•");
                }
            }

            // Player arrow (rotated to heading; the arrowhead icon points north / +Z).
            var pa = Marker(Game.PlayerPosition.x, Game.PlayerPosition.z, 44f, UiKit.Cyan, "▲", "map_player");
            if (pa != null)
            {
                pa.transform.localRotation = Quaternion.Euler(0, 0, -Game.PlayerYaw);
            }

            string wp = Game.Waypoint.HasValue
                ? $"\n{L("ui.map.waypoint")}: {Mathf.RoundToInt(GroundDistance(Game.Waypoint.Value.x, Game.Waypoint.Value.z))} m"
                : string.Empty;
            if (_info != null)
            {
                string pois = poiLines.Length > 0 ? $"\n\n{L("ui.map.pois")}:{poiLines}" : string.Empty;
                // #2178: the weather where you stand (the server's own reading for your position).
                var env = Game.Environment;
                string weatherHere = env != null && !env.SpaceSky && !string.IsNullOrEmpty(env.Weather)
                    ? $"\n{L("ui.map.weather_here")}: {WeatherLook.Glyph(env.Weather)} {L("weather." + env.Weather)}"
                    : string.Empty;
                _info.text =
                    // #2993: the world's own block coordinates (the scene position runs on as the player laps the world).
                    $"{L("ui.map.you")}: {CoordinateText.Format(Game.PlayerPosition.x, Game.PlayerPosition.y, Game.PlayerPosition.z, Game.Circumference)}\n" +
                    $"{L("ui.map.scale")}: ±{_radius} m{weatherHere}\n" +
                    $"{L("ui.map.click_hint")}{wp}{pois}";
            }
        }

        private string WeatherToggleLabel()
            => "☁ " + (MapWeatherLayer.On ? L("ui.map.weather_on") : L("ui.map.weather_off"));

        /// <summary>Asks for the body's planet map (shared with the landing-pad map's bake, off the main thread) — the
        /// biome and height per region the weather layer projects onto (#2178).</summary>
        private void RequestBodyMap()
        {
            _bodyMap = null;
            _bodyId = null;
            var map = Game.StarMap;
            var env = Game.Environment;
            if (map?.Systems == null || env == null || Game.Content == null)
            {
                return;
            }

            foreach (var sys in map.Systems)
            {
                foreach (var body in sys.Bodies)
                {
                    if (body.Id != map.ActiveLocationId)
                    {
                        continue;
                    }

                    var planet = Game.Content.GetPlanet(body.PlanetType ?? string.Empty);
                    if (planet == null || planet.Void)
                    {
                        return; // a station deck or ship cabin has no weather to map
                    }

                    int circ = BodySize.CircumferenceOf(body); // #2691: the server's size of the body
                    var request = WorldMinimap.MakeRequest(Game.Content, Game.Atlas, Game.WorldSeed,
                        PlanetOrbitLook.LocationKeyFor(sys.Name, body.Name), body.PlanetType, circ, 256, 128, body.Id,
                        Game.TerrainContinents, Game.TerrainGeneration, body.Kind == "Moon" && planet.IsAirless,
                        Game.TerrainLavaCoreVolcanoes);
                    string id = body.Id;
                    _bodyId = id;
                    WorldMinimap.Request(request, (_, data) =>
                    {
                        if (_bodyId != id)
                        {
                            return;
                        }

                        _bodyMap = data;
                        _weatherSeen = -1;
                        if (_open)
                        {
                            RefreshWeatherLayer();
                        }
                    }, priority: 15);
                    return;
                }
            }
        }

        /// <summary>Paints the weather layer over the shown region: each cell runs the shared per-position formula
        /// (the world episode + the biome's offset + fronts at their TRUE width + the summit rule) on the body map's
        /// biome and height — the same weather the server reports there. Front centres crossing the region get a
        /// drift arrow at the top edge.</summary>
        private void RefreshWeatherLayer()
        {
            if (_weatherRaw == null || Game == null)
            {
                return;
            }

            _weatherSeen = Game.SystemWeather.Version;
            bool on = MapWeatherLayer.On;
            foreach (var mark in _frontMarks)
            {
                if (mark != null)
                {
                    Destroy(mark);
                }
            }

            _frontMarks.Clear();
            var bodyMap = _bodyMap;
            if (bodyMap == null || !PlanetWeatherVisuals.TryBodyWeather(Game, _bodyId, out var bw))
            {
                _weatherRaw.enabled = false;
                return;
            }

            var planet = Game.Content?.GetPlanet(Game.Environment?.Biome ?? string.Empty);
            double now = Time.realtimeSinceStartupAsDouble;
            var fronts = Game.SystemWeather.Fronts(bw, now, bodyMap.Circumference);
            var episode = SystemWeatherState.Episode(bw);
            double days = Game.SystemWeather.SystemTimeDays(now);
            double cloudLine = BlocksBeyondTheStars.Shared.Weather.WeatherProjection.CloudLineY(planet);
            bool ladder = BlocksBeyondTheStars.Shared.Weather.WeatherCatalog.Find(episode.State)?.IsLadder ?? true;
            var atm = OrbitLook.For(planet, Game.WorldSeed, _bodyId, Game.TerrainGeneration); // #2692: the save's generation
            var noise = PlanetWeatherVisuals.Noise(_bodyId.GetHashCode());

            const int n = WeatherCells;
            if (_weatherTex == null)
            {
                _weatherTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "WorldMapWeather",
                };
                _weatherBuf = new Color32[n * n];
            }

            int circ = Mathf.Max(1, bodyMap.Circumference), latP = Mathf.Max(1, bodyMap.LatitudePeriod);
            for (int cy = 0; cy < n; cy++)
            {
                float wz = _oz + (cy + 0.5f) / n * _side;
                float lat = Mathf.Repeat(wz + latP * 0.5f, latP) / latP;
                int my = Mathf.Clamp((int)(lat * bodyMap.Height), 0, bodyMap.Height - 1);
                for (int cx = 0; cx < n; cx++)
                {
                    float wx = Mathf.Repeat(_ox + (cx + 0.5f) / n * _side, circ);
                    int mx = Mathf.Clamp((int)(wx / circ * bodyMap.Width), 0, bodyMap.Width - 1);
                    int mi = my * bodyMap.Width + mx;
                    int offset = ladder ? BlocksBeyondTheStars.Shared.Weather.WeatherProjection.BiomeOffset(Game.WorldSeed, bodyMap.Biomes[mi], days) : 0;
                    int boost = ladder ? BlocksBeyondTheStars.Shared.Weather.WeatherProjection.FrontBoost(fronts, wx, circ) : 0;
                    bool summit = ladder && bodyMap.Heights[mi] + 1 > cloudLine;
                    var (state, _) = BlocksBeyondTheStars.Shared.Weather.WeatherProjection.At(episode, offset, boost, summit);
                    var tint = PlanetWeatherVisuals.Rgb32(WeatherLook.OrbitTint(state, bw.Precip, atm.CloudRgb, bodyMap.GroundRgb, bodyMap.FloraRgb));
                    float nz = noise[(cy % PlanetWeatherVisuals.ShellH) * PlanetWeatherVisuals.ShellW + (cx * 2) % PlanetWeatherVisuals.ShellW];
                    float a = PlanetWeatherVisuals.MapSeverity(state) * (0.55f + 0.45f * nz) * 0.8f;
                    tint.a = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    _weatherBuf[cy * n + cx] = tint;
                }
            }

            _weatherTex.SetPixels32(_weatherBuf);
            _weatherTex.Apply(false);
            _weatherRaw.texture = _weatherTex;
            _weatherRaw.enabled = on;

            if (!on)
            {
                return;
            }

            string frontWord = L("ui.map.weather_front");
            foreach (var f in fronts)
            {
                float rel = Mathf.Repeat((float)f.CenterX - _ox, circ);
                if (rel > _side)
                {
                    continue; // this front's centre is elsewhere on the planet
                }

                float x = rel / _side * _mapSize;
                string text = f.Drift < 0 ? $"◀ {frontWord}" : $"{frontWord} ▶";
                var t = UiKit.AddText(_weatherRaw.transform, Mathf.Clamp(x - 60f, 0f, _mapSize - 120f), 4f, 120f, 22f, text, 15,
                    new Color(1f, 1f, 1f, 0.92f), TextAnchor.UpperCenter, FontStyle.Bold);
                t.raycastTarget = false;
                _frontMarks.Add(t.gameObject);
            }
        }

        /// <summary>Ground (XZ) distance from the player, the short way round both wrap seams (torus).</summary>
        private float GroundDistance(float wx, float wz)
        {
            float dx = Game.SceneX(wx) - Game.PlayerPosition.x;
            float dz = Game.SceneZ(wz) - Game.PlayerPosition.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static (string glyph, Color col, string icon) PoiLook(string type) => type switch
        {
            "settlement" => ("⌂", new Color(0.5f, 0.95f, 0.6f), "map_settlement"),
            "settlement_ruin" => ("⌂", new Color(0.65f, 0.6f, 0.55f), "map_ruin"),
            "vault_ruin" => ("◆", new Color(0.8f, 0.7f, 0.95f), "map_ruin"),
            "wreck" => ("✖", new Color(1f, 0.55f, 0.3f), "map_wreck"),
            "treasure" => ("◈", new Color(1f, 0.8f, 0.25f), null), // NPC-hint reveal; no icon yet → glyph renders
            "fragment_signal" => ("⦿", new Color(0.45f, 0.95f, 1f), null), // VEGA's net-fragment signal (#1109); glyph fallback
            "bandit_camp" => ("⚑", new Color(1f, 0.45f, 0.35f), null), // bounty-mission reveal (#730); glyph fallback
            "factory" => ("⚒", new Color(1f, 0.7f, 0.45f), "map_station"), // no map_factory art yet — the station icon reads industrial
            "landing" => ("⊕", new Color(0.5f, 0.85f, 1f), "map_pad"),
            "rail_station" => ("◆", new Color(1f, 0.62f, 0.2f), "map_station"), // #2125: an intercity station — the station icon in the rail stops' amber
            "guardian_station" => ("◆", new Color(1f, 0.25f, 0.2f), "map_station"), // #4505: a Guardian station — the station icon in Guardian red
            "alien_shrine" => ("✶", new Color(0.55f, 1f, 0.6f), null), // #1129 one-of-a-kind site; glyph fallback
            "observatory" => ("◉", new Color(0.7f, 0.85f, 1f), null), // #1129 one-of-a-kind site; glyph fallback
            "guardian_core" => ("◎", GuardianCoreCol, null), // the finale's one aperture (#1792) — no icon art yet; glyph
            TraderShipPoi => ("⚖", TraderShipCol, "map_ship"), // a landed trader ship's pilot (#1904) — the ship icon in trade gold
            HunterShuttlePoi => ("⚠", HunterShuttleCol, "map_ship"), // #3097: a hunter shuttle's robot camp — the ship icon in Guardian red
            "lodge" => ("⌂", LodgeCol, "map_lodge"), // #2647: a wilderness hut ("Tilda's hut") — a log cabin in warm wood brown
            "landmark" => ("♜", LandmarkCol, "map_ruin"), // #3496: a giant building — the ruin icon in pale gold
            BlocksBeyondTheStars.Shared.Definitions.GiantShipRules.MapType => ("✖", GiantWreckCol, "map_wreck"), // #3611: a giant ship wreck — the wreck icon in hull steel blue
            BlocksBeyondTheStars.Client.Core.CivilizationText.MapType => CivilizationLook, // #3642: a lost civilization's site — the ruin icon in verdigris
            BlocksBeyondTheStars.Shared.Definitions.GuardianGiantRules.PoiType => GuardianGiantLook, // #3676: a found guardian giant — the danger mark in Guardian red
            BlocksBeyondTheStars.Shared.Definitions.SpsTowerRules.MapType => SpsTowerLook, // #3893: a guide tower — the beacon icon in the sky-lights' blue (WorldMap.SpsTowers.cs)
            "outpost" => ("⌂", OutpostCol, "map_base"), // #2681: a pioneer's outpost ("Mira's outpost") — an NPC's base, in sand
            _ => ("◆", new Color(0.8f, 0.8f, 0.9f), "map_station"),
        };

        /// <summary>#3496: the colour of a landmark (one giant authored building, usually a ruin) — a pale gold, apart from
        /// the fallen settlement's grey-brown (the same icon) and the hut's wood brown.</summary>
        public static readonly Color LandmarkCol = new Color(0.95f, 0.84f, 0.45f);

        /// <summary>#3611: the colour of a giant ship wreck on a planet — a hull steel blue, apart from the small crashed wreck's
        /// orange (the same icon) and the ship's and landing pads' lighter cyan.</summary>
        public static readonly Color GiantWreckCol = new Color(0.48f, 0.62f, 1f);

        /// <summary>#2647: the colour of a lodge (a small inhabited hut out in the wilderness) — a warm wood brown, apart from
        /// the ruin's grey-brown, the wreck's orange and the factory's pale amber.</summary>
        public static readonly Color LodgeCol = new Color(0.80f, 0.55f, 0.30f);

        /// <summary>#2681: the colour of a pioneer outpost (a player-like NPC's small base) — a muted sand, apart from the
        /// player bases' cyan (the same icon), the hut's wood brown and the trader ship's saturated gold.</summary>
        public static readonly Color OutpostCol = new Color(0.84f, 0.76f, 0.56f);

        /// <summary>The Guardian core marker's colour (#1792) — shared with the HUD compass line so the two read as one
        /// thing. Hot rose: nothing else on the map or the dial uses it.</summary>
        public static readonly Color GuardianCoreCol = new Color(1f, 0.32f, 0.5f);

        /// <summary>The colour of VEGA's story help marker (#2570) — a soft violet no other map marker or compass blip uses,
        /// shared with its compass blip and caption.</summary>
        public static readonly Color StoryTargetCol = new Color(0.78f, 0.6f, 1f);

        /// <summary>#2714: the colour of a held wish's village — the gold of the "!"/"?" over a villager with a wish.</summary>
        public static readonly Color WishVillageCol = new Color(1.00f, 0.82f, 0.22f);

        /// <summary>#2570: the label of VEGA's story help marker — the step's objective, resolved like the objective chip's (a
        /// key of a story this client lacks reads as the neutral note), else the localized "Goal".</summary>
        private string StoryMarkerLabel(BlocksBeyondTheStars.Networking.Messages.NetMarker m)
            => StoryMarkerText.Label(m,
                (key, pack) => Game?.Localizer != null
                    ? Game.UnknownStories.Text(key, pack, L, k => Game.Localizer.Has(k), Game.HasStoryPack)
                    : L(key),
                L);

        /// <summary>POI type of a landed trader ship (#1904) — the server's live marker at the pilot, gone on lift-off.</summary>
        public const string TraderShipPoi = "trader_ship";

        /// <summary>The landed trader ship's marker colour (#1904) — a saturated trade gold, shared with its HUD
        /// compass blip. Paired with the ship icon, which only your own ship otherwise wears (in cyan).</summary>
        public static readonly Color TraderShipCol = new Color(1f, 0.78f, 0.1f);

        /// <summary>#3097: POI type of a hunter shuttle's robot camp — the server's live marker, gone once its Guardian bays
        /// are mined.</summary>
        public const string HunterShuttlePoi = "hunter_shuttle";

        /// <summary>#3097: the camp's marker colour — the Guardian machines' red, shared with its HUD compass blip.</summary>
        public static readonly Color HunterShuttleCol = new Color(1f, 0.3f, 0.25f);

        /// <summary>A map marker: a generated HUD ICON when one exists (uGUI icon pass), else the unicode
        /// glyph as fallback — both tinted with the marker colour, drawn on a dark backing disc so the
        /// marker separates from the terrain texture (#592). The icons are pure WHITE ink, so the tint
        /// renders exactly the marker colour (the old cyan-ink set multiplied red tints into grey).</summary>
        private Graphic Marker(float wx, float wz, float size, Color color, string glyph, string icon = null)
        {
            // Round worlds: map the marker's world X/Z to the scene spot nearest the player (no seam on the map).
            float u = (Game.SceneX(wx) - _ox) / _side, v = (Game.SceneZ(wz) - _oz) / _side;
            if (u < 0f || u > 1f || v < 0f || v > 1f)
            {
                return null;
            }

            size *= MarkerScale;

            // Anchor object at the map spot; the disc + icon are children so a caller can rotate the
            // returned graphic (player heading) without the anchor moving.
            var go = new GameObject("Marker", typeof(RectTransform));
            go.transform.SetParent(_mapRt, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(u, v);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);

            float d = size * 1.3f;
            var disc = UiKit.AddImage(go.transform, -(d - size) / 2f, -(d - size) / 2f, d, d, UiKit.DiscSprite, DiscCol);
            disc.raycastTarget = false;

            var sprite = icon != null ? UiKit.Icon(icon) : null;
            if (sprite != null)
            {
                // Centre pivot (not UiKit.Place's top-left) so the player-heading rotation spins in place.
                var igo = new GameObject("Icon", typeof(RectTransform));
                igo.transform.SetParent(go.transform, false);
                var irt = igo.GetComponent<RectTransform>();
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = irt.offsetMax = Vector2.zero;
                var img = igo.AddComponent<Image>();
                img.sprite = sprite;
                img.color = color;
                img.raycastTarget = false;
                return img;
            }

            var tgo = new GameObject("Glyph", typeof(RectTransform));
            tgo.transform.SetParent(go.transform, false);
            var trt = tgo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var t = tgo.AddComponent<Text>();
            t.font = UiKit.Font;
            t.text = glyph;
            t.fontSize = Mathf.RoundToInt(size);
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Draws a small text label centred just below a marker's world position (beacon names).</summary>
        private void MarkerLabel(float wx, float wz, string text, Color color)
        {
            float u = (Game.SceneX(wx) - _ox) / _side, v = (Game.SceneZ(wz) - _oz) / _side;
            if (u < 0f || u > 1f || v < 0f || v > 1f)
            {
                return;
            }

            var go = new GameObject("MarkerLabel", typeof(RectTransform));
            go.transform.SetParent(_mapRt, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(u, v);
            rt.pivot = new Vector2(0.5f, 1f);            // hang the text below the glyph
            rt.anchoredPosition = new Vector2(0f, -20f * MarkerScale); // clears the bigger #592 markers
            rt.sizeDelta = new Vector2(140f, 18f);
            var t = go.AddComponent<Text>();
            t.font = UiKit.Font;
            t.text = text;
            t.fontSize = 14;
            t.color = color;
            t.alignment = TextAnchor.UpperCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>Draws a landing-pad glyph (item 38). In view → at its true spot; out of view → pinned to the
        /// map border in the pad's direction (smaller + dimmer), so a far pad is still findable on the local map.</summary>
        private void PadMarker(float wx, float wz, Color color)
        {
            float u = (Game.SceneX(wx) - _ox) / _side, v = (Game.SceneZ(wz) - _oz) / _side;
            bool clamped = u < 0f || u > 1f || v < 0f || v > 1f;
            if (clamped)
            {
                float dx = u - 0.5f, dz = v - 0.5f;
                float m = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
                if (m > 0.0001f) { dx *= 0.47f / m; dz *= 0.47f / m; }
                u = 0.5f + dx;
                v = 0.5f + dz;
            }

            var go = new GameObject("PadMarker", typeof(RectTransform));
            go.transform.SetParent(_mapRt, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(u, v);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            float size = (clamped ? 22f : 32f) * MarkerScale;
            rt.sizeDelta = new Vector2(size, size);
            var tint = clamped ? new Color(color.r, color.g, color.b, 0.7f) : color;

            float d = size * 1.3f;
            var discCol = clamped ? new Color(DiscCol.r, DiscCol.g, DiscCol.b, DiscCol.a * 0.7f) : DiscCol;
            UiKit.AddImage(go.transform, -(d - size) / 2f, -(d - size) / 2f, d, d, UiKit.DiscSprite, discCol)
                .raycastTarget = false;

            var sprite = UiKit.Icon("map_pad");
            if (sprite != null)
            {
                var igo = new GameObject("Icon", typeof(RectTransform));
                igo.transform.SetParent(go.transform, false);
                var irt = igo.GetComponent<RectTransform>();
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = irt.offsetMax = Vector2.zero;
                var img = igo.AddComponent<Image>();
                img.sprite = sprite;
                img.color = tint;
                img.raycastTarget = false;
                return;
            }

            var tgo = new GameObject("Glyph", typeof(RectTransform));
            tgo.transform.SetParent(go.transform, false);
            var trt = tgo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var t = tgo.AddComponent<Text>();
            t.font = UiKit.Font;
            t.text = "⊕";
            t.fontSize = Mathf.RoundToInt(size * 0.9f);
            t.color = tint;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        public static Color MapColor(string key)
        {
            switch (key)
            {
                case "grass": return new Color(0.30f, 0.55f, 0.25f);
                case "dirt": return new Color(0.45f, 0.33f, 0.20f);
                case "stone": return new Color(0.50f, 0.50f, 0.52f);
                case "sand": return new Color(0.80f, 0.72f, 0.45f);
                case "red_sand": return new Color(0.76f, 0.38f, 0.22f); // #4018: Mars
                case "red_rock": return new Color(0.56f, 0.25f, 0.17f);
                case "mud": return new Color(0.35f, 0.28f, 0.20f);
                case "basalt": return new Color(0.24f, 0.24f, 0.27f);
                case "ice": return new Color(0.72f, 0.86f, 0.95f);
                case "water": return new Color(0.20f, 0.40f, 0.70f);
                case "lava": return new Color(0.85f, 0.40f, 0.15f);
                case "crystal": return new Color(0.50f, 0.75f, 0.90f);
                case "iron_wall": return new Color(0.55f, 0.57f, 0.62f);
                case null: return new Color(0.4f, 0.4f, 0.4f);
                default:
                    if (key.StartsWith("flora")) return new Color(0.34f, 0.6f, 0.32f);
                    if (key.EndsWith("_ore")) return new Color(0.55f, 0.5f, 0.42f);
                    return new Color(0.42f, 0.42f, 0.46f);
            }
        }

        /// <summary>Saves the current click-waypoint as a named marker (#1217) with the editor's label, icon,
        /// colour and shared flag. Without a waypoint the hint text explains the flow instead.</summary>
        private void SaveMarkerAtWaypoint()
        {
            if (Game?.Network == null)
            {
                return;
            }

            if (!Game.Waypoint.HasValue)
            {
                Game.ShowMessage(L("ui.marker.none"));
                return;
            }

            var wp = Game.Waypoint.Value;
            Game.Network.SendMarkerSet(string.Empty, wp.x, Game.PlayerPosition.y, wp.z, _markerDraft, _markerIcon, _markerColor, _markerShared);
            _markerDraft = string.Empty;
        }

        /// <summary>Rebuilds the per-marker rows (icon · label · distance · Navigate · Delete for own ones) —
        /// called from Refresh, so a change the server pushes lands on the next map redraw.</summary>
        private void RefreshMarkerRows()
        {
            if (_markerPanel == null)
            {
                return;
            }

            for (int i = _markerPanel.childCount - 1; i >= 0; i--)
            {
                Destroy(_markerPanel.GetChild(i).gameObject);
            }

            var markers = Game.Markers;
            // Pings and VEGA's story marker (#2570, also flagged Ping) are not listed — with nothing else the hint stays.
            if (markers == null || System.Array.TrueForAll(markers, mk => mk == null || mk.Ping))
            {
                UiKit.AddText(_markerPanel, 0, 0, 840, 60, L("ui.marker.none"), 15, UiKit.CyanDim, TextAnchor.UpperLeft);
                return;
            }

            float y = 0f;
            string me = Game.LocalPlayerId ?? string.Empty;
            foreach (var m in markers)
            {
                if (m == null || m.Ping || y > 170f)
                {
                    continue; // pings live on the map itself; overflow rows are simply not listed
                }

                // #2714: a held wish's village is listed for its "Navigate" — never "Delete" (it goes with the wish).
                bool wishPlace = WishPlaceText.IsWish(m);
                var mc = wishPlace
                    ? WishVillageCol
                    : BlocksBeyondTheStars.Client.PlanetMarkerPalette.Colors[Mathf.Clamp(m.Color, 0, BlocksBeyondTheStars.Client.PlanetMarkerPalette.Colors.Length - 1)];
                var sprite = UiKit.Icon(wishPlace ? "map_mark_heart" : MarkerIcons[Mathf.Clamp(m.Icon, 0, MarkerIcons.Length - 1)]);
                if (sprite != null)
                {
                    UiKit.AddImage(_markerPanel, 0, y + 8, 24, 24, sprite, mc);
                }

                bool mine = m.OwnerId == me;
                string label = wishPlace ? WishPlaceText.MapLabel(m, L)
                    : string.IsNullOrEmpty(m.Label) ? L("ui.marker.default") : m.Label;
                if (!mine)
                {
                    label += "  ·  " + L("ui.marker.by").Replace("{name}", m.OwnerId);
                }

                UiKit.AddText(_markerPanel, 32, y + 4, 430, 32, label, 16, mine ? UiKit.TextCol : UiKit.CyanDim, TextAnchor.MiddleLeft);
                UiKit.AddText(_markerPanel, 464, y + 4, 90, 32, $"{Mathf.RoundToInt(GroundDistance(m.X, m.Z))} m", 15, UiKit.CyanDim, TextAnchor.MiddleRight);
                var mx = m.X;
                var mz = m.Z;
                UiKit.AddButton(_markerPanel, 566, y + 2, 140, 36, L("ui.marker.nav"), () => { Game.Waypoint = new Vector3(mx, 0f, mz); Refresh(); });
                if (mine && !wishPlace)
                {
                    string mid = m.Id;
                    var del = UiKit.AddButton(_markerPanel, 714, y + 2, 120, 36, L("ui.marker.delete"), () => Game.Network?.SendMarkerRemove(mid));
                    del.GetComponent<Image>().color = new Color(0.5f, 0.28f, 0.24f);
                }

                y += 42f;
            }
        }

        private string L(string k) => Game?.Localizer?.Get(k) ?? k;

        private void OnDisable()
        {
            if (_open)
            {
                Close();
            }
        }
    }
}
