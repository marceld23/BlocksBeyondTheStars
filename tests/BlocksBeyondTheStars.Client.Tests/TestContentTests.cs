// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The tripwire's last look over the client suite's shared test content (#4295): runs in the sequential
/// collection, which xunit starts after every parallel class has finished, and fails when any test of the run changed
/// <see cref="TestContent.Shared"/>. The tripwire's own tests live in the server suite (<c>TestContentTests</c>).</summary>
[Collection(RealTimeSensitiveCollection.Name)]
public sealed class TestContentEndOfRunTests
{
    [Fact]
    public void SharedContent_IsUnchangedAtTheEndOfTheRun()
    {
        string? failure = TestContent.VerifyNow();

        Assert.True(failure is null, failure);
    }
}
