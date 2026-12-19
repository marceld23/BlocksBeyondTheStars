// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Security;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4495: a saved world asks before it starts under a player name it has no player for — the server knows a player only
/// by name and would silently make a fresh character. The server lists each world's players (name + the hash of the
/// install token that claimed it) in the <c>world.meta.json</c> sidecar; <see cref="WorldPlayerNames"/> reads that list
/// and names the players this install may continue.
/// </summary>
public sealed class WorldPlayerNamesTests : IDisposable
{
    private const string MyToken = "install-of-this-computer";
    private const string FriendsToken = "install-of-the-friend";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_worldplayers_" + Guid.NewGuid().ToString("N"));

    public WorldPlayerNamesTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private static PlayerState Player(string name, string token)
        => new() { PlayerId = name, Name = name, NameTokenHash = NameTokens.Hash(token) };

    /// <summary>Writes a world's sidecar the way the server does: players saved, then the metadata.</summary>
    private string World(string name, params PlayerState[] players)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        repo.Initialize();
        repo.SaveMetadata(new WorldMetadata { WorldName = name, Seed = 7 }); // the first write reads the (empty) table
        foreach (var p in players)
        {
            repo.SavePlayer(p);
        }

        repo.SaveMetadata(new WorldMetadata { WorldName = name, Seed = 7 });
        return Path.Combine(_root, name);
    }

    [Fact]
    public void TheSidecar_ListsTheWorldsPlayers_SortedByName_WithTheirClaim()
    {
        string dir = World("lan", Player("Milan", FriendsToken), Player("Layex", MyToken), Player("Legacy", string.Empty));

        var players = WorldPlayerNames.Read(dir);

        Assert.Equal(new[] { "Layex", "Legacy", "Milan" }, players.Select(p => p.Name));
        Assert.Equal(NameTokens.Hash(MyToken), players[0].TokenHash);
        Assert.Equal(string.Empty, players[1].TokenHash);
        Assert.Equal(NameTokens.Hash(FriendsToken), players[2].TokenHash);
    }

    [Fact]
    public void ARestart_ReadsThePlayersBackFromTheSave()
    {
        string dir = World("again", Player("Layex", MyToken));
        using (var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "again")))
        {
            repo.Initialize();
            repo.SaveMetadata(new WorldMetadata { WorldName = "again", Seed = 7 }); // a new process: nothing noted yet
        }

        var player = Assert.Single(WorldPlayerNames.Read(dir));
        Assert.Equal(("Layex", NameTokens.Hash(MyToken)), player);
    }

    [Fact]
    public void ASaveWithMorePlayersThanTheSidecarLists_ListsNone()
    {
        var crowd = Enumerable.Range(0, WorldSaveSummary.MaxPlayers + 1).Select(i => Player("P" + i, "t" + i)).ToArray();
        Assert.Empty(WorldPlayerNames.Read(World("crowd", crowd)));

        using (var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "crowd")))
        {
            repo.Initialize();
            repo.SaveMetadata(new WorldMetadata { WorldName = "crowd", Seed = 7 }); // the first read stops at the cap too
        }

        Assert.Empty(WorldPlayerNames.Read(Path.Combine(_root, "crowd")));
    }

    [Fact]
    public void AWorldStartingUnderANewName_OffersThePlayersThisInstallMayContinue()
    {
        string dir = World("lan", Player("Milan", FriendsToken), Player("Layex", MyToken), Player("Legacy", string.Empty));

        // "Drayeck" is new here: Layex (claimed by this install) and Legacy (unclaimed) can be continued; Milan was claimed
        // by the friend's computer, and the server would refuse it.
        Assert.Equal(new[] { "Layex", "Legacy" }, WorldPlayerNames.NamesToOffer(dir, "Drayeck", MyToken));
    }

    [Fact]
    public void ANameTheWorldHas_StartsWithoutAQuestion()
    {
        string dir = World("lan", Player("Milan", FriendsToken), Player("Layex", MyToken));

        Assert.Empty(WorldPlayerNames.NamesToOffer(dir, "Layex", MyToken));
        Assert.Empty(WorldPlayerNames.NamesToOffer(dir, "Milan", MyToken)); // the server's own message covers a claimed name
    }

    [Fact]
    public void ANameInAnotherCase_IsANewPlayer_LikeTheServerSeesIt()
    {
        string dir = World("case", Player("Layex", MyToken));

        Assert.Equal(new[] { "Layex" }, WorldPlayerNames.NamesToOffer(dir, "layex", MyToken));
    }

    [Fact]
    public void NoQuestion_WhenNothingCouldBeContinued()
    {
        Assert.Empty(WorldPlayerNames.NamesToOffer(World("empty"), "Drayeck", MyToken));                          // nobody played yet
        Assert.Empty(WorldPlayerNames.NamesToOffer(World("theirs", Player("Milan", FriendsToken)), "Drayeck", MyToken)); // only another computer's
        Assert.Empty(WorldPlayerNames.NamesToOffer(Path.Combine(_root, "missing"), "Drayeck", MyToken));          // no sidecar
    }

    [Fact]
    public void ASidecarWithoutAPlayerList_OrUnreadable_AsksNothing()
    {
        string old = Path.Combine(_root, "old");
        Directory.CreateDirectory(old);
        File.WriteAllText(Path.Combine(old, WorldListCache.SidecarFile), "{\"WorldName\":\"old\",\"PlaytimeSeconds\":5}");
        Assert.Empty(WorldPlayerNames.Read(old));

        File.WriteAllText(Path.Combine(old, WorldListCache.SidecarFile), "{\"Players\":null}");
        Assert.Empty(WorldPlayerNames.Read(old));

        File.WriteAllText(Path.Combine(old, WorldListCache.SidecarFile), "{ not json");
        Assert.Empty(WorldPlayerNames.Read(old));
    }

    /// <summary>The whole path against the real server: a join under a token claims the name with exactly the hash the
    /// picker computes, the save lists it, and the picker offers it for the next start under another name.</summary>
    [Fact]
    public void AJoinUnderAToken_ClaimsTheNameAsThePickerReadsIt()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "joined"));
        using (var h = new ClientServerHarness(TestContent.Shared, c => c.WorldName = "joined", repo))
        {
            h.Client.Connect("loopback", 0);
            h.Client.Join("Layex", token: MyToken);
            Assert.True(h.PumpUntil(() => h.JoinAccepted != null || h.JoinRejected != null, 20));
            Assert.NotNull(h.JoinAccepted);
            h.Server.SaveAllForTest();
        }

        string dir = Path.Combine(_root, "joined");
        Assert.Contains(("Layex", NameTokens.Hash(MyToken)), WorldPlayerNames.Read(dir));
        Assert.Equal(new[] { "Layex" }, WorldPlayerNames.NamesToOffer(dir, "Drayeck", MyToken));
        Assert.Empty(WorldPlayerNames.NamesToOffer(dir, "Drayeck", FriendsToken));
    }
}

/// <summary>#4495 on the Unity side, as source text (the scripts cannot load headless — the <see cref="ClientQuirksWiringTests"/>
/// pattern): both ways into a saved world ask through <c>WorldNamePrompt</c>, and the dialog's texts exist.</summary>
public sealed class WorldNamePromptWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void ThePickersPlay_AndTheMenusContinue_AskFirst()
    {
        string picker = Script("UiSaveSelect.cs");
        Assert.Contains("() => { if (_selected != null) { PlayExisting(_selected); } }", picker);
        Assert.Contains("WorldNamePrompt.StartOrAsk(_shell, _root, world, () => Launch(world))", picker);

        string menu = Script("UiMainMenu.cs");
        Assert.Contains("if (CommitName()) { ContinueLast(last.Name); }", menu);
        Assert.Contains("WorldNamePrompt.StartOrAsk(_shell, _root, world, () => _shell.StartSingleplayerWorld(world))", menu);
    }

    [Fact]
    public void ThePrompt_AsksTheSharedRule_AndSwitchesTheProfileName()
    {
        string prompt = Script("WorldNamePrompt.cs");
        Assert.Contains("WorldPlayerNames.NamesToOffer(Path.Combine(LocalServerLauncher.SavesRoot, worldName), shell.PlayerName,", prompt);
        Assert.Contains("_shell.Settings.PlayerName = existing;", prompt);
        foreach (var key in new[] { "ui.worldname.title", "ui.worldname.body", "ui.worldname.continue_as", "ui.worldname.start_new" })
        {
            Assert.Contains("\"" + key + "\"", prompt);
        }
    }
}
