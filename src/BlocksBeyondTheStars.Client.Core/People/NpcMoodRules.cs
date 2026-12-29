// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;

namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>A face somebody makes: the mood, how strongly, and the brows of another mood for a mixed feeling.</summary>
    public readonly struct PersonFace
    {
        /// <summary>Hardly more than a hint, for a face that lasts.</summary>
        public const float Soft = 0.6f;

        public PersonFace(FaceMood mood, float strength = 1f, FaceMood? brows = null)
        {
            Mood = mood;
            Strength = strength;
            Brows = brows;
        }

        public FaceMood Mood { get; }

        public float Strength { get; }

        public FaceMood? Brows { get; }
    }

    /// <summary>
    /// The face somebody has while nothing happens (#4781), from what the server says it does: playing and celebrating people smile,
    /// working people and pupils are focused, somebody ill is tired and a little worried, and late at night everybody up without a
    /// duty is tired. Whoever serves customers or keeps watch, and the rest of the village, rests the face.
    /// </summary>
    public static class NpcMoodRules
    {
        private const string Key = "npc.activity.";

        /// <summary>From here in the evening until here in the morning people are tired (the day runs from 0 to 1).</summary>
        public const float NightFrom = 0.82f, NightTo = 0.2f;

        /// <summary>Whether it is late for somebody; <paramref name="own"/> (0 to 1) spreads a village over an hour, so the faces do
        /// not all change at once.</summary>
        public static bool Late(float timeOfDay, float own)
        {
            float shift = 0.05f * own;
            return timeOfDay >= NightFrom + shift || timeOfDay < NightTo - shift;
        }

        /// <summary>The lasting face for an activity (the locale key the server sends).</summary>
        public static PersonFace Lasting(string activityKey, bool late)
        {
            switch (activityKey)
            {
                case Key + "sick":
                    return new PersonFace(FaceMood.Tired, 1f, FaceMood.Worried);
                case Key + "sleeping":
                    return default; // the figure shuts its eyes itself
                case Key + "playing":
                case Key + "celebrating":
                case Key + "streaming": // to its viewers
                    return new PersonFace(FaceMood.Smile, PersonFace.Soft);
                case Key + "working":
                case Key + "tending":
                case Key + "healing":
                case Key + "polishing":
                case Key + "writing":
                case Key + "reading":
                case Key + "reading_board":
                case Key + "gathering":
                case Key + "mining":
                case Key + "chopping":
                case Key + "hunting":
                case Key + "checking_crops":
                case Key + "checking_ship":
                case Key + "sweeping":
                case Key + "tumbli_mending":
                case Key + "beekeeping":
                case Key + "quarrying":
                case Key + "railing":
                case Key + "taming":
                case Key + "carrying":
                case Key + "fetching_water":
                case Key + "in_class":
                case Key + "teaching":
                    return new PersonFace(FaceMood.Focused, PersonFace.Soft);
                case Key + "trading": // an open face for whoever comes to the counter, at night too
                case Key + "selling":
                case Key + "patrolling": // on duty at night
                case Key + "night_watch":
                case Key + "rounds":
                    return default;
                default:
                    return late ? new PersonFace(FaceMood.Tired, PersonFace.Soft) : default;
            }
        }
    }
}
