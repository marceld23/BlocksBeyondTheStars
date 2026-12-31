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
    /// A toggleable (key <b>M</b>) full-screen planet map, distinct from the star map (Tab→Map): the whole planet from above,
    /// moved and zoomed in <see cref="PlanetMapView"/>, sharp where the player has been, veiled where nobody has looked. This
    /// class says what is marked on it — the player (with heading), the ship, places, pads, markers, a click-to-set waypoint
    /// (which the HUD compass then points to) — and holds the panel beside it. uGUI on a DPI-independent canvas.
    /// </summary>
    public sealed partial class WorldMap : MonoBehaviour
    {
        public GameBootstrap Game;

        private Canvas _canvas;
        private PlanetMapView _view;    // the map itself: its window, its layers and the marks on it
        private Text _info;
        private string _infoRest = string.Empty; // everything below the scale line
        private Text _hint;
        private InputDeviceKind _hintFor;
        private Button _toShip;
        private PlanetMapView.Mark _you;
        private bool _open;
        private bool _drawnAirborne;
        private object _poisDrawn, _markersDrawn, _beaconsDrawn, _beamsDrawn, _basesDrawn, _rowsDrawn; // the lists the marks were made from

        // Markers scale with the player's UI-scale setting (#592). The CANVAS must stay absolute-1920
        // (a scaled full-screen layout would run off-screen, #483) — marker size is not layout though,
        // so it alone follows the accessibility setting.
        private static float MarkerScale => UiKit.UserScale;

        /// <summary>The dark backing disc behind every marker icon — the contrast separation that keeps
        /// a marker readable over any terrain colour (#592).</summary>
        internal static readonly Color DiscCol = new Color(0.01f, 0.03f, 0.07f, 0.78f);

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

            if (_open)
            {
                WatchOpenMap();
            }

            // Not while the death/ship-destruction prompt is up — confirming it would otherwise reveal a
            // still-open map (#413 N6). The toggle is the rebindable PlanetMap action (default M) so the
            // touch MAP button and the context-actions list reach it as well (#1042).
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
        }

        /// <summary>What happens while the map is open: another world closes it, new marks from the server are drawn, and the player's
        /// own mark goes with them — a ship in the air keeps flying behind the map.</summary>
        private void WatchOpenMap()
        {
            if (Game.InSpace || Game.Circumference != _view.Circumference || (Game.StarMap?.ActiveLocationId ?? string.Empty) != _view.BodyId)
            {
                Close();
                return;
            }

            if (!ReferenceEquals(_rowsDrawn, Game.Markers))
            {
                RefreshMarkerRows();
            }

            if (!ReferenceEquals(_poisDrawn, Game.PlanetPois) || !ReferenceEquals(_markersDrawn, Game.Markers)
                || !ReferenceEquals(_beaconsDrawn, Game.Beacons) || !ReferenceEquals(_beamsDrawn, Game.Beams)
                || !ReferenceEquals(_basesDrawn, Game.Bases) || _drawnAirborne != Game.Airborne
                || Game.LandingPadBook.Version != _padsSeen) // #3070: a pad was built, renamed, locked or taken
            {
                Refresh();
            }

            _view.Move(_you, Game.PlayerPosition.x, Game.PlayerPosition.z);
            _you.Graphic.transform.localRotation = Quaternion.Euler(0, 0, -Game.PlayerYaw);
            if (InputMap.ActiveDevice != _hintFor)
            {
                ShowHint();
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
            _view = null; // its textures go with the canvas
            _you = null;
            Game.SetMenuOwner(this, false); // arbiter re-locks only once NO other panel is open (#413)
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }
        }

        /// <summary>Builds the screen, once per opening: moving and zooming the map only moves what is on it.</summary>
        private void Build()
        {
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }

            _canvas = UiKit.CreateCanvas("WorldMapUI");
            _canvas.sortingOrder = 60;
            UiNav.Enable(_canvas.gameObject); // pad: auto-focus the zoom / waypoint / close buttons (#1043)
            // The backdrop covers a screen of any shape, and the map sits on its stage in the middle of it.
            var root = UiKit.AddScreenFill(_canvas.transform, UiKit.SolidSprite, new Color(0.02f, 0.04f, 0.08f, 0.92f)).transform;
            UiKit.AddLogo(root, 40, 24, 700, 40, L("ui.map.planet").ToUpperInvariant() + "  —  " + (string.IsNullOrEmpty(Game.LocationName) ? "?" : Game.ShownLocationName), 26);

            AddMapArea(root);
            var (ix, iy) = AddInfoPanel(root);
            AddMarkerEditor(root, ix, iy);
            AddIconLegend(root, ix);

            const float buttonsY = 938f;
            UiKit.AddFitButton(root, ix, buttonsY, 70, 50, "−", () => _view.StepZoom(closer: false));
            UiKit.AddFitButton(root, ix + 76, buttonsY, 70, 50, "+", () => _view.StepZoom(closer: true));
            UiKit.AddFitButton(root, ix + 152, buttonsY, 150, 50, L("ui.map.to_me"), () => _view.ShowPlayer());
            _toShip = UiKit.AddFitButton(root, ix + 308, buttonsY, 200, 50, L("ui.map.to_ship"), () => _view.ShowShip());
            UiKit.AddFitButton(root, ix + 514, buttonsY, 170, 50, L("ui.map.whole"), () => _view.ShowWholePlanet());
            UiKit.AddFitButton(root, ix + 690, buttonsY, 150, 50, L("ui.action.close"), Close);

            RefreshMarkerRows();
            Refresh();
        }

        /// <summary>The square map area on the left with the lines below it.</summary>
        private void AddMapArea(Transform root)
        {
            const float A = 900f, ax = 40f, ay = 100f;
            UiKit.AddPanel(root, ax - 6, ay - 6, A + 12, A + 12, UiKit.Panel);
            _view = PlanetMapView.Create(Game, root, ax, ay, A);
            _view.Moved += ShowInfo;
            _view.Picked += SetWaypoint;
            AddMapFooter(root, ax, ay + A + 8f, A);
        }

        private void SetWaypoint(float x, float z)
        {
            Game.Waypoint = new Vector3(x, 0f, z);
            Refresh();
        }

        /// <summary>The info / legend panel on the right: its title, the waypoint and weather switches and the truncating info text. Returns the panel's
        /// x and the y below the title.</summary>
        private (float ix, float iy) AddInfoPanel(Transform root)
        {
            // Info / legend panel on the right.
            UiKit.AddPanel(root, 980, 100, 900, 900, UiKit.Panel);
            float ix = 1010f, iy = 130f;
            UiKit.AddText(root, ix, iy, 390, 28, L("ui.map.legend"), 22, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            Button weatherBtn = null;
            weatherBtn = UiKit.AddButton(root, ix + 640, iy - 4, 200, 36, WeatherToggleLabel(), () =>
            {
                MapWeatherLayer.On = !MapWeatherLayer.On; // #2178: the same remembered switch as the landing map
                if (weatherBtn != null && weatherBtn.GetComponentInChildren<Text>() is { } t)
                {
                    t.text = WeatherToggleLabel();
                }

                _view.ApplyWeatherSwitch();
            });
            UiKit.AddFitButton(root, ix + 400, iy - 4, 230, 36, L("ui.map.clear_waypoint"), () => { Game.Waypoint = null; Refresh(); });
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
                (MapSymbols.OwnShipIcon, "ui.map.your_ship", OwnShipCol), // #4667: the very symbol the map draws
                (MapSymbols.TraderShipIcon, "ui.map.kind_trader_ship", TraderShipCol),
                (MapSymbols.HunterCampIcon, "ui.map.kind_hunter_camp", HunterShuttleCol), // #3097: the robot camp of a hunter shuttle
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
                ("map_mark_question", "ui.map.unknown_place", UnknownLook.col), // the last one: its long text needs the row's free slots
            };
            // Six slots per row of 140 px (the longest label at 15 px, "Netzfragment-Signal", wraps nowhere). The third row
            // (y 863–893) was full since #3676; #3893 opened a fourth (y 897–927), which moved the buttons below from
            // y=904 to y=938 — they end at y=988, still inside the panel (it ends at y=1000). A fifth row does not fit.
            const int perRow = 6;
            const float slotW = 140f, rowH = 34f;
            for (int li = 0; li < entries.Length; li++)
            {
                if (entries[li].key == "ui.map.unknown_place" && !Game.CanFlyOverPlanets)
                {
                    continue; // nobody flies here
                }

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

        private void Refresh()
        {
            if (_view == null)
            {
                return;
            }

            _view.ClearMarks();
            (_poisDrawn, _markersDrawn, _beaconsDrawn) = (Game.PlanetPois, Game.Markers, Game.Beacons);
            (_beamsDrawn, _basesDrawn, _drawnAirborne) = (Game.Beams, Game.Bases, Game.Airborne);
            _toShip.interactable = ShipStandsHere;

            // Waypoint + places as icons; your own ship and you come last (DrawOnTop). Sizes were 20–28 px before
            // #592 — with 1–10 % ink line icons that lit a handful of pixels; the bold set at ~1.5× reads.
            if (Game.Waypoint.HasValue)
            {
                Marker(Game.Waypoint.Value.x, Game.Waypoint.Value.z, 36f, new Color(1f, 0.85f, 0.3f), "✛", "map_waypoint", pinned: 26f);
            }

            // World POIs (settlements, …) from the server.
            var poiLines = new System.Text.StringBuilder();
            if (Game.PlanetPois != null)
            {
                foreach (var p in Game.PlanetPois)
                {
                    var (glyph, col, icon) = LookOf(p);
                    col = GuardianGiantTint(p, col); // #3676: a giant lying, awake or defeated (WorldMap.GuardianGiants.cs)
                    if (p.Type != TraderShipPoi)
                    {
                        Marker(p.X, p.Z, 36f, col, glyph, icon); // a landed trader's marker is drawn after the pads (#1904)
                    }

                    if (p.Type == HunterShuttlePoi)
                    {
                        MarkerLabel(p.X, p.Z, p.Name, col); // #4667: it says its name, like a landed trader
                    }

                    if (p.Type == UnknownPoi)
                    {
                        continue; // ListUnknownPlaces
                    }

                    if (p.Type == PlacePoi)
                    {
                        MarkerLabel(p.X, p.Z, p.Name, col); // several kinds share an icon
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

            DrawMissionBoards(); // #4894: around the player only (WorldMap.Boards.cs)

            // Landing pads: the body's communal pads and the pads built at its bases (#3070) — WorldMap.BasePads.cs.
            DrawLandingPads(poiLines);

            DrawOnTop(); // #4667: the landed trader, the ship's stations, your own ship and you, over the pads (WorldMap.OnTop.cs)

            string wp = Game.Waypoint.HasValue
                ? $"\n{L("ui.map.waypoint")}: {Mathf.RoundToInt(GroundDistance(Game.Waypoint.Value.x, Game.Waypoint.Value.z))} m"
                : string.Empty;
            ListUnknownPlaces(poiLines);
            if (_info != null)
            {
                string pois = poiLines.Length > 0 ? $"\n\n{L("ui.map.pois")}:{poiLines}" : string.Empty;
                // #2178: the weather where you stand (the server's own reading for your position).
                var env = Game.Environment;
                string weatherHere = env != null && !env.SpaceSky && !string.IsNullOrEmpty(env.Weather)
                    ? $"\n{L("ui.map.weather_here")}: {WeatherLook.Glyph(env.Weather)} {L("weather." + env.Weather)}"
                    : string.Empty;
                _infoRest = $"{weatherHere}{wp}{pois}";
                ShowInfo();
            }
        }

        /// <summary>The text beside the map. Its first lines follow the player and the zoom.</summary>
        private void ShowInfo()
        {
            if (_view != null && _info != null)
            {
                // #2993: the world's own block coordinates (the scene position runs on as the player laps the world).
                _info.text =
                    $"{L("ui.map.you")}: {CoordinateText.Format(Game.PlayerPosition.x, Game.PlayerPosition.y, Game.PlayerPosition.z, Game.Circumference)}\n" +
                    $"{L("ui.map.scale")}: {Mathf.RoundToInt(_view.View.BlocksAcross)} m{_infoRest}";
            }
        }

        private string WeatherToggleLabel()
            => "☁ " + (MapWeatherLayer.On ? L("ui.map.weather_on") : L("ui.map.weather_off"));

        /// <summary>Ground (XZ) distance from the player, the short way round both wrap seams (torus).</summary>
        private float GroundDistance(float wx, float wz)
        {
            float dx = Game.SceneX(wx) - Game.PlayerPosition.x;
            float dz = Game.SceneZ(wz) - Game.PlayerPosition.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        internal static (string glyph, Color col, string icon) PoiLook(string type) => type switch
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
            TraderShipPoi => ("⚖", TraderShipCol, MapSymbols.TraderShipIcon), // a landed trader ship's pilot (#1904) — scales in trade gold (#4667)
            HunterShuttlePoi => ("⚠", HunterShuttleCol, MapSymbols.HunterCampIcon), // #3097: a hunter shuttle's robot camp — a robot's head in Guardian red
            "lodge" => ("⌂", LodgeCol, "map_lodge"), // #2647: a wilderness hut ("Tilda's hut") — a log cabin in warm wood brown
            "landmark" => ("♜", LandmarkCol, "map_ruin"), // #3496: a giant building — the ruin icon in pale gold
            BlocksBeyondTheStars.Shared.Definitions.GiantShipRules.MapType => ("✖", GiantWreckCol, "map_wreck"), // #3611: a giant ship wreck — the wreck icon in hull steel blue
            BlocksBeyondTheStars.Client.Core.CivilizationText.MapType => CivilizationLook, // #3642: a lost civilization's site — the ruin icon in verdigris
            BlocksBeyondTheStars.Shared.Definitions.GuardianGiantRules.PoiType => GuardianGiantLook, // #3676: a found guardian giant — the danger mark in Guardian red
            BlocksBeyondTheStars.Shared.Definitions.SpsTowerRules.MapType => SpsTowerLook, // #3893: a guide tower — the beacon icon in the sky-lights' blue (WorldMap.SpsTowers.cs)
            UnknownPoi => UnknownLook,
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
        /// compass blip. Paired with the scales; the rocket is your own ship alone (#4667, <see cref="MapSymbols"/>).</summary>
        public static readonly Color TraderShipCol = new Color(1f, 0.78f, 0.1f);

        /// <summary>#3097: POI type of a hunter shuttle's robot camp — the server's live marker, gone once its Guardian bays
        /// are mined.</summary>
        public const string HunterShuttlePoi = "hunter_shuttle";

        /// <summary>#3097: the camp's marker colour — the Guardian machines' red, shared with its HUD compass blip.</summary>
        public static readonly Color HunterShuttleCol = new Color(1f, 0.3f, 0.25f);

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
        /// when the map opens and when the server sends the markers again; not with every redraw, a pad may stand on a row.</summary>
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
            _rowsDrawn = markers;
            // Pings and VEGA's story marker (#2570, also flagged Ping) are not listed — with nothing else the hint stays.
            if (markers == null || System.Array.TrueForAll(markers, mk => mk == null || mk.Ping))
            {
                UiKit.AddText(_markerPanel, 0, 0, 840, 60, L("ui.marker.none"), 15, UiKit.CyanDim, TextAnchor.UpperLeft).horizontalOverflow = HorizontalWrapMode.Wrap;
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
