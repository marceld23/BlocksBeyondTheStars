// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4727: the unread net fragments on the landing map — and the great ruins a rumour led to (#4926) —, with the glyph, colour
    /// and dark disc of the planet map's marker, and one line above the map that names each kind. A layer of its own under the pads that takes no click: the map opens with the list
    /// from the last landing when it has one, which carries no signals, and the server's answer then fills only this layer.
    /// </summary>
    public sealed class LandMapSignals : MonoBehaviour
    {
        private const float KeyRise = 21f;
        private const float KeyWidth = 300f;

        private GameBootstrap _game;
        private string _bodyId;
        private int _circ;
        private Vector2 _map;
        private List<(float X, float Y)> _pads;
        private int _seenVersion;

        /// <summary>Lays the layer over the strip (<paramref name="left"/>/<paramref name="top"/> its corner in the panel); what is
        /// added to the panel after it covers it.</summary>
        public static void Attach(Transform panel, GameBootstrap game, string bodyId, NetLandingPad[] pads, float left, float top,
            float mapW, float mapH, int circ)
        {
            if (panel == null || game == null)
            {
                return;
            }

            var go = new GameObject("FragmentSignals", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            UiKit.Place(go, left, top, mapW, mapH);
            var layer = go.AddComponent<LandMapSignals>();
            layer._game = game;
            layer._bodyId = bodyId;
            layer._circ = circ;
            layer._map = new Vector2(mapW, mapH);
            layer._pads = LandMapSpots.PadCorners(pads, circ, mapW, mapH);
            layer.Draw();
        }

        private void Update()
        {
            if (_game != null && _game.LandingPadBook.Version != _seenVersion)
            {
                Draw();
            }
        }

        private void Draw()
        {
            _seenVersion = _game.LandingPadBook.Version;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            var signals = _game.LandingPadBook.SignalsFor(_bodyId);
            foreach (var signal in signals)
            {
                var (x, y) = LandMapSpots.SignalCorner(signal.X, signal.Z, _circ, _map.x, _map.y, _pads);
                Mark(signal.Type, x, y, LandMapSpots.SignalSize);
            }

            // One name per kind of mark, side by side: the fragments, then the ruins a rumour led to (#4926).
            float at = 0f;
            for (int i = 0; i < signals.Length && at < _map.x; i++)
            {
                if (i > 0 && signals[i].Type == signals[i - 1].Type)
                {
                    continue;
                }

                Mark(signals[i].Type, at, -KeyRise, 18f);
                var name = UiKit.AddText(transform, at + 24f, -KeyRise, KeyWidth, 18f, signals[i].Name, 14, WorldMap.PoiLook(signals[i].Type).col);
                UiKit.FitLabelSingleLine(name, KeyWidth, 11, 14);
                at += KeyWidth + 30f;
            }
        }

        private void Mark(string type, float x, float y, float size)
        {
            var (glyph, col, _) = WorldMap.PoiLook(type);
            UiKit.AddImage(transform, x, y, size, size, UiKit.DiscSprite, WorldMap.DiscCol);
            UiKit.AddText(transform, x, y, size, size, glyph, Mathf.RoundToInt(size / 1.3f), col, TextAnchor.MiddleCenter);
        }
    }
}
