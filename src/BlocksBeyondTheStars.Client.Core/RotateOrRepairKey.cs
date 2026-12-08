// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client;

/// <summary>What one press does when "rotate the held shape" and "repair" share a key (<see cref="RotateOrRepairKey"/>).</summary>
public readonly struct RotateOrRepair
{
    public RotateOrRepair(bool rotate, bool repair)
    {
        Rotate = rotate;
        Repair = repair;
    }

    /// <summary>The held block's placement orientation steps on.</summary>
    public bool Rotate { get; }

    /// <summary>The repair branch runs (the ship at its console, a wreck cell, or the "go to the console" hint).</summary>
    public bool Repair { get; }
}

/// <summary>
/// #4301: R is both RotateShape and RepairWreck by default, and one press used to do both — a rotatable block in the hand
/// turned while a repair step went out, or the "go to the console" hint showed. One press, one action: where a repair
/// applies (at the own cockpit or ship console, or at a wreck registered for repair) the press repairs and the block keeps
/// its orientation; anywhere else a rotatable block in the hand turns and the repair branch stays silent. Without a
/// rotatable block the repair key behaves as it always did. Two keys bound apart never get in each other's way: only a
/// press that is down for both actions in the same frame is split.
/// </summary>
public static class RotateOrRepairKey
{
    /// <summary>The split for this frame's presses.</summary>
    /// <param name="rotateDown">RotateShape went down this frame.</param>
    /// <param name="repairDown">RepairWreck went down this frame.</param>
    /// <param name="holdsRotatable">The selected hotbar item has a placement orientation to cycle.</param>
    /// <param name="repairApplies">At the own cockpit/console with the repair panel up, or at a registered wreck.</param>
    public static RotateOrRepair Resolve(bool rotateDown, bool repairDown, bool holdsRotatable, bool repairApplies)
    {
        bool rotate = rotateDown && holdsRotatable && !(repairDown && repairApplies);
        bool repair = repairDown && !(rotateDown && holdsRotatable && !repairApplies);
        return new RotateOrRepair(rotate, repair);
    }

    /// <summary>
    /// #4312: whether the HUD names the rotate key right now — exactly when a press of it would turn the held block.
    /// Where the shared key only repairs, the hint would name a job the key does not do there. Asked of
    /// <see cref="Resolve"/> itself, so the hint and the key cannot drift apart.
    /// </summary>
    /// <param name="holdsRotatable">The selected hotbar item has a placement orientation to cycle.</param>
    /// <param name="repairApplies">At the own cockpit/console with the repair panel up, or at a registered wreck.</param>
    /// <param name="sharedInput">Rotate and repair answer to the same input on the device in use (the stock R on a
    /// keyboard). A pad turns on the d-pad and repairs from the Actions list; a rebound key is a key of its own.</param>
    public static bool ShowsRotateHint(bool holdsRotatable, bool repairApplies, bool sharedInput)
        => Resolve(rotateDown: true, repairDown: sharedInput, holdsRotatable, repairApplies).Rotate;
}
