// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The posters row of the world rules (#4144): who may hang camera photos on walls — Auto (everyone, except on hosted
    /// worlds), Off, Admins, Everyone. A step row like the PvP rule; the server checks the admin role and re-sends the
    /// rules. An older server sends no value — then the row is not there. #4249: the signs row below it works the same way
    /// (Auto is everyone there, hosted worlds too — a sign's text is screened like chat).
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        /// <summary>The rule's values in the order − and + step through them; the names <c>PosterPolicy</c> uses.</summary>
        private static readonly string[] PosterRuleSteps = { "Auto", "Off", "Admins", "Everyone" };

        /// <summary>Adds the row (and its one-line hint) at <paramref name="y"/> when the server knows posters; returns the
        /// next free y.</summary>
        private float AddPosterRuleRow(ServerRules rules, float y)
            => AddPolicyRuleRow(rules?.Posters, "ui.rules.posters", y, v => Game?.Network?.SendSetWorldRules(posters: v));

        /// <summary>#4249: the signs row, like the posters row; returns the next free y.</summary>
        private float AddSignRuleRow(ServerRules rules, float y)
            => AddPolicyRuleRow(rules?.Signs, "ui.rules.signs", y, v => Game?.Network?.SendSetWorldRules(signs: v));

        /// <summary>One Auto / Off / Admins / Everyone step row: the label <paramref name="key"/>, the value
        /// <c>&lt;key&gt;_&lt;value&gt;</c>, − and + sending the neighbouring value, the hint <c>&lt;key&gt;.hint</c> under it.
        /// Nothing when the server sends no value (it does not know the rule).</summary>
        private float AddPolicyRuleRow(string current, string key, float y, System.Action<string> send)
        {
            if (string.IsNullOrEmpty(current))
            {
                return y;
            }

            int idx = System.Array.IndexOf(PosterRuleSteps, current);
            if (idx < 0)
            {
                idx = 0; // a value this client does not know reads as the default
            }

            UiKit.AddText(_listContent, 16, y, 360, 56, L(key), 20, UiKit.TextCol, TextAnchor.MiddleLeft);
            var value = UiKit.AddText(_listContent, 380, y, 180, 56, L(key + "_" + PosterRuleSteps[idx].ToLowerInvariant()), 20,
                UiKit.Cyan, TextAnchor.MiddleCenter);
            UiKit.FitLabel(value, 12, 20);
            UiKit.AddButton(_listContent, 570, y + 6, 80, 44, "−", () =>
            {
                if (idx > 0) { send(PosterRuleSteps[idx - 1]); Invoke(nameof(RebuildList), 0.35f); }
            });
            UiKit.AddButton(_listContent, 660, y + 6, 80, 44, "+", () =>
            {
                if (idx < PosterRuleSteps.Length - 1) { send(PosterRuleSteps[idx + 1]); Invoke(nameof(RebuildList), 0.35f); }
            });
            y += 50f;
            var hint = UiKit.AddText(_listContent, 16, y, 760, 30, L(key + ".hint"), 15, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(hint, 10, 15);
            return y + 40f;
        }
    }
}
