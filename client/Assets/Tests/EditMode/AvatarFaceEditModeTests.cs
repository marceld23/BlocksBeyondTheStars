// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// The figure's head, face and colours on the real rig (#4773, #4774, #4778, #4779): the gestures of the head on top of a look, on a
    /// chair, in bed; the brow in two halves; the chosen colours, and the old ones beside a painting; the paintings on the map.
    /// </summary>
    public sealed class AvatarFaceEditModeTests
    {
        private const int FacePixelsLength = PixelSkinPool.FacePixelCount;
        private static readonly Color Skin = new Color(0.8f, 0.6f, 0.5f), Shirt = new Color(0.2f, 0.4f, 0.8f), Trousers = new Color(0.3f, 0.3f, 0.35f);

        [TestCase(false)]
        [TestCase(true)]
        public void TheHead_Shakes_WhileItLooksAtSomebody(bool seated)
        {
            WithAvatar(avatar =>
            {
                avatar.SetSeated(seated);
                avatar.SetLookYaw(40f);
                Run(avatar, 2f);
                Assert.That(Yaw(avatar), Is.EqualTo(40f).Within(3f));

                avatar.PlayEmote(PlayerEmotes.HeadShake);
                float least = 180f, most = -180f;
                for (float t = 0f; t < EmoteCurves.HeadShakeSeconds; t += 0.02f)
                {
                    avatar.AnimateForTest(0.02f);
                    least = Mathf.Min(least, Yaw(avatar));
                    most = Mathf.Max(most, Yaw(avatar));
                }

                Assert.That(most - least, Is.GreaterThan(35f), "from side to side, on top of the look");
                Run(avatar, 1f);
                Assert.That(Yaw(avatar), Is.EqualTo(40f).Within(3f));
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheHead_LooksUpAtTheSky_StandingAndSeated(bool seated)
        {
            WithAvatar(avatar =>
            {
                avatar.SetSeated(seated);
                Run(avatar, 1f);
                avatar.LookUp(4f);
                Assert.That(avatar.LooksUp);
                Run(avatar, 2f);
                Assert.That(Signed(Find(avatar, "Head").localEulerAngles.x), Is.LessThan(-30f));
                Run(avatar, 3f);
                Assert.That(avatar.LooksUp, Is.False);
            });
        }

        [Test]
        public void SomebodyAwakeInBed_HasTheEyesHalfOpen_AndTurnsTheHead_ASleeperDoesNeither()
        {
            WithAvatar(avatar =>
            {
                float open = Find(avatar, "EyeL").localScale.y;
                avatar.SetLying(true);
                avatar.SetLookYaw(60f);
                Run(avatar, 2f);
                Assert.That(Find(avatar, "EyeL").localScale.y, Is.LessThan(open * 0.2f));
                Assert.That(Yaw(avatar), Is.EqualTo(0f).Within(0.5f));

                avatar.SetAwakeInBed(true);
                Run(avatar, 2f);
                Assert.That(Find(avatar, "EyeL").localScale.y, Is.InRange(open * 0.35f, open * 0.75f));
                Assert.That(Yaw(avatar), Is.EqualTo(HeadGestures.PillowYaw).Within(1f));

                avatar.SetLying(false); // up again: awake in bed means nothing any more
                Run(avatar, 0.5f);
                Assert.That(Find(avatar, "EyeL").localScale.y, Is.EqualTo(open).Within(0.001f));
            });
        }

        [Test]
        public void TheUpperBodyTurns_TheHeadTilts_AndTheLookStays()
        {
            WithAvatar(avatar =>
            {
                avatar.SetLookYaw(30f);
                Run(avatar, 2f);
                float before = Heading(avatar, "Head");
                avatar.SetUpperBodyTurn(20f);
                avatar.SetHeadTilt(8f);
                Run(avatar, 3f);
                Assert.That(Heading(avatar, "UpperBody"), Is.EqualTo(20f).Within(4f));
                Assert.That(Heading(avatar, "Head"), Is.EqualTo(before).Within(4f));
                Assert.That(Signed(Find(avatar, "Head").localEulerAngles.z), Is.EqualTo(8f).Within(1f));
            });
        }

        [Test]
        public void TheTwoBrows_AreTheOneBarAtRest()
        {
            WithAvatar(avatar =>
            {
                Transform left = Find(avatar, "BrowL"), right = Find(avatar, "BrowR");
                Assert.That(left.localPosition.x, Is.EqualTo(-right.localPosition.x).Within(1e-5f));
                Assert.That(left.localPosition.y, Is.EqualTo(right.localPosition.y).Within(1e-5f));
                Assert.That(left.localScale, Is.EqualTo(right.localScale));
                float inner = left.localPosition.x + (left.localScale.x * 0.5f), outer = right.localPosition.x + (right.localScale.x * 0.5f);
                Assert.That(inner, Is.GreaterThan(0.02f), "they overlap in the middle, past their rounded edges");
                Assert.That(outer * 2f, Is.EqualTo(0.38f).Within(1e-4f), "as wide as the one bar was");
                Assert.That(left.localPosition.y, Is.EqualTo(0.175f).Within(1e-5f));
                Assert.That(left.localPosition.z, Is.EqualTo(0.50f).Within(1e-5f));
            });
        }

        [Test]
        public void ABareVillagerAtRest_ShowsSevenCubes_WhateverIsSwitchedAroundTheFace()
        {
            WithAvatar(avatar =>
            {
                string rest = Drawn(avatar);
                Assert.That(rest, Is.EqualTo("BrowL BrowR EyeL EyeR Mouth PupilL PupilR"));

                avatar.SetVisible(false);
                Assert.That(Drawn(avatar), Is.Empty);
                avatar.SetVisible(true);
                Assert.That(Drawn(avatar), Is.EqualTo(rest));

                avatar.SetGear(~0);
                avatar.SetGear(0);
                Assert.That(Drawn(avatar), Is.EqualTo(rest));

                avatar.SetFace(new string('1', FacePixelsLength));
                Assert.That(avatar.Face.CanShow, Is.False);
                Assert.That(Drawn(avatar), Is.Empty);
                avatar.SetFace(string.Empty);
                Assert.That(Drawn(avatar), Is.EqualTo(rest));
            }, LowerFace.Bare);
        }

        [Test]
        public void AMood_ShowsOnTheFace_AndGoesAgain()
        {
            WithAvatar(avatar =>
            {
                string rest = Drawn(avatar);
                float mouth = Find(avatar, "Mouth").localScale.y;
                foreach (FaceMood mood in System.Enum.GetValues(typeof(FaceMood)))
                {
                    avatar.Face.SetMood(mood);
                    Run(avatar, 1.5f);
                    Assert.That(Drawn(avatar).Split(' ').Length, Is.LessThanOrEqualTo(13), mood.ToString());
                }

                avatar.Face.SetMood(FaceMood.Joy);
                Run(avatar, 1.5f);
                Assert.That(Drawn(avatar), Does.Contain("MouthIn").And.Contain("Teeth"));
                Assert.That(Find(avatar, "Mouth").localScale.y, Is.GreaterThan(mouth * 2f));

                avatar.SetVisible(false);
                avatar.SetVisible(true);
                Assert.That(Drawn(avatar), Does.Contain("Teeth"), "the mood comes back with the figure");

                avatar.Face.SetMood(FaceMood.Neutral);
                Run(avatar, 1.5f);
                Assert.That(Drawn(avatar), Is.EqualTo(rest));
                Assert.That(Find(avatar, "Mouth").localScale.y, Is.EqualTo(mouth).Within(0.003f));
            }, LowerFace.Bare);
        }

        [Test]
        public void ARobbersMask_KeepsTheMouthHidden_EvenInALaugh()
        {
            WithAvatar(avatar =>
            {
                avatar.SetRobberMask(Color.black);
                avatar.Face.SetMood(FaceMood.Joy);
                Run(avatar, 1.5f);
                Assert.That(avatar.Face.MouthCovered);
                Assert.That(Drawn(avatar), Does.Not.Contain("Mouth").And.Not.Contain("Teeth"));
                Assert.That(Drawn(avatar), Does.Contain("BrowL").And.Contain("LidLowL"));
                avatar.SetVisible(false);
                avatar.SetVisible(true);
                Assert.That(Drawn(avatar), Does.Not.Contain("Mouth").And.Not.Contain("Teeth"));
            }, LowerFace.Bare);
        }

        [Test]
        public void ADistruWorker_ShowsNoFace()
        {
            WithAvatar(avatar =>
            {
                avatar.SetDistruWorkerLook();
                avatar.Face.SetMood(FaceMood.Joy);
                Run(avatar, 1.5f);
                Assert.That(avatar.Face.CanShow, Is.False);
                Assert.That(Drawn(avatar), Is.Empty);
            }, LowerFace.Bare);
        }

        [Test]
        public void TheColours_AreTheChosenOnes_AndTheOldOnesBesideAPainting()
        {
            WithAvatar(avatar =>
            {
                Same(Tone(avatar, "Chest"), Shirt);
                Same(Tone(avatar, "LegLeftUpper"), Trousers);
                Same(Tone(avatar, "Head"), Skin);

                avatar.SetBodyPaint(BodyPaint.Helmet, new string('1', BodyPaint.ExpectedLength(BodyPaint.Helmet)));
                Same(Tone(avatar, "Chest"), Shirt.linear);
                Same(Tone(avatar, "Head"), Skin.linear);
                avatar.ApplyColors(Skin, Trousers, Shirt, Shirt); // a colour changed in the editor meanwhile
                Same(Tone(avatar, "Chest"), Trousers.linear);

                avatar.SetBodyPaint(BodyPaint.Helmet, string.Empty);
                Same(Tone(avatar, "Chest"), Trousers);
                Same(Tone(avatar, "Head"), Skin);
            });
        }

        [Test]
        public void EveryPaintedCube_ShowsThePieceTheMapGivesIt()
        {
            WithAvatar(avatar =>
            {
                for (int part = 0; part < BodyPaint.PartCount; part++)
                {
                    avatar.SetBodyPaint(part, new string('1', BodyPaint.ExpectedLength(part)));
                }

                int seen = 0;
                foreach (var box in AvatarPaintMap.Boxes)
                {
                    string side = box.Row == 0 ? "Left" : "Right";
                    var frame = box.Part switch
                    {
                        BodyPaint.Arms => Find(avatar, "Arm" + side),
                        BodyPaint.Legs => Find(avatar, "Leg" + side),
                        BodyPaint.Helmet => Find(avatar, "Head"),
                        _ => avatar.transform,
                    };
                    var (min, max) = AvatarPaintMap.BoundsOf(box.Part, box.Row);
                    var chunks = AvatarPaintMap.ChunksOf(box.Part, box.Row);
                    var cube = Find(avatar, box.Name);
                    var mesh = cube.GetComponent<MeshFilter>().sharedMesh;
                    Vector3[] at = mesh.vertices, normals = mesh.normals;
                    var uv = mesh.uv;
                    for (int i = 0; i < at.Length; i++)
                    {
                        int face = System.Array.FindIndex(Sides, n => Vector3.Dot(n, normals[i]) > 0.99999f);
                        if (face < 0 || chunks[face] < 0)
                        {
                            continue; // a rounded edge, a cap or a lip
                        }

                        var p = frame.InverseTransformPoint(cube.TransformPoint(at[i]));
                        var point = new System.Numerics.Vector3(p.x, p.y, p.z);
                        var rect = BodyPaintKit.ChunkRect(box.Part, chunks[face]);
                        float u = rect.xMin + (Mathf.Clamp01(AvatarPaintMap.Across(face, point, min, max)) * rect.width);
                        float v = rect.yMin + (Mathf.Clamp01(AvatarPaintMap.Up(face, point, min, max)) * rect.height);
                        Assert.That(Vector2.Distance(uv[i], new Vector2(u, v)), Is.LessThan(0.002f), $"{box.Name}, face {face}, vertex {i}");
                        seen++;
                    }
                }

                Assert.That(seen, Is.GreaterThan(300));
            });
        }

        private static readonly Vector3[] Sides = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        /// <summary>The names of the face's cubes that are drawn right now, sorted.</summary>
        private static string Drawn(PlayerAvatar avatar)
        {
            var names = new List<string>();
            foreach (var renderer in Find(avatar, "Head").GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.enabled && renderer.gameObject.activeInHierarchy && System.Enum.TryParse(renderer.name, out FacePart _))
                {
                    names.Add(renderer.name);
                }
            }

            names.Sort(System.StringComparer.Ordinal);
            return string.Join(" ", names);
        }

        private static Color Tone(PlayerAvatar avatar, string part) => Find(avatar, part).GetComponent<Renderer>().sharedMaterial.color;

        private static void Same(Color shown, Color expected)
        {
            Assert.That(shown.r, Is.EqualTo(expected.r).Within(0.005f));
            Assert.That(shown.g, Is.EqualTo(expected.g).Within(0.005f));
            Assert.That(shown.b, Is.EqualTo(expected.b).Within(0.005f));
        }

        private static float Yaw(PlayerAvatar avatar) => Signed(Find(avatar, "Head").localEulerAngles.y);

        /// <summary>Where a part looks, in the figure's own frame.</summary>
        private static float Heading(PlayerAvatar avatar, string part)
        {
            var forward = avatar.transform.InverseTransformDirection(Find(avatar, part).forward);
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        private static float Signed(float degrees) => Mathf.DeltaAngle(0f, degrees);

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

        private static void WithAvatar(System.Action<PlayerAvatar> body, LowerFace lowerFace = LowerFace.Breather)
        {
            LogAssert.ignoreFailingMessages = true; // the part builder calls Object.Destroy, which logs outside play mode
            var go = new GameObject("AvatarFaceTest");
            try
            {
                var avatar = go.AddComponent<PlayerAvatar>();
                avatar.Build(Skin, Shirt, Shirt, Trousers, spacesuit: true, lowerFace: lowerFace);
                avatar.Face.SetPixels(200f); // near enough for the whole face, whatever camera the test scene has
                body(avatar);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
