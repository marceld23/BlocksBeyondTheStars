// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a save's ground depends on beside its seed, as the join tells it: the client's own generators (planet map, orbit
    /// globe, minimap) apply the same settings as the server or they would show another world.</summary>
    public readonly struct TerrainSettings
    {
        public TerrainSettings(bool continents, int generation, bool lavaCoreVolcanoes = false, string startBodyId = "")
        {
            Continents = continents;
            Generation = generation;
            LavaCoreVolcanoes = lavaCoreVolcanoes;
            StartBodyId = startBodyId;
        }

        /// <summary>Whether the save was created with continents (#704).</summary>
        public bool Continents { get; }

        /// <summary>The terrain generation the save was created with (#1644).</summary>
        public int Generation { get; }

        /// <summary>Whether the save has lava-core volcanoes (#1631).</summary>
        public bool LavaCoreVolcanoes { get; }

        /// <summary>The save's start planet (#4550): its landscape always rolls an average character. Null or empty from an older server.</summary>
        public string? StartBodyId { get; }

        /// <summary>Whether a body is the save's start planet.</summary>
        public bool IsStartBody(string? bodyId) => !string.IsNullOrEmpty(StartBodyId) && StartBodyId == bodyId;
    }
}
