// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How a held item rests in the hand.</summary>
    public enum HeldStance
    {
        /// <summary>Pointing ahead, level: guns, drills, scanners, gadgets, blocks — everything before #3763.</summary>
        Level,

        /// <summary>A blade: tipped up, so its length shows instead of only its end.</summary>
        Raised,

        /// <summary>A pick: the handle tipped up further and turned to show its side, the head across the top; it chops
        /// instead of jabbing.</summary>
        Pick,

        /// <summary>A sword (#4113): a blade that stands up in the fist. Its item data says so
        /// (<see cref="ItemDefinition.HeldStance"/> <see cref="HeldStanceKeys.Upright"/>); it slashes like every blade.</summary>
        Upright,

        /// <summary>A bow a player shoots (#4184): the stave stands upright in the outstretched fist, its string toward
        /// the player. Its item data says so (<see cref="ItemDefinition.HeldStance"/> <see cref="HeldStanceKeys.Bow"/>);
        /// it is drawn and let go (<see cref="BowPose"/>) instead of swung.</summary>
        Bow,

        /// <summary>A rifle (#4920): a gun pointing ahead, held with both hands. Its item data says so
        /// (<see cref="ItemDefinition.HeldStance"/> <see cref="HeldStanceKeys.Rifle"/>); <see cref="RiflePose"/> says where the
        /// hands are.</summary>
        Rifle,
    }

    /// <summary>
    /// The rest pose and the use motion of a held item by its stance (#3763 — Justus, 2026-11-17: "sometimes you do not hold
    /// weapons and tools properly! The guardian sword, for example. The wooden pickaxe has a drill animation???").
    /// <para>Every held model is built along +Z, and the first-person view had one rest pose for all of them: a sword pointed
    /// straight away from the eye like a gun, so a narrow blade shrank to a short stick, and the pickaxe's handle hid its
    /// head. The wooden pickaxe is also a <c>drill</c> by its tool kind (that is what makes it mine), and the client gave
    /// it everything a drill has — the spin-up flourish and its sound, the forward jab, the drill loop while mining.</para>
    /// <para><b>A pick is recognised from the data, never from a key:</b> a drill-kind tool whose own held model has no
    /// bit on its axis (<see cref="HeldDrillBit.SpinParts"/>) — the rule that already kept the pickaxe's head from
    /// spinning. It is the held kind <see cref="PickKind"/>: no flourish, no drill sounds, an overhead chop.</para>
    /// </summary>
    public static class HeldStances
    {
        /// <summary>The held kind (<c>HeldItem.Kind</c> by name) of a pick.</summary>
        public const string PickKind = "Pick";

        /// <summary>Whether a drill-kind tool with this model of its own is a pick: the model has boxes and none of them
        /// is a bit on the drill's axis. A drill without a model of its own (the kind's default drill) is never one.</summary>
        public static bool IsPick(IReadOnlyList<HeldItemShapes.Part>? ownModel)
            => ownModel is { Count: > 0 } && HeldDrillBit.SpinParts(ownModel).Count == 0;

        /// <summary><see cref="IsPick"/> for an item's held model as the item data has it (null or empty: no model of its
        /// own, so never a pick).</summary>
        public static bool IsPickModel(IReadOnlyList<HeldModelPart>? heldModel)
            => heldModel is { Count: > 0 }
               && IsPick(HeldItemShapes.Parts("Drill", new HeldItemShapes.Rgb(0.6f, 0.6f, 0.6f), heldModel));

        /// <summary>The stance of a held kind (<c>HeldItem.Kind</c> by name).</summary>
        public static HeldStance For(string? heldKind) => For(heldKind, null);

        /// <summary>The stance of a held kind (<c>HeldItem.Kind</c> by name) for an item whose data names
        /// <paramref name="itemStance"/> (<see cref="ItemDefinition.HeldStance"/>, null for none). Only a blade honours
        /// <see cref="HeldStanceKeys.Upright"/>: the swords stand up, the machete, the knife, the club and the spear keep
        /// the 34° of <see cref="HeldStance.Raised"/> (#4113 — the player was fine with those). Only a bow honours
        /// <see cref="HeldStanceKeys.Bow"/> (#4184): the wilderness hunter's bow names no stance and is carried level as
        /// before. Only a gun honours <see cref="HeldStanceKeys.Rifle"/> (#4920).</summary>
        public static HeldStance For(string? heldKind, string? itemStance) => heldKind switch
        {
            "Blade" => itemStance == HeldStanceKeys.Upright ? HeldStance.Upright : HeldStance.Raised,
            PickKind => HeldStance.Pick,
            HeldItemShapes.BowKind => itemStance == HeldStanceKeys.Bow ? HeldStance.Bow : HeldStance.Level,
            "Gun" => itemStance == HeldStanceKeys.Rifle ? HeldStance.Rifle : HeldStance.Level,
            _ => HeldStance.Level,
        };

        /// <summary>The held kind (<c>HeldItem.Kind</c> by name) of a ranged weapon whose data names
        /// <paramref name="itemStance"/>: <see cref="HeldItemShapes.BowKind"/> for <see cref="HeldStanceKeys.Bow"/>
        /// (#4184), a gun otherwise.</summary>
        public static string RangedWeaponKind(string? itemStance)
            => itemStance == HeldStanceKeys.Bow ? HeldItemShapes.BowKind : "Gun";

        /// <summary>First person: the turn (degrees) added to the shared rest turn. A negative X tips the item's far end
        /// up; Y turns it toward the middle of the view; Z rolls it.
        /// <para>#4112/#4113 (player reports 2026-11-29, "the pickaxe looks held by its tip", "the sword points forward"):
        /// the first numbers of #3763 were too shy. The pick's head lies across the handle along the model's Y, so tipping
        /// the handle up alone kept the head in the plane of the view direction — seen end-on, its top point leaning back
        /// over the hand, 60° to the handle on screen. A 70° turn shows the pick from the side, the head across the
        /// handle's end at a right angle (the way block games show a pick); its chop then sweeps down and to the left in
        /// the view. A sword tipped up 34° still pointed at the crosshair; at 60° it stands up in the upper middle of the
        /// view, leaning in, and its slash runs from the upper right through the lower middle to the upper left.
        /// <c>HeldStanceViewTests</c> rebuilds both with the view's maths.</para>
        /// <para>#4184: a bow's stave runs along the model's Z with its string on +Y, so tipping it up 84° (78° with the
        /// shared rest turn) stands the stave up at the right of the view, leaning a little away, and turns the string to
        /// the player. Drawing brings it to the middle (<see cref="BowPose.Aim"/>).</para></summary>
        public static (float X, float Y, float Z) RestTurn(HeldStance stance) => stance switch
        {
            HeldStance.Raised => (-34f, -8f, -10f),
            HeldStance.Upright => (-60f, -8f, -10f),
            HeldStance.Pick => (-55f, -70f, 0f),
            HeldStance.Bow => (-84f, 0f, 0f),
            HeldStance.Rifle => (-2f, 2f, 0f), // #4920: nearly the pistol's, its long barrel a little further off the crosshair
            _ => (0f, 0f, 0f),
        };

        /// <summary>First person: the shift (metres) added to the shared rest position — a tipped-up item sits a little
        /// lower and nearer, so its upper end stays inside the view.</summary>
        public static (float X, float Y, float Z) RestShift(HeldStance stance) => stance switch
        {
            HeldStance.Raised or HeldStance.Upright => (0f, -0.05f, -0.03f),
            HeldStance.Pick => (0f, -0.06f, -0.04f),
            HeldStance.Rifle => (-0.02f, -0.015f, -0.02f),
            _ => (0f, 0f, 0f),
        };

        /// <summary>First person: whether the suit hand keeps the rest pose every level item has (the drill's: the forearm
        /// reaching in from the lower right corner) while only the item stands up in the fist. Marcel's acceptance of #4113
        /// (2026-11-29, "the hand on the sword does not look like on the drill"): the hand is built along the item, so a
        /// sword tipped up 54° tipped its forearm down with it — hanging steeply below the fist (−72° on screen against
        /// the drill's −40°) instead of reaching in toward the eye. <c>Viewmodel</c> turns the hand back round the fist by
        /// the stance's turn. Only the sword: the blades and the pick were accepted as they are.</summary>
        public static bool HandKeepsRestPose(HeldStance stance) => stance is HeldStance.Upright or HeldStance.Bow; // #4184: a bow stands in the fist like a sword

        /// <summary>Third person: how far (degrees) the carried item tips up from level in the hand. A sword stands up in the
        /// fist in front of the hip (#4113), clear of the chest and the head; a pick keeps its head in the forward plane —
        /// that is how it is really carried, and from the side it reads (only the first-person view turns it, #4112).</summary>
        public static float CarryTip(HeldStance stance) => stance switch
        {
            HeldStance.Raised => 38f,
            HeldStance.Upright => 75f,
            HeldStance.Pick => 48f,
            HeldStance.Bow => 70f, // #4184: the stave stands up in front of the hip, its string to the body
            _ => 0f,
        };

        /// <summary>Whether the stance's use motion is the overhead chop (first person) instead of the forward jab.</summary>
        public static bool Chops(HeldStance stance) => stance == HeldStance.Pick;

        /// <summary>Justus, 2026-11-23 ("when I use a drill it goes up and down — take that out and keep only the spin"): a
        /// drill whose bit spins holds still while it mines — the turning bit is its use motion, in first person and on every
        /// figure. Everything else keeps its jab or chop (a pick has no bit and chops).</summary>
        public static bool HoldsStillWhileUsed(HeldStance stance, bool spinningBit) => spinningBit && !Chops(stance);

        /// <summary>The chop's pitch (degrees, added to the rest turn) at <paramref name="t"/> 0..1 of the swing: a short
        /// wind-up back over the shoulder, the strike down past level, and back to rest — 0 at both ends.</summary>
        public static float ChopPitch(float t)
        {
            t = Math.Min(1f, Math.Max(0f, t));
            if (t < ChopWindUp)
            {
                return -ChopBack * Ease(t / ChopWindUp);
            }

            if (t < ChopStrike)
            {
                return Lerp(-ChopBack, ChopDown, Ease((t - ChopWindUp) / (ChopStrike - ChopWindUp)));
            }

            return ChopDown * (1f - Ease((t - ChopStrike) / (1f - ChopStrike)));
        }

        /// <summary>How far the chop winds up back (degrees) …</summary>
        public const float ChopBack = 16f;

        /// <summary>… and strikes down past the rest pose.</summary>
        public const float ChopDown = 78f;

        /// <summary>The share of the swing spent winding up …</summary>
        public const float ChopWindUp = 0.22f;

        /// <summary>… and the moment the head lands.</summary>
        public const float ChopStrike = 0.55f;

        private static float Ease(float x) => x * x * (3f - (2f * x));

        private static float Lerp(float a, float b, float x) => a + ((b - a) * x);
    }
}
