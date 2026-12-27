// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The sleepers' part of the animals: the "z z z" over them, and the way a new animal faces.</summary>
    public sealed partial class CreatureView
    {
        /// <summary>Turns a new animal the way it stands before its body is built, so nothing on it is measured for another
        /// heading, and returns that direction. A giant is turned by its own code.</summary>
        private static Vector3 StartFacing(Transform root, NetCreature c)
        {
            if (LookProbe.SleepersOff || c.GiantHeight > 0f)
            {
                return Vector3.forward;
            }

            float angle = CreatureStartHeading.Of(c.Facing, c.Id);
            var facing = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            root.rotation = Quaternion.LookRotation(facing, Vector3.up);
            return facing;
        }

        /// <summary>A creature in its off-phase (night for a diurnal animal, day for a nocturnal one) sleeps in
        /// place — the server flags it <see cref="NetCreature.Asleep"/>. Float a soft "z z z" above it so the player can
        /// read that it is asleep (and can be snuck up on, or woken by coming close / hitting it).
        /// #4419: the figure itself stays where the server stands it; the lying-down and the breathing are the animator's
        /// (<see cref="CreatureRestPose"/>).</summary>
        private void UpdateSleep(Entry e, NetCreature c)
        {
            if (!c.Asleep || GameBootstrap.PlayerHudOff)
            {
                e.Sleep?.Hide();
                return;
            }

            e.Sleep ??= new SleepSign(transform);
            e.Sleep.Show(e.Root.transform, e.Stasis, c.Size, Game.WorldTime, Game.WorldDeltaTime);
        }

        /// <summary>
        /// The "z z z" over one sleeper. It is kept under the game root (upright, not the turning rig), billboarded and faded
        /// with the distance like the name labels, and depth-tested (#2531, <see cref="WorldTextMaterial"/>), so a sleeper
        /// behind a wall stays hidden. It floats over the body as it lies: the height used to be guessed from the size alone,
        /// from the time sleepers stood, and hung more than a body's height over an animal lying down.
        /// </summary>
        private sealed class SleepSign
        {
            private const float FadeFrom = 18f;
            private const float FadeTo = 28f;

            /// <summary>Seconds of world time between two looks at the body's height — it lies down slowly and then lies still.</summary>
            private const float MeasureEvery = 1f;

            /// <summary>How fast the label follows a new height (per second).</summary>
            private const float Follow = 10f;

            /// <summary>The twinkles in a coat (<see cref="CreatureSparkles"/>) drift over the body and are not part of it.</summary>
            private const string Twinkle = "SparkBar";

            private static readonly List<MeshRenderer> Parts = new List<MeshRenderer>();

            private readonly GameObject _label;
            private readonly TextMesh _text;
            private float _top;
            private float _wanted;
            private float _nextMeasure;
            private bool _measured;

            public SleepSign(Transform under)
            {
                _label = new GameObject("CreatureZzz");
                _label.transform.SetParent(under, true);
                _text = _label.AddComponent<TextMesh>();
                _text.font = UiKit.Font;
                var mr = _label.GetComponent<MeshRenderer>();
                if (mr != null && UiKit.Font != null) mr.sharedMaterial = WorldTextMaterial.Shared; // #2531: depth-tested, walls hide it
                _text.fontSize = 48;
                _text.characterSize = 0.05f;
                _text.anchor = TextAnchor.LowerCenter;
                _text.alignment = TextAlignment.Center;
                _text.text = "z z z";
                _text.color = new Color(0.8f, 0.88f, 1f, 0.85f); // soft sleepy blue-white
                _label.SetActive(false);
            }

            public void Hide()
            {
                _measured = false; // it may lie another way next time
                if (_label.activeSelf) _label.SetActive(false);
            }

            public void Remove() => Destroy(_label);

            public void Show(Transform body, GameObject stasis, float size, float time, float dt)
            {
                var cam = Camera.main;
                float dist = cam != null ? Vector3.Distance(cam.transform.position, body.position) : 0f;
                if (dist >= FadeTo)
                {
                    Hide();
                    return;
                }

                float s = Mathf.Clamp(size, 0.4f, 8f); // 8: titans (#638)
                float drift = Mathf.Repeat(time * 0.4f, 1f); // slow upward drift
                float up;
                if (LookProbe.SleepersOff)
                {
                    up = Guess(s) + (drift * 0.5f);
                    _label.transform.localScale = Vector3.one;
                }
                else
                {
                    up = Top(body, stasis, s, time, dt) + 0.12f + (0.06f * s) + (drift * 0.25f * Mathf.Clamp(s, 0.5f, 2f));
                    _label.transform.localScale = Vector3.one * Mathf.Clamp(0.45f + (0.4f * s), 0.6f, 1.6f); // a small animal snores small
                }

                var place = body.position + (Vector3.up * up);
                _label.transform.position = place;
                if (cam != null)
                {
                    _label.transform.rotation = Quaternion.LookRotation(place - cam.transform.position);
                }

                if (!_label.activeSelf) _label.SetActive(true);
                float alpha = dist > FadeFrom ? 1f - ((dist - FadeFrom) / (FadeTo - FadeFrom)) : 1f;
                alpha *= 0.6f + (0.4f * Mathf.Abs(Mathf.Sin(time * 1.2f))); // gentle breathing pulse
                var colour = new Color(0.8f, 0.88f, 1f, 0.85f * alpha);
                if (_text.color != colour) _text.color = colour;
            }

            /// <summary>The height of a body nothing can be measured on.</summary>
            private static float Guess(float s) => (1.5f * s) + 0.5f;

            /// <summary>How high the body stands over its root as it lies now.</summary>
            private float Top(Transform body, GameObject stasis, float s, float time, float dt)
            {
                if (!_measured || time >= _nextMeasure)
                {
                    _wanted = Measure(body, stasis, s);
                    _nextMeasure = time + MeasureEvery;
                    _top = _measured ? _top : _wanted;
                    _measured = true;
                }

                _top += (_wanted - _top) * (1f - Mathf.Exp(-Follow * dt));
                return _top;
            }

            /// <summary>The highest point of the drawn parts, without the shell of a frozen animal and the twinkles.</summary>
            private static float Measure(Transform body, GameObject stasis, float s)
            {
                float top = float.NegativeInfinity;
                body.GetComponentsInChildren(false, Parts);
                foreach (var part in Parts)
                {
                    float high = part.bounds.max.y;
                    if (high > top && part.enabled && part.gameObject != stasis && part.name != Twinkle)
                    {
                        top = high;
                    }
                }

                Parts.Clear();
                return float.IsNegativeInfinity(top) ? Guess(s) : top - body.position.y;
            }
        }
    }
}
