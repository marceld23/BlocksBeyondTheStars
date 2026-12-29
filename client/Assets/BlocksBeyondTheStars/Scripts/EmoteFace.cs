// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Client.People;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The face a player's figure makes with an emote (<see cref="EmoteMoods"/>, #4781), on the own figure and on the others'. It
    /// goes back to rest by itself and does nothing in between.</summary>
    internal sealed class EmoteFace : MonoBehaviour
    {
        private PlayerAvatar _avatar;
        private float _until;

        public static void Show(PlayerAvatar avatar, byte emote)
        {
            var (mood, seconds) = EmoteMoods.For(emote);
            if (avatar == null || (seconds <= 0f && !avatar.TryGetComponent<EmoteFace>(out _)))
            {
                return;
            }

            if (!avatar.TryGetComponent<EmoteFace>(out var face))
            {
                face = avatar.gameObject.AddComponent<EmoteFace>();
            }

            face._avatar = avatar;
            face._until = Time.time + seconds;
            face.enabled = true;
            avatar.Face.SetMood(mood);
        }

        private void Update()
        {
            if (Time.time >= _until && _avatar != null)
            {
                _avatar.Face.SetMood(FaceMood.Neutral);
                enabled = false;
            }
        }
    }
}
