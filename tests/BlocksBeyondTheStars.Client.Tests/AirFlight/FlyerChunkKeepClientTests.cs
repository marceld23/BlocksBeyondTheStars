// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>
/// The hole nobody may see (#4791): a chunk the client dropped while the server believes it to be there is never sent again. Here
/// the real server streams to the real client with the numbers of a phone (view distance 3, chunks unloaded beyond 8 chunks), and
/// everything both tell each other takes its time. The client unloads by <see cref="ChunkMeasure"/> as the Unity scripts do.
/// </summary>
public sealed class FlyerChunkKeepClientTests
{
    private const int View = 3;

    /// <summary>What the client's settings make of view distance 3 on a phone: (3 + 5) chunks.</summary>
    private const float UnloadBlocks = (View + 5) * WorldConstants.ChunkSize;

    private const double Dt = 0.1;

    /// <summary>One way of the wire, in ticks: 0.3 seconds.</summary>
    private const int Latency = 3;

    /// <summary>So long a drop may be news to the server: the wire, and the time until the ship has moved a chunk.</summary>
    private const int NewsTicks = (2 * Latency) + 4;

    /// <summary>A client whose ship the test flies, and the server behind a slow wire.</summary>
    private sealed class PhoneFlight : IDisposable
    {
        private readonly ClientServerHarness _harness;
        private readonly PlayerSession _session;
        private readonly bool _measured;
        private readonly HashSet<ChunkCoord> _here = new();
        private readonly Dictionary<ChunkCoord, int> _missing = new();
        private readonly Queue<(int Tick, ChunkCoord Chunk)> _down = new();
        private readonly Queue<(int Tick, Action Apply)> _up = new();
        private readonly ChunkMeasure _measure = new();
        private int _tick;

        public PhoneFlight(bool measured = true)
        {
            _measured = measured;
            _harness = new ClientServerHarness(TestContent.Shared);
            _harness.Client.ChunkReceived += m => _down.Enqueue((_tick + Latency, new ChunkCoord(m.Cx, m.Cy, m.Cz)));
            _harness.Join(viewDistanceChunks: View);
            _session = _harness.Server.Sessions.Values.Single();
            X = _session.State.Position.X;
            Z = _session.State.Position.Z;
            Y = _session.State.Position.Y;
        }

        public double X { get; set; }

        public double Z { get; set; }

        public double Y { get; set; }

        public int Holes { get; private set; }

        public string FirstHole { get; private set; } = "";

        public int Unloaded { get; private set; }

        public void CountFromHere() => (Holes, FirstHole) = (0, "");

        public int Circumference => _harness.Server.World.Circumference;

        public double Now => _tick * Dt;

        public int Ground(double x, double z)
        {
            var world = _harness.Server.World;
            int bx = WorldConstants.WrapX((int)Math.Floor(x), Circumference), bz = WorldConstants.WrapZ((int)Math.Floor(z), Circumference);
            return Math.Max(world.Generator.SurfaceHeight(world.Planet, bx, bz), world.Generator.SeaLevel(world.Planet));
        }

        /// <summary>The client widens or narrows its measure now; the server flies or lands <paramref name="serverLag"/> seconds later
        /// (earlier when negative: then the client hears of it late).</summary>
        public void Fly(bool flying, double serverLag)
        {
            int lag = (int)Math.Round(Math.Abs(serverLag) / Dt);
            void Client() => _measure.SetFlying(flying && _measured, Now);
            void Server() => _session.Flight.Phase = flying ? AirFlightPhase.Airborne : AirFlightPhase.None;
            if (serverLag >= 0)
            {
                Client();
                Later(lag, Server);
            }
            else
            {
                Server();
                Later(lag, Client);
            }
        }

        public void Target(double? x, double? z)
        {
            _measure.SetTarget(x, z, Now);
            Later(Latency, () => _session.Flight.StreamTarget = x is { } tx && z is { } tz ? new Vector3i((int)tx, 0, (int)tz) : null);
        }

        private readonly List<(int Tick, Action Apply)> _later = new();

        private void Later(int ticks, Action apply) => _later.Add((_tick + ticks, apply));

        /// <summary>Flies on for a while; <paramref name="step"/> moves the ship before every tick.</summary>
        public void Run(double seconds, Action? step = null)
        {
            for (int i = 0; i < seconds / Dt; i++)
            {
                step?.Invoke();
                Tick();
            }
        }

        private void Tick()
        {
            _tick++;
            foreach (var (_, apply) in _later.Where(l => l.Tick <= _tick).ToArray())
            {
                apply();
            }

            _later.RemoveAll(l => l.Tick <= _tick);

            // The pose goes up, and arrives a while later.
            var at = new Vector3f((float)WorldConstants.WrapX(X, Circumference), (float)Y, (float)WorldConstants.WrapZ(Z, Circumference));
            _up.Enqueue((_tick + Latency, () => _session.State.Position = at));
            var standsAt = _session.State.Position;
            while (_up.Count > 0 && _up.Peek().Tick <= _tick)
            {
                _up.Dequeue().Apply();
                standsAt = _session.State.Position;
            }

            _session.State.Position = standsAt;
            _session.State.Health = 100f;
            _harness.Tick(Dt);
            _session.State.Position = standsAt;
            while (_down.Count > 0 && _down.Peek().Tick <= _tick)
            {
                _here.Add(_down.Dequeue().Chunk);
            }

            Unload();
            CountHoles();
        }

        /// <summary>The unload rule of the Unity scripts, chunk centre against the ship.</summary>
        private void Unload()
        {
            float unloadSq = UnloadBlocks * UnloadBlocks;
            Unloaded += _here.RemoveWhere(c => KeepDistanceSq(c) > unloadSq && !_measure.TargetKeeps(c, Circumference, Now));
        }

        private float KeepDistanceSq(ChunkCoord chunk)
        {
            const float half = WorldConstants.ChunkSize / 2f;
            var origin = WorldConstants.ChunkOrigin(chunk);
            float dx = (float)Short(origin.X + half - X, Circumference);
            float dz = (float)Short(origin.Z + half - Z, WorldConstants.LatitudePeriodFor(Circumference));
            return _measure.KeepDistanceSquared(dx, origin.Y + half - (float)Y, dz, Now);
        }

        private static double Short(double d, double period) => d - (period * Math.Round(d / period));

        private void CountHoles()
        {
            var onTheWay = _down.Select(d => d.Chunk).ToHashSet();
            var sent = _session.Streaming.SentChunks;
            foreach (var chunk in _missing.Keys.Where(c => !sent.Contains(c) || _here.Contains(c)).ToArray())
            {
                _missing.Remove(chunk);
            }

            foreach (var chunk in sent)
            {
                if (_here.Contains(chunk) || onTheWay.Contains(chunk))
                {
                    continue;
                }

                int ticks = _missing[chunk] = _missing.GetValueOrDefault(chunk) + 1;
                if (ticks == NewsTicks)
                {
                    Holes++;
                    FirstHole = FirstHole.Length > 0 ? FirstHole : $"{chunk} at {Now:0.0} s, ship ({X:0}, {Y:0}, {Z:0})";
                }
            }
        }

        /// <summary>The block columns within the view whose ground the client does not have.</summary>
        public int ColumnsWithoutGround(double x, double z, int radius = View)
        {
            var center = WorldConstants.WorldToChunk(new Vector3i((int)Math.Floor(x), 0, (int)Math.Floor(z)));
            int missing = 0;
            for (int cx = -radius; cx <= radius; cx++)
            {
                for (int cz = -radius; cz <= radius; cz++)
                {
                    for (int i = 0; (cx * cx) + (cz * cz) <= radius * radius && i < 256; i++)
                    {
                        int bx = ((center.X + cx) * 16) + (i % 16), bz = ((center.Z + cz) * 16) + (i / 16);
                        var chunk = WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(new Vector3i(bx, Ground(bx, bz), bz)), Circumference);
                        missing += _here.Contains(chunk) ? 0 : 1;
                    }
                }
            }

            return missing;
        }

        public void Dispose() => _harness.Dispose();
    }

    /// <summary>The heart of it: a ship at 150 over ground, straight on, round a curve, back the way it came and over the seam.</summary>
    [Fact]
    public void NoGroundChunkIsMissing_ThatTheServerBelievesSent()
    {
        using var f = new PhoneFlight();
        f.Run(4);
        f.Fly(true, serverLag: 0.5);
        double heading = 0;
        f.X = 300;
        f.Z = 40;
        f.Run(16, () => Forward(f, 45, heading, 150)); // straight on
        f.Run(8, () => Forward(f, 35, heading += Math.PI / 80, 150)); // half a circle
        f.Run(14, () => Forward(f, 45, heading, 150)); // back
        f.X = 60;
        f.Run(4);
        f.Run(6, () => Forward(f, 30, Math.PI, 150)); // out over the seam in x …
        f.Run(6, () => Forward(f, 30, 0, 150)); // … and back at once
        double pole = WorldConstants.LatitudePeriodFor(f.Circumference) / 2.0;
        f.Z = pole - 60;
        f.Run(4);
        f.Run(4, () => Forward(f, 30, Math.PI / 2, 150)); // the same in z
        f.Run(4, () => Forward(f, 30, -Math.PI / 2, 150));
        f.Run(6);
        Assert.True(f.Holes == 0, $"{f.Holes} chunks are believed to be sent and are not there, the first: {f.FirstHole}");
        Assert.True(f.Unloaded > 500, "nothing was unloaded, so this proves nothing");
        Assert.Equal(0, f.ColumnsWithoutGround(f.X, f.Z));
    }

    /// <summary>The proof that the test above sees a hole: a client that goes on measuring in space loses the ground at 150.</summary>
    [Fact]
    public void WithoutTheWiderMeasure_TheGroundWouldBeGone()
    {
        using var f = new PhoneFlight(measured: false);
        f.Run(4);
        f.Fly(true, serverLag: 0);
        f.X = 300;
        f.Z = 40;
        f.Run(8, () => Forward(f, 20, 0, 150));
        Assert.True(f.Holes > 0);
    }

    /// <summary>The server's answer to a lift-off and a landing comes two seconds later, or the client hears of it that late.</summary>
    [Theory]
    [InlineData(2.0)]
    [InlineData(-2.0)]
    public void LiftOff_And_Touchdown_LeaveNoHole(double serverLag)
    {
        using var f = new PhoneFlight();
        f.X = 200;
        f.Z = 40;
        f.Y = f.Ground(f.X, f.Z) + 2;
        f.Run(12);
        Assert.Equal(0, f.ColumnsWithoutGround(f.X, f.Z));
        f.CountFromHere(); // the test put the player here on foot; the sweep has seen to that by now

        f.Fly(true, Math.Abs(serverLag)); // always asked first: the client widens before
        double height = 2;
        f.Run(10, () => Forward(f, 0, 0, height = Math.Min(150, height + 2)));
        f.Run(3);
        Assert.Equal(0, f.ColumnsWithoutGround(f.X, f.Z));

        f.Run(8, () => Forward(f, 20, 0, height = Math.Max(2, height - 2)));
        f.Fly(false, serverLag);
        f.Run(20); // past the client's grace and the server's sweep
        Assert.Equal(0, f.ColumnsWithoutGround(f.X, f.Z));
        Assert.True(f.Holes == 0, $"{f.Holes} holes, the first: {f.FirstHole}");
    }

    [Fact]
    public void TargetChange_LeavesNoHole()
    {
        using var f = new PhoneFlight();
        f.Fly(true, serverLag: 0.5);
        f.X = 200;
        f.Z = 40;
        f.Y = f.Ground(200, 40) + 200;
        f.Run(4);

        f.Target(700, 60);
        f.Run(8);
        Assert.Equal(0, f.ColumnsWithoutGround(700, 60));
        f.Target(760, 60); // both places share columns
        f.Run(0.5);
        f.Target(700, 60);
        f.Run(0.3);
        f.Target(-200, -100);
        f.Run(8);
        Assert.Equal(0, f.ColumnsWithoutGround(-200, -100));
        f.Target(700, 60); // the first one again, the client still had some of it
        f.Run(16);
        Assert.Equal(0, f.ColumnsWithoutGround(700, 60));
        f.Target(null, null);
        f.Run(18);
        Assert.True(f.Holes == 0, $"{f.Holes} holes, the first: {f.FirstHole}");
    }

    private static void Forward(PhoneFlight f, double speed, double heading, double height)
    {
        f.X += Math.Cos(heading) * speed * Dt;
        f.Z += Math.Sin(heading) * speed * Dt;
        f.Y = f.Ground(f.X, f.Z) + height;
    }
}
