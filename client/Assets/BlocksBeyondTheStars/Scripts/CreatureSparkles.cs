// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Golden star sparks around a sparkling animal (#4124, the Glitzerpferd). Each spark is a small four-pointed star — two
    /// thin crossed gold bars and a white diamond core, plain unlit cubes whose materials are set once at creation (no
    /// keyword or material switch afterwards, which WebGPU would not pick up) — that drifts slowly around the body, bobs, turns
    /// to face the camera, spins, and twinkles: it swells, shines and shrinks back to nothing on its own beat.
    /// <para>The builder decides the count per graphics tier (<see cref="CreatureSparkleBudget"/>: a desktop client on High 12,
    /// Potato and the browser 4); the sparks are never lights. Cheap: no allocation per frame, the creature's own distance LOD
    /// (<see cref="CreatureAnimator.Lod"/>) is honoured — a third of the frame rate when far, hidden when the rig is frozen —
    /// and no shadows.</para>
    /// The sparks hang under the body rig, so a rebuild (the mood changed) destroys them with the old body.
    /// </summary>
    public sealed class CreatureSparkles : MonoBehaviour
    {
        private Transform[] _sparks = System.Array.Empty<Transform>();
        private float[] _angle, _speed, _height, _reach, _phase, _twinkle, _spin;
        private Vector3 _centre, _extent;
        private float _size;
        private CreatureAnimator _anim;
        private bool _hidden;

        /// <summary>Builds <paramref name="count"/> sparks in a cloud around <paramref name="centre"/> (half sizes
        /// <paramref name="extent"/>, in the parent's space), each <paramref name="size"/> across at its brightest.</summary>
        public void Init(int count, Vector3 centre, Vector3 extent, float size, Material gold, Material core, int seed)
        {
            _centre = centre;
            _extent = extent;
            _size = size;
            count = Mathf.Max(0, count);
            _sparks = new Transform[count];
            _angle = new float[count];
            _speed = new float[count];
            _height = new float[count];
            _reach = new float[count];
            _phase = new float[count];
            _twinkle = new float[count];
            _spin = new float[count];
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                _angle[i] = (i + (float)rng.NextDouble() * 0.6f) / Mathf.Max(1, count) * Mathf.PI * 2f; // spread around the body
                _speed[i] = (0.25f + (float)rng.NextDouble() * 0.35f) * (rng.Next(2) == 0 ? 1f : -1f);
                _height[i] = (float)rng.NextDouble() * 2f - 1f;
                _reach[i] = 0.8f + (float)rng.NextDouble() * 0.35f;
                _phase[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
                _twinkle[i] = 1.6f + (float)rng.NextDouble() * 1.8f;
                _spin[i] = 40f + (float)rng.NextDouble() * 80f;
                _sparks[i] = BuildSpark(i, gold, core);
            }

            Pose(Time.time, null);
        }

        private Transform BuildSpark(int index, Material gold, Material core)
        {
            var spark = new GameObject("Spark" + index).transform;
            spark.SetParent(transform, false);
            AddCube(spark, new Vector3(1f, 0.18f, 0.18f), Quaternion.identity, gold);
            AddCube(spark, new Vector3(0.18f, 1f, 0.18f), Quaternion.identity, gold);
            AddCube(spark, Vector3.one * 0.3f, Quaternion.Euler(0f, 0f, 45f), core);
            spark.localScale = Vector3.zero;
            return spark;
        }

        private static void AddCube(Transform parent, Vector3 scale, Quaternion rotation, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "SparkBar";
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col); // render-only: a spark never blocks the player or a shot
            }

            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            go.transform.localRotation = rotation;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void LateUpdate()
        {
            if (_anim == null)
            {
                _anim = GetComponentInParent<CreatureAnimator>(); // added after the body is built
            }

            var lod = _anim != null ? _anim.Lod : CreatureLod.Near;
            if (lod == CreatureLod.Frozen)
            {
                SetHidden(true);
                return;
            }

            SetHidden(false);
            if (lod == CreatureLod.Far && Time.frameCount % 3 != 0)
            {
                return;
            }

            var cam = Camera.main;
            Pose(Time.time, cam != null ? cam.transform : null);
        }

        /// <summary>Places, turns and sizes every spark for time <paramref name="t"/>: a slow drift around the body, a bob, a
        /// face to the camera (when there is one) with a spin, and the twinkle — the size follows the positive half of a sine,
        /// squared, so a spark flashes up and is gone for a moment before the next one.</summary>
        private void Pose(float t, Transform cam)
        {
            for (int i = 0; i < _sparks.Length; i++)
            {
                var spark = _sparks[i];
                if (spark == null)
                {
                    continue;
                }

                float a = _angle[i] + t * _speed[i];
                float bob = Mathf.Sin(t * 0.9f + _phase[i]) * 0.25f;
                spark.localPosition = _centre + new Vector3(
                    Mathf.Cos(a) * _extent.x * _reach[i],
                    (_height[i] + bob) * _extent.y,
                    Mathf.Sin(a) * _extent.z * _reach[i]);

                float shine = Mathf.Max(0f, Mathf.Sin(t * _twinkle[i] + _phase[i]));
                spark.localScale = Vector3.one * (_size * shine * shine);

                var turn = Quaternion.Euler(0f, 0f, t * _spin[i] + _phase[i] * 57f);
                if (cam != null)
                {
                    spark.rotation = cam.rotation * turn; // a flat star facing the camera
                }
                else
                {
                    spark.localRotation = turn;
                }
            }
        }

        private void SetHidden(bool hidden)
        {
            if (hidden == _hidden)
            {
                return;
            }

            _hidden = hidden;
            for (int i = 0; i < _sparks.Length; i++)
            {
                if (_sparks[i] != null)
                {
                    _sparks[i].gameObject.SetActive(!hidden);
                }
            }
        }
    }
}
