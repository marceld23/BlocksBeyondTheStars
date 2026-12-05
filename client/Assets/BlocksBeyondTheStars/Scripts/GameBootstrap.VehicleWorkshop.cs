// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The vehicle workshop (#4260): the player's own speeder and boat designs as the server last sent them, and the
    /// workshop block whose build box the world outlines.</summary>
    public sealed partial class GameBootstrap
    {
        private readonly Dictionary<string, string> _ownVehicleDesigns = new();

        /// <summary>The player's own design code per vehicle kind (<see cref="VehicleDesign.SpeederKind"/>,
        /// <see cref="VehicleDesign.BoatKind"/>); a kind without an entry drives the standard design. The server's copy —
        /// it sends the whole list on join and after every build or reset.</summary>
        public IReadOnlyDictionary<string, string> OwnVehicleDesigns => _ownVehicleDesigns;

        /// <summary>Raised after <see cref="OwnVehicleDesigns"/> changed.</summary>
        public event System.Action OwnVehicleDesignsChanged;

        /// <summary>The scene cell of the vehicle workshop block the player last aimed at — the one whose build box is
        /// outlined (<see cref="VehicleWorkshopFrameView"/>); null when there is none (the view clears it when that block
        /// is gone).</summary>
        public Vector3Int? VehicleWorkshopCell { get; set; }

        private void OnVehicleDesigns(VehicleDesignList m)
        {
            _ownVehicleDesigns.Clear();
            int n = System.Math.Min(m.Kinds?.Length ?? 0, m.Codes?.Length ?? 0);
            for (int i = 0; i < n; i++)
            {
                if (!string.IsNullOrEmpty(m.Kinds[i]) && !string.IsNullOrEmpty(m.Codes[i]))
                {
                    _ownVehicleDesigns[m.Kinds[i]] = m.Codes[i];
                }
            }

            OwnVehicleDesignsChanged?.Invoke();
        }
    }
}
