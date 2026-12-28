// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4731: which world hangs outside the windows of a station or a wreck — the real host, by one rule for the big
/// planet and for the sky around it, and nothing where there is none — and that the view builds it with the flight view's own
/// renderer (source text: Unity code cannot run here).</summary>
[Trait("Suite", "ClientCore")]
public sealed class StationHostTests
{
    private static NetBody Body(string id, string kind, float x, string parent = "", string type = "rocky")
        => new() { Id = id, Name = "Name of " + id, Kind = kind, SystemX = x, ParentId = parent, PlanetType = kind == "SpaceStation" ? string.Empty : type };

    private static NetStarSystem System(string id, params NetBody[] bodies) => new() { Id = id, Name = id, Bodies = bodies };

    private static StarMapData Map(string active, params NetStarSystem[] systems) => new() { ActiveLocationId = active, Systems = systems };

    [Fact]
    public void TheNamedParent_Wins_ElseTheNearestWorld()
    {
        var near = Body("near", "Planet", 10f);
        var far = Body("far", "Moon", 900f);
        var station = Body("st", "SpaceStation", 0f, parent: "far");
        Assert.Same(far, StationHost.Of(System("s", near, far, station), station));

        station.ParentId = string.Empty;
        Assert.Same(near, StationHost.Of(System("s", far, near, station), station));
        station.ParentId = "gone";
        Assert.Same(near, StationHost.Of(System("s", far, near, station), station));

        var other = Body("st2", "SpaceStation", 1f);
        Assert.Null(StationHost.Of(System("s", station, other), station)); // another station is no world
    }

    [Fact]
    public void Aboard_TheActivePlaceSaysWhich_ElseTheName_ElseTheWorldItself()
    {
        var wreck = Body("derelict:cruiser-b-1", "SpaceStation", 5f, parent: "b1");
        wreck.Name = "Wreck of an escort cruiser";
        var twin = Body("derelict:cruiser-a-1", "SpaceStation", 5f, parent: "a0");
        twin.Name = wreck.Name; // every system may have one, all with the same name
        var a = System("a", Body("a0", "Planet", 0f), twin);
        var b = System("b", Body("b0", "Planet", 0f), Body("b1", "Planet", 400f), wreck);

        var found = StationHost.Aboard(Map(wreck.Id, a, b), wreck.Name);
        Assert.Equal(("b", "b1"), (found!.Value.System.Id, found.Value.Host.Id));

        // The map still names the world the ship came from: the station is found by its name.
        found = StationHost.Aboard(Map("b0", b), wreck.Name);
        Assert.Equal("b1", found!.Value.Host.Id);
        found = StationHost.Aboard(Map("b0", b), "Unknown Station");
        Assert.Equal("b0", found!.Value.Host.Id);
    }

    [Fact]
    public void WithoutAHost_ThereIsNoPlanet()
    {
        var alone = Body("st", "SpaceStation", 0f);
        Assert.Null(StationHost.Aboard(Map("st", System("s", alone)), alone.Name));
        Assert.Null(StationHost.Aboard(Map("st", System("s", alone)), null));
        Assert.Null(StationHost.Aboard(null, "st"));
        Assert.Null(StationHost.Aboard(Map("nowhere", System("s", Body("p", "Planet", 0f))), "Unknown"));
    }

    [Fact]
    public void TheWindow_ShowsTheFlightViewsPlanet_AndBothViewsAskOneRule()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string window = File.ReadAllText(Path.Combine(scripts, "StationBackdrop.cs"));
        Assert.Contains("OrbitBodyBuilder.Build(spec, ", window);
        Assert.Contains("StationHost.Aboard(_map, _station)", window);
        Assert.Contains("Key = host.Id,", window); // the same map request as in flight: usually baked already
        Assert.Contains("_root.SetActive(false);", window); // leaving keeps it, boarding again builds nothing
        Assert.DoesNotContain("PlanetTypes", window); // no invented ball of the first type at hand

        // The globe stands in the sky's depth and no longer hides the far half of its cloud shell: the shell draws its near side only.
        string shader = File.ReadAllText(Path.Combine(scripts, "..", "Shaders", "Cloud.shader"));
        Assert.Equal(3, shader.Split("Cull [_Cull]").Length); // both pipelines
        Assert.DoesNotContain("Cull Off", shader);
        Assert.Contains("the near side only)\", Float) = 0", shader); // cards and bells keep both sides
        Assert.Contains("clouds.SetFloat(CullId, (float)UnityEngine.Rendering.CullMode.Back);", File.ReadAllText(Path.Combine(scripts, "OrbitBodyBuilder.cs")));

        string sky = File.ReadAllText(Path.Combine(scripts, "SkyBodiesView.cs"));
        Assert.Contains("StationHost.Of(system, current)", sky);
        Assert.DoesNotContain("HostBodyOf", sky);
    }
}
