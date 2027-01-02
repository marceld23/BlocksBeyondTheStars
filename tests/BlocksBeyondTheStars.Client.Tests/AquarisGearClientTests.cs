// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The client's half of the Aquaris gear (#4928, #4929, #4930): the hold that asks for the next shot, what the hand did last,
/// the further targets of one press, the longer sight under water, the two lamp questions, that nothing of it is named before
/// its blueprint is known, and — as source text — that the Unity side asks these rules. What the server decides is tested in
/// <c>AquarisGearTests</c>.
/// </summary>
public sealed class AquarisGearClientTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly string[] Nobody = Array.Empty<string>();

    private static readonly ToolProperties Triangle = Content.GetItem("aquaris_triangle")!.Tool!;
    private static readonly ToolProperties Ring = Content.GetItem("aquaris_ring")!.Tool!;
    private static readonly Vector3f Ahead = new(0f, 0f, 1f);

    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    // ---------------- firing while held ----------------

    [Fact]
    public void AHeldPress_AsksForMore_UntilItIsLetGo()
    {
        var latch = new HoldFireLatch();
        Assert.False(latch.Tick(1, down: true, held: true, "aquaris_ring", mayRepeat: true)); // the press fires by itself
        Assert.True(latch.Tick(2, down: false, held: true, "aquaris_ring", mayRepeat: true));
        Assert.True(latch.Tick(3, down: false, held: true, "aquaris_ring", mayRepeat: true));
        Assert.False(latch.Tick(4, down: false, held: false, "aquaris_ring", mayRepeat: true));
        Assert.False(latch.Tick(5, down: false, held: true, "aquaris_ring", mayRepeat: true)); // held again without a press: nothing
    }

    [Fact]
    public void AHold_ThatDidNotStartWithAPress_NeverFires()
    {
        var latch = new HoldFireLatch();
        Assert.False(latch.Tick(1, down: false, held: true, "aquaris_ring", mayRepeat: true));
        Assert.False(latch.Tick(2, down: false, held: true, "aquaris_ring", mayRepeat: true));
    }

    [Theory]
    [InlineData(4, "aquaris_ring", true)]   // a frame is missing: a menu, a seat or a flight came between
    [InlineData(3, "iron_ore", true)]       // another item in the hand
    [InlineData(3, "aquaris_ring", false)]  // the battery is empty, or the hands are full
    public void AHold_EndsAndStaysEnded(int frame, string item, bool mayRepeat)
    {
        var latch = new HoldFireLatch();
        latch.Tick(1, down: true, held: true, "aquaris_ring", mayRepeat: true);
        Assert.True(latch.Tick(2, down: false, held: true, "aquaris_ring", mayRepeat: true));

        Assert.False(latch.Tick(frame, down: false, held: true, item, mayRepeat));
        Assert.False(latch.Tick(frame + 1, down: false, held: true, "aquaris_ring", mayRepeat: true));
        Assert.False(latch.Tick(frame + 2, down: true, held: true, "aquaris_ring", mayRepeat: true)); // a new press starts it again
        Assert.True(latch.Tick(frame + 3, down: false, held: true, "aquaris_ring", mayRepeat: true));
    }

    // ---------------- what the hand did last ----------------

    [Fact]
    public void TheHand_KnowsItsShotAndThePause()
    {
        var hand = new HandAction();
        Assert.Equal((0, 0f), (hand.ShotNumber, hand.PauseLeft(5f)));

        hand.NoteShot(now: 10f, pause: 1.5f, new[] { new Vector3f(1f, 2f, 3f) }, hit: true);

        Assert.Equal(1, hand.ShotNumber);
        Assert.True(hand.ShotHit);
        Assert.Equal(1f, hand.PauseLeft(10f), 3);
        Assert.Equal(0.5f, hand.PauseLeft(10.75f), 3);
        Assert.Equal(0f, hand.PauseLeft(11.5f), 3);
        Assert.Equal(0f, hand.PauseLeft(60f), 3);
    }

    [Fact]
    public void TheHand_DigsOnlyWhileItIsNoted()
    {
        var hand = new HandAction();
        Assert.False(hand.IsDigging(0f));

        hand.NoteDigging(4f, new Vector3f(7f, 8f, 9f));

        Assert.True(hand.IsDigging(4f));
        Assert.True(hand.IsDigging(4f + (HandAction.DiggingHold * 0.9f)));
        Assert.False(hand.IsDigging(4f + (HandAction.DiggingHold * 1.5f)));
        Assert.Equal(7f, hand.DigPoint.X);
    }

    [Fact]
    public void TheTriangle_AlwaysSendsThreeShots_TheSpareOnesToTheFirstTarget()
    {
        var first = new Vector3f(0f, 1f, 5f);
        var second = new Vector3f(2f, 1f, 6f);
        var third = new Vector3f(-2f, 1f, 7f);

        Assert.Equal(new[] { first, second, third }, HandAction.ShotsTo(Triangle, first, new[] { second, third }));
        Assert.Equal(new[] { first, second, first }, HandAction.ShotsTo(Triangle, first, new[] { second }));
        Assert.Equal(new[] { first, first, first }, HandAction.ShotsTo(Triangle, first, Array.Empty<Vector3f>()));
        Assert.Equal(new[] { first }, HandAction.ShotsTo(Ring, first, Array.Empty<Vector3f>()));
        Assert.Equal(new[] { first }, HandAction.ShotsTo(null, first, Array.Empty<Vector3f>()));
    }

    // ---------------- whom one press hits ----------------

    private static List<string> Extras(ToolProperties tool, Vector3f aim, Func<string, bool> sees, params (string, Vector3f)[] others)
        => VolleyRules.PickExtras(tool, default, aim, new Vector3f(0f, 0f, 5f), others, sees);

    [Fact]
    public void TheFurtherTargets_AreTheNearestInTheCone_WithClearSight()
    {
        var others = new (string, Vector3f)[]
        {
            ("far", new Vector3f(1f, 0f, 14f)), ("near", new Vector3f(1f, 0f, 6f)), ("middle", new Vector3f(-2f, 0f, 9f)),
            ("beside", new Vector3f(6f, 0f, 6f)), ("behind", new Vector3f(0f, 0f, -4f)), ("outOfRange", new Vector3f(0f, 0f, 21f)),
        };

        Assert.Equal(new[] { "near", "middle" }, Extras(Triangle, Ahead, _ => true, others));
        Assert.Equal(new[] { "middle", "far" }, Extras(Triangle, Ahead, who => who != "near", others));
        Assert.Empty(Extras(Triangle, Ahead, _ => false, others));
        Assert.Empty(Extras(Ring, Ahead, _ => true, others)); // one shot, one target
    }

    [Theory]
    [InlineData(28f, true)]
    [InlineData(32f, false)]
    public void TheCone_IsThirtyDegreesWide_ToEachSide(float degrees, bool fits)
    {
        // At the eye's height, so that the angle is the one written here.
        double a = degrees * Math.PI / 180.0;
        float up = VolleyRules.EyeHeight - VolleyRules.BodyHeight;
        var at = new Vector3f((float)Math.Sin(a) * 10f, up, (float)Math.Cos(a) * 10f);

        Assert.Equal(fits, Extras(Triangle, Ahead, _ => true, ("x", at)).Count == 1);
    }

    [Fact]
    public void WithoutAnAim_TheLineToTheFirstTargetCounts()
        => Assert.Equal(new[] { "ahead" },
            Extras(Triangle, default, _ => true, ("ahead", new Vector3f(1f, 0f, 8f)), ("behind", new Vector3f(1f, 0f, -8f))));

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, false, false, false)] // does not fight
    [InlineData(true, true, false, false)]   // a guardian giant
    [InlineData(true, false, true, false)]   // lies down or is powered down
    public void OnlyWhatFights_IsAFurtherTarget(bool hostile, bool giant, bool down, bool may)
        => Assert.Equal(may, VolleyRules.MayBeExtra(hostile, giant, down));

    // ---------------- the armour and the lamp ----------------

    [Fact]
    public void TheSuit_SeesHalfAsFarAgain_NeverPastTheLimit_AndNotInGlowingFluid()
    {
        Assert.Equal(45f, UnderwaterView.FarFor(LiquidLookKind.Water, 30.0, 0.8f, AquarisSuitRules.ViewFactor), 2);
        Assert.Equal(UnderwaterView.MaxFar, UnderwaterView.FarFor(LiquidLookKind.Water, 500.0, 0.2f, AquarisSuitRules.ViewFactor));
        Assert.Equal(34.5f, UnderwaterView.FarFor(LiquidLookKind.Water, 0.0, 0f, AquarisSuitRules.ViewFactor), 2); // 23 m without it
        Assert.Equal(UnderwaterView.GlowingFar, UnderwaterView.FarFor(LiquidLookKind.Ressaw, 30.0, 0.2f, AquarisSuitRules.ViewFactor));
    }

    private static PlayerClientState Wearing(params string[] items)
    {
        var player = new PlayerClientState();
        Wear(player, items);
        return player;
    }

    private static void Wear(PlayerClientState player, params string[] items)
        => player.OnInventory(
            new InventoryUpdate { Equipment = items.Select((item, slot) => new NetItemStack { Slot = slot, Item = item, Count = 1 }).ToArray() },
            false, Content, (_, _) => true);

    [Fact]
    public void TheArmour_CountsOnlyWhenComplete_AndForgetsATakenOffPiece()
    {
        var player = Wearing("aquaris_helmet", "aquaris_chest", "aquaris_legs");
        Assert.False(player.WearsAquarisSuit(Content));

        Wear(player, "aquaris_helmet", "aquaris_chest", "aquaris_legs", "aquaris_boots");
        Assert.True(player.WearsAquarisSuit(Content));
        Assert.True(player.WearsAquarisSuit(Content)); // the kept answer
        Assert.False(player.WearsAquarisSuit(null));

        Wear(player, "aquaris_helmet", "aquaris_chest", "aquaris_legs", "titan_boots");
        Assert.False(player.WearsAquarisSuit(Content));
    }

    [Theory]
    [InlineData("suit_lamp", true, true)]
    [InlineData("ressaw_lamp", true, true)]
    [InlineData("aquaris_light", true, false)]
    [InlineData("aquaris_helmet", false, false)]
    public void TheLightStones_AreALamp_WithoutABeam(string item, bool lamp, bool beam)
    {
        var player = Wearing(item);
        Assert.Equal((lamp, beam), (player.WearsLamp(Content), player.WearsBeamLamp(Content)));
    }

    // ---------------- nothing is named early ----------------

    [Fact]
    public void NoAquarisGear_IsNamed_BeforeItsBlueprintIs()
    {
        var items = Content.Items.Keys.Where(k => k.StartsWith("aquaris_", StringComparison.Ordinal)).ToList();
        Assert.Equal(10, items.Count);
        foreach (string item in items)
        {
            string plan = Assert.Single(Content.Recipes.Values, r => r.Outputs.Exists(o => o.Item == item)).RequiredBlueprint!;
            var blueprint = Content.GetBlueprint(plan)!;
            Assert.False(HiddenBlueprints.IsShown(blueprint, Nobody, Nobody), plan);
            Assert.False(HiddenBlueprints.IsItemShown(item, Content, Nobody, Nobody), item);
            Assert.True(HiddenBlueprints.IsItemShown(item, Content, Nobody, new[] { plan }), item);
            Assert.Contains(plan, Content.GuidedPath.Secret);
        }
    }

    // ---------------- the Unity side asks these rules ----------------

    [Fact]
    public void TheControls_AskTheRules()
    {
        string main = Script("PlayerController.cs");
        Assert.True(main.IndexOf("HandleInteract();", StringComparison.Ordinal) < main.IndexOf("HandleHoldFire();", StringComparison.Ordinal),
            "the press fires first, the hold follows");
        string gear = Script("PlayerController.AquarisGear.cs");
        Assert.Contains("_holdFire.Tick(", gear);
        Assert.Contains("&& WeaponSwingReady())", gear); // the weapon's own pause decides
        Assert.Contains("InputMap.PrimaryHeld() || (key && InputMap.Held(InputAction.PrimaryFire))", gear); // mouse, pad and touch
        Assert.Contains("VolleyRules.PickExtras(", gear);
        Assert.Single(Script("PlayerController.Combat.cs").Split('\n'), line => line.Contains("NoteShot(", StringComparison.Ordinal));
    }

    [Fact]
    public void OnlyMining_ReachesFarther()
    {
        string interact = Script("PlayerController.Interact.cs");
        Assert.Contains("HeldToolFluidAim(), MineFurther)", interact); // the held drill
        Assert.Contains("further: mine ? MineFurther : 0f", interact);  // the click: placing keeps the normal reach
        Assert.Contains("float further = includeFluids && Game != null ? PumpFurther : 0f;", Script("PlayerController.Aim.cs"));
        Assert.Contains("AimRayLength + further);", Script("PlayerController.Aim.cs")); // a diver's pump too (#4915)
        Assert.Contains("MiningRules.IsFluidPump(key) => AimPump(out cell)", interact);
        Assert.Contains("further) && !DoorStopsFarDig(hit, further);", Script("PlayerController.Aim.cs")); // never through a door
        string eva = Script("SpaceView.Eva.cs");
        Assert.Contains("&& !IsEvaDoor(mineId, mineCell))", eva);
        Assert.Contains("SendStructureEdit(mineId, mineCell.x, mineCell.y, mineCell.z, mine: true)", eva);
        Assert.Contains("else if (_evaHasAim && InputMap.SecondaryDown())", eva); // building keeps the arm's reach
    }

    [Fact]
    public void TheSwimmerAndTheGearStrip_KnowTheGear()
    {
        Assert.Contains("DenseGasSpeedMul : SwimShare()", Script("PlayerController.Movement.cs"));
        Assert.Contains("bool beam = on && LampHasBeam;", Script("PlayerController.Gear.cs"));
        Assert.Contains("\"aquaris_light\"", Script("HudUi.GearStrip.cs"));
        Assert.Contains("ui.suit.status_aquaris", Script("CraftingTechShipUI.Suit.cs"));
    }
}
