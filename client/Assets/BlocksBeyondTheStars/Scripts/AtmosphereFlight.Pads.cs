// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the pilot wants to land (#4797): the pads in sight, the pad list, the keys, and the line that says what E does. The line
    /// and the key ask the same rule (<see cref="Wanted"/>), so the ship never does something else than the player has read.
    /// </summary>
    public sealed partial class AtmosphereFlight
    {
        private const float PadListEvery = 20f;     // somebody else may have landed there since
        private const float PadSightEvery = 0.25f;
        private const float SlowDownFrom = 6f, SlowDownTo = 16f; // seconds of flying with nothing to land on

        private readonly PadSight _pads = new PadSight();
        private PadMarksUi _padMarks;
        private LandingCancelKey _cancelKey;
        private LandingPadRef? _picked; // out of the pad list, and not asked for yet
        private float _nextPadList;
        private float _nextPadSight;
        private float _aimless;
        private PadMark _namedMark;
        private string _markName = string.Empty;
        private string _landLine = string.Empty;
        private (string Key, string Reason, string Name, InputDeviceKind Device, Localizer Loc, (ClientSettings, int, PadGlyphSet, bool) Stamp) _landLineOf;

        /// <summary>The pads in sight, for their marks.</summary>
        internal PadSight Pads => _pads;

        /// <summary>The server's pads of this world, null while there is no list.</summary>
        internal NetLandingPad[] PadList => Game.LandingPadBook.PadsFor(Game.Air.BodyId);

        /// <summary>The pad chosen in the pad list: fly there and land. It is asked for as soon as the world runs again; behind a pause the
        /// server hears nothing.</summary>
        public void LandOnPicked(PadPick pick)
        {
            if (_active && Game.Airborne && (string.IsNullOrEmpty(pick.BodyId) || pick.BodyId == Game.Air.BodyId))
            {
                _picked = pick.IsBase ? LandingPadRef.Base(pick.CellX, pick.CellY, pick.CellZ) : LandingPadRef.Old(pick.PadIndex);
            }
        }

        /// <summary>A flight begins: nothing is chosen, and the list is asked for again.</summary>
        private void ResetPads()
        {
            _pads.Clear();
            _picked = null;
            _nextPadList = _nextPadSight = _aimless = 0f;
            if (_padMarks == null)
            {
                _padMarks = gameObject.AddComponent<PadMarksUi>();
                _padMarks.Flight = this;
                _cancelKey = gameObject.AddComponent<LandingCancelKey>();
                _cancelKey.Flight = this;
            }
        }

        /// <summary>The pads in sight, and one frame of the open pad list; true while it is open, for then the ship gets no input.</summary>
        private bool TickPads()
        {
            var list = Game.Views.PadChooser;
            bool open = list != null && list.IsOpen;
            if (!open && !Game.WorldPaused && Time.time >= _nextPadList)
            {
                _nextPadList = Time.time + PadListEvery;
                Game.Network?.SendRequestLandingPads(Game.Air.BodyId);
            }

            if (Time.time >= _nextPadSight)
            {
                _nextPadSight = Time.time + PadSightEvery;
                _pads.Update(PadList, _pose.X, _pose.Z, Game.FarSightNow, Game.Circumference);
            }

            if (open && !Game.AwaitingRespawnConfirm)
            {
                list.Tick();
            }

            return open;
        }

        /// <summary>The keys and the line of the landing, every frame without an open menu.</summary>
        private void TickLanding(in AirInput input, float dt)
        {
            if (Game.WorldPaused || (Entry != null && Entry.Route is AirRoute.AirToSpace or AirRoute.PadToAir))
            {
                return;
            }

            if (_picked is { } pad)
            {
                _picked = null;
                _pads.Select(pad);
                Ask(pad, 0f, 0f);
            }

            bool flown = _landing is { Phase: LandingPhase.Flying or LandingPhase.Asked };
            if (Pressed(InputAction.FlightPadChooser))
            {
                OpenPadList();
                return;
            }

            if (!flown && Pressed(InputAction.FlightTargetNext))
            {
                _pads.SelectNext(_pose.Yaw);
            }

            if (!Landing && Pressed(InputAction.Interact))
            {
                LandAsWanted();
            }

            _aimless = !Landing && Game.Air.Spot == null && Wanted() == null ? _aimless + dt : _aimless;
            ShowLandingLine();
        }

        private static bool Pressed(InputAction action) => InputMap.Down(action) && !VoiceChat.TalkKeyClaims(action);

        private void OpenPadList()
        {
            var hud = Game.Views.FlightHud;
            if (Game.Views.PadChooser != null && hud != null && hud.Root != null)
            {
                string body = Game.Air.BodyId;
                Game.Views.PadChooser.Open(body, LandingPadChooser.FindStarMapBody(Game, body, out _)?.Name ?? string.Empty, hud.Root, LandOnPicked);
            }
        }

        /// <summary>The pad E leads to: the chosen one; else the ground under the ring comes first, and without a ring — the ship is too
        /// high or too fast for one, or there is only a deck to stand on — the nearest pad in sight. Null = open ground.</summary>
        private PadMark Wanted()
        {
            if (_pads.Selected is { Landable: true } chosen)
            {
                return chosen;
            }

            var spot = Game.Air.Spot;
            bool deckOnly = spot is { Grade: LandingGrades.No, Reason: (byte)LandingRefusal.DecksOnly };
            return spot == null || deckOnly ? _pads.Nearest : null;
        }

        /// <summary>E: to the pad, to the place under the ring, or to the next good one from here.</summary>
        private void LandAsWanted()
        {
            if (Wanted() is { } mark)
            {
                Ask(mark.Ref, 0f, 0f);
                return;
            }

            if (Game.Air.Spot is { Grade: LandingGrades.Good or LandingGrades.Legs } spot)
            {
                Ask(null, spot.X + 0.5f, spot.Z + 0.5f);
                return;
            }

            Ask(null, (float)WorldConstants.WrapX((double)_pose.X, Game.Circumference), (float)WorldConstants.WrapZ((double)_pose.Z, Game.Circumference));
        }

        // ---------------------------------------------------------------- the line

        private void ShowLandingLine()
        {
            if (Landing)
            {
                ShowRunningLanding();
            }
            else if (Wanted() is { } mark)
            {
                Say(FlightSymbol.Pad, "ui.air.land_pad", name: NameOf(mark));
            }
            else if (Game.Air.Spot is { } spot)
            {
                var look = LandingRingLook.Of(spot);
                Say(look.Sign switch
                {
                    LandingRingSign.Good => FlightSymbol.Check,
                    LandingRingSign.Legs => FlightSymbol.Legs,
                    LandingRingSign.No => FlightSymbol.Cross,
                    _ => FlightSymbol.Wait,
                }, look.TextKey, look.ReasonKey);
            }
            else if (_aimless is > SlowDownFrom and < SlowDownTo)
            {
                Say(FlightSymbol.None, "ui.air.slow_down"); // once in a flight
            }
        }

        private void ShowRunningLanding()
        {
            if (_landing.Phase == LandingPhase.Flying)
            {
                Say(_landing.Pad != null ? FlightSymbol.Pad : FlightSymbol.Check, "ui.air.landing");
            }
            else if (_landing.Waited >= LandingRun.SearchingAfter)
            {
                // Also while the ship hangs there: when its place was lost in the last moment, the server looks for another one.
                Say(FlightSymbol.Wait, "ui.air.searching");
            }
        }

        /// <summary>The line for this frame, put together again only when something in it changed.</summary>
        private void Say(FlightSymbol symbol, string key, string reason = "", string name = "")
        {
            var loc = Game.Localizer;
            if (loc == null || key.Length == 0)
            {
                return;
            }

            var now = (key, reason, name, InputMap.ActiveDevice, loc, HudUi.GlyphStamp);
            if (!now.Equals(_landLineOf))
            {
                _landLineOf = now;
                string line = HudUi.ExpandKeyTokens(loc, loc.Get(key)).Replace("{0}", name);
                _landLine = reason.Length > 0 ? loc.Get(reason) + " · " + line : line;
            }

            Game.Views.FlightHud?.LandingLine(symbol, _landLine);
        }

        private string NameOf(PadMark mark)
        {
            if (!ReferenceEquals(mark, _namedMark))
            {
                _namedMark = mark;
                _markName = PadMarksUi.NameOf(mark, PadList, LandingText);
            }

            return _markName;
        }
    }
}
