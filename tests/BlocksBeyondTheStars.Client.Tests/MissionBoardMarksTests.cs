// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4894: the mission boards on the compass and the planet map — which ones, and that both ask one rule.</summary>
[Trait("Suite", "ClientCore")]
public sealed class MissionBoardMarksTests
{
    private const int Around = 6144;

    private static NetPoi Board(float x, float z, string town = "Fernhain") => new() { Type = "mission_board", Name = town, X = x, Y = 64f, Z = z, HasY = true };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheCompass_LeadsToTheNearestBoardAround()
    {
        var near = Board(130f, 100f);
        var boards = new[] { Board(100f, 180f), near, Board(4000f, 100f) };
        Assert.Same(near, MissionBoardMarks.Nearest(boards, 100f, 100f, Around));
        Assert.Null(MissionBoardMarks.Nearest(boards, 1500f, 100f, Around)); // from afar the settlement's own mark leads
        Assert.Null(MissionBoardMarks.Nearest(null, 100f, 100f, Around));
        Assert.Null(MissionBoardMarks.Nearest(System.Array.Empty<NetPoi>(), 100f, 100f, Around));
    }

    [Fact]
    public void TheRange_EndsAtTwoHundredBlocks_AndGoesRoundTheWorld()
    {
        Assert.True(MissionBoardMarks.Shows(Board(200f, 0f), 0f, 0f, Around));
        Assert.False(MissionBoardMarks.Shows(Board(201f, 0f), 0f, 0f, Around));
        Assert.Equal(30f, MissionBoardMarks.Distance(Board(Around - 10f, 0f), 20f, 0f, Around), 3);
        Assert.Equal(30f, MissionBoardMarks.Distance(Board(10f, WorldConstants.LatitudePeriodFor(Around) - 10f), 10f, 20f, Around), 3);
        Assert.Equal(20f, MissionBoardMarks.Distance(Board(5f, 25f), 5f, 5f, 0), 3); // before the world's size is known
    }

    [Fact]
    public void ThePoiList_BringsTheBoards_AndAnOlderServerNone()
    {
        var structures = new StructureClientState();
        Assert.Empty(structures.MissionBoards);
        structures.OnPois(new PlanetPoiList { Boards = new[] { Board(1f, 2f) } });
        Assert.Single(structures.MissionBoards);
        structures.OnPois(new PlanetPoiList { Boards = null! });
        Assert.Empty(structures.MissionBoards);

        structures.OnPois(new PlanetPoiList { Boards = new[] { Board(1f, 2f) } });
        structures.ResetWorld(); // into the own ship: the village stays behind
        Assert.Empty(structures.MissionBoards);
    }

    [Fact]
    public void MapAndCompass_ShowTheBoard_WithTheNameOnTheBoardItself()
    {
        string map = Script("WorldMap.Boards.cs"), compass = Script("HudCompassBoard.cs");
        Assert.Contains("MissionBoardMarks.Shows(", map);
        Assert.Contains("MissionBoardMarks.Nearest(game.MissionBoards, at.x, at.z, game.Circumference)", compass);
        foreach (string script in new[] { map, compass })
        {
            Assert.Contains("MapSymbols.MissionBoardIcon", script);
            Assert.Contains("MissionBoardMarks.NameKey", script);
        }

        Assert.Contains("DrawMissionBoards();", Script("WorldMap.cs"));
        Assert.Contains("_quiet.Back(0.5f, HudCompassBoard.Add(this, comp));", Script("HudUi.Compass.cs"));
        Assert.Contains("!game.Waypoint.HasValue", compass); // the waypoint's own line comes first
        foreach (var locale in new[] { BlocksBeyondTheStars.Shared.Localization.GameLocale.English, BlocksBeyondTheStars.Shared.Localization.GameLocale.German })
        {
            Assert.NotEqual(MissionBoardMarks.NameKey, TestContent.Shared.CreateLocalizer(locale).Get(MissionBoardMarks.NameKey));
        }
    }
}
