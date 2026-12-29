// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Who may look at the player: the two or three nearest animals, angry ones first. Without it a whole herd turned its heads
    /// at once, which reads as a stage and not as a meadow. Every animal asks once a frame; the answer comes from the frame
    /// before, so the order in which they ask does not matter. One that is already looking keeps its place against a
    /// neighbour that is only a step nearer.
    /// </summary>
    public sealed class CreatureGazeBudget
    {
        /// <summary>How many animals look at once.</summary>
        public const int Places = 3;

        private const float AngryFirst = 6f;  // an angry animal counts as this many blocks nearer

        private readonly float _keepsPlace;
        private int[] _now = new int[Places];
        private int[] _before = new int[Places];
        private readonly float[] _score = new float[Places];
        private int _nowCount;
        private int _beforeCount;
        private int _frame = int.MinValue;

        /// <param name="keepsPlace">How many blocks nearer a neighbour must be to take the place of one that is looking.</param>
        public CreatureGazeBudget(float keepsPlace = 1.5f) => _keepsPlace = keepsPlace;

        /// <summary>Asks for a place in this frame and says whether the animal has one.</summary>
        public bool Ask(int frame, int animal, float distance, bool angry)
        {
            if (frame != _frame)
            {
                (_now, _before) = (_before, _now);
                _beforeCount = _nowCount;
                _nowCount = 0;
                _frame = frame;
            }

            bool has = Array.IndexOf(_before, animal, 0, _beforeCount) >= 0;
            Enter(animal, distance - (angry ? AngryFirst : 0f) - (has ? _keepsPlace : 0f));
            return has;
        }

        private void Enter(int animal, float score)
        {
            int at = _nowCount;
            while (at > 0 && _score[at - 1] > score)
            {
                at--;
            }

            if (at >= Places)
            {
                return;
            }

            _nowCount = Math.Min(Places, _nowCount + 1);
            for (int i = _nowCount - 1; i > at; i--)
            {
                _now[i] = _now[i - 1];
                _score[i] = _score[i - 1];
            }

            _now[at] = animal;
            _score[at] = score;
        }
    }
}
