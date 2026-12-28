// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The world a station or a wreck in space belongs to (#4731): the one rule for the big planet outside its windows
    /// (<c>StationBackdrop</c>) and for the sky around it, which leaves that world out (<c>SkyBodiesView</c>). With two rules
    /// the planet could hang there twice, or not at all.
    /// </summary>
    public static class StationHost
    {
        /// <summary>The host of <paramref name="station"/> in its own system: the body the server names, else the nearest planet
        /// or moon (a generated station stands at the place of its host). Null when the system holds none.</summary>
        public static NetBody? Of(NetStarSystem system, NetBody station)
        {
            NetBody? nearest = null;
            float best = float.MaxValue;
            foreach (var body in system.Bodies)
            {
                if (!string.IsNullOrEmpty(station.ParentId) && body.Id == station.ParentId)
                {
                    return body;
                }

                if (body.Kind != "Planet" && body.Kind != "Moon")
                {
                    continue;
                }

                float dx = body.SystemX - station.SystemX, dy = body.SystemY - station.SystemY, dz = body.SystemZ - station.SystemZ;
                float distance = (dx * dx) + (dy * dy) + (dz * dz);
                if (distance < best)
                {
                    best = distance;
                    nearest = body;
                }
            }

            return nearest;
        }

        /// <summary>The host of the station the player is aboard, with its system. The station is the active place of the map,
        /// else (a map from before the boarding, an older server) the one called <paramref name="stationName"/>; when the map
        /// knows neither, the active place itself if it is a world. Null when there is no host: then there is nothing to draw.</summary>
        public static (NetStarSystem System, NetBody Host)? Aboard(StarMapData? map, string? stationName)
        {
            (NetStarSystem System, NetBody Body)? byName = null, active = null;
            foreach (var system in map?.Systems ?? System.Array.Empty<NetStarSystem>())
            {
                foreach (var body in system.Bodies)
                {
                    bool here = body.Id == map!.ActiveLocationId;
                    if (body.Kind == "SpaceStation" && here)
                    {
                        return With(system, Of(system, body));
                    }

                    if (body.Kind == "SpaceStation" && byName is null && !string.IsNullOrEmpty(stationName) && body.Name == stationName)
                    {
                        byName = (system, body);
                    }
                    else if (here && IsWorld(body))
                    {
                        active = (system, body);
                    }
                }
            }

            return byName is { } named ? With(named.System, Of(named.System, named.Body)) : active;
        }

        private static bool IsWorld(NetBody body)
            => body.Kind is "Planet" or "Moon" || WorldConstants.IsAsteroidType(body.PlanetType);

        private static (NetStarSystem, NetBody)? With(NetStarSystem system, NetBody? host) => host is null ? null : (system, host);
    }
}
