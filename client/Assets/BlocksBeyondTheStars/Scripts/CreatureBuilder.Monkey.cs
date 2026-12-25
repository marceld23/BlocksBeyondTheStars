// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The monkey of the earth on the biped's rig (<see cref="BuildBiped"/>): the same hips, shoulders, elbows and neck joint
    /// and the shares the server measures an upright body by (<see cref="BipedRules"/>), but a monkey's form — a pear-shaped
    /// body, long arms that thin out to hands with fingers, a light face with a muzzle and a smile, round ears at the sides
    /// of the head, a tail that curls up. The rolled bipeds and Mini-Michi-Paul stay with the shared body.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        private const string MonkeySpecies = "au_monkey";

        /// <summary>The light face: wide at the eyes with a dent between the brows, narrow at the chin. Right, up.</summary>
        private static readonly PartOutline MonkeyFace = new(-0.26f, -0.5f, 0.26f, -0.5f, 0.5f, 0.1f, 0.28f, 0.5f, 0f, 0.36f, -0.28f, 0.5f, -0.5f, 0.1f);

        private void BuildMonkey(GameObject root, NetCreature c)
        {
            float s = Mathf.Clamp(c.Size, 0.3f, 2.5f);
            NewCoat(c, MoodOf(c, 0f, true, true), 1.6f, 1.4f);
            _bodyMat = _coat.Mat(CoatPart.Torso);
            StartFur();

            int idh = CreatureCoat.ProportionHash(c.SpeciesId, c.VoiceSeed);
            float wide = 0.9f + ((idh >> 5) & 7) / 7f * 0.25f; // as on the shared biped
            var body = new GameObject("BodyRig");
            body.transform.SetParent(root.transform, false);

            float legH = s * BipedRules.LegShare, torsoH = s * BipedRules.TorsoShare, torsoW = s * 0.42f * wide, torsoD = s * 0.32f;
            var torso = AddTaperedPart(body.transform, "Torso", new Vector3(0f, legH + (torsoH * 0.46f), 0f), new Vector3(torsoW, torsoH * 1.08f, torsoD), PartTaper.Top(0.76f, 0.8f), _bodyMat);
            WearCoatOf(torso, CoatForms.Torso, CoatPart.Torso, CoatForms.FaceBottom | CoatForms.FaceFront);
            BakeOnto(torso, new BakedPart(new Vector3(0f, legH + (torsoH * 0.42f), torsoD * 0.44f), new Vector3(torsoW * 0.7f, torsoH * 0.82f, torsoD * 0.2f), _coat.Mat(CoatPart.Belly),
                Plate(PlateAxis.Z, PartOutline.EarRound, false, PartTaper.Top(1f, 0.7f, -1f))));

            for (int side = 0; side < 2; side++)
            {
                _legs.Add(AddMonkeyLeg(body.transform, side, new Vector3((side == 0 ? -1f : 1f) * torsoW * 0.29f, legH, 0f), legH, s));
                AddMonkeyArm(body.transform, side, new Vector3((side == 0 ? -1f : 1f) * torsoW * 0.44f, legH + (torsoH * 0.86f), 0f), s);
            }

            AddMonkeyHead(c, body.transform, legH + torsoH, torsoD, s);
            if (c.HasTail)
            {
                AddCurledTail(body.transform, new Vector3(0f, legH + (s * 0.05f), -torsoD * 0.42f), s);
            }

            AddBodyGlow(c, body.transform, legH + (torsoH * 0.5f), 0.66f * s);
            var rig = Describe(c, body.transform, 0.5f * s, legH, idh);
            rig.Arms = _arms.ToArray();
            FinishFur(root, c, body.transform, 0.5f * s, "Torso", "HeadUpper"); // it lives in big troops: two furry parts are enough
            root.AddComponent<CreatureAnimator>().Init(rig);
        }

        /// <summary>A short, sturdy leg on a long foot whose big toe stands off to the inside.</summary>
        private LegRig AddMonkeyLeg(Transform parent, int side, Vector3 hipPos, float length, float s)
        {
            float upper = length * UpperLegShare, lower = length - upper, inside = side == 0 ? 1f : -1f;
            var hip = NewPivot(parent, side == 0 ? "LegL0" : "LegR0", hipPos);
            AddTaperedPart(hip, "Thigh", new Vector3(0f, -upper * 0.42f, 0f), new Vector3(0.15f * s, upper * 1.16f, 0.17f * s), PartTaper.Bottom(0.74f, 0.7f), _coat.Mat(CoatPart.Limb));
            var knee = NewPivot(hip, "Knee", new Vector3(0f, -upper, 0f));
            AddTaperedPart(knee, "Shin", new Vector3(0f, -lower * 0.42f, 0f), new Vector3(0.11f * s, lower * 1.04f, 0.115f * s), PartTaper.Bottom(0.84f, 0.84f), _coat.Mat(CoatPart.LowerLimb));

            var foot = NewPivot(knee, "Foot", new Vector3(0f, -lower, 0f));
            var skin = _coat.Mat(CoatPart.Belly);
            var sole = AddTaperedPart(foot, "Foot", new Vector3(0f, 0.032f, 0.045f) * s, new Vector3(0.125f, 0.064f, 0.21f) * s, PartTaper.Top(0.86f, 0.8f, -0.75f), skin);
            BakeOnto(sole,
                new BakedPart(new Vector3(-0.036f, 0.024f, 0.155f) * s, new Vector3(0.04f, 0.046f, 0.05f) * s, skin),
                new BakedPart(new Vector3(0.036f, 0.024f, 0.155f) * s, new Vector3(0.04f, 0.046f, 0.05f) * s, skin),
                new BakedPart(new Vector3(inside * 0.078f, 0.024f, 0.06f) * s, new Vector3(0.05f, 0.046f, 0.085f) * s, skin, new PartForm(PartTaper.None), Quaternion.Euler(0f, inside * 28f, 0f)));
            return new LegRig
            {
                Hip = hip,
                Knee = knee,
                Foot = foot,
                Side = side,
                Row = 0,
                Rows = 1,
                UpperLen = upper,
                LowerLen = lower,
                KneeSign = 1, // folds back like ours
                HipRest = hip.localRotation,
                HipRestPos = hip.localPosition,
            };
        }

        private void AddMonkeyArm(Transform parent, int side, Vector3 at, float s)
        {
            float sx = side == 0 ? -1f : 1f, half = s * BipedRules.ArmShare * 0.5f;
            var fur = _coat.Mat(CoatPart.Limb);
            var skin = _coat.Mat(CoatPart.Belly);
            var shoulder = NewPivot(parent, side == 0 ? "ArmL" : "ArmR", at);
            AddTaperedPart(shoulder, "UpperArm", new Vector3(0f, -half * 0.44f, 0f), new Vector3(0.115f * s, half * 1.12f, 0.12f * s), PartTaper.Bottom(0.78f, 0.78f), fur);
            var elbow = NewPivot(shoulder, "Elbow", new Vector3(0f, -half, 0f));
            var forearm = AddTaperedPart(elbow, "Forearm", new Vector3(0f, -half * 0.46f, 0f), new Vector3(0.095f * s, half * 1.08f, 0.1f * s), PartTaper.Bottom(0.8f, 0.8f), fur);
            BakeOnto(forearm, // the hand does not move on its own
                new BakedPart(new Vector3(0f, -half - (0.034f * s), 0f), new Vector3(0.09f, 0.09f, 0.1f) * s, skin, new PartForm(PartTaper.Top(0.84f, 0.84f))),
                new BakedPart(new Vector3(0f, -half - (0.095f * s), -0.026f * s), new Vector3(0.07f, 0.05f, 0.036f) * s, skin),
                new BakedPart(new Vector3(0f, -half - (0.095f * s), 0.026f * s), new Vector3(0.07f, 0.05f, 0.036f) * s, skin),
                new BakedPart(new Vector3(-sx * 0.052f * s, -half - (0.045f * s), 0.03f * s), new Vector3(0.036f, 0.05f, 0.036f) * s, skin));
            shoulder.localRotation = Quaternion.Euler(0f, 0f, sx * 9f); // the hands hang clear of the hips
            _arms.Add(new ArmRig
            {
                Shoulder = shoulder,
                Elbow = elbow,
                Side = side,
                ShoulderRest = shoulder.localRotation,
                ElbowRest = elbow.localRotation,
            });
        }

        /// <summary>The head on the biped's two joints (the neck turns, the face hangs on its centre) and with its edge, which
        /// the server measured. The light face, the muzzle, the mouth and the tuft are in the skull's mesh.</summary>
        private void AddMonkeyHead(NetCreature c, Transform body, float neckY, float torsoD, float s)
        {
            float edge = BipedRules.HeadEdge(s, c.HeadRatio > 0f ? c.HeadRatio : 1.6f), hu = edge / 0.9f;
            var neck = NewPivot(body, "Head", new Vector3(0f, neckY, 0f));
            _headPivot = NewPivot(neck, "HeadCentre", new Vector3(0f, edge * 0.47f, (-hu * 0.45f) + (torsoD * 0.05f)));
            _faceZ = hu * 0.8f;
            _pinV = _coat.PinsHead;
            var skull = AddTaperedPart(_headPivot, "HeadUpper", new Vector3(0f, 0.1f, 0.45f) * hu, new Vector3(0.88f, 0.66f, 0.7f) * hu, PartTaper.Top(0.82f, 0.84f, 1f), _coat.Mat(CoatPart.Head));
            _pinV = false;
            WearCoatOf(skull, CoatForms.Head, CoatPart.Head, CoatForms.FaceBottom | CoatForms.FaceFront); // the light face stays bare
            BakeOnto(skull, MonkeyFaceParts(hu).ToArray());

            _jawPivot = NewPivot(_headPivot, "Jaw", new Vector3(0f, -0.3f, 0.16f) * hu);
            AddTaperedPart(_jawPivot, "JawMesh", new Vector3(0f, 0f, 0.34f) * hu, new Vector3(0.56f, 0.2f, 0.68f) * hu, PartTaper.Front(0.74f, 0.8f, 1f), _coat.Mat(CoatPart.Jaw));
            _heads.Add(neck); // the animator turns the neck, the face comes along
            _jaws.Add(_jawPivot);
            AddMonkeyEyesAndEars(c, hu);
        }

        private List<BakedPart> MonkeyFaceParts(float hu)
        {
            var light = _coat.Mat(CoatPart.Belly);
            var dark = Lit(MouthColor, null);
            var parts = new List<BakedPart>
            {
                new BakedPart(new Vector3(0f, 0.1f, 0.8f) * hu, new Vector3(0.74f, 0.52f, 0.06f) * hu, light, Plate(PlateAxis.Z, MonkeyFace)),
                new BakedPart(new Vector3(0f, -0.1f, 0.805f) * hu, new Vector3(0.44f, 0.26f, 0.2f) * hu, light, new PartForm(PartTaper.Front(0.82f, 0.78f))),
                new BakedPart(new Vector3(0f, -0.15f, 0.9f) * hu, new Vector3(0.22f, 0.024f, 0.02f) * hu, dark),
            };
            if (!WearsFur(CoatPart.Head))
            {
                parts.Add(new BakedPart(new Vector3(0f, 0.45f, 0.5f) * hu, new Vector3(0.26f, 0.16f, 0.4f) * hu, _coat.Mat(CoatPart.Jaw), new PartForm(PartTaper.Top(0.5f, 0.6f, 0.5f)))); // the tuft; fur makes its own
            }

            for (int side = -1; side <= 1; side += 2)
            {
                parts.Add(new BakedPart(new Vector3(side * 0.12f, -0.125f, 0.9f) * hu, new Vector3(0.026f, 0.055f, 0.02f) * hu, dark));
                parts.Add(new BakedPart(new Vector3(side * 0.05f, -0.04f, 0.9f) * hu, new Vector3(0.035f, 0.035f, 0.02f) * hu, dark));
            }

            return parts;
        }

        private void AddMonkeyEyesAndEars(NetCreature c, float hu)
        {
            var eyeMat = EyeFaceMaterial(c);
            var lidMat = _coat.Mat(CoatPart.Belly);
            int index = 0;
            foreach (var spot in HeadEyes.On(c.Eyes, 0.33f, 0.3f, 0.14f, 0.24f))
            {
                var at = new Vector3(spot.X * hu, spot.Y * hu, _faceZ - (spot.Size * hu * 0.04f));
                AddEye(_headPivot, "Eye" + index++, at, spot.Size * hu, Vector3.forward, eyeMat);
                AddEyelid(at, spot.Size * hu, lidMat);
            }

            var fur = _coat.Mat(CoatPart.Jaw);
            for (int e = 0; e < 2; e++)
            {
                float sx = e == 0 ? -1f : 1f;
                var ear = NewPivot(_headPivot, e == 0 ? "EarL" : "EarR", new Vector3(sx * 0.4f, 0.1f, 0.44f) * hu);
                ear.localRotation = Quaternion.Euler(0f, sx * 24f, 0f);
                var size = new Vector3(0.24f, 0.32f, 0.1f) * hu;
                var at = new Vector3(sx * 0.11f, 0.02f, 0f) * hu;
                var plate = AddPlatePart(ear, "EarPlate", at, size, PlateAxis.Z, PartOutline.EarRound, fur);
                BakeOnto(plate, new BakedPart(at + new Vector3(0f, 0f, size.z * 0.42f), new Vector3(size.x * 0.62f, size.y * 0.62f, size.z * 0.3f), _coat.Mat(CoatPart.Belly), Plate(PlateAxis.Z, PartOutline.EarRound)));
                _ears.Add(ear);
            }
        }

        /// <summary>A tail in a curl: it goes back, then up, then over at the tip. The animator swings every link from
        /// straight, so the bend between two links is on a joint of its own.</summary>
        private void AddCurledTail(Transform body, Vector3 at, float s)
        {
            float[] thick = { 0.075f, 0.066f, 0.06f, 0.054f, 0.05f }, bend = { 4f, 38f, 42f, 46f };
            const float Link = 0.115f;
            var parent = body;
            for (int i = 0; i < bend.Length; i++)
            {
                var joint = NewPivot(parent, "TailBend" + i, i == 0 ? at : new Vector3(0f, 0f, -Link * s));
                joint.localRotation = Quaternion.Euler(bend[i], 0f, 0f);
                var link = NewPivot(joint, "Tail" + i, Vector3.zero);
                AddTaperedPart(link, "TailSeg" + i, new Vector3(0f, 0f, -Link * 0.46f) * s, new Vector3(thick[i], thick[i], Link * 1.16f) * s,
                    PartTaper.Back(thick[i + 1] / thick[i], thick[i + 1] / thick[i]), _coat.Mat(CoatPart.Tail));
                _tailChain.Add(link);
                parent = link;
            }
        }
    }
}
