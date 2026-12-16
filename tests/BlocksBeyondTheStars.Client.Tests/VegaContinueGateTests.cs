// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4133 + #4420: VEGA's continue key works wherever her panel is readable — in the world, beside a conversation,
/// above the console, the bio lab, the maps, a crate and the bag — and never while a text field has the keyboard. A menu
/// that covers her hides her panel, so no line is shown or paged away under it.</summary>
public sealed class VegaContinueGateTests
{
    [Theory]
    [InlineData(VegaMenuState.Free, false, false)]       // in the world: the key pages her
    [InlineData(VegaMenuState.RisenAbove, false, false)] // the inventory (the console), a crate, the map: she rose above it
    [InlineData(VegaMenuState.Hidden, false, true)]      // the pause menu, trade, the calendar: she is hidden, the key waits
    [InlineData(VegaMenuState.Free, true, true)]         // typing in the chat
    [InlineData(VegaMenuState.RisenAbove, true, true)]   // typing into a field of the console (a search, a name)
    [InlineData(VegaMenuState.Hidden, true, true)]
    public void TheKeyIsCaptured_ByATextField_OrWhileAMenuHidesHer(VegaMenuState menus, bool textFieldFocused, bool captured)
        => Assert.Equal(captured, VegaContinueGate.KeyCaptured(menus, textFieldFocused));

    [Theory]
    [InlineData(VegaMenuState.Free, VegaMenuPlace.Beside, VegaMenuState.Free)]           // a conversation: she stays put
    [InlineData(VegaMenuState.Free, VegaMenuPlace.Below, VegaMenuState.RisenAbove)]      // the console: she rises
    [InlineData(VegaMenuState.Free, VegaMenuPlace.Covers, VegaMenuState.Hidden)]         // the pause menu: she hides
    [InlineData(VegaMenuState.RisenAbove, VegaMenuPlace.Beside, VegaMenuState.RisenAbove)]
    [InlineData(VegaMenuState.RisenAbove, VegaMenuPlace.Covers, VegaMenuState.Hidden)]   // the calendar over the console
    [InlineData(VegaMenuState.Hidden, VegaMenuPlace.Below, VegaMenuState.Hidden)]        // a crate under the pause menu
    [InlineData(VegaMenuState.Hidden, VegaMenuPlace.Beside, VegaMenuState.Hidden)]
    public void Combine_LetsACoveringMenuWin_OverOneSheRisesAbove(VegaMenuState soFar, VegaMenuPlace next, VegaMenuState expected)
        => Assert.Equal(expected, VegaContinueGate.Combine(soFar, next));

    [Fact]
    public void TheOrderOfTheOpenMenus_DoesNotMatter()
    {
        var places = new[] { VegaMenuPlace.Below, VegaMenuPlace.Beside, VegaMenuPlace.Covers };
        var forward = VegaMenuState.Free;
        var backward = VegaMenuState.Free;
        for (int i = 0; i < places.Length; i++)
        {
            forward = VegaContinueGate.Combine(forward, places[i]);
            backward = VegaContinueGate.Combine(backward, places[places.Length - 1 - i]);
        }

        Assert.Equal(VegaMenuState.Hidden, forward);
        Assert.Equal(forward, backward);
    }
}
