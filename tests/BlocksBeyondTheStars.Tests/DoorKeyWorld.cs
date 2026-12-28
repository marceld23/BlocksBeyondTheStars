// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A small world for the tests of hung doors and their keys (#4617, #4620): players stand high in the air, where
/// every cell is empty, and what the server tells each of them is kept. Not a test class.</summary>
internal sealed class DoorKeyWorld : IDisposable
{
    public static readonly Vector3i Spot = new(100, 200, 100);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_doorkey_" + Guid.NewGuid().ToString("N"));

    public DoorKeyWorld() => Start();

    public GameContent Content { get; } = TestContent.Shared;

    public RecordingTransport Transport { get; private set; } = null!;

    public SqliteWorldRepository Repo { get; private set; } = null!;

    public SvGameServer Server { get; private set; } = null!;

    public SaveGamePaths Paths => new(_root, "doorkey");

    private void Start()
    {
        Repo = new SqliteWorldRepository(Paths);
        Transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = "doorkey",
            Seed = 1,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
        };
        Server = new SvGameServer(config, Content, Transport, Repo);
        Server.Start();
    }

    /// <summary>Stops the server and opens the same save again; <paramref name="between"/> runs on the closed save.</summary>
    public void Restart(Action? between = null)
    {
        Repo.Flush();
        Repo.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        between?.Invoke();
        Start();
    }

    public PlayerSession Join(string name)
    {
        var p = Server.AddLocalPlayer(name);
        p.State.Position = new Vector3f(Spot.X + 0.5f, Spot.Y, Spot.Z + 1.5f);
        return p;
    }

    /// <summary>Puts an item into the player's hand (quick slot 0).</summary>
    public static void Hold(PlayerSession p, string? item, int count = 1)
    {
        p.State.SelectedHotbarSlot = 0;
        p.State.Inventory.SetSlot(0, item is null ? null : new ItemStack(item, count));
    }

    public static string Held(PlayerSession p) => p.State.Inventory.Slots[0]?.Item ?? string.Empty;

    /// <summary>The player hangs a door in the cell and gets back its id.</summary>
    public int Hang(PlayerSession p, Vector3i cell, string item = "door_wood")
    {
        Hold(p, item);
        Server.PlaceBlock(p.State.PlayerId, cell.X, cell.Y, cell.Z, item);
        return Server.DoorSnapshots.Single(d => d.Pos.ToBlock() == cell).Id;
    }

    /// <summary>Hangs a door and links a key to it: the key is in the player's hand afterwards.</summary>
    public int HangLinked(PlayerSession p, Vector3i cell, string name = "Home", string item = "door_wood")
    {
        int id = Hang(p, cell, item);
        Hold(p, DoorKeys.Item);
        Server.LinkDoorKeyForTest(p, id, name);
        Assert.NotEqual(0u, DoorKeys.LockOf(Held(p)));
        return id;
    }

    public SvGameServer.ServerDoor Door(int id) => Server.DoorForTest(id);

    /// <summary>What the last refusal to the player said since <paramref name="act"/> began, or null.</summary>
    public string? Refusal(PlayerSession p, Action act)
    {
        int before = Transport.To<ActionRejected>(p).Count;
        act();
        return Transport.To<ActionRejected>(p).Skip(before).LastOrDefault()?.Reason;
    }

    public string? Press(PlayerSession p, int id) => Refusal(p, () => Server.InteractDoorForTest(p, id));

    public string? Link(PlayerSession p, int id, string name = "Home") => Refusal(p, () => Server.LinkDoorKeyForTest(p, id, name));

    public string? Mine(PlayerSession p, Vector3i cell) => Refusal(p, () => Server.MineBlockOnce(p.State.PlayerId, cell.X, cell.Y, cell.Z));

    public void Ally(PlayerSession a, PlayerSession b)
    {
        Server.RequestAlliance(a.State.PlayerId, b.State.PlayerId);
        Server.RespondAlliance(b.State.PlayerId, a.State.PlayerId, accept: true);
        Assert.True(Server.AreAllied(a.State.PlayerId, b.State.PlayerId));
    }

    public void FoundBase(PlayerSession owner, Vector3i core)
    {
        Server.PlaceBaseForTest(owner, core);
        Server.World.SetBlock(core, Content.GetBlock("base_core")!.NumericId);
    }

    public void Dispose()
    {
        Repo.Dispose();
        Transport.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // best-effort temp cleanup
        }
    }
}
