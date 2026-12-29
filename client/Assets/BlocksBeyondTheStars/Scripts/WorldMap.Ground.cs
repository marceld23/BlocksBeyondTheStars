// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What flying over a planet brings to its map (#4799): a question mark for a place seen from the air — its name and its find
    /// wait for the player on foot —, the places they have been to, and the lines under the map that say how to move it and how
    /// the three kinds of ground look.
    /// </summary>
    public sealed partial class WorldMap
    {
        /// <summary>POI type of a place that was only seen from the air; it has no name.</summary>
        public const string UnknownPoi = "unknown";

        /// <summary>POI type of a place the player has been to; its state says what it is.</summary>
        public const string PlacePoi = "place";

        private const int MaxUnknownLines = 5;

        private static readonly Color PlaceRuinCol = new Color(0.65f, 0.6f, 0.55f);

        private static (string glyph, Color col, string icon) UnknownLook => ("?", UiKit.CyanDim, "map_mark_question");

        /// <summary>The look of a mark: a place the player has been to wears the look of its kind.</summary>
        private static (string glyph, Color col, string icon) LookOf(NetPoi p) => p.Type != PlacePoi ? PoiLook(p.Type) : p.State switch
        {
            "city" => PoiLook("settlement"),
            "ruin" => PoiLook("settlement_ruin"),
            "banditcamp" => PoiLook("bandit_camp"),
            "monument" => PoiLook("landmark"),
            "civ" => PoiLook(BlocksBeyondTheStars.Client.Core.CivilizationText.MapType),
            "rail_ruin" => ("◆", PlaceRuinCol, "map_station"),
            "guardian_giant" => ("⚠", GuardianGiantDefeatedCol, "map_mark_danger"),
            _ => PoiLook(p.State), // the other kinds are called what their marks are called
        };

        /// <summary>The list's lines for the places only seen from the air: the nearest few, below everything that has a name.</summary>
        private void ListUnknownPlaces(System.Text.StringBuilder lines)
        {
            var distances = new List<float>();
            foreach (var p in Game.PlanetPois ?? System.Array.Empty<NetPoi>())
            {
                if (p.Type == UnknownPoi)
                {
                    distances.Add(GroundDistance(p.X, p.Z));
                }
            }

            distances.Sort();
            for (int i = 0; i < Mathf.Min(MaxUnknownLines, distances.Count); i++)
            {
                lines.Append($"\n? {L("ui.map.unknown_place")}  —  {Mathf.RoundToInt(distances[i])} m");
            }
        }

        /// <summary>The two lines under the map. A server that knows no flights over planets has no ground seen from the air, so
        /// there is nothing to explain.</summary>
        private void AddMapFooter(Transform root, float x, float y, float w)
        {
            _hint = UiKit.AddText(root, x, y, w, 22f, string.Empty, 15, UiKit.TextCol);
            UiKit.FitLabel(_hint, 11, 15);
            ShowHint();
            if (!Game.CanFlyOverPlanets)
            {
                return;
            }

            y += 26f;
            string text = L("ui.map.fog_legend");
            string[] parts = text.Split('·');
            var kinds = new[] { MapGroundKind.Unknown, MapGroundKind.SeenFromAir, MapGroundKind.Walked };
            const float legendW = 760f, swatch = 26f; // it ends left of the pad's hint line in the middle of the screen
            if (parts.Length != kinds.Length)
            {
                UiKit.FitLabel(UiKit.AddText(root, x, y, legendW, 20f, text, 15, UiKit.CyanDim), 11, 15);
                return;
            }

            float at = x, free = legendW - (kinds.Length * (swatch + 8f)), all = 0f;
            foreach (string part in parts)
            {
                all += UiKit.MeasureWidth(part.Trim(), 15, FontStyle.Normal) + 16f;
            }

            for (int i = 0; i < kinds.Length; i++)
            {
                AddGroundSwatch(root, at, y + 1f, swatch, kinds[i]);
                at += swatch + 8f;
                float partW = UiKit.MeasureWidth(parts[i].Trim(), 15, FontStyle.Normal) + 16f;
                partW *= Mathf.Min(1f, free / all);
                UiKit.FitLabel(UiKit.AddText(root, at, y, partW, 20f, parts[i].Trim(), 15, UiKit.CyanDim), 11, 15);
                at += partW;
            }
        }

        /// <summary>A small piece of ground as the map draws it: under the veil, under the dots, or clear with its edge.</summary>
        private static void AddGroundSwatch(Transform root, float x, float y, float w, MapGroundKind kind)
        {
            const float h = 18f;
            var ground = UiKit.AddImage(root, x, y, w, h, UiKit.SolidSprite, new Color(0.36f, 0.50f, 0.34f));
            ground.raycastTarget = false;
            var none = System.Array.Empty<MapGroundRect>();
            if (kind != MapGroundKind.Walked)
            {
                PlanetMapFog.Create(ground.transform, kind).Show(new[] { new MapGroundRect(0f, 0f, 1f, 1f, kind) }, none, Vector2.zero);
                return;
            }

            PlanetMapFog.Create(ground.transform, MapGroundKind.Unknown).Show(none, new[]
            {
                new MapGroundRect(0f, 0f, 1f, 0f, kind),
                new MapGroundRect(0f, 1f, 1f, 1f, kind),
                new MapGroundRect(0f, 0f, 0f, 1f, kind),
                new MapGroundRect(1f, 0f, 1f, 1f, kind),
            }, Vector2.zero);
        }

        /// <summary>How the map is moved, for the device in hand.</summary>
        private void ShowHint()
        {
            _hintFor = InputMap.ActiveDevice;
            string key = _hintFor switch
            {
                InputDeviceKind.Touch => "ui.map.pan_hint_touch",
                InputDeviceKind.Gamepad => "ui.map.pan_hint_pad",
                _ => "ui.map.pan_hint",
            };
            _hint.text = HudUi.ExpandKeyTokens(Game.Localizer, L(key));
        }
    }
}
