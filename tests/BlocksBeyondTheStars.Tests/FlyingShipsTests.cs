// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The ships in the sky (#4790): what a pilot may report of the own ship, and what everybody else in the world hears of
/// it.</summary>
public sealed class FlyingShipsTests : IDisposable
{
    private readonly FlightArena _arena = new();
    private readonly PlayerSession _ada;
    private readonly PlayerSession _bea;

    public FlyingShipsTests()
    {
        _ada = _arena.Ada;
        _bea = _arena.Bea;
        _arena.Tick(0.1);
        _arena.Hush();
    }

    public void Dispose() => _arena.Dispose();

    // --- What the others hear ---

    [Fact]
    public void EverybodyInTheWorld_HearsOfAShip_TenTimesASecond_AndOnceThatTheSkyIsEmpty()
    {
        _arena.LiftOff(_ada);
        _arena.Tick(0.05, 0.05);
        _arena.Hush();

        _arena.Tick(2, 0.05);

        int expected = (int)(2 * AtmosphereFlightRules.FlyingShipsHz);
        Assert.InRange(_arena.Transport.To<FlyingShips>(_bea).Count, expected - 1, expected + 1);
        Assert.Equal(_arena.Transport.To<FlyingShips>(_bea).Count, _arena.Transport.To<FlyingShips>(_ada).Count);
        var ship = Assert.Single(_arena.Transport.To<FlyingShips>(_bea)[^1].Ships);
        Assert.Equal(("Ada", "Ada", _ada.State.Position), (ship.PlayerId, ship.Name, new Vector3f(ship.X, ship.Y, ship.Z)));

        _arena.Hush();
        _arena.Server.LandFromAirForTest(_ada, Shared.Story.GameEventKeys.AirLandedPad);
        _arena.Tick(2, 0.05);
        Assert.Empty(Assert.Single(_arena.Transport.To<FlyingShips>(_bea)).Ships);
    }

    [Fact]
    public void AClientFromBefore_SeesTheTakeOffItKnows_AndNothingElse()
    {
        var cem = _arena.Join("Cem");
        cem.ClientFeatures.Clear();
        _arena.Hush();

        _arena.LiftOff(_ada);
        _arena.Tick(0.5);

        Assert.False(Assert.Single(_arena.Transport.To<ShipTransitFx>(cem)).Landing);
        Assert.Equal("ship_remote", Assert.Single(_arena.Transport.To<SpaceShipDesign>(cem)).Kind);
        Assert.Empty(_arena.Transport.To<FlyingShips>(cem));
        Assert.Empty(_arena.Transport.To<ShipTransitFx>(_bea));
        Assert.Equal("ship_remote", Assert.Single(_arena.Transport.To<SpaceShipDesign>(_bea)).Kind);
        Assert.NotEmpty(_arena.Transport.To<FlyingShips>(_bea));
    }

    [Theory]
    [InlineData("joins")]
    [InlineData("wakes up")]
    [InlineData("comes back from a station")]
    public void ANewcomer_GetsTheLookOfTheShips_AndTheList(string how)
    {
        if (how == "comes back from a station")
        {
            _arena.Server.Travel("Bea", _arena.Station);
            _arena.Server.LeaveStation("Bea");
            string back = _bea.CurrentLocationId;
            _arena.Server.Travel("Bea", _arena.Station);
            _arena.FlyOver(_ada, back);
        }
        else
        {
            _arena.LiftOff(_ada);
        }

        _arena.Hush();

        var who = _bea;
        switch (how)
        {
            case "joins": who = _arena.JoinOverTheNetwork("Dora"); break;
            case "wakes up": _arena.Launch(_bea); _arena.Server.KillPlayerForTest("Bea"); break;
            default: _arena.Server.LeaveStation("Bea"); break;
        }

        _arena.Tick(0.2);

        Assert.Single(_arena.Transport.To<SpaceShipDesign>(who), d => d.Id == "ship:Ada" && d.Kind == "ship_remote");
        Assert.Single(_arena.Transport.To<FlyingShips>(who)[^1].Ships);
    }

    [Fact]
    public void ADive_ShowsTheShip_ToWhoIsThere()
    {
        _arena.Server.Travel("Bea", _arena.Near);

        _arena.Launch(_ada);
        _arena.Server.EnterAtmosphereForTest("Ada", _arena.Near, 400, 100);

        Assert.Single(_arena.Transport.To<SpaceShipDesign>(_bea), d => d.Id == "ship:Ada");
        Assert.Single(Assert.Single(_arena.Transport.To<FlyingShips>(_bea)).Ships);
        Assert.Empty(_arena.Transport.To<ShipTransitFx>(_bea));
    }

    // --- What a pilot may report ---

    [Fact]
    public void APose_MovesTheShip()
    {
        _arena.FlyOver(_ada, _arena.Near);
        var at = _ada.State.Position;
        _arena.Tick(0.1);

        _arena.Pose(_ada, new Vector3f(at.X + 3f, at.Y - 1f, at.Z), yaw: 91f, speed: 30f);

        Assert.Equal(new Vector3f(at.X + 3f, at.Y - 1f, at.Z), _ada.State.Position);
        Assert.Equal((91f, 91f, 30f), (_ada.Flight.Yaw, _ada.State.Yaw, _ada.Flight.Speed));
        Assert.Empty(_arena.Transport.To<AirborneState>(_ada));
    }

    [Fact]
    public void APose_OverTheSeamOfTheMap_IsAShortWay()
    {
        _arena.FlyOver(_ada, _arena.Near, x: 0);
        var at = _ada.State.Position;

        _arena.Pose(_ada, new Vector3f(at.X - 3f, at.Y, at.Z));

        _arena.Server.ServeForTest(_ada);
        Assert.Equal(_arena.Server.World.Circumference - 2.5f, _ada.State.Position.X);
        Assert.Empty(_arena.Transport.To<AirborneState>(_ada));
    }

    [Theory]
    [InlineData(500f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void APose_ThatCannotBe_IsRefused_WithOneCorrection(float jump)
    {
        _arena.FlyOver(_ada, _arena.Near);
        var at = _ada.State.Position;
        var behind = new ChunkCoord(40, 4, 40);
        _ada.Streaming.SentChunks.Add(behind);

        for (int i = 0; i < 4; i++)
        {
            _arena.Pose(_ada, new Vector3f(at.X + jump, at.Y, at.Z));
            _arena.Tick(0.1);
        }

        Assert.Equal(at, _ada.State.Position);
        var answer = Assert.Single(_arena.Transport.To<AirborneState>(_ada));
        Assert.Equal((true, AirborneSources.Correction, at), (answer.Active, answer.Source, new Vector3f(answer.X, answer.Y, answer.Z)));
        Assert.DoesNotContain(behind, _ada.Streaming.SentChunks);

        _arena.Tick(AtmosphereFlightRules.CorrectionMinSeconds);
        _arena.Pose(_ada, new Vector3f(at.X + jump, at.Y, at.Z));
        Assert.Equal(2, _arena.Transport.To<AirborneState>(_ada).Count);
    }

    [Fact]
    public void ManyPosesAtOnce_ShareOneBudget()
    {
        _arena.FlyOver(_ada, _arena.Near);
        var at = _ada.State.Position;

        for (int i = 1; i <= 100; i++)
        {
            _arena.Pose(_ada, new Vector3f(at.X + (10f * i), at.Y, at.Z));
        }

        Assert.InRange(_ada.State.Position.X - at.X, 1f, AtmosphereFlightRules.PoseSlack);
        Assert.Equal(AirborneSources.Correction, Assert.Single(_arena.Transport.To<AirborneState>(_ada)).Source);
    }

    [Fact]
    public void APilotAtTopSpeed_IsNeverCorrected_AlsoAfterATickThatHung()
    {
        _arena.FlyOver(_ada, _arena.Near);
        var at = _ada.State.Position;
        const double step = 1 / AtmosphereFlightRules.PoseHz;
        float speed = AtmosphereFlightRules.MaxSpeed(AtmosphereFlightRules.LimitsFor(FlightTier.Desktop, smallBody: false), at.Y - GroundAt(at), 1f);
        Assert.True(speed > 60f, $"too low to be fast: {speed}");
        float x = at.X;
        for (int i = 0; i < 30; i++)
        {
            _arena.Tick(step, step);
            Fly();
        }

        // The tick hangs: the poses of those seconds are read at the start of the next one, before the clock goes on.
        const double hung = 5;
        _arena.Transport.OnPoll = () =>
        {
            _arena.Transport.OnPoll = null;
            for (double t = 0; t < hung; t += step)
            {
                Fly();
            }
        };
        _arena.Tick(hung, hung);

        Assert.Empty(_arena.Transport.To<AirborneState>(_ada));
        Assert.Equal(x, _ada.State.Position.X, 1f);

        void Fly()
        {
            x += (float)(speed * step);
            _arena.Pose(_ada, new Vector3f(x, at.Y, at.Z), speed: speed);
        }
    }

    [Fact]
    public void AnOlderPose_AndAPoseOfAnotherWorld_AreDropped()
    {
        _arena.FlyOver(_ada, _arena.Near);
        var at = _ada.State.Position;
        _arena.Pose(_ada, new Vector3f(at.X + 2f, at.Y, at.Z), sequence: 50);

        _arena.Pose(_ada, new Vector3f(at.X + 4f, at.Y, at.Z), sequence: 49);
        _arena.Say(_ada, new FlightPoseIntent { X = at.X + 6f, Y = at.Y, Z = at.Z, WorldId = _ada.AnnouncedWorldId + 1, Sequence = 60 });

        Assert.Equal(at.X + 2f, _ada.State.Position.X);
        Assert.Empty(_arena.Transport.To<AirborneState>(_ada));
    }

    [Fact]
    public void APose_IsHeldBetweenTheGroundAndTheSky()
    {
        _arena.FlyOver(_ada, _arena.Near);
        var at = _ada.State.Position;
        _arena.Tick(1);
        _arena.Pose(_ada, new Vector3f(at.X, _ada.Flight.Ceiling + AtmosphereFlightRules.OverCeiling + 5f, at.Z));
        Assert.Equal(_ada.Flight.Ceiling + AtmosphereFlightRules.OverCeiling, _ada.State.Position.Y);

        float ground = GroundAt(at);
        _ada.State.Position = new Vector3f(at.X, ground + 10f, at.Z);
        _arena.Pose(_ada, new Vector3f(at.X, ground - 2f, at.Z));
        Assert.Equal(ground + AtmosphereFlightRules.MinOverGround, _ada.State.Position.Y);
    }

    [Fact]
    public void NearTheOwnPlace_TheGroundIsNotAsked()
    {
        _arena.LiftOff(_ada);
        var at = _ada.State.Position;
        float under = GroundAt(at) - 4f; // a pad in a pit

        _arena.Pose(_ada, new Vector3f(at.X, under, at.Z));

        Assert.Equal(under, _ada.State.Position.Y);
    }

    private float GroundAt(Vector3f at)
    {
        _arena.Server.ServeForTest(_ada);
        var world = _arena.Server.World;
        var cell = at.ToBlock();
        return Math.Max(world.Generator.SurfaceHeight(world.Planet, cell.X, cell.Z), world.Generator.SeaLevel(world.Planet));
    }
}
