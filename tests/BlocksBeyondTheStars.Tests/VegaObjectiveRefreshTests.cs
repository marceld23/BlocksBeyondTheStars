// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #1859: the story objective "a net fragment lies on this world — follow VEGA's signal" names the body,
/// follows the player (the chip is re-sent by VEGA's 1 Hz tick whenever the live objective differs from the
/// one last sent — launch, station, pickup, travel), and puts the fragment signal on the map without waiting
/// for the tip-gated hint. Plus the wire: <see cref="ShipAiLine.ObjectiveArg"/> is an additive field.
/// </summary>
public sealed class VegaObjectiveRefreshTests : IDisposable
{
    /// <summary>#2469: the official tutorial pack — the basic training a fresh player is in.</summary>
    private const string Tutorial = SvGameServer.OfficialTutorialPackId;

    private readonly string _root;
    private readonly GameContent _content;

    public VegaObjectiveRefreshTests()
    {
        _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_vegaobj_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { System.IO.Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private ServerConfig Config(string world) => new()
    {
        WorldName = world,
        Seed = 4242,
        AutoSaveIntervalMinutes = 9999,
        ViewDistanceChunks = 1,
        MaxPlayers = 4,
        PlaceStarterShip = false,
        PlaceSettlements = false,
    };

    /// <summary>Collects every VEGA line the client receives (handler must be attached before joining).</summary>
    private static List<ShipAiLine> CaptureVega(LoopbackClientTransport client)
    {
        var lines = new List<ShipAiLine>();
        client.PayloadReceived += payload =>
        {
            if (NetCodec.Decode(payload) is ShipAiLine l)
            {
                lines.Add(l);
            }
        };
        return lines;
    }

    private static void JoinAndDrain(SvGameServer server, LoopbackClientTransport client, string name)
    {
        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = new[] { ClientFeatures.Packs1 },
        }), DeliveryMode.ReliableOrdered);
        server.Tick(0.1);
        client.Poll();
    }

    /// <summary>Guarantees at least one unread net fragment on the active world (the surface roll may be dry):
    /// walks data-terminal spots until the deterministic per-spot roll places one.</summary>
    private static void EnsureFragmentOnWorld(SvGameServer server)
    {
        for (int i = 0; i < 64 && server.NetFragmentCount == 0; i++)
        {
            server.PlaceStructureFragmentForTest("data_terminal", 100f + (i * 7f), 40f, -80f + (i * 5f));
        }

        Assert.True(server.NetFragmentCount > 0, "no data_terminal marker rolled a fragment across 64 spots");
    }

    private CelestialBody OtherPlanet(SvGameServer server, string homeId)
    {
        string sys = server.Galaxy.FindBody(homeId)!.SystemId;
        return server.Galaxy.AllBodies().First(b =>
            b.Kind is CelestialKind.Planet or CelestialKind.Moon
            && b.SystemId == sys
            && !string.IsNullOrEmpty(b.PlanetType)
            && _content.GetPlanet(b.PlanetType!) is not null
            && b.Id != homeId);
    }

    [Fact]
    public void FragmentObjective_NamesTheBody_IsResentByTheTick_AndMovesOnWhenThePlayerLeaves()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "objective"));
        var link = new LoopbackLink();
        using var serverTransport = new LoopbackServerTransport(link);
        using var client = new LoopbackClientTransport(link);
        var lines = CaptureVega(client);
        var server = new SvGameServer(Config("objective"), _content, serverTransport, repo);
        server.Start();
        JoinAndDrain(server, client, "Pilot");
        Assert.Equal("story.tutorial.b1.walk.chip", lines.Last().ObjectiveKey); // the join sent the tutorial chip (#2469: the pack)

        var session = server.Sessions[1];
        string homeId = session.CurrentLocationId;
        string homeName = server.Galaxy.FindBody(homeId)!.Name;
        Assert.False(string.IsNullOrEmpty(homeName));
        EnsureFragmentOnWorld(server);

        // Leave the basic training behind VEGA's back (the opt-out key, no handler): nothing re-sends the chip — only the
        // tick's "differs from the last sent" check can move it on (#1859 staleness).
        session.State.Milestones.Add(Shared.Story.StoryPackKeys.OptOut(Tutorial));

        lines.Clear();
        server.Tick(1.1);
        client.Poll();
        var chip = Assert.Single(lines.Where(l => l.LineKey.Length == 0 && l.Text.Length == 0)); // objective-only refresh
        // #2475: a current client reads the chapter lead — chapter 1's is the fragment on this world, named after the body.
        Assert.Equal(Shared.Story.StoryLeads.FragmentOnKey, chip.ObjectiveKey);
        Assert.Equal(homeName, chip.ObjectiveArg);
        Assert.Equal((0, 0), (chip.ObjectiveProgress, chip.ObjectiveTarget)); // #4716: a story task has no number beside it
        Assert.Equal(Shared.Story.StoryLeads.FragmentOnKey, server.ObjectiveKeyForTest("Pilot"));
        Assert.Equal(homeName, server.ObjectiveArgForTest("Pilot"));

        // The signal is on the map without the tip having fired — the chip says "follow VEGA's signal".
        Assert.Contains(server.PlanetPoisForTest("Pilot"), poi => poi.Type == "fragment_signal");

        // Nothing changed ⇒ the tick stays quiet (no chip spam at 1 Hz).
        lines.Clear();
        server.Tick(1.1);
        client.Poll();
        Assert.DoesNotContain(lines, l => l.LineKey.Length == 0 && l.Text.Length == 0);

        // Leaving the world: the objective must stop pointing at the body the player is no longer on.
        var other = OtherPlanet(server, homeId);
        server.SetInstantTravelForTest(true);
        Assert.True(server.QuickTravelForTest("Pilot", other.Id));
        server.Tick(1.1);
        client.Poll();
        var moved = lines.Last();
        Assert.NotEqual(Shared.Story.StoryLeads.FragmentHereKey, moved.ObjectiveKey);
        Assert.StartsWith(Shared.Story.StoryLeads.ObjPrefix, moved.ObjectiveKey); // a stand-in lead or "explore" without a fragment there
        Assert.True(
            moved.ObjectiveKey != Shared.Story.StoryLeads.FragmentOnKey || moved.ObjectiveArg == other.Name,
            $"chip after travel: {moved.ObjectiveKey} / '{moved.ObjectiveArg}' — still '{homeName}'?");
        Assert.NotEqual(homeName, moved.ObjectiveArg);

        server.Stop();
    }

    [Fact]
    public void FragmentObjective_MovesOnAfterThePickup()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "pickup"));
        var server = new SvGameServer(Config("pickup"), _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        var p = server.AddLocalPlayer("Reader");
        server.SkipTutorialForTest(p); // past the basic training (#2469)

        EnsureFragmentOnWorld(server);
        Assert.Equal(Shared.Story.StoryLeads.FragmentOnKey, server.ObjectiveKeyForTest("Reader")); // #2475: chapter 1's lead

        foreach (var frag in server.NetFragmentSnapshots.ToList())
        {
            Assert.True(server.PickUpNetFragmentForTest(frag.Id));
        }

        Assert.Equal(0, server.NetFragmentCount);
        // #4839: a concrete next goal may stand before the story's "explore"; the story's own row is what this is about.
        string after = server.ObjectiveOrderForTest(p).Select(o => o.Key).First(k => k.StartsWith(Shared.Story.StoryLeads.ObjPrefix, StringComparison.Ordinal));
        Assert.NotEqual(Shared.Story.StoryLeads.FragmentOnKey, after); // no fragment left here: a stand-in or "explore"
        Assert.NotEqual(Shared.Story.StoryLeads.FragmentHereKey, after);
        p.ClientFeatures.Remove(ClientFeatures.Goals1); // without the goals the story's row is the chip
        Assert.Equal(after, server.ObjectiveKeyForTest("Reader"));
        Assert.Equal(string.Empty, server.ObjectiveArgForTest("Reader"));       // …and no body name to show
        server.Stop();
    }

    [Fact]
    public void ObjectiveLocaleKeys_ExistInBothLanguages_WithThePlaceholder()
    {
        var en = _content.CreateLocalizer(Shared.Localization.GameLocale.English);
        var de = _content.CreateLocalizer(Shared.Localization.GameLocale.German);
        foreach (var key in new[] { "story.obj.fragment_on", "ui.hud.compass_fragment" })
        {
            Assert.True(en.Has(key), $"missing '{key}' in en");
            Assert.True(de.Has(key), $"missing '{key}' in de");
            Assert.Contains("{0}", en.Get(key));
            Assert.Contains("{0}", de.Get(key));
        }
    }

    [Fact]
    public void ShipAiLine_ObjectiveArg_RoundTrips_AndDefaultsToEmpty()
    {
        // Additive field on an existing contractless message: a legacy line reads as "no argument".
        Assert.Equal(string.Empty, new ShipAiLine().ObjectiveArg);

        var line = new ShipAiLine
        {
            ObjectiveKey = "story.obj.fragment_on",
            ObjectiveArg = "Kepler-3 b",
            ObjectiveProgress = 128,
            ObjectiveTarget = 204,
        };
        var decoded = Assert.IsType<ShipAiLine>(NetCodec.Decode(NetCodec.Encode(line)));
        Assert.Equal("story.obj.fragment_on", decoded.ObjectiveKey);
        Assert.Equal("Kepler-3 b", decoded.ObjectiveArg);
        Assert.Equal(128, decoded.ObjectiveProgress);
        Assert.Equal(204, decoded.ObjectiveTarget);
    }
}
