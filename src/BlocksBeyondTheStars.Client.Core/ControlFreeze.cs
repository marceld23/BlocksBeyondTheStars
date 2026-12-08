// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client;

/// <summary>
/// When the on-foot player has no control: the body neither steers nor interacts, it only settles by gravity, keeps its
/// position stream alive and rests. The controller's frame and the stamina rest ask the same rule, so the two never
/// disagree about a frozen frame (#3373).
/// <list type="bullet">
/// <item>A UI panel or the chat input is open (#413).</item>
/// <item>A camera cinematic runs (#760) — it owns the camera, the body holds still under it.</item>
/// <item>A cutscene plays (#2461): the ending used to let the player walk and mine "blind" behind its darkened stage.</item>
/// <item>The on-screen keyboard is open (#1211): it picks letters with the same left stick that walks the player, so
/// without this the pad would spell a word and wander off at once.</item>
/// </list>
/// </summary>
public static class ControlFreeze
{
    /// <summary>True when any of the freezing states holds this frame.</summary>
    public static bool Frozen(bool menuOpen, bool chatTyping, bool cinematicCamera, bool cutscene, bool onScreenKeyboard)
        => menuOpen || chatTyping || cinematicCamera || cutscene || onScreenKeyboard;
}
