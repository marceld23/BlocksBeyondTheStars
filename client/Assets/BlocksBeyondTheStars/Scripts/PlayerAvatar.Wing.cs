// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The wing on the figure's back: the glider's (#2296) and the rocket hang glider's (#4919). The glider's figure hangs upright
    /// under it. The rocket hang glider's lies forward with its real speed (<see cref="RocketWingPose.Tilt"/>, through the swim's
    /// tilt, so the own figure and a remote one read alike), the sail stays level over it and the hands hold the bar.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        private readonly AvatarWing _wing = new AvatarWing();

        /// <summary>The open sail of the rocket hang glider carries the figure.</summary>
        private bool UnderRocketWing => _gliding && _wing.Rocket && !_climbing && !_lying && !_seated;

        /// <summary>#2296: opens (or folds) the wing — over ~0.3 s, with a little flutter while open, and the figure hangs under
        /// it. Only a figure wearing one shows it; the flag is kept either way.</summary>
        public void SetGliding(bool gliding) => _gliding = gliding;

        /// <summary>#4919: where a rocket pod's flame leaves (<paramref name="side"/> +1 right, −1 left), in the figure's
        /// frame.</summary>
        public static Vector3 PodNozzle(float side)
            => new Vector3(side * RocketWingPose.PodX, RocketWingPose.NozzleY, RocketWingPose.PodZ);

        /// <summary>The sail and the frame for the first-person view (<see cref="FirstPersonWing"/>, which destroys them).</summary>
        internal static (Material Sail, Material Frame) WingMaterials()
            => (Lit(GliderTint, _gliderTex), Lit(new Color(0.16f, 0.17f, 0.20f), null));

        /// <summary>#4919: under the open sail both hands hold the bar. A hand with an item stays
        /// behind the bar, and a tool's blow or a gesture keeps its own pose — as in first person, where the left hand alone steers then. A rifle is in the right hand only meanwhile
        /// (<see cref="PlaceRifle"/> comes after this and fades out; <see cref="LeftHandBusy"/>).</summary>
        private void PlaceWingArms()
        {
            if (!UnderRocketWing || _roped || _cheerTimer > 0f || _punchTimer > 0f || _bowRaise > 0f || _waveTimer > 0f
                || _elbowL == null || _elbowR == null)
            {
                return;
            }

            float k = _wing.Spread;
            var left = RocketWingPose.Arm(-1f, _swimTilt);
            _armL.localRotation = Quaternion.Slerp(_armL.localRotation, Turned(left.Shoulder), k);
            _elbowL.localRotation = Quaternion.Slerp(_elbowL.localRotation, Quaternion.Euler(left.Elbow, 0f, 0f), k);
            bool full = _held != null && !_fightGloves && (_float.Stones == null || _float.Reach > 0f); // #4928: stones leave the hand free
            if (_swingTimer > 0f || (full && _float.Stones != null))
            {
                return;
            }

            var right = full ? RocketWingPose.ItemArm : RocketWingPose.Arm(1f, _swimTilt);
            _armR.localRotation = Quaternion.Slerp(_armR.localRotation, Turned(right.Shoulder), k);
            _elbowR.localRotation = Quaternion.Slerp(_elbowR.localRotation, Quaternion.Euler(right.Elbow, 0f, 0f), k);
        }

        /// <summary>The wing's cubes and how far they are unfolded. One per figure; a change of gear rebuilds the cubes, and a
        /// wing that was open stays open.</summary>
        private sealed class AvatarWing
        {
            private const float UnfoldSeconds = 0.3f;

            private Transform _root, _left, _right, _bar;
            private GameObject _roll;
            private float _open; // 0 folded … 1 spread

            /// <summary>The worn wing is the rocket hang glider's.</summary>
            public bool Rocket { get; private set; }

            public bool Worn => _root != null;

            /// <summary>How far the wing is out, eased.</summary>
            public float Spread => Mathf.SmoothStep(0f, 1f, _open);

            /// <summary>The cubes go with the rest of the worn gear.</summary>
            public void Clear()
            {
                _root = _left = _right = _bar = null;
                _roll = null;
                Rocket = false;
            }

            public void Build(PlayerAvatar figure, bool rocket)
            {
                Rocket = rocket;
                if (rocket)
                {
                    BuildRocketGlider(figure);
                }
                else
                {
                    BuildGlider(figure);
                }

                Pose(figure); // start in the current fold state (a rebuild mid-glide stays open)
            }

            public void Step(PlayerAvatar figure, float dt)
            {
                _open = Mathf.MoveTowards(_open, figure._gliding ? 1f : 0f, dt / UnfoldSeconds);
                Pose(figure);
            }

            /// <summary>
            /// #2296: the glider — folded, a slim pack on the back with the orange wing bundled on it; while gliding two wings
            /// (flat panels in the glider fabric, a dark spar along the front edge and three ribs) unfold sideways from the
            /// shoulder blades. The wings hang from pivots under one root that is shown, spread and folded in <see cref="Pose"/>.
            /// </summary>
            private void BuildGlider(PlayerAvatar f)
            {
                f._gear.Add(f.AddCube("GearGliderPack", f.transform, new Vector3(0f, 1.40f, -0.23f), new Vector3(0.34f, 0.48f, 0.12f), f._gearPackMat));
                f._gear.Add(f.AddCube("GearGliderBundle", f.transform, new Vector3(0f, 1.42f, -0.31f), new Vector3(0.30f, 0.40f, 0.06f), f._gearWing));

                _root = f.NewPivot("GearGliderWings", f.transform, new Vector3(0f, 1.56f, -0.31f));
                f._gear.Add(_root.gameObject);
                _left = BuildSail(f, "L", -1f, 0.10f, 1.2f, 0.58f, 3);
                _right = BuildSail(f, "R", 1f, 0.10f, 1.2f, 0.58f, 3);
            }

            /// <summary>
            /// #4919: the rocket hang glider — folded, two slim rocket pods with the rolled sail between them; open, a wide sail
            /// over the body with a control bar hanging under it. Sixteen cubes while open, on every device: two sails, two
            /// spars, four ribs, the keel, two struts, the bar, two pods and two nozzles.
            /// </summary>
            private void BuildRocketGlider(PlayerAvatar f)
            {
                for (float side = -1f; side <= 1f; side += 2f)
                {
                    var nozzle = PodNozzle(side);
                    f._gear.Add(f.AddCube("GearRocketPod", f.transform, new Vector3(nozzle.x, 1.38f, nozzle.z), new Vector3(0.13f, 0.50f, 0.15f), f._gearPackMat));
                    f._gear.Add(f.AddCube("GearRocketNozzle", f.transform, nozzle + new Vector3(0f, 0.05f, 0f), new Vector3(0.09f, 0.10f, 0.11f), f._gearRib));
                }

                _roll = f.AddCube("GearSailRoll", f.transform, new Vector3(0f, 1.42f, RocketWingPose.PodZ - 0.01f), new Vector3(0.15f, 0.46f, 0.13f), f._gearWing);
                f._gear.Add(_roll);

                var root = RocketWingPose.Root;
                _root = f.NewPivot("GearRocketWings", f.transform, new Vector3(root.X, root.Y, root.Z));
                f._gear.Add(_root.gameObject);
                _left = BuildSail(f, "L", -1f, 0.05f, RocketWingPose.SailSpan, RocketWingPose.SailDepth, 2);
                _right = BuildSail(f, "R", 1f, 0.05f, RocketWingPose.SailSpan, RocketWingPose.SailDepth, 2);

                // The control frame hangs from the sail's front edge, in the sail's own level frame.
                _bar = f.NewPivot("GearWingFrame", _root, Vector3.zero);
                var bar = RocketWingPose.Bar;
                float lift = RocketWingPose.SailLift;
                f.AddCube("GearWingKeel", _bar, new Vector3(0f, lift + 0.02f, 0.02f), new Vector3(0.05f, 0.05f, 0.95f), f._gearRib);
                f.AddCube("GearWingBar", _bar, new Vector3(0f, bar.Y, bar.Z), new Vector3(RocketWingPose.BarHalfWidth * 2f, 0.04f, 0.04f), f._gearRib);
                for (float side = -1f; side <= 1f; side += 2f)
                {
                    var ends = RocketWingPose.Strut(side);
                    Vector3 top = new Vector3(ends.Top.X, ends.Top.Y, ends.Top.Z), foot = new Vector3(ends.Foot.X, ends.Foot.Y, ends.Foot.Z);
                    var strut = f.AddCube("GearWingStrut", _bar, (top + foot) * 0.5f, new Vector3(0.03f, (top - foot).magnitude, 0.03f), f._gearRib);
                    strut.transform.localRotation = Quaternion.FromToRotation(Vector3.up, top - foot);
                }
            }

            private Transform BuildSail(PlayerAvatar f, string side, float dir, float inset, float span, float depth, int ribs)
            {
                var pivot = f.NewPivot("GearGliderWing" + side, _root, new Vector3(dir * inset, 0f, 0f));
                float middle = dir * ((span * 0.5f) + 0.06f);
                f.AddCube("GearGliderSail" + side, pivot, new Vector3(middle, 0f, -0.02f), new Vector3(span, 0.025f, depth), f._gearWing);
                f.AddCube("GearGliderSpar" + side, pivot, new Vector3(middle, 0.012f, (depth * 0.5f) - 0.02f), new Vector3(span, 0.035f, 0.035f), f._gearRib);
                for (int i = 0; i < ribs; i++)
                {
                    float at = ribs == 3 ? 0.30f + (i * 0.36f) : span * (0.55f + (i * 0.45f));
                    f.AddCube("GearGliderRib" + side, pivot, new Vector3(dir * at, 0.014f, -0.02f), new Vector3(0.025f, 0.03f, depth - 0.02f), f._gearRib);
                }

                return pivot;
            }

            /// <summary>Poses the wing for the current fold state: folded the sails hang down along the back, squeezed to a sliver
            /// (and the root is switched off once fully folded); open they spread sideways with the tips a little up, rolling
            /// gently while the glide lasts. The rocket hang glider's rises over the body, is swept back a little and turns against
            /// the body's tilt, so it stays level.</summary>
            private void Pose(PlayerAvatar figure)
            {
                if (_root == null || _left == null || _right == null)
                {
                    return;
                }

                bool show = _open > 0.001f;
                if (_root.gameObject.activeSelf != show)
                {
                    _root.gameObject.SetActive(show);
                }

                if (_roll != null && _roll.activeSelf == show)
                {
                    _roll.SetActive(!show);
                }

                if (!show)
                {
                    return;
                }

                float u = Spread;
                float spread = Mathf.Lerp(90f, -8f, u); // left wing about the forward axis: 90° hangs down, −8° tips up
                float flutter = figure._gliding ? Mathf.Sin((Time.unscaledTime * 6.5f) + figure._phase) * (Rocket ? 1.5f : 3f) * u : 0f;
                float sweep = Rocket ? RocketWingPose.Sweep * u : 0f;
                _left.localRotation = Quaternion.Euler(0f, -sweep, spread + flutter);
                _right.localRotation = Quaternion.Euler(0f, sweep, -spread + flutter);
                var scale = new Vector3(Mathf.Lerp(0.2f, 1f, u), 1f, Mathf.Lerp(0.5f, 1f, u));
                _left.localScale = scale;
                _right.localScale = scale;
                if (_bar == null)
                {
                    return;
                }

                _root.localRotation = Quaternion.Euler(-figure._swimTilt, 0f, 0f);
                var lift = new Vector3(0f, RocketWingPose.SailLift * u, 0f);
                _left.localPosition = new Vector3(-0.05f, 0f, 0f) + lift;
                _right.localPosition = new Vector3(0.05f, 0f, 0f) + lift;
                _bar.localScale = Vector3.one * Mathf.Max(0.05f, u);
            }
        }
    }
}
