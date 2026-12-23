// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>
/// Client → server (#4587): the player works a light switch — flips its lamps, asks for the list of lamps around it, or
/// picks / drops one lamp. The server checks everything (reach, the switch and the lamp are there, who may build here).
/// No protocol bump: an older server drops the tag.
/// </summary>
public sealed class LightSwitchIntent
{
    /// <summary>Turn the switch's lamps on or off; a switch without lamps answers with its list instead.</summary>
    public const int ActionFlip = 0;

    /// <summary>Send the list of lamps (<see cref="LightSwitchLamps"/>).</summary>
    public const int ActionList = 1;

    /// <summary>Connect the lamp at (<see cref="LampX"/>, <see cref="LampY"/>, <see cref="LampZ"/>).</summary>
    public const int ActionPick = 2;

    /// <summary>Disconnect that lamp.</summary>
    public const int ActionDrop = 3;

    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public int Action { get; set; }
    public int LampX { get; set; }
    public int LampY { get; set; }
    public int LampZ { get; set; }

    /// <summary>Empty for a switch of the world; aboard a parked ship the ship's structure id, all cells then ship-local.</summary>
    public string Frame { get; set; } = string.Empty;
}

/// <summary>One lamp in a light switch's list (#4587).</summary>
public sealed class NetSwitchLamp
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }

    /// <summary>The lit lamp's block key (its name and picture), whether it is lit right now or not.</summary>
    public string Block { get; set; } = string.Empty;

    /// <summary>The lamp's dye (0xRRGGBB, 0 = none).</summary>
    public int Tint { get; set; }

    public bool On { get; set; }

    /// <summary>The switch works this lamp.</summary>
    public bool Picked { get; set; }

    /// <summary>The lamp hangs on a Crystal Net: it follows its net, the switch leaves it alone.</summary>
    public bool Networked { get; set; }
}

/// <summary>
/// Server → client (#4587): the lamps around a light switch — the answer to the list, to a picked or dropped lamp, and to
/// a press on a switch without lamps. An older client drops the tag.
/// </summary>
public sealed class LightSwitchLamps
{
    /// <summary>The switch's cell (in <see cref="Frame"/>).</summary>
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public string Frame { get; set; } = string.Empty;

    /// <summary>How many lamps the switch works — also those the list cannot show (an unloaded corner of the world).</summary>
    public int Picked { get; set; }

    /// <summary>The lamps in reach: the picked ones first, then the nearest.</summary>
    public NetSwitchLamp[] Lamps { get; set; } = Array.Empty<NetSwitchLamp>();
}
