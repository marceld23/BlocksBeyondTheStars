// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The client-side catalogue of bundled arcade minigames, loaded from
    /// <c>StreamingAssets/data/minigames/catalog.json</c>. It is the single source of truth for which games exist,
    /// their title/description locale keys (resolved through the shared <c>Localizer</c>), and — crucially — how a
    /// data cube's opaque <see cref="long"/> seed maps to a concrete game (<see cref="GameForSeed"/>). The server
    /// never reads this; it only places cubes with seeds, so the same build resolves every cube to the same game on
    /// every client.
    /// </summary>
    public sealed class MinigameCatalog
    {
        [Serializable]
        public sealed class Entry
        {
            public string key = "";
            public string entry = "";   // path under minigames/, e.g. "snake/index.html"
            public string icon = "";
            public string titleKey = "";   // locale key, e.g. "minigame.blockfall.title"
            public string descKey = "";    // locale key, e.g. "minigame.blockfall.card_desc"
        }

        [Serializable] private sealed class File_ { public Entry[] games; }

        public List<Entry> Games { get; } = new List<Entry>();

        /// <summary>True when the catalogue could not be loaded into a usable state (file missing, malformed
        /// JSON, or no games parsed). Lets the Arcade tell "content is broken" apart from "player owns nothing"
        /// (#425 N13): a broken catalogue resolves every data cube's seed to null via <see cref="GameForSeed"/>,
        /// so a player who actually owns cubes would otherwise see a misleading "nothing unlocked" screen.</summary>
        public bool Broken { get; private set; }

        private static MinigameCatalog _loaded;

        /// <summary>Loads (once) the catalogue from bundled content. Returns the cached instance on repeat calls.</summary>
        public static MinigameCatalog Load()
        {
            if (_loaded != null)
            {
                return _loaded;
            }

            var cat = new MinigameCatalog();
            try
            {
                string path = Path.Combine(StreamingAssetsCache.DataDir, "minigames", "catalog.json");
                if (File.Exists(path))
                {
                    var parsed = JsonUtility.FromJson<File_>(File.ReadAllText(path));
                    if (parsed?.games != null)
                    {
                        foreach (var g in parsed.games)
                        {
                            if (g != null && !string.IsNullOrEmpty(g.key)) cat.Games.Add(g);
                        }
                    }
                }
                else
                {
                    Debug.LogWarning($"[MinigameCatalog] catalog.json not found at {path}");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MinigameCatalog] failed to load: {e.Message}");
            }

            // A healthy bundled catalogue always parses at least one game; an empty list means the load failed
            // (missing file, parse error, or an empty array) — flag it so the Arcade can say so plainly.
            cat.Broken = cat.Games.Count == 0;

            _loaded = cat;
            return cat;
        }

        /// <summary>Which game a data cube with this seed holds, or null if the catalogue is empty. Deterministic
        /// across clients of the same build (same catalogue order → same mapping). #4154: only the first
        /// <see cref="BlocksBeyondTheStars.Client.Minigames.MinigameRegistry.CubeGameCount"/> games come from a cube, so an appended game never
        /// changes which game an existing cube gives.</summary>
        public Entry GameForSeed(long seed)
        {
            int n = BlocksBeyondTheStars.Client.Minigames.MinigameRegistry.CubeGames(Games.Count);
            if (n == 0) return null;
            int idx = (int)(((seed % n) + n) % n);
            return Games[idx];
        }

        public Entry Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < Games.Count; i++)
            {
                if (Games[i].key == key) return Games[i];
            }

            return null;
        }
    }
}
