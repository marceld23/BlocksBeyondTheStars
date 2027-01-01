// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Aquaris;
using BlocksBeyondTheStars.Client.Floating;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The stones of a floating item (#4928) in the place of a held model: on the holder itself, like every part of a held item, so that
    /// whoever shows, hides or removes the held item need not know about them. One class for every place a held item is drawn: the
    /// first-person view and the spacewalk drive it with <see cref="Drive"/> (<c>Viewmodel.Float.cs</c>), a figure too
    /// (<see cref="FloatFigure"/>), and where nobody does — a robot's hand, a clip — it hangs by itself (<see cref="HangAt"/>).
    /// <para>What the stones do is <see cref="FloatMotion"/>; this only puts them there. They wear the ruins' stone with its red signs
    /// (<see cref="GlyphStones"/>); a stone's brightness is one of a few shared materials, so a crowd of them stays cheap.</para>
    /// </summary>
    public sealed class FloatStones : MonoBehaviour
    {
        /// <summary>How long a tool counts as working after it was asked to; the hand asks every frame, other players four times a second.</summary>
        public const float WorkSeconds = 0.3f, RemoteWorkSeconds = 0.7f;

        private const float WearAgain = 0.5f; // another look laid over the parts for a while (the cloak) is over by then
        private static readonly float[] Glows = { 0.05f, 0.45f, 0.95f, 1.7f };
        private static readonly Material[] Wear = new Material[FloatMotion.GlowLevels];
        private static readonly Dictionary<(Vector3, int, float), Mesh> Meshes = new Dictionary<(Vector3, int, float), Mesh>();

        private FloatMotion _motion;
        private Transform _body;
        private MeshRenderer[] _stones;
        private int[] _shown;
        private float _wearIn;
        private Transform _frame; // set = it hangs by itself
        private FloatPlace _place;

        /// <summary>What the stones do right now.</summary>
        internal FloatMotion Motion => _motion;

        /// <summary>The stones of <paramref name="itemKey"/> under a new holder on <paramref name="parent"/>, or null when it has none.
        /// <paramref name="figure"/>: seen from outside, on a body.</summary>
        internal static GameObject Build(Transform parent, string itemKey, bool figure)
        {
            var def = ItemOf(itemKey);
            if (def?.HeldFloat == null)
            {
                return null;
            }

            var holder = new GameObject("Held");
            holder.transform.SetParent(parent, false);
            var stones = holder.AddComponent<FloatStones>();
            stones.enabled = false; // somebody drives it, or HangAt wakes it
            stones.Make(new FloatMotion(FloatPattern.Of(def.HeldFloat, figure)) { Pause = def.Tool != null ? def.Tool.CooldownSeconds : 0.5f });
            return holder;
        }

        private static ItemDefinition ItemOf(string itemKey)
            => string.IsNullOrEmpty(itemKey) ? null : HeldItem.MeshKitResolver?.Invoke().Content?.GetItem(ItemKey.Base(itemKey));

        private void Make(FloatMotion motion)
        {
            _motion = motion;
            _body = new GameObject("Stones").transform;
            _body.SetParent(transform, false);
            var stones = motion.Pattern.Stones;
            _stones = new MeshRenderer[stones.Count];
            _shown = new int[stones.Count];
            for (int i = 0; i < _stones.Length; i++)
            {
                _shown[i] = motion.Glow(i);
                _stones[i] = GlyphStones.Part("Stone", _body, StoneOf(GlyphStones.ToUnity(stones[i].Size), i % 5), WearOf(_shown[i]));
                _stones[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>The next stone shoots and is dark for <paramref name="pause"/> seconds (0 = the item's own pause). True when it is a
        /// further shot of a press that was already seen.</summary>
        internal bool Fire(float pause)
        {
            if (pause > 0f)
            {
                _motion.Pause = pause;
            }

            return _motion.Pattern.Shoots && !_motion.Fire();
        }

        /// <summary>The tool works for a moment: called again while it goes on. A weapon has nothing to work at.</summary>
        internal void Work(float seconds) => _motion.Work(seconds);

        /// <summary>The swing of whoever holds it. Only a drill answers: a pump and a scanner say themselves when they are used, and a hand
        /// that digs with a weapon floating before it digs alone.</summary>
        internal void Swing()
        {
            if (_motion.Pattern.Kind == HeldFloatProperties.Cone)
            {
                _motion.Work(WorkSeconds);
            }
        }

        /// <summary>One frame: the stones around <paramref name="at"/> in the frame of <paramref name="frame"/>, each
        /// <paramref name="scale"/> times its size there; <paramref name="gathered"/> 0..1 flies them together.</summary>
        internal void Drive(float dt, float gathered, Transform frame, Vector3 at, Quaternion turn, float scale)
        {
            _motion.Step(dt, UiKit.ReducedMotion || FxKit.ReducedEffects);
            _body.SetPositionAndRotation(frame.TransformPoint(at), frame.rotation * turn);
            _body.localScale = Vector3.one * (scale * frame.lossyScale.x / Mathf.Max(1e-4f, transform.lossyScale.x));
            var middle = GlyphStones.ToUnity(_motion.Middle);
            _wearIn -= dt;
            bool again = _wearIn <= 0f;
            if (again)
            {
                _wearIn = WearAgain;
            }

            for (int i = 0; i < _stones.Length; i++)
            {
                var pose = _motion.Pose(i, gathered);
                var t = _stones[i].transform;
                t.localPosition = middle + GlyphStones.ToUnity(pose.At);
                t.localRotation = GlyphStones.ToUnity(pose.Turn);
                t.localScale = Vector3.one * pose.Scale;
                if (pose.Glow != _shown[i] || again)
                {
                    Shine(i, pose.Glow);
                }
            }
        }

        /// <summary>From now on it hangs at <paramref name="place"/> from <paramref name="frame"/> and looks after itself.</summary>
        internal void HangAt(Transform frame, FloatPlace place)
        {
            _frame = frame;
            _place = place;
            enabled = true;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (_frame != null)
            {
                Drive(Time.deltaTime, 1f, _frame, GlyphStones.ToUnity(_place.At), Quaternion.Euler(_place.Pitch, _place.Yaw, 0f), _place.Scale);
            }
        }

        /// <summary>Where effects start, in the world: the stone that shoots next, a drill's tip. False while there is nothing to see.</summary>
        internal bool TryMuzzle(out Vector3 world)
        {
            world = _body.TransformPoint(GlyphStones.ToUnity(_motion.Middle + _motion.Muzzle()));
            return _body.localScale.x > 1e-3f;
        }

        private void Shine(int stone, int glow)
        {
            var worn = _stones[stone].sharedMaterial;
            if (System.Array.IndexOf(Wear, worn) >= 0) // otherwise something else lies over it (the cloak): it keeps that
            {
                _shown[stone] = glow;
                if (worn != Wear[glow])
                {
                    _stones[stone].sharedMaterial = WearOf(glow);
                }
            }
        }

        private static Material WearOf(int glow)
        {
            if (Wear[glow] == null)
            {
                Wear[glow] = GlyphStones.NewMaterial(Glows[glow]);
            }

            return Wear[glow];
        }

        /// <summary>One mesh per size and set of signs, shared by all who hold the item.</summary>
        private static Mesh StoneOf(Vector3 size, int signs)
        {
            float cut = GlyphStones.Cut;
            if (!Meshes.TryGetValue((size, signs, cut), out var mesh) || mesh == null)
            {
                var stone = new StoneMesh();
                stone.AddStone(default, new System.Numerics.Vector3(size.x, size.y, size.z), System.Numerics.Quaternion.Identity, cut, signs);
                mesh = GlyphStones.ToMesh(stone, "FloatStone");
                Meshes[(size, signs, cut)] = mesh;
            }

            return mesh;
        }
    }
}
