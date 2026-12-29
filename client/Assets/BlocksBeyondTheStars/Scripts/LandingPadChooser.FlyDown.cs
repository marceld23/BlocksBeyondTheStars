// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The way down without a pad (#4797): next to Cancel stands a button to fly down oneself and land anywhere, on the map
    /// and already while the pads are being read. So nobody has to find out alone that pushing on against a planet leads there too.</summary>
    public sealed partial class LandingPadChooser
    {
        private static readonly Color FlyDownColor = new Color(0.10f, 0.46f, 0.60f, 0.98f);

        /// <summary>The question of the panel: which pad, or — with a way down — how to land at all.</summary>
        private string TitleText() => _flyDown != null
            ? Loc("ui.space.land_how", "How do you want to land?")
            : Loc("ui.space.pad_choose", "Choose a landing pad");

        /// <summary>The bottom row: Cancel alone in the middle, or the way down beside it.</summary>
        private void AddWaysOut(Image panel, float pw, float y, float h)
        {
            const float gap = 16f, side = 24f;
            float cancelW = 180f;
            float x = (pw - 220f) * 0.5f;
            if (_flyDown != null)
            {
                float flyW = Mathf.Min(420f, pw - (2f * side) - gap - cancelW);
                x = (pw - flyW - gap - cancelW) * 0.5f;
                var fly = UiKit.AddButton(panel.transform, x, y, flyW, h, FlyDownText(), FlyDown);
                fly.image.color = FlyDownColor;
                x += flyW + gap;
            }
            else
            {
                cancelW = 220f;
            }

            UiKit.AddButton(panel.transform, x, y, cancelW, h, Loc("ui.action.close", "Cancel (Esc)"), Cancel);
        }

        /// <summary>Over a gas world nobody lands anywhere but on its decks, so nothing else is promised there.</summary>
        private string FlyDownText()
        {
            string type = FindStarMapBody(Game, _choosePadBody, out _)?.PlanetType;
            return Game.Content?.GetPlanet(type ?? string.Empty) is { IsGasWorld: true }
                ? Loc("ui.space.fly_down", "Fly down yourself")
                : Loc("ui.space.fly_down_land", "Fly yourself and land anywhere");
        }

        /// <summary>No pad was chosen: the owner hears that first, then the ship goes down.</summary>
        private void FlyDown()
        {
            var flyDown = _flyDown;
            Cancel();
            flyDown?.Invoke();
        }
    }
}
