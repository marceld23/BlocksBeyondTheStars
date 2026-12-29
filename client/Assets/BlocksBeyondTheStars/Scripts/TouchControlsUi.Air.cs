// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The touch buttons over a planet (#4794). Their names in texts: <see cref="AirTouchLabels"/>.</summary>
    public sealed partial class TouchControlsUi
    {
        private AirButtons _air;

        /// <summary>The buttons over a planet are the ones on the screen now: a text then names them (LAND, not USE).</summary>
        internal static bool InAir => Active != null && Active._air != null && Active._air.Shown;

        private void BuildAir(GameObject cluster)
        {
            var root = cluster.transform;
            _actions.Add((InputAction.Interact, MakeButton(root, TouchControl.AirLand)));
            _actions.Add((InputAction.FlightPadChooser, MakeButton(root, TouchControl.AirPads)));
            _actions.Add((InputAction.FlightTargetNext, MakeButton(root, TouchControl.AirTarget)));
            _actions.Add((InputAction.ToggleThirdPerson, MakeButton(root, TouchControl.AirView)));
            _actions.Add((InputAction.PlanetMap, MakeButton(root, TouchControl.AirMap)));
            _heldActions.Add((InputAction.AirAscend, MakeButton(root, TouchControl.AirUp)));
            _heldActions.Add((InputAction.AirDescend, MakeButton(root, TouchControl.AirDown)));

            // A tap switches the boost, as in space: both thumbs are busy with steering.
            var boost = MakeButton(root, TouchControl.AirBoost);
            _actions.Add((InputAction.FlightBoost, boost));
            _air = new AirButtons(cluster, boost.GetComponent<Image>());
            _air.Show(false);
        }

        private sealed class AirButtons
        {
            private readonly GameObject _cluster;
            private readonly Image _boost;

            public AirButtons(GameObject cluster, Image boost)
            {
                _cluster = cluster;
                _boost = boost;
            }

            public bool Shown { get; private set; }

            public void Show(bool shown)
            {
                Shown = shown;
                SetActive(_cluster, shown);
                var color = shown && InputMap.AirBoost() ? RunLit : RunIdle;
                if (_boost != null && _boost.color != color)
                {
                    _boost.color = color;
                }
            }
        }
    }
}
