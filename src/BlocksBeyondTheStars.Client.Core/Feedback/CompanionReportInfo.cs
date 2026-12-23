// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.Feedback
{
    /// <summary>
    /// The player's companions in a report's diagnostic snapshot (#4581). "I can't talk to my robot" was reported three times
    /// before the cause was found: its record had lost the word that says it is a robot (#4580), and no report showed that.
    /// </summary>
    public static class CompanionReportInfo
    {
        /// <summary>The report key of the list.</summary>
        public const string Key = "companions";

        /// <summary>Only this many companions are listed.</summary>
        public const int MaxListed = 16;

        /// <summary>Adds the <see cref="Key"/> node; without companions (or before the server sent them) the report has none.</summary>
        public static void WriteTo(IDictionary<string, object> reportJson, CompanionList? companions)
        {
            if (reportJson == null || companions?.Companions == null || companions.Companions.Length == 0)
            {
                return;
            }

            var list = new List<Dictionary<string, object>>();
            foreach (var c in companions.Companions)
            {
                if (c == null || list.Count >= MaxListed)
                {
                    continue;
                }

                list.Add(new Dictionary<string, object>
                {
                    ["name"] = c.Name ?? string.Empty,
                    ["species"] = c.SpeciesName ?? string.Empty,
                    ["bodyPlan"] = c.BodyPlan ?? string.Empty,
                    ["kind"] = c.Kind ?? string.Empty,
                    ["travels"] = c.Roams || c.TravellingPet,
                    ["following"] = c.Following,
                    ["present"] = c.Present,
                    ["knockedOut"] = c.KnockedOut,
                    ["home"] = c.HomeBodyId ?? string.Empty,
                });
            }

            reportJson[Key] = list;
        }
    }
}
