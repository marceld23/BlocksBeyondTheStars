// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Film;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Which stage this device gets for the second half of the start film (<see cref="IFilmStage"/>).</summary>
    internal static class FilmStages
    {
        /// <summary>Whether there is one: not in the browser and not on the smallest preset.</summary>
        public static bool Wanted(AppShell shell)
            => IntroFilm.HasSurface && shell.Content != null && shell.Settings != null && StartOrder.WantsSurface(AppShell.InBrowser, (int)shell.Settings.Preset);

        /// <summary>The stage for the film's second half, or null: the film then ends in orbit by itself. It cannot stop the film: what
        /// goes wrong in it is logged and turns it off.</summary>
        /// <param name="shell">Content and settings.</param>
        /// <param name="root">The film's root; it is destroyed when the film ends.</param>
        /// <param name="camera">The film's camera, tagged as the main camera.</param>
        /// <param name="set">The space set, for the ship and its materials.</param>
        /// <param name="reading">The landscape's file, if reading it has begun already.</param>
        public static SafeFilmStage Create(AppShell shell, Transform root, Camera camera, IntroFilmSet set, FilmSetReading reading)
        {
            if (!Wanted(shell))
            {
                return null;
            }

            try
            {
                return new SafeFilmStage(new FilmGroundStage(shell, root, camera, set, reading), Tell);
            }
            catch (System.Exception e)
            {
                Tell(e);
                return null;
            }
        }

        private static void Tell(System.Exception e) => Debug.LogWarning($"[Film] The landscape is left out: {e}");
    }
}
