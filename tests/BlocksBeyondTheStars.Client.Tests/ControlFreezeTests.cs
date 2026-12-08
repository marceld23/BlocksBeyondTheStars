// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4297: the one "on-foot control is frozen" rule the controller's frame and the stamina rest share (they kept
/// two copies of it before).</summary>
public sealed class ControlFreezeTests
{
    [Theory]
    [InlineData(true, false, false, false, false)]  // a panel
    [InlineData(false, true, false, false, false)]  // the chat input
    [InlineData(false, false, true, false, false)]  // a camera cinematic (#760)
    [InlineData(false, false, false, true, false)]  // a cutscene (#2461)
    [InlineData(false, false, false, false, true)]  // the on-screen keyboard (#1211)
    public void EachFreezingState_FreezesControl(bool menu, bool chat, bool cinematic, bool cutscene, bool keyboard)
    {
        Assert.True(ControlFreeze.Frozen(menu, chat, cinematic, cutscene, keyboard));
    }

    [Fact]
    public void NothingOpen_LeavesControlFree()
    {
        Assert.False(ControlFreeze.Frozen(false, false, false, false, false));
    }
}
