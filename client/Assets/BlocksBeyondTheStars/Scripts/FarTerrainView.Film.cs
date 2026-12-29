// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The far land for a world without a server: the landscape of the first-start film (<see cref="FilmLandscape"/>) tells the
    /// view its world itself and lets it build behind the running picture.</summary>
    public sealed partial class FarTerrainView
    {
        private bool _veiled;

        /// <summary>Whether every patch of the wanted range stands.</summary>
        internal bool AllBuilt => ActiveRange > 0 && _plannedRange == ActiveRange && PendingPatchCount() == 0 && _upload.Geometry == null;

        /// <summary>Tells the view its world, as the server's message does.</summary>
        internal void ShowWorld(FarTerrainWorldInfo info) => OnWorldInfo(info);

        /// <summary>While veiled the view builds and draws nothing. The film's world has no trees that stand past its own blocks, so the
        /// watch for them rests for good.</summary>
        internal void Veil(bool veiled)
        {
            _veiled = veiled;
            _maskOriginCx = int.MinValue; // the real chunks come or go with the veil: ask again where they stand
            if (TryGetComponent<GiantTreeEdgeView>(out var edge))
            {
                edge.enabled = false;
            }

            if (_root != null)
            {
                _root.gameObject.SetActive(Drawn(ActiveRange > 0));
            }
        }

        private bool Drawn(bool show) => show && !_veiled;
    }
}
