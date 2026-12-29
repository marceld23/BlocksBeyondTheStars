// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How a build editor's brush turns the form it places (#4761): the quarter turn (R) and the side the form's top points to
    /// (T, 0..5 as <c>ShapeCode.FaceDirection</c> counts them, 0 = up), with the two values its steppers show. The ghost in the
    /// build room shows the result.
    /// </summary>
    internal sealed class EditorFormTurn
    {
        /// <summary>The value texts of the two steppers; null before the panel is built.</summary>
        public Text TurnValue, TipValue;

        /// <summary>Quarter turns, 0..3.</summary>
        public int Turn { get; private set; }

        /// <summary>The up-face, 0..5.</summary>
        public int Tip { get; private set; }

        public void SetTurn(int turn)
        {
            Turn = turn & 3;
            if (TurnValue != null)
            {
                TurnValue.text = TurnText(Turn);
            }
        }

        public void SetTip(int tip)
        {
            Tip = (tip + 6) % 6;
            if (TipValue != null)
            {
                TipValue.text = TipText(Tip);
            }
        }

        public static string TurnText(float turn) => (Mathf.RoundToInt(turn) * 90) + "°";

        public static string TipText(float tip) => (Mathf.RoundToInt(tip) + 1) + "/6";
    }
}
