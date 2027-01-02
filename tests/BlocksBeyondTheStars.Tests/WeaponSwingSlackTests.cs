// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4526: the cooldown of a hand weapon has a slack on the server. The client lets a click through once its own
/// cooldown has run out and shows the swing; the server reads the swing at its next tick (15 a second) and checks the
/// same cooldown on its own clock, so two swings thrown one cooldown apart can be read up to a tick closer together.
/// Without the slack the second one was dropped although the player had seen it — 5 to 10 % of the swings of a player
/// who clicks fast. The slack never adds up to more swings: the next one is due from the time this one was due.
/// </summary>
public sealed class WeaponSwingSlackTests : IDisposable
{
    private const string Player = "Clicker";
    private const float TargetHull = 100000f;
    private const double ServerTick = 1.0 / 15.0;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_swingslack_" + Guid.NewGuid().ToString("N"));
    private readonly SqliteWorldRepository _repo;
    private readonly SvGameServer _server;
    private readonly PlayerSession _session;
    private string _targetId;

    public WeaponSwingSlackTests()
    {
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "swingslack"));
        var config = new ServerConfig
        {
            WorldName = "swingslack",
            Seed = 4242,
            StartPlanet = "jungle",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            World = { TerrainGeneration = 0 }, // the classic relief: the player stands at a fixed (0, 64, 0)
        };
        _server = new SvGameServer(config, TestContent.Shared, new LoopbackServerTransport(new LoopbackLink()), _repo);
        _server.Start();
        _session = _server.AddLocalPlayer(Player);
        _session.State.AboardShip = false;
        _session.State.Position = new Vector3f(0, 64, 0);
        _server.Tick(6.0); // the animals of the place
        _targetId = _server.Creatures.First(c => !c.IsGiant && !c.IsCompanion).Id;
    }

    private float Hold(string weapon)
    {
        _session.State.Inventory.SetSlot(0, new ItemStack(weapon, 1));
        _session.State.SelectedHotbarSlot = 0;
        return TestContent.Shared.GetItem(weapon)!.Tool!.CooldownSeconds;
    }

    /// <summary>One swing at an animal that stands in reach and cannot die: true when the server let it land.</summary>
    private bool Swing()
    {
        var target = _server.Creatures.First(c => c.Id == _targetId);
        target.HullMax = TargetHull;
        target.Hull = TargetHull;
        target.Position = new Vector3f(0, 64, 3);
        _session.State.Position = new Vector3f(0, 64, 0);
        _session.State.Health = 100f;
        _session.State.SuitEnergy = 100f;
        _server.AttackEntity(Player, _targetId);
        return target.Hull < TargetHull;
    }

    [Fact]
    public void ASwingJustBeforeTheCooldownEnds_Lands_AndOneWellInsideIt_IsHeldBack()
    {
        float cd = Hold("machete");

        Assert.True(Swing());

        _server.AdvanceUptimeForTest(cd - 0.2);
        Assert.False(Swing()); // 0.2 s early: no slack covers that

        _server.AdvanceUptimeForTest(0.15);
        Assert.True(Swing()); // 0.05 s early: the client threw it in time, the server read it a tick early
    }

    [Fact]
    public void TheNextSwing_IsDueFromTheTimeThisOneWasDue_NotFromTheEarlySwing()
    {
        float cd = Hold("machete");
        Assert.True(Swing());
        _server.AdvanceUptimeForTest(cd - 0.05);
        Assert.True(Swing()); // 0.05 s early — the next one is due at two cooldowns, not at two cooldowns minus 0.05

        _server.AdvanceUptimeForTest(cd - 0.075); // 0.125 s before two cooldowns; counted from the early swing it would land
        Assert.False(Swing());

        _server.AdvanceUptimeForTest(0.05); // 0.075 s before two cooldowns
        Assert.True(Swing());
    }

    [Fact]
    public void AClientThatSwingsEveryTick_GetsTheWeaponsRate_AndNoMore()
    {
        float cd = Hold("energy_gloves");
        var loop = new Random(4242); // the real loop sleeps in whole milliseconds: a tick is 66.7 ms give or take one
        double elapsed = 0.0;
        int landed = 0;
        while (elapsed < 60.0)
        {
            double dt = ServerTick + ((loop.NextDouble() - 0.5) * 0.002);
            elapsed += dt;
            _server.AdvanceUptimeForTest(dt);
            if (Swing())
            {
                landed++;
            }
        }

        // One swing per cooldown and the first one: the slack lets none through beyond that. Read exactly, the same
        // clicks landed every eighth tick only (0.53 s) — 113 swings instead of 120.
        int full = (int)(60.0 / cd);
        Assert.InRange(landed, full - 1, full + 1);
    }

    [Theory]
    [InlineData("energy_gloves")] // 0.5 s
    [InlineData("plasma_sword")]  // 0.8 s
    [InlineData("scrap_pistol")]  // 0.8 s, ranged
    [InlineData("vibro_knife")]   // 1.0 s
    [InlineData("laser_rifle")]   // 1.2 s, ranged (#4920)
    [InlineData("machete")]       // 1.5 s
    public void EverySwingTheClientShowed_Lands_WhenThePlayerClicksFast(string weapon)
    {
        float cd = Hold(weapon);
        var hand = new Random(20261221); // a person clicking: every gap between two clicks is a little different
        var loop = new Random(4242);
        double now = 0.0;
        double nextClick = 0.011;
        double clientReadyAt = 0.0; // the client's own gate (PlayerController.WeaponSwingReady), on the client's clock
        int shown = 0, landed = 0;
        while (now < 120.0)
        {
            double dt = ServerTick + ((loop.NextDouble() - 0.5) * 0.002);
            now += dt;
            _server.AdvanceUptimeForTest(dt); // the server reads what came in since its last tick
            for (; nextClick <= now; nextClick += 0.12 + (hand.NextDouble() * 0.10))
            {
                if (nextClick < clientReadyAt)
                {
                    continue; // the client holds this click back itself: no swing shown, nothing sent
                }

                clientReadyAt = nextClick + cd;
                shown++;
                if (Swing())
                {
                    landed++;
                }
            }
        }

        Assert.True(shown > 60, $"the clicks must reach the weapon's rate (shown {shown})");
        Assert.Equal(shown, landed);
    }

    public void Dispose()
    {
        _repo.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // a file of the closed database may still be held for a moment; the temp folder is cleaned up by the OS
        }
    }
}
