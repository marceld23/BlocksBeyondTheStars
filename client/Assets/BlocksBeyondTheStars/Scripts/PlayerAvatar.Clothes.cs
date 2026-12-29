// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.People;
using UnityEngine;
using GearLook = BlocksBeyondTheStars.Shared.State.GearLook;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The clothes and the joints of the figure (#4775, #4777). <see cref="FigureClothes"/> decides who wears what; the materials here
    /// change between the sewn cloth and the plain suit weave of a figure that has a painting on its body (<see cref="AvatarColours"/>).
    /// The helmet, the collar and a suited neck are a material of their own (<see cref="_shell"/>): no seams there.
    /// <para>Three pairs of parts are built for every figure and one of each is drawn: the shoulder as a cap on the arm, or as the
    /// block the chest armour is fitted to; the knee without a block, or with a machine's servo.</para>
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>The joints of a machine: dark servo metal.</summary>
        private static readonly Color ServoTone = new Color(0.30f, 0.32f, 0.36f);

        /// <summary>The band round the elbows: a neutral dark grey that goes with every sleeve. A little warm, because the sky lights it blue.</summary>
        private static readonly Color BandTone = new Color(0.31f, 0.29f, 0.26f);

        private static Texture2D _clothBody, _clothArm; // the seams and panels; the suit weave where a texture pack brought its own

        private Material _shell, _boots, _armJoint, _legJoint;
        private readonly List<GameObject> _shoulderBlocks = new List<GameObject>(2), _shoulderCaps = new List<GameObject>(2), _kneeBlocks = new List<GameObject>(2);

        private static void LoadCloth()
        {
            bool shipped = GameTextures.LayerOf("avatar_suit") == TextureLayer.Official;
            _clothBody = shipped ? LoadTex("avatar_cloth_body") ?? _suitTex : _suitTex;
            _clothArm = shipped ? LoadTex("avatar_cloth_arm") ?? _suitTex : _suitTex;
        }

        private void MakeClothes()
        {
            _torso = BodyLit(_torsoColor, _suitTex);
            _shell = BodyLit(_torsoColor, _suitTex);
            _arms = BodyLit(_armsColor, _suitTex);
            _legs = BodyLit(_legsColor, _suitTex);
            _boots = BodyLit(_legsColor, _suitTex);
            _armJoint = BodyLit(_armsColor, _suitTex);
            _legJoint = OwnLit(ServoTone, _suitTex);
            _colours.Sew(_torso, _suitTex, _clothBody);
            _colours.Sew(_arms, _suitTex, _clothArm);
            _colours.Sew(_legs, _suitTex, _clothBody);
            _colours.Sew(_boots, _suitTex, _clothBody);
            _colours.Sew(_armJoint, _suitTex, null); // a plain band
            TintClothes();
        }

        /// <summary>The clothes in the figure's colours: when it is built, when it turns out to be a machine and whenever it is recoloured
        /// (the editors, a remote player's new colours).</summary>
        private void TintClothes()
        {
            if (_torso == null)
            {
                return;
            }

            _colours.Set(_torso, _torsoColor);
            TintShell();
            _colours.Set(_arms, _armsColor);
            _colours.Set(_legs, _legsColor);
            _colours.Set(_boots, _legsColor, JointTone(_legsColor));
            bool servo = _colours.Clothes.Elbow == ElbowLook.Servo;
            _colours.Set(_armJoint, servo ? ServoTone : JointTone(_armsColor), servo ? ServoTone : BandTone);
            _colours.Set(_legJoint, ServoTone);
        }

        /// <summary>The helmet, the collar and the suited neck: under the hood of a closed suit in the tone of that suit, so no strip of the
        /// own colour shows between hood and jacket. A figure with a painting on its body keeps its own there, too.</summary>
        private void TintShell()
        {
            int suit = ClosedSuit.HoodedStyle(_gearMask);
            _colours.Set(_shell, _torsoColor, suit == 0 ? (Color?)null : ShaderColor.Srgb(SuitClothColor(suit, SuitCloth.Suit)));
        }

        /// <summary>A joint without a band, and a boot, is the limb's colour, a touch darker.</summary>
        private static Color JointTone(Color limb) => new Color(limb.r * 0.78f, limb.g * 0.78f, limb.b * 0.78f, limb.a);

        /// <summary>Shows one shoulder of the two on each side, and the knee blocks of a machine. Idempotent, called with the suit's own
        /// parts (<see cref="ApplySuitPackVisible"/>).</summary>
        private void ApplyJointsVisible()
        {
            bool plates = ChestPieceWorn;
            ShowSuitParts(_shoulderBlocks, _visible && plates);
            ShowSuitParts(_shoulderCaps, _visible && !plates);
            ShowSuitParts(_kneeBlocks, _visible && _colours.Clothes.KneeBlocks);
        }

        /// <summary>The cap of an arm: the left one is the mirror image.</summary>
        private static AvatarBox CapOf(bool left)
        {
            var cap = AvatarArmourFit.ShoulderCap;
            return left ? cap.From(-2f * cap.X, 0f) : cap;
        }

        /// <summary>Turns the caps with their arms, up to <see cref="AvatarArmourFit.ShoulderCapTurn"/>. They hang on the arms: only the
        /// rest of a longer way is taken back.</summary>
        private void PlaceShoulderCaps()
        {
            for (int i = 0; i < _shoulderCaps.Count; i++)
            {
                var arm = (i == 0 ? _armL : _armR).localRotation;
                var turned = Quaternion.RotateTowards(Quaternion.identity, arm, AvatarArmourFit.ShoulderCapTurn);
                var back = Quaternion.Inverse(arm) * turned;
                var cap = _shoulderCaps[i].transform;
                cap.localRotation = back;
                cap.localPosition = back * At(CapOf(i == 0));
            }
        }

        /// <summary>Draws the panel on the chest and its light back while the head is <paramref name="pitch"/> degrees down.</summary>
        private void PlaceChestPanel(float pitch)
        {
            for (int i = 0; i < _suitChest.Count; i++)
            {
                _suitChest[i].transform.localPosition = At(i == 0 ? AvatarArmourFit.ChestPanel : AvatarArmourFit.StatusLight)
                    + (Vector3.back * HeadLimits.PanelIn(pitch));
            }
        }

        /// <summary>Tells the head what limits it now (<see cref="HeadLimits"/>).</summary>
        private void FitHead()
        {
            bool plate = ChestPieceWorn;
            bool helmet = _gearMask >= 0 && GearLook.Has(_gearMask, GearLook.Helmet);
            bool hood = _colours.Clothes.Uniform || (helmet && GearLook.HeadStyle(_gearMask) == GearLook.StyleDistru);
            var wear = plate || hood ? HeadWear.Collar : _suit || _machine || helmet ? HeadWear.Helmet : HeadWear.Free;
            _headPose.Fit(wear, plate, _down ? HeadStance.Defeated : _swimming ? HeadStance.Swimming : HeadStance.Upright);
        }
    }
}
