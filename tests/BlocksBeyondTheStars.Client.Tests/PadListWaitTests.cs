// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4297: the pad chooser waits 8 s for the landing-pad list, asks once more silently, waits 22 s more and then
/// gives control back (#956, #3151).</summary>
public sealed class PadListWaitTests
{
    [Theory]
    [InlineData(0f, false, PadListWaitStep.Wait)]
    [InlineData(8f, false, PadListWaitStep.Wait)]
    [InlineData(8.01f, false, PadListWaitStep.Retry)]
    [InlineData(8.01f, true, PadListWaitStep.Wait)]   // the second wait is longer
    [InlineData(22f, true, PadListWaitStep.Wait)]
    [InlineData(22.01f, true, PadListWaitStep.GiveUp)]
    [InlineData(-3f, false, PadListWaitStep.Wait)]    // a clock that went backwards waits
    public void Next_WaitsRetriesOnceThenGivesUp(float elapsed, bool retried, PadListWaitStep expected)
    {
        Assert.Equal(expected, PadListWait.Next(elapsed, retried));
    }

    [Fact]
    public void Next_MatchesTheFormerInlineCheck()
    {
        foreach (bool retried in new[] { false, true })
        {
            for (float elapsed = -1f; elapsed < 30f; elapsed += 0.125f)
            {
                bool due = elapsed > (retried ? 22f : 8f);
                var expected = !due ? PadListWaitStep.Wait : retried ? PadListWaitStep.GiveUp : PadListWaitStep.Retry;
                Assert.Equal(expected, PadListWait.Next(elapsed, retried));
            }
        }
    }

    [Theory]
    [InlineData("moon-1", false, "moon-1", true)]
    [InlineData("moon-1", true, "moon-1", false)]  // the load failed: nothing comes
    [InlineData("moon-2", false, "moon-1", false)] // somebody else's world
    [InlineData("", false, "", false)]
    [InlineData(null, false, null, false)]
    public void AWordAboutTheAskedWorld_StartsTheWaitAnew(string? loading, bool failed, string? asked, bool anew)
        => Assert.Equal(anew, PadListWait.StartsAnew(loading, failed, asked));

    /// <summary>A load of a minute with a word every five seconds: the list is asked for once.</summary>
    [Fact]
    public void WhileTheWorldLoads_NobodyGivesUp()
    {
        float since = 0f;
        for (int t = 1; t <= 60; t++)
        {
            since = t % 5 == 0 && PadListWait.StartsAnew("moon-1", failed: false, "moon-1") ? 0f : since + 1f;
            Assert.Equal(PadListWaitStep.Wait, PadListWait.Next(since, retried: false));
        }
    }
}
