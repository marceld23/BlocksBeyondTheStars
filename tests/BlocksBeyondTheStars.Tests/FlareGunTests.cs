// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Signal Pistol (#4104–#4106): a gadget that fires a firework rocket steeply into the sky — a little suit energy and a
/// long reload, no ammunition; never flatter than 60°; a roof stops it with a small pop; the server rolls the firework so
/// every client draws the same; everybody within the audience range sees it, the shooter's allies anywhere on the body
/// too, and they alone get the ping and VEGA's line. Never a weapon: no damage, no block change.
/// </summary>
public sealed class FlareGunTests : IDisposable
{
    private const string Gun = FlareGunRules.ItemKey;

    private readonly string _root;
    private readonly GameContent _content;
    private readonly List<SqliteWorldRepository> _repos = new();

    public FlareGunTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_flare_" + Guid.NewGuid().ToString("N"));
        _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    }

    private SvGameServer Started(string name, out RecordingTransport transport)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        transport = new RecordingTransport();
        var server = new SvGameServer(new ServerConfig
        {
            WorldName = name,
            Seed = 3,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        }, _content, transport, repo);
        server.Start();
        return server;
    }

    /// <summary>A player on foot with the pistol in hand on a stone floor at y 39, open air above up to y 110 — reaching 30
    /// blocks east, where a shot aimed flat that way rises at 60°.</summary>
    private BlocksBeyondTheStars.GameServer.PlayerSession Shooter(SvGameServer server, string name, float x = 15.5f, float z = 10.5f)
    {
        var s = server.AddLocalPlayer(name);
        s.State.AboardShip = false;
        s.State.Inventory.Add(Gun, 1, 1);
        s.State.SelectedHotbarSlot = s.State.Inventory.Slots.ToList().FindIndex(i => i?.Item == Gun);
        ClearSky(server, (int)x, (int)z);
        s.State.Position = new Vector3f(x, 40f, z);
        return s;
    }

    private void ClearSky(SvGameServer server, int cx, int cz)
    {
        var stone = _content.GetBlock("stone")!.NumericId;
        for (int x = cx - 3; x <= cx + 30; x++)
            for (int z = cz - 3; z <= cz + 3; z++)
                for (int y = 36; y <= 110; y++)
                {
                    server.World.SetBlock(new Vector3i(x, y, z), y <= 39 ? stone : BlockId.Air);
                }
    }

    private static List<ActionFx> Fireworks(RecordingTransport t, int? conn = null)
        => t.Sent.Where(x => (conn is null || x.Conn == conn) && x.Msg is ActionFx { ItemKey: Gun }).Select(x => (ActionFx)x.Msg).ToList();

    private static Vector3f Eye(BlocksBeyondTheStars.GameServer.PlayerSession s) => new(s.State.Position.X, s.State.Position.Y + 1.5f, s.State.Position.Z);

    // ---------------- Data ----------------

    [Fact]
    public void ThePistol_IsAGadget_WithEnergyAndALongReload_AWorkshopRecipe_AndTexts()
    {
        var item = _content.GetItem(Gun)!;
        Assert.Equal(ToolKind.Gadget, item.Tool!.Kind); // never a weapon
        Assert.Equal(5f, item.Tool.EnergyPerUse);
        Assert.Equal(10f, item.Tool.CooldownSeconds);
        Assert.Equal(FxStyles.Firework, item.Tool.Fx!.Style);
        Assert.EndsWith("_gun", Gun, StringComparison.Ordinal); // held and drawn like a gun
        Assert.True(item.HeldModel is { Count: > 0 and <= HeldModelPart.MaxParts });

        var recipe = _content.Recipes[Gun];
        Assert.Equal("workshop", recipe.Station.ToString().ToLowerInvariant());
        Assert.True(string.IsNullOrEmpty(recipe.RequiredBlueprint));
        Assert.Contains(recipe.Inputs, i => i.Item == "sulfur_ore");

        Assert.True(_content.FindFestival("new_year")!.Effects!.Fireworks);

        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        foreach (var key in new[]
                 {
                     "item.flare_gun.name", "item.flare_gun.desc", "srv.flare.not_here", "srv.flare.underwater",
                     "ui.flare.reloading", SvGameServer.FlareFriendLine,
                 })
        {
            Assert.True(en.ContainsKey(key), $"missing EN locale key: {key}");
            Assert.True(de.ContainsKey(key), $"missing DE locale key: {key}");
        }
    }

    [Theory]
    [InlineData(1f, 0f, 0f)]    // flat ahead
    [InlineData(1f, -1f, 0.3f)] // at the ground
    [InlineData(0f, -1f, 0f)]   // straight down
    [InlineData(0f, 0f, 0f)]    // no aim at all
    public void ALowAim_RisesAtSixtyDegrees_ASteepOneKeepsItsDirection(float dx, float dy, float dz)
    {
        var d = FlareGunRules.LaunchDirection(dx, dy, dz);
        Assert.InRange((d.X * d.X) + (d.Y * d.Y) + (d.Z * d.Z), 0.999f, 1.001f);
        Assert.True(d.Y >= MathF.Sin(FlareGunRules.MinElevationDegrees * MathF.PI / 180f) - 1e-4f, $"too flat: {d}");

        var steep = FlareGunRules.LaunchDirection(0.2f, 1f, 0.1f);
        float len = MathF.Sqrt((0.2f * 0.2f) + 1f + (0.1f * 0.1f));
        Assert.Equal(1f / len, steep.Y, 4);
    }

    // ---------------- The shot ----------------

    [Fact]
    public void AShotAimedFlat_RisesSteeply_BurstsInTheOpenSky_AndCostsEnergyAndTheReload()
    {
        var server = Started("flare_shot", out var transport);
        var s = Shooter(server, "Sparky");
        float energy = s.State.SuitEnergy;
        var eye = Eye(s);

        server.UseGadgetForTest("Sparky", Gun, new Vector3f(eye.X + 5f, eye.Y, eye.Z)); // aimed flat ahead

        var fx = Assert.Single(Fireworks(transport, s.ConnectionId));
        Assert.True(fx.Outcome);
        Assert.True(fx.Hit, "open sky: the big burst");
        Assert.NotEqual(0, fx.Seed);
        var span = new Vector3f(fx.ToX - eye.X, fx.ToY - eye.Y, fx.ToZ - eye.Z);
        float dist = MathF.Sqrt((span.X * span.X) + (span.Y * span.Y) + (span.Z * span.Z));
        Assert.InRange(dist, FlareGunRules.BurstMinDistance - 0.5f, FlareGunRules.BurstMaxDistance + 0.5f);
        Assert.True(span.Y / dist >= MathF.Sin(55f * MathF.PI / 180f), "the shot left flatter than the clamp and its spread allow");
        Assert.Equal(energy - 5f, s.State.SuitEnergy);
        Assert.InRange(server.GadgetCooldownForTest("Sparky", Gun), 9.5, 10.0);
        Assert.DoesNotContain(transport.Sent, x => x.Msg is ActionRejected);
    }

    [Fact]
    public void ARoofOverhead_StopsTheRocket_WithAPopJustBelowIt()
    {
        var server = Started("flare_roof", out var transport);
        var s = Shooter(server, "Sparky");
        var stone = _content.GetBlock("stone")!.NumericId;
        for (int x = 12; x <= 18; x++)
            for (int z = 7; z <= 13; z++)
            {
                server.World.SetBlock(new Vector3i(x, 47, z), stone);
            }

        server.UseGadgetForTest("Sparky", Gun, new Vector3f(15.5f, 60f, 10.5f));

        var fx = Assert.Single(Fireworks(transport));
        Assert.False(fx.Hit, "a roof stopped it: the small pop");
        Assert.InRange(fx.ToY, 41.5f, 47f);
        Assert.Equal(stone, server.World.GetBlock(new Vector3i(15, 47, 10))); // the roof is untouched
    }

    [Fact]
    public void ASecondShotDuringTheReload_IsSwallowed()
    {
        var server = Started("flare_reload", out var transport);
        var s = Shooter(server, "Sparky");
        server.UseGadgetForTest("Sparky", Gun, new Vector3f(15.5f, 60f, 10.5f));
        float energy = s.State.SuitEnergy;

        server.UseGadgetForTest("Sparky", Gun, new Vector3f(15.5f, 60f, 10.5f));

        Assert.Single(Fireworks(transport));
        Assert.Equal(energy, s.State.SuitEnergy);
    }

    [Fact]
    public void AboardOrUnderWater_TheShotIsRefused_AndCostsNothing()
    {
        var server = Started("flare_refused", out var transport);
        var s = Shooter(server, "Sparky");
        float energy = s.State.SuitEnergy;

        s.State.AboardShip = true;
        server.UseGadgetForTest("Sparky", Gun, new Vector3f(15.5f, 60f, 10.5f));
        Assert.Contains(transport.Sent, x => x.Msg is ActionRejected { Reason: "@srv.flare.not_here" });

        s.State.AboardShip = false;
        var water = _content.GetBlock("water")!.NumericId;
        server.World.SetBlock(new Vector3i(15, 40, 10), water);
        server.World.SetBlock(new Vector3i(15, 41, 10), water);
        server.World.SetBlock(new Vector3i(15, 42, 10), water);
        server.UseGadgetForTest("Sparky", Gun, new Vector3f(15.5f, 60f, 10.5f));
        Assert.Contains(transport.Sent, x => x.Msg is ActionRejected { Reason: "@srv.flare.underwater" });

        Assert.Empty(Fireworks(transport));
        Assert.Equal(energy, s.State.SuitEnergy);
        Assert.Equal(0, server.GadgetCooldownForTest("Sparky", Gun));
    }

    // ---------------- The audience and the signal ----------------

    [Fact]
    public void NearbyStrangersSeeIt_FarStrangersDoNot_AnAllyAnywhereSeesIt_AndAloneGetsThePingAndVegasLine()
    {
        var server = Started("flare_audience", out var transport);
        var s = Shooter(server, "Sparky");
        var near = server.AddLocalPlayer("Nearby");
        near.State.AboardShip = false;
        near.State.Position = new Vector3f(115.5f, 40f, 10.5f); // ~100 blocks off
        var far = server.AddLocalPlayer("Faraway");
        far.State.AboardShip = false;
        far.State.Position = new Vector3f(515.5f, 40f, 10.5f); // ~500 blocks off
        var friend = server.AddLocalPlayer("Friend");
        friend.State.AboardShip = false;
        friend.State.Position = new Vector3f(515.5f, 40f, 30.5f);
        server.RequestAllianceForTest(s.State.PlayerId, friend.State.PlayerId);
        server.RespondAllianceForTest(friend.State.PlayerId, s.State.PlayerId, accept: true);
        Assert.True(server.AreAllied(s.State.PlayerId, friend.State.PlayerId));
        transport.Sent.Clear();

        server.UseGadgetForTest("Sparky", Gun, new Vector3f(15.5f, 60f, 10.5f));

        Assert.Single(Fireworks(transport, s.ConnectionId));
        Assert.Single(Fireworks(transport, near.ConnectionId));
        Assert.Empty(Fireworks(transport, far.ConnectionId));
        Assert.Single(Fireworks(transport, friend.ConnectionId));
        Assert.Equal(Fireworks(transport, s.ConnectionId)[0].Seed, Fireworks(transport, friend.ConnectionId)[0].Seed); // the same show

        bool VegaLine(BlocksBeyondTheStars.GameServer.PlayerSession p)
            => transport.Sent.Any(x => x.Conn == p.ConnectionId && x.Msg is ShipAiLine { LineKey: SvGameServer.FlareFriendLine } l && l.LineArg == "Sparky");
        Assert.True(VegaLine(friend));
        Assert.False(VegaLine(near));
        Assert.False(VegaLine(s));

        Assert.Contains(server.VisibleMarkersForTest(friend.State.PlayerId), m => m.Ping && m.OwnerId == s.State.PlayerId);
        Assert.DoesNotContain(server.VisibleMarkersForTest(near.State.PlayerId), m => m.Ping);
    }

    public void Dispose()
    {
        foreach (var r in _repos)
        {
            r.Dispose();
        }

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
