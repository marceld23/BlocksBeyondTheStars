// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// GameBootstrap's crafting-station affordances (#2912): which stations the server says are usable right now, and
    /// the station lookups by position and by view.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        // --- Station affordances (#1070/#1072): the SERVER says which stations are usable right now. ---

        /// <summary>Lower-case CraftingStation names usable now ("workshop", "refinery", …); hand is implicit.
        /// Replaces the old guess from ship station markers, which never saw a base workbench.</summary>
        public HashSet<string> StationsAvailable { get; } = new HashSet<string>();

        /// <summary>Research (Tech tab) is possible right now — at the cockpit (#1074).</summary>
        public bool ResearchOk { get; private set; }

        /// <summary>Ship modules can be built right now — aboard, with a workshop module (#1074).</summary>
        public bool ShipBuildOk { get; private set; }

        /// <summary>False until the first StationsInReach arrived — a pre-#1070 host never sends one, and the menu
        /// then falls back to its old ship-marker heuristic instead of dimming everything.</summary>
        public bool StationsKnown { get; private set; }

        /// <summary>Raised after every StationsInReach update (the menu re-evaluates its gates).</summary>
        public event System.Action StationsInReachChanged;

        /// <summary>The last "where is the nearest …?" answer (#1072); null before the first one.</summary>
        public StationLocation LastStationLocation { get; private set; }

        public event System.Action<StationLocation> StationLocated;

        /// <summary>Type of the nearest station within <paramref name="range"/> blocks, or empty.</summary>
        public string NearestStationType(Vector3 pos, float range)
            => StationPick.Nearest(Stations, pos.x, pos.y, pos.z, range, Circumference)?.Type ?? string.Empty; // both ground axes wrap (torus)

        /// <summary>The station the player is looking AT: raycast forward and return the station whose block the ray hit,
        /// else the one nearest the hit point (so a cramped ship's many stations don't all read as the one you happen to
        /// stand on, and in a column of stacked stations the block in the crosshair wins — <see cref="StationPick.Looked"/>).
        /// Empty if the aim doesn't land on a station. Used in preference to <see cref="NearestStationType"/>.</summary>
        public string LookedStationType(Camera cam, float range)
        {
            if (cam == null || Stations.Length == 0
                || !Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, range))
            {
                return string.Empty;
            }

            var p = hit.point;
            var n = hit.normal;
            return StationPick.Looked(Stations, p.x, p.y, p.z, n.x, n.y, n.z, Circumference)?.Type ?? string.Empty;
        }

        /// <summary>Start's subscriptions for the station affordances: the stations in reach and a located station.
        /// Called once from <see cref="Start"/>, before the transport connects.</summary>
        private void WireStations()
        {
            Network.StationsInReachReceived += m =>
            {
                StationsAvailable.Clear();
                foreach (var s in m.Available ?? System.Array.Empty<string>())
                {
                    StationsAvailable.Add(s);
                }

                ResearchOk = m.ResearchOk;
                ShipBuildOk = m.ShipBuildOk;
                StationsKnown = true;
                StationsInReachChanged?.Invoke();
            };
            Network.StationLocationReceived += m =>
            {
                LastStationLocation = m;
                StationLocated?.Invoke(m);
            };
        }
    }
}
