// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4620: what E does at a hand door with the item in the hand, what the door and its key are called.</summary>
public sealed class DoorLockStateTests
{
    private const string Me = "Me";
    private static readonly string Key = DoorKeys.KeyFor(42);

    private static NetDoor Door(int id, float x = 0.5f, float z = 0.5f, bool axisX = true, float y = 10f)
        => new() { Id = id, Kind = "wood", X = x, Y = y, Z = z, AxisX = axisX, Width = 1f };

    private static NetDoorLock Lock(int door, string owner = Me, uint id = 0, string name = "", bool locked = false)
        => new() { DoorId = door, Owner = owner, LockId = id, Name = name, Locked = locked };

    private static DoorLockState State(params NetDoorLock[] locks)
    {
        var state = new DoorLockState();
        state.Apply(new DoorList { Doors = locks.Select(l => Door(l.DoorId, l.DoorId * 3)).ToArray(), Locks = locks });
        return state;
    }

    [Theory]
    [InlineData("", DoorUse.Swing)]
    [InlineData("door_key", DoorUse.LinkKey)]
    [InlineData("stone", DoorUse.Swing)]
    public void AnOwnDoorWithoutALock(string held, DoorUse use) => Assert.Equal(use, State(Lock(1)).UseFor(1, 0, held, Me));

    [Fact]
    public void ABlank_LinksOnlyToTheOwnDoor_OrToOneNobodyOwns()
    {
        Assert.Equal(DoorUse.Swing, State(Lock(1, "Other")).UseFor(1, 0, "door_key", Me));
        Assert.Equal(DoorUse.LinkKey, State(Lock(1, string.Empty)).UseFor(1, 0, "door_key", Me)); // the server decides that one
        Assert.Equal(DoorUse.Swing, State(Lock(1)).UseFor(2, 0, "door_key", Me)); // a village's door, a ship's door
        Assert.Equal(DoorUse.SpareKey, State(Lock(1, id: 42, name: "Den", locked: true)).UseFor(1, 0, "door_key", Me));
        Assert.Equal(DoorUse.NeedsKey, State(Lock(1, "Other", 42, "Den", true)).UseFor(1, 0, "door_key", Me));
    }

    [Fact]
    public void TheKey_TurnsTheLock_AndTheCableWins()
    {
        var open = State(Lock(1, "Other", 42, "Den"));
        var shut = State(Lock(1, "Other", 42, "Den", true));
        Assert.Equal(DoorUse.Lock, open.UseFor(1, 0, Key, Me));
        Assert.Equal(DoorUse.Unlock, shut.UseFor(1, 0, Key, Me));
        Assert.Equal(DoorUse.CableDecides, shut.UseFor(1, 1, Key, Me));
        Assert.Equal(DoorUse.Swing, open.UseFor(1, 0, DoorKeys.KeyFor(43), Me));
        Assert.Equal(DoorUse.NeedsKey, shut.UseFor(1, 0, DoorKeys.KeyFor(43), Me));
        Assert.Equal(DoorUse.Swing, shut.UseFor(1, 2, string.Empty, Me)); // held open: the server says why nothing moves
    }

    /// <summary>#4743: a door that opens by itself is an E target only for a blank that fits or its key; otherwise the press stays
    /// free, and the door speaks up only when it does not let the player through.</summary>
    [Fact]
    public void AnAutomaticDoor_TakesThePressOnlyWithSomethingForItsLock()
    {
        var fresh = State(Lock(1));
        var shut = State(Lock(1, "Other", 42, "Den", true));
        var open = State(Lock(1, "Other", 42, "Den"));
        bool Works(DoorLockState s, string held, int mode = 0) => DoorLockState.WorksAutomaticDoor(s.UseFor(1, mode, held, Me));
        Assert.True(Works(fresh, DoorKeys.Item));
        Assert.True(Works(shut, Key));
        Assert.True(Works(open, Key));
        Assert.True(Works(shut, Key, mode: 1)); // the cable's own answer
        Assert.False(Works(fresh, "stone"));
        Assert.False(Works(open, DoorKeys.Item)); // somebody else's
        Assert.False(Works(shut, string.Empty));
        Assert.False(DoorLockState.WorksAutomaticDoor(fresh.UseFor(2, 0, DoorKeys.Item, Me))); // a village's door

        Assert.True(DoorLockState.GoesFirst(DoorUse.Swing, open: false)); // nobody reaches through a shut door
        Assert.True(DoorLockState.GoesFirst(DoorUse.LinkKey, open: true)); // it opened by itself for whoever holds the blank
        Assert.False(DoorLockState.GoesFirst(DoorUse.Swing, open: true));

        Assert.True(shut.ExplainsItself(1, 0, string.Empty, Me));
        Assert.True(fresh.ExplainsItself(2, 0, DoorKeys.Item, Me));
        Assert.False(shut.ExplainsItself(1, 0, Key, Me)); // there the press has a line of its own
        Assert.False(open.ExplainsItself(1, 0, string.Empty, Me));
        Assert.False(fresh.ExplainsItself(2, 0, "stone", Me));
    }

    [Fact]
    public void TheLine_NamesTheOwnerOfALockedDoor_AndSaysWhichDoorOpensByItself()
    {
        var theirs = State(Lock(1, "Other", 42, "Den", true));
        var mine = State(Lock(1, Me, 42, "Den", true));
        Assert.Equal("ui.door_key.hint_locked_by", theirs.LineKey(1, 0, string.Empty, Me, handDoor: false, open: false));
        Assert.Equal("ui.door_key.hint_locked_by", theirs.LineKey(1, 0, string.Empty, Me, handDoor: true, open: false));
        Assert.Equal("ui.door_key.hint_locked", mine.LineKey(1, 0, string.Empty, Me, handDoor: false, open: false));
        Assert.Equal("ui.door_key.hint_unlock", mine.LineKey(1, 0, Key, Me, handDoor: false, open: false));
        Assert.Equal("ui.door_key.hint_link", State(Lock(1)).LineKey(1, 0, DoorKeys.Item, Me, handDoor: false, open: true));
        Assert.Equal("ui.door.opens_itself", mine.LineKey(1, 1, string.Empty, Me, handDoor: false, open: false));
        Assert.Equal("srv.door_key.opens_itself", mine.LineKey(2, 0, DoorKeys.Item, Me, handDoor: false, open: false));
        Assert.Equal("ui.door.hint_close", mine.LineKey(2, 0, DoorKeys.Item, Me, handDoor: true, open: true));
        foreach (string language in new[] { "en", "de" })
        {
            string text = Localization(language).Get("ui.door_key.hint_locked_by");
            Assert.Contains("{owner}", text, StringComparison.Ordinal);
            Assert.Contains("{name}", text, StringComparison.Ordinal);
            Assert.True(Localization(language).Has("ui.door.opens_itself") && Localization(language).Has("srv.door_key.opens_itself"));
        }
    }

    [Fact]
    public void ADoubleDoor_HasOnePlateInItsMiddle_AndOtherDoorsKeepTheirOwn()
    {
        var state = new DoorLockState();
        state.Apply(new DoorList
        {
            Doors = new[] { Door(1, 0.5f), Door(2, 1.5f), Door(3, 2.5f), Door(4, 0.5f, 7.5f, axisX: false), Door(5, 9.5f) },
            Locks = new[] { Lock(1, id: 7, name: "Gate"), Lock(2, id: 7, name: "Gate"), Lock(3, id: 8, name: "Side"), Lock(4, id: 7, name: "Gate"), Lock(5) },
        });
        Assert.Equal(new[] { ("Gate", 1f, 0.5f), ("Side", 2.5f, 0.5f), ("Gate", 0.5f, 7.5f) }, state.Plates.Select(p => (p.Name, p.X, p.Z)));

        state.ForgetDoors();
        Assert.Empty(state.Plates);
        Assert.Null(state.Of(1));
    }

    [Fact]
    public void AKey_IsCalledAfterItsDoor_AndTheNamesOutliveAWorldChange()
    {
        var state = new DoorLockState();
        state.Apply(new DoorLockNames { Ids = new uint[] { 42, 0 }, Names = new[] { "Den", "nothing" } });
        state.ForgetDoors();
        var de = Localization("de");
        Assert.Equal("Den-Schlüssel", ItemNames.Display(de, Key, null, null, state.NameOf));
        Assert.Equal("Türschlüssel", ItemNames.Display(de, DoorKeys.KeyFor(43), null, null, state.NameOf));
        Assert.Equal("Schlüsselrohling", ItemNames.Display(de, DoorKeys.Item, null, null, state.NameOf));
        state.Reset();
        Assert.Null(state.NameOf(42));
    }

    [Fact]
    public void EveryUse_HasALineInBothLanguages()
    {
        foreach (string language in new[] { "en", "de" })
        {
            var loc = Localization(language);
            foreach (DoorUse use in Enum.GetValues<DoorUse>())
            {
                string text = loc.Get(DoorLockState.HintKey(use, open: false));
                Assert.DoesNotContain("[", text);
                Assert.Equal(use is not (DoorUse.NeedsKey or DoorUse.CableDecides), text.Contains("{key}", StringComparison.Ordinal));
                Assert.Equal(use == DoorUse.NeedsKey, text.Contains("{name}", StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void OverTheWire_AClientLinksLocksAndReadsTheName()
    {
        using var h = new ClientServerHarness(Content, c =>
        {
            c.PlaceStarterShip = false;
            c.PlaceSettlements = false;
        });
        h.Join("Tester");
        string me = h.JoinAccepted!.PlayerId;
        var state = h.Server.Sessions.Values.Single(s => s.State.PlayerId == me).State;
        state.Position = new Vector3f(0.5f, 200f, 1.5f);
        state.SelectedHotbarSlot = 0;
        state.Inventory.SetSlot(0, new ItemStack("door_wood", 1));
        h.Server.PlaceBlock(me, 0, 200, 0, "door_wood");
        var locks = h.Client.DoorLocks;
        int door = h.Server.DoorSnapshots.Single(d => d.Kind == "wood").Id;
        Assert.True(h.PumpUntil(() => locks.Of(door) != null));

        state.Inventory.SetSlot(0, new ItemStack(DoorKeys.Item, 1));
        Assert.Equal(DoorUse.LinkKey, locks.UseFor(door, 0, DoorKeys.Item, me));
        h.Client.SendLinkDoorKey(door, "Den");
        Assert.True(h.PumpUntil(() => locks.Plates.Count == 1));
        Assert.Equal("Den", locks.Plates[0].Name);
        string key = state.Inventory.Slots[0]!.Item;
        Assert.Equal("Den", locks.NameOf(DoorKeys.LockOf(key)));
        Assert.Equal(DoorUse.Lock, locks.UseFor(door, 0, key, me));

        h.Client.SendDoorInteract(door);
        Assert.True(h.PumpUntil(() => locks.Of(door)!.Locked));
        Assert.Equal(DoorUse.Unlock, locks.UseFor(door, 0, key, me));
        Assert.Equal(DoorUse.NeedsKey, locks.UseFor(door, 0, string.Empty, me));
    }

    /// <summary>The Unity half, which no test can compile: E goes through the key's rules, and a linked key keeps its icon.</summary>
    [Fact]
    public void TheUnityScripts_UseTheseRules()
    {
        string Script(string file) => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));
        Assert.Contains("Locks.Use(_aim.Door)", ClientTestPaths.PlayerControllerSources());
        Assert.Contains("Locks.HintFor(near, d.Open)", Script("DoorView.cs"));
        Assert.Contains("Locks.TakesPress(", ClientTestPaths.PlayerControllerSources()); // #4743: an automatic door leaves E alone otherwise
        Assert.Contains("Locks.GoesFirst(", ClientTestPaths.PlayerControllerSources());
        Assert.Contains("AddComponent<DoorKeyDialog>()", Script("WorldRig.cs"));
        Assert.Contains("DoorKeys.IsKey(key)", Script("IconResolver.cs"));
    }

    private static readonly GameContent Content = TestContent.Shared;

    private static Localizer Localization(string language) => Content.CreateLocalizer(language == "de" ? GameLocale.German : GameLocale.English);
}
