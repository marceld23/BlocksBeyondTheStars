// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #3088 — THE interact pick (<see cref="InteractResolver"/>): one answer for what E does and what the HUD's prompt says.
/// Justus' reports (2026-11-01): his ship's mission board read "E: Workshop" (the 3 m station fallback), and in his base the
/// HUD promised "Talk to Vhaerk (E)" while E swung the door beside him. Aimed beats nearby; within each tier E's old order.
/// </summary>
public sealed class InteractResolverTests
{
    [Fact]
    public void NothingAround_IsNothing()
    {
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(new InteractFacts()));
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(null!));
    }

    [Fact]
    public void AnAimedMissionBoard_BeatsTheWorkshopThreeMetresOff()
    {
        var f = new InteractFacts { NearStation = "workshop" };
        Assert.Equal(InteractKind.NearStation, InteractResolver.Resolve(f));

        f.MissionBoard = true; // the board in the cabin, under the crosshair
        Assert.Equal(InteractKind.MissionBoard, InteractResolver.Resolve(f));
    }

    [Fact]
    public void ThePersonLookedAt_BeatsTheDoorBesideThem_AndTheDoorBeatsAMereNeighbour()
    {
        var f = new InteractFacts { NearDoor = true, TalkNear = true };
        Assert.Equal(InteractKind.NearDoor, InteractResolver.Resolve(f)); // the old order: a door before talking

        f.AimedNpc = true;
        Assert.Equal(InteractKind.AimedTalk, InteractResolver.Resolve(f));

        f.AimedNpcTrades = true;
        Assert.Equal(InteractKind.AimedTrade, InteractResolver.Resolve(f));
    }

    [Fact]
    public void ACrate_IsOpenedOnlyWhenAimedAt()
    {
        var f = new InteractFacts { TalkNear = true };
        Assert.Equal(InteractKind.Talk, InteractResolver.Resolve(f)); // a crate a few metres off is no E target

        f.Crate = true;
        Assert.Equal(InteractKind.Crate, InteractResolver.Resolve(f));
    }

    /// <summary>#4565: the pad has no loot button — its use button loots a container in reach when nothing else is there.</summary>
    [Fact]
    public void Looting_IsTheLastPick_AndEverythingElseComesFirst()
    {
        var f = new InteractFacts { LootNear = true };
        Assert.Equal(InteractKind.Loot, InteractResolver.Resolve(f));

        f.TalkNear = true;
        Assert.Equal(InteractKind.Talk, InteractResolver.Resolve(f));
        f.TalkNear = false;
        f.NearDoor = true;
        Assert.Equal(InteractKind.NearDoor, InteractResolver.Resolve(f));

        f.Clear();
        Assert.False(f.LootNear);
    }

    [Fact]
    public void TheAimedTier_KeepsTheOrderEAlwaysHad()
    {
        var f = new InteractFacts
        {
            OwnBeacon = true,
            OwnBase = true,
            BasePad = true,
            StationCore = true,
            Crate = true,
            CrystalDevice = true,
            BioLab = true,
            SpawnBed = true,
            Seat = true,
            MissionBoard = true,
            LookedStation = "cockpit",
            AimedDoor = true,
        };
        var order = new[]
        {
            InteractKind.OwnBeacon, InteractKind.OwnBase, InteractKind.BasePad, InteractKind.StationCore, InteractKind.Crate,
            InteractKind.CrystalDevice, InteractKind.BioLab, InteractKind.SpawnBed, InteractKind.Seat, InteractKind.MissionBoard,
            InteractKind.LookedStation, InteractKind.AimedDoor,
        };
        foreach (var expected in order)
        {
            Assert.Equal(expected, InteractResolver.Resolve(f));
            Assert.True(InteractResolver.IsAimed(expected));
            Clear(f, expected);
        }

        Assert.Equal(InteractKind.None, InteractResolver.Resolve(f));
    }

    [Fact]
    public void TheNearbyTier_KeepsTheOrderEAlwaysHad_AndEveryAimedThingBeatsIt()
    {
        var f = new InteractFacts
        {
            OnLift = true,
            BeamPad = true,
            NearDoor = true,
            DataCube = true,
            Factory = true,
            NetFragment = true,
            NearStation = "medbay",
            Vendor = true,
            TalkNear = true,
        };
        var order = new[]
        {
            InteractKind.LiftRide, InteractKind.BeamPad, InteractKind.NearDoor, InteractKind.DataCube, InteractKind.Factory,
            InteractKind.NetFragment, InteractKind.NearStation, InteractKind.Trade, InteractKind.Talk,
        };
        foreach (var expected in order)
        {
            Assert.Equal(expected, InteractResolver.Resolve(f));
            Assert.False(InteractResolver.IsAimed(expected));

            f.Seat = true; // any aimed thing beats every nearby one
            Assert.Equal(InteractKind.Seat, InteractResolver.Resolve(f));
            f.Seat = false;
            Clear(f, expected);
        }
    }

    [Fact]
    public void TheWorldLabelledTargets_AndThePeople_AreNamed()
    {
        Assert.True(InteractResolver.HasWorldLabel(InteractKind.NearDoor));
        Assert.True(InteractResolver.HasWorldLabel(InteractKind.AimedDoor));
        Assert.True(InteractResolver.HasWorldLabel(InteractKind.DataCube));
        Assert.False(InteractResolver.HasWorldLabel(InteractKind.MissionBoard));
        Assert.True(InteractResolver.IsPerson(InteractKind.AimedTalk));
        Assert.True(InteractResolver.IsPerson(InteractKind.Trade));
        Assert.False(InteractResolver.IsPerson(InteractKind.NearStation));
    }

    /// <summary>#3474 (Lyxette: "E conflicts: sit down vs. talk to the person"): aboard a train, someone under the crosshair
    /// beats the wagon seat in reach — and the seat in reach alone shows the plain "sit down" prompt.</summary>
    [Fact]
    public void AboardATrain_ThePassengerUnderTheCrosshair_BeatsTheSeatInReach()
    {
        var f = new InteractFacts { AimedNpc = true, Seat = true };
        var kind = InteractResolver.Resolve(f);
        Assert.Equal(InteractKind.AimedTalk, kind);
        Assert.True(InteractResolver.IsAimedAtSomeone(kind));
        Assert.True(InteractResolver.IsAimedAtSomeone(InteractKind.AimedCompanion));
        Assert.False(InteractResolver.IsAimedAtSomeone(InteractKind.Seat));
        Assert.False(InteractResolver.IsAimedAtSomeone(InteractKind.Talk)); // a mere neighbour does not block the seat
        Assert.Equal(InteractKind.Seat, InteractResolver.Resolve(new InteractFacts { Seat = true }));
    }

    /// <summary>#3171 (Lyxette: "standing on it I can't start anything"): on a lift platform E chooses the floor — before a
    /// door or a trader beside it, but a device under the crosshair (a stop on the landing) still wins.</summary>
    [Fact]
    public void OnALiftPlatform_EChoosesTheFloor_UnlessADeviceIsAimedAt()
    {
        var f = new InteractFacts { OnLift = true, NearDoor = true, Vendor = true };
        Assert.Equal(InteractKind.LiftRide, InteractResolver.Resolve(f));
        Assert.False(InteractResolver.IsAimed(InteractKind.LiftRide));
        Assert.False(InteractResolver.HasWorldLabel(InteractKind.LiftRide)); // the HUD names it ("E: Choose a floor")

        f.CrystalDevice = true;
        Assert.Equal(InteractKind.CrystalDevice, InteractResolver.Resolve(f));
    }

    [Fact]
    public void Clear_ForgetsEveryFact()
    {
        var f = new InteractFacts { AimedNpc = true, Crate = true, NearStation = "cargo", LookedStation = "cockpit", TalkNear = true, OnLift = true, AimedPoster = true };
        f.Clear();
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(f));
    }

    /// <summary>#4143: a poster hangs ON something — a door, a rune stone, a station block, a person standing in front. Each of
    /// those keeps its E; the poster is taken down only when nothing else under the crosshair answers. It is still an aimed
    /// thing, so it beats what merely stands near.</summary>
    [Fact]
    public void APoster_IsTakenDown_OnlyWhenNothingElseUnderTheCrosshairAnswers()
    {
        var f = new InteractFacts { AimedPoster = true, TalkNear = true, NearDoor = true };
        Assert.Equal(InteractKind.TakeDownPoster, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(InteractKind.TakeDownPoster));
        Assert.False(InteractResolver.HasWorldLabel(InteractKind.TakeDownPoster)); // the HUD names it
        Assert.False(InteractResolver.IsPerson(InteractKind.TakeDownPoster));

        f.UsableBlock = true;
        Assert.Equal(InteractKind.UseBlock, InteractResolver.Resolve(f));
        f.UsableBlock = false;
        f.AimedDoor = true;
        Assert.Equal(InteractKind.AimedDoor, InteractResolver.Resolve(f));
        f.AimedDoor = false;
        f.LookedStation = "workshop";
        Assert.Equal(InteractKind.LookedStation, InteractResolver.Resolve(f));
        f.LookedStation = string.Empty;
        f.AimedNpc = true;
        Assert.Equal(InteractKind.AimedTalk, InteractResolver.Resolve(f));
    }

    /// <summary>#4215: the tuning console is an aimed thing after the parcel station — a crate or a machine under the same
    /// crosshair is impossible (one cell), but the order stays E's; it beats every nearby thing.</summary>
    [Fact]
    public void TheTuningConsole_IsOfTheAimedTier_AndBeatsWhatStandsNear()
    {
        var f = new InteractFacts { TuningConsole = true, TalkNear = true, NearStation = "workshop" };
        Assert.Equal(InteractKind.TuningConsole, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(InteractKind.TuningConsole));
        Assert.False(InteractResolver.HasWorldLabel(InteractKind.TuningConsole)); // the HUD names it
        Assert.False(InteractResolver.IsPerson(InteractKind.TuningConsole));

        f.ParcelStation = true;
        Assert.Equal(InteractKind.ParcelStation, InteractResolver.Resolve(f));
        f.ParcelStation = false;
        f.AimedNpc = true;
        Assert.Equal(InteractKind.AimedTalk, InteractResolver.Resolve(f));

        f.Clear();
        Assert.False(f.TuningConsole);
    }

    /// <summary>#4143, #4194–#4198, #4249: new kinds are appended — every older value keeps its number.</summary>
    [Fact]
    public void TakeDownPoster_IsAppended_SoNoStoredValueMoves()
    {
        Assert.Equal((int)InteractKind.GiveCompanion + 1, (int)InteractKind.TakeDownPoster);
        Assert.Equal((int)InteractKind.TakeDownPoster + 1, (int)InteractKind.TradeMachine);
        Assert.Equal((int)InteractKind.TradeMachine + 1, (int)InteractKind.ArcadeMachine);
        Assert.Equal((int)InteractKind.ArcadeMachine + 1, (int)InteractKind.ParcelStation);
        Assert.Equal((int)InteractKind.ParcelStation + 1, (int)InteractKind.TuningConsole); // #4215
        Assert.Equal((int)InteractKind.TuningConsole + 1, (int)InteractKind.AimedSign); // #4249
        Assert.Equal((int)InteractKind.AimedSign + 1, (int)InteractKind.VehicleWorkshop); // #4260
        Assert.Equal((int)InteractKind.VehicleWorkshop + 1, (int)InteractKind.AimedScreen); // #4337
        Assert.Equal((int)InteractKind.AimedScreen + 1, (int)InteractKind.AimedItemFrame); // #4338
        Assert.Equal((int)InteractKind.AimedItemFrame + 1, (int)InteractKind.Wardrobe); // #4340
        Assert.Equal((int)InteractKind.Wardrobe + 1, (int)InteractKind.Toilet); // #4340
        Assert.Equal((int)InteractKind.Toilet + 1, (int)InteractKind.Loot); // #4565
        Assert.Equal((int)InteractKind.Loot + 1, (int)InteractKind.AimedPinboard); // #4585
        Assert.Equal((int)InteractKind.AimedPinboard + 1, (int)InteractKind.HoloComputer); // #4583
        Assert.Equal((int)InteractKind.HoloComputer + 1, (int)InteractKind.LightSwitch); // #4587
        Assert.Equal((int)InteractKind.LightSwitch + 1, (int)InteractKind.PointedLamp); // #4745
        Assert.Equal(InteractKind.PointedLamp, Enum.GetValues(typeof(InteractKind)).Cast<InteractKind>().Max());
    }

    /// <summary>#4743: the aim ray runs through doors. A shut door, or one the key in the hand is for, goes before the crate, the bed
    /// or the lamp behind it; an open one leaves E to them.</summary>
    [Fact]
    public void ADoorThatGoesFirst_BeatsWhatStandsBehindIt()
    {
        foreach (var behind in new System.Action<InteractFacts>[] { f => f.Crate = true, f => f.SpawnBed = true, f => f.Seat = true, f => f.LightSwitch = true, f => f.PointedLamp = true, f => f.LookedStation = "workshop" })
        {
            var f = new InteractFacts { AimedDoor = true, DoorFirst = true };
            behind(f);
            Assert.Equal(InteractKind.AimedDoor, InteractResolver.Resolve(f));
            f.DoorFirst = false;
            Assert.NotEqual(InteractKind.AimedDoor, InteractResolver.Resolve(f));
        }

        var person = new InteractFacts { AimedDoor = true, DoorFirst = true, AimedNpc = true };
        Assert.Equal(InteractKind.AimedTalk, InteractResolver.Resolve(person)); // in front of the door; one behind it is no fact
        person.Clear();
        Assert.False(person.DoorFirst);
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(new InteractFacts { DoorFirst = true }));
    }

    /// <summary>#4745: while lamps are pointed out, E on a lamp is for its switch, also where the lamp hangs on something that
    /// takes E itself; a person under the crosshair still goes first.</summary>
    [Fact]
    public void ThePointedLamp_BeatsEveryAimedBlock_ButNotAPerson()
    {
        var f = new InteractFacts { PointedLamp = true, UsableBlock = true, LightSwitch = true, AimedDoor = true, TalkNear = true, NearStation = "workshop" };
        Assert.Equal(InteractKind.PointedLamp, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(InteractKind.PointedLamp));
        Assert.False(InteractResolver.IsPerson(InteractKind.PointedLamp));
        f.AimedNpc = true;
        Assert.Equal(InteractKind.AimedTalk, InteractResolver.Resolve(f));
        f.Clear();
        Assert.False(f.PointedLamp);
    }

    /// <summary>#4340: the wardrobe (opens the outfit screen) and the toilet (flushes) are aimed things — E on the block under
    /// the crosshair, ahead of everything that only stands near; the HUD names them, and Clear resets both.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheWardrobeAndTheToilet_AreAimed_AndBeatWhatStandsNear(bool wardrobe)
    {
        var kind = wardrobe ? InteractKind.Wardrobe : InteractKind.Toilet;
        var f = new InteractFacts { Wardrobe = wardrobe, Toilet = !wardrobe, TalkNear = true, NearStation = "workshop" };

        Assert.Equal(kind, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(kind));
        Assert.False(InteractResolver.IsPerson(kind));

        f.AimedNpc = true; // a person under the crosshair goes first, as for every aimed block
        Assert.Equal(InteractKind.AimedTalk, InteractResolver.Resolve(f));

        f.Clear();
        Assert.False(f.Wardrobe || f.Toilet);
    }

    /// <summary>#4583, #4587: the holo computer and the light switch are aimed things too. The computer is a "usable" block for
    /// the server; its own kind goes first, so the prompt can name the display.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheHoloComputerAndTheLightSwitch_AreAimed_AndBeatWhatStandsNear(bool computer)
    {
        var kind = computer ? InteractKind.HoloComputer : InteractKind.LightSwitch;
        var f = new InteractFacts
        {
            HoloComputer = computer,
            LightSwitch = !computer,
            UsableBlock = computer,
            AimedPoster = true,
            TalkNear = true,
            NearDoor = true,
        };

        Assert.Equal(kind, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(kind));
        Assert.False(InteractResolver.HasWorldLabel(kind));

        f.Clear();
        Assert.False(f.HoloComputer || f.LightSwitch);
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(f));
    }

    private static void Clear(InteractFacts f, InteractKind kind)
    {
        switch (kind)
        {
            case InteractKind.OwnBeacon: f.OwnBeacon = false; break;
            case InteractKind.OwnBase: f.OwnBase = false; break;
            case InteractKind.BasePad: f.BasePad = false; break;
            case InteractKind.StationCore: f.StationCore = false; break;
            case InteractKind.Crate: f.Crate = false; break;
            case InteractKind.CrystalDevice: f.CrystalDevice = false; break;
            case InteractKind.BioLab: f.BioLab = false; break;
            case InteractKind.SpawnBed: f.SpawnBed = false; break;
            case InteractKind.Seat: f.Seat = false; break;
            case InteractKind.MissionBoard: f.MissionBoard = false; break;
            case InteractKind.LookedStation: f.LookedStation = string.Empty; break;
            case InteractKind.AimedDoor: f.AimedDoor = false; break;
            case InteractKind.BeamPad: f.BeamPad = false; break;
            case InteractKind.NearDoor: f.NearDoor = false; break;
            case InteractKind.DataCube: f.DataCube = false; break;
            case InteractKind.Factory: f.Factory = false; break;
            case InteractKind.NetFragment: f.NetFragment = false; break;
            case InteractKind.NearStation: f.NearStation = string.Empty; break;
            case InteractKind.Trade: f.Vendor = false; break;
            case InteractKind.Talk: f.TalkNear = false; break;
            case InteractKind.LiftRide: f.OnLift = false; break;
        }
    }
}
