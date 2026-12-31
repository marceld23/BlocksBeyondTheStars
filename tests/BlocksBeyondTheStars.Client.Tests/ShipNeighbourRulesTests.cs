// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4897: the docking key inside the own floating ship — what it does, the line that says so, and the entry in the
/// Actions list for pad and tablet (the Unity half as source text, the <see cref="SeamWiringTests"/> pattern).</summary>
[Trait("Suite", "ClientCore")]
public sealed class ShipNeighbourRulesTests
{
    private static ShipNeighbour Lena(string ship) => new() { PlayerId = "lena", Name = "Lena", Ship = ship };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void NobodyBesideUs_TheKeyDoesNothing()
    {
        Assert.Equal(ShipNeighbourPrompt.None, ShipNeighbourRules.Prompt(null, docked: false, null, visits: true));
        Assert.Equal(ShipNeighbourPrompt.None, ShipNeighbourRules.Prompt(new ShipNeighbour(), docked: false, null, visits: true));
        Assert.Equal(ShipNeighbourPrompt.None, ShipNeighbourRules.Prompt(new ShipNeighbour(), docked: true, "lena", visits: true));
    }

    [Theory]
    [InlineData(NeighbourShips.Flying)]
    [InlineData(NeighbourShips.Parked)]
    [InlineData(NeighbourShips.OneSeat)]
    public void NotDocked_ItAsksToDock_WhateverTheOtherShipDoes(string ship)
        => Assert.Equal(ShipNeighbourPrompt.Dock, ShipNeighbourRules.Prompt(Lena(ship), docked: false, string.Empty, visits: false));

    [Theory]
    [InlineData(NeighbourShips.Parked, ShipNeighbourPrompt.GoOver)]
    [InlineData(NeighbourShips.Flying, ShipNeighbourPrompt.Ask)]
    [InlineData(NeighbourShips.OneSeat, ShipNeighbourPrompt.None)] // no room for a guest
    [InlineData("", ShipNeighbourPrompt.None)]
    public void Docked_TheWayOverDependsOnTheFriendsShip(string ship, ShipNeighbourPrompt expected)
    {
        Assert.Equal(expected, ShipNeighbourRules.Prompt(Lena(ship), docked: true, "lena", visits: true));
        Assert.Equal(ShipNeighbourPrompt.None, ShipNeighbourRules.Prompt(Lena(ship), docked: true, "lena", visits: false));
        Assert.Equal(ShipNeighbourPrompt.None, ShipNeighbourRules.Prompt(Lena(ship), docked: true, "tom", visits: true)); // docked with somebody else
    }

    [Fact]
    public void TheState_KeepsTheLastWordOfTheServer()
    {
        var space = new SpaceClientState();
        Assert.Null(space.Neighbour);
        space.OnNeighbour(Lena(NeighbourShips.Parked));
        space.OnWorldReset(null); // the own ship was rebuilt: the server says nothing new, Lena is still there
        Assert.Equal("lena", space.Neighbour?.PlayerId);
        space.OnNeighbour(new ShipNeighbour());
        Assert.Equal(string.Empty, space.Neighbour?.PlayerId);
    }

    [Fact]
    public void TheKey_TheLine_AndTheActionsList_AskTheSameRule()
    {
        string part = Script("PlayerInteractions.Neighbour.cs"), keys = Script("PlayerInteractions.cs"), actions = Script("ContextActionsUi.cs");
        Assert.Contains("ShipNeighbourRules.Prompt(Game.ShipNeighbour, Game.Docked, Game.Dock?.Partner, Game.VisitsSupported)", part);
        Assert.Contains("Game.LoadingPlanetType != \"ship_interior\"", part);
        Assert.Contains("Game.Network.SendDockRequest(Game.ShipNeighbour.PlayerId);", part);
        Assert.Contains("Game.Network.SendVisitShip(Game.ShipNeighbour.PlayerId);", part);
        Assert.Contains("Game.CancelWorldTransition();", part); // a refusal lifts the veil
        Assert.Contains("UseNeighbourKey();", keys);
        Assert.Contains("|| NeighbourPrompt == ShipNeighbourPrompt.Dock);", keys);
        Assert.Contains("HintKind.GoOver or HintKind.AskOver => GoOverHint(", keys);
        Assert.Contains("u.Interactions.CanGoOverOnFoot, \"ui.visit.go_over\")", actions);
        Assert.Contains("Network.ShipNeighbourReceived += m => _space.OnNeighbour(m);", Script("GameBootstrap.Space.cs"));
    }
}
