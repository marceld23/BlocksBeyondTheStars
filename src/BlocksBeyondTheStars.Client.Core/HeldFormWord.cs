// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The form a part of a held model names in the data (<see cref="HeldModelPart.F"/>), read. A word, and for the forms
    /// that have a direction what follows it:
    /// <list type="bullet">
    /// <item><c>box</c>, <c>soft</c> — no direction.</item>
    /// <item><c>chamfer</c>, <c>cone</c>, <c>taper</c>, <c>helix</c>, <c>wedge</c> — the client picks the axis from the
    /// proportions, or the word names it: <c>taper-z</c> runs along z and narrows toward −z.</item>
    /// <item><c>wedge</c> also has a side that closes: the thinner of the two across, or the one named after a colon —
    /// <c>wedge+z:y</c> narrows toward +z by closing its height to the middle, <c>wedge+z:-y</c> down onto its lower face (a
    /// ramp), <c>wedge+z:+y</c> up onto its upper face.</item>
    /// </list>
    /// Anything else is no word the client knows: the part is drawn by the automatic rule, which is also what a client older
    /// than a word does.
    /// </summary>
    public readonly struct HeldFormWord
    {
        private HeldFormWord(HeldPartForm form, int axis, int tip, int across, int lean)
        {
            Form = form;
            Axis = axis;
            Tip = tip;
            Across = across;
            Lean = lean;
        }

        public HeldPartForm Form { get; }

        /// <summary>The named axis (0 = x, 1 = y, 2 = z), −1 for none.</summary>
        public int Axis { get; }

        /// <summary>The named side (+1 / −1) of <see cref="Axis"/>; 0 without one.</summary>
        public int Tip { get; }

        /// <summary>The axis a wedge closes, −1 for none named.</summary>
        public int Across { get; }

        /// <summary>The face of <see cref="Across"/> the wedge's edge lies in (+1 / −1), 0 for the middle.</summary>
        public int Lean { get; }

        /// <summary>Reads <paramref name="text"/>; false for null and for a word the client does not know.</summary>
        public static bool TryParse(string? text, out HeldFormWord word)
        {
            word = default;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            int end = text!.IndexOfAny(new[] { '+', '-', ':' });
            if (!TryForm(end < 0 ? text : text.Substring(0, end), out var form))
            {
                return false;
            }

            if (end < 0)
            {
                word = new HeldFormWord(form, -1, 0, -1, 0);
                return true;
            }

            // A direction is a sign and an axis; only a wedge goes on with ":" and the side that closes.
            if (form is HeldPartForm.Box or HeldPartForm.Soft || text.Length < end + 2 || text[end] == ':'
                || !TryAxis(text[end + 1], out int axis))
            {
                return false;
            }

            int tip = text[end] == '-' ? -1 : 1, across = -1, lean = 0;
            string rest = text.Substring(end + 2);
            if (rest.Length > 0 && (form != HeldPartForm.Wedge || !TryClosing(rest, out across, out lean) || across == axis))
            {
                return false;
            }

            word = new HeldFormWord(form, axis, tip, across, lean);
            return true;
        }

        private static bool TryForm(string name, out HeldPartForm form)
        {
            switch (name)
            {
                case HeldModelPart.FormBox: form = HeldPartForm.Box; return true;
                case HeldModelPart.FormChamfer: form = HeldPartForm.Chamfer; return true;
                case HeldModelPart.FormCone: form = HeldPartForm.Cone; return true;
                case HeldModelPart.FormTaper: form = HeldPartForm.Taper; return true;
                case HeldModelPart.FormWedge: form = HeldPartForm.Wedge; return true;
                case HeldModelPart.FormSoft: form = HeldPartForm.Soft; return true;
                case HeldModelPart.FormHelix: form = HeldPartForm.Helix; return true;
                default: form = HeldPartForm.Box; return false;
            }
        }

        // ":y", ":+y" or ":-y".
        private static bool TryClosing(string text, out int across, out int lean)
        {
            across = -1;
            lean = text.Length != 3 ? 0 : text[1] == '+' ? 1 : text[1] == '-' ? -1 : 0;
            return text[0] == ':' && (text.Length == 2 || lean != 0) && TryAxis(text[text.Length - 1], out across);
        }

        private static bool TryAxis(char c, out int axis)
        {
            axis = c - 'x';
            return axis is >= 0 and <= 2;
        }
    }
}
