// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using TMPro;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The pinned card of the HUD: what is still missing for the thing the player works on, in the right column's stack, so
    /// nobody has to open the menu again while out collecting. Either the recipe the player pinned in the crafting menu
    /// (<see cref="ClientSettings.PinnedRecipe"/>), or — on the guided path, while nothing is pinned — the parts of the current
    /// target (#4870). <see cref="PinTargets"/> decides and counts from what the client already knows; nothing is asked of the
    /// server. <see cref="HudUi"/> makes one and turns it; the text is worked out again only when something it reads changed.
    /// </summary>
    public sealed class HudPinnedRecipe
    {
        public const float Width = 250f, OwnHeight = 132f;
        private const float BodyTop = 46f, BodyWidth = 230f, Bottom = 8f;

        private readonly GameBootstrap _game;
        private readonly TMP_Text _header, _title, _body;
        private readonly string _ok = "#" + ColorUtility.ToHtmlStringRGB(UiKit.Ok);
        private readonly System.Func<CraftingStation, bool> _stationInReach;
        private (string Pin, bool Parts, int Knowledge, int Blueprints, int Stations, Localizer Loc) _readFor;
        private (GuidedPathState Path, NetItemStack[] Personal, NetItemStack[] Cargo, NetItemStack[] PathCargo, NetItemStack[] Worn, ICollection<string> Unlocked) _readFrom;
        private PinCard _card;

        public HudPinnedRecipe(GameObject panel, GameBootstrap game)
        {
            Panel = panel;
            _game = game;
            _stationInReach = s => !game.StationsKnown || s == CraftingStation.Hand || game.StationsAvailable.Contains(s.ToString().ToLowerInvariant());
            var root = panel.transform;
            _header = UiText.Add(root, 10, 6, BodyWidth, 18, string.Empty, 12, UiKit.CyanDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            _title = UiText.Add(root, 10, 24, BodyWidth, 20, string.Empty, 14, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            _body = UiText.Add(root, 10, BodyTop, BodyWidth, OwnHeight - BodyTop, string.Empty, 12, UiKit.TextCol, TextAnchor.UpperLeft);
            UiText.Fit(_header);
            UiText.Fit(_title);
            UiText.Wrap(_body);
            panel.SetActive(false);
        }

        public GameObject Panel { get; }

        /// <summary>Shows, updates or hides the card. True while it shows; its size is final then, the stack may place it.</summary>
        public bool Refresh(ClientSettings settings, Localizer loc, out bool appeared)
        {
            appeared = false;
            if (_game.Content == null || _game.SpaceViewActive)
            {
                Show(false);
                return false;
            }

            bool changed = Read(settings, loc);
            bool show = _card != null;
            appeared = show && !Panel.activeSelf;
            Show(show);
            if (show && (changed || appeared))
            {
                Write(loc);
            }

            return show;
        }

        private void Show(bool show)
        {
            if (Panel.activeSelf != show)
            {
                Panel.SetActive(show);
            }
        }

        /// <summary>The stations in reach as one number: the set is filled again in place, so its reference tells nothing.</summary>
        private int StationsNow()
        {
            int sum = _game.StationsKnown ? 1 : 0;
            foreach (string station in _game.StationsAvailable)
            {
                sum += station.GetHashCode();
            }

            return sum;
        }

        /// <summary>Works the card out again when anything it is made of changed. The lists are replaced as a whole by the
        /// server's updates, so the references tell.</summary>
        private bool Read(ClientSettings settings, Localizer loc)
        {
            bool parts = settings != null && settings.VegaHints && settings.PathPartsOnHud;
            var unlocked = _game.UnlockedBlueprints;
            var readFor = (settings?.PinnedRecipe, parts, _game.Knowledge, unlocked.Count, StationsNow(), loc);
            var readFrom = (_game.GuidedPath, _game.Personal, _game.Cargo, _game.PathCargo, _game.Equipment, (ICollection<string>)unlocked);
            if (readFor.Equals(_readFor) && readFrom.Equals(_readFrom))
            {
                return false;
            }

            _readFor = readFor;
            _readFrom = readFrom;

            // Counting reads the content, the stack lists and the stations in reach; the factory terminal stays empty here.
            var gate = new CraftGateInput(_game.Content, false, unlocked, _game.Personal, _game.Cargo, _game.Equipment, _game.Aboard, 0, 0, null, _stationInReach);
            _card = PinTargets.Resolve(settings?.PinnedRecipe, _game.GuidedPath, parts, _game.Knowledge, gate, _game.PathCargo);
            return true;
        }

        private void Write(Localizer loc)
        {
            _header.text = _card.Header(loc);
            _title.text = _card.Title(loc);
            string body = _card.Body(loc, _ok);
            _body.text = body;

            // The card is as high as its text; the player's own pin keeps the height it always had while its text fits.
            float text = Mathf.Ceil(_body.GetPreferredValues(body, BodyWidth, 0f).y);
            float height = Mathf.Max(_card.Own ? OwnHeight : 0f, BodyTop + text + Bottom);
            _body.rectTransform.sizeDelta = new Vector2(BodyWidth, height - BodyTop);
            var rt = (RectTransform)Panel.transform;
            rt.sizeDelta = new Vector2(Width, height);
        }
    }
}
