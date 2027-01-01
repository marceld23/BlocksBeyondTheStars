// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4912: marks a held model (<see cref="HeldItem.Build"/>) that wears a player's own look and keeps the parts of the
    /// standard model it replaces. The hand grips the tool there (<see cref="HeldHands.ForLook"/>), and a painted drill finds
    /// its bit there (<see cref="HeldDrillBit"/>).</summary>
    public sealed class HeldOwnLook : MonoBehaviour
    {
        /// <summary>The standard model's parts; never null on a marked model.</summary>
        internal List<HeldItemShapes.Part> Standard;

        /// <summary>Marks <paramref name="holder"/> and returns the standard parts; null for a kind that is not built from
        /// parts.</summary>
        internal static List<HeldItemShapes.Part> Mark(GameObject holder, HeldItem.Kind kind, HeldItemShapes.Rgb tint,
            IReadOnlyList<HeldModelPart> official)
        {
            var standard = HeldItemShapes.Parts(kind.ToString(), tint, official);
            if (standard != null)
            {
                holder.AddComponent<HeldOwnLook>().Standard = standard;
            }

            return standard;
        }

        /// <summary>The standard parts of <paramref name="held"/> when it wears an own look, else null.</summary>
        internal static List<HeldItemShapes.Part> StandardOf(Component held)
            => held != null && held.TryGetComponent(out HeldOwnLook own) ? own.Standard : null;
    }
}
