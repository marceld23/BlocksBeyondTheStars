// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Weather;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4677: a sandstorm leaves drifts of the world's own sand, through the weather snow's pass. A flat plain of sand high in the
/// air of a desert, the player at its middle; the wind blows toward +X unless a test turns it.
/// </summary>
public sealed class SandstormDriftTests
{
    private const int Cx = NpcLifeWorld.Cx, Cz = NpcLifeWorld.Cz;

    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>The plain on a world of this type. <paramref name="ground"/> = what it is made of.</summary>
    private static NpcLifeWorld Plain(string name, string planet = "desert", string ground = "sand", string weather = "storm")
    {
        var w = new NpcLifeWorld(Content, "sand_" + name, configure: c => c.StartPlanet = planet);
        for (int dx = -24; dx <= 24; dx++)
            for (int dz = -24; dz <= 24; dz++)
            {
                w.Server.World.SetBlock(new Vector3i(Cx + dx, w.PadY, Cz + dz), w.Block(ground));
            }

        Weather(w, weather);
        return w;
    }

    private static void Weather(NpcLifeWorld w, string state, float wind = 0f)
    {
        w.Server.SetWeatherForTest(state);
        w.Server.WeatherSimForTest.WindDirection = wind;
    }

    private static void Calm(NpcLifeWorld w) => Weather(w, "heatwave"); // an event: the same sky everywhere, nothing falls

    private static void Passes(NpcLifeWorld w, int count)
    {
        for (int i = 0; i < count; i++)
        {
            w.Server.WeatherDepositPassForTest();
        }
    }

    private static void Rock(NpcLifeWorld w, int x, int z, string block = "stone")
        => w.Server.World.SetBlock(new Vector3i(x, w.Feet, z), w.Block(block)); // no owner: the world's own

    private static ushort At(NpcLifeWorld w, Vector3i cell) => w.Server.World.GetBlock(cell).Value;

    private static ushort Sand => Content.GetBlock("sand")!.NumericId.Value;

    private static bool MayLie(NpcLifeWorld w, int x, int z) => w.Server.SandSurfaceForTest(x, w.Feet, z, out _);

    private static List<Vector3i> DriftsOnThePlain(NpcLifeWorld w)
        => w.Server.SandDriftsForTest.Keys.Where(c => c.Y == w.Feet && Math.Abs(c.X - Cx) <= 24 && Math.Abs(c.Z - Cz) <= 24).ToList();

    // ---------------- laying ----------------

    [Fact]
    public void ASandstorm_LaysTonguesBehindARidge_AndNoBlanket()
    {
        using var w = Plain("ridge");
        int ridge = Cx + 8;
        for (int z = Cz - 20; z <= Cz + 20; z++)
        {
            Rock(w, ridge, z);
        }

        Passes(w, 400); // far longer than any storm
        var drifts = DriftsOnThePlain(w);
        Assert.NotEmpty(drifts);
        Assert.All(drifts, c => Assert.Equal(Sand, At(w, c)));

        int lee = drifts.Count(c => c.X > ridge && c.X <= ridge + 4);
        int luff = drifts.Count(c => c.X < ridge && c.X >= ridge - 4);
        Assert.True(lee >= 20, $"only {lee} cells in the lee of the ridge");
        Assert.True(lee > luff * 3, $"{lee} cells behind the ridge, {luff} in front of it");
        Assert.True(lee < 4 * 41, "ragged tongues, no even strip");
        Assert.True(drifts.Count < 49 * 49 / 5, $"{drifts.Count} cells: that is a blanket");
        Assert.DoesNotContain(w.Server.SandDriftsForTest.Keys, c => At(w, new Vector3i(c.X, c.Y + 1, c.Z)) == Sand && w.Server.SandDriftsForTest.ContainsKey(new Vector3i(c.X, c.Y + 1, c.Z)));
    }

    /// <summary>Not the flat plain but the ground as it is generated, sand or rock: a five-minute storm around a player who
    /// stands still.</summary>
    [Theory]
    [InlineData("desert")]
    [InlineData("arch_lands")]
    [InlineData("sol_mars")]
    public void OnARealWorld_AStormLeavesDrifts_OnAFifthOfTheGroundAtMost(string planet)
    {
        using var w = Plain("real_" + planet, planet);
        var seen = new List<int>();
        for (int x0 = 300; x0 <= 2400; x0 += 700)
        {
            w.Player.State.Position = new Vector3f(x0 + 0.5f, LoadGround(w, x0, 300) + 1, 300.5f);
            int before = w.Server.SandDriftsForTest.Count;
            Passes(w, 150);
            seen.Add(w.Server.SandDriftsForTest.Count - before);
        }

        string told = string.Join(", ", seen) + " cells on 45 × 45 columns each";
        Assert.True(seen.Count(n => n >= 20) >= 3, told);
        Assert.True(seen.All(n => n <= 45 * 45 / 5), told);
    }

    /// <summary>Loads the ground around a place, as a client's view does, and returns its height at the middle.</summary>
    private static int LoadGround(NpcLifeWorld w, int x0, int z0)
    {
        int middle = 0;
        for (int dx = -30; dx <= 30; dx++)
            for (int dz = -30; dz <= 30; dz++)
            {
                int y = 200;
                while (w.Server.World.GetBlock(new Vector3i(x0 + dx, y, z0 + dz)).IsAir)
                {
                    y--;
                }

                middle = dx == 0 && dz == 0 ? y : middle;
            }

        return middle;
    }

    [Fact]
    public void TheDriftsLieOnTheSideTheWindBlowsTo_AndTheClientsHearNoBuilding()
    {
        using var w = Plain("wind");
        int ridge = Cx - 8;
        for (int z = Cz - 20; z <= Cz + 20; z++)
        {
            Rock(w, ridge, z);
        }

        Weather(w, "storm", wind: MathF.PI); // toward -X
        w.Transport.Sent.Clear();
        Passes(w, 200);
        var drifts = DriftsOnThePlain(w);
        int west = drifts.Count(c => c.X < ridge && c.X >= ridge - 4), east = drifts.Count(c => c.X > ridge && c.X <= ridge + 4);
        Assert.True(west > 10 && west > east * 3, $"{west} west, {east} east");

        var told = w.Transport.Sent.Select(s => s.Msg).OfType<BlockChanged>().Where(m => m.Block == Sand).ToList();
        Assert.NotEmpty(told);
        Assert.All(told, m => Assert.True(m.Moved));
    }

    [Fact]
    public void OnePass_KeepsTheSnowsBudget_AndNobodyIsBuried()
    {
        using var w = Plain("budget");
        for (int x = Cx - 20; x <= Cx + 20; x += 5)
            for (int z = Cz - 20; z <= Cz + 20; z++)
            {
                Rock(w, x, z);
            }

        var feet = w.Player.State.Position.ToBlock();
        for (int pass = 0; pass < 150; pass++)
        {
            int before = w.Server.SandDriftsForTest.Count;
            Passes(w, 1);
            Assert.InRange(w.Server.SandDriftsForTest.Count - before, 0, 8);
        }

        Assert.NotEmpty(DriftsOnThePlain(w));
        Assert.DoesNotContain(DriftsOnThePlain(w), c => Math.Abs(c.X - feet.X) <= 2 && Math.Abs(c.Z - feet.Z) <= 2);
    }

    [Theory]
    [InlineData("sol_mars", "red_sand", "storm", "red_sand")] // Mars blows red dust
    [InlineData("desert", "sand", "gale", null)]              // grit in the air is no sandstorm
    [InlineData("desert", "sand", "heatwave", null)]
    [InlineData("rocky", "sand", "storm", null)]              // no world of sand: its rain is rain
    [InlineData("desert", "stone", "storm", null)]            // a stone floor that was laid, not grown
    public void OnlyASandstorm_OnAWorldOfLooseGround_LeavesDrifts(string planet, string ground, string weather, string? laid)
    {
        using var w = Plain("kinds_" + planet + ground + weather, planet, ground, weather);
        for (int z = Cz - 20; z <= Cz + 20; z++)
        {
            Rock(w, Cx + 6, z, "granite");
        }

        Passes(w, 60);
        var drifts = DriftsOnThePlain(w);
        Assert.Empty(w.Server.WeatherDepositCellsForTest);
        if (laid is null)
        {
            Assert.Empty(drifts);
            return;
        }

        Assert.NotEmpty(drifts);
        Assert.All(drifts, c => Assert.Equal(Content.GetBlock(laid)!.NumericId.Value, At(w, c)));
    }

    // ---------------- carrying away ----------------

    [Fact]
    public void AfterTheStorm_TheWindTakesTheDriftsBitByBit_AndOnlyThem()
    {
        using var w = Plain("away");
        for (int z = Cz - 20; z <= Cz + 20; z++)
        {
            Rock(w, Cx + 8, z);
        }

        Passes(w, 150);
        var drifts = w.Server.SandDriftsForTest.Keys.ToList();
        var own = new Vector3i(Cx - 10, w.Feet, Cz - 10);
        w.Server.World.SetBlock(own, w.Block("sand"), owner: NpcLifeWorld.Owner);

        Calm(w);
        Passes(w, 20); // 40 s: nothing yet
        Assert.Equal(drifts.Count, w.Server.SandDriftsForTest.Count);
        Passes(w, 40); // two minutes: some
        Assert.InRange(w.Server.SandDriftsForTest.Count, 1, drifts.Count - 1);
        Passes(w, 120); // within six minutes all of them
        Assert.Empty(w.Server.SandDriftsForTest);
        Assert.All(drifts, c => Assert.True(w.Server.World.GetBlock(c).IsAir));
        Assert.All(drifts.Where(c => c.Y == w.Feet), c => Assert.Equal(Sand, At(w, new Vector3i(c.X, c.Y - 1, c.Z)))); // the old ground
        Assert.Equal(Sand, At(w, own));
    }

    [Fact]
    public void AfterARestart_TheWindStillTakesThem()
    {
        using var w = Plain("restart");
        var cell = new Vector3i(Cx + 6, w.Feet, Cz);
        w.Server.DepositSandForTest(cell, 10);
        w.Restart();
        Assert.Equal(new[] { cell }, w.Server.SandDriftsForTest.Keys);
        Assert.Empty(w.Server.WeatherDepositCellsForTest); // told apart from the snow by its block
        Assert.Equal(Sand, At(w, cell));

        Calm(w);
        Passes(w, 6);
        Assert.Empty(w.Server.SandDriftsForTest);
        Assert.True(w.Server.World.GetBlock(cell).IsAir);

        w.Restart();
        Assert.Empty(w.Server.SandDriftsForTest);
        Assert.True(w.Server.World.GetBlock(cell).IsAir);
    }

    [Fact]
    public void ADriftInAnUnloadedChunk_WaitsUntilSomebodyComesBack_AndMakesRoomFromTheStore()
    {
        using var w = Plain("unloaded");
        var cell = new Vector3i(Cx + 20, w.Feet, Cz);
        w.Server.DepositSandForTest(cell, 2);
        w.Server.World.ForgetChunksIn(cell, cell);
        Calm(w);
        Passes(w, 5);
        Assert.Contains(cell, w.Server.SandDriftsForTest.Keys);
        Assert.False(w.Server.World.IsChunkLoaded(WorldConstants.WorldToChunk(cell)), "the wind loads nothing");
        Assert.Equal(Sand, At(w, cell)); // somebody comes back
        Passes(w, 1);
        Assert.True(w.Server.World.GetBlock(cell).IsAir);

        var far = new Vector3i(Cx + 200, w.Feet, Cz);
        w.Server.DepositSandForTest(far, 60);
        w.Server.World.ForgetChunksIn(far, far);
        w.Server.MakeRoomForSandForTest(0);
        Assert.Empty(w.Server.SandDriftsForTest);
        Assert.True(w.Server.World.GetBlock(far).IsAir);
    }

    [Fact]
    public void ADriftSomethingStandsOn_StaysUntilItIsFree()
    {
        using var w = Plain("held");
        var torch = new Vector3i(Cx + 6, w.Feet, Cz);
        var under = new Vector3i(Cx - 6, w.Feet, Cz);
        w.Server.DepositSandForTest(torch, 2);
        w.Server.DepositSandForTest(under, 2);
        var onTop = new Vector3i(torch.X, torch.Y + 1, torch.Z);
        w.Server.World.SetBlock(onTop, w.Block("torch"), owner: NpcLifeWorld.Owner);
        w.Player.State.Position = new Vector3f(under.X + 0.5f, under.Y + 1, under.Z + 0.5f);

        Calm(w);
        Passes(w, 5);
        Assert.Equal(Sand, At(w, torch));
        Assert.Equal(Sand, At(w, under));

        w.Server.World.SetBlock(onTop, BlockId.Air, owner: NpcLifeWorld.Owner);
        w.Player.State.Position = new Vector3f(Cx + 0.5f, w.Feet, Cz + 0.5f);
        Passes(w, 1);
        Assert.Empty(w.Server.SandDriftsForTest);
    }

    [Fact]
    public void ADriftThatHoldsATorchAVineOrAPosterOnItsSide_StaysUntilItIsFree()
    {
        using var w = Plain("held_side");
        var torch = new Vector3i(Cx + 6, w.Feet, Cz);
        var vine = new Vector3i(Cx + 12, w.Feet, Cz);
        var poster = new Vector3i(Cx - 8, w.Feet, Cz);
        var besideAHeldVine = new Vector3i(Cx + 12, w.Feet, Cz + 8);
        foreach (var cell in new[] { torch, vine, poster, besideAHeldVine })
        {
            w.Server.DepositSandForTest(cell, 2);
        }

        var torchAt = new Vector3i(torch.X + 1, torch.Y, torch.Z);
        SideTorch(w, torchAt);
        var vineAt = new Vector3i(vine.X + 1, vine.Y, vine.Z);
        w.Server.World.SetBlock(vineAt, w.Block("flora_ledgevine"), owner: NpcLifeWorld.Owner);
        Rock(w, besideAHeldVine.X + 2, besideAHeldVine.Z);
        var wildVine = new Vector3i(besideAHeldVine.X + 1, w.Feet, besideAHeldVine.Z);
        w.Server.World.SetBlock(wildVine, w.Block("flora_ledgevine"));
        HangPoster(w, poster);

        Calm(w);
        Passes(w, 5);
        Assert.Equal(new[] { poster, torch, vine }, w.Server.SandDriftsForTest.Keys.OrderBy(c => c.X));
        Assert.Equal(w.Block("torch").Value, At(w, torchAt));
        Assert.Equal(w.Block("flora_ledgevine").Value, At(w, vineAt));
        Assert.Equal(w.Block("flora_ledgevine").Value, At(w, wildVine)); // the rock behind it holds it
        int id = Assert.Single(w.Server.WorldPostersForTest()).Id;

        w.Server.World.SetBlock(torchAt, BlockId.Air, owner: NpcLifeWorld.Owner);
        w.Server.World.SetBlock(vineAt, BlockId.Air, owner: NpcLifeWorld.Owner);
        w.Server.RemovePosterForTest(w.Player, new RemovePosterIntent { Id = id });
        Passes(w, 1);
        Assert.Empty(w.Server.SandDriftsForTest);
    }

    [Fact]
    public void TheLimit_LeavesADriftSomethingNeeds_LoadedOrNot()
    {
        using var w = Plain("held_limit");
        var cells = Enumerable.Range(0, 6).Select(i => new Vector3i(Cx + 200 + (i * 32), w.Feet + 60, Cz)).ToArray(); // clear of any hill
        foreach (var cell in cells)
        {
            w.Server.DepositSandForTest(cell, 60);
        }

        // 0 + 3: a block on top, 1 + 4: a torch on the side, 2 + 5: nothing. The first three stay loaded.
        foreach (int i in new[] { 0, 3 })
        {
            w.Set(cells[i].X, cells[i].Y + 1, cells[i].Z, "stone");
        }

        foreach (int i in new[] { 1, 4 })
        {
            SideTorch(w, new Vector3i(cells[i].X + 1, cells[i].Y, cells[i].Z));
        }

        foreach (int i in new[] { 0, 1, 2 })
        {
            LoadBeside(w, cells[i]);
        }

        foreach (int i in new[] { 3, 4, 5 })
        {
            w.Server.World.ForgetChunksIn(cells[i], cells[i]);
        }

        w.Server.MakeRoomForSandForTest(0);
        Assert.Equal(new[] { cells[0], cells[1], cells[3], cells[4] }, w.Server.SandDriftsForTest.Keys.OrderBy(c => c.X));
        Assert.False(w.Server.World.IsChunkLoaded(WorldConstants.WorldToChunk(cells[4])), "the check loads nothing");
        Assert.All(cells, c => Assert.Equal(c == cells[2] || c == cells[5] ? BlockId.AirValue : Sand, At(w, c)));
        Assert.Equal(w.Block("torch").Value, At(w, new Vector3i(cells[1].X + 1, cells[1].Y, cells[1].Z)));
    }

    /// <summary>A player's torch on the +X side of the block to its left.</summary>
    private static void SideTorch(NpcLifeWorld w, Vector3i at)
        => w.Server.World.SetBlock(at, w.Block("torch"), shape: PropShapes.LightForm("torch", ShapeCode.FaceFromDirection(1, 0, 0), _ => true), owner: NpcLifeWorld.Owner);

    private static void LoadBeside(NpcLifeWorld w, Vector3i cell)
    {
        foreach (var (dx, dy, dz) in new[] { (0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1) })
        {
            w.Server.World.GetBlock(new Vector3i(cell.X + dx, cell.Y + dy, cell.Z + dz));
        }
    }

    /// <summary>The owner hangs a poster on the west side of a drift, then goes back to the middle.</summary>
    private static void HangPoster(NpcLifeWorld w, Vector3i drift)
    {
        w.Player.State.Inventory.Add("poster", 1, 16);
        w.Player.State.Position = new Vector3f(drift.X - 1.5f, w.Feet, drift.Z + 0.5f);
        w.Server.PlacePosterForTest(w.Player, new PlacePosterIntent
        {
            Frame = string.Empty,
            X = drift.X,
            Y = drift.Y,
            Z = drift.Z,
            Face = ShapeCode.FaceFromDirection(-1, 0, 0),
            W = 1,
            H = 1,
            Palette = PosterFormatTests.Palette(),
            Pixels = PosterFormatTests.Pixels(1, 1),
        });
        Assert.Single(w.Server.WorldPostersForTest());
    }

    // ---------------- what a player touched ----------------

    [Fact]
    public void ADriftDugAway_GivesItsSandOnce_AndNoneComesBackThere()
    {
        using var w = Plain("dug");
        var cell = new Vector3i(Cx + 5, w.Feet, Cz);
        for (int z = Cz - 6; z <= Cz + 6; z++)
        {
            Rock(w, cell.X - 1, z);
        }

        Assert.True(MayLie(w, cell.X, cell.Z));
        w.Server.DepositSandForTest(cell, 100);
        w.Player.State.Position = new Vector3f(cell.X + 1.5f, w.Feet, cell.Z + 0.5f);
        w.Player.State.Inventory.SetSlot(0, new ItemStack("basic_drill", 1));
        w.Server.MineBlock(NpcLifeWorld.Owner, cell.X, cell.Y, cell.Z);
        Assert.True(w.Server.World.GetBlock(cell).IsAir);
        Assert.Equal(1, w.Player.State.Inventory.CountOf("sand"));
        Assert.Empty(w.Server.SandDriftsForTest);

        w.Player.State.Position = new Vector3f(Cx - 5f, w.Feet, Cz);
        Passes(w, 300);
        Assert.NotEmpty(w.Server.SandDriftsForTest);
        Assert.DoesNotContain(w.Server.SandDriftsForTest.Keys, c => Math.Abs(c.X - cell.X) <= 2 && Math.Abs(c.Z - cell.Z) <= 2);
    }

    [Fact]
    public void ADriftAPlayerDyed_IsTheirs()
    {
        using var w = Plain("dyed");
        var cell = new Vector3i(Cx + 5, w.Feet, Cz);
        w.Server.DepositSandForTest(cell, 2);
        w.Server.World.SetBlock(cell, w.Block("sand"), tint: 0x336699, owner: NpcLifeWorld.Owner);
        Assert.Empty(w.Server.SandDriftsForTest);
        Calm(w);
        Passes(w, 5);
        Assert.Equal(Sand, At(w, cell));
    }

    [Fact]
    public void ADriftThatFell_IsStillADrift()
    {
        using var w = Plain("fell");
        var ledge = new Vector3i(Cx + 6, w.Feet + 5, Cz);
        w.Server.World.SetBlock(new Vector3i(ledge.X, ledge.Y - 1, ledge.Z), w.Block("stone"));
        w.Server.DepositSandForTest(ledge, 2);
        w.Server.World.SetBlock(new Vector3i(ledge.X, ledge.Y - 1, ledge.Z), BlockId.Air);
        w.Server.WakeGranularForTest(ledge.X, ledge.Y, ledge.Z);
        for (int i = 0; i < 20; i++)
        {
            w.Server.Tick(0.1);
        }

        var landed = new Vector3i(ledge.X, w.Feet, ledge.Z);
        Assert.Contains(landed, w.Server.SandDriftsForTest.Keys);
        Calm(w);
        Passes(w, 5);
        Assert.True(w.Server.World.GetBlock(landed).IsAir);
    }

    // ---------------- the places that stay free ----------------

    [Fact]
    public void NoDrift_OnOrBesideWhatAPlayerBuilt_OnRoads_OnWater_OrUnderARoof()
    {
        using var w = Plain("free");
        int x = Cx + 12, z = Cz;
        Assert.True(MayLie(w, x, z), "open sand takes a drift");

        w.Set(x, w.PadY, z - 12, "stone");
        Assert.False(MayLie(w, x, z - 12), "a player's floor");
        w.Set(x, w.Feet, z - 6, "stone");
        Assert.False(MayLie(w, x, z - 6), "the top of a player's wall");
        Assert.False(MayLie(w, x + 2, z - 6), "beside a player's wall");
        Assert.True(MayLie(w, x + 3, z - 6), "a little further off");
        w.Set(x, w.PadY, z + 6, "sand");
        Assert.False(MayLie(w, x, z + 6), "sand a player put there");

        foreach (string block in new[] { "stone", "water", "mud", "flora_cactus" })
        {
            w.Server.World.SetBlock(new Vector3i(x + 8, w.PadY, z), w.Block(block));
            Assert.False(MayLie(w, x + 8, z), "on " + block);
        }

        w.Server.World.SetBlock(new Vector3i(x + 6, w.Feet, z), w.Block("flora_cactus"));
        Assert.False(MayLie(w, x + 6, z), "in the place of a plant");
        w.Server.World.SetBlock(new Vector3i(x - 4, w.Feet + 5, z), w.Block("stone"));
        Assert.False(MayLie(w, x - 4, z), "under a roof");
        w.Server.DepositSandForTest(new Vector3i(x, w.Feet, z), 60);
        Assert.False(MayLie(w, x, z), "one block high, never on a drift");
    }

    [Fact]
    public void NoDrift_InABase_OrInAVillage()
    {
        using var w = Plain("places");
        Assert.True(MayLie(w, Cx + 4, Cz));
        w.FoundBase();
        Assert.False(MayLie(w, Cx + 4, Cz), "the base's own ground");

        using var v = Plain("village");
        int ox = Cx + 4, oz = Cz - 4;
        v.Server.StampSettlementForTest("stone_roundhouse_home", ox, v.PadY, oz);
        int asked = 0;
        for (int x = ox; x < ox + 9; x++)
            for (int z = oz; z < oz + 9; z++)
            {
                if (v.Server.World.GetBlock(new Vector3i(x, v.Feet, z)).IsAir)
                {
                    v.Server.World.SetBlock(new Vector3i(x, v.PadY, z), v.Block("sand")); // even where its ground is sand
                    asked++;
                    Assert.False(MayLie(v, x, z), $"in the village at {x}/{z}");
                }
            }

        Assert.True(asked > 0);
    }

    [Fact]
    public void NoDrift_OnALandingPad()
    {
        using var w = Plain("pad");
        for (int r = 0; r < 400; r += 4)
            for (int x = -r; x <= r; x += 4)
                foreach (int z in new[] { -r, r })
                {
                    if (!w.Server.IsOnLandingPadForTest(x, z))
                    {
                        continue;
                    }

                    int top = 200;
                    while (w.Server.World.GetBlock(new Vector3i(x, top, z)).IsAir)
                    {
                        top--;
                    }

                    w.Server.World.SetBlock(new Vector3i(x, top, z), w.Block("sand"));
                    Assert.False(w.Server.SandSurfaceForTest(x, top + 1, z, out _));
                    return;
                }

        Assert.Fail("the world has no landing pad near its middle");
    }

    // ---------------- the shape, and what a sandstorm is ----------------

    [Fact]
    public void ATongue_PointsWithTheWind_TheTipGoesFirst()
    {
        Assert.Equal(new[] { (0, 0), (1, 0), (2, 0), (3, 0), (1, 1) }, SandDriftShape.Tongue(0f, 4));
        Assert.Equal(new[] { (0, 0), (0, -1) }, SandDriftShape.Tongue(-MathF.PI / 2, 2));
        Assert.Empty(SandDriftShape.Tongue(1f, 0));
        Assert.True(SandDriftShape.LifeSeconds(0, 4, 0.5) > SandDriftShape.LifeSeconds(3, 4, 0.5));
        Assert.InRange(SandDriftShape.LifeSeconds(0, SandDriftShape.MaxLength, 1.0), 60, 300);

        var lengths = Enumerable.Range(0, 2000).Select(i => SandDriftShape.LeeLength(i % 50, i / 50)).ToList();
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, lengths.Distinct().OrderBy(l => l));
        int free = Enumerable.Range(0, 10000).Count(i => SandDriftShape.FreeLength(i % 100, i / 100) > 0);
        Assert.InRange(free, 40, 200);
    }

    [Theory]
    [InlineData("desert", "storm", true)]
    [InlineData("desert", "rain", true)]
    [InlineData("desert", "clouds", false)]
    [InlineData("desert", "gale", false)]
    [InlineData("sol_mars", "storm", true)]
    [InlineData("sol_mars", "gale", false)]
    [InlineData("archipelago", "storm", false)]
    public void WhatCountsAsASandstorm(string planet, string state, bool storm)
    {
        var type = Content.GetPlanet(planet)!;
        Assert.Equal(storm, WeatherProjection.IsSandstorm(state, type, WeatherProjection.Precipitation(state, type, 25f, null)));
    }
}
