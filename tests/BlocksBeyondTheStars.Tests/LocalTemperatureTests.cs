// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvEntityKind = BlocksBeyondTheStars.GameServer.CombatEntityKind;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4849: the day and night share of the temperature follows the local sun where the player stands, like the sky above
/// them — not the clock of longitude 0.</summary>
public sealed class LocalTemperatureTests
{
    /// <summary>What the body feels this moment: the reading is kept on the session for a second, the clock here jumps faster.</summary>
    private static float Feels(NpcLifeWorld w)
    {
        w.Player.Hazards.AmbientTemperatureReadAt = double.NegativeInfinity;
        return w.Server.AmbientTemperatureForTest(w.Player);
    }

    [Fact]
    public void NoonHere_IsMidnightOnTheOtherSideOfTheWorld()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "temp_local");
        float here = NpcLifeWorld.Cx, there = here + (w.Server.World.Circumference / 2f);

        float At(float x)
        {
            w.Player.State.AboardShip = false;
            w.Player.State.Position = new Vector3f(x, 150f, 40f); // the open air: no ground, no fire, no roof
            return Feels(w);
        }

        float AtLocal(double local, float x)
        {
            w.Server.SetLocalDayFractionForTest(local, x);
            return At(x);
        }

        foreach (float x in new[] { here, there })
        {
            Assert.True(AtLocal(0.5, x) - AtLocal(0.0, x) >= 11f, $"the day is warmer than the night at x {x}");
        }

        float noonHere = AtLocal(0.5, here), midnightHere = AtLocal(0.0, here);
        float noonThere = AtLocal(0.5, there), midnightThere = AtLocal(0.0, there);
        w.Server.SetLocalDayFractionForTest(0.5, here); // one clock for both
        Assert.Equal(noonHere, At(here));
        Assert.Equal(midnightThere, At(there));
        w.Server.SetLocalDayFractionForTest(0.0, here);
        Assert.Equal(midnightHere, At(here));
        Assert.Equal(noonThere, At(there));
    }

    [Fact]
    public void TheReadingOnTheScreen_IsTheOneTheBodyFeels()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "temp_hud");
        float x = w.Server.World.Circumference * 0.4f;
        w.Player.State.AboardShip = false;
        w.Player.State.Position = new Vector3f(x, 150f, 40f);
        w.Server.SetLocalDayFractionForTest(0.5, x);
        w.Transport.Sent.Clear();
        for (int i = 0; i < 400 && !w.Transport.Sent.Any(s => s.Msg is WorldEnvironment); i++)
        {
            w.Player.State.Position = new Vector3f(x, 150f, 40f);
            w.Player.State.Health = w.Player.State.Oxygen = 100f;
            w.Server.TickForTest(0.1);
        }

        var env = w.Transport.Sent.Select(s => s.Msg).OfType<WorldEnvironment>().Last();
        Assert.Equal(Feels(w), env.Temperature);
    }

    [Fact]
    public void AboveTheAir_TheSunIsLocal_OnASpacewalkItIsTheWorldClock()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "temp_vacuum");
        var p = w.Player.State;
        p.AboardShip = false;
        p.Position = new Vector3f(w.Server.World.Circumference / 2f, 150f, 40f);
        w.Server.SetDayFractionForTest(0.5); // noon at longitude 0, midnight here

        p.AboveAtmosphere = true;
        Assert.Equal(SvGameServer.VacuumTemperature(0.0), Feels(w), 1f);
        p.AboveAtmosphere = false;
        p.InEva = true; // the position is one of the space scene now
        Assert.Equal(SvGameServer.VacuumTemperature(0.5), Feels(w), 1f);
    }

    /// <summary>A station deck has no longitude: neither the clock nor the place on the deck changes its air.</summary>
    [Fact]
    public void AWorldWithoutLongitude_StaysAsItIs()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "temp_void", configure: c =>
        {
            c.World = new WorldDescription { SpaceStations = Frequency.Frequent };
            c.Rules.FreeSpaceFlight = true;
            (c.Seed, c.StartPlanet, c.PlaceWrecks) = (77, "jungle", false); // a system with a station
        });
        string id = w.Player.State.PlayerId;
        w.Player.State.AboardShip = true; // only from aboard
        w.Server.EnterSpace(id);
        var station = w.Server.SpaceEntitiesFor(id).First(e => e.Kind == SvEntityKind.SpaceStation);
        w.Server.ShipMove(id, station.Position.X, station.Position.Y, station.Position.Z - 8f);
        w.Server.BoardStation(id, station.Id);
        Assert.True(w.Server.InStation(id));

        w.Server.SetDayFractionForTest(0.25);
        Assert.Equal(w.Server.LocalDayFractionForTest(0f), w.Server.LocalDayFractionForTest(500f));
        foreach (double clock in new[] { 0.0, 0.5 })
        {
            w.Server.SetDayFractionForTest(clock);
            Assert.Equal(22f, Feels(w));
        }
    }
}
