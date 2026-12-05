// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The micro-fauna's rules for the land and the air (<see cref="MicroFaunaRules"/>, <see cref="MicroFaunaKinds"/>).
/// #4147: the roster used to switch on the planet type's KEY and knew eleven of them, so 47 of the 58 types with a sky
/// shared one generic list — butterflies on a glacier, on Mars, over Jupiter. The habitat now comes from the type's data.
/// #4148: fifteen more kinds. #4150: these rules moved out of the Unity assembly so the PR checks run them (they were
/// EditMode tests, which CI never runs). #2582: the gas giant keeps its own drifters.
/// </summary>
public sealed class MicroFaunaRulesTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    private static readonly MicroHabitat[] Living = Enum.GetValues<MicroHabitat>().Where(h => h != MicroHabitat.None).ToArray();

    private static readonly string?[] Seasons =
    {
        null, PlanetSeasons.Spring, PlanetSeasons.Summer, PlanetSeasons.Autumn, PlanetSeasons.Winter, PlanetSeasons.Wet, PlanetSeasons.Dry,
    };

    private static HashSet<string> Surface(MicroHabitat habitat, bool night, bool wet = false, bool freezing = false, string? season = null)
    {
        var into = new List<int>();
        MicroFaunaRules.SurfaceKinds(habitat, night, wet, freezing, season, into);
        return into.Select(i => MicroFaunaKinds.All[i].Key).ToHashSet(StringComparer.Ordinal);
    }

    private static MicroHabitat HabitatOf(string planetKey) => MicroFaunaRules.HabitatOf(Content.GetPlanet(planetKey));

    // ---------------------------------------------------------------- the kinds

    [Fact]
    public void TheKinds_AreTheSharedCatalogue()
    {
        // The server validates a micro-fauna scan against MicroFaunaCatalog — a kind missing there renders fine and is
        // rejected by every scan, silently.
        Assert.Equal(MicroFaunaCatalog.Keys.OrderBy(k => k, StringComparer.Ordinal),
            MicroFaunaKinds.All.Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(MicroFaunaKinds.All.Count, MicroFaunaKinds.All.Select(k => k.Key).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TheFirstKinds_KeepTheirPlacesAndTiles()
    {
        // Every world rolls which kinds it hosts by a kind's place in the list, so the kinds of before #4148 stay where
        // they were — a reordering would change the small life of every existing world.
        string[] legacy =
        {
            "butterfly", "bee", "dragonfly", "fly", "moth", "firefly", "beetle", "ant", "caterpillar", "worm", "snail", "spider",
            "fish", "tadpole", "waterbeetle", "strider", "glowworm", "prismwing", "crystalbeetle", "embermite", "ashhopper",
            "frostmite", "gasbag", "sporedrifter", "wisp", "sandskimmer", "glowplankton", "cavemoth",
        };
        // #4271: the two honey insects came last, after the water kinds of #4149.
        Assert.Equal(new[] { "honeyorb", "giantbee" }, MicroFaunaKinds.All.Skip(MicroFaunaKinds.All.Count - 2).Select(k => k.Key));
        int[] tiles = { 0, 4, 5, 3, 1, 2, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 28, 25, 26, 27 };
        Assert.Equal(MicroFaunaKinds.LegacyCount, legacy.Length);
        Assert.Equal(legacy, MicroFaunaKinds.All.Take(MicroFaunaKinds.LegacyCount).Select(k => k.Key));
        Assert.Equal(tiles, MicroFaunaKinds.All.Take(MicroFaunaKinds.LegacyCount).Select(k => k.Tile));
        Assert.Equal(-1, MicroFaunaKinds.Index("skyray")); // retired (#752)
        Assert.Equal(-1, MicroFaunaKinds.Index(null));
    }

    [Fact]
    public void EveryKind_HasItsOwnTileInTheAtlas_AndABodyUnlessItIsALight()
    {
        int tileCount = MicroFaunaKinds.AtlasColumns * MicroFaunaKinds.AtlasRows;
        Assert.Equal(MicroFaunaKinds.All.Count, MicroFaunaKinds.All.Select(k => k.Tile).Distinct().Count());
        Assert.All(MicroFaunaKinds.All, k =>
        {
            Assert.InRange(k.Tile, 0, tileCount - 1);
            Assert.NotEmpty(k.Palette);
            Assert.InRange(k.Size, 0.05f, 0.31f);
            if (k.Build == CritterBuild.None)
            {
                Assert.True(k.Glow, $"{k.Key} has no body, so it must be a light");
            }
        });

        // The six lights of before stay sprites; every new kind is a body.
        Assert.Equal(new[] { "embermite", "firefly", "glowplankton", "glowworm", "sporedrifter", "wisp" },
            MicroFaunaKinds.All.Where(k => k.Build == CritterBuild.None).Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal));
    }

    [Fact]
    public void TheAlwaysHostedKinds_AreTheFirstAquaticAndCaveKinds()
    {
        var always = Enumerable.Range(0, MicroFaunaKinds.All.Count).Where(MicroFaunaKinds.AlwaysHosted)
            .Select(i => MicroFaunaKinds.All[i].Key).OrderBy(k => k, StringComparer.Ordinal);
        Assert.Equal(new[] { "fish", "glowplankton", "glowworm", "strider", "tadpole", "waterbeetle" }, always);
    }

    // ---------------------------------------------------------------- the habitats

    [Theory]
    [InlineData("jungle", MicroHabitat.Tropical)]
    [InlineData("karst", MicroHabitat.Tropical)]
    [InlineData("swamp", MicroHabitat.Swamp)]
    [InlineData("varied", MicroHabitat.Temperate)]
    [InlineData("meadowlands", MicroHabitat.Temperate)]
    [InlineData("sol_earth", MicroHabitat.Temperate)]
    [InlineData("rocky", MicroHabitat.Barren)]
    [InlineData("flower_fields", MicroHabitat.Floral)]
    [InlineData("savanna", MicroHabitat.Savanna)]
    [InlineData("ocean", MicroHabitat.Shore)]
    [InlineData("coral_sea", MicroHabitat.Shore)]
    [InlineData("archipelago", MicroHabitat.Shore)]
    [InlineData("desert", MicroHabitat.Arid)]
    [InlineData("red_desert", MicroHabitat.Arid)]
    [InlineData("bone_desert", MicroHabitat.Arid)]
    [InlineData("ice", MicroHabitat.Cold)]
    [InlineData("glacier", MicroHabitat.Cold)]
    [InlineData("boreal", MicroHabitat.Cold)]
    [InlineData("highland", MicroHabitat.Cold)]
    [InlineData("titas", MicroHabitat.Cold)]          // an ashen flora theme at −100 °C: the cold wins
    [InlineData("crystal", MicroHabitat.Crystal)]
    [InlineData("crystal_living", MicroHabitat.Crystal)]
    [InlineData("sounder_world", MicroHabitat.Crystal)] // its faunaTheme "cold" dresses the animals; the climate is mild
    [InlineData("lava", MicroHabitat.Ember)]
    [InlineData("ashen", MicroHabitat.Ember)]
    [InlineData("toxica_maxima", MicroHabitat.Ashen)]
    [InlineData("fungal", MicroHabitat.Fungal)]
    [InlineData("corrupted", MicroHabitat.Alien)]
    [InlineData("gas_giant", MicroHabitat.Gas)]
    [InlineData("sol_jupiter", MicroHabitat.Gas)]
    [InlineData("sol_neptune", MicroHabitat.Gas)]
    [InlineData("sol_mars", MicroHabitat.None)]       // no flora, no creatures
    [InlineData("sol_venus", MicroHabitat.None)]
    [InlineData("toxic_world", MicroHabitat.None)]
    [InlineData("sol_moon", MicroHabitat.None)]       // airless
    [InlineData("asteroid", MicroHabitat.None)]
    [InlineData("orbital_station", MicroHabitat.None)]
    public void APlanetType_GetsItsHabitatFromItsData(string planetKey, MicroHabitat expected)
    {
        Assert.NotNull(Content.GetPlanet(planetKey));
        Assert.Equal(expected, HabitatOf(planetKey));
    }

    [Fact]
    public void EveryPlanetType_HostsLifeExactlyWhereItsDataSaysSo()
    {
        foreach (var (key, planet) in Content.Planets)
        {
            var habitat = MicroFaunaRules.HabitatOf(planet);
            bool dead = planet.SpaceSky || planet.Void
                || (planet.FloraDensity <= 0.0 && string.Equals(planet.CreatureAbundance, "none", StringComparison.OrdinalIgnoreCase));
            Assert.True(dead == (habitat == MicroHabitat.None), $"{key}: habitat {habitat}");
            Assert.True(dead == (MicroFaunaRules.Richness(habitat) <= 0f), $"{key}: richness {MicroFaunaRules.Richness(habitat)}");
            Assert.True(dead == (Surface(habitat, night: false).Count == 0), $"{key}: day roster");
            if (planet.IsGasWorld && !dead)
            {
                Assert.Equal(MicroHabitat.Gas, habitat);
            }
        }

        Assert.Equal(MicroHabitat.Temperate, MicroFaunaRules.HabitatOf(null)); // an unknown type: the plain roster, as before
    }

    [Fact]
    public void NoColdWorldGetsMeadowInsects_AndNoDesertGoesWithoutItsOwn()
    {
        // The showcase of #4147: these all had the generic roster.
        foreach (string cold in new[] { "glacier", "icecap", "frozen_ocean", "titas", "ice", "tundra" })
        {
            var day = Surface(HabitatOf(cold), night: false, freezing: true); // always under 0 °C there
            Assert.DoesNotContain("butterfly", day);
            Assert.DoesNotContain("bee", day);
            Assert.Contains("snowflea", day);
            Assert.Contains("frostmite", day);
        }

        foreach (string arid in new[] { "desert", "red_desert", "badlands", "dust_bowl", "sand_sea", "salt_flats", "arch_lands" })
        {
            Assert.Contains("sandskimmer", Surface(HabitatOf(arid), night: false));
            Assert.Contains("sandscorpion", Surface(HabitatOf(arid), night: true));
        }
    }

    // ---------------------------------------------------------------- the rosters

    [Fact]
    public void EveryLivingHabitat_HasARoster_InEveryCondition_OfLandKindsOnly()
    {
        foreach (var habitat in Living)
        {
            foreach (bool night in new[] { false, true })
                foreach (bool wet in new[] { false, true })
                    foreach (bool freezing in new[] { false, true })
                        foreach (string? season in Seasons)
                        {
                            var into = new List<int>();
                            MicroFaunaRules.SurfaceKinds(habitat, night, wet, freezing, season, into);
                            Assert.True(into.Count > 0, $"{habitat} night={night} wet={wet} freezing={freezing} season={season}");
                            Assert.All(into, i =>
                            {
                                var kind = MicroFaunaKinds.All[i];
                                // The crab walks the beach as well as the bed; no other aquatic kind is on a land roster.
                                Assert.True(!kind.Aquatic || kind.Key == "crab", $"{habitat}: {kind.Key} is an aquatic kind");
                                Assert.NotEqual(CritterMotion.Cling, kind.Motion);
                                Assert.True(kind.Time == CritterTime.Any || (kind.Time == CritterTime.Night) == night,
                                    $"{habitat}: {kind.Key} ({kind.Time}) on the {(night ? "night" : "day")} roster");
                            });
                        }
        }

        Assert.Empty(Surface(MicroHabitat.None, night: false));
        Assert.Empty(Surface(MicroHabitat.None, night: true, wet: true, freezing: true));
    }

    [Fact]
    public void EveryKind_LivesSomewhere()
    {
        // #4271: the honey orb and the giant bee live wherever the bee lives — on the worlds whose honey insect they are.
        int[] honeyKinds = { -1, MicroFaunaKinds.Index("honeyorb"), MicroFaunaKinds.Index("giantbee") };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var into = new List<int>();
        foreach (var habitat in Living)
        {
            foreach (bool night in new[] { false, true })
                foreach (bool wet in new[] { false, true })
                    foreach (bool freezing in new[] { false, true })
                        foreach (int honey in honeyKinds)
                        {
                            MicroFaunaRules.SurfaceKinds(habitat, night, wet, freezing, null, into, honey);
                            seen.UnionWith(into.Select(i => MicroFaunaKinds.All[i].Key));
                        }

            MicroFaunaRules.CaveKinds(habitat, into);
            seen.UnionWith(into.Select(i => MicroFaunaKinds.All[i].Key));
            foreach (var zone in Enum.GetValues<WaterZone>())
                foreach (bool sea in new[] { false, true })
                    foreach (bool dark in new[] { false, true })
                        foreach (bool night in new[] { false, true })
                        {
                            MicroFaunaWater.Kinds(habitat, zone, sea, dark, night, into);
                            seen.UnionWith(into.Select(i => MicroFaunaKinds.All[i].Key));
                        }
        }

        Assert.Equal(MicroFaunaKinds.All.Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal), seen.OrderBy(k => k, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheGasGiant_HasItsOwnRoster_DayAndNight_WetOrDry(bool night, bool wet)
    {
        // #2582: only its own drifters and the frost mite — and frost, which is its weather, changes nothing.
        string[] expected = night ? new[] { "frostmite", "gasbag", "sporedrifter", "wisp" } : new[] { "frostmite", "gasbag", "wisp" };
        Assert.Equal(expected, Surface(MicroHabitat.Gas, night, wet, freezing: true).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(expected, Surface(MicroHabitat.Gas, night, wet, freezing: false).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal("gasbag", MicroFaunaKinds.All[MicroFaunaRules.SignatureKind(MicroHabitat.Gas)].Key);
        Assert.InRange(MicroFaunaRules.Richness(MicroHabitat.Gas), 0.01f, MicroFaunaRules.Richness(MicroHabitat.Barren) - 0.01f);
    }

    [Fact]
    public void TheClassicWorlds_KeepTheirCoreKinds_AndTheirRichness()
    {
        var jungle = Surface(HabitatOf("jungle"), night: false);
        Assert.Contains("butterfly", jungle);
        Assert.Contains("beetle", jungle);
        Assert.Contains("dragonfly", jungle);
        Assert.Contains("firefly", Surface(HabitatOf("jungle"), night: true));
        Assert.Contains("prismwing", Surface(HabitatOf("crystal"), night: false));
        Assert.Contains("embermite", Surface(HabitatOf("lava"), night: true));
        Assert.Equal(1.3f, MicroFaunaRules.Richness(HabitatOf("jungle")));
        Assert.Equal(1.2f, MicroFaunaRules.Richness(HabitatOf("swamp")));
        Assert.Equal(1.0f, MicroFaunaRules.Richness(HabitatOf("savanna")));
        Assert.Equal(0.6f, MicroFaunaRules.Richness(HabitatOf("desert")));
        Assert.Equal(0.65f, MicroFaunaRules.Richness(HabitatOf("crystal")));
        Assert.Equal(0.5f, MicroFaunaRules.Richness(HabitatOf("lava")));
        Assert.Equal(0.4f, MicroFaunaRules.Richness(HabitatOf("ice")));
    }

    [Fact]
    public void RainAndFrost_GroundTheFliers_AndBringOutTheirOwnKinds()
    {
        var dry = Surface(MicroHabitat.Temperate, night: false);
        var rain = Surface(MicroHabitat.Temperate, night: false, wet: true);
        var frost = Surface(MicroHabitat.Temperate, night: false, freezing: true);
        Assert.Contains("bee", dry);
        Assert.DoesNotContain("worm", dry);
        Assert.DoesNotContain("snowflea", dry);

        Assert.DoesNotContain("bee", rain);
        Assert.Contains("butterfly", rain); // a common flier thins out, it does not vanish
        Assert.Contains("worm", rain);
        Assert.Contains("frog", rain);

        Assert.DoesNotContain("bee", frost);
        Assert.Contains("snowflea", frost);
        Assert.Contains("frostwing", frost);

        // A cold world on a mild day shows its hardy insects; in frost only the frost kinds.
        Assert.Contains("beetle", Surface(MicroHabitat.Cold, night: false));
        Assert.DoesNotContain("beetle", Surface(MicroHabitat.Cold, night: false, freezing: true));

        // No frost kinds on a desert's cold night or in the embers.
        Assert.DoesNotContain("snowflea", Surface(MicroHabitat.Arid, night: true, freezing: true));
        Assert.DoesNotContain("snowflea", Surface(MicroHabitat.Ember, night: true, freezing: true));
    }

    [Fact]
    public void ASeason_AddsOnlyKindsTheHabitatHasAnyway()
    {
        foreach (var habitat in new[] { MicroHabitat.Temperate, MicroHabitat.Floral, MicroHabitat.Savanna })
        {
            var all = Surface(habitat, night: false);
            all.UnionWith(Surface(habitat, night: true));
            foreach (string? season in Seasons)
            {
                Assert.Subset(all, Surface(habitat, night: false, season: season));
            }
        }

        static int Weight(string key, string? season)
        {
            var into = new List<int>();
            MicroFaunaRules.SurfaceKinds(MicroHabitat.Temperate, night: false, wet: false, freezing: false, season, into);
            return into.Count(i => MicroFaunaKinds.All[i].Key == key);
        }

        Assert.True(Weight("butterfly", PlanetSeasons.Spring) > Weight("butterfly", null));
        Assert.True(Weight("grasshopper", PlanetSeasons.Summer) > Weight("grasshopper", null));
        Assert.True(Weight("fluffseed", PlanetSeasons.Autumn) > Weight("fluffseed", null));
        Assert.Equal(Weight("butterfly", null), Weight("butterfly", PlanetSeasons.Winter));
    }

    [Fact]
    public void ASignatureKind_IsOnItsHabitatsRoster()
    {
        foreach (var habitat in Living)
        {
            int signature = MicroFaunaRules.SignatureKind(habitat);
            if (signature < 0)
            {
                continue;
            }

            string key = MicroFaunaKinds.All[signature].Key;
            var day = Surface(habitat, night: false);
            day.UnionWith(Surface(habitat, night: true));
            Assert.Contains(key, day);
        }

        Assert.Equal(-1, MicroFaunaRules.SignatureKind(MicroHabitat.Temperate));
        Assert.Equal(-1, MicroFaunaRules.SignatureKind(MicroHabitat.None));
    }

    [Fact]
    public void ACave_HasGlowWorms_AMoth_AndTheWorldsOwnFloorCrawler()
    {
        static List<string> Cave(MicroHabitat habitat)
        {
            var into = new List<int>();
            MicroFaunaRules.CaveKinds(habitat, into);
            return into.Select(i => MicroFaunaKinds.All[i].Key).ToList();
        }

        var temperate = Cave(MicroHabitat.Temperate);
        Assert.Equal(6, temperate.Count(k => k == "glowworm"));
        Assert.Equal(2, temperate.Count(k => k == "cavemoth"));
        Assert.Equal(2, temperate.Count(k => k == "beetle"));
        Assert.Contains("crystalbeetle", Cave(MicroHabitat.Crystal));
        Assert.Contains("sporeling", Cave(MicroHabitat.Fungal));
        Assert.DoesNotContain("beetle", Cave(MicroHabitat.Fungal));
        Assert.Empty(Cave(MicroHabitat.None));
        Assert.All(Living, h => Assert.NotEqual(CritterMotion.Fly, MicroFaunaKinds.All[MicroFaunaRules.CaveFloorKind(h)].Motion));
    }
}
