// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4518, #4521, #4522: the numbers of the flames — how many each graphics preset draws and how much of each, which
/// shader path it takes, and where the cards of a flame stand in its cell. The table in <see cref="FlameRules"/>'s
/// summary is what the documentation promises per preset; these tests pin it.
/// </summary>
public sealed class FlameRulesTests
{
    private const int Potato = 0, Low = 1, Medium = 2, High = 3;
    private const int Cs = WorldConstants.ChunkSize;

    private static readonly FlameKind[] Kinds =
    {
        FlameKind.FireGround, FlameKind.FireCrown, FlameKind.FireBlock, FlameKind.Campfire, FlameKind.Torch, FlameKind.Lantern,
    };

    private static readonly int[] Details =
    {
        FlameRules.DetailPlain, FlameRules.DetailTwoCards, FlameRules.DetailLicks, FlameRules.DetailTwoLicks,
    };

    private static List<FlameCard> Cards(FlameKind kind, int detail, int hash = 0x5A17C3, int mount = -1, bool slab = true)
    {
        var cards = new List<FlameCard>();
        FlameRules.AppendCards(cards, kind, detail, hash, mount, slab);
        return cards;
    }

    // ---------------- the table per preset ----------------

    [Theory]
    [InlineData(Potato, false, 64)]
    [InlineData(Low, false, 160)]
    [InlineData(Medium, false, 320)]
    [InlineData(High, false, 512)]
    [InlineData(Potato, true, 48)]
    [InlineData(Low, true, 96)]
    [InlineData(Medium, true, 96)] // the browser offers Potato and Low only; anything higher reads as Low
    [InlineData(High, true, 96)]
    public void Budget_IsTheDocumentedNumberOfFlames(int preset, bool browser, int expected)
    {
        Assert.Equal(expected, FlameRules.Budget(preset, browser));
        Assert.InRange(FlameRules.Budget(preset, browser), 1, FlameRules.MaxBudget);
    }

    [Fact]
    public void TheBrowser_NeverDrawsMoreFlamesThanTheDesktop_OnTheSamePreset()
    {
        for (int preset = Potato; preset <= High; preset++)
        {
            Assert.True(FlameRules.Budget(preset, browser: true) < FlameRules.Budget(preset, browser: false));
        }
    }

    [Theory]
    [InlineData(Potato, false, false, FlameRules.DetailPlain)]
    [InlineData(Low, false, false, FlameRules.DetailPlain)]
    [InlineData(Medium, false, false, FlameRules.DetailLicks)]
    [InlineData(High, false, false, FlameRules.DetailTwoLicks)]
    [InlineData(High, true, false, FlameRules.DetailPlain)]   // the browser: one card, no licks
    [InlineData(Low, true, false, FlameRules.DetailPlain)]
    [InlineData(High, false, true, FlameRules.DetailPlain)]   // Reduced effects: one card, no licks, on every preset
    [InlineData(Medium, false, true, FlameRules.DetailPlain)]
    public void Detail_FollowsThePreset_TheBrowserAndReducedEffects(int preset, bool browser, bool reduced, int expected)
        => Assert.Equal(expected, FlameRules.Detail(preset, browser, reduced));

    [Theory]
    [InlineData(Potato, false, true)]
    [InlineData(Low, false, false)]
    [InlineData(Medium, false, false)]
    [InlineData(High, false, false)]
    [InlineData(Potato, true, true)]
    [InlineData(Low, true, true)]
    public void TheCheapShaderPath_IsPotatoAndTheBrowser(int preset, bool browser, bool expected)
        => Assert.Equal(expected, FlameRules.Lite(preset, browser));

    // ---------------- the cards of a flame ----------------

    [Fact]
    public void EveryFlame_HasAStandingCardFirst_AndNeverMoreCardsThanTheMeshHoldsForIt()
    {
        foreach (var kind in Kinds)
        {
            foreach (int detail in Details)
            {
                for (int hash = 0; hash < 4096; hash += 37)
                {
                    var cards = Cards(kind, detail, hash * 7919);
                    Assert.InRange(cards.Count, 1, FlameRules.MaxCardsPerFlame);
                    Assert.Equal(0f, cards[0].Rise); // the first card is the flame itself, never a lick
                    foreach (var c in cards)
                    {
                        Assert.True(c.Width > 0f && c.Height > 0f, $"{kind}: a card without a size");
                        Assert.InRange(c.Push, 0f, 0.75f);
                        Assert.InRange(c.X, 0f, 1f); // every foot stays inside its cell's footprint
                        Assert.InRange(c.Z, 0f, 1f);
                        Assert.True(c.Rise <= 0f || c.Cycle > 0f, $"{kind}: a lick without a cycle");
                    }
                }
            }
        }
    }

    [Fact]
    public void OnTheCheapPresets_EveryFlameIsOneCard()
    {
        foreach (var kind in Kinds)
        {
            Assert.Single(Cards(kind, FlameRules.DetailPlain));
        }
    }

    [Theory]
    [InlineData(FlameKind.FireGround)]
    [InlineData(FlameKind.FireCrown)]
    [InlineData(FlameKind.FireBlock)]
    public void ABurningCell_GetsASecondCardOnMedium_AndLicksFromThere(FlameKind kind)
    {
        Assert.Equal(2, Cards(kind, FlameRules.DetailTwoCards).Count);
        Assert.Equal(1, Cards(kind, FlameRules.DetailLicks).Count(c => c.Rise > 0f));
        Assert.Equal(2, Cards(kind, FlameRules.DetailTwoLicks).Count(c => c.Rise > 0f));
    }

    [Theory]
    [InlineData(FlameKind.Torch)]
    [InlineData(FlameKind.Lantern)]
    public void ATorchAndALantern_AreOneSmallFlameOnEveryPreset(FlameKind kind)
    {
        foreach (int detail in Details)
        {
            var card = Assert.Single(Cards(kind, detail, mount: 0));
            Assert.True(card.Height < 0.5f, "a torch flame is no bonfire");
        }
    }

    [Fact]
    public void TheSameCell_AlwaysGetsTheSameCards()
    {
        foreach (var kind in Kinds)
        {
            var a = Cards(kind, FlameRules.DetailTwoLicks, hash: 123456789);
            var b = Cards(kind, FlameRules.DetailTwoLicks, hash: 123456789);
            Assert.Equal(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.Equal((a[i].X, a[i].Y, a[i].Z, a[i].Width, a[i].Height), (b[i].X, b[i].Y, b[i].Z, b[i].Width, b[i].Height));
            }
        }
    }

    // ---------------- where the flame stands ----------------

    [Fact]
    public void AStandingTorch_CarriesItsFlameOnTopOfTheStick()
    {
        var card = Assert.Single(Cards(FlameKind.Torch, FlameRules.DetailPlain, mount: 0));
        Assert.Equal(0.5f, card.X, 3);
        Assert.Equal(0.5f, card.Z, 3);
        Assert.Equal(LightMountGeometry.TorchHeight * LightMountGeometry.TorchFlameV, card.Y, 3);
        // The flame begins inside the charred head, so no gap opens between the stick and the flame.
        Assert.True(card.Y < LightMountGeometry.TorchHeight * LightMountGeometry.TorchHeadV);
        // An unstamped torch (worldgen, an old save) stands the same way.
        Assert.Equal(card.Y, Cards(FlameKind.Torch, FlameRules.DetailPlain, mount: -1)[0].Y, 3);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AWallTorch_CarriesItsFlameOutFromTheWall_AtTheTipOfItsLeaningStick(int mount)
    {
        var card = Assert.Single(Cards(FlameKind.Torch, FlameRules.DetailPlain, mount: mount));
        var (nx, _, nz) = ShapeCode.FaceDirection(mount);
        float fromWall = ((card.X - 0.5f) * nx) + ((card.Z - 0.5f) * nz) + 0.5f;
        Assert.True(fromWall > LightMountGeometry.WallTorchGap + 0.1f, "the stick leans away from the wall, the flame with it");
        Assert.InRange(fromWall, 0f, 1f);
        Assert.InRange(card.Y, LightMountGeometry.WallTorchFootY + 0.2f, 1f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void ALantern_CarriesItsFlameInsideItsGlass_InFrontOfThePaintedPanes(int mount)
    {
        var card = Assert.Single(Cards(FlameKind.Lantern, FlameRules.DetailPlain, mount: mount));
        var foot = LightMountGeometry.FlamePoint(true, mount);
        Assert.Equal(foot.Y, card.Y, 4);
        // The lantern keeps its painted glass; the card is pushed just past the panes so they do not cut it.
        Assert.True(card.Push > LightMountGeometry.StandingHalfWidth);
        float height = mount == 0 ? LightMountGeometry.LanternHeight : LightMountGeometry.MountedLanternHeight;
        Assert.True(card.Height < height * 0.4f, "the flame fits the glass, it does not swallow the lantern");
    }

    [Fact]
    public void ACampfire_BurnsOnItsHalfHeightForm_AndOnACube()
    {
        float onSlab = Cards(FlameKind.Campfire, FlameRules.DetailPlain, slab: true)[0].Y;
        float onCube = Cards(FlameKind.Campfire, FlameRules.DetailPlain, slab: false)[0].Y;
        Assert.InRange(onSlab, 0.35f, 0.5f);
        Assert.Equal(0.5f, onCube - onSlab, 3);
    }

    [Fact]
    public void ACharredBlockAndCrown_BurnInFrontOfTheirBody()
    {
        // The body fills the cell; a card standing in the middle of it would be hidden.
        Assert.True(Cards(FlameKind.FireBlock, FlameRules.DetailPlain)[0].Push > 0.5f);
        Assert.True(Cards(FlameKind.FireCrown, FlameRules.DetailPlain)[0].Push > 0.5f);
        Assert.Equal(0f, Cards(FlameKind.FireGround, FlameRules.DetailPlain)[0].Push);
    }

    // ---------------- what burns, as the client reads it ----------------

    [Theory]
    [InlineData(FireFuelKind.Ground, FlameKind.FireGround)]
    [InlineData(FireFuelKind.Crown, FlameKind.FireCrown)]
    [InlineData(FireFuelKind.Block, FlameKind.FireBlock)]
    [InlineData(FireFuelKind.Unknown, FlameKind.FireGround)] // a fire from an old save or with no stamp: flames over embers
    public void AFireCell_BurnsAsItsFuelStampSays(FireFuelKind fuel, FlameKind expected)
    {
        int stamp = fuel == FireFuelKind.Unknown ? 0 : FireFuel.Stamp(fuel);
        Assert.Equal(expected, FlameRules.FireKind(stamp));
    }

    [Fact]
    public void TheFuelStamp_ArrivesInTheClientWorld_WithTheBlockChange()
    {
        const ushort Fire = 41;
        var world = new ClientWorld();
        world.SetCircumference(512);
        world.SetBlockLightResolver(id => id == Fire ? 0xFF5A18 : 0);
        world.StoreChunk(new ChunkCoord(0, 0, 0), new ushort[Cs * Cs * Cs]);

        // What the server sends when a crown catches fire: the fire block and the fuel's stamp as the cell's shape.
        Assert.True(world.ApplyBlockChange(3, 4, 5, Fire, tint: 0, glow: 0, shape: FireFuel.Stamp(FireFuelKind.Crown), out _));

        Assert.Equal(FlameKind.FireCrown, FlameRules.FireKind(world.GetShape(3, 4, 5)));
        // The flame view finds the cell through the light-source index, not by walking the grid.
        Assert.Contains(world.LightSourcesNear(new ChunkCoord(0, 0, 0), 4), l => l.Pos == new Vector3i(3, 4, 5));

        // Burned out: ash, and the stamp is gone with the fire.
        Assert.True(world.ApplyBlockChange(3, 4, 5, 7, tint: 0, glow: 0, shape: 0, out _));
        Assert.Equal(0, world.GetShape(3, 4, 5));
        Assert.DoesNotContain(world.LightSourcesNear(new ChunkCoord(0, 0, 0), 4), l => l.Pos == new Vector3i(3, 4, 5));
    }

    [Fact]
    public void ADyedTorch_HandsItsDyeToTheFlame()
    {
        const ushort Torch = 52;
        var world = new ClientWorld();
        world.SetCircumference(512);
        world.SetBlockLightResolver(id => id == Torch ? 0xFFB347 : 0);
        world.StoreChunk(new ChunkCoord(0, 0, 0), new ushort[Cs * Cs * Cs]);

        Assert.True(world.ApplyBlockChange(1, 2, 3, Torch, tint: 0x3060FF, glow: 0, shape: 0, out _));
        Assert.True(world.ApplyBlockChange(2, 2, 3, Torch, tint: 0, glow: 0, shape: 0, out _));

        Assert.Equal(0x3060FF, world.GetModifier(1, 2, 3).Tint);
        Assert.Equal(0, world.GetModifier(2, 2, 3).Tint);
        Assert.Equal((0, 0), world.GetModifier(900, 2, 3)); // not streamed in: no colour
    }
}
