// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4794: the server's word about the flight reaches the one state, and the state is the only place that knows it. The
/// Unity scripts are read as text.</summary>
public sealed class AirFlightWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheWord_IsSaidBeforeTheJoin()
    {
        string boot = Script("GameBootstrap.cs");
        int word = boot.IndexOf("Network.FliesOverPlanets = true;", StringComparison.Ordinal);
        Assert.InRange(word, 0, boot.IndexOf("Network.Join(", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Network.JoinAccepted += m => Air.OnJoin(m);")]
    [InlineData("Network.Disconnected += () => Air.Reset();")]
    [InlineData("Network.AtmosphereEntryStateReceived += m => Air.OnEntry(m);")]
    [InlineData("Network.WorldLoadProgressReceived += m => Air.OnProgress(m);")]
    [InlineData("Air.OnState(m);")]
    [InlineData("World.Measure.SetFlying(m.Active, Time.timeAsDouble);")]
    [InlineData("Network.FlyingShipsReceived += m => Air.OnShips(m, Time.timeAsDouble);")]
    [InlineData("Network.LandingSpotStateReceived += m => Air.OnSpot(m);")]
    [InlineData("Network.LandingGuideReceived += m => Air.OnGuide(m);")]
    [InlineData("Network.PadReservationReceived += m => Air.OnReservation(m);")]
    public void EveryWordOfTheServer_FeedsTheOneState(string line) => Assert.Contains(line, Script("GameBootstrap.Airborne.cs"));

    /// <summary>The client never makes itself airborne: outside the wiring nobody calls a handler of the state.</summary>
    [Fact]
    public void OnlyTheWiring_WritesTheState()
    {
        string dir = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        var writers = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("Air.OnState(", StringComparison.Ordinal))
            .Select(Path.GetFileName);
        Assert.Equal(new[] { "GameBootstrap.Airborne.cs" }, writers);
    }
}
