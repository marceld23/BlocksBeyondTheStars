// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The string of energy on a held bow and the arrow of light on it (#4184, the energy bow). The bow's model has no
    /// string: this component, on the held model, draws it as two lines of the <c>FxBeam</c> shader from the limb tips
    /// to the nock (<see cref="BowPose"/> holds the geometry) — straight at rest, a V while the bow is drawn — and, while
    /// it is drawn, the arrow as a third, brighter line from the nock past the stave. After the release the string
    /// swings out and stands still again. One component for the first-person view, the player's own figure, other
    /// players and a robot carrying the bow (a robot never draws it: its string stays straight).
    /// <para>Cheap by construction: three pooled lines (<see cref="FxKit.RentBeam"/>) for as long as the bow is in a
    /// hand and shown, a few glow cards a second at full draw, no light, no new shader. A missing shader leaves the
    /// string out and never fails. The lines live in world space and are laid after everything else posed the hand
    /// (the late execution order), so the string never trails the bow by a frame.</para>
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class EnergyBowString : MonoBehaviour
    {
        /// <summary>The string's and the arrow's width in model metres.</summary>
        private const float StringWidth = 0.014f;
        private const float ArrowWidth = 0.03f;

        private Vector3 _upper, _lower; // the string's two ends, in the held model's frame
        private Color _color, _core;
        private LineRenderer _stringUp, _stringDown, _arrow;
        private float _draw;            // the draw shown, 0..1
        private float _snapFrom;
        private float _snapAt = float.NegativeInfinity;
        private float _nextGlow;
        private bool _noShader;
        private MeshRenderer _probe;    // one of the bow's own parts: the string is shown while it is

        /// <summary>Puts the string on a held bow built from <paramref name="parts"/> — only when its two tips are made
        /// of energy (the emitters of the energy bow); a bow with a string of its own (the hunter's) gets none.</summary>
        public static EnergyBowString Attach(GameObject held, IReadOnlyList<HeldItemShapes.Part> parts)
        {
            if (held == null || !BowPose.Tips(parts, out var upper, out var lower))
            {
                return null;
            }

            HeldItemShapes.Part? tip = null;
            foreach (var p in parts)
            {
                if (p.Position == upper)
                {
                    tip = p;
                    break;
                }
            }

            if (tip == null || (tip.Value.Material != HeldMaterials.Energy && !tip.Value.Glow))
            {
                return null;
            }

            var s = held.AddComponent<EnergyBowString>();
            s._upper = new Vector3(upper.X, upper.Y, upper.Z);
            s._lower = new Vector3(lower.X, lower.Y, lower.Z);
            s._color = new Color(tip.Value.Color.R, tip.Value.Color.G, tip.Value.Color.B);
            s._core = Color.Lerp(s._color, Color.white, 0.8f);
            return s;
        }

        /// <summary>The draw to show (0 = at rest … 1 = fully drawn) — <see cref="BowPose.Shown"/> of the measured one.</summary>
        public void SetDraw(float shownDraw)
        {
            _draw = Mathf.Clamp01(shownDraw);
            if (_draw > 0f)
            {
                _snapAt = float.NegativeInfinity; // a new draw takes the string out of its swing
            }
        }

        /// <summary>The string is let go: the arrow is gone and the string swings out.</summary>
        public void Loose()
        {
            _snapFrom = Mathf.Max(_draw, 0.15f); // even a tap twangs
            _snapAt = Time.time;
            _draw = 0f;
        }

        /// <summary>The string's two ends in the held model's frame (<see cref="BowPose.Tips"/>) — for the hand that
        /// holds the nock.</summary>
        public void Ends(out System.Numerics.Vector3 upper, out System.Numerics.Vector3 lower)
        {
            upper = ToNumerics(_upper);
            lower = ToNumerics(_lower);
        }

        /// <summary>The draw the string is held at right now (the swing after a release included).</summary>
        private float HeldAt => _draw > 0f ? _draw : BowPose.Snap(Time.time - _snapAt, _snapFrom);

        /// <summary>Where the string is held, in world space.</summary>
        public Vector3 NockWorld => transform.TransformPoint(NockLocal(HeldAt));

        /// <summary>The head of the arrow on the string, in world space — where a shot leaves the bow.</summary>
        public Vector3 ArrowHeadWorld
        {
            get
            {
                var nock = BowPose.Nock(ToNumerics(_upper), ToNumerics(_lower), _draw);
                var head = BowPose.ArrowHead(nock);
                return transform.TransformPoint(new Vector3(head.X, head.Y, head.Z));
            }
        }

        private Vector3 NockLocal(float draw)
        {
            var n = BowPose.Nock(ToNumerics(_upper), ToNumerics(_lower), draw);
            return new Vector3(n.X, n.Y, n.Z);
        }

        private static System.Numerics.Vector3 ToNumerics(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        /// <summary>Rents the three lines on the first frame the bow is shown (not when the component is added: its
        /// colours are set right after that). False when there is nothing to draw with.</summary>
        private bool EnsureLines()
        {
            if (_stringUp != null && _stringDown != null)
            {
                return true;
            }

            if (_noShader || !Application.isPlaying)
            {
                return false;
            }

            var stringMat = FxKit.BeamMaterial("bow_string", _core, coreWidth: 0.45f, noiseScale: 2.2f, noiseSpeed: 14f, pulse: 0.5f, intensity: 2.6f);
            if (stringMat == null)
            {
                _noShader = true; // no FxBeam shader in this build: the bow stays without a string
                return false;
            }

            var kit = FxKit.Ensure();
            _stringUp = kit.RentBeam(stringMat);
            _stringDown = kit.RentBeam(stringMat);
            var arrowMat = FxKit.BeamMaterial("bow_arrow", _core, coreWidth: 0.6f, noiseScale: 0.8f, noiseSpeed: 24f, intensity: 3.4f);
            if (arrowMat != null)
            {
                _arrow = kit.RentBeam(arrowMat);
                _arrow.gameObject.SetActive(false);
            }

            return true;
        }

        private void ReleaseLines()
        {
            var kit = FxKit.Instance;
            if (kit != null)
            {
                kit.ReleaseBeam(_stringUp);
                kit.ReleaseBeam(_stringDown);
                kit.ReleaseBeam(_arrow);
            }

            _stringUp = _stringDown = _arrow = null;
        }

        private void OnDisable() => ReleaseLines();

        /// <summary>Whether the bow itself is drawn. A figure hides its held item by switching the renderers off (the
        /// player's own figure in first person), not the object — the string then goes with it.</summary>
        private bool BowShown()
        {
            if (_probe == null)
            {
                _probe = GetComponentInChildren<MeshRenderer>(true);
            }

            return _probe == null || (_probe.enabled && _probe.gameObject.activeInHierarchy);
        }

        private void LateUpdate()
        {
            if (!BowShown())
            {
                ReleaseLines();
                return;
            }

            if (!EnsureLines())
            {
                return;
            }

            float scale = Mathf.Abs(transform.lossyScale.x);
            var upper = transform.TransformPoint(_upper);
            var lower = transform.TransformPoint(_lower);
            var nock = transform.TransformPoint(NockLocal(HeldAt));
            var c = FxKit.Lin(_color);
            Lay(_stringUp, upper, nock, StringWidth * scale * (1f + (0.5f * _draw)), c);
            Lay(_stringDown, lower, nock, StringWidth * scale * (1f + (0.5f * _draw)), c);

            if (_arrow == null)
            {
                return;
            }

            bool shown = _draw > 0.02f;
            if (_arrow.gameObject.activeSelf != shown)
            {
                _arrow.gameObject.SetActive(shown);
            }

            if (!shown)
            {
                return;
            }

            // The arrow forms as the bow is drawn: it grows out of the nock and brightens, and trembles a little at full draw.
            var head = ArrowHeadWorld;
            float grown = Mathf.Clamp01(_draw * 3f);
            bool full = _draw >= DrawWeaponRules.FullCharge;
            float pulse = full && !UiKit.ReducedMotion ? 1f + (0.14f * Mathf.Sin(Time.time * 30f)) : 1f;
            Lay(_arrow, nock, Vector3.Lerp(nock, head, grown), ArrowWidth * scale * (0.6f + (0.4f * _draw)) * pulse,
                new Color(c.r, c.g, c.b, 0.35f + (0.65f * _draw)));
            if (full && Time.time >= _nextGlow)
            {
                _nextGlow = Time.time + 0.06f;
                FxKit.Emit(FxKit.Kind.Glow, head, Vector3.zero, 0.09f * scale / 0.72f, 0.09f, _core);
            }
        }

        private static void Lay(LineRenderer line, Vector3 from, Vector3 to, float width, Color color)
        {
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.widthMultiplier = width;
            line.startColor = color;
            line.endColor = color;
        }
    }
}
