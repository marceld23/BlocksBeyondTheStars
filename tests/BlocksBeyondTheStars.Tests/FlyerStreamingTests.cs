// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The chunks a pilot gets (#4791): the ground of every column however high the ship is, towers and trees to their top, only the far
/// land from very high, the landing target from any height — and what is known about a column without loading it. The walker's side is
/// <see cref="WalkerChunkOrderTests"/>.
/// </summary>
public sealed class FlyerStreamingTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_flyer_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    /// <summary>A server with one pilot whose ship the test moves; nobody asks for far tiles, as with the far view off.</summary>
    private sealed class Flight : IDisposable
    {
        private readonly SqliteWorldRepository _repo;
        private readonly LoopbackLink _link = new() { PassObjects = true };
        private Vector3f _at;

        public Flight(string root, string name, int view, string planet = "varied")
        {
            _repo = new SqliteWorldRepository(new SaveGamePaths(root, name));
            var config = new ServerConfig
            {
                WorldName = name,
                Seed = 1,
                StartPlanet = planet,
                AutoSaveIntervalMinutes = 9999,
                PlaceStarterShip = false,
                ViewDistanceChunks = view,
                ChunkStreamPerTick = 20,
            };
            Server = new SvGameServer(config, TestContent.Shared, new LoopbackServerTransport(_link), _repo);
            Server.Start();
            Pilot = Server.AddLocalPlayer("Pilot");
            _at = Pilot.State.Position;
            _link.DrainToClient();
        }

        public SvGameServer Server { get; }

        public PlayerSession Pilot { get; }

        public HashSet<ChunkCoord> Sent => Pilot.Streaming.SentChunks;

        public int Circumference => Server.World.Circumference;

        public Vector3f At => _at;

        public ChunkCoord ShipChunk => WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(_at.ToBlock()), Circumference);

        public int Ground(int x, int z)
            => Math.Max(Server.World.Generator.SurfaceHeight(Server.World.Planet, x, z), Server.World.Generator.SeaLevel(Server.World.Planet));

        /// <summary>Puts the ship <paramref name="height"/> blocks over the ground of a column.</summary>
        public void FlyTo(double x, double z, float height, float speed = 0f)
        {
            x = WorldConstants.WrapX(x, Circumference);
            z = WorldConstants.WrapZ(z, Circumference);
            _at = new Vector3f((float)x, Ground((int)Math.Floor(x), (int)Math.Floor(z)) + height, (float)z);
            Pilot.Flight.Phase = AirFlightPhase.Airborne;
            Pilot.Flight.Speed = speed;
        }

        /// <summary>Ticks and returns the chunks sent, in their order.</summary>
        public List<ChunkCoord> Tick(int ticks, double dt = 0.1)
        {
            var sent = new List<ChunkCoord>();
            for (int i = 0; i < ticks; i++)
            {
                Pilot.State.Position = _at;
                Pilot.State.Health = 100f;
                Server.TickForTest(dt);
                sent.AddRange(_link.DrainToClient().OfType<ChunkDataMessage>().Select(m => new ChunkCoord(m.Cx, m.Cy, m.Cz)));
            }

            return sent;
        }

        /// <summary>Ticks until the view is full.</summary>
        public List<ChunkCoord> Fill()
        {
            var sent = new List<ChunkCoord>();
            for (int i = 0; i < 400; i++)
            {
                sent.AddRange(Tick(1));
                if (Pilot.Streaming.StreamSettled)
                {
                    return sent;
                }
            }

            Assert.Fail("the view never got full");
            return sent;
        }

        public bool HasBlock(int x, int y, int z)
            => Sent.Contains(WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(new Vector3i(x, y, z)), Circumference));

        /// <summary>The block columns of the view whose ground is in no sent chunk.</summary>
        public int ColumnsWithoutGround(int streamRadius)
        {
            var center = WorldConstants.WorldToChunk(_at.ToBlock());
            int missing = 0;
            for (int dx = -streamRadius; dx <= streamRadius; dx++)
            {
                for (int dz = -streamRadius; dz <= streamRadius; dz++)
                {
                    if (!SvGameServer.IsColumnInStreamDisc(dx, dz, streamRadius))
                    {
                        continue;
                    }

                    var origin = WorldConstants.ChunkOrigin(WorldConstants.CanonicalChunk(new ChunkCoord(center.X + dx, 0, center.Z + dz), Circumference));
                    for (int i = 0; i < WorldConstants.ChunkSize; i++)
                    {
                        for (int k = 0; k < WorldConstants.ChunkSize; k++)
                        {
                            missing += HasBlock(origin.X + i, Ground(origin.X + i, origin.Z + k), origin.Z + k) ? 0 : 1;
                        }
                    }
                }
            }

            return missing;
        }

        public void Dispose()
        {
            Server.Stop();
            _repo.Dispose();
        }
    }

    private Flight NewFlight(string name, int view, string planet = "varied") => new(_root, name, view, planet);

    [Fact]
    public void AShipAt100_GetsTheGroundOfEveryColumn_FirstUnderTheShip_AndKeepsItPastASweep()
    {
        using var f = NewFlight("at100", 4);
        f.FlyTo(400, 100, 100);
        var first = f.Tick(1);
        Assert.Equal((f.ShipChunk.X, f.ShipChunk.Z), (first[0].X, first[0].Z));
        Assert.Equal(WorldConstants.WorldToChunk(f.Ground(400, 100)), first[0].Y);

        f.Fill();
        Assert.Equal(0, f.ColumnsWithoutGround(5));
        Assert.Contains(f.ShipChunk, f.Sent); // the ship's own level comes too

        // Ten seconds and more: the sweep drops nothing, so nothing is sent again.
        int sent = f.Sent.Count;
        f.FlyTo(400, 100, 150);
        var again = f.Tick(15, dt: 1.0);
        Assert.DoesNotContain(again, c => c.Y < f.ShipChunk.Y - 1); // only the ship's new level
        Assert.True(f.Sent.Count >= sent);
        Assert.All(f.Sent, c => Assert.True(f.Server.World.IsChunkLoaded(c), $"{c} is believed to be sent but was swept"));
    }

    [Fact]
    public void TheGround_ComesOverBothSeams()
    {
        using var f = NewFlight("seams", 3);
        f.FlyTo(2, (WorldConstants.LatitudePeriodFor(f.Circumference) / 2) - 3, 90);
        f.Fill();
        Assert.Equal(0, f.ColumnsWithoutGround(4));
        int around = WorldConstants.ChunksAroundOf(f.Circumference);
        Assert.Contains(f.Sent, c => c.X > around / 2);
        Assert.Contains(f.Sent, c => c.X < around / 2);
        Assert.Contains(f.Sent, c => c.Z > 0);
        Assert.Contains(f.Sent, c => c.Z < 0);

        // One column further the sent list is measured anew: what is near across the seam stays.
        int count = f.Sent.Count;
        f.FlyTo(-14, (WorldConstants.LatitudePeriodFor(f.Circumference) / 2) + 13, 90);
        f.Tick(1);
        Assert.True(f.Sent.Count >= count, "a step over the seam must not forget the view");
    }

    [Fact]
    public void ATower_ComesToItsTop_WithoutAnyFarView_AndFollowsWhatIsBuiltOn()
    {
        using var f = NewFlight("tower", 3);
        var stone = TestContent.Shared.GetBlock("stone")!.NumericId;
        int x = 440, z = 100, ground = f.Ground(x, z);
        for (int y = ground; y <= ground + 200; y++)
        {
            f.Server.World.SetBlock(new Vector3i(x, y, z), stone);
        }

        f.FlyTo(400, 100, 100);
        f.Fill();
        for (int y = ground; y <= ground + 200; y += 8)
        {
            Assert.True(f.HasBlock(x, y, z), $"the tower is cut off at {y - ground}");
        }

        f.Server.World.SetBlock(new Vector3i(x, ground + 260, z), stone);
        f.Tick(40); // a settled view is asked again after two seconds
        Assert.True(f.HasBlock(x, ground + 260, z), "what is built while somebody flies there must come as well");
    }

    [Fact]
    public void TallTrees_ComeWhole_FromAbove()
    {
        using var f = NewFlight("trees", 3);
        // A chunk column near the start whose trees reach over the band of its ground.
        for (int cx = 4; cx < 60; cx++)
        {
            for (int cz = -8; cz <= 8; cz++)
            {
                int top = f.Server.FloraTopChunkForTest(cx, cz);
                if (top == int.MinValue || top < WorldConstants.WorldToChunk(f.Ground((cx * 16) + 8, (cz * 16) + 8)) + 2)
                {
                    continue;
                }

                f.FlyTo((cx * 16) + 40, (cz * 16) + 8, 120);
                f.Fill();
                Assert.Contains(new ChunkCoord(cx, top, WorldConstants.CanonicalChunkZ(cz, f.Circumference)), f.Sent);
                return;
            }
        }

        Assert.Fail("this seed has no tall tree near the start — take another one");
    }

    [Fact]
    public void AFloatingIsland_ComesWithTheGroundBelowIt()
    {
        using var f = NewFlight("islands", 2, "skylands");
        var world = f.Server.World;
        int x = 0, z = 0, island = int.MinValue, over = 0;
        for (int cx = 0; cx < WorldConstants.ChunksAroundOf(f.Circumference); cx++)
        {
            for (int cz = -6; cz <= 6; cz++)
            {
                int top = world.Generator.HighestBandTopInSquare(world.Planet, cx * 16, cz * 16, 16);
                if (top != int.MinValue && top - f.Ground((cx * 16) + 8, (cz * 16) + 8) > over)
                {
                    (x, z, island) = ((cx * 16) + 8, (cz * 16) + 8, top);
                    over = top - f.Ground(x, z);
                }
            }
        }

        Assert.True(over > 32, $"this world has no high island ({over})");
        f.FlyTo(x, z, 150);
        f.Fill();
        Assert.True(f.HasBlock(x, island, z), "the island is missing");
        Assert.Equal(0, f.ColumnsWithoutGround(3)); // and the ground under it is there
    }

    [Fact]
    public void Above160_OnlyTheShipsLevelComes_AndTheLandingTargetAfterOneSecond()
    {
        using var f = NewFlight("high", 3);
        f.FlyTo(400, 100, 200);
        var sent = f.Fill();
        Assert.NotEmpty(sent);
        Assert.All(sent, c => Assert.InRange(c.Y, f.ShipChunk.Y - 1, f.ShipChunk.Y + 1));

        // 30 chunks away, far outside every view.
        const int tx = 880, tz = 100;
        f.Pilot.Flight.StreamTarget = new Vector3i(tx, 0, tz);
        Assert.Empty(f.Tick(9));
        f.Tick(25);
        for (int dx = -48; dx <= 48; dx += 16)
        {
            Assert.True(f.HasBlock(tx + dx, f.Ground(tx + dx, tz), tz), $"the ground at the target is missing ({dx})");
        }

        // It stays through a sweep, and goes with the target.
        f.Tick(12, dt: 1.0);
        Assert.True(f.HasBlock(tx, f.Ground(tx, tz), tz));
        f.Pilot.Flight.StreamTarget = null;
        f.Tick(1);
        Assert.False(f.HasBlock(tx, f.Ground(tx, tz), tz), "the server must forget the target's chunks before the client does");
    }

    [Fact]
    public void AFastShip_GetsHalfTheView()
    {
        using var f = NewFlight("fast", 5);
        f.FlyTo(400, 100, 100, speed: 90f);
        f.Fill();
        int reach = Reach();
        f.FlyTo(400, 100, 100, speed: 50f);
        f.Fill();
        Assert.Equal((3, 6), (reach, Reach()));

        int Reach() => f.Sent.Max(c => Math.Abs(c.X - f.ShipChunk.X));
    }

    [Fact]
    public void AShipThatComesBack_GetsItsChunksAgain_WithoutWaitingForTheSweep()
    {
        using var f = NewFlight("back", 2);
        f.FlyTo(400, 100, 80);
        f.Fill();
        var home = f.ShipChunk;
        f.FlyTo(400 + (9 * 16), 100, 80);
        f.Tick(1); // far less than the ten seconds of a sweep
        Assert.DoesNotContain(f.Sent, c => c.X == home.X);
        f.FlyTo(400, 100, 80);
        Assert.Contains(f.Tick(10), c => c.X == home.X && c.Z == home.Z);
    }

    /// <summary>One shared memory, one list per player: the walker's chunks are measured in space, the pilot's on the map, and neither
    /// loses anything to the other.</summary>
    [Fact]
    public void APilotAndAWalker_OnTheSameWorld_BothKeepTheirs()
    {
        using var f = NewFlight("two", 3);
        var walker = f.Server.AddLocalPlayer("Walker");
        var stands = new Vector3f(1200.5f, f.Ground(1200, 100) + 2, 100.5f);
        walker.State.Position = stands;
        f.FlyTo(400, 100, 150);
        for (int i = 0; i < 300 && !(f.Pilot.Streaming.StreamSettled && walker.Streaming.StreamSettled); i++)
        {
            Tick(0.1);
        }

        int pilots = f.Sent.Count, walkers = walker.Streaming.SentChunks.Count;
        for (int i = 0; i < 25; i++)
        {
            Tick(1.0); // two sweeps
        }

        Assert.Equal(0, f.ColumnsWithoutGround(4));
        Assert.Equal((pilots, walkers), (f.Sent.Count, walker.Streaming.SentChunks.Count));
        Assert.All(f.Sent.Concat(walker.Streaming.SentChunks), c => Assert.True(f.Server.World.IsChunkLoaded(c)));

        void Tick(double dt)
        {
            walker.State.Position = stands;
            walker.State.Health = 100f;
            f.Tick(1, dt);
        }
    }

    [Fact]
    public void NothingIsWalked_InTheAir_AndTheTouchdownMarksTheGroundAround()
    {
        using var f = NewFlight("walked", 3);
        for (int x = 1300; x <= 1600; x += 10)
        {
            f.FlyTo(x, 100, 60);
            f.Tick(3);
        }

        f.Fill();
        Assert.All(new[] { 1300, 1400, 1500, 1600 }, x => Assert.False(Walked(x)));

        f.FlyTo(1600, 100, 2);
        f.Fill();
        f.Pilot.Flight.Phase = AirFlightPhase.None;
        f.Server.MarkWalkedAroundForTest(f.Pilot);
        Assert.True(Walked(1600), "the ground around the landed ship counts as walked");
        Assert.False(Walked(1520), "what the ship only flew over does not");

        // The map's cells are 128 blocks wide, the next one begins at 1535. The ship was sent chunks of it, so they must be sent
        // again — and marked — when the player walks there.
        for (int x = 1600; x >= 1576; x -= 4)
        {
            f.FlyTo(x, 100, 2);
            f.Pilot.Flight.Phase = AirFlightPhase.None;
            f.Tick(10);
        }

        Assert.True(Walked(1520), "the map has a hole where the player walked");
        Assert.False(Walked(1300));

        bool Walked(int x)
        {
            var chunk = WorldConstants.WorldToChunk(new Vector3i(x, 0, 100));
            return f.Pilot.State.ExploredCells.TryGetValue(f.Server.World.LocationId, out var map)
                   && ExploredMap.GetBit(map, ExploredMap.CellIndex(chunk.X, chunk.Z, f.Circumference));
        }
    }

    [Fact]
    public void ALiftOff_AndATouchdown_DropNothingOfTheGroundAround()
    {
        using var f = NewFlight("liftoff", 3);
        f.FlyTo(400, 100, 2);
        f.Pilot.Flight.Phase = AirFlightPhase.None;
        f.Fill();
        var walker = f.Sent.ToArray();
        f.FlyTo(400, 100, 30);
        f.Tick(3);
        Assert.All(walker, c => Assert.Contains(c, f.Sent));

        f.FlyTo(400, 100, 140);
        f.Fill();
        f.FlyTo(400, 100, 2);
        f.Fill();
        f.Pilot.Flight.Phase = AirFlightPhase.None;
        f.Tick(1);
        Assert.Equal(0, f.ColumnsWithoutGround(4));
        Assert.All(walker, c => Assert.Contains(c, f.Sent));
    }

    [Fact]
    public void ColumnTopY_KnowsTerrainAndTowers_AndNeverLoads()
    {
        using var f = NewFlight("tops", 3);
        const int tx = 408, tz = 100;
        var world = f.Server.World;
        int tower = f.Ground(tx, tz) + 70;
        world.SetBlock(new Vector3i(tx, tower, tz), TestContent.Shared.GetBlock("stone")!.NumericId);
        f.FlyTo(400, 100, 90);
        f.Fill();
        Assert.Equal(tower, f.Server.ColumnTopYForTest(tx, tz));
        for (int x = 370; x < 430; x += 7)
        {
            for (int z = 70; z < 130; z += 7)
            {
                int y = f.Ground(x, z) + 90;
                while (world.GetBlock(new Vector3i(x, y, z)).IsAir)
                {
                    y--;
                }

                Assert.True(f.Server.ColumnLoadedForTest(x, z));
                Assert.Equal(y, f.Server.ColumnTopYForTest(x, z));
                Assert.Equal(y, f.Server.ColumnTopYForTest(x + f.Circumference, z)); // any lap
            }
        }

        int loaded = world.LoadedChunkCount;
        Assert.False(f.Server.ColumnLoadedForTest(1500, 100));
        Assert.Equal(int.MinValue, f.Server.ColumnTopYForTest(1500, 100));
        Assert.Equal(loaded, world.LoadedChunkCount);
    }

    [Fact]
    public void ColumnTopY_OverASea_IsTheWater()
    {
        using var f = NewFlight("sea", 2, "ocean");
        int sea = f.Server.World.Generator.SeaLevel(f.Server.World.Planet);
        for (int x = 0; x < f.Circumference; x += 32)
        {
            if (f.Server.World.Generator.SurfaceHeight(f.Server.World.Planet, x, 100) > sea - 12)
            {
                continue;
            }

            f.FlyTo(x, 100, 70);
            f.Fill();
            Assert.InRange(f.Server.ColumnTopYForTest(x, 100), sea - 1, sea + 1);
            Assert.Equal(0, f.ColumnsWithoutGround(3)); // the water's surface in every column
            return;
        }

        Assert.Fail("an ocean world without deep water");
    }
}
