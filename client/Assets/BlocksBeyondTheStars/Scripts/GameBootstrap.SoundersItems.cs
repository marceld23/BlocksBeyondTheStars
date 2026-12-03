// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Sounders;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Sounders' items on the client (#3352/#3353): the server opens the note-key minigame for a Song Disc a Song Spindle
    /// sings (<see cref="StoryMinigameUI"/>), and re-sends it with a new failure count after a failed try — the open window
    /// takes the count; a new world closes the window. The Resonance Blaster in hand opens the melody bar for free play in the
    /// Sounder voice; putting it away closes the bar again (only the bar it opened).
    /// <para>The random mini events (#4152) share the story-minigame window and keep their client effects here
    /// (<see cref="IncidentEffects"/>).</para>
    /// </summary>
    public sealed partial class GameBootstrap
    {
        private bool _blasterOpenedMelodyBar;

        /// <summary>#4152: the incident effects the server switched on — the drive failure (<c>SpaceView.Flight.cs</c>: no
        /// thrust) and the night of shooting stars (<see cref="ShootingStars"/>). Forgotten with every join.</summary>
        public IncidentEffectsState IncidentEffects { get; } = new IncidentEffectsState();

        /// <summary>The story-minigame subscriptions (the note key's and, #4154, an incident's — the same window); called from
        /// <see cref="WireKnowledge"/>.</summary>
        private void WireSoundersItems()
        {
            Network.StoryMinigameStartReceived += m => StoryMinigameUI.Show(this, m);
            Network.JoinAccepted += _ => StoryMinigameUI.CloseCurrent();
            Network.IncidentStateReceived += OnIncidentState; // #4152
            Network.JoinAccepted += _ => IncidentEffects.Clear(); // another world or a reconnect: the server re-sends what holds
        }

        /// <summary>#4155: an incident effect switched — the drive's alarm when it fails, its spool-up when it restarts.</summary>
        private void OnIncidentState(BlocksBeyondTheStars.Networking.Messages.IncidentState m)
        {
            string cue = IncidentEffectsState.CueFor(IncidentEffects.Apply(m));
            if (cue != null)
            {
                ClientAudio.Instance?.Cue(cue);
            }
        }

        /// <summary>#3353: the selected quick-bar item changed (PlayerController.RefreshHeldItem) — the Resonance Blaster opens
        /// the melody bar for free play while it is held.</summary>
        public void OnHeldItemChangedForSounders(string itemKey)
        {
            if (itemKey == SoundersIds.ResonanceBlaster)
            {
                if (!MelodyBar.Open)
                {
                    MelodyBar.OpenFreePlay(SoundersIds.InstrumentVoice);
                    _blasterOpenedMelodyBar = MelodyBar.FreePlay;
                }

                return;
            }

            if (_blasterOpenedMelodyBar)
            {
                _blasterOpenedMelodyBar = false;
                MelodyBar.CloseFreePlay();
            }
        }
    }
}
