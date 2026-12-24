// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The held item's stance in first person (#3763 — Justus: "sometimes you do not hold weapons and tools properly").
    /// Every held model is built along +Z and the view had one rest pose for all of them, so a sword pointed into the screen
    /// like a gun and the pickaxe's handle hid its head. The rule is <see cref="HeldStances"/> (Client.Core): a blade rests
    /// tipped up, a sword stands up (#4113), a pick is turned to show its side (#4112) — and a pick chops instead of jabbing
    /// forward like a drill.
    /// </summary>
    public sealed partial class Viewmodel
    {
        /// <summary>How much higher a drill rests than the other items (metres): its body clears the right end of the quick bar.
        /// The hand hangs under it at the pistol grip, so it needs more room over the lower edge of the screen than any other.</summary>
        private const float DrillLift = 0.06f;

        /// <summary>The name a hand's material carries once it shows the suit's own colour (<see cref="ShowSuitColour"/>).</summary>
        private const string SuitCloth = "SuitCloth";

        /// <summary>How much lighter the sleeve's cuff gets beside a painted hand: it is built at 0.7 of the painting's colour, and
        /// so close to that colour it reads as the same sleeve, with the painted trim between it and the glove.</summary>
        private const float CuffLift = 1.35f;

        private HeldStance _stance;
        private Vector3 _stanceTurn;  // added to RestEuler
        private Vector3 _stanceShift; // added to RestPos

        /// <summary>Gives the parts of a first-person hand that wear no painting — the cuff, a plain suit's whole hand — the
        /// colour the player chose. Their colour is stored in linear and the engine turns a material's colour linear once more, so
        /// a green sleeve was a black box beside the painted glove, whose texture is converted once. The materials are shared by
        /// every hand of that colour: each is put right once.</summary>
        private static void ShowSuitColour(GameObject model)
        {
            if (model == null || QualitySettings.activeColorSpace != ColorSpace.Linear)
            {
                return;
            }

            var parts = model.GetComponentsInChildren<MeshRenderer>(true);
            bool painted = System.Array.Exists(parts, r => r.name == "HandPart" && r.sharedMaterial != null && r.sharedMaterial.mainTexture != null);
            foreach (var part in parts)
            {
                var cloth = part.name == "HandPart" ? part.sharedMaterial : null;
                string done = painted ? SuitCloth + "Lifted" : SuitCloth;
                if (cloth == null || cloth.mainTexture != null || cloth.name == done)
                {
                    continue;
                }

                // Already put right for the other case (the painting came or went): only the lift changes.
                bool again = cloth.name.StartsWith(SuitCloth, System.StringComparison.Ordinal);
                var chosen = again ? cloth.color : cloth.color.gamma;
                float lift = painted ? CuffLift : again ? 1f / CuffLift : 1f;
                cloth.color = new Color(Mathf.Min(1f, chosen.r * lift), Mathf.Min(1f, chosen.g * lift), Mathf.Min(1f, chosen.b * lift), 1f);
                cloth.name = done;
            }
        }

        /// <summary>The kind of the item in the hand, and with it its stance (from <see cref="BuildHeld"/>);
        /// <paramref name="itemStance"/> is the stance the item's data names (#4113: "upright" for a sword).</summary>
        private void SetKind(HeldItem.Kind kind, string itemStance)
        {
            _kind = kind;
            _stance = HeldStances.For(kind.ToString(), itemStance);
            var turn = HeldStances.RestTurn(_stance);
            var shift = HeldStances.RestShift(_stance);
            _stanceTurn = new Vector3(turn.X, turn.Y, turn.Z);
            _stanceShift = new Vector3(shift.X, shift.Y + (kind == HeldItem.Kind.Drill ? DrillLift : 0f), shift.Z);
        }

        /// <summary>#4113 (Marcel's acceptance: "the hand on the sword does not look like on the drill"): the hand is built
        /// along the item, so the stance's turn tipped a sword's forearm steeply down with the blade. Where
        /// <see cref="HeldStances.HandKeepsRestPose"/> says so, the hand is turned back round its palm by the stance's turn: it
        /// sits like under every level item and only the sword stands up in the fist. Swings turn the hand with the item.</summary>
        private void KeepHandPose(GameObject mesh)
        {
            if (HeldStances.HandKeepsRestPose(_stance))
            {
                HeldItem.TurnHand(mesh, Quaternion.Inverse(Quaternion.Euler(RestEuler + _stanceTurn)) * Quaternion.Euler(RestEuler));
            }
        }

        /// <summary>The use motion of everything that is neither a blade, a gun, the gloves nor the bare hand: a pick's
        /// overhead chop (<see cref="HeldStances.ChopPitch"/>), else the forward-down jab of tools, drills and blocks.
        /// <paramref name="t"/> is the swing's progress 0..1, <paramref name="jab"/> its 0→1→0 bell.</summary>
        private void PoseJabOrChop(float t, float jab, bool aroundForearm, ref Vector3 posOff, ref Vector3 rot)
        {
            if (HeldStances.Chops(_stance))
            {
                // The head comes down and forward with the strike; round the forearm the item travels on a longer radius.
                float pitch = HeldStances.ChopPitch(t) * (aroundForearm ? 0.8f : 1f);
                posOff += new Vector3(-0.03f, -0.05f, 0.10f) * jab;
                rot += new Vector3(pitch, -6f * jab, 0f);
                return;
            }

            posOff += new Vector3(-0.05f, -0.06f, 0.12f) * jab;
            rot += new Vector3((aroundForearm ? 34f : 55f) * jab, -8f * jab, 0f);
        }
    }
}
