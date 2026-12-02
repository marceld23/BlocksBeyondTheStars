// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4133: VEGA's continue key works where her panel is readable — in the world and above the console and the bio
/// lab — and never while a text field has the keyboard or a panel covers her.</summary>
public sealed class VegaContinueGateTests
{
    [Theory]
    [InlineData(false, false, false, false)] // in the world: the key pages her
    [InlineData(true, true, false, false)]   // the inventory (the console): she rose above it — the reported case
    [InlineData(true, false, false, true)]   // trade, a dialogue: she is under the panel, the key stays with it
    [InlineData(false, false, true, true)]   // typing in the chat
    [InlineData(true, true, true, true)]     // typing into a field of the console (a search, a name)
    [InlineData(true, false, true, true)]
    public void TheKeyIsCaptured_ByATextField_OrByAMenuThatCoversHer(bool menuOpen, bool vegaAboveMenu, bool textFieldFocused, bool captured)
        => Assert.Equal(captured, VegaContinueGate.KeyCaptured(menuOpen, vegaAboveMenu, textFieldFocused));
}
