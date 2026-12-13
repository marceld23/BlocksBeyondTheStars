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
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The training robot as a player sees it: the real server's lists through the client's own <see cref="MotionInterpolator"/>,
/// sampled at 60 frames a second like <c>WorldEntities</c> does. A robot that stopped used to send no last word, so its short
/// rests were smeared into an endless walk.
/// </summary>
public sealed class TrainingGuardianMotionTests
{
    private const double TickSeconds = 1.0 / 15.0;
    private const int FramesPerTick = 4;

    private readonly ITestOutputHelper _out;

    public TrainingGuardianMotionTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void ATrainingRobot_IsDrawnSteppingAndStanding_InTurn()
    {
        using var h = new ClientServerHarness(TestContent.Shared, c =>
        {
            c.Seed = 7;
            c.PlaceSettlements = false;
            c.PlaceWrecks = false;
            c.World = new WorldDescription { SpaceStations = Frequency.Frequent, TerrainGeneration = WorldDescription.CurrentTerrainGeneration };
            c.Rules.FreeSpaceFlight = true;
        }, passObjects: false);
        h.Join("Justus");
        var p = h.Server.Sessions.Values.Single();
        string id = p.State.PlayerId;
        h.Server.EnterSpace(id);
        var station = h.Server.SpaceEntitiesFor(id).First(e => e.Kind == CombatEntityKind.SpaceStation && !DerelictPlacer.IsDerelictId(e.Id));
        h.Server.ShipMove(id, station.Position.X, station.Position.Y, station.Position.Z - 8f);
        h.Server.BoardStation(id, station.Id);
        Assert.True(h.Server.InStation(id));
        h.Server.AddTrainingPostForTest(station.Id, p.State.Position);

        var clock = new ServerClockSync();
        var motion = new MotionInterpolator();
        double now = 0;
        int circ = 0;
        NetCombatEntity? robot = null;
        int lists = 0;
        h.Client.WorldEnvironmentReceived += m => circ = m.Circumference;
        h.Client.PlanetEnemiesReceived += list =>
        {
            lists++;
            robot = list.Enemies.LastOrDefault(e => e.Variant == EnemyCatalog.TrainingGuardian);
            if (robot != null)
            {
                motion.Push(clock.ToLocal(list.ServerTime, now), new Vector3f(robot.X, robot.Y, robot.Z),
                    new Vector3f(robot.VelX, robot.VelY, robot.VelZ), true, 0f, 0, circ);
            }
        };

        for (int i = 0; i < 30; i++)
        {
            now += TickSeconds;
            h.Tick(TickSeconds);
        }

        Assert.True(circ > 0);
        Assert.NotNull(robot);
        var post = new Vector3f(robot!.X, robot.Y, robot.Z);
        p.State.SuitEnergy = 100f;
        p.State.Inventory.SetSlot(0, new ItemStack("laser_pistol", 1));
        p.State.SelectedHotbarSlot = 0;
        p.State.Position = post;
        h.Server.AttackEntity(id, robot.Id);

        int walking = 0, standing = 0, rests = 0;
        bool stood = true;
        var drawn = post;
        for (int i = 0; i < 15 * 15; i++)
        {
            h.Tick(TickSeconds);
            for (int f = 0; f < FramesPerTick; f++)
            {
                now += TickSeconds / FramesPerTick;
                Assert.True(motion.Sample(now, circ, out var sample));
                double speed = Math.Sqrt((sample.Velocity.X * sample.Velocity.X) + (sample.Velocity.Z * sample.Velocity.Z));
                drawn = sample.Position;
                Assert.InRange(Math.Abs(drawn.X - post.X) + Math.Abs(drawn.Z - post.Z), 0, 1.05);
                bool stands = speed < 0.15;
                rests += stands && !stood ? 1 : 0;
                stood = stands;
                walking += speed > 0.8 ? 1 : 0;
                standing += stands ? 1 : 0;
            }
        }

        _out.WriteLine($"walking {walking}, standing {standing}, rests {rests} of {15 * 15 * FramesPerTick} frames");
        Assert.True(walking > 100, $"it hardly steps: {walking} frames");
        Assert.True(standing > 400, $"it hardly ever stands: {standing} frames");
        Assert.InRange(rests, 4, 14);

        // Nobody hits it any more: it walks home, and the last list says that it stands there.
        for (int i = 0; i < 12 * 15; i++)
        {
            now += TickSeconds;
            h.Tick(TickSeconds);
        }

        Assert.Equal((0f, 0f), (robot.VelX, robot.VelZ));
        Assert.InRange(Math.Abs(robot.X - post.X) + Math.Abs(robot.Z - post.Z), 0, 0.03);
        Assert.True(motion.Sample(now, circ, out var rest));
        Assert.InRange(Math.Abs(rest.Position.X - post.X) + Math.Abs(rest.Position.Z - post.Z), 0, 0.03);
        int sent = lists;
        for (int i = 0; i < 45; i++)
        {
            h.Tick(TickSeconds);
        }

        Assert.Equal(sent, lists); // … and then it is quiet on the wire
    }
}
