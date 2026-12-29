// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>
    /// Who may look at the player: at most three people at once (#4780), nearest first. Whoever talks to the player or
    /// serves them gets a place before everybody else, then who has just greeted them. A look that has begun is not taken away by somebody who comes
    /// nearer, only by a talk or a greeting. The people have places of their own: the animals beside them (<see cref="CreatureGazeBudget"/>, whose
    /// rule this is) do not use them up.
    /// </summary>
    public sealed class PersonGazeBudget
    {
        /// <summary>How many people look at once.</summary>
        public const int Places = CreatureGazeBudget.Places;

        private const float TalkFirst = 2000f, GreetingFirst = 1000f, LookingFirst = 500f;

        private readonly CreatureGazeBudget _places = new CreatureGazeBudget(LookingFirst);

        /// <summary>Asks for a place in this frame and says whether the person has one. Every frame of a look asks again; who stops
        /// asking gives the place back.</summary>
        public bool Ask(int frame, int person, float distance, bool talks, bool greets)
            => _places.Ask(frame, person, distance - (talks ? TalkFirst : greets ? GreetingFirst : 0f), angry: false);
    }

    /// <summary>At most three faces change in one second (#4781), so a crowd does not twitch.</summary>
    public sealed class PersonReactionBudget
    {
        /// <summary>How many reactions start in a second.</summary>
        public const int PerSecond = 3;

        private readonly double[] _starts = { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
        private int _next;

        /// <summary>Whether a reaction may start at <paramref name="now"/>; it counts when it may. One that <paramref name="must"/>
        /// start (to the player who talks to somebody) always does, and the others wait for it.</summary>
        public bool Start(double now, bool must = false)
        {
            if (!must && now - _starts[_next] < 1.0 && now >= _starts[_next])
            {
                return false; // the third last one is less than a second ago
            }

            _starts[_next] = now;
            _next = (_next + 1) % PerSecond;
            return true;
        }
    }
}
