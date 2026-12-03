// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The client suite's sequential island: classes in this collection run after every other collection has finished,
/// one at a time. It is for tests that await real I/O — a request to a host started in-process, a socket.
///
/// <para>Why: xunit serves the assembly from one queue, and an <c>await</c> that really yields resumes only when that
/// queue has drained. A test that awaits real I/O beside 6,000 parallel tests is billed for what is left of the run,
/// not for its own work — <c>PlaytestInboxEndToEndTests</c> was billed 123.7 s for a handful of loopback requests and
/// tripped the 120 s duration check of the PR gate (scripts/check-test-durations.py) on a pull request that did not
/// touch it (#4180). Here the queue is empty and the test shows its own time. The cure is this collection and not the
/// <c>Slow</c> trait: such a test is quick, and the trait would take it off every pull request.</para>
///
/// <para>The mechanism in full, and a guard for tests where the wait can fail the test instead of only inflating its
/// duration, are in the server suite's collection of the same name
/// (tests/BlocksBeyondTheStars.Tests/RealTimeSensitiveCollection.cs) and in docs/developer/SERVER_TESTING.md. The two
/// test projects do not reference each other, so each declares its own.</para>
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public static class RealTimeSensitiveCollection
{
    public const string Name = "RealTimeSensitive";
}
