// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4320: what the player knows of the universe (<see cref="KnowledgeClientState"/>, moved out of GameBootstrap) — the
/// discovery and enemy ledgers of the Codex, the festival banner, the wallet's join baseline, the star map lookups, the
/// shown location and the wiki's discovery state.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class KnowledgeClientStateTests
{
    private static string? Text(string key) => key == CivilizationText.NewDiscoveryKey ? "Found: {0}" : null;

    private static StarMapData Map() => new()
    {
        Systems = new[]
        {
            new NetStarSystem
            {
                Id = "sys0", Name = "Sol \"A\"",
                Bodies = new[] { new NetBody { Id = "sys0-p1", Name = "Terra", PlanetType = "earth" }, new NetBody { Id = "sys0-p2", Name = "Mars" } },
            },
            new NetStarSystem { Id = "sys1", Name = "Far" },
        },
        KnownSystemIds = new[] { "sys0" },
        LandedBodyIds = new[] { "sys0-p1" },
        MyStationBodyIds = new[] { "sys0-p2" },
        MyBases = new[]
        {
            new NetMapBase { BodyId = "sys0-p1", Name = "Home" },
            new NetMapBase { BodyId = "sys0-p2", Name = string.Empty },
            new NetMapBase { BodyId = "sys0-p2", Name = "Second" },
        },
    };

    [Fact]
    public void DiscoveryLog_AFullSnapshotReplaces_ADeltaAdds()
    {
        var knowledge = new KnowledgeClientState();
        knowledge.GiantWreckClassByName["Old Name"] = "cruiser";
        knowledge.OnDiscoveryLog(new DiscoveryLog { Full = true, Entries = new[] { "creature:a" }, Names = new[] { "Alpha" } }, null, Text);
        Assert.Empty(knowledge.GiantWreckClassByName); // another world's wrecks may carry the same coined names
        Assert.Equal("Alpha", knowledge.Discoveries["creature:a"]);

        knowledge.OnDiscoveryLog(new DiscoveryLog { Entries = new[] { "plant:b" } }, null, Text);
        Assert.Equal(new[] { "creature:a", "plant:b" }, knowledge.Discoveries.Keys.OrderBy(k => k));
        Assert.Equal(string.Empty, knowledge.Discoveries["plant:b"]); // an older server sends no names

        knowledge.OnDiscoveryLog(new DiscoveryLog { Full = true, Entries = new[] { "plant:c" } }, null, Text);
        Assert.Equal(new[] { "plant:c" }, knowledge.Discoveries.Keys);
    }

    [Fact]
    public void DiscoveryLog_TheSiteIsKeptOnlyWhenTheServerNamedOne()
    {
        var knowledge = new KnowledgeClientState();
        knowledge.OnDiscoveryLog(new DiscoveryLog
        {
            Entries = new[] { "creature:a", "creature:b", "creature:c" },
            BodyNames = new[] { "Terra", string.Empty },
            SystemNames = new[] { "Sol" },
        }, null, Text);
        Assert.Equal(("Terra", "Sol"), knowledge.DiscoveryWhere["creature:a"]);
        Assert.False(knowledge.DiscoveryWhere.ContainsKey("creature:b"));
        Assert.False(knowledge.DiscoveryWhere.ContainsKey("creature:c"));
    }

    [Fact]
    public void DiscoveryLog_ALostCivilizationFoundInADelta_HasItsLine()
    {
        var knowledge = new KnowledgeClientState();
        var found = knowledge.OnDiscoveryLog(new DiscoveryLog { Entries = new[] { "creature:a", "civ:ancients" }, Names = new[] { "A", "The Ancients" } }, null, Text);
        Assert.Equal(new[] { "Found: The Ancients" }, found);

        Assert.Empty(knowledge.OnDiscoveryLog(new DiscoveryLog { Full = true, Entries = new[] { "civ:ancients" } }, null, Text)); // the join's snapshot
        Assert.Empty(knowledge.OnDiscoveryLog(new DiscoveryLog { Entries = new[] { "civ:other" } }, null, null)); // no localizer yet
    }

    [Fact]
    public void EnemyLog_OnlyAFirstMeetingInADeltaIsReported()
    {
        var knowledge = new KnowledgeClientState();
        Assert.Empty(knowledge.OnEnemyLog(new EnemyLog { Full = true, Keys = new[] { "robot" } }));
        Assert.Equal(new[] { "drone" }, knowledge.OnEnemyLog(new EnemyLog { Keys = new[] { "robot", "drone" } }));
        Assert.Empty(knowledge.OnEnemyLog(new EnemyLog { Keys = new[] { "drone" } }));

        knowledge.OnEnemyLog(new EnemyLog { Full = true, Keys = new[] { "bandit" } });
        Assert.Equal(new[] { "bandit" }, knowledge.EnemiesMet);
    }

    [Fact]
    public void Festivals_TheFirstRulesAnnounceNothing_ALaterBeginningWaits_AtMostSix()
    {
        var knowledge = new KnowledgeClientState();
        knowledge.OnServerRules(new ServerRules { ActiveFestivals = new[] { "harvest" } });
        Assert.Empty(knowledge.FestivalsBegan);

        knowledge.OnServerRules(new ServerRules { ActiveFestivals = new[] { "harvest", "lights" } });
        Assert.Equal(new[] { "lights" }, knowledge.FestivalsBegan);

        var many = Enumerable.Range(0, 9).Select(i => "f" + i).ToArray();
        knowledge.OnServerRules(new ServerRules { ActiveFestivals = many });
        Assert.Equal(KnowledgeClientState.FestivalBannerQueueCap, knowledge.FestivalsBegan.Count);
        Assert.Same(knowledge.Rules, knowledge.Rules);
        Assert.Equal(many, knowledge.Rules!.ActiveFestivals);
    }

    [Fact]
    public void Wallet_TheFirstBalanceIsTheBaseline_LaterChangesCount_AJoinBaselinesAgain()
    {
        var knowledge = new KnowledgeClientState();
        Assert.False(knowledge.ObserveCredits(1250, out _));
        Assert.Equal(1250, knowledge.Credits);

        Assert.True(knowledge.ObserveCredits(1300, out int previous));
        Assert.Equal(1250, previous);
        Assert.False(knowledge.ObserveCredits(1300, out _)); // no change

        knowledge.ResetWalletBaseline();
        Assert.False(knowledge.ObserveCredits(50, out _));
        Assert.Equal(50, knowledge.Credits);
    }

    [Fact]
    public void ASystemARumourNamed_HasItsName_ButIsNotKnown()
    {
        var knowledge = new KnowledgeClientState();
        var map = Map();
        map.NamedSystemIds = new[] { "sys1" };
        knowledge.OnStarMap(map);
        Assert.True(knowledge.KnowsSystemName("sys1"));
        Assert.False(knowledge.KnowsSystem("sys1")); // its worlds stay hidden

        map.NamedSystemIds = null!; // an odd packet
        Assert.False(knowledge.KnowsSystemName("sys1"));
    }

    [Fact]
    public void StarMap_ThePlayersOwnLookups()
    {
        var knowledge = new KnowledgeClientState();
        Assert.False(knowledge.HasLandedOn("sys0-p1"));
        Assert.Null(knowledge.MyBaseName("sys0-p1"));

        knowledge.OnStarMap(Map());
        Assert.True(knowledge.HasLandedOn("sys0-p1"));
        Assert.False(knowledge.HasLandedOn("sys0-p2"));
        Assert.True(knowledge.KnowsSystem("sys0"));
        Assert.False(knowledge.KnowsSystem("sys1"));
        Assert.True(knowledge.KnowsSystemName("sys0"));
        Assert.False(knowledge.KnowsSystemName("sys1"));
        Assert.True(knowledge.HasMyStation("sys0-p2"));
        Assert.Equal("Home", knowledge.MyBaseName("sys0-p1"));
        Assert.Equal(string.Empty, knowledge.MyBaseName("sys0-p2")); // the first base there has no name
        Assert.Equal(2, knowledge.MyBasesOn("sys0-p2").Count);
        Assert.Equal("Mars", knowledge.FindMapBody("sys0-p2")!.Name);
        Assert.Null(knowledge.FindMapBody("nowhere"));
    }

    [Fact]
    public void BasesLabel_OneNamedBase_SeveralCounted_NoneNull()
    {
        var knowledge = new KnowledgeClientState();
        knowledge.OnStarMap(Map());
        string Localize(string key) => key == "ui.map.base_here" ? "Base here" : "{n} bases here";
        Assert.Equal("Base here: Home", knowledge.MyBasesLabel("sys0-p1", Localize));
        Assert.Equal("2 bases here", knowledge.MyBasesLabel("sys0-p2", Localize));
        Assert.Null(knowledge.MyBasesLabel("sys1-p1", Localize));
    }

    [Fact]
    public void Missions_ActiveFirst_ThenAvailable()
    {
        var knowledge = new KnowledgeClientState();
        Assert.Null(knowledge.FindMission("m1"));
        var active = new NetMission { Id = "m1", Title = "active" };
        knowledge.OnMissions(new MissionList { Active = new[] { active }, Available = new[] { new NetMission { Id = "m1" }, new NetMission { Id = "m2" } } });
        Assert.Same(active, knowledge.FindMission("m1"));
        Assert.Equal("m2", knowledge.FindMission("m2")!.Id);
        Assert.Null(knowledge.FindMission(string.Empty));
    }

    [Fact]
    public void ShownLocation_WithoutAMap_IsTheGeneratedLine()
    {
        var knowledge = new KnowledgeClientState();
        Assert.Equal("Sol · Terra", knowledge.ShownLocationName("Sol · Terra"));
        Assert.Equal(string.Empty, knowledge.ShownLocationOriginal("Sol · Terra"));
        Assert.Equal("Sol · Mars", knowledge.ShownLocationName("Sol · Mars")); // a new location line is read again
    }

    [Fact]
    public void WikiState_OnlyEnteredSystemsAndLandedBodies_Escaped()
    {
        var knowledge = new KnowledgeClientState();
        knowledge.RebuildWikiState("de");
        Assert.Equal("{\"lang\":\"de\",\"systems\":[],\"worlds\":[]}", knowledge.WikiStateJson);

        knowledge.OnStarMap(Map());
        knowledge.RebuildWikiState("en");
        Assert.Equal(
            "{\"lang\":\"en\",\"systems\":[{\"id\":\"sys0\",\"name\":\"Sol \\\"A\\\"\"}],\"worlds\":[{\"id\":\"sys0-p1\",\"name\":\"Terra\",\"type\":\"earth\",\"systemId\":\"sys0\",\"systemName\":\"Sol \\\"A\\\"\"}]}",
            knowledge.WikiStateJson);
    }

    [Fact]
    public void Lists_AMissingListReadsEmpty_NotesCountEveryAnswer()
    {
        var knowledge = new KnowledgeClientState();
        knowledge.OnAlliances(null);
        knowledge.OnCrew(null);
        knowledge.OnMarkers(null);
        Assert.NotNull(knowledge.Alliances);
        Assert.NotNull(knowledge.Crew);
        Assert.Empty(knowledge.Markers);

        knowledge.OnMarkers(new MarkerList { Markers = new[] { new NetMarker() } });
        Assert.Single(knowledge.Markers);
        knowledge.ClearMarkers();
        Assert.Empty(knowledge.Markers);

        knowledge.OnNotes(new NoteList { Notes = new[] { new NetNote() } });
        knowledge.OnNotes(null);
        Assert.Empty(knowledge.Notes);
        Assert.Equal(2, knowledge.NotesVersion);
    }

    [Fact]
    public void Scans_TheVersionMoves_AMapWithoutABodyIsDropped_AGiantWreckNamesItsClass()
    {
        var knowledge = new KnowledgeClientState();
        knowledge.OnPlanetScan(new PlanetScanResult { BodyId = "sys0-p1" });
        knowledge.OnPlanetScan(new PlanetScanResult { BodyId = "sys0-p1" });
        Assert.Equal(2, knowledge.PlanetScanVersion);

        knowledge.OnExploredMap(new ExploredMapData { BodyId = string.Empty });
        knowledge.OnExploredMap(new ExploredMapData { BodyId = "sys0-p1" });
        Assert.Equal(new[] { "sys0-p1" }, knowledge.ExploredMaps.Keys);

        var readout = new ScanResult { Kind = "station", SubjectKey = GiantWreckText.SpaceSubject, Subject = "Iron Ghost", TraitKeys = new[] { "giantship.dread.name" } };
        knowledge.OnScanResult(readout, now: 12f, fromShip: true);
        Assert.Same(readout, knowledge.LastScan);
        Assert.Equal(12f, knowledge.LastScanAt);
        Assert.True(knowledge.LastScanFromShip);
        knowledge.NoteGiantWreckClass(readout);
        knowledge.NoteGiantWreckClass(new ScanResult { Kind = "creature", Subject = "Bob", TraitKeys = new[] { "giantship.x.name" } });
        Assert.Equal("dread", knowledge.GiantWreckClassByName["Iron Ghost"]);
        Assert.Single(knowledge.GiantWreckClassByName);
    }

    [Fact]
    public void OreScan_ShownWithItsTime_ClearedOnAWorldChange()
    {
        var knowledge = new KnowledgeClientState();
        knowledge.ShowOreScan(new OreScanResult(), 3f);
        Assert.NotNull(knowledge.LastOreScan);
        Assert.Equal(3f, knowledge.LastOreScanAt);
        knowledge.ClearOreScan();
        Assert.Null(knowledge.LastOreScan);
    }
}
