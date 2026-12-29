// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The time-of-day panel of <see cref="HudUi"/> (the day / night clock, temperature, gravity, and a row each for the weather
    /// chip, the festival chip and the calendar's note) and the optional playtime readout under it — both placed by <see cref="HudRightColumn"/>.
    /// </summary>
    public sealed partial class HudUi
    {
        private TMP_Text _todText;
        private TMP_Text[] _todChips;      // #3218, #4618: weather, festival and waiting doors, a row each under the day bar
        private RectTransform _todPanel;
        private int _todChipRows;          // how many chip rows are shown (the panel is taller, the playtime lower)
        private GameObject _playtimePanel; // optional session/total playtime readout (top-right, under the clock)
        private TMP_Text _playtimeText;
        private RectTransform _todMarker;
        private TMP_Text _todSeason;      // #3042: the season beside the day bar
        private string _todSeasonShown;
        private object _todSeasonLoc;

        /// <summary>Width of the day/night bar (#3042: shorter, so the season fits beside it).</summary>
        private const float TodBarW = 184f - 8f - ClockChips.SeasonWidth;

        private int _todKey = int.MinValue; // #1554 change keys of the formatted read-outs
        private string _todWeather, _todPrecip, _todFamily;
        private bool _todSpaceSky;
        private object _todLoc, _playtimeLoc;
        private long _playtimeShown = -1;

        private void BuildTimeOfDay(Transform root)
        {
            // Time of day + temperature + gravity, under the compass's caption rows (#3217: the third one used to sit on
            // this line). Every line shrinks to fit rather than running out of the panel (#3218).
            var tod = Panel(root, W - 210f, HudRightColumn.ClockY, HudRightColumn.PanelW, HudRightColumn.ClockH);
            _todPanel = tod.rectTransform;
            _todText = UiText.Add(tod.transform, 10, 5, 184, 18, string.Empty, 14, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiText.Fit(_todText);
            UiKit.AddImage(tod.transform, 10, 32, TodBarW, 12, UiKit.SolidSprite, new Color(0.05f, 0.08f, 0.16f));
            UiKit.AddImage(tod.transform, 10 + (TodBarW * 0.25f), 32, TodBarW * 0.5f, 12, UiKit.SolidSprite, new Color(0.30f, 0.55f, 0.85f, 0.85f));
            _todMarker = UiKit.AddImage(tod.transform, 10, 30, 2, 16, UiKit.SolidSprite, UiKit.Cyan).rectTransform;
            // #3042: the planet's season, right of the (shorter) day bar.
            _todSeason = UiText.Add(tod.transform, 18 + TodBarW, 27, ClockChips.SeasonWidth, 22, string.Empty, ClockChips.SeasonFontSize, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiText.Fit(_todSeason, ClockChips.SeasonMinFontSize);
            // #3218, #4618: the weather, the festival and the waiting doors get a row each under the day bar; on one line they ran
            // out of the panel and off the screen. The panel grows only by the rows that are shown.
            _todChips = new TMP_Text[ClockChips.MaxRows];
            for (int i = 0; i < _todChips.Length; i++)
            {
                _todChips[i] = UiText.Add(tod.transform, 10, HudRightColumn.ClockChipY(i), ClockChips.RowWidth, HudRightColumn.ClockChipRowH, string.Empty, (int)ClockChips.FontSize, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiText.Fit(_todChips[i], ClockChips.MinFontSize);
            }

            // Optional playtime readout, tucked just under the clock (top-right). Hidden unless the comfort
            // setting is on; refreshed each frame in RefreshPlaytime. #3219: the session and the world's total on two lines.
            _playtimePanel = Panel(root, W - 210f, HudRightColumn.PlaytimeY(0), HudRightColumn.PanelW, HudRightColumn.PlaytimeH).gameObject;
            _playtimeText = UiText.Add(_playtimePanel.transform, 10, 4, 184, HudRightColumn.PlaytimeH - 8f, string.Empty, 14, UiKit.TextCol, TextAnchor.MiddleLeft);
            UiText.Fit(_playtimeText);
            _playtimePanel.SetActive(false);
        }

        private void RefreshTimeOfDay(BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            var env = Game.Environment;
            // Day/night clock and gravity are planet-surface readings — meaningless in space, so the panel
            // stays hidden while piloting (the cabin is climate-controlled anyway). On an EVA the suit's
            // hull-temperature reading IS meaningful (#668: sun-dependent vacuum value from the server), so
            // show a temperature-only readout there instead of dropping the panel.
            if (env == null || Game.SpaceViewActive)
            {
                _todText.transform.parent.gameObject.SetActive(false);
                return;
            }

            if (Game.OnFootInSpace)
            {
                _todText.transform.parent.gameObject.SetActive(true);
                _todMarker.gameObject.SetActive(false);
                _todText.text = ColoredTemp(env.Temperature);
                RefreshSeasonLabel(loc, null); // no season in the void
                SetClockChips(null, null, null, null);
                return;
            }

            _todText.transform.parent.gameObject.SetActive(true);
            _todMarker.gameObject.SetActive(true);
            RefreshSeasonLabel(loc, env); // #3042, #3996: with the hemisphere
            float t = Game.LocalTimeOfDay; // the player's local time (longitude-shifted), already 0..1
            bool day = Mathf.Sin((t - 0.25f) * Mathf.PI * 2f) > 0f;
            float nextEdge = day ? 0.75f : (t < 0.25f ? 0.25f : 1.25f);
            float frac = nextEdge - t; if (frac < 0f) frac += 1f;
            float secs = frac * Mathf.Max(1f, env.DayLengthSeconds);
            int mm = Mathf.FloorToInt(secs / 60f), ss = Mathf.FloorToInt(secs % 60f);
            // #1554: the readout only changes once a second (or with the weather / temperature / gravity), so
            // skip the five-part interpolation on the other nine refreshes.
            int todKey = (day ? 1 : 0) ^ (mm << 1) ^ (ss << 12) ^ (Mathf.RoundToInt(env.Temperature) << 18)
                         ^ (Mathf.RoundToInt(env.GravityFactor * 10f) << 26) ^ (Game.OnFootInSpace ? 1 << 30 : 0);
            if (todKey == _todKey && ReferenceEquals(env.Weather, _todWeather) && ReferenceEquals(env.Precipitation, _todPrecip)
                && ReferenceEquals(env.WeatherFamily, _todFamily) && env.SpaceSky == _todSpaceSky
                && ReferenceEquals(loc, _todLoc))
            {
                _todMarker.anchoredPosition = new Vector2(10 + (TodBarW * t), _todMarker.anchoredPosition.y);
                return;
            }

            _todKey = todKey;
            _todWeather = env.Weather;
            _todPrecip = env.Precipitation;
            _todFamily = env.WeatherFamily;
            _todSpaceSky = env.SpaceSky;
            _todLoc = loc;
            string tempStr = env.Temperature <= -900f ? "—" : ColoredTemp(env.Temperature);
            _todText.text = $"{(day ? loc.Get("ui.hud.day") : loc.Get("ui.hud.night")).ToUpperInvariant()}  {mm}:{ss:00}  {tempStr}{GravityReading(loc, env)}";
            SetClockChips(WeatherChip(loc, env), FestivalChip(loc), CalendarName(loc), CalendarDoors(loc)); // #3218 own rows, #3316 doors
            _todMarker.anchoredPosition = new Vector2(10 + (TodBarW * t), _todMarker.anchoredPosition.y);
        }

        /// <summary>This world's gravity (e.g. "  0.6 g") only when it notably differs from Earth-like, so normal worlds stay
        /// uncluttered. Hidden in space (on-foot zero-g) where gravity doesn't apply.</summary>
        private string GravityReading(BlocksBeyondTheStars.Shared.Localization.Localizer loc,
            BlocksBeyondTheStars.Networking.Messages.WorldEnvironment env)
            => env.GravityFactor > 0.01f && Mathf.Abs(env.GravityFactor - 1f) > 0.05f && !Game.OnFootInSpace
                ? "  " + string.Format(loc.Get("ui.hud.gravity"), env.GravityFactor.ToString("0.0"))
                : string.Empty;

        /// <summary>#3218, #4618: the weather, the festival and the waiting doors on a row each (<see cref="ClockChips"/>). The
        /// clock panel grows by the rows there are, and the playtime panel moves down with it, so neither runs out of its panel
        /// or over the other.</summary>
        private void SetClockChips(string weather, string festival, string calendar, string doors)
        {
            var rows = ClockChips.Rows(weather, festival, calendar, doors);
            for (int i = 0; i < _todChips.Length; i++)
            {
                _todChips[i].text = i < rows.Count ? rows[i] : string.Empty;
            }

            if (rows.Count == _todChipRows)
            {
                return;
            }

            _todChipRows = rows.Count;
            _todPanel.sizeDelta = new Vector2(HudRightColumn.PanelW, HudRightColumn.ClockHeight(_todChipRows));
            // The playtime panel follows in PlaceRightStack (#3668), every refresh.
        }

        /// <summary>
        /// The weather chip (#900): a small icon + the localized state name next to the temperature, shown
        /// only when there is actually weather to name — a clear sky says nothing, so a calm world stays as
        /// uncluttered as it was. Before this the game never named its own weather anywhere.
        /// </summary>
        private string WeatherChip(BlocksBeyondTheStars.Shared.Localization.Localizer loc,
            BlocksBeyondTheStars.Networking.Messages.WorldEnvironment env)
        {
            string state = env.Weather;
            if (string.IsNullOrEmpty(state) || state == "clear" || env.SpaceSky)
            {
                return string.Empty;
            }

            // #2174: the shared weather look — the maps show the same glyphs and warning colours. #3165: a rain state names
            // what actually falls (snow at −14 °C, not "Rain").
            state = WeatherLook.ChipState(state, env.Precipitation);
            string icon = WeatherLook.Glyph(state);
            string colour = WeatherLook.FamilyColorHex(env.WeatherFamily);

            string label = $"{icon} {loc.Get("weather." + state)}";
            return colour is null ? label : $"<color={colour}>{label}</color>";
        }

        /// <summary>#3042 (Justus: "every planet should have spring, summer, autumn and winter"): the planet's season beside the
        /// day bar, in its own colour — empty on a world without seasons. #3996: the wet or dry season in the tropics of a planet
        /// with hemispheres, else the season with a short hemisphere mark ("Winter · S").</summary>
        private void RefreshSeasonLabel(BlocksBeyondTheStars.Shared.Localization.Localizer loc,
            BlocksBeyondTheStars.Networking.Messages.WorldEnvironment env)
        {
            var (seasonKey, hemisphereKey) = SeasonLook.HudKeys(env);
            string shown = seasonKey + "|" + hemisphereKey;
            if (shown == _todSeasonShown && ReferenceEquals(loc, _todSeasonLoc))
            {
                return;
            }

            _todSeasonShown = shown;
            _todSeasonLoc = loc;
            if (seasonKey.Length == 0)
            {
                _todSeason.text = string.Empty;
                return;
            }

            string label = loc.Get(seasonKey) + (hemisphereKey.Length > 0 ? " · " + loc.Get(hemisphereKey) : string.Empty);
            _todSeason.text = $"<color={SeasonColour(SeasonLook.DisplaySeason(env))}>{label}</color>";
        }

        private static string SeasonColour(string season) => season switch
        {
            BlocksBeyondTheStars.Shared.World.PlanetSeasons.Spring => "#9be58a",
            BlocksBeyondTheStars.Shared.World.PlanetSeasons.Summer => "#ffd24a",
            BlocksBeyondTheStars.Shared.World.PlanetSeasons.Autumn => "#ff9a3c",
            BlocksBeyondTheStars.Shared.World.PlanetSeasons.Wet => "#6fd3c8", // #3995
            BlocksBeyondTheStars.Shared.World.PlanetSeasons.Dry => "#e0c070",
            _ => "#bfe6ff",
        };

        /// <summary>The festival chip (#3003): the primary festival's glyph and name in a warm gold next to the weather chip,
        /// from the server's list (<c>ServerRules.ActiveFestivals</c>) — a forced <c>/festival</c> shows it on any date. Nothing
        /// while no festival is on, or while the player switched the festival mood off.</summary>
        private string FestivalChip(BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            if (!FestivalMood.Enabled || Game.Rules == null || Game.Rules.ActiveFestivals == null || Game.Rules.ActiveFestivals.Length == 0)
            {
                return string.Empty;
            }

            string label = BlocksBeyondTheStars.Client.Festivals.FestivalCard.Chip(Game.Content, Game.Rules.ActiveFestivals, loc.Get);
            return label.Length == 0 ? string.Empty : $"<color=#ffd27a>{label}</color>";
        }

        /// <summary>Temperature readout tinted by comfort (#666): icy blue below the band, hot orange above
        /// it, plain inside — matching where the suit actually starts spending energy (−5…40 °C ±5 grace).</summary>
        internal static string ColoredTemp(float tempC)
        {
            string s = $"{Mathf.RoundToInt(tempC)}°C";
            if (tempC < -10f) { return $"<color=#6fd8ff>{s}</color>"; }
            if (tempC > 45f) { return $"<color=#ff7439>{s}</color>"; }
            return s;
        }

        /// <summary>Optional comfort readout: the current session's playtime and this world's total. Hidden entirely
        /// unless the player enabled it in settings. #4760: both lines count by the server's rule, so both stand still while
        /// the world is held for the pause menu.</summary>
        private void RefreshPlaytime(BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            if (_playtimePanel == null)
            {
                return;
            }

            bool show = Settings != null && Settings.ShowSessionTime;
            if (_playtimePanel.activeSelf != show)
            {
                _playtimePanel.SetActive(show);
            }

            PlaceRightStack(show);
            if (!show)
            {
                return;
            }

            long session = Game.SessionPlaytimeSeconds;
            if (session == _playtimeShown && ReferenceEquals(loc, _playtimeLoc))
            {
                return; // #1554: changes once a second, refreshed ten times a second
            }

            _playtimeShown = session;
            _playtimeLoc = loc;
            // #3219: two lines — "Sitzung 1:54:09 · Gesamt 93:59:18" on one ran past the panel once the total reached 10 hours.
            _playtimeText.text = $"{loc.Get("ui.hud.playtime")}  {FormatDuration(session)}"
                                 + $"\n{loc.Get("ui.hud.playtime_total")}  {FormatDuration(Game.TotalPlaytimeSeconds)}";
        }

        /// <summary>
        /// The right column's map part (#3668): on foot the clock with the playtime tucked right under it, in space the playtime
        /// under the radar (the clock has nothing to say there — #3670: the playtime used to stay at the clock's height and lay on
        /// top of the planet card). Publishes where the part ends, so VEGA's objectives and a context card stack under it.
        /// </summary>
        private void PlaceRightStack(bool playtime)
        {
            float shift = FollowMapShift(); // on a touch device the map part starts under the touch row (HudZones.MapShift)
            bool clock = _todPanel != null && _todPanel.gameObject.activeSelf;
            float top = Game.SpaceViewActive ? HudZones.SpaceRadarBottom + HudZones.Gap
                : (clock ? HudRightColumn.PlaytimeY(_todChipRows) : HudRightColumn.ClockY) + shift;
            SetTop((RectTransform)_playtimePanel.transform, top);

            float bottom = Game.SpaceViewActive ? HudZones.SpaceRadarBottom
                : (clock ? HudRightColumn.ClockY + HudRightColumn.ClockHeight(_todChipRows) : HudRightColumn.CompassBottom) + shift;
            HudZones.RightStackBottom = playtime ? top + HudRightColumn.PlaytimeH : bottom;
        }

        /// <summary>Moves the compass (with its caption rows) and the clock down by <see cref="HudZones.MapShift"/> — on a tablet
        /// the touch row along the top (≡, CHAT, VIEW, MAP) lay on the compass. Returns the shift.</summary>
        private float FollowMapShift()
        {
            float shift = HudZones.MapShift;
            if (_compassParent != null)
            {
                SetTop((RectTransform)_compassParent, HudRightColumn.CompassY + shift);
            }

            if (_todPanel != null)
            {
                SetTop(_todPanel, HudRightColumn.ClockY + shift);
            }

            return shift;
        }

        /// <summary>Puts a top-left anchored element's top edge at <paramref name="top"/> — only when it moved.</summary>
        private static void SetTop(RectTransform rt, float top)
        {
            if (!Mathf.Approximately(-rt.anchoredPosition.y, top))
            {
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -top);
            }
        }

        /// <summary>Formats a span of seconds as <c>H:MM:SS</c> (or <c>M:SS</c> under an hour) for the HUD.</summary>
        private static string FormatDuration(long totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            long h = totalSeconds / 3600;
            long m = (totalSeconds % 3600) / 60;
            long s = totalSeconds % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }
    }
}
