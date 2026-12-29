// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feel;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A figure's blocky stock face on its head: eyes with lids, pupils, two brows, a mouth with an inside and teeth, and whatever
    /// else sits there (the breather, a beard, an android's grille). It shows a mood (<see cref="SetMood"/>), speaks, blinks, looks
    /// aside (<see cref="Glance"/>), gasps, and shuts the eyes for sleep. What it does is plain numbers: <see cref="FaceMotion"/> says
    /// when, <see cref="FaceExpressions"/> where the cubes lie; this class only puts them there.
    /// <para>The face alone decides which of its parts are drawn: a drawn pixel face, a closed helmet or a hidden figure hides all of
    /// them (<see cref="Show"/>), a mask only the mouth, and a part that the expression hides (<see cref="Part.Wanted"/>) stays hidden
    /// whatever is switched on around it. A face too small to be read on the screen rests (<see cref="HeadPixels"/>).</para>
    /// </summary>
    public sealed class AvatarFace
    {
        private const float MeasureSeconds = 0.25f;

        /// <summary>One cube of the face.</summary>
        private sealed class Part
        {
            public GameObject Go;
            public Renderer Renderer;

            /// <summary>False: hidden by the expression itself; nothing around the face switches it on.</summary>
            public bool Wanted = true;
        }

        private readonly List<Part> _parts = new List<Part>();
        private readonly Part[] _moving = new Part[FaceExpressions.PartCount];
        private readonly FaceBox[] _boxes = new FaceBox[FaceExpressions.PartCount];
        private FaceMotion _motion = new FaceMotion(0, FaceShape.For(0, LowerFace.Breather));
        private FacePose _drawnPose;
        private FaceDetail _detail = FaceDetail.Full;
        private Transform _head;
        private bool _shown = true, _drawn, _mouthCovered, _covered;
        private float _pixelsTold = float.NaN, _measureIn;

        /// <summary>The mood the face goes to, or shows.</summary>
        public FaceMood Mood => _motion.Mood;

        /// <summary>How strongly the mood is to show (0 to 1).</summary>
        public float MoodStrength => _motion.Strength;

        /// <summary>Whether the face can show anything at all: not under a drawn face, a closed helmet or a hood, and not while the
        /// figure is hidden.</summary>
        public bool CanShow => _head != null && _shown && !_drawn && !_covered;

        /// <summary>A mask hides the mouth.</summary>
        public bool MouthCovered => _mouthCovered;

        /// <summary>The face goes to <paramref name="mood"/> by itself, over a few tenths of a second; it may be told every frame.
        /// <paramref name="brows"/> takes the brows of another mood for a mixed feeling (a greeting: a smile with the brows of a
        /// surprise; somebody ill: tired with worried brows).</summary>
        public void SetMood(FaceMood mood, float strength = 1f, FaceMood? brows = null) => _motion.SetMood(mood, strength, brows);

        /// <summary>Where the pupils go: <paramref name="x"/> from -1 to 1 (the figure's right), <paramref name="y"/> from -1 to 1 (up).
        /// It may be told every frame; 0, 0 is the rest.</summary>
        public void Glance(float x, float y) => _motion.Glance(x, y);

        /// <summary>The mouth moves for <paramref name="seconds"/>. Call it again while the speech lasts.</summary>
        public void Talk(float seconds) => _motion.Talk(seconds);

        /// <summary>The wide-eyed "oh!" of a startle (#3769); 0 ends it.</summary>
        public void Gasp(float seconds = AvatarGestures.HandsUpSeconds) => _motion.Gasp(seconds);

        /// <summary>Tells how high the head is on the screen, in pixels, instead of having it measured; NaN has it measured again.</summary>
        public void SetPixels(float pixels) => _pixelsTold = pixels;

        /// <summary>The place of a cube at rest, for building it.</summary>
        internal FaceBox RestOf(FacePart part) => _boxes[(int)part];

        internal FaceShape Shape => _motion.Face;

        internal void Begin(int seed, FaceShape shape, Transform head)
        {
            _parts.Clear();
            System.Array.Clear(_moving, 0, _moving.Length);
            _head = head;
            _covered = false;
            _motion = new FaceMotion(seed, shape);
            _measureIn = (seed & 0xF) * (MeasureSeconds / 16f); // a crowd is not measured in one frame
            _drawnPose = default;
            FaceExpressions.Boxes(shape, default, _boxes);
        }

        /// <summary>Takes a cube of the face in that stands still.</summary>
        internal void Add(GameObject go) => _parts.Add(new Part { Go = go, Renderer = go.GetComponent<Renderer>() });

        /// <summary>Takes a cube in that the expressions move.</summary>
        internal void Add(FacePart which, GameObject go)
        {
            var part = new Part { Go = go, Renderer = go.GetComponent<Renderer>(), Wanted = _boxes[(int)which].Shown };
            _parts.Add(part);
            _moving[(int)which] = part;
        }

        /// <summary>The person wears glasses, or has a robot eye in a ring: the brows go above the frame.</summary>
        internal void WearGlasses()
        {
            _motion.Face = _motion.Face.BehindGlasses();
            Put(_drawnPose);
        }

        /// <summary>The pupils of a machine: another material, a little wider (#1793).</summary>
        internal void SetPupils(Material material, Vector3 size)
        {
            foreach (var pupil in new[] { _moving[(int)FacePart.PupilL], _moving[(int)FacePart.PupilR] })
            {
                if (pupil?.Renderer != null)
                {
                    pupil.Renderer.sharedMaterial = material;
                }
            }

            _motion.Face = _motion.Face.WithPupils(size.x, size.y);
            Put(_drawnPose);
        }

        /// <summary>A mask over the mouth, or none.</summary>
        internal void CoverMouth(bool covered)
        {
            _mouthCovered = covered;
            foreach (var part in new[] { FacePart.Mouth, FacePart.MouthL, FacePart.MouthR, FacePart.MouthIn, FacePart.Teeth })
            {
                var go = _moving[(int)part]?.Go;
                if (go != null)
                {
                    go.SetActive(!covered); // not the renderer: that would come back with SetVisible
                }
            }
        }

        /// <summary>A hood over the whole face, for good.</summary>
        internal void CoverAll()
        {
            _covered = true;
            foreach (var part in _parts)
            {
                if (part.Go != null)
                {
                    part.Go.SetActive(false);
                }
            }
        }

        /// <summary>Draws the face or hides it: <paramref name="shown"/> = the figure is visible and no closed helmet covers the face,
        /// <paramref name="drawn"/> = a pixel face lies over it.</summary>
        internal void Show(bool shown, bool drawn)
        {
            _shown = shown;
            _drawn = drawn;
            foreach (var part in _parts)
            {
                if (part.Renderer != null)
                {
                    part.Renderer.enabled = shown && !drawn && part.Wanted;
                }
            }
        }

        /// <summary>One frame of the face. <paramref name="shut"/>: asleep or defeated; <paramref name="drowsy"/>: awake in bed.</summary>
        internal void Pose(float dt, bool shut, bool drowsy)
        {
            _motion.Step(dt, shut, drowsy);
            if (!CanShow)
            {
                return;
            }

            if ((_measureIn -= dt) <= 0f)
            {
                _measureIn = MeasureSeconds;
                _detail = FaceMotion.DetailOf(float.IsNaN(_pixelsTold) ? HeadPixels.Of(_head) : _pixelsTold, _detail);
            }

            var pose = _motion.Shown(_detail);
            if (!pose.Equals(_drawnPose))
            {
                Put(pose); // a face that rests costs nothing
            }
        }

        /// <summary>Puts the cubes where <paramref name="pose"/> has them.</summary>
        private void Put(FacePose pose)
        {
            _drawnPose = pose;
            FaceExpressions.Boxes(_motion.Face, pose, _boxes);
            for (int i = 0; i < _boxes.Length; i++)
            {
                var part = _moving[i];
                if (part?.Go == null)
                {
                    continue;
                }

                var box = _boxes[i];
                if (part.Wanted != box.Shown)
                {
                    part.Wanted = box.Shown;
                    part.Renderer.enabled = _shown && !_drawn && box.Shown;
                }

                var t = part.Go.transform;
                t.localScale = new Vector3(box.W, box.H, box.D);
                t.SetLocalPositionAndRotation(new Vector3(box.X, box.Y, box.Z), box.Roll == 0f ? Quaternion.identity : Quaternion.Euler(0f, 0f, box.Roll));
            }
        }
    }
}
