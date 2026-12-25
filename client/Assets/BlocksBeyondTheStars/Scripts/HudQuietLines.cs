// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The quiet lines of the HUD: the held item's name over the hotbar, the short controls line (it leaves again
    /// while it names nothing special), and at the top of the screen the heading (on foot) or the word that the ship is in
    /// space — and the soft dark plates that keep lone lines readable in front of a bright world. <see cref="HudUi"/> makes
    /// one and turns it every frame.</summary>
    public sealed class HudQuietLines
    {
        private const float ControlsLineSeconds = 14f, FadeSeconds = 0.8f;
        private const float HeldNameW = 400f, HeldNameH = 24f;

        /// <summary>How far the held item's name stands over the hotbar's cells: above the slot-action badge.</summary>
        public const float HeldNameLift = 62f;

        private readonly HudCompassStrip _strip;
        private readonly TMP_Text _inSpace;
        private TMP_Text _heldName;
        private float _hintAge, _heldNameX;
        private string _hintShown;

        private readonly List<(TMP_Text Text, Image Plate)> _plates = new List<(TMP_Text, Image)>();
        private readonly List<(string Text, Vector2 At)> _plateShown = new List<(string, Vector2)>();
        private string _air;
        private (int Degrees, bool Breathable, Localizer Loc) _airFor;

        /// <summary>The controls line stays up: the player asked for the full one, or it names a key that only counts right now
        /// (swimming, flying, a block in hand that can be turned, the other side).</summary>
        public bool HintStays { get; set; }

        public HudQuietLines(Transform root, GameBootstrap game, float width)
        {
            _strip = HudCompassStrip.Create(root, game, width);
            _inSpace = UiText.Add(root, width / 2f - 100, 8, 200, 22, string.Empty, 16, UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiText.Style(_inSpace, UiText.Look.Glow);
        }

        /// <summary>The held item's name stands over the hotbar (called by the hotbar's own build).</summary>
        public void PlaceHeldName(Transform hotbar, float width, float hotbarY)
        {
            _heldNameX = (width - HeldNameW) / 2f;
            _heldName = UiText.Add(hotbar, _heldNameX, hotbarY - HeldNameLift, HeldNameW, HeldNameH, string.Empty, 18, Color.white,
                TextAnchor.MiddleCenter, FontStyle.Bold, UiText.Look.Outline);
            UiText.Fit(_heldName, 12f); // a long name shrinks; the pickup feed stacks around it (HudUi.PickupFeed.cs)
        }

        /// <summary>Names the item in hand for as long as it is held; an empty slot has no name.</summary>
        public void SayHeld(string name)
        {
            if (_heldName != null && !string.Equals(_heldName.text, name, System.StringComparison.Ordinal))
            {
                _heldName.text = name;
            }
        }

        /// <summary>The place the held item's name takes with its top at <paramref name="y"/>, as wide as the name.</summary>
        public HudRect HeldNameAt(float y)
        {
            float w = _heldName == null ? 0f : Mathf.Min(_heldName.preferredWidth, HeldNameW);
            return new HudRect(_heldNameX + ((HeldNameW - w) / 2f), y, w, HeldNameH);
        }

        /// <summary>The place the held item's name takes now; no width while there is none.</summary>
        public HudRect HeldNamePlace => HeldNameAt(_heldName == null ? 0f : -_heldName.rectTransform.anchoredPosition.y);

        /// <summary>Puts the top of the held item's name at <paramref name="y"/>.</summary>
        public void MoveHeldName(float y)
        {
            if (_heldName != null && !Mathf.Approximately(_heldName.rectTransform.anchoredPosition.y, -y))
            {
                _heldName.rectTransform.anchoredPosition = new Vector2(_heldNameX, -y);
            }
        }

        /// <summary>What the air at the player's place is like: "21°C · breathable". The same string until it changes.</summary>
        public string Air(float temperature, bool breathable, Localizer loc)
        {
            var now = (Mathf.RoundToInt(temperature), breathable, loc);
            if (_air == null || !_airFor.Equals(now))
            {
                _airFor = now;
                _air = breathable ? HudUi.ColoredTemp(temperature) + "  ·  " + loc.Get("ui.hud.breathable") : HudUi.ColoredTemp(temperature);
            }

            return _air;
        }

        /// <summary>Lays a soft dark plate under each of these centred lines, as wide as what they say. <paramref name="cover"/>
        /// 0..1 is how much of the world it hides: more for a line in the middle of the picture.</summary>
        public void Back(float cover, params TMP_Text[] lines)
        {
            foreach (var line in lines)
            {
                var plate = UiKit.AddImage(line.transform.parent, 0f, 0f, 10f, 10f, UiKit.PillSprite, new Color(0.01f, 0.03f, 0.07f, cover), Image.Type.Sliced);
                plate.raycastTarget = false;
                plate.enabled = false;
                plate.transform.SetSiblingIndex(line.transform.GetSiblingIndex()); // right behind its line
                _plates.Add((line, plate));
                _plateShown.Add((null, Vector2.zero));
            }
        }

        private void FitPlates()
        {
            for (int i = 0; i < _plates.Count; i++)
            {
                var (text, plate) = _plates[i];
                var line = text.rectTransform;
                bool shows = !string.IsNullOrEmpty(text.text) && text.gameObject.activeSelf;
                if (ReferenceEquals(_plateShown[i].Text, text.text) && plate.enabled == shows && _plateShown[i].At == line.anchoredPosition)
                {
                    continue;
                }

                _plateShown[i] = (text.text, line.anchoredPosition); // the key over the hotbar goes along with the selection
                plate.enabled = shows;
                if (plate.enabled)
                {
                    float width = Mathf.Min(text.preferredWidth, line.rect.width) + 24f, height = line.rect.height + 4f;
                    Vector2 centre = line.anchoredPosition + new Vector2(line.rect.width / 2f, -line.rect.height / 2f);
                    UiKit.Place(plate.gameObject, centre.x - (width / 2f), -centre.y - (height / 2f), width, height);
                }
            }
        }

        public void SaySpace(string text) => _inSpace.text = text;

        /// <summary>Per frame: the heading slides where <paramref name="headingFree"/> leaves it its place, and the short
        /// controls line fades.</summary>
        public void Turn(TMP_Text hint, bool headingFree, float dt)
        {
            _strip.Turn(headingFree, dt);
            FitPlates();
            if (!string.Equals(_hintShown, hint.text, System.StringComparison.Ordinal))
            {
                _hintShown = hint.text;
                _hintAge = 0f;
            }

            _hintAge = HintStays ? 0f : _hintAge + dt;
            hint.alpha = Mathf.Clamp01((ControlsLineSeconds + FadeSeconds - _hintAge) / FadeSeconds);
        }
    }
}
