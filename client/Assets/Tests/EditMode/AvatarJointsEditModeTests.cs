// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Reflection;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.People;
using BlocksBeyondTheStars.Shared.State;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// The joints, the neck and the clothes on the real rig (#4775, #4776, #4777): which shoulder and which knee is drawn, the head that
    /// turns about the neck within its limits, the bent knees at rest, the seat of a chair and of an open cockpit, and what a villager
    /// costs to draw on every quality level.
    /// </summary>
    public sealed class AvatarJointsEditModeTests
    {
        private static readonly FieldInfo PlainFiguresField =
            typeof(GameLook).GetField("_plainFigures", BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly Color Skin = new Color(0.8f, 0.6f, 0.5f), Shirt = new Color(0.2f, 0.6f, 0.3f), Trousers = new Color(0.4f, 0.3f, 0.28f);

        [Test]
        public void OneShoulderIsDrawn_AndAKneeBlockOnlyOnAMachine()
        {
            WithAvatar(suit: true, avatar =>
            {
                Assert.That((Drawn(avatar, "ShoulderCapL"), Drawn(avatar, "ShoulderL"), Drawn(avatar, "LegLeftKneeJoint")), Is.EqualTo((true, false, false)));
                Assert.That(Drawn(avatar, "Neck") && Drawn(avatar, "ArmLeftElbowJoint"));

                avatar.SetGear(GearLook.Chest);
                Assert.That((Drawn(avatar, "ShoulderCapL"), Drawn(avatar, "ShoulderL")), Is.EqualTo((false, true)), "the chest piece is fitted to the block");
                avatar.SetVisible(false);
                avatar.SetVisible(true);
                Assert.That((Drawn(avatar, "ShoulderCapL"), Drawn(avatar, "ShoulderL")), Is.EqualTo((false, true)));
                avatar.SetGear(0);
                Assert.That((Drawn(avatar, "ShoulderCapL"), Drawn(avatar, "ShoulderL")), Is.EqualTo((true, false)));

                avatar.SetMachine(true);
                Assert.That(Drawn(avatar, "LegLeftKneeJoint"));
            });
        }

        [Test]
        public void TheHead_TurnsAboutTheNeck_AndStopsAtItsLimits()
        {
            WithAvatar(suit: false, avatar =>
            {
                var head = Find(avatar, "Head");
                var root = avatar.transform;
                avatar.AnimateForTest(0.05f);
                var neck = head.InverseTransformPoint(root.TransformPoint(0f, HeadLimits.NeckY, HeadLimits.NeckZ));
                foreach (float pitch in new[] { 80f, -80f })
                {
                    avatar.SetLookPitch(pitch);
                    avatar.SetLookYaw(90f);
                    avatar.SetHeadTilt(30f);
                    Run(avatar, 3f);
                    var at = root.InverseTransformPoint(head.TransformPoint(neck));
                    Assert.That(Vector3.Distance(at, new Vector3(0f, HeadLimits.NeckY, HeadLimits.NeckZ)), Is.LessThan(0.03f), "the neck stays where it is");
                    var turned = head.localEulerAngles;
                    Assert.That(Mathf.DeltaAngle(0f, turned.x), Is.InRange(-HeadLimits.Up - 0.5f, HeadLimits.Down + 0.5f));
                    Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, turned.y)), Is.LessThanOrEqualTo(60.5f));
                    Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, turned.z)), Is.LessThanOrEqualTo(HeadLimits.Tilt + 0.5f));
                }
            });
        }

        [Test]
        public void Standing_TheKneesAreBentALittle_AndTheFeetStayOnTheFloor()
        {
            WithAvatar(suit: false, avatar =>
            {
                float level = Find(avatar, "LegLeftFoot").position.y;
                Run(avatar, 2f);

                // The weight is on one leg for a while, then on the other, by the clock: the free knee gives up to 9 degrees more.
                string stands = Bend(avatar, "LegLeft") <= Bend(avatar, "LegRight") ? "LegLeft" : "LegRight", free = stands == "LegLeft" ? "LegRight" : "LegLeft";
                Assert.That(Bend(avatar, stands), Is.EqualTo(RestPose.Knee).Within(1f));
                Assert.That(Bend(avatar, free), Is.InRange(RestPose.Knee - 1f, RestPose.Knee + 10f));
                Assert.That(Find(avatar, stands + "Foot").position.y, Is.EqualTo(level).Within(0.02f));
                Assert.That(Find(avatar, free + "Foot").position.y, Is.EqualTo(level).Within(0.03f));
                Assert.That(Vector3.Angle(Find(avatar, stands + "Foot").up, Vector3.up), Is.LessThan(3f), "flat on the floor");
            });
        }

        [Test]
        public void AnArmStraightUp_LeavesTheShoulderLevel_AndAHangingOneTakesTheCapAlong()
        {
            WithAvatar(suit: false, avatar =>
            {
                Run(avatar, 0.5f);
                Transform cap = Find(avatar, "ShoulderCapR"), arm = Find(avatar, "ArmRight");
                Assert.That(Quaternion.Angle(cap.rotation, arm.rotation), Is.LessThan(0.1f));
                Assert.That(Vector3.Distance(cap.localPosition, new Vector3(AvatarArmourFit.ShoulderCap.X, AvatarArmourFit.ShoulderCap.Y, 0f)), Is.LessThan(0.0001f));
                Assert.That(Find(avatar, "ShoulderCapL").localPosition.x, Is.EqualTo(-AvatarArmourFit.ShoulderCap.X).Within(0.0001f), "the left one is the mirror image");

                avatar.Cheer();
                float most = 0f;
                for (float t = 0f; t < 1.5f; t += 0.05f)
                {
                    avatar.AnimateForTest(0.05f);
                    most = Mathf.Max(most, Quaternion.Angle(Quaternion.identity, arm.localRotation));
                    float turned = Quaternion.Angle(Quaternion.identity, arm.localRotation * cap.localRotation);
                    Assert.That(turned, Is.LessThan(AvatarArmourFit.ShoulderCapTurn + 0.5f));
                }

                Assert.That(most, Is.GreaterThan(AvatarArmourFit.ShoulderCapTurn + 20f), "the arm goes on up");
            });
        }

        [Test]
        public void LookingDown_TheChestPanelGoesOutOfTheHelmetsWay_AndComesBack()
        {
            WithAvatar(suit: true, avatar =>
            {
                var light = Find(avatar, "SuitStatusLight");
                Run(avatar, 1f);
                Assert.That(light.localPosition.z, Is.EqualTo(AvatarArmourFit.StatusLight.Z).Within(0.0001f));
                avatar.SetLookPitch(80f);
                Run(avatar, 2f);
                Assert.That(light.localPosition.z + (light.localScale.z * 0.5f), Is.LessThan(AvatarArmourFit.Chest.Front));
                avatar.SetLookPitch(0f);
                Run(avatar, 2f);
                Assert.That(light.localPosition.z, Is.EqualTo(AvatarArmourFit.StatusLight.Z).Within(0.0001f));
            });
        }

        [Test]
        public void UnderTheHoodOfAClosedSuit_TheCollarWearsTheSuitsTone()
        {
            WithAvatar(suit: true, avatar =>
            {
                var collar = Find(avatar, "SuitCollar").GetComponent<Renderer>();
                Assert.That(Same(collar.sharedMaterial.color, Shirt));
                avatar.SetGear(GearLook.Chest | (GearLook.StyleDistru << GearLook.ChestStyleShift));
                Assert.That(Same(collar.sharedMaterial.color, Shirt), "without the hood the own helmet shows");
                avatar.SetGear(GearLook.Chest | (GearLook.StyleDistru << GearLook.ChestStyleShift) | GearLook.Helmet | (GearLook.StyleDistru << GearLook.HeadStyleShift));
                Assert.That(Same(collar.sharedMaterial.color, Find(avatar, "ArmLeftUpper").GetComponent<Renderer>().sharedMaterial.color));
                avatar.SetGear(0);
                Assert.That(Same(collar.sharedMaterial.color, Shirt));
            });
        }

        [Test]
        public void ARobbersKnotAndTails_LieOnTheHair()
        {
            WithAvatar(suit: false, avatar =>
            {
                avatar.SetRobberMask(Color.grey);
                var hair = Find(avatar, "HairBack");
                foreach (string part in new[] { "MaskKnot", "MaskTailL", "MaskTailR" })
                {
                    var piece = Find(avatar, part);
                    Assert.That(piece.localPosition.z - (piece.localScale.z * 0.5f), Is.LessThan(hair.localPosition.z - (hair.localScale.z * 0.5f) - 0.01f), part);
                }
            });
        }

        /// <summary>The pose of a chair and of the pilot in the open cockpit: the thigh level, the shin hanging, the corner of the knee filled.</summary>
        [Test]
        public void Seated_TheKneeIsACorner()
        {
            WithAvatar(suit: true, avatar =>
            {
                avatar.SetSeated(true);
                Run(avatar, 2f);
                Assert.That(Bend(avatar, "LegLeft"), Is.EqualTo(80f).Within(6f));
                Transform thigh = Find(avatar, "LegLeftUpper"), shin = Find(avatar, "LegLeftLower");
                var front = shin.TransformPoint(0f, 0.5f, 0.5f); // the kneecap: the shin's upper front edge, a step before the thigh's end
                Assert.That(Outside(thigh, front), Is.LessThan(0.04f), "no gap at the knee");
                var end = thigh.TransformPoint(0f, -0.5f, 0.5f);
                Assert.That(end.y, Is.GreaterThan(shin.TransformPoint(0f, 0.5f, 0f).y - 0.01f), "the thigh's end lies over the shin");
            });
        }

        [Test]
        public void AVillager_CostsLessThanWithRoundEdges_OnEveryQualityLevel()
        {
            bool was = (bool)PlainFiguresField.GetValue(null);
            try
            {
                PlainFiguresField.SetValue(null, true);
                var plain = Cost();
                PlainFiguresField.SetValue(null, false);
                var bevelled = Cost();
                TestContext.WriteLine($"villager: Potato and far away {plain.Draws} parts, {plain.Vertices} vertices, {plain.Triangles} triangles; near on the other levels {bevelled.Draws} parts, {bevelled.Vertices} vertices, {bevelled.Triangles} triangles");
                Debug.Log($"[figure cost] sharp {plain} bevelled {bevelled}");
                Assert.That(bevelled.Draws, Is.EqualTo(plain.Draws));
                Assert.That(plain.Vertices, Is.EqualTo(plain.Draws * 24));
                Assert.That(bevelled.Vertices, Is.LessThanOrEqualTo(bevelled.Draws * 96), "a round-edged box had 216");
                Assert.That(bevelled.Triangles, Is.LessThanOrEqualTo(bevelled.Draws * 44), "and 300");
                Assert.That(bevelled.Draws, Is.LessThanOrEqualTo(32));
            }
            finally
            {
                PlainFiguresField.SetValue(null, was);
            }
        }

        private static (int Draws, int Vertices, int Triangles) Cost()
        {
            int draws = 0, vertices = 0, triangles = 0;
            WithAvatar(suit: false, avatar =>
            {
                foreach (var renderer in avatar.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    if (renderer.enabled && renderer.gameObject.activeInHierarchy && mesh != null)
                    {
                        draws++;
                        vertices += mesh.vertexCount;
                        triangles += (int)mesh.GetIndexCount(0) / 3;
                    }
                }
            });
            return (draws, vertices, triangles);
        }

        /// <summary>How far a point lies outside a cube part, in metres (0 = in it).</summary>
        private static float Outside(Transform cube, Vector3 at)
        {
            var p = cube.InverseTransformPoint(at);
            var clamped = new Vector3(Mathf.Clamp(p.x, -0.5f, 0.5f), Mathf.Clamp(p.y, -0.5f, 0.5f), Mathf.Clamp(p.z, -0.5f, 0.5f));
            return Vector3.Distance(at, cube.TransformPoint(clamped));
        }

        private static float Bend(PlayerAvatar avatar, string leg) => Quaternion.Angle(Find(avatar, leg).rotation, Find(avatar, leg + "Knee").rotation);

        private static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f;

        private static bool Drawn(PlayerAvatar avatar, string part)
        {
            var renderer = Find(avatar, part).GetComponent<Renderer>();
            return renderer.enabled && renderer.gameObject.activeInHierarchy;
        }

        private static void Run(PlayerAvatar avatar, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f)
            {
                avatar.AnimateForTest(0.05f);
            }
        }

        private static Transform Find(PlayerAvatar avatar, string name)
        {
            foreach (var t in avatar.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            Assert.Fail($"the avatar has no part named {name}");
            return null;
        }

        private static void WithAvatar(bool suit, System.Action<PlayerAvatar> body)
        {
            LogAssert.ignoreFailingMessages = true; // the part builder calls Object.Destroy, which logs outside play mode
            var go = new GameObject("AvatarJointsTest");
            try
            {
                var avatar = go.AddComponent<PlayerAvatar>();
                avatar.Build(Skin, Shirt, Shirt, Trousers, spacesuit: suit, variantSeed: suit ? 0 : 5, hair: suit ? (Color?)null : Color.black, lowerFace: suit ? LowerFace.Breather : LowerFace.Bare);
                body(avatar);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
