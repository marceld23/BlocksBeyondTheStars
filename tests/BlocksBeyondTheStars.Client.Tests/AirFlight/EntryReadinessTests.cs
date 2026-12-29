// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: how long the closed clouds of a dive stay.</summary>
public sealed class EntryReadinessTests
{
    private const float Dt = 0.05f;

    private static readonly EntryProgress Loading = new() { WantedRadius = 1024f };

    private static readonly EntryProgress AllThere = new() { WorldOpen = true, ReadyRadius = 1024f, WantedRadius = 1024f };

    /// <summary>Runs until the condition holds and says how long that took.</summary>
    private static float Until(EntryReadiness ready, EntryProgress p, Func<EntryReadiness, bool> done, float limit = 200f, float dt = Dt)
    {
        float t = 0f;
        while (!done(ready) && t < limit)
        {
            ready.Tick(dt, p);
            t += dt;
        }

        return t;
    }

    private static EntryReadiness Closed()
    {
        var ready = new EntryReadiness();
        ready.Reset(0);
        return ready;
    }

    [Fact]
    public void ABankLastsThreeSeconds_EvenWhenEverythingIsThere()
    {
        var ready = Closed();
        Assert.InRange(Until(ready, AllThere, r => r.Density < 1f), 3f - Dt, 3f + (2f * Dt));
        Assert.InRange(Until(ready, AllThere, r => r.Density <= 0f), 1.5f, 1.9f); // 0.6 a second: no curtain
    }

    /// <summary>The wait for the world counts as bank: when it was long, the clouds open at once.</summary>
    [Fact]
    public void AfterALongLoad_TheCloudsOpenWithTheWorld()
    {
        var ready = Closed();
        Until(ready, Loading, _ => false, limit: 10f);
        Assert.Equal(1f, ready.Density);
        Assert.InRange(Until(ready, AllThere, r => r.WorldReady), 0f, 0.2f);
    }

    [Theory]
    [InlineData(300f, 1024f, false)]  // less than 35 of 100
    [InlineData(370f, 1024f, true)]
    [InlineData(250f, 512f, false)]   // at least 256 blocks
    [InlineData(260f, 512f, true)]
    [InlineData(60f, 100f, false)]    // a small moon never has 256: most of it is enough
    [InlineData(81f, 100f, true)]
    [InlineData(0f, 0f, true)]        // no far view at all: there is nothing to wait for
    public void TheCloudsOpen_AsSoonAsThereIsLandToSee(float land, float wanted, bool opens)
    {
        var ready = Closed();
        Until(ready, new EntryProgress { WorldOpen = true, ReadyRadius = land, WantedRadius = wanted }, r => r.Density < 1f, limit: 6f);
        Assert.Equal(opens, ready.Density < 1f);
    }

    [Fact]
    public void TheyThin_AsTheLandGrows_AndNeverCloseAgain()
    {
        var ready = Closed();
        Until(ready, new EntryProgress { WorldOpen = true, ReadyRadius = 600f, WantedRadius = 1024f }, _ => false, limit: 8f);
        float half = ready.Density;
        Assert.InRange(half, 0.2f, 0.8f);
        ready.Tick(Dt, new EntryProgress { WorldOpen = true, ReadyRadius = 100f, WantedRadius = 1024f }); // the ship flew out of it
        Assert.Equal(half, ready.Density);
        Until(ready, AllThere, r => r.Density <= 0f, limit: 2f);
        Assert.Equal(0f, ready.Density);
    }

    /// <summary>A slow browser: the land does not come. The ship is never stuck in the clouds for that.</summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(400f)]
    public void TwelveSecondsAfterTheWorldOpened_TheyGoWhateverIsThere(float land)
    {
        var ready = Closed();
        Until(ready, Loading, _ => false, limit: 30f);
        var slow = new EntryProgress { WorldOpen = true, ReadyRadius = land, WantedRadius = 1024f };
        Assert.InRange(Until(ready, slow, r => r.Density <= 0f), 12f, 14f);
        Assert.False(ready.GiveUp);
    }

    /// <summary>One frame of a browser that stood still is a frame, whatever it costs.</summary>
    [Fact]
    public void LongFrames_DoNotSkipTheOpening()
    {
        var ready = Closed();
        Until(ready, AllThere, r => r.Density < 1f, dt: 0.25f);
        Assert.InRange(ready.Density, 0.8f, 0.9f);
    }

    [Fact]
    public void TheWait_IsMentionedOnce_AfterTwentySeconds()
    {
        var ready = Closed();
        int said = 0;
        float at = 0f;
        for (float t = 0f; t < 60f; t += Dt)
        {
            ready.Tick(Dt, Loading);
            if (ready.SayWait)
            {
                said++;
                at = t;
            }
        }

        Assert.Equal(1, said);
        Assert.InRange(at, 19.8f, 20.2f);
    }

    [Fact]
    public void ASilentServer_EndsTheWait_After65Seconds()
    {
        var ready = Closed();
        Assert.InRange(Until(ready, Loading, r => r.GiveUp), 64.8f, 65.3f);
        Assert.Equal(1f, ready.Density); // the route opens the clouds
        ready.Reset(0);
        Assert.False(ready.GiveUp);
    }

    /// <summary>While the server still says something about a load, somebody works on it.</summary>
    [Fact]
    public void AServerThatSpeaks_IsWaitedFor()
    {
        var ready = Closed();
        for (int word = 1; word <= 10; word++)
        {
            Until(ready, new EntryProgress { Words = word, WantedRadius = 1024f }, r => r.GiveUp, limit: 50f);
            Assert.False(ready.GiveUp);
        }
    }

    /// <summary>The words of the dive before this one are no news.</summary>
    [Fact]
    public void TheWait_BeginsWithTheWordsAlreadyHeard()
    {
        var ready = new EntryReadiness();
        ready.Reset(7);
        Assert.InRange(Until(ready, new EntryProgress { Words = 7, WantedRadius = 1024f }, r => r.GiveUp), 64.8f, 65.3f);
    }

    [Fact]
    public void APausedWorld_WaitsToo()
    {
        var ready = Closed();
        for (int i = 0; i < 1000; i++)
        {
            ready.Tick(0f, AllThere);
        }

        Assert.Equal(1f, ready.Density);
        Assert.False(ready.GiveUp);
        Assert.InRange(Until(ready, AllThere, r => r.Density < 1f), 2.9f, 3.2f);
    }

    [Theory]
    [InlineData(0f, 12f)]       // never slower than a careful flight
    [InlineData(64f, 12f)]
    [InlineData(1024f, 128f)]
    [InlineData(2048f, 200f)]   // the ship's own top speed
    public void AShip_NeverOutrunsTheFinishedLand(float land, float cap) => Assert.Equal(cap, EntryReadiness.SpeedCap(land, 200f));

    [Fact]
    public void ASlowShip_StaysSlow() => Assert.Equal(8f, EntryReadiness.SpeedCap(0f, 8f));
}
