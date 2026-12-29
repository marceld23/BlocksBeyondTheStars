// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.People;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The villagers' looks and faces (#4780, #4781): tells each one's <see cref="NpcActing"/> what it sees and what happens to it, a
    /// chat with a neighbour, a nod in passing, a line of the dialogue window, a trade. What it makes of that is the business of
    /// <see cref="NpcActing"/> and the rules behind it.
    /// </summary>
    public sealed partial class NpcView
    {
        /// <summary>Two nods this close to each other in time and place are one greeting between neighbours.</summary>
        private const float NodPairSeconds = 0.1f, NodPairRange = 4f;

        private int _dialogNpc;               // whose words the dialogue window shows, 0 = nobody's
        private (int Npc, float At) _lastNod;

        /// <summary>The player, or a neighbour, as seen from the head of <paramref name="n"/>.</summary>
        private static PersonSight SightOf(float bodyYaw, Vector3 way) => PersonSight.Toward(bodyYaw, way.x, way.y, way.z);

        /// <summary>One frame of its looks and its face. <paramref name="noise"/>: the way to the player, however far.</summary>
        private void Act(Npc n, float bodyYaw, PersonSight player, PersonSight noise)
        {
            var partner = default(PersonSight);
            if (n.Acting.Partner != 0 && _npcs.TryGetValue(n.Acting.Partner, out var other) && other.Go != null && other.Pose != 2)
            {
                var way = VoiceAnchor(other) - VoiceAnchor(n);
                partner = way.sqrMagnitude <= LookRange * LookRange ? SightOf(bodyYaw, way) : default;
            }

            n.Acting.Step(Game, new NpcSituation
            {
                BodyYaw = bodyYaw,
                Player = player,
                Noise = noise,
                Partner = partner,
                InDialogue = _dialogNpc != 0 && _npcs.TryGetValue(_dialogNpc, out var talking) && ReferenceEquals(talking, n),
                Aims = n.AimUntil > Time.time,
                Awake = n.Pose != 2 || AwakeInBed(n),
                Stands = n.Pose == 0 && n.Frame.Length == 0,
                ActivityKey = n.ActivityKey,
            }, WorldNow, WorldDelta);
        }

        /// <summary>A chatter line: the two look at each other. An older server does not say to whom it is said.</summary>
        private void ShowChat(NpcGreeting m, Npc speaker, string text)
        {
            if (m.Kind == NpcGreetingKinds.Chatter && m.To != 0 && _npcs.TryGetValue(m.To, out var listener))
            {
                speaker.Acting?.Chats(m.To, speaks: true, text, WorldNow);
                listener.Acting?.Chats(m.NpcId, speaks: false, text, WorldNow);
            }
        }

        /// <summary>The face of a gesture that came on its own; two neighbours who nod in passing look at each other.</summary>
        private void ShowGesture(NpcEmote m)
        {
            if (!_npcs.TryGetValue(m.NpcId, out var n) || n.Acting == null)
            {
                return;
            }

            n.Acting.Gestures(m.Gesture, WorldNow);
            if (m.Gesture != NpcGestures.Nod)
            {
                return;
            }

            if (_lastNod.Npc != m.NpcId && Time.unscaledTime - _lastNod.At < NodPairSeconds && _npcs.TryGetValue(_lastNod.Npc, out var other)
                && other.Acting != null && (VoiceAnchor(other) - VoiceAnchor(n)).sqrMagnitude <= NodPairRange * NodPairRange)
            {
                n.Acting.Passes(_lastNod.Npc, WorldNow);
                other.Acting.Passes(m.NpcId, WorldNow);
            }

            _lastNod = (m.NpcId, Time.unscaledTime);
        }

        /// <summary>The dialogue window has closed.</summary>
        public void DialogOver() => _dialogNpc = 0;

        /// <summary>The vendor nearest the player, within reach of a trade; <see cref="NpcVoiceGate.NoNpc"/> = none.</summary>
        private int NearestVendor()
        {
            int best = NpcVoiceGate.NoNpc;
            float bestSq = TradeReach * TradeReach;
            foreach (var pair in _npcs)
            {
                var n = pair.Value;
                if (n.Go == null || n.Role != "vendor")
                {
                    continue;
                }

                float sq = (n.Go.transform.position - Game.PlayerPosition).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = pair.Key;
                }
            }

            return best;
        }
    }
}
