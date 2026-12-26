// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4707 on the server: a dense bed of water plants in water one cell deep is under water for breathing, and a plant taken out of
/// it leaves the pond's water instead of a hole of air. Everything stands high in the empty air column (y ≥ 120).
/// </summary>
public sealed class WaterPlantPickTests : IDisposable
{
    private const int FloorY = 120;
    private const int Y = FloorY + 1; // the one level of water
    private const int Half = 4;       // the pond: 9 × 9 cells between stone walls

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_waterpick_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private BlockId Id(string key) => _content.GetBlock(key)!.NumericId;

    private string KeyAt(SvGameServer server, Vector3i cell) => _content.BlockById(server.World.GetBlock(cell))?.Key ?? "air";

    /// <summary>A walled sand floor, filled with water when <paramref name="pond"/>, and a diver within reach of its middle.</summary>
    private SvGameServer Basin(out SqliteWorldRepository repo, out PlayerSession diver, bool pond = true)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, "waterpick"));
        var config = new ServerConfig { WorldName = "waterpick", Seed = 7, StartPlanet = "jungle", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        server.SeasonsOffForTest = true;
        for (int x = -Half - 1; x <= Half + 1; x++)
            for (int z = -Half - 1; z <= Half + 1; z++)
            {
                bool wall = Math.Abs(x) > Half || Math.Abs(z) > Half;
                server.World.SetBlock(new Vector3i(x, FloorY - 1, z), Id("stone"));
                server.World.SetBlock(new Vector3i(x, FloorY, z), Id(wall ? "stone" : "sand"));
                server.World.SetBlock(new Vector3i(x, Y, z), wall ? Id("stone") : pond ? Id("water") : BlockId.Air);
            }

        diver = server.AddLocalPlayer("Diver");
        diver.State.AboardShip = false;
        diver.State.Position = new Vector3f(1.5f, Y + 1f, 0.5f);
        return server;
    }

    private void Bed(SvGameServer server, string plant, int half)
    {
        for (int x = -half; x <= half; x++)
            for (int z = -half; z <= half; z++)
            {
                server.World.SetBlock(new Vector3i(x, Y, z), Id(plant));
            }
    }

    private int Count(SvGameServer server, string key)
    {
        int n = 0;
        for (int x = -Half; x <= Half; x++)
            for (int z = -Half; z <= Half; z++)
                for (int y = FloorY; y <= Y + 2; y++)
                {
                    n += KeyAt(server, new Vector3i(x, y, z)) == key ? 1 : 0;
                }

        return n;
    }

    private static void Run(SvGameServer server, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.25)
        {
            server.TickForTest(0.25);
        }
    }

    [Theory]
    [InlineData("flora_coral", PlayerModeOverride.Survival)]
    [InlineData("flora_seagrass", PlayerModeOverride.Survival)]
    [InlineData("flora_kelp", PlayerModeOverride.Creative)]
    [InlineData(GrowthForms.FingerCoralKey, PlayerModeOverride.Creative)]
    public void APlantPickedInsideAWetBed_LeavesWater_ThatStaysPartOfThePond(string plant, PlayerModeOverride mode)
    {
        var server = Basin(out var repo, out var diver);
        using (repo)
        {
            diver.State.ModeOverride = mode;
            Bed(server, plant, 2);
            Run(server, 1);
            int water = Count(server, "water"), plants = Count(server, plant);

            server.MineBlock("Diver", 0, Y, 0);
            Assert.Equal("water", KeyAt(server, new Vector3i(0, Y, 0)));
            Assert.False(server.IsPlacedFluidSourceForTest(0, Y, 0), "the water left behind is the pond's, no endless source");
            Assert.False(server.IsFlowingFluidForTest(0, Y, 0));
            Assert.Equal(water + 1, Count(server, "water")); // its own cell, nothing else
            Assert.Equal(plants - 1, Count(server, plant));

            Run(server, 10);
            Assert.Equal(water + 1, Count(server, "water")); // it neither spreads nor drains
            Assert.Equal(0, server.ActiveFluidCountForTest);
        }
    }

    [Theory]
    [InlineData("flora_coral")]
    [InlineData("flora_seagrass")]
    public void APickedPlant_ComesBackIntoTheWaterItLeft_WithoutMakingMoreOfIt(string plant)
    {
        var server = Basin(out var repo, out _);
        using (repo)
        {
            Bed(server, plant, 2);
            int water = Count(server, "water");
            server.MineBlock("Diver", 0, Y, 0);
            for (int i = 0; i < 1300 && KeyAt(server, new Vector3i(0, Y, 0)) != plant; i++)
            {
                server.TickForTest(0.5);
            }

            Assert.Equal(plant, KeyAt(server, new Vector3i(0, Y, 0)));
            Assert.Equal(water, Count(server, "water")); // picked again and again, the pond holds what it held
            server.MineBlock("Diver", 0, Y, 0);
            Assert.Equal(water + 1, Count(server, "water"));
        }
    }

    [Fact]
    public void APlantPickedOnDryLand_LeavesAir()
    {
        var server = Basin(out var repo, out _, pond: false);
        using (repo)
        {
            Bed(server, "flora_coral", 2);
            server.MineBlock("Diver", 0, Y, 0);
            Assert.Equal("air", KeyAt(server, new Vector3i(0, Y, 0)));
            Run(server, 3);
            Assert.Equal(0, Count(server, "water"));
        }
    }

    [Fact]
    public void AnOrdinaryPlantInTheWater_LeavesAirAtOnce_AndThePondDecides()
    {
        var server = Basin(out var repo, out _);
        using (repo)
        {
            server.World.SetBlock(new Vector3i(0, Y, 0), Id("flora_fern"));
            int water = Count(server, "water");
            server.MineBlock("Diver", 0, Y, 0);
            Assert.Equal("air", KeyAt(server, new Vector3i(0, Y, 0)));
            Run(server, 5);
            Assert.Equal(water, Count(server, "water")); // finite water only moves (#2515)
        }
    }

    /// <summary>Flowing water is not the pond: the cell opens, and the automaton fills it with a flowing cell or leaves it.</summary>
    [Fact]
    public void APlantBetweenFlowingWater_LeavesAir_AndTheFlowTakesTheCell()
    {
        var server = Basin(out var repo, out _, pond: false);
        using (repo)
        {
            for (int x = -Half; x <= Half; x++) // a channel along x
            {
                server.World.SetBlock(new Vector3i(x, Y, -1), Id("stone"));
                server.World.SetBlock(new Vector3i(x, Y, 1), Id("stone"));
            }

            server.PlaceFluidSource("water", -3, Y, 0);
            Run(server, 4);
            Assert.True(server.IsFlowingFluidForTest(-1, Y, 0));
            server.World.SetBlock(new Vector3i(0, Y, 0), Id("flora_coral"));

            server.MineBlock("Diver", 0, Y, 0);
            Assert.Equal("air", KeyAt(server, new Vector3i(0, Y, 0)));
            Run(server, 3);
            Assert.Equal("water", KeyAt(server, new Vector3i(0, Y, 0)));
            Assert.True(server.IsFlowingFluidForTest(0, Y, 0));
            Assert.False(server.IsPlacedFluidSourceForTest(0, Y, 0));
        }
    }

    [Fact]
    public void TheGroundDugAwayUnderAPlantOfABed_LeavesWaterInItsCell()
    {
        var server = Basin(out var repo, out _);
        using (repo)
        {
            Bed(server, "flora_seagrass", 2);
            int water = Count(server, "water");
            server.MineBlock("Diver", 0, FloorY, 0);
            Run(server, 5);
            Assert.NotEqual("flora_seagrass", KeyAt(server, new Vector3i(0, Y, 0)));
            Assert.Equal("water", KeyAt(server, new Vector3i(0, FloorY, 0))); // it ran down into the hole
            Assert.Equal(water + 1, Count(server, "water"));
        }
    }

    /// <summary>Below the sea level every still water cell is an endless source. Corals in the mouth of a dry tunnel hold the sea
    /// back; the one at the dry end is wet through the bed, but picking it must not set a source at the tunnel's end.</summary>
    [Fact]
    public void ACoralPickedAtTheDryEndOfABed_LeavesTheTunnelBehindItDry()
    {
        var server = Basin(out var repo, out var diver);
        using (repo)
        {
            int y = server.World.Generator.SeaLevel(server.World.Planet) - 3;
            const int Sea = 3, Last = 10, End = 22; // water up to Sea, corals up to Last, air up to End
            for (int x = -1; x <= End + 1; x++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int z = -1; z <= 1; z++)
                    {
                        bool tunnel = x >= 0 && x <= End && dy == 0 && z == 0;
                        server.World.SetBlock(new Vector3i(x, y + dy, z), !tunnel ? Id(dy < 0 ? "sand" : "stone") : x <= Sea ? Id("water") : x <= Last ? Id("flora_coral") : BlockId.Air);
                    }

            Run(server, 2);
            Pick(Last);
            for (int x = Last; x <= End; x++)
            {
                Assert.Equal("air", KeyAt(server, new Vector3i(x, y, 0)));
            }

            Pick(Last - 2); // closed in between two corals: the sea stands there, as the picture shows it
            Assert.Equal("water", KeyAt(server, new Vector3i(Last - 2, y, 0)));
            Assert.Equal("air", KeyAt(server, new Vector3i(Last, y, 0)));

            void Pick(int x)
            {
                diver.State.Position = new Vector3f(x + 1.5f, y, 0.5f);
                server.MineBlock("Diver", x, y, 0);
                Assert.NotEqual("flora_coral", KeyAt(server, new Vector3i(x, y, 0)));
                Run(server, 5);
            }
        }
    }

    /// <summary>Under more water a picked plant stays picked, as it did when the water ran into its cell: no timer, so no sprout
    /// either.</summary>
    [Fact]
    public void AWaterPlantPickedInDeepWater_DoesNotComeBack()
    {
        var server = Basin(out var repo, out _);
        using (repo)
        {
            Bed(server, "flora_coral", 2);
            for (int x = -Half - 1; x <= Half + 1; x++)
                for (int z = -Half - 1; z <= Half + 1; z++)
                {
                    server.World.SetBlock(new Vector3i(x, Y + 1, z), Id(Math.Abs(x) > Half || Math.Abs(z) > Half ? "stone" : "water"));
                }

            server.MineBlock("Diver", 0, Y, 0);
            Assert.Equal("water", KeyAt(server, new Vector3i(0, Y, 0)));
            Assert.Empty(repo.ListFloraRegrow(server.World.LocationId));
        }
    }

    [Fact]
    public void TheGroundDugAwayUnderAPickedPlant_CancelsItsReturn_ThoughWaterStandsInItsCell()
    {
        var server = Basin(out var repo, out _);
        using (repo)
        {
            Bed(server, "flora_coral", 2);
            server.MineBlock("Diver", 0, Y, 0);
            Assert.Single(repo.ListFloraRegrow(server.World.LocationId));
            server.MineBlock("Diver", 0, FloorY, 0);
            Assert.Empty(repo.ListFloraRegrow(server.World.LocationId));
        }
    }

    /// <summary>The Blast Cube leaves water standing, so a bed keeps its water too; the terrain blaster blows the water out of its
    /// crater, plants and all.</summary>
    [Theory]
    [InlineData(1, "water")]
    [InlineData(int.MaxValue, "air")]
    public void ABlastInABed_TreatsTheWaterOfAPlantLikeThePondsOwn(int maxToolTier, string left)
    {
        var server = Basin(out var repo, out _);
        using (repo)
        {
            Bed(server, "flora_coral", 2);
            server.BlastCellForTest(new Vector3i(0, Y, 0), maxToolTier);
            server.BlastCellForTest(new Vector3i(Half, Y, Half), maxToolTier); // plain pond water
            Assert.Equal(left, KeyAt(server, new Vector3i(0, Y, 0)));
            Assert.Equal(left, KeyAt(server, new Vector3i(Half, Y, Half)));
        }
    }

    [Fact]
    public void AnAreaDrill_DoesNotScoopUpTheWaterThePlantAboveTheAimedBlockLeft()
    {
        var server = Basin(out var repo, out var diver);
        using (repo)
        {
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    server.World.SetBlock(new Vector3i(x, Y, z), Id(x == 0 && z == 0 ? "flora_coral" : "steel_wall")); // the coral's own basin …
                }

            server.World.SetBlock(new Vector3i(0, Y + 1, 0), Id("water")); // … with water above it
            diver.State.Inventory.SetSlot(6, new ItemStack("mining_beam", 1));
            diver.State.SelectedHotbarSlot = 6;
            diver.State.SuitEnergy = 100f;
            int before = diver.State.Inventory.CountOf("water");
            server.MineBlock("Diver", 0, FloorY, 0);
            Assert.True(server.World.GetBlock(new Vector3i(0, FloorY, 0)).IsAir);
            Assert.NotEqual("flora_coral", KeyAt(server, new Vector3i(0, Y, 0)));
            Assert.Equal("water", KeyAt(server, new Vector3i(0, Y, 0)));
            Assert.Equal(before, diver.State.Inventory.CountOf("water")); // the coral's cell gave a coral, no water on top
        }
    }

    /// <summary>Breathing (#1902): a head inside a lily mat is under water, a head above it is not.</summary>
    [Fact]
    public void AHeadInsideALilyMat_DrainsTheSuit_AndOneAboveItDoesNot()
    {
        var server = Basin(out var repo, out var diver);
        using (repo)
        {
            Bed(server, "flora_lily", 2);
            server.TickForTest(0.1);
            Assert.True(server.AtmosphereBreathable);

            float inside = Breathe(server, diver, headY: Y + 0.5f);
            float above = Breathe(server, diver, headY: Y + 1.5f);
            Assert.True(inside < 50f, $"in the middle of the mat the suit should drain (was {inside})");
            Assert.True(above > 50f, $"above the mat the tank fills again (was {above})");
        }
    }

    private static float Breathe(SvGameServer server, PlayerSession diver, float headY)
    {
        diver.State.Oxygen = 50f;
        for (int i = 0; i < 6; i++)
        {
            diver.State.Position = new Vector3f(0.5f, headY - 1.5f, 0.5f);
            server.TickForTest(0.5);
        }

        return diver.State.Oxygen;
    }

    /// <summary>The walking machines keep the old rule (#2554): a bed of corals in a ford is no deep water, and the plant in its
    /// middle still reads as standing on dry ground.</summary>
    [Fact]
    public void TheMachinesWadingDepth_IsUnchangedInABed()
    {
        var server = Basin(out var repo, out _);
        using (repo)
        {
            Bed(server, "flora_coral", 2);
            Assert.Equal(0, server.MachineWaterDepthForTest(0, 0, Y));
            Assert.Equal(0, server.MachineWaterDepthForTest(2, 0, Y));
            Assert.Equal(1, server.MachineWaterDepthForTest(2, 2, Y)); // the corner: two water sides
            Assert.Equal(1, server.MachineWaterDepthForTest(3, 0, Y)); // plain water
        }
    }
}
