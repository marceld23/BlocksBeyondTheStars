// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The id of a police mission (#4482): <c>&lt;settlement place key&gt;_police_&lt;slot&gt;_&lt;nickname&gt;&lt;kind&gt;</c>, for
/// example <c>settle_12345_police_0_7g</c> — the board's place key (so it is a settlement board mission), the running
/// number of the police missions this player took at that board, the robber's nickname number
/// (<c>ArrestRules.NicknameKey</c>) and his kind (<c>r</c> a robber, <c>g</c> a robber with a rifle). Everything the
/// mission needs to name and place its robber rides in the id, so a held mission needs no record beyond its stored
/// definition. Pure.
/// </summary>
internal static class PoliceMissionIds
{
    private const string Infix = "_police_";

    /// <summary>One parsed id.</summary>
    internal readonly record struct Parsed(string Place, int Slot, int Nickname, bool Gunner);

    /// <summary>The id for these parts.</summary>
    internal static string Build(string place, int slot, int nickname, bool gunner)
        => place + Infix + slot.ToString(CultureInfo.InvariantCulture) + "_" + nickname.ToString(CultureInfo.InvariantCulture)
           + (gunner ? "g" : "r");

    /// <summary>Whether <paramref name="missionId"/> is a police mission's id.</summary>
    internal static bool IsPoliceMission(string? missionId) => TryParse(missionId, out _);

    /// <summary>Reads a police mission id; false for every other id (null and empty included).</summary>
    internal static bool TryParse(string? missionId, out Parsed parsed)
    {
        parsed = default;
        if (string.IsNullOrEmpty(missionId) || !missionId!.StartsWith("settle_", System.StringComparison.Ordinal))
        {
            return false;
        }

        int at = missionId.LastIndexOf(Infix, System.StringComparison.Ordinal);
        if (at <= 0)
        {
            return false;
        }

        string rest = missionId.Substring(at + Infix.Length);
        int cut = rest.IndexOf('_');
        if (cut <= 0 || cut >= rest.Length - 2)
        {
            return false;
        }

        char kind = rest[rest.Length - 1];
        if ((kind != 'r' && kind != 'g')
            || !int.TryParse(rest.Substring(0, cut), NumberStyles.None, CultureInfo.InvariantCulture, out int slot)
            || !int.TryParse(rest.Substring(cut + 1, rest.Length - cut - 2), NumberStyles.None, CultureInfo.InvariantCulture, out int nickname))
        {
            return false;
        }

        parsed = new Parsed(missionId.Substring(0, at), slot, nickname, kind == 'g');
        return true;
    }
}
