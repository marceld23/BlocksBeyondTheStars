// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Flight;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// "Launch into space?" — the question E at the cockpit of a LANDED ship asks (#1455). The only way off a
    /// planet used to be a button at the top of the Map tab, and a first-time player standing at the cockpit
    /// never found it ("wie komme ich vom Planeten weg?"). Where the ship can also be flown over the land by hand, the
    /// question has a third answer (#4798, <see cref="StartQuestion"/>). E and Enter go into orbit; "Not yet"
    /// opens the map as the cockpit always did. Inert in space and inside the floating ship interior, where
    /// the cockpit is the helm and the server handles E itself.
    /// </summary>
    public sealed class LaunchPrompt : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>True while the question is on screen — PlayerController leaves E to it then.</summary>
        public bool IsOpen => _shown;

        /// <summary>The E press that opened the prompt must not also answer it — ignore keys this long.</summary>
        private const float KeyGraceSeconds = 0.25f;

        private Canvas _canvas;
        private GameObject _overlay;
        private StartQuestion _question; // what the overlay asks
        private Button _orbit;
        private Text _orbitLabel; // re-set per offer: the label names the live Interact glyph (#2502)
        private bool _shown;
        private float _openedAt;
        private Action _onDecline;

        /// <summary>Shows the question if the player is at the cockpit of a landed ship on a surface. Returns
        /// false (and shows nothing) in space or aboard the floating interior, so the caller keeps its old
        /// behaviour there.</summary>
        public bool TryOffer(Action onDecline)
        {
            if (Game == null || Game.SpaceViewActive || Game.LoadingPlanetType == "ship_interior" || _shown)
            {
                return false;
            }

            if (Game.Views.Entry is { Route: AirRoute.PadToAir })
            {
                return true; // "fly yourself" was the answer a moment ago: the server is about to say yes or no
            }

            EnsureUi(StartQuestion.Of(Game.CanFlyOverPlanets, BodyAllowsFlight()));
            _onDecline = onDecline;

            // #2502: "Into orbit ({key:Interact})" — named per offer, so a rebind or a switch to the pad or a tablet since the
            // first offer reads right ("Into orbit (E)", "Into orbit (X)", "Into orbit (USE)").
            _orbitLabel.text = HudUi.ExpandKeyTokens(Game.Localizer, Tr(StartQuestion.TextKey(StartChoice.Orbit)));

            _overlay.SetActive(true);
            UiKit.OpenModal(_overlay); // #2302: the scrim fades in place, the question rises (TryOffer refuses while shown)
            _shown = true;
            _openedAt = Time.unscaledTime;
            // The buttons need a free cursor (#413 arbiter). #3662: as a menu owner — the touch layer hides while a menu is
            // open; as a mere cursor owner its full-screen look pad (order 100, over this 84) swallowed the taps on a tablet.
            Game.SetMenuOwner(this, true);
            return true;
        }

        private void Update()
        {
            if (!_shown || Time.unscaledTime - _openedAt < KeyGraceSeconds)
            {
                return;
            }

            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (InputMap.Down(InputAction.Interact) || (enter && !AnotherButtonIsSelected()))
            {
                Confirm();
            }
            else if (InputMap.Down(InputAction.UiCancel))
            {
                // #3662: Esc / pad B put the question away (the hint strip says "back") — no launch, no map, and the same
                // press must not also open the pause menu.
                Game?.MarkMenuInputHandled();
                Close();
            }
            else
            {
                TakeArrowKeys();
            }
        }

        /// <summary>Enter presses the button the arrow keys went to; that one hears it by itself.</summary>
        private bool AnotherButtonIsSelected() => Selected() is { } button && button != _orbit.gameObject;

        /// <summary>The button of this question that is selected, or null.</summary>
        private GameObject Selected()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.transform.IsChildOf(_overlay.transform) ? selected : null;
        }

        /// <summary>The first arrow key selects a button, and from there on the keys walk along them. A pad has its own way in
        /// (<see cref="UiNav"/>), and before the first arrow key the space bar must not start anything.</summary>
        private void TakeArrowKeys()
        {
            bool arrow = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow);
            if (arrow && EventSystem.current != null && Selected() == null)
            {
                EventSystem.current.SetSelectedGameObject(_orbit.gameObject);
            }
        }

        private void Confirm()
        {
            TakeKeyPress();
            Close();
            Game?.Network?.SendEnterSpace(); // the server answers with the flight view (or "board your ship first")
        }

        private void FlySelf()
        {
            TakeKeyPress();
            Close();
            if (Game != null && Game.Views.AirFlight != null)
            {
                Game.Views.AirFlight.AskLiftOff();
            }
        }

        /// <summary>The Enter that pressed a button must not open the chat as well: that would hold the ship's controls.</summary>
        private void TakeKeyPress() => Game?.MarkMenuInputHandled();

        private void Decline()
        {
            TakeKeyPress();
            Close();
            _onDecline?.Invoke();
        }

        private void Close()
        {
            if (_overlay != null && Selected() != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            _overlay?.SetActive(false);
            _shown = false;
            Game?.SetMenuOwner(this, false);
        }

        /// <summary>The flight over the land is only offered where the server would allow it: over a body with a sky.</summary>
        private bool BodyAllowsFlight()
            => LandingPadChooser.FindStarMapBody(Game, Game.StarMap?.ActiveLocationId, out _) is { } body
               && AtmosphereFlightRules.CanDiveInto(body.Id, body.Kind, Game.Content?.GetPlanet(body.PlanetType ?? string.Empty));

        private void EnsureUi(StartQuestion question)
        {
            if (_canvas == null)
            {
                _canvas = UiKit.CreateCanvas("LaunchPrompt");
                _canvas.sortingOrder = 84; // above the HUD (60), below the death prompt (85)
                UiNav.Enable(_canvas.gameObject); // gamepad: the stick picks a button, A presses it, B puts the question away
            }

            if (ReferenceEquals(_question, question))
            {
                return;
            }

            if (_overlay != null)
            {
                Destroy(_overlay);
            }

            _question = question;
            bool three = question.Buttons.Count > 2;
            float w = three ? 940f : 640f, h = three ? 270f : 250f;
            var (overlay, panel) = UiKit.AddModalOverlay(_canvas.transform, (1920f - w) / 2f, (1080f - h) / 2f, w, h);
            _overlay = overlay;
            UiKit.AddText(panel, 0, 34, w, 60, Tr(question.TitleKey), 34, new Color(0.96f, 0.97f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            float x = three ? 60f : 45f;
            foreach (var choice in question.Buttons)
            {
                float width = choice == StartChoice.Self ? 250f : 270f;
                AddChoice(panel, choice, x, three ? 150f : 140f, width);
                x += width + (three ? 15f : 10f);
            }

            _overlay.SetActive(false);
        }

        /// <summary>#3662: the way into orbit is the question's primary answer, every other one is secondary.</summary>
        private void AddChoice(Transform panel, StartChoice choice, float x, float y, float width)
        {
            const float h = 72f;
            string text = Tr(StartQuestion.TextKey(choice));
            switch (choice)
            {
                case StartChoice.Orbit:
                    _orbit = UiKit.AddTierButton(panel, x, y, width, h, text, Confirm, ButtonTier.Primary, "btn_join");
                    _orbitLabel = _orbit.GetComponentInChildren<Text>();
                    break;
                case StartChoice.Self:
                    UiKit.AddTierButton(panel, x, y, width, h, text, FlySelf, ButtonTier.Secondary, "btn_singleplayer");
                    break;
                default:
                    UiKit.AddTierButton(panel, x, y, width, h, text, Decline, ButtonTier.Secondary, "btn_close");
                    break;
            }
        }

        private string Tr(string key) => UiKit.Tr(Game?.Localizer, key, Fallback);

        /// <summary>English text while the localizer is not ready. A cached delegate, so a lookup allocates nothing.</summary>
        private static readonly System.Func<string, string> Fallback = key => key switch
        {
            "ui.launch.title" => "Launch into space?",
            "ui.launch.title3" => "Where do you want to fly?",
            "ui.launch.orbit" => "Into orbit ({key:Interact})",
            "ui.launch.self" => "Fly yourself",
            "ui.launch.no" => "Not yet — map",
            _ => key,
        };

        /// <summary>The canvas is a scene root of its own, so the rig teardown alone would leave it behind — an open
        /// question stayed over the main menu, its buttons calling into a destroyed GameBootstrap (#2936).</summary>
        private void OnDestroy()
        {
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }
    }
}
