// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Primitives;
using TMPro;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The scanner cards of <see cref="HudUi"/>: the weather reading (#4086) and the terrain scan (#4087) as context cards in
    /// the right column (<see cref="HudZones"/> E), stacked under the hand scanner's card. Both used to be status toasts: the
    /// weather reading was one line of ~170 characters that ran out of the toast plate on both sides, and the terrain scan's
    /// finds were pushed away three seconds later by a second toast with the oil echo. A card stays while its scanner is in
    /// hand and lingers <see cref="ScannerCardText.LingerSeconds"/> after it is put away, like the hand scanner's. The words
    /// come from <see cref="ScannerCardText"/> (Client.Core, tested headless); this part lays them out.
    /// </summary>
    public sealed partial class HudUi
    {
        /// <summary>A scanner card: the panel, its title (with the scanner's icon) and its body, sized to the text.</summary>
        private sealed class ScannerCard
        {
            public GameObject Go;
            public TMP_Text Title;
            public TMP_Text Body;
        }

        /// <summary>The body's top, its ceiling (a runaway text is cut there instead of running out of the card) and the
        /// padding under it.</summary>
        private const float ScannerCardBodyTop = 40f, ScannerCardBodyMaxH = 320f, ScannerCardPad = 10f;

        private ScannerCard _weatherCard, _oreCard;

        // What the cards show, so a refresh only rebuilds a text when something on it moved.
        private WeatherForecast _weatherShown;
        private int _weatherShownSecond = -1;
        private OreScanResult _oreShown;
        private string _oreRows = string.Empty;

        private void BuildScannerCards(Transform root)
        {
            _weatherCard = BuildScannerCard(root, "item_weather_scanner");
            _weatherCard.Body.richText = false; // locale text only
            _oreCard = BuildScannerCard(root, "item_terrain_scanner"); // rich text stays on: each kind's coloured dot
        }

        private static ScannerCard BuildScannerCard(Transform root, string icon)
        {
            var panel = Panel(root, HudZones.RightX, ScanPanelY, HudZones.RightW, 120f).gameObject;
            var sprite = UiKit.Icon(icon);
            float titleX = 12f;
            if (sprite != null)
            {
                UiKit.AddImage(panel.transform, 10, 8, 26, 26, sprite, Color.white);
                titleX = 42f;
            }

            var title = UiText.Add(panel.transform, titleX, 8, HudZones.RightW - 12f - titleX, 26, string.Empty, 19, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            var body = UiText.Add(panel.transform, 12, ScannerCardBodyTop, HudZones.RightW - 24f, 60, string.Empty, 17, UiKit.TextCol, TextAnchor.UpperLeft);
            UiText.Fit(title, 13f); // a long title in a long language ("ESCANEAMENTO DO TERRENO") shrinks instead of running out
            UiText.Wrap(body, truncate: true);
            UiText.Style(title, UiText.Look.Glow);
            UiText.Style(body, UiText.Look.Outline);
            panel.SetActive(false);
            return new ScannerCard { Go = panel, Title = title, Body = body };
        }

        /// <summary>Both scanner cards, in the right column's stack after the hand scanner's card.</summary>
        private void RefreshScannerCards(Localizer loc)
        {
            RefreshWeatherCard(loc);
            RefreshOreCard(loc);
        }

        /// <summary>#4086: the weather reading — one line per part, the times counting down once a second, so a card held up
        /// stays true. It closes once no announced episode is left (<see cref="ScannerCardText.WeatherReadingOver"/>).</summary>
        private void RefreshWeatherCard(Localizer loc)
        {
            var reading = Game.LastForecast;
            float age = Time.time - Game.LastForecastAt;
            bool show = reading != null
                        && ScannerCardText.Shows(true, Game.SpaceViewActive, HoldingItem("weather_scanner"), age)
                        && !ScannerCardText.WeatherReadingOver(reading, age);
            if (!ShowScannerCard(_weatherCard, show, out bool appeared))
            {
                _weatherShown = null;
                return;
            }

            int second = Mathf.FloorToInt(age);
            if (appeared || !ReferenceEquals(reading, _weatherShown) || second != _weatherShownSecond)
            {
                _weatherShown = reading;
                _weatherShownSecond = second;
                var env = Game.Environment;
                _weatherCard.Title.text = loc.Get("weather.forecast.title").ToUpperInvariant();
                SetScannerCardBody(_weatherCard, string.Join("\n",
                    ScannerCardText.WeatherLines(reading, age, loc.Get, SeasonLook.DisplaySeason(env), SeasonLook.PlaceKey(env))));
            }

            StackContextCard(_weatherCard.Go, appeared);
        }

        /// <summary>#4087: the terrain scan — the count, one row per kind of find and the oil echo, whose distance and depth
        /// follow the player while the card is up.</summary>
        private void RefreshOreCard(Localizer loc)
        {
            var scan = Game.LastOreScan;
            float age = Time.time - Game.LastOreScanAt;
            bool show = scan != null && ScannerCardText.Shows(true, Game.SpaceViewActive, HoldingItem("terrain_scanner"), age);
            if (!ShowScannerCard(_oreCard, show, out bool appeared))
            {
                _oreShown = null;
                return;
            }

            if (appeared || !ReferenceEquals(scan, _oreShown))
            {
                _oreShown = scan;
                _oreCard.Title.text = loc.Get("ui.scan.ore.title").ToUpperInvariant();
                _oreRows = OreRows(loc, scan);
            }

            SetScannerCardBody(_oreCard, _oreRows + OreOilLine(loc, scan));
            StackContextCard(_oreCard.Go, appeared);
        }

        /// <summary>The count line and a row per kind of find, most common first: a dot in the colour of that kind's glowing
        /// marker (<see cref="OreScanView.TintForKey"/>), its name and how many — then "+N more kinds" past
        /// <see cref="ScannerCardText.KindRows"/> rows.</summary>
        private string OreRows(Localizer loc, OreScanResult scan)
        {
            var sb = new System.Text.StringBuilder(ScannerCardText.CountLine(scan.X?.Length ?? 0, scan.Capped, loc.Get));
            List<(ushort Block, int Count)> kinds = ScannerCardText.FindsByKind(scan.Block);
            int shown = ScannerCardText.KindsShown(kinds.Count);
            for (int i = 0; i < shown; i++)
            {
                string key = Game.Content?.BlockById(new BlockId(kinds[i].Block))?.Key ?? string.Empty;
                string name = loc.Has($"block.{key}.name") ? loc.Get($"block.{key}.name") : key;
                sb.Append('\n').Append(Dot(OreScanView.TintForKey(key))).Append(ScannerCardText.KindRow(name, kinds[i].Count));
            }

            string more = ScannerCardText.MoreKindsLine(kinds.Count, loc.Get);
            if (more.Length > 0)
            {
                sb.Append('\n').Append(more);
            }

            return sb.ToString();
        }

        /// <summary>The oil echo's line under the rows (#2372) — measured from where the player stands now; empty on a world
        /// without oil.</summary>
        private string OreOilLine(Localizer loc, OreScanResult scan)
        {
            float flat = 0f, below = 0f;
            if (scan.OilEcho && scan.OilFound)
            {
                var oil = Game.ScenePos(scan.OilX + 0.5f, scan.OilY + 0.5f, scan.OilZ + 0.5f);
                var feet = PlayerFeet();
                flat = new Vector2(oil.x - feet.x, oil.z - feet.z).magnitude;
                below = feet.y - oil.y;
            }

            string line = ScannerCardText.OilLine(scan, flat, below, loc.Get);
            if (line.Length == 0)
            {
                return string.Empty;
            }

            return "\n" + (scan.OilFound ? Dot(OreScanView.OilTint) : string.Empty) + line;
        }

        /// <summary>A coloured dot in front of a row.</summary>
        private static string Dot(Color color) => "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">●</color> ";

        /// <summary>Where the player's feet are, in scene space (the rig; the reported position before it exists).</summary>
        private Vector3 PlayerFeet()
        {
            if (_playerRig == null)
            {
                _playerRig = FindAnyObjectByType<PlayerController>();
            }

            var p = Game.PlayerPosition;
            return _playerRig != null ? _playerRig.transform.position : Game.ScenePos(p.x, p.y, p.z);
        }

        /// <summary>True while <paramref name="itemKey"/> is the selected hotbar item.</summary>
        private bool HoldingItem(string itemKey) => Game.ItemInSlot(Game.SelectedHotbarSlot) == itemKey;

        /// <summary>Shows or hides a card; <paramref name="appeared"/> is true on the refresh it comes up.</summary>
        private static bool ShowScannerCard(ScannerCard card, bool show, out bool appeared)
        {
            appeared = show && !card.Go.activeSelf;
            if (card.Go.activeSelf != show)
            {
                card.Go.SetActive(show);
            }

            return show;
        }

        /// <summary>Sets a card's body and sizes the card to it — only when the text changed (TMP measures the wrapped
        /// text; a height of 0 asks for "as tall as it needs"). The card grows DOWN from its place in the stack.</summary>
        private static void SetScannerCardBody(ScannerCard card, string body)
        {
            if (string.Equals(card.Body.text, body, System.StringComparison.Ordinal))
            {
                return;
            }

            card.Body.text = body;
            const float w = HudZones.RightW - 24f;
            float h = Mathf.Clamp(card.Body.GetPreferredValues(body, w, 0f).y, 22f, ScannerCardBodyMaxH);
            UiKit.Place(card.Body.gameObject, 12f, ScannerCardBodyTop, w, h);
            ((RectTransform)card.Go.transform).sizeDelta = new Vector2(HudZones.RightW, ScannerCardBodyTop + h + ScannerCardPad);
        }
    }
}
