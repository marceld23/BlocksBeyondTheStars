// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4782 and #4784 — a day with a ship that has an open cockpit (the shipped Star Dart): it lands anywhere, its pilot
/// stands between the seat and the helm, breathes while flying, stands up and sits down, steps off for a spacewalk and
/// back, changes ships, crashes and starts over. What does not fit one seat is refused with its own words.
/// </summary>
public sealed class OpenCockpitFlightTests
{
    private const string Pilot = "Ada";

    private static IncidentTestWorld World(string name, Action<ServerConfig>? more = null) => new(name, c =>
    {
        c.PlaceStarterShip = true;
        c.Rules.SpaceCombat = SpaceCombatMode.PvE;
        more?.Invoke(c);
    });

    /// <summary>A pilot on a pad with the Star Dart as the active ship.</summary>
    private static PlayerSession Parked(IncidentTestWorld w)
    {
        var s = w.OnFoot(Pilot);
        s.State.AboardShip = true;
        StarDart.Fly(w.Server, s);
        return s;
    }

    private static void AssertStandsInTheCockpit(IncidentTestWorld w, PlayerSession s)
    {
        var place = StarDart.PlaceIn(w.Server, Pilot);
        Assert.Equal(place, s.State.Position);
        Assert.True(s.State.AboardShip);
        AssertStaysThere(w, s, place);
    }

    /// <summary>A few seconds pass: no rescue moves the pilot, no liquid or hull gets at them.</summary>
    private static void AssertStaysThere(IncidentTestWorld w, PlayerSession s, Vector3f place)
    {
        Assert.False(w.Server.SealedInHullForTest(place));
        Assert.False(w.Server.IsEntombedForTest(place));
        w.Transport.Sent.Clear();
        w.Server.RunVoidRescueForTest();
        for (int i = 0; i < 40; i++)
        {
            w.Server.Tick(0.1);
        }

        Assert.DoesNotContain(w.Transport.Messages().OfType<RespawnNotice>(), _ => true);
        Assert.Equal(place, s.State.Position);
        Assert.Equal(100f, s.State.Health);
        Assert.True(s.State.AboardShip);
        Assert.True(s.State.Oxygen >= 99f, $"oxygen {s.State.Oxygen}");
    }

    [Fact]
    public void OnThePad_ThePilotStandsBetweenSeatAndHelm_InAnotherShipToo_AndAfterARespawn()
    {
        using var w = World("dart_pad");
        var s = Parked(w);
        AssertStandsInTheCockpit(w, s); // the change of ships put the pilot there
        Assert.Equal(StarDart.PlaceIn(w.Server, Pilot), w.Server.HealTank);

        s.State.Position = new Vector3f(s.State.Position.X + 40f, s.State.Position.Y + 3f, s.State.Position.Z);
        s.State.AboardShip = false;
        w.Server.KillPlayerForTest(s, "test");
        w.Server.Tick(0.1);
        Assert.Equal(100f, s.State.Health);
        AssertStandsInTheCockpit(w, s);

        // Back into the first ship: its place is the one it always had.
        string dart = s.ActiveShipId;
        Assert.True(w.Server.SwitchShip(s.Ships.Keys.First(k => k != dart)));
        Assert.NotEqual(StarDart.Key, StarDart.ShipOf(s).ShipType);
        AssertStaysThere(w, s, w.Server.HealTank);
    }

    [Theory]
    [InlineData("ocean", 8, WorldDescription.TownLifeGeneration)] // seabed pads, five blocks under water
    [InlineData("ashen_ocean", 1, WorldDescription.LavaPadsGeneration)]
    [InlineData("crystal", 3, 0)] // no air at all
    public void OnWater_OnLava_AndWithoutAir_TheCockpitIsASafePlace(string planet, int seed, int generation)
    {
        using var w = World("dart_" + planet, c =>
        {
            c.StartPlanet = planet;
            c.Seed = seed;
            c.World.TerrainGeneration = generation == 0 ? c.World.TerrainGeneration : generation;
        });
        var s = w.OnFoot(Pilot);
        s.State.AboardShip = true;
        int pads = w.Server.LandingPadCenters.Count;
        int pad = Enumerable.Range(0, pads).Cast<int?>().FirstOrDefault(i => planet switch
        {
            "ocean" => w.Server.LandingPadInfoForTest(i!.Value).Wet,
            "ashen_ocean" => w.Server.LandingPadLavaForTest(i!.Value) is { Molten: true } or { LavaIslet: true },
            _ => true,
        }) ?? -1;
        Assert.True(pad >= 0, $"{planet} is expected to have such a pad");

        StarDart.Fly(w.Server, s);
        w.Fly(s);
        Assert.True(w.Server.InSpace(Pilot));
        w.Server.LandOnCurrentBodyForTest(s, pad);
        Assert.False(w.Server.InSpace(Pilot));
        Assert.Equal(pad, w.Server.AssignedPadForTest(Pilot));
        AssertStandsInTheCockpit(w, s);
    }

    [Fact]
    public void AfterACrash_TheWreckStillHasSeatFloorAndPlace_AndCanBeRepaired()
    {
        using var w = World("dart_crash", c => c.Rules.KeepShipOnDeath = false);
        var s = Parked(w);
        w.Fly(s);
        var ship = StarDart.ShipOf(s);
        ship.Hull = 0.5f;
        ship.Shield = 0f;
        w.Server.SpawnSpaceHostileForTest(Pilot, EnemyCatalog.SpaceDrone, CombatEntityKind.Drone, new Vector3f(12f, 0f, 0f));
        for (int i = 0; i < 20 && w.Server.InSpace(Pilot); i++)
        {
            w.Server.Tick(0.1);
        }

        Assert.False(w.Server.InSpace(Pilot));
        Assert.True(ship.Downed);
        var hull = w.Server.BuildShipStructureForTest(Pilot);
        Assert.False(hull.Get(new Vector3i(1, 2, 8)).IsAir); // the seat
        Assert.False(hull.Get(new Vector3i(1, 1, 8)).IsAir); // the block under it
        Assert.False(hull.Get(new Vector3i(1, 1, 9)).IsAir); // the floor of the free cell
        Assert.False(hull.Get(new Vector3i(1, 2, 10)).IsAir); // the helm
        Assert.True(hull.Cells.Count < hull.Baseline.Count, "a crash still leaves holes to repair");
        AssertStandsInTheCockpit(w, s);

        s.State.InstantBuild = true;
        w.Server.RepairShipForTest(Pilot, new RepairShipIntent { Mode = "all" });
        Assert.False(ship.Downed);
        w.Fly(s);
        Assert.True(w.Server.InSpace(Pilot));
    }

    [Fact]
    public void TenMinutesInTheOpenSeat_KeepTheSuitFull()
    {
        using var w = World("dart_air", c => c.StartPlanet = "crystal");
        var s = Parked(w);
        w.Fly(s);
        s.State.Oxygen = 40f;
        w.Server.Tick(1.0);
        Assert.True(s.State.Oxygen > 40f, "the ship fills the tank in flight");
        for (int i = 0; i < 600; i++)
        {
            w.Server.Tick(1.0);
            Assert.True(i < 10 || s.State.Oxygen >= 99f, $"second {i}: oxygen {s.State.Oxygen}");
        }

        Assert.True(w.Server.InSpace(Pilot));
        Assert.Equal(100f, s.State.Health);
    }

    [Fact]
    public void StandingUp_SteppingOff_AndComingBack()
    {
        using var w = World("dart_walk");
        var s = Parked(w);
        w.Fly(s);
        w.Server.ShipMove(Pilot, 30f, 5f, -20f, 45f);

        // F: up on your feet, in the same place as after a landing, with the ship's air and the words for a seat.
        w.Transport.Sent.Clear();
        w.Server.EnterShipInterior(Pilot);
        Assert.True(w.Server.InShipInterior(Pilot));
        Assert.Equal("@srv.misc.stood_up", w.Transport.Messages().OfType<SpaceClosed>().Last().Reason);
        s.State.Oxygen = 50f;
        w.Server.Tick(0.5);
        Assert.True(s.State.Oxygen > 50f);
        AssertPlaceInSpace(w, s);

        // F again: at the helm, the ship where it was.
        w.Server.ExitShipToFlight(Pilot);
        Assert.True(w.Server.InSpace(Pilot));
        Assert.False(s.State.InEva);
        Assert.Equal(new Vector3f(30f, 5f, -20f), w.Server.ShipPoseForTest(Pilot));

        // Off the edge of the hull: a spacewalk, not a fall.
        w.Server.EnterShipInterior(Pilot);
        var place = StarDart.PlaceIn(w.Server, Pilot);
        s.State.Position = new Vector3f(place.X + 40f, place.Y, place.Z);
        w.Server.Tick(0.1);
        Assert.True(w.Server.InSpace(Pilot));
        Assert.True(s.State.InEva);
        float air = s.State.Oxygen;
        w.Server.Tick(2.0);
        Assert.True(s.State.Oxygen < air, "outside the ship the suit lives on its own tank");

        // Boarding from the spacewalk.
        w.Server.EnterShipInterior(Pilot);
        Assert.True(w.Server.InShipInterior(Pilot));
        Assert.False(s.State.InEva);
        AssertPlaceInSpace(w, s);
    }

    private static void AssertPlaceInSpace(IncidentTestWorld w, PlayerSession s)
    {
        Assert.Equal(StarDart.PlaceIn(w.Server, Pilot), s.State.Position);
        Assert.True(s.State.AboardShip);
        w.Server.RunVoidRescueForTest();
        w.Server.Tick(0.1);
        Assert.True(w.Server.InShipInterior(Pilot), "standing in the open cockpit is no step into the void");
        Assert.Equal(StarDart.PlaceIn(w.Server, Pilot), s.State.Position);
    }

    [Fact]
    public void OnTheWing_ThereIsNoShipAir_AndTheLineSaysSo()
    {
        using var w = World("dart_wing");
        var s = Parked(w);
        w.Fly(s);
        w.Server.EnterShipInterior(Pilot);
        w.Server.Tick(0.1);
        var hull = w.Server.BuildShipStructureForTest(Pilot);
        var wing = hull.Cells.Keys.Where(c => (c.X < 0 || c.X >= hull.Width) && hull.Get(new Vector3i(c.X, c.Y + 1, c.Z)).IsAir)
            .OrderByDescending(c => Math.Abs(c.X - 1)).First();
        var (origin, _) = w.Server.LandedShipBoundsForTest(Pilot);
        w.Transport.Sent.Clear();
        w.Server.MoveForTest(Pilot, origin.X + wing.X + 0.5f, origin.Y + wing.Y + 1f, origin.Z + wing.Z + 0.5f);
        for (int i = 0; i < 20; i++)
        {
            w.Server.Tick(0.1);
        }

        Assert.True(w.Server.InShipInterior(Pilot), "the wing is still the ship");
        Assert.False(s.State.AboardShip);
        Assert.Contains(w.Transport.Messages().OfType<ServerMessage>(), m => m.Text == "@srv.ship.open_outside");
        Assert.DoesNotContain(w.Transport.Messages().OfType<ServerMessage>(), m => m.Text == "@srv.ship.extension_unsealed");
    }

    [Fact]
    public void ChangingShips_InFlight_AndInsideTheHullInSpace_FindsAPlaceEachTime()
    {
        using var w = World("dart_change");
        var s = w.OnFoot(Pilot);
        s.State.AboardShip = true;
        string first = s.ActiveShipId;
        string dart = StarDart.Build(w.Server, s);

        w.Fly(s);
        Assert.True(w.Server.SwitchShip(dart));
        Assert.True(w.Server.InSpace(Pilot));
        w.Server.EnterShipInterior(Pilot);
        AssertPlaceInSpace(w, s);

        Assert.True(w.Server.SwitchShip(first)); // out of the open cockpit into a cabin …
        w.Server.Tick(0.1);
        Assert.True(w.Server.InShipInterior(Pilot));
        Assert.Equal(w.Server.HealTank, s.State.Position);
        Assert.True(s.State.AboardShip);

        Assert.True(w.Server.SwitchShip(dart)); // … and back
        AssertPlaceInSpace(w, s);
        w.Server.ExitShipToFlight(Pilot);
        Assert.True(w.Server.InSpace(Pilot));
    }

    [Fact]
    public void StandingUp_IsReportedAsTheStepInside()
    {
        using var w = World("dart_course");
        var events = new RecordingGameEventListener();
        w.Server.AddGameEventListener("*", events);
        var s = Parked(w);
        w.Fly(s);
        w.Server.EnterShipInterior(Pilot);
        Assert.Single(events.Of(GameEventKeys.InteriorEntered));
        w.Server.StartEvaFromShip(Pilot);
        Assert.Single(events.Of(GameEventKeys.EvaStarted));
    }

    [Fact]
    public void AVisit_IsRefusedForTheOneSeat_ButTheDartsPilotMayVisitACabin()
    {
        using var w = World("dart_visit", c => c.Rules.ShipDocking = DockingMode.Free);
        var host = w.OnFoot("Host");
        var guest = w.OnFoot("Guest");
        foreach (var p in new[] { host, guest })
        {
            p.State.AboardShip = true;
        }

        w.Server.Tick(0.1);
        StarDart.Fly(w.Server, host);
        foreach (var p in new[] { host, guest })
        {
            StarDart.ShipOf(p).Modules.Add("docking_module");
            w.Server.EnterSpace(p.State.PlayerId);
        }

        w.Server.EnterShipInterior("Host");
        var cockpit = host.State.Position;
        Assert.Equal(StarDart.PlaceIn(w.Server, "Host"), cockpit);
        w.Server.ExitShipToFlight("Host");
        w.Server.ShipMove("Host", 0f, 0f, 0f);
        w.Server.ShipMove("Guest", 12f, 0f, 0f);
        w.Server.RequestDock("Guest", "Host");
        Assert.True(w.Server.AreDocked("Guest", "Host"));

        w.Server.VisitShip("Guest", "Host");
        Assert.False(w.Server.IsVisitingShip("Guest"));
        Assert.True(w.Server.InSpace("Guest"));
        Assert.Contains(w.Transport.Sent, m => m.Conn == guest.ConnectionId && m.Msg is ActionRejected { Action: "visit", Reason: "@srv.visit.one_seat" });

        w.Server.EnterShipInterior("Guest"); // the friend's ship floats parked: the way over is open
        w.Server.VisitShip("Host", "Guest");
        Assert.Equal("Guest", w.Server.VisitedHostOf("Host"));
        w.Server.RunVoidRescueForTest();
        w.Server.Tick(0.1);
        Assert.True(w.Server.IsVisitingShip("Host"));

        // Another ship cannot be picked from inside the friend's; going home puts the pilot into the open cockpit.
        string dart = host.ActiveShipId;
        w.Deliver(host, new SwitchShipIntent { ShipId = host.Ships.Keys.First(k => k != dart) });
        Assert.Contains(w.Transport.Sent, m => m.Conn == host.ConnectionId && m.Msg is ActionRejected { Action: "switch_ship" });
        Assert.Equal(dart, host.ActiveShipId);
        w.Server.EnterShipInterior("Host");
        Assert.False(w.Server.IsVisitingShip("Host"));
        Assert.True(w.Server.InShipInterior("Host"));
        Assert.Equal(cockpit, host.State.Position);
    }

    [Fact]
    public void NoAnimalHidesInAnOpenShip()
    {
        using var w = World("dart_stowaway", c => c.StartPlanet = "meadowlands");
        var s = w.OnFoot(Pilot);
        s.State.AboardShip = true;
        string first = s.ActiveShipId;
        string dart = StarDart.Build(w.Server, s);
        w.Fly(s);
        Assert.NotNull(w.Server.StowawayLaunchSpeciesForTest(s)); // the control: the first ship has a cabin
        Assert.True(w.Server.SwitchShip(dart));
        Assert.Null(w.Server.StartIncidentForTest(s, SvGameServer.StowawayKey));

        w.Server.LandOnCurrentBodyForTest(s);
        w.Fly(s);
        Assert.True(w.Server.InSpace(Pilot));
        Assert.Null(w.Server.StowawayLaunchSpeciesForTest(s));
        Assert.True(w.Server.SwitchShip(first));
    }

    [Theory]
    [InlineData("srv.visit.one_seat")]
    [InlineData("srv.misc.stood_up")]
    [InlineData("srv.ship.open_outside")]
    public void TheNewLines_ExistInEveryLanguage(string key)
    {
        string english = TestLocales.Load("en")[key];
        foreach (string code in new[] { "de", "es", "fr", "it", "ja", "ko", "nl", "pl", "pt", "ru", "tr", "uk", "zh" })
        {
            Assert.True(TestLocales.Load(code).TryGetValue(key, out string? text), $"{code}: {key}");
            Assert.False(string.IsNullOrWhiteSpace(text));
            Assert.NotEqual(english, text);
        }
    }
}
