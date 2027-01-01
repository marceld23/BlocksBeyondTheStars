// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The energy bow's client half (#4183–#4185): <see cref="DrawTrigger"/> (hold to draw, let go to shoot, every way a
/// draw is dropped), the bow's stance and model read from the item data, the string's geometry (<see cref="BowPose"/>),
/// the look of its arrow, the draw on the wire and against the real server, and the Unity wiring as source text (the
/// Unity scripts cannot load headless — the UI wiring guards' pattern). The first-person view is in
/// <see cref="EnergyBowViewTests"/>.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class EnergyBowTests
{
    private const string Bow = "energy_bow";
    private const float Frame = 1f / 60f;

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly HeldItemShapes.Rgb Grey = new(0.5f, 0.5f, 0.5f);

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static float DrawSeconds => Content.GetItem(Bow)!.Tool!.DrawSeconds;

    /// <summary>Runs <paramref name="seconds"/> of frames with the same inputs; returns what the trigger asked for (the
    /// charge is the last release's, NaN without one).</summary>
    private static (int Started, int Full, int Released, int Cancelled, float Charge) Run(
        DrawTrigger trigger, float seconds, bool held, bool inHand = true, bool ready = true)
    {
        int started = 0, full = 0, released = 0, cancelled = 0;
        float charge = float.NaN;
        int frames = (int)MathF.Round(seconds / Frame);
        for (int i = 0; i < frames; i++)
        {
            var step = trigger.Update(Frame, held, inHand, ready, DrawSeconds);
            started += step.Started ? 1 : 0;
            full += step.Full ? 1 : 0;
            cancelled += step.Cancelled ? 1 : 0;
            if (step.Released)
            {
                released++;
                charge = step.Charge;
            }
        }

        return (started, full, released, cancelled, charge);
    }

    // ── the trigger ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void ThePress_ShootsNothing_TheReleaseShoots_WithTheDrawReached()
    {
        var trigger = new DrawTrigger();
        var press = Run(trigger, DrawSeconds * 0.5f, held: true);
        Assert.Equal((1, 0, 0, 0), (press.Started, press.Full, press.Released, press.Cancelled));
        Assert.True(trigger.Drawing);
        Assert.InRange(trigger.Charge, 0.42f, 0.52f);

        var release = Run(trigger, 0.2f, held: false);
        Assert.Equal((0, 0, 1, 0), (release.Started, release.Full, release.Released, release.Cancelled)); // one shot, once
        Assert.InRange(release.Charge, 0.42f, 0.52f);
        Assert.Equal(DrawTrigger.Phase.Idle, trigger.State);
        Assert.Equal(0f, trigger.Charge);
    }

    [Fact]
    public void ATap_IsAWeakShot()
    {
        var trigger = new DrawTrigger();
        Run(trigger, 3 * Frame, held: true);
        var release = Run(trigger, Frame, held: false);
        Assert.Equal(1, release.Released);
        Assert.InRange(release.Charge, 0f, 0.06f);
    }

    [Fact]
    public void AFullDraw_TellsOnce_AndStaysFull_ForAsLongAsTheControlIsHeld()
    {
        var trigger = new DrawTrigger();
        var hold = Run(trigger, DrawSeconds + 3f, held: true);
        Assert.Equal((1, 1, 0, 0), (hold.Started, hold.Full, hold.Released, hold.Cancelled)); // the ready tone plays once
        Assert.Equal(1f, trigger.Charge);

        var release = Run(trigger, Frame, held: false);
        Assert.Equal(1f, release.Charge);
    }

    [Fact]
    public void TheDrawIsDropped_WhenTheHandCanNoLongerShoot_AndTheControlMustBePressedAgain()
    {
        var trigger = new DrawTrigger();
        Run(trigger, 0.3f, held: true);
        var gone = Run(trigger, 0.1f, held: true, inHand: false); // another item, a carried block, the binoculars, down
        Assert.Equal((0, 0, 0, 1), (gone.Started, gone.Full, gone.Released, gone.Cancelled));
        Assert.Equal(DrawTrigger.Phase.Blocked, trigger.State);

        var back = Run(trigger, 0.5f, held: true); // the bow is back while the control is still down: no new draw
        Assert.Equal((0, 0, 0, 0), (back.Started, back.Full, back.Released, back.Cancelled));
        var let = Run(trigger, 0.1f, held: false); // … and letting go shoots nothing
        Assert.Equal(0, let.Released);

        Assert.Equal(1, Run(trigger, 0.1f, held: true).Started);
    }

    [Fact]
    public void AControlAlreadyDown_WhenTheBowComesIntoTheHand_StartsNothing()
    {
        var trigger = new DrawTrigger();
        Run(trigger, 0.5f, held: true, inHand: false); // the drill's hold, then a scroll to the bow
        var held = Run(trigger, 1f, held: true);
        Assert.Equal((0, 0, 0, 0), (held.Started, held.Full, held.Released, held.Cancelled));
        Assert.Equal(0, Run(trigger, 0.1f, held: false).Released);
        Assert.Equal(1, Run(trigger, 0.1f, held: true).Started);
    }

    [Fact]
    public void APressWithAnEmptySuit_Waits_AndDrawsOnceTheSuitCanPay()
    {
        var trigger = new DrawTrigger();
        var empty = Run(trigger, 0.5f, held: true, ready: false);
        Assert.Equal((0, 0, 0, 0), (empty.Started, empty.Full, empty.Released, empty.Cancelled));
        Assert.Equal(DrawTrigger.Phase.Waiting, trigger.State); // the Unity side says "not enough suit energy" on this edge
        Assert.Equal(1, Run(trigger, 0.1f, held: true).Started); // no second press needed

        var other = new DrawTrigger();
        Run(other, 0.5f, held: true, ready: false);
        var let = Run(other, 0.1f, held: false);
        Assert.Equal((0, 0, 0, 0), (let.Started, let.Full, let.Released, let.Cancelled)); // let go before that: no shot
        Assert.Equal(DrawTrigger.Phase.Idle, other.State);
    }

    [Fact]
    public void ALostFrame_DropsTheDraw_AndAControlStillDownIsNoNewPress()
    {
        var trigger = new DrawTrigger();
        Run(trigger, 0.4f, held: true);
        Assert.True(trigger.Cancel());  // a menu opened: the on-foot input did not run
        Assert.False(trigger.Cancel()); // only a draw that is on is dropped
        Assert.Equal(0f, trigger.Charge);

        var back = Run(trigger, 1f, held: true);
        Assert.Equal((0, 0, 0, 0), (back.Started, back.Full, back.Released, back.Cancelled));
        Run(trigger, 0.1f, held: false);
        Assert.Equal(1, Run(trigger, 0.1f, held: true).Started);
    }

    // ── the data: stance, model, look ────────────────────────────────────────────────────────

    [Fact]
    public void TheBow_IsRecognisedFromItsData_AndTheHuntersBowStaysAsItWas()
    {
        var item = Content.GetItem(Bow)!;
        Assert.Equal(HeldStanceKeys.Bow, item.HeldStance);
        Assert.Equal(HeldItemShapes.BowKind, HeldStances.RangedWeaponKind(item.HeldStance));
        Assert.Equal("Gun", HeldStances.RangedWeaponKind(null));
        Assert.Equal("Gun", HeldStances.RangedWeaponKind(HeldStanceKeys.Upright)); // a stance only a blade honours

        Assert.Equal(HeldStance.Bow, HeldStances.For(HeldItemShapes.BowKind, item.HeldStance));
        Assert.Equal(HeldStance.Level, HeldStances.For(HeldItemShapes.BowKind, null)); // the wilderness hunter's bow (#2647)
        Assert.Equal(HeldStance.Level, HeldStances.For("Gun", HeldStanceKeys.Bow));    // only a bow honours the stance
        Assert.Equal(HeldStance.Raised, HeldStances.For("Blade", HeldStanceKeys.Bow));

        // First person: the stave tipped up to stand, the hand in the rest pose every level item has. Third person:
        // carried upright in front of the hip.
        Assert.Equal((-84f, 0f, 0f), HeldStances.RestTurn(HeldStance.Bow));
        Assert.True(HeldStances.HandKeepsRestPose(HeldStance.Bow));
        Assert.InRange(HeldStances.CarryTip(HeldStance.Bow), 60f, 80f);
        Assert.False(HeldStances.Chops(HeldStance.Bow));

        // No other item is a draw weapon, and no other item names the stance.
        Assert.Equal(new[] { Bow }, Content.Items.Values.Where(i => i.HeldStance == HeldStanceKeys.Bow).Select(i => i.Key));
    }

    [Fact]
    public void TheBowsModel_IsItsOwn_WithEmittersOnBothTips_AndNoStringBox()
    {
        var item = Content.GetItem(Bow)!;
        var parts = HeldItemShapes.BowParts(Grey, item.HeldModel);
        Assert.Equal(item.HeldModel!.Count, parts.Count);

        Assert.True(BowPose.Tips(parts, out var upper, out var lower));
        Assert.True(upper.Z > 0.4f && lower.Z < -0.4f, "the string spans the whole bow");
        Assert.Equal(upper.Y, lower.Y, 4);
        Assert.Equal(upper.Z, -lower.Z, 4); // the bow is symmetric round the fist
        Assert.True(upper.Y > 0.05f, "the limbs bend toward +Y, the side of the string");
        foreach (var tip in parts.Where(p => p.Position == upper || p.Position == lower))
        {
            Assert.Equal(HeldMaterials.Energy, tip.Material); // the emitters: the client strings the bow between them
        }

        // The string is drawn as light, never as a box: nothing thin runs from tip to tip.
        Assert.DoesNotContain(parts, p => p.Size.Z > 0.5f);

        // The grip sits in the fist at the model's origin, like every held model.
        Assert.Equal(Vector3.Zero, HeldHands.HandlePoint(parts));
        Assert.Contains(parts, p => p.Position == Vector3.Zero);

        // Without a model of its own a bow is the hunter's wooden one, string box included.
        var wooden = HeldItemShapes.BowParts(Grey, null);
        Assert.Equal(HeldItemShapes.NpcToolParts(HeldItemShapes.BowKind, Grey)!.Count, wooden.Count);
        Assert.Contains(wooden, p => p.Size.Z > 0.5f);
        Assert.False(HeldItemShapes.IsShapedKind(HeldItemShapes.BowKind)); // not a kind the tool-look editor offers
    }

    [Fact]
    public void TheArrowsLook_IsATravellingViolet_AndAFullerDrawFliesBigger()
    {
        var look = FxStyleResolver.ForTool(Bow, Content.GetItem(Bow)!.Tool);
        Assert.Equal(FxStyles.EnergyArrow, look.Style);
        Assert.True(FxStyleResolver.IsTravelling(look.Style));
        Assert.False(FxStyleResolver.IsBeam(look.Style));
        Assert.False(FxStyleResolver.IsMelee(look.Style));
        Assert.Equal(60f, look.Speed);
        Assert.True(look.Color.B > look.Color.R && look.Color.R > look.Color.G, "violet: blue over red over green");
        Assert.True(FxStyleResolver.TryParseHex("#a45cff", out var violet));
        Assert.Equal(violet, look.Color);

        var fallback = FxStyleResolver.DefaultColor(FxStyles.EnergyArrow); // a pack's arrow without a colour is violet too
        Assert.Equal(violet.R, fallback.R, 2);
        Assert.Equal(violet.G, fallback.G, 2);
        Assert.Equal(violet.B, fallback.B, 2);

        Assert.Equal(0.7f, BowPose.ArrowSize(0f), 3);
        Assert.Equal(1.2f, BowPose.ArrowSize(1f), 3);
        Assert.Equal(1.2f, BowPose.ArrowSize(7f), 3);
        Assert.Equal(0.7f, BowPose.ArrowSize(float.NaN), 3);
        Assert.Equal("energy_bow_shot", FxStyleResolver.EnergyArrowShotCue);
    }

    // ── the string ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public void TheString_RunsStraightAtRest_AndIsHeldBackAtTheNock_WithTheArrowPastTheStave()
    {
        var parts = HeldItemShapes.BowParts(Grey, Content.GetItem(Bow)!.HeldModel);
        Assert.True(BowPose.Tips(parts, out var upper, out var lower));

        var rest = BowPose.Nock(upper, lower, 0f);
        Assert.Equal(upper.Y, rest.Y, 4); // on the line between the tips
        Assert.True(rest.Z > 0.05f, "above the fist, so the arrow passes over the hand");
        var full = BowPose.Nock(upper, lower, 1f);
        Assert.Equal(rest.Y + BowPose.MaxPull, full.Y, 4); // pulled toward the archer (+Y)
        Assert.Equal(rest.Z, full.Z, 4);
        var half = BowPose.Nock(upper, lower, 0.5f);
        Assert.Equal((rest.Y + full.Y) * 0.5f, half.Y, 4);

        // The arrow points away from the archer (−Y), beside the stave, and its head is in front of the stave at every draw.
        foreach (float draw in new[] { 0f, 0.5f, 1f })
        {
            var nock = BowPose.Nock(upper, lower, draw);
            var head = BowPose.ArrowHead(nock);
            Assert.Equal(nock.Y - BowPose.ArrowLength, head.Y, 4);
            Assert.True(head.Y < -0.1f, $"draw {draw}: the head lies past the stave");
            Assert.True(MathF.Abs(head.X) > 0.025f, "beside the stave, not through it");
        }

        // A model without two ends has no string.
        Assert.False(BowPose.Tips(null, out _, out _));
        Assert.False(BowPose.Tips(new List<HeldItemShapes.Part> { parts[0] }, out _, out _));
    }

    [Fact]
    public void TheShownDraw_ComesBackFastAndSlowsIntoTheFullDraw()
    {
        Assert.Equal(0f, BowPose.Shown(0f));
        Assert.Equal(1f, BowPose.Shown(1f));
        Assert.Equal(0f, BowPose.Shown(-3f));
        Assert.Equal(1f, BowPose.Shown(3f));
        Assert.Equal(0f, BowPose.Shown(float.NaN));
        Assert.True(BowPose.Shown(0.5f) > 0.5f);
        float last = 0f;
        for (int i = 1; i <= 20; i++)
        {
            float shown = BowPose.Shown(i / 20f);
            Assert.True(shown > last, "the string never comes forward while the control is held");
            last = shown;
        }
    }

    [Fact]
    public void TheReleasedString_SnapsBack_SwingsThroughItsRestLine_AndStandsStill()
    {
        Assert.Equal(1f, BowPose.Snap(0f, 1f), 3);   // it starts where it was held
        Assert.Equal(0.6f, BowPose.Snap(0f, 0.6f), 3);
        Assert.True(MathF.Abs(BowPose.Snap(0.05f, 1f)) < 0.15f, "back at its rest line within a few frames");
        Assert.Equal(0f, BowPose.Snap(BowPose.SnapSeconds, 1f));
        Assert.Equal(0f, BowPose.Snap(2f, 1f));
        Assert.Equal(0f, BowPose.Snap(-1f, 1f));
        Assert.Equal(0f, BowPose.Snap(float.NaN, 1f));
        Assert.Equal(0f, BowPose.Snap(0.1f, 0f)); // a string that was not drawn does not swing

        float min = 0f, max = 0f;
        for (float t = 0.02f; t < BowPose.SnapSeconds; t += 0.002f)
        {
            float v = BowPose.Snap(t, 1f);
            min = MathF.Min(min, v);
            max = MathF.Max(max, v);
        }

        Assert.True(min < -0.02f, "it swings through its rest line");
        Assert.True(min > -BowPose.SnapShare && max < 0.5f, "… by a small share of the draw, each swing smaller");
        Assert.True(MathF.Abs(BowPose.Snap(BowPose.SnapSeconds - 0.005f, 1f)) < 0.01f, "it comes to rest without a jump");
    }

    [Fact]
    public void TheFollowThrough_IsAShortNod_ThatEndsAtRest()
    {
        Assert.Equal(0f, BowPose.FollowThrough(0f));
        Assert.Equal(0f, BowPose.FollowThrough(-1f));
        Assert.Equal(0f, BowPose.FollowThrough(BowPose.AimHoldSeconds));
        Assert.Equal(0f, BowPose.FollowThrough(float.NaN));
        float peak = 0f;
        for (float t = 0.005f; t < BowPose.AimHoldSeconds; t += 0.005f)
        {
            float v = BowPose.FollowThrough(t);
            Assert.InRange(v, 0f, 1f);
            peak = MathF.Max(peak, v);
        }

        Assert.InRange(peak, 0.5f, 1f);
        Assert.True(BowPose.FollowThrough(BowPose.AimHoldSeconds - 0.005f) < 0.05f);
    }

    // ── the wire and the real server ─────────────────────────────────────────────────────────

    [Fact]
    public void TheAttack_CarriesTheDraw()
    {
        var transport = new RecordingClientTransport();
        using var client = new NetworkClient(transport);
        client.Connect("server", 0);

        client.SendAttackEntity("enemy-7", new Vector3f(0f, 0.5f, 1f), 0.75f);
        client.SendAttackEntity("enemy-8", new Vector3f(1f, 0f, 0f)); // every other weapon: no draw

        var sent = transport.Sent.OfType<AttackEntityIntent>().ToList();
        Assert.Equal(2, sent.Count);
        Assert.Equal(("enemy-7", 0.75f, 0.5f), (sent[0].EntityId, sent[0].Charge, sent[0].DirY));
        Assert.Equal(("enemy-8", 0f), (sent[1].EntityId, sent[1].Charge));
    }

    [Theory]
    [InlineData(1f, 60f)]  // a full draw: the bow's whole damage
    [InlineData(0.5f, 39f)]
    [InlineData(0f, 18f)]  // a tap: the 30 % share
    public void ARealClientsArrow_HurtsAMachineByItsDraw_OnTheRealServer(float charge, float damage)
    {
        using var h = new ClientServerHarness(TestContent.Shared);
        h.Join("Archer");
        Assert.NotNull(h.JoinAccepted);
        var session = h.Server.Sessions.Values.Single(s => s.State.PlayerId == h.JoinAccepted!.PlayerId);
        var p = session.State;
        p.AboardShip = false;
        p.Position = new Vector3f(100.5f, 300f, 100.5f); // open sky: nothing blocks the line
        p.SuitEnergy = 100f;
        p.Inventory.SetSlot(0, new ItemStack(Bow, 1));
        p.SelectedHotbarSlot = 0;
        h.Server.SpawnPlanetEnemyAtForTest(new Vector3f(108.5f, 300f, 100.5f), damagePerSecond: 0f); // inside a tap's reach
        var machine = h.Server.PlanetEnemies[^1];
        machine.Hull = 500f;
        machine.HullMax = 500f;

        h.Client.SendAttackEntity(machine.Id, new Vector3f(1f, 0f, 0f), charge);
        h.Server.Tick(0.01); // the intent is handled first; the machine has not moved yet

        Assert.Equal(500f - damage, machine.Hull, 2);
        Assert.InRange(p.SuitEnergy, 98.9f, 99.001f); // one energy an arrow, whatever the draw
    }

    // ── the Unity wiring ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void TheUnitySide_DrawsOnTheHold_AndShootsOnTheRelease()
    {
        string bow = Script("PlayerController.Bow.cs");
        Assert.Contains("InputMap.Held(InputAction.PrimaryFire) || InputMap.PrimaryHeld()", bow); // the fire key, the pad, touch — and the left click
        Assert.Contains("_bowTrigger.Update(", bow);
        Assert.Contains("!CarryHoldsHands && !BinocularsRaised && Game.Health > 0f", bow);
        Assert.Contains("Game.SuitEnergy >= tool.EnergyPerUse", bow);
        Assert.Contains("AttackNearestEnemy(charge);", bow);
        Assert.Contains("if (!WeaponSwingReady())", bow); // the weapon's own time between two arrows
        Assert.Contains("\"ui.hud.bow_hold\"", bow);
        Assert.Contains("\"srv.attack.no_energy\"", bow);
        Assert.Contains("\"energy_bow_draw\"", bow);
        Assert.Contains("\"energy_bow_ready\"", bow);

        // Nothing fires on the press: both press-fire sites step aside for a draw weapon.
        string controller = Script("PlayerController.cs");
        Assert.Contains("InputMap.Down(InputAction.PrimaryFire) && !HoldingDrawWeapon() && WeaponSwingReady()", controller);
        Assert.Contains("HandleBowWeapon();", controller);
        Assert.Contains("LateBowWeapon();", controller);
        Assert.Contains("if (!HoldingDrawWeapon() && WeaponSwingReady())", Script("PlayerController.Interact.cs"));

        // The shot is the ordinary attack with the draw, reaching as far as the draw; the reticle follows it.
        string combat = Script("PlayerController.Combat.cs");
        Assert.Contains("float reach = HeldReach(heldTool, charge);", combat);
        Assert.Contains("drawn ? charge : 0f);", combat);
        Assert.Contains("HeldReach(HeldTool(), AimCharge)", combat);
        Assert.Contains("FxStyles.EnergyArrow => WeaponFxKind.Projectile", combat);
        Assert.Contains("case FxStyles.EnergyArrow: audio.Cue(FxStyleResolver.EnergyArrowShotCue);", combat);

        // The bow's model, its string and where its arrow leaves from.
        string held = Script("HeldItem.cs");
        Assert.Contains("HeldStances.RangedWeaponKind(def.HeldStance) == HeldItemShapes.BowKind", held);
        Assert.Contains("HeldItemShapes.BowParts(rgb, model)", held);
        Assert.Contains("EnergyBowString.Attach(holder, shaped);", held);
        Assert.Contains("world = bowString.ArrowHeadWorld;", held);

        // The arrow's effect, for the own shot and another player's.
        Assert.Contains("case BlocksBeyondTheStars.Shared.Definitions.FxStyles.EnergyArrow:", Script("FxShots.cs"));
        string remote = Script("FxRemote.cs");
        Assert.Contains("RemoteBowShot(avatar, look, from, to, m.Hit);", remote);
        Assert.Contains("FxStyleResolver.ShotCue(look.Style)", remote);
        Assert.Equal(FxStyleResolver.EnergyArrowShotCue, FxStyleResolver.ShotCue(FxStyles.EnergyArrow));

        // The own figure holds the draw; the hunters' shot is the same gesture.
        string avatar = Script("PlayerAvatar.cs");
        Assert.Contains("if (BowGesture(dt, out float raise, out float draw))", avatar);
        Assert.Contains("level *= BowLevel;", avatar);
    }
}
