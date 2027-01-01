// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Aquaris;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The light stones (#4929): when the lamp key lights them, and where they float round a figure and in the own view. The Unity
/// side is guarded as source text.</summary>
[Trait("Suite", "ClientCore")]
public sealed class LightStoneTests
{
    private static readonly HeldFloatProperties Shape = new() { Pattern = HeldFloatProperties.Orbit, Place = HeldFloatProperties.Side, Stones = 3, Radius = 0.50f, Size = 0.05f };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>The game's content with a test item for the stones, whatever the real one is.</summary>
    private static GameContent Content(HeldFloatProperties? shape)
    {
        var content = TestContent.Fresh();
        var items = (IDictionary<string, ItemDefinition>)content.Items;
        foreach (string key in items.Where(i => i.Value.LightStones).Select(i => i.Key).ToList())
        {
            items.Remove(key);
        }

        items["test_stones"] = new ItemDefinition { Key = "test_stones", LightStones = true, HeldFloat = shape };
        return content;
    }

    private static NetItemStack[] Worn(params string[] items)
        => items.Select((item, i) => new NetItemStack { Slot = i, Item = item, Count = 1 }).ToArray();

    [Fact]
    public void TheLampKeyLightsTheStones_BesideAnyOtherLamp()
    {
        var content = Content(Shape);
        LampShine With(bool on, params string[] items)
        {
            var player = new PlayerClientState();
            player.OnInventory(new InventoryUpdate { Equipment = Worn(items) }, false, content, (_, _) => true);
            return player.LampShine(content, on);
        }

        Assert.Equal(LampShine.Stones, With(true, "helmet", "test_stones"));
        Assert.Equal(LampShine.Stones, With(true, "test_stones", "suit_lamp")); // what every new player wears
        Assert.Equal(LampShine.Stones, With(true, "ressaw_lamp", "test_stones"));
        Assert.Equal(LampShine.Dark, With(false, "test_stones", "suit_lamp"));
        Assert.Equal(LampShine.Beam, With(true, "suit_lamp"));
        Assert.Equal(LampShine.Dark, With(true, "helmet"));
        Assert.Contains("LightStonesOn => Shine == LampShine.Stones;", Script("PlayerController.AquarisGear.cs"));
        Assert.Contains("|| Shine == LampShine.Beam;", Script("PlayerController.AquarisGear.cs")); // no beam beside them
        Assert.Contains("GearLook.WithShine(GearLook.Mask(HasItem), Shine)", Script("PlayerController.Gear.cs")); // the own figure
        Assert.Contains("_playerRig.LampBeamOn; // #4928", Script("HudUi.GearStrip.cs"));
    }

    [Fact]
    public void TheItemSaysHowManyStonesThereAre()
    {
        var other = new HeldFloatProperties { Pattern = HeldFloatProperties.Orbit, Stones = 5, Radius = 0.6f, Size = 0.07f };
        Assert.Same(other, LightStoneOrbit.ShapeOf(Content(other)));
        foreach (var usual in new[] { LightStoneOrbit.ShapeOf(null), LightStoneOrbit.ShapeOf(Content(null)) })
        {
            Assert.Equal((3, 0.50f, 0.05f), (usual.Stones, usual.Radius, usual.Size));
        }
    }

    [Fact]
    public void TheStonesCircleTheFigure_OneRoundInTwelveSeconds()
    {
        for (double t = 0; t < 12.0; t += 0.25)
        {
            for (int i = 0; i < 3; i++)
            {
                var at = LightStoneOrbit.Around(Shape, i, t, calm: false);
                Assert.Equal(0.50, Math.Sqrt((at.X * at.X) + (at.Z * at.Z)), 3);
                Assert.InRange(at.Y, 0.98f, 1.02f);
                var next = LightStoneOrbit.Around(Shape, (i + 1) % 3, t, calm: false);
                Assert.Equal(0.866, Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(next.X, next.Z)), 2); // a third of the round apart
            }
        }

        var start = LightStoneOrbit.Around(Shape, 0, 0.0, calm: false);
        var quarter = LightStoneOrbit.Around(Shape, 0, 3.0, calm: false);
        Assert.True(Math.Abs((start.X * quarter.X) + (start.Z * quarter.Z)) < 1e-3, "three seconds are a quarter of the round");
        Assert.Equal(LightStoneOrbit.Around(Shape, 1, 0.0, calm: true), LightStoneOrbit.Around(Shape, 1, 7.7, calm: true)); // reduced effects: they stand
    }

    [Fact]
    public void TheCircleIsClearOfAStandingFigure_AndItsPlates()
    {
        // The widest parts of a standing figure: its hanging arms with a glove's cuff and the plates on them.
        float elbow = AvatarArmourFit.ShoulderY + AvatarArmourFit.ElbowDrop;
        var wide = new List<AvatarBox> { AvatarArmourFit.LowerArm.From(AvatarArmourFit.ShoulderX, elbow), new(AvatarArmourFit.ShoulderX, elbow - 0.42f, 0f, 0.23f, 0.08f, 0.23f) };
        wide.AddRange(AquarisArmour.Plates.Where(p => p.Joint == ArmourJoint.ArmRight).Select(p => p.Box.From(AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY)));
        wide.AddRange(AquarisArmour.Plates.Where(p => p.Joint == ArmourJoint.ForearmRight).Select(p => p.Box.From(AvatarArmourFit.ShoulderX, elbow)));
        float corner = Shape.Size * 0.87f; // the stone whatever its turn
        for (double t = 0; t < 12.0; t += 0.05)
        {
            var stone = new OrientedBox(LightStoneOrbit.Around(Shape, 0, t, calm: false), new Vector3(corner), Quaternion.Identity);
            foreach (var b in wide)
            {
                float gap = stone.Gap(new OrientedBox(new Vector3(b.X, b.Y, b.Z), new Vector3(b.Width, b.Height, b.Depth) * 0.5f, Quaternion.Identity));
                Assert.True(gap > 0.02f, $"{gap * 100f:0.0} cm at {t:0.00} s from the part at {b.X:0.00}, {b.Y:0.00}, {b.Z:0.00}");
            }
        }
    }
    [Theory]
    [InlineData(60f, 1.78f)] // a wide window
    [InlineData(75f, 1.33f)]
    [InlineData(90f, 2.33f)]
    [InlineData(60f, 0.56f)] // a phone held upright
    public void InFirstPerson_TheStonesStayAtTheLowerLeft(float fieldOfView, float aspect)
    {
        float high = MathF.Tan(fieldOfView * 0.5f * MathF.PI / 180f), wide = high * aspect;
        float half = Shape.Size * LightStoneOrbit.ViewScale * 0.87f;
        for (double t = 0; t < 8.0; t += 0.25)
        {
            for (int i = 0; i < 3; i++)
            {
                var at = LightStoneOrbit.InView(Shape, i, t, wide, high, calm: false);
                float x = at.X / (at.Z * wide), y = at.Y / (at.Z * high);
                float rx = half / (at.Z * wide), ry = half / (at.Z * high);
                Assert.True(x + rx < -0.1f && x - rx > -1.35f, $"stone {i}: {x - rx:0.00} to {x + rx:0.00}");
                Assert.True(y + ry < -0.1f && y - ry > -1f, $"stone {i}: {y - ry:0.00} to {y + ry:0.00}");
                Assert.True(at.Z > 0.35f, "behind the near plane and the hand");
            }
        }

        Assert.Equal(LightStoneOrbit.InView(Shape, 1, 0.0, wide, high, calm: true), LightStoneOrbit.InView(Shape, 1, 5.5, wide, high, calm: true));
    }

    [Fact]
    public void InFirstPerson_TheStonesDoNotTouchEachOther()
    {
        float size = Shape.Size * LightStoneOrbit.ViewScale;
        for (double t = 0; t < 8.0; t += 0.25)
        {
            var boxes = Enumerable.Range(0, 3).Select(i => new OrientedBox(LightStoneOrbit.InView(Shape, i, t, 1f, 0.6f, false), new Vector3(size * 0.5f), LightStoneOrbit.Turn(i, t, true))).ToList();
            Assert.True(boxes[0].Gap(boxes[1]) > 0.002f && boxes[1].Gap(boxes[2]) > 0.002f && boxes[0].Gap(boxes[2]) > 0.002f, $"at {t}");
        }
    }

    [Fact]
    public void TheScriptsWireTheStones_ToTheOwnFigureAndToTheOthers()
    {
        Assert.Contains("LightStones.AttachOwn(pc);", Script("WorldRig.cs"));
        Assert.Contains("_own.LightStonesOn", Script("LightStones.cs")); // the one rule; the beam's is LampHasBeam (AquarisGearClientTests)
        Assert.Contains("GearLook.LightStonesLit(m.Gear)", Script("RemotePlayers.cs")); // from the whole mask
        string lamps = Script("RemotePlayers.Lamps.cs");
        Assert.Matches(@"LightStones\.Show\(r\.Go, Game, r\.StonesLit && !r\.Hidden && !r\.TimedOut && !\w+\)", lamps);
        string stones = Script("LightStones.cs");
        Assert.Contains("FxLights.Attach(", stones);
        Assert.Contains("FxLights.Remove(_light)", stones);
    }
}
