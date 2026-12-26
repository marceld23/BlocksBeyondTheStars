// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>Which lights of a parked ship light its cabin as lamps, and which eight of them the shader gets (<see cref="CabinLampRules"/>,
/// docs/developer/LOOK.md §15).</summary>
public sealed class CabinLampRulesTests
{
    private const int White = 0xFFFFFF;

    private static readonly Vector3i Room = new(5, 5, 5);

    /// <summary>A closed room of 3 × 3 × 3 cells with walls one block thick.</summary>
    private static bool Shell(Vector3i c)
        => c.X is >= 0 and <= 4 && c.Y is >= 0 and <= 4 && c.Z is >= 0 and <= 4 && (c.X is 0 or 4 || c.Y is 0 or 4 || c.Z is 0 or 4);

    private static List<CabinLamp> LampsOf(SpaceStructure ship, GameContent content)
    {
        var lights = new List<(Vector3i Pos, int Rgb)>();
        foreach (var (cell, block) in ship.Cells)
        {
            // As ShipMeshBuilder.LightSources reads them on the client: a glow before a dye before the block's own colour.
            ship.Mods.TryGetValue(cell, out var mod);
            int own = BlockLight.PackedLightOf(content.BlockById(block));
            int light = mod.Glow != 0 ? mod.Glow : own != 0 && mod.Tint != 0 ? BlockLight.Recolor(own, mod.Tint) : own;
            if (light != 0)
            {
                lights.Add((cell, light));
            }
        }

        return CabinLampRules.Find(content, lights, new Vector3i(ship.Width, ship.Height, ship.Length),
            c => ship.Cells.TryGetValue(c, out var b) ? b : BlockId.Air, c => ship.Mods.TryGetValue(c, out var m) && m.Glow != 0);
    }

    [Fact]
    public void TheStarterShip_HasSixLamps_AndNoLampInItsWallsOrOnItsWings()
    {
        var content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());
        using var host = new ClientServerHarness(content, c => c.PlaceStarterShip = true);
        host.Server.AddLocalPlayer("Host");
        var ship = host.Server.BuildShipStructureForTest("Host");

        var lamps = LampsOf(ship, content);

        Assert.Equal(6, lamps.Count);
        Assert.All(lamps, lamp =>
        {
            var hung = new Vector3i((int)MathF.Floor(lamp.Lens.X), (int)lamp.Lens.Y, (int)MathF.Floor(lamp.Lens.Z));
            Assert.Equal("light_white", content.BlockById(ship.Cells[hung])!.Key); // not the cyan strips, not the wings' red and green
        });
        Assert.Equal(1, CabinLampRules.Deck(new Vector3i(ship.Width, ship.Height, ship.Length), c => ship.Cells.ContainsKey(c), 2.6f));
    }

    [Fact]
    public void ALamp_HangsFromSomething_AndHasRoomUnderIt()
    {
        Assert.True(CabinLampRules.IsLamp(new Vector3i(2, 3, 2), Room, Shell));                                       // under the roof
        Assert.True(CabinLampRules.IsLamp(new Vector3i(2, 2, 2), Room, Shell));                                       // on a short cord
        Assert.True(CabinLampRules.IsLamp(new Vector3i(2, 4, 2), Room, Shell));                                       // set into the roof
        Assert.False(CabinLampRules.IsLamp(new Vector3i(2, 1, 2), Room, Shell));                                      // stands on the deck
        Assert.False(CabinLampRules.IsLamp(new Vector3i(0, 3, 2), Room, Shell));                                      // a strip in the wall
        Assert.False(CabinLampRules.IsLamp(new Vector3i(-2, 2, 3), Room, c => Shell(c) || c == new Vector3i(-2, 3, 3))); // on a wing
        Assert.False(CabinLampRules.IsLamp(new Vector3i(2, 2, 2), Room, c => Shell(c) || c == new Vector3i(2, 1, 2)));   // on a table
    }

    [Fact]
    public void OnlyWhatIsNoLampBlock_NeedsAGlowOfItsOwn()
    {
        var content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());
        BlockId Block(string key) => content.GetBlock(key)!.NumericId;
        var cell = new Vector3i(2, 3, 2);
        List<CabinLamp> With(string key, bool glow) => CabinLampRules.Find(content, new[] { (cell, White) }, Room,
            c => c == cell ? Block(key) : Shell(c) ? Block("iron_wall") : BlockId.Air, _ => glow);

        Assert.Single(With("light_white", glow: false));
        Assert.Empty(With("iron_wall", glow: false)); // a machine or a crystal that shines a little
        Assert.Single(With("iron_wall", glow: true)); // a player made it a lamp
    }

    [Fact]
    public void TheLens_IsTheUnderside_AndAWarmLampKeepsItsColour()
    {
        var cube = CabinLampRules.Lamp(new Vector3i(1, 3, 4), White, CabinLampRules.LensHeight("light_white"));
        Assert.Equal(new Vector3(1.5f, 3f, 4.5f), cube.Lens);
        Assert.Equal(1f, cube.Color.X, 3);
        Assert.Equal(1f - (0.5f / 9f), cube.Level, 4);

        // The baked flood of a dyed lamp starts at its strongest channel: a level of 1 would count the lamp as behind a wall in its own room.
        var green = CabinLampRules.Lamp(new Vector3i(4, 4, 4), 0x35C04A, 0f);
        Assert.Equal((192f / 255f) - (0.5f / 9f), green.Level, 4);

        var flat = CabinLampRules.Lamp(new Vector3i(1, 3, 4), BlockLight.Pack(White, 7, false), CabinLampRules.LensHeight("light_panel"));
        Assert.Equal(3.875f, flat.Lens.Y, 4);
        Assert.Equal(0.8f * 7f / 9f, flat.Color.X, 3); // it reaches less far and is weaker for it

        var warm = CabinLampRules.Lamp(new Vector3i(1, 3, 4), 0xFFD8A8, 0f).Color;
        Assert.True(warm.X > warm.Y && warm.Y > warm.Z && warm.Z > 0.2f, $"{warm}");
    }

    [Fact]
    public void TheNearestEightLight_AndTheNinthTakesOverSoftly()
    {
        var picked = new CabinLamp[CabinLampRules.Most];
        var row = Enumerable.Range(0, 12).Select(i => CabinLampRules.Lamp(new Vector3i(0, 3, 11 - i), White, 0f)).ToList();
        var eye = new Vector3(0.5f, 3f, 0.5f);

        Assert.Equal(8, CabinLampRules.Nearest(row, eye, picked));
        Assert.Equal(Enumerable.Range(0, 8).Select(z => z + 0.5f), picked.Select(l => l.Lens.Z)); // nearest first
        Assert.Equal(1f, picked[0].Color.X, 3);
        Assert.Equal(1f, picked[6].Color.X, 3);          // two blocks nearer than the ninth
        Assert.Equal(1f / 1.5f, picked[7].Color.X, 3);   // one block nearer

        // Where the eighth and the ninth are equally far away both are dark: they can change places unseen.
        CabinLampRules.Nearest(row, eye + new Vector3(0f, 0f, 6f), picked);
        Assert.Equal(0f, picked[7].Color.X, 3);
        Assert.True(picked[7].Level < picked[0].Level - 0.5f); // and the baked light of that place counts in full again

        Assert.Equal(3, CabinLampRules.Nearest(row.Take(3).ToList(), eye, picked));
        Assert.All(picked.Take(3), l => Assert.Equal(1f, l.Color.X, 3)); // nothing to give way to
        Assert.Equal(0, CabinLampRules.Nearest(new List<CabinLamp>(), eye, picked));
    }

    [Fact]
    public void TheDeck_IsTheNearestFloorUnderTheEye()
    {
        var twoDecks = new Vector3i(5, 9, 5);
        bool Hull(Vector3i c) => Shell(c) || (c.Y >= 4 && Shell(new Vector3i(c.X, c.Y - 4, c.Z)));

        Assert.Equal(1, CabinLampRules.Deck(twoDecks, Hull, 2.6f));
        Assert.Equal(5, CabinLampRules.Deck(twoDecks, Hull, 6.6f));
        Assert.Equal(1, CabinLampRules.Deck(twoDecks, Hull, 4.2f)); // inside the floor between them
        Assert.Equal(-1, CabinLampRules.Deck(new Vector3i(3, 5, 3), c => c.X is 0 or 2 || c.Y is 0 or 4 || c.Z is 0 or 2, 2.6f)); // a cupboard
    }
}
