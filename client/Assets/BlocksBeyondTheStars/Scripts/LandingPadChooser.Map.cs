// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The map of the chooser (item 38): the whole body as one strip with its pads, the day/night terminator and the
    /// line under it, built when the pad list is there.</summary>
    public sealed partial class LandingPadChooser
    {
        /// <summary>Builds (once per body) the planet map shown before landing: a top-down plan of the body's
        /// fixed landing pads plotted by their world X/Z, each a clickable marker — green = free (click to land
        /// here), red = taken by another player. The cursor is freed so the player can click a pad (item 38).
        /// Built in named steps (#4323): the panel, the map strip, the weather switch, the day/night band, a marker
        /// per pad, the base markers and the footer.</summary>
        private void ShowLandMap(NetLandingPad[] pads)
        {
            if (_landMapGo != null && _landMapBody == _choosePadBody)
            {
                return; // already showing this body's pads
            }

            HideLandMap();
            _landMapBody = _choosePadBody;
            _captureFreePads.Clear(); // re-collected below for the synthetic capture cursor

            var loc = Game.Localizer;
            HoldCursor(); // the pad map needs a free cursor for its click-to-land buttons (#413)

            // Centre panel in the 1536×864 HUD space (equirect map strip + button rows below).
            const float pw = 760f, ph = 540f;
            var panel = AddLandMapPanel(pw, ph, loc);

            const float pad = 40f;
            float mapW = pw - pad * 2, mapH = mapW * 0.5f; // equirect 2:1 (latitude period = circ/2)
            float mapTop = 70f;
            var mapGo = AddLandMapStrip(panel, pad, mapTop, mapW, mapH, out int circ, out int latP);
            AddLandMapWeatherToggle(panel, pw);

            // Day/night terminator: shade the night half of the strip + mark dawn/dusk, so you can see which pads
            // sit in daylight vs darkness right now. Local time at longitude u is (arrivalTime + u); landing puts
            // you at the pad's longitude with that same arrival time, so a pad under the dark band = a night-side
            // touchdown. Children of the map (drawn over the texture, under the pad markers added below).
            DrawDayNightOverlay(mapGo.transform, mapW, mapH, Game != null ? Game.LandingPadsTimeOfDay : 0.35f);

            // #4437: the Guardian scanner's settlements and cities — information only, under the pads.
            LandMapSiteMarkers.Draw(panel.transform, Game != null ? Game.LandingPadBook.SitesFor(_choosePadBody) : null,
                pad, mapTop, mapW, mapH, circ, latP, Loc);

            LandMapSignals.Attach(panel.transform, Game, _choosePadBody, pads, pad, mapTop, mapW, mapH, circ); // #4727: under the pads too

            const float marker = LandMapSpots.PadSize;
            var communal = BasePadView.Communal(pads); // #3070: base pads get one marker per base (DrawBaseMarkers), no number
            foreach (var p in communal)
            {
                AddPadMarker(panel, p, pad, mapTop, mapW, mapH, circ, marker);
            }

            DrawBaseMarkers(panel.transform, pads, pad, mapTop, mapW, mapH, circ); // #3070
            AddLandMapFooter(panel, pads, communal, loc, pw, ph);
        }

        /// <summary><see cref="ShowLandMap"/>'s panel: centred in the HUD, eating the clicks behind it, walked by the
        /// pad's stick, with the title and the body's name.</summary>
        private Image AddLandMapPanel(float pw, float ph, Localizer loc)
        {
            float px = (UiKit.HudRefW - pw) * 0.5f, py = (UiKit.HudRefH - ph) * 0.5f;
            var panel = UiKit.AddPanel(_canvasRoot, px, py, pw, ph, new Color(0.03f, 0.07f, 0.13f, 0.97f));
            panel.raycastTarget = true; // eat clicks behind the map
            _landMapGo = panel.gameObject;
            MatchCanvas(panel.rectTransform);
            UiNav.Enable(_landMapGo); // pad: the stick walks the pad markers + Cancel, A lands (#1043) — no number keys on a pad

            string title = loc != null ? loc.Get("ui.space.pad_choose") : "Choose a landing pad";
            string bodyName = string.IsNullOrEmpty(_bodyName) ? string.Empty : $" — {_bodyName}";
            if (loc != null && LandscapeKinds.NameKeyOf((LandscapeKind)(FindStarMapBody(Game, _choosePadBody, out _)?.Landscape ?? 0)) is { } landscape)
            {
                bodyName += $" · {loc.Get(landscape)}"; // #4556: calm plain or wild mountains, before you pick a pad
            }

            UiKit.AddText(panel.transform, 24, 18, pw - 48, 30, title + bodyName, 22, UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            return panel;
        }

        /// <summary><see cref="ShowLandMap"/>'s map strip. REAL planet map (the request "pads must be where they
        /// actually are"): an equirect strip of the whole body — full circumference × full latitude band — baked from the actual world
        /// generation (seas, lakes, height-shaded ground, this world's flora hue). Pads sit at their
        /// TRUE longitudes on it; before this the pads were normalised into their own bounding box on
        /// a blank panel (distorted positions, no terrain reference).
        /// Returns the strip, the body's circumference and its latitude period.</summary>
        private GameObject AddLandMapStrip(Image panel, float pad, float mapTop, float mapW, float mapH,
            out int circ, out int latP)
        {
            var body = FindStarMapBody(Game, _choosePadBody, out string bodySystem);
            string typeKey = body?.PlanetType;
            if (string.IsNullOrEmpty(typeKey)) { typeKey = Game?.Environment?.Biome; }
            string locName = !string.IsNullOrEmpty(body?.Name)
                ? PlanetOrbitLook.LocationKeyFor(bodySystem, body.Name)
                : Game?.LocationName ?? string.Empty;
            // #2691: the server's size of the body (seeded by the world from terrain generation 26). Missing from the star
            // map: the world we are on takes the size the server sent for it; the classic size only for anything else.
            bool padIsHere = string.IsNullOrEmpty(_choosePadBody) || _choosePadBody == Game?.StarMap?.ActiveLocationId;
            circ = BodySize.CircumferenceOf(body,
                !string.IsNullOrEmpty(_choosePadBody) ? _choosePadBody : Game?.LocationName ?? "home", body?.Kind, typeKey,
                padIsHere ? (Game?.Circumference ?? 0) : 0);
            latP = WorldConstants.LatitudePeriodFor(circ);
            Circumference = circ;

            var mapGo = new GameObject("PadMap", typeof(RectTransform));
            mapGo.transform.SetParent(panel.transform, false);
            UiKit.Place(mapGo, pad, mapTop, mapW, mapH);
            var raw = mapGo.AddComponent<RawImage>();
            raw.color = new Color(0.10f, 0.13f, 0.18f, 1f); // dark until the map is baked (#2172: off the main thread)
            raw.raycastTarget = true;
            string padBodyId = !string.IsNullOrEmpty(_choosePadBody) ? _choosePadBody : Game?.LocationName ?? "home";
            var mapLoading = UiKit.AddText(mapGo.transform, 0, 0, mapW, mapH, Loc("ui.map.mapping_surface", "Mapping the surface…"),
                16, UiKit.CyanDim, TextAnchor.MiddleCenter);

            var padPlanet = Game?.Content?.GetPlanet(typeKey ?? string.Empty);
            var lw = AddWeatherLayer(mapGo.transform, padBodyId, padPlanet, mapW, mapH);
            bool cratered = body?.Kind == "Moon" && padPlanet is { IsAirless: true };
            var mapRequest = WorldMinimap.MakeRequest(Game.Content, Game.Atlas, Game.WorldSeed, locName, typeKey, circ, 256, 128,
                padBodyId, Game.Terrain, cratered);
            RequestLandMapTextures(raw, mapLoading, lw, mapRequest, locName, typeKey, circ, padBodyId, cratered);
            return mapGo;
        }

        /// <summary>The strip's textures (#2760): never a blank panel — the coarse map of the body shows at once,
        /// the sharp map replaces it when ready; both also size the weather layer.</summary>
        private void RequestLandMapTextures(RawImage raw, Text mapLoading, LandMapWeather lw,
            PlanetMapRequest mapRequest, string locName, string typeKey, int circ, string padBodyId, bool cratered)
        {
            bool sharpShown = false;
            void ShowMap(Texture2D tex, PlanetMapData data, bool sharp)
            {
                if (raw == null || sharpShown)
                {
                    return; // the chooser closed while the map baked, or the sharp map is already in
                }

                raw.texture = tex;
                raw.color = Color.white;
                if (lw.Tex != null && (lw.Tex.width != data.Width || lw.Tex.height != data.Height))
                {
                    lw.Raw.texture = null; // hidden until the next refresh rebuilds the layer at the new map's size
                    lw.Raw.enabled = false;
                    Destroy(lw.Tex);
                    lw.Tex = null;
                    lw.Buffer = null;
                }

                lw.Map = data;
                lw.SeenVersion = -1;
                if (mapLoading == null)
                {
                    return;
                }

                if (sharp)
                {
                    sharpShown = true;
                    Destroy(mapLoading.gameObject);
                }
                else
                {
                    // #2760: the coarse map is up — the note moves to a corner while the detail is still coming.
                    mapLoading.fontSize = 12;
                    mapLoading.alignment = TextAnchor.LowerRight;
                    mapLoading.color = new Color(1f, 1f, 1f, 0.85f);
                }
            }

            // #2760: never a blank panel — the coarse map of the body (the orbit sphere's, usually baked already) shows at
            // once, stretched; the sharp map replaces it when ready. A coarse map not baked yet comes first: it is cheap.
            if (!WorldMinimap.TryGet(mapRequest, out _, out _))
            {
                var coarseRequest = WorldMinimap.MakeRequest(Game.Content, Game.Atlas, Game.WorldSeed, locName, typeKey, circ, 96, 48,
                    padBodyId, Game.Terrain, cratered);
                WorldMinimap.Request(coarseRequest, (tex, data) => ShowMap(tex, data, sharp: false),
                    priority: PlanetMapSchedule.InteractivePriority + 1);
            }

            WorldMinimap.Request(mapRequest, (tex, data) => ShowMap(tex, data, sharp: true),
                priority: PlanetMapSchedule.InteractivePriority);
        }

        /// <summary>One pad's marker on the strip: a button for a free pad (<see cref="AddFreePadMarker"/>), a red
        /// panel with the occupant for a taken one.</summary>
        private void AddPadMarker(Image panel, NetLandingPad p, float pad, float mapTop,
            float mapW, float mapH, int circ, float marker)
        {
            // True position on the strip: u = longitude / circumference, v = latitude in the band
            // (north up). Pads are scattered across BOTH longitude and latitude, so they spread over the
            // map at their real spots (the server sends each pad's true X/Z; this is the same data the
            // ship actually lands on).
            // The whole marker stays INSIDE the map rect, not just its centre — a pad on the seam (the home
            // pad is at longitude 0) would otherwise hang half off the left edge ("marker 1 too far left").
            var (cx, cy) = LandMapSpots.Corner(p.X, p.Z, circ, mapW, mapH, marker);
            float mx = pad + cx, my = mapTop + cy;

            // Your OWN pad is selectable (#977): you keep it reserved while you are up in space, and it is
            // the pad your ship is parked on — the one you most likely want to come back down to. It is
            // drawn cyan and captioned with your name, so it reads as yours rather than as just free.
            bool free = !p.Occupied;
            var col = free ? new Color(0.16f, 0.55f, 0.30f, 0.98f) : new Color(0.45f, 0.12f, 0.12f, 0.98f);
            int padIndex = p.Index;
            string label = (p.Index + 1).ToString();
            if (free)
            {
                AddFreePadMarker(panel, p, mx, my, marker, padIndex, label);
            }
            else
            {
                var occ = UiKit.AddPanel(panel.transform, mx, my, marker, marker, col);
                occ.raycastTarget = true;
                UiKit.AddText(occ.transform, 0, 0, marker, marker, label, 18, UiKit.TextCol, TextAnchor.MiddleCenter, FontStyle.Bold);
                string who = p.BuiltOver ? Loc("ui.space.pad_built_over", "built over") // #3146: no hull lands in a building
                    : string.IsNullOrEmpty(p.Occupant) ? "—" : p.Occupant;
                UiKit.AddText(panel.transform, mx - 30, my + marker, marker + 60, 18, who, 12, new Color(1f, 0.6f, 0.55f), TextAnchor.UpperCenter);
                AddPadWeatherCaption(panel.transform, mx, my + marker + 16, marker, p.Weather);
            }
        }

        /// <summary>A free pad's button (click to land) and its captions: yours, lava, under water, the weather.</summary>
        private void AddFreePadMarker(Image panel, NetLandingPad p, float mx, float my,
            float marker, int padIndex, string label)
        {
            var btn = UiKit.AddButton(panel.transform, mx, my, marker, marker, label, () => LandOnPad(padIndex));
            if (p.Lava && btn != null && btn.TryGetComponent<Image>(out var lavaImg))
            {
                lavaImg.color = new Color(0.78f, 0.30f, 0.08f, 0.98f); // a pad standing in lava (old saves) is orange-red
            }
            else if (p.Wet && btn != null && btn.TryGetComponent<Image>(out var wetImg))
            {
                wetImg.color = new Color(0.18f, 0.40f, 0.72f, 0.98f); // a seabed pad is blue on the map (#1622)
            }

            _captureFreePads.Add((new Vector2(mx + marker * 0.5f, my + marker * 0.5f), padIndex));
            float captionY = my + marker;
            if (p.Mine)
            {
                UiKit.AddText(panel.transform, mx - 30, captionY, marker + 60, 18,
                    string.IsNullOrEmpty(p.Occupant) ? Loc("ui.space.pad_yours", "your pad") : p.Occupant,
                    12, UiKit.Cyan, TextAnchor.UpperCenter);
                captionY += 16;
            }

            if (p.Lava)
            {
                // A pad in lava (a save from before terrain generation 8): the server only hands it out when
                // nothing else is free — say so before the player tries.
                UiKit.AddText(panel.transform, mx - 50, captionY, marker + 100, 18, Loc("ui.space.pad_lava", "lava!"),
                    12, new Color(1f, 0.55f, 0.35f), TextAnchor.UpperCenter);
            }
            else if (p.Wet)
            {
                // A seabed pad (#1454): still selectable — the shaft is dry — but say so, and how deep
                // (#1622), before the player commits.
                string wetCaption = p.Depth > 0 ? $"{Loc("ui.space.pad_wet", "underwater")} · {p.Depth} m" : Loc("ui.space.pad_wet", "underwater");
                UiKit.AddText(panel.transform, mx - 50, captionY, marker + 100, 18, wetCaption,
                    12, new Color(0.55f, 0.75f, 1f), TextAnchor.UpperCenter);
            }

            if (p.Lava || p.Wet)
            {
                captionY += 16;
            }

            AddPadWeatherCaption(panel.transform, mx, captionY, marker, p.Weather);
        }

        /// <summary>The line under the map (a free pad to click, or all taken) and the Cancel button.</summary>
        private void AddLandMapFooter(Image panel, NetLandingPad[] pads,
            List<NetLandingPad> communal,
            Localizer loc, float pw, float ph)
        {
            bool anyFree = AnyBasePadLandable(pads);
            foreach (var p in communal) { if (!p.Occupied) { anyFree = true; break; } }
            if (!anyFree || !AddOldPadsLine(panel, communal.Count, pw, ph))
            {
                UiKit.AddText(panel.transform, 24, ph - 96, pw - 48, 22,
                    anyFree ? (loc != null ? loc.Get("ui.space.pad_choose") : "Click a free (green) pad to land")
                            : (loc != null ? loc.Get("ui.space.pad_full") : "All pads are occupied — wait for one to free up"),
                    15, anyFree ? UiKit.CyanDim : new Color(1f, 0.6f, 0.55f), TextAnchor.MiddleCenter);
            }

            UiKit.AddButton(panel.transform, (pw - 220) * 0.5f, ph - 64, 220, 46,
                loc != null ? loc.Get("ui.action.close") : "Cancel (Esc)", Cancel);
        }

        /// <summary>#4801: why there are pads where nobody lives, in two lines instead of the title said again. False where there is
        /// nothing to tell.</summary>
        private bool AddOldPadsLine(Image panel, int communalPads, float pw, float ph)
        {
            var body = FindStarMapBody(Game, _choosePadBody, out _);
            var planet = body != null ? Game.Content?.GetPlanet(body.PlanetType ?? string.Empty) : null;
            string key = body == null ? null : OldPadsLine.KeyFor(body.Kind, planet, !string.IsNullOrEmpty(planet?.CityWorld), communalPads);
            if (key == null)
            {
                return false;
            }

            var line = UiKit.AddText(panel.transform, 24, ph - 104, pw - 48, 38, Loc(key, string.Empty), 14, UiKit.CyanDim, TextAnchor.MiddleCenter);
            UiKit.FitLabel(line, 11, 14);
            return true;
        }

        /// <summary>Draws the day/night terminator onto the equirect pad map (children of <paramref name="map"/>,
        /// in its local 0..mapW × 0..mapH space). A pad's local time is <paramref name="arrivalTod"/> + its
        /// longitude fraction; night is when that is outside dawn..dusk (0.25..0.75). Shades the night band dark
        /// (1–2 rects, longitude wraps) and draws warm/indigo lines at sunrise/sunset. Non-interactive overlay.</summary>
        private void DrawDayNightOverlay(Transform map, float mapW, float mapH, float arrivalTod)
        {
            // Night band spans half the circumference, beginning at sunset (local time 0.75).
            float nightStart = Mathf.Repeat(0.75f - arrivalTod, 1f); // u of sunset (start of night)
            var nightCol = new Color(0f, 0.012f, 0.05f, 0.46f);
            void Band(float u0, float uw)
            {
                if (uw <= 0.0005f) { return; }
                UiKit.AddPanel(map, u0 * mapW, 0f, uw * mapW, mapH, nightCol).raycastTarget = false;
            }

            if (nightStart + 0.5f <= 1f)
            {
                Band(nightStart, 0.5f);
            }
            else
            {
                Band(nightStart, 1f - nightStart);     // to the right edge …
                Band(0f, nightStart + 0.5f - 1f);      // … and wrapped past the seam
            }

            // Terminator lines: sunrise (local 0.25, warm) and sunset (local 0.75, indigo).
            float dawnU = Mathf.Repeat(0.25f - arrivalTod, 1f);
            float duskU = Mathf.Repeat(0.75f - arrivalTod, 1f);
            UiKit.AddPanel(map, dawnU * mapW - 1.5f, 0f, 3f, mapH, new Color(1f, 0.72f, 0.34f, 0.85f)).raycastTarget = false;
            UiKit.AddPanel(map, duskU * mapW - 1.5f, 0f, 3f, mapH, new Color(0.45f, 0.55f, 1f, 0.85f)).raycastTarget = false;
        }

        /// <summary>Tears down the landing-pad map + releases its cursor ownership (the arbiter re-locks
        /// for flight only once no other panel is open, #413).</summary>
        private void HideLandMap()
        {
            if (_landMapGo != null)
            {
                Destroy(_landMapGo);
                _landMapGo = null;
            }

            if (_padLoadingGo != null)
            {
                Destroy(_padLoadingGo); // #3151: the list is in (the map takes over) or the chooser closed
                _padLoadingGo = null;
            }

            _basePadListGo = null; // #3070: went with the chooser panel

            if (_landWeather?.Tex != null)
            {
                Destroy(_landWeather.Tex);
            }

            _landWeather = null;

            _landMapBody = null;
            ReleaseCursor();
        }

        /// <summary>The world X of pad <paramref name="padIndex"/> in the last pad list (0, the home pad's longitude, when
        /// it is not listed).</summary>
        private int PadX(int padIndex)
        {
            foreach (var p in Game?.LandingPads ?? System.Array.Empty<NetLandingPad>())
            {
                if (p != null && p.Index == padIndex)
                {
                    return p.X;
                }
            }

            return 0;
        }
    }
}
