// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>This frame of the head: the angles the whole head takes, before they are shared out over the neck.</summary>
    public struct HeadMoment
    {
        public float Time;
        public float Graze;     // 0 … 1: the mouth goes to the ground
        public float Pitch;     // degrees, + down
        public float Yaw;       // + to the right
        public float Roll;      // + right side up
        public float GazePitch; // the part of the pitch that looks at something: the neck takes a share of it
        public float EyeYaw;
        public float EyePitch;
        public float Wide;      // 0 … 1: eyes wide with surprise
        public float Rest;      // 0 … 1 lying down
        public float RestSide;
        public bool Asleep;
        public float Breath;    // how much of the idle breathing shows (0 = holds its breath)
    }

    /// <summary>
    /// Poses the head, the neck, the eyes and the lids of a living animal. The graze is measured on the built body
    /// (<see cref="CreatureGrazeReach"/>), a turn of the head is shared with the neck, and the eyes run ahead of both. All
    /// angles go on top of the pose the builder gave each joint — a hydra keeps its necks fanned out and a colossus looks
    /// ahead instead of up.
    /// </summary>
    public sealed class CreatureFacePoser
    {
        private const float NeckYawShare = 0.4f;
        private const float NeckGazeShare = 0.35f;
        private const float MaxHeadYaw = 62f;

        private struct Lid
        {
            public Transform Pivot;
            public Vector3 At;
            public float Top;       // upper edge of the shut lid above the eye's middle
            public Renderer Skin;
        }

        private struct Eye
        {
            public Transform Ball;
            public Quaternion Rest;
            public Vector3 Scale;
        }

        private readonly Transform[] _heads;
        private readonly Quaternion[] _headRest;
        private readonly Transform[] _neck;
        private readonly Quaternion[] _neckRest;
        private readonly Lid[] _lids;
        private readonly Eye[] _eyes;
        private readonly int _necksPerHead;
        private readonly float _restPitch;
        private readonly float _restAside;
        private readonly float _drowsePitch;
        private float _lidShown = -1f;

        /// <summary>How this body gets its mouth to the ground.</summary>
        public CreatureGrazeReach Reach { get; private set; }

        /// <summary>The mouth's place under the lowered head, in the root's space — where it looks for food.</summary>
        public Vector3 Mouth { get; private set; }

        /// <summary>The pitch the head itself had last frame from grazing: the trunk dips with it.</summary>
        public float HeadGraze { get; private set; }

        /// <param name="root">The creature's root.</param>
        /// <param name="rig">The rig as the builder handed it over, still in its build pose.</param>
        /// <param name="heads">Every head joint, the first one first.</param>
        /// <param name="maxBodyDeg">How far the body may tip forward to help the mouth down.</param>
        /// <param name="standDrop">How far a standing body rides below its build pose.</param>
        /// <param name="hipReach">How far the hips stand out to the front or back: a tipping body comes down by them.</param>
        /// <param name="eyes">False on small devices: the eyes stay straight in the head.</param>
        public CreatureFacePoser(Transform root, RigDescription rig, Transform[] heads, float maxBodyDeg, float standDrop, float hipReach, bool eyes)
        {
            _heads = heads;
            _neck = rig.Neck ?? System.Array.Empty<Transform>();
            _restPitch = rig.RestHeadPitch;
            _restAside = rig.Upright ? CreatureHeadRest.NodAside : CreatureHeadRest.Aside;
            _drowsePitch = rig.Upright ? CreatureHeadRest.Nod : 22f;
            _headRest = RestOf(_heads);
            _neckRest = RestOf(_neck);
            _lids = FindLids(rig.Eyelids);
            _eyes = eyes ? FindEyes(_heads) : System.Array.Empty<Eye>();
            _necksPerHead = MeasureReach(root, rig, maxBodyDeg, standDrop, hipReach);
            ShowLids(0f);
        }

        /// <summary>Poses head <paramref name="index"/>; the first one also bends the neck.</summary>
        public void PoseHead(int index, in HeadMoment m)
        {
            var head = index < _heads.Length ? _heads[index] : null;
            if (head == null)
            {
                return;
            }

            float pitch = m.Pitch + (Reach.HeadDeg * m.Graze) + (Mathf.Sin((m.Time * 1.6f) + (index * 1.7f)) * 2.4f * m.Breath);
            float yaw = Mathf.Clamp(m.Yaw, -MaxHeadYaw, MaxHeadYaw);
            float roll = m.Roll;
            float gaze = m.GazePitch * (1f - m.Graze);
            if (_necksPerHead > 0)
            {
                pitch += gaze * (1f - NeckGazeShare);
                yaw *= 1f - NeckYawShare;
            }
            else
            {
                pitch += gaze;
            }

            if (m.Asleep)
            {
                pitch = _drowsePitch + (Mathf.Sin((m.Time * 0.6f) + (index * 1.7f)) * 2f); // head low, slow breath
                yaw = 0f;
                roll = 0f;
            }

            pitch = Mathf.Lerp(pitch, _restPitch, m.Rest); // the builder measured the lying body with this pitch
            yaw = Mathf.Lerp(yaw, _restAside * m.RestSide, m.Rest);
            roll *= 1f - m.Rest;
            head.localRotation = _headRest[index] * Quaternion.Euler(pitch, yaw, roll);
            if (index == 0)
            {
                HeadGraze = Reach.HeadDeg * m.Graze;
                PoseNeck(m);
            }
        }

        /// <summary>Turns the eyes ahead of the head, and opens them wide when something surprises the animal.</summary>
        public void PoseEyes(in HeadMoment m)
        {
            float still = 1f - m.Rest;
            var turn = Quaternion.Euler(m.EyePitch * still, m.EyeYaw * still, 0f);
            float size = 1f + (0.08f * m.Wide);
            for (int i = 0; i < _eyes.Length; i++)
            {
                if (_eyes[i].Ball != null)
                {
                    _eyes[i].Ball.localRotation = turn * _eyes[i].Rest;
                    _eyes[i].Ball.localScale = _eyes[i].Scale * size;
                }
            }
        }

        /// <summary>Lowers the lids to <paramref name="closed"/> (0 open … 1 shut). They hang from the top of the eye; an
        /// open one is not drawn at all — one draw less for every eye of every animal that is awake.</summary>
        public void ShowLids(float closed)
        {
            if (Mathf.Abs(closed - _lidShown) < 0.004f)
            {
                return;
            }

            _lidShown = closed;
            for (int i = 0; i < _lids.Length; i++)
            {
                var lid = _lids[i];
                if (lid.Pivot == null)
                {
                    continue;
                }

                lid.Pivot.localScale = new Vector3(1f, closed, 1f);
                lid.Pivot.localPosition = lid.At + (lid.Pivot.localRotation * new Vector3(0f, CreatureLids.Offset(closed, lid.Top), 0f));
                if (lid.Skin != null)
                {
                    lid.Skin.enabled = closed > 0f;
                }
            }
        }

        private void PoseNeck(in HeadMoment m)
        {
            if (_necksPerHead == 0)
            {
                return;
            }

            float awake = m.Asleep ? 0f : 1f - m.Rest;
            float pitch = ((Reach.NeckDeg * m.Graze) + (m.GazePitch * (1f - m.Graze) * NeckGazeShare / _necksPerHead)) * awake;
            float yaw = Mathf.Clamp(m.Yaw, -MaxHeadYaw, MaxHeadYaw) * NeckYawShare / _necksPerHead * awake;
            for (int i = 0; i < _neck.Length; i++)
            {
                if (_neck[i] != null)
                {
                    float sway = Mathf.Sin((m.Time * 0.7f) - (i * 0.4f)) * 1.6f * Mathf.Lerp(m.Breath, 1f, m.Rest);
                    _neck[i].localRotation = _neckRest[i] * Quaternion.Euler(pitch, sway + yaw, 0f);
                }
            }
        }

        /// <summary>Collects the first head's own chain of joints and its mouth, and works out the graze.</summary>
        private int MeasureReach(Transform root, RigDescription rig, float maxBodyDeg, float standDrop, float hipReach)
        {
            if (_heads.Length == 0 || _heads[0] == null)
            {
                return 0;
            }

            var ys = new List<float>();
            var zs = new List<float>();
            foreach (var joint in _neck)
            {
                if (joint != null && _heads[0].IsChildOf(joint))
                {
                    Note(root.InverseTransformPoint(joint.position), ys, zs);
                }
            }

            int necks = ys.Count;
            Note(root.InverseTransformPoint(_heads[0].position), ys, zs);
            Mouth = FindMouth(root, _heads[0], rig.Unit);
            float goal = (0.06f * rig.Unit) + 0.02f;
            Reach = CreatureGrazeReach.Solve(ys.ToArray(), zs.ToArray(), Mouth.y, Mouth.z, goal, maxBodyDeg, standDrop, hipReach);
            return necks;
        }

        private static void Note(Vector3 at, List<float> ys, List<float> zs)
        {
            ys.Add(at.y);
            zs.Add(at.z);
        }

        /// <summary>The mouth of a head built from boxes: the lower edge of whatever sticks out furthest in front.</summary>
        private static Vector3 FindMouth(Transform root, Transform head, float unit)
        {
            var parts = new List<Bounds>();
            float front = float.MinValue;
            foreach (var filter in head.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !IsFace(filter.transform, head))
                {
                    continue;
                }

                var box = InRoot(root, filter);
                parts.Add(box);
                front = Mathf.Max(front, box.max.z);
            }

            if (parts.Count == 0)
            {
                return root.InverseTransformPoint(head.position) + new Vector3(0f, -0.3f * unit, 0.8f * unit);
            }

            float low = float.MaxValue;
            foreach (var box in parts)
            {
                low = box.max.z > front - (0.3f * unit) ? Mathf.Min(low, box.min.y) : low;
            }

            return new Vector3(root.InverseTransformPoint(head.position).x, low, front - (0.08f * unit));
        }

        /// <summary>Skull, jaw, muzzle and beak count; what is worn on the head does not.</summary>
        private static bool IsFace(Transform part, Transform head)
        {
            for (var t = part; t != null && t != head; t = t.parent)
            {
                foreach (string worn in Worn)
                {
                    if (t.name.StartsWith(worn, System.StringComparison.Ordinal))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static readonly string[] Worn =
        {
            CoatMotion.Mark.ToString(), "Horn", "Antler", "Antenna", "Tusk", "Fang", "Trunk", "Ear", "Eye", "Stalk", "Bobble",
            "Petal", "Mane", "Forelock", "Crest", "Glow", "Shine",
        };

        private static Bounds InRoot(Transform root, MeshFilter filter)
        {
            var mesh = filter.sharedMesh.bounds;
            var box = new Bounds(root.InverseTransformPoint(filter.transform.TransformPoint(mesh.center)), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                var at = mesh.center + Vector3.Scale(mesh.extents, new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                box.Encapsulate(root.InverseTransformPoint(filter.transform.TransformPoint(at)));
            }

            return box;
        }

        private static Quaternion[] RestOf(Transform[] joints)
        {
            var rest = new Quaternion[joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                rest[i] = joints[i] != null ? joints[i].localRotation : Quaternion.identity;
            }

            return rest;
        }

        private static Lid[] FindLids(Transform[] pivots)
        {
            var lids = new Lid[pivots?.Length ?? 0];
            for (int i = 0; i < lids.Length; i++)
            {
                var pivot = pivots[i];
                if (pivot == null)
                {
                    continue;
                }

                var filter = pivot.GetComponentInChildren<MeshFilter>(true);
                float top = 0f;
                if (filter != null && filter.sharedMesh != null)
                {
                    top = filter.transform.localPosition.y + (filter.sharedMesh.bounds.max.y * filter.transform.localScale.y);
                }

                lids[i] = new Lid { Pivot = pivot, At = pivot.localPosition, Top = top, Skin = pivot.GetComponentInChildren<Renderer>(true) };
            }

            return lids;
        }

        private static Eye[] FindEyes(Transform[] heads)
        {
            var eyes = new List<Eye>();
            foreach (var head in heads)
            {
                if (head == null)
                {
                    continue;
                }

                foreach (var skin in head.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var ball = skin.transform;
                    if (ball.name.StartsWith("Eye", System.StringComparison.Ordinal) && !ball.name.StartsWith("Eyelid", System.StringComparison.Ordinal))
                    {
                        eyes.Add(new Eye { Ball = ball, Rest = ball.localRotation, Scale = ball.localScale });
                    }
                }
            }

            return eyes.ToArray();
        }
    }
}
