// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Diagnostics;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A sequential island for wall-clock-sensitive tests: classes in this collection run while NO other
/// collection runs in parallel. Real-time server loops (<c>GameServer.Run</c>), HTTP round-trips and
/// async hand-offs otherwise measure pure scheduling noise instead of their own work — a 9 ms cache test
/// has measured 454 s of wall time inside the parallel suite, tripping the fast-tier duration guardrail
/// (scripts/check-test-durations.py). These tests are fast in isolation, so the serial window costs only
/// seconds.
///
/// <para>The mechanism, nailed down in #1362: with <c>maxParallelThreads: 4</c> xunit installs a
/// <c>MaxConcurrencySyncContext</c> — ONE FIFO queue served by four worker threads — and
/// <c>XunitTestAssemblyRunner</c> posts every test collection of the assembly into that queue up front.
/// An <c>await</c> that really yields (any real I/O; a synchronously-completing one such as Kestrel's
/// <c>StartAsync</c> does not) posts its continuation to the BACK of that queue, behind every collection
/// that has not started yet, and so resumes only once the queue has drained — near the end of the shard.
/// The test is billed for that wait. It is not thread-pool starvation and it is not the I/O: the shard-5
/// trx of run #1366 shows the runner completing 170 other tests at 4.0-of-4 average concurrency during an
/// "82.5 s" loopback request that itself took a millisecond. Nothing is stuck and no CI time is lost —
/// the shard ran 498 test-seconds in 131 s of wall clock — which is exactly why the symptom is a bogus
/// duration rather than a slow run, and why the cure is this collection and not the <c>Slow</c> trait.</para>
///
/// <para>The wait is not always harmless (#4177). When the other side of the awaited step runs a clock of its own,
/// that clock runs out while the test sits in the queue: the WebSocket gateway drops a connection that has not sent its
/// first message within the handshake window, and a test that connected and then waited more than its ten-minute window
/// for a worker failed in its first send with "Broken pipe" — on <c>main</c> only, because it was marked <c>Slow</c>. A
/// longer timeout does not cure that, it only moves the point where a long shard trips it.
/// <see cref="NoQueueWaitAsync(Func{Task})"/> is the guard: wrap a test's first awaited step in it, and a class that
/// leaves this collection fails with a message that says so.</para>
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public static class RealTimeSensitiveCollection
{
    public const string Name = "RealTimeSensitive";

    /// <summary>The longest a test may wait for an xunit worker after an awaited step before <see cref="NoQueueWaitAsync(Func{Task})"/>
    /// fails it. In this collection the wait is milliseconds; in the parallel queue it is what is left of the shard — tens
    /// of seconds up to more than ten minutes. The limit sits far above any scheduling hiccup, far below those, and
    /// below the gateway's default handshake window of 15 s — so the guard speaks before that window does.</summary>
    public static readonly TimeSpan QueueWaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Awaits <paramref name="step"/> (a step that really yields: a connect, a request, a hand-off to another task) and
    /// fails when the test then waited for an xunit worker instead of resuming — the sign that its class is not in this
    /// collection (#4177). The step itself may take as long as it needs: only the time between its end and the test's
    /// next line counts.
    /// </summary>
    public static async Task NoQueueWaitAsync(Func<Task> step)
    {
        long finishedAt = await StampedAsync(step);
        AssertNoQueueWaitSince(finishedAt);
    }

    /// <inheritdoc cref="NoQueueWaitAsync(Func{Task})"/>
    public static async Task<T> NoQueueWaitAsync<T>(Func<Task<T>> step)
    {
        var (result, finishedAt) = await StampedAsync(step);
        AssertNoQueueWaitSince(finishedAt);
        return result;
    }

    /// <summary>
    /// The same guard for a hand-off that is not one awaited step: take <see cref="Stopwatch.GetTimestamp"/> where the
    /// test lets other code go on (it releases a gate, completes a source), await what that code finishes, and pass the
    /// stamp here. Everything in between counts, so use it only where the work in between is a matter of milliseconds —
    /// code that resumes on xunit's workers (an <c>await</c> inside a callback the test handed over) waits in the same
    /// queue as the test itself.
    /// </summary>
    public static void AssertNoQueueWaitSince(long timestamp)
    {
        var waited = Stopwatch.GetElapsedTime(timestamp);
        Assert.True(waited < QueueWaitLimit,
            $"The test waited {waited.TotalSeconds:0.0} s for an xunit worker after an awaited step. Its class must stay in the "
            + $"{Name} collection (#4177): outside it the continuation queues behind every collection that has not started "
            + "yet, and a clock on the other side of the step (a gateway's handshake window, a wake timeout) runs out meanwhile.");
    }

    // ConfigureAwait(false) is the point: this continuation runs wherever the step finished, not on xunit's workers, so
    // the stamp marks the END OF THE STEP. The caller's own await then resumes through xunit's queue — the difference
    // between the two is the queue wait, and nothing else.
    private static async Task<long> StampedAsync(Func<Task> step)
    {
        await step().ConfigureAwait(false);
        return Stopwatch.GetTimestamp();
    }

    private static async Task<(T Result, long FinishedAt)> StampedAsync<T>(Func<Task<T>> step)
    {
        T result = await step().ConfigureAwait(false);
        return (result, Stopwatch.GetTimestamp());
    }
}
