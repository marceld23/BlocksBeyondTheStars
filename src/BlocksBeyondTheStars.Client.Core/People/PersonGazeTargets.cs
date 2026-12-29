// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>What somebody looks at, the most important first (#4780).</summary>
    public enum PersonTarget : byte
    {
        /// <summary>Nothing: asleep.</summary>
        None,

        /// <summary>The thing it works on, or aims at.</summary>
        Work,

        /// <summary>A shot, a firework.</summary>
        Loud,

        /// <summary>The neighbour it chats with.</summary>
        Partner,

        /// <summary>The player it talks to, serves or has just greeted.</summary>
        Talk,

        /// <summary>A player close by: a short look, then a break.</summary>
        Player,

        /// <summary>A slow look around.</summary>
        Around,
    }

    /// <summary>A direction from somebody's head, against the body: yaw to its right and pitch down are positive, in degrees.</summary>
    public readonly struct PersonSight
    {
        public PersonSight(float yaw, float pitch, float distance)
        {
            Valid = true;
            Yaw = yaw;
            Pitch = pitch;
            Distance = distance;
        }

        /// <summary>There is something to look at.</summary>
        public bool Valid { get; }

        public float Yaw { get; }

        public float Pitch { get; }

        public float Distance { get; }

        /// <summary>The way from a head to a point (<paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>) away, for a
        /// body facing <paramref name="bodyYaw"/>; not valid for two on the same spot.</summary>
        public static PersonSight Toward(float bodyYaw, float dx, float dy, float dz)
        {
            float flat = (float)Math.Sqrt((dx * dx) + (dz * dz));
            if (flat < 0.05f)
            {
                return default;
            }

            float bearing = (float)(Math.Atan2(dx, dz) * 180.0 / Math.PI);
            return new PersonSight(AvatarGestures.DeltaAngle(bodyYaw, bearing), (float)(-Math.Atan2(dy, flat) * 180.0 / Math.PI),
                (float)Math.Sqrt((flat * flat) + (dy * dy)));
        }
    }

    /// <summary>What there is to look at this frame, and what the person is doing.</summary>
    public struct PersonGazeInput
    {
        public PersonSight Work;
        public PersonSight Loud;
        public PersonSight Partner;
        public PersonSight Player;

        /// <summary>It is the one who speaks now, to the partner.</summary>
        public bool Speaking;

        /// <summary>The player is in a talk with it, or is its customer.</summary>
        public bool Talks;

        /// <summary>It has just greeted the player: it keeps looking until the greeting is over.</summary>
        public bool Greets;

        /// <summary>It has one of the few places to look at the player (<see cref="PersonGazeBudget"/>).</summary>
        public bool Granted;

        /// <summary>This one of the two who chat may spare the player a short look.</summary>
        public bool MayGlance;

        public bool Awake;
        public bool Walking;
        public bool Machine;
    }

    /// <summary>Who comes first when there is more than one thing to look at.</summary>
    public static class PersonGazeTargets
    {
        /// <summary>A player who only passes by is let go when further round than this …</summary>
        public const float LetGoDeg = 100f;

        /// <summary>… and looked at again only from here on, so the head does not go back and forth at the edge.</summary>
        public const float TakeUpDeg = 90f;

        /// <summary>The same for the partner of a chat. Two on a bench sit at 90 degrees to each other, a child a little further forward:
        /// the head, the upper body and the eyes go as far round as they can (<see cref="HeadLimits"/>).</summary>
        public const float PartnerTakeUpDeg = 110f, PartnerLetGoDeg = 135f;

        /// <summary>The same for the player it talks to or greets: from its chair somebody looks over the shoulder. Only one right behind
        /// is not looked at, for there the head would go from one shoulder to the other.</summary>
        public const float TalkTakeUpDeg = 160f, TalkLetGoDeg = 172f;

        /// <summary>A walker looks where it goes: it spares a look only for what is ahead of it.</summary>
        public const float WalkingDeg = 65f;

        /// <summary>The target that counts now. <paramref name="before"/> is the one of the last frame.</summary>
        public static PersonTarget Pick(in PersonGazeInput now, PersonTarget before)
        {
            if (!now.Awake)
            {
                return PersonTarget.None;
            }

            if (now.Work.Valid)
            {
                return PersonTarget.Work;
            }

            if (now.Loud.Valid)
            {
                return PersonTarget.Loud;
            }

            if (Reaches(now.Partner, now.Walking, before == PersonTarget.Partner ? PartnerLetGoDeg : PartnerTakeUpDeg))
            {
                return PersonTarget.Partner;
            }

            bool talks = now.Talks || now.Greets, held = before == PersonTarget.Talk || before == PersonTarget.Player;
            float reach = talks ? (held ? TalkLetGoDeg : TalkTakeUpDeg) : held ? LetGoDeg : TakeUpDeg;
            return !Reaches(now.Player, now.Walking, reach) ? PersonTarget.Around : talks ? PersonTarget.Talk : PersonTarget.Player;
        }

        private static bool Reaches(in PersonSight sight, bool walking, float reach)
            => sight.Valid && Math.Abs(sight.Yaw) <= (walking ? WalkingDeg : reach);
    }
}
