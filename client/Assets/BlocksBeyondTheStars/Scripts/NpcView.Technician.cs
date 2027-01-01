// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Aquaris;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The living Grand Technician as an NPC (#4924), after the pattern of the Sounders: an NPC whose look is
    /// <see cref="TechnicianBody.LookKey"/> wears <see cref="TechnicianFigure"/> under its root instead of the human avatar, which is
    /// built but hidden. It speaks in tones while its bubble shows the server's words, its signs shine as it speaks, and it looks at a
    /// player nearby. Nameplate and bubble sit over its halo.
    /// </summary>
    public sealed partial class NpcView
    {
        /// <summary>The phrases it speaks in: a greeting, a question, a content one.</summary>
        private static readonly IReadOnlyList<string> TechnicianTones = new[] { "aquaris_tones", "aquaris_tones_2", "aquaris_tones_3" };

        /// <summary>Gives a new NPC the technician's body and voice when its look asks for one (nothing for anyone else).</summary>
        private void AttachTechnician(Npc n, NetNpc nd)
        {
            if (!TechnicianBody.Is(nd.Look))
            {
                return;
            }

            n.Avatar.SetVisible(false);
            n.Acting = null; // no human face: the eye does the looking
            n.Go.transform.localScale = Vector3.one; // the figure has one size
            n.Technician = TechnicianFigure.Build(n.Go.transform);
            n.SounderHead = TechnicianBody.EyeHeight;
            n.Hums = TechnicianTones;
            n.Pitch = SounderVoice.Pitch(n.Seed); // recordings as well: close to their own pitch
            PreloadHums(n.Hums);
        }

        /// <summary>Per frame: it floats, and its eye follows a player nearby.</summary>
        private void TickTechnician(Npc n)
        {
            if (n.Technician == null || Game == null)
            {
                return;
            }

            float distance = Vector3.Distance(Game.PlayerPosition, n.Go.transform.position);
            bool looks = distance <= TechnicianMotion.LookRange && Game.OtherSide.MayReactToPlayer(n.LivesOverThere);
            n.Technician.Tick(WorldDelta, n.Yaw, looks ? Game.PlayerPosition + (Vector3.up * 1.5f) : (Vector3?)null, distance);
        }

        /// <summary>It has no arms to wave with: a glad gesture sends the halo once around.</summary>
        private static void TechnicianGesture(Npc n, byte gesture)
        {
            if (n.Technician != null && gesture is NpcGestures.Wave or NpcGestures.Cheer or NpcGestures.Dance or NpcGestures.Clap)
            {
                n.Technician.Spin();
            }
        }
    }
}
