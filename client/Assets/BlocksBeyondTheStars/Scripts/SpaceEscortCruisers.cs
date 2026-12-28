// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;
using static BlocksBeyondTheStars.Client.ModelKit;
using static BlocksBeyondTheStars.Client.SpaceView;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The escort cruiser (#3900) — the space boss — in the flight view. On the wire it is an ordinary entity of kind
    /// <c>Cruiser</c>; it is drawn as the boss when a live <c>BossStatus</c> names its id
    /// (<see cref="BossBarState.IsSpaceBoss"/>) or, as a fallback, when it is as big as the boss
    /// (<see cref="EscortCruiserLook.IsEscortCruiser"/>). The model is the ship whose wreck stays behind (#4739): the blocks of
    /// its own template at the scale of every ship in flight, drawn by <see cref="EscortCruiserHullView"/> — a bridge with a
    /// row of red glowing windows, a long barrel above it, two engine bells; the barrel's muzzle
    /// (<see cref="EscortCruiserRig.Muzzle"/>) is where the mega laser gathers and leaves (SpaceView.MegaLaser.cs).
    /// The model turns its barrel toward the pilot it hunts, up and down too (the wire carries only a yaw). In its second
    /// phase the windows pulse brighter and the engines burn hotter. Its brackets, plumes, explosion and the check whether
    /// the nose points at it follow the hull; the HUD's boss bar shows its hull points, so no small health bar floats over it.
    /// A part of <see cref="SpaceView"/> with a reference back to it (#4321): the view calls
    /// <see cref="UpdateEscortCruisers"/> once a frame and <see cref="ResetEscortCruisers"/> when its scene closes; the
    /// mega laser's state stays on the view.
    /// </summary>
    internal sealed class SpaceEscortCruisers
    {
        private readonly SpaceView _view;

        internal SpaceEscortCruisers(SpaceView view)
        {
            _view = view;
        }

        private const float EscortWarpSize = 3f; // its warp flash against a trader's

        private static readonly Color EscortWindowCalm = new Color(0.75f, 0.04f, 0.03f);
        private static readonly Color EscortWindowHot = new Color(1f, 0.4f, 0.3f);
        private static readonly Color EscortEngineCalm = new Color(1f, 0.42f, 0.24f);
        private static readonly Color EscortEngineHot = new Color(1f, 0.88f, 0.66f);
        private static readonly Color EscortPlumeCalm = new Color(1f, 0.55f, 0.35f);
        private static readonly Color EscortPlumeHot = new Color(1f, 0.8f, 0.55f);

        // The boss models in the scene by entity id. An entry whose model went (destroyed with the entity or the scene)
        // reads as null and is dropped on the next frame.
        private readonly Dictionary<string, EscortCruiserRig> _escortRigs = new Dictionary<string, EscortCruiserRig>();
        private readonly List<string> _escortGone = new List<string>();

        /// <summary>What a boss model knows about itself: its hull, its phase, the two materials that glow and its
        /// plumes. It sits on the model's root, so it goes with the model.</summary>
        internal sealed class EscortCruiserRig : MonoBehaviour
        {
            private readonly List<ParticleSystem> _plumes = new List<ParticleSystem>();
            private readonly List<float> _engineSizes = new List<float>();
            private EscortCruiserHullView _hull;
            private Material _windows;
            private Material _engines;
            private float _shown = -1f;

            /// <summary>The ship itself (#4739).</summary>
            public EscortCruiserHullView Hull => _hull;

            /// <summary>The second phase began.</summary>
            public bool Enraged { get; private set; }

            /// <summary>The model was turned toward its quarry once (the first turn is a snap, the later ones are eased).</summary>
            public bool Faced { get; set; }

            /// <summary>The barrel's muzzle in the world.</summary>
            public Vector3 Muzzle => transform.TransformPoint(_hull.Muzzle);

            public void Init(Material windows, Material engines, EscortCruiserHullView hull)
            {
                // Only a material with a colour of its own can pulse (the unlit fallback shader may have none).
                _windows = windows != null && windows.HasProperty("_Color") ? windows : null;
                _engines = engines != null && engines.HasProperty("_Color") ? engines : null;
                _hull = hull;
            }

            /// <summary>A plume in every engine bell, once the hull is there — turned up when it enrages.</summary>
            public void LightEngines(EscortCruiserHull hull)
            {
                var color = Enraged ? EscortPlumeHot : EscortPlumeCalm;
                foreach (var engine in hull.Engines)
                {
                    var at = hull.ToModel(engine.X, engine.Y, engine.Z);
                    var plume = SpaceFx.EnginePlume(transform, new Vector3(at.X, at.Y, at.Z),
                        EscortCruiserLook.PlumeSize(engine.Size, Enraged), color);
                    if (plume != null)
                    {
                        _plumes.Add(plume);
                        _engineSizes.Add(engine.Size);
                    }
                }
            }

            /// <summary>Switches to the second phase (it never goes back): the engines burn hotter from here on, the
            /// windows pulse (<see cref="Update"/>). True when this call made the change.</summary>
            public bool SetEnraged(bool enraged)
            {
                if (!enraged || Enraged)
                {
                    return false;
                }

                Enraged = true;
                for (int i = 0; i < _plumes.Count; i++)
                {
                    var plume = _plumes[i];
                    if (plume == null)
                    {
                        continue;
                    }

                    float size = EscortCruiserLook.PlumeSize(_engineSizes[i], true);
                    var main = plume.main; // the same three values SpaceFx.EnginePlume sets, for the hotter jet
                    main.startSpeed = 6f * size;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.15f * size, 0.36f * size);
                    main.startColor = FxKit.Lin(EscortPlumeHot);
                    EngineFlameCore.Resize(plume, size * 0.8f); // the share SpaceFx.EnginePlume gives its flame
                }

                return true;
            }

            private void Update()
            {
                float glow = EscortCruiserLook.Glow(Enraged, Time.time, UiKit.ReducedMotion);
                if (Mathf.Abs(glow - _shown) < 0.004f)
                {
                    return;
                }

                _shown = glow;
                if (_windows != null)
                {
                    _windows.color = ShaderColor.Srgb(Color.Lerp(EscortWindowCalm, EscortWindowHot, glow));
                }

                if (_engines != null)
                {
                    _engines.color = ShaderColor.Srgb(Color.Lerp(EscortEngineCalm, EscortEngineHot, glow));
                }
            }
        }

        /// <summary>The escort cruiser's model (also its Codex portrait, <paramref name="picture"/>): its own ship's hull
        /// (<see cref="EscortCruiserHullView"/>), the bow at +Z. The hull appears as soon as it is built — a few frames after the
        /// first cruiser of a session, at once for every later one. <paramref name="toStar"/> gives the way to the star that
        /// lights the far skin; null = a fixed shade per side.</summary>
        internal static GameObject BuildEscortCruiserModel(Transform parent, GameBootstrap game, bool picture, System.Func<Vector3> toStar = null)
        {
            var root = new GameObject("EscortCruiser");
            root.transform.SetParent(parent, false);
            float calm = EscortCruiserLook.Glow(false, 0f, true);
            var windows = Unlit(Color.Lerp(EscortWindowCalm, EscortWindowHot, calm));
            var engines = Unlit(Color.Lerp(EscortEngineCalm, EscortEngineHot, calm));
            var rig = root.AddComponent<EscortCruiserRig>();
            var hull = root.AddComponent<EscortCruiserHullView>();
            rig.Init(windows, engines, hull);
            hull.Init(game, windows, engines, picture, toStar, picture ? null : new System.Action<EscortCruiserHull>(rig.LightEngines));
            return root;
        }

        /// <summary>Whether the Codex portrait can be drawn: the hull is built, or there is none to wait for. Ask once per frame.</summary>
        internal static bool PortraitReady(GameBootstrap game)
            => game == null || !EscortCruiserHulls.Known(game.Content) || EscortCruiserHulls.TryGet(game.Content, out _);

        /// <summary>The model of an entity of kind <c>Cruiser</c>: the escort cruiser when it is the boss, else the plain
        /// cruiser as ever. Runs inside <see cref="BuildEntityModel"/>'s owned scope like every entity builder.</summary>
        internal GameObject BuildCruiserEntityModel(Transform parent, NetCombatEntity e)
        {
            var game = _view.Game; // none on a view that never woke up: the model builders also run on a stand-in view (#4399)
            float now = game != null ? game.WorldTime : 0f;
            if (game == null || !EscortCruiserLook.IsEscortCruiser(e.Kind, e.Scale, game.BossBar.IsSpaceBoss(e.Id, now)))
            {
                return BuildCruiserModel(parent);
            }

            GameObject go = null;
            go = BuildEscortCruiserModel(parent, game, picture: false, () => _view.StarFrom(go != null ? go.transform.localPosition : Vector3.zero));
            var rig = go.GetComponent<EscortCruiserRig>();
            rig.SetEnraged(game.BossBar.PhaseOf(e.Id, now) >= EscortCruiserRules.PhaseEnraged); // a pilot who joins late sees the phase it is in
            _escortRigs[e.Id] = rig;
            return go;
        }

        /// <summary>Per frame: the mega laser's countdown, then every boss model — its phase from the boss status (the
        /// change gets a flash) and its barrel turned toward its quarry.</summary>
        internal void UpdateEscortCruisers()
        {
            _view.UpdateMegaLaserWarning();
            if (_escortRigs.Count == 0)
            {
                return;
            }

            float now = _view.Game.WorldTime;
            _escortGone.Clear();
            foreach (var kv in _escortRigs)
            {
                var rig = kv.Value;
                if (rig == null)
                {
                    _escortGone.Add(kv.Key);
                    continue;
                }

                if (rig.SetEnraged(_view.Game.BossBar.PhaseOf(kv.Key, now) >= EscortCruiserRules.PhaseEnraged))
                {
                    EscortEnrageFx(rig);
                }

                FaceEscortQuarry(kv.Key, rig);
            }

            foreach (string id in _escortGone)
            {
                _escortRigs.Remove(id);
            }
        }

        /// <summary>The moment it enrages: a red flash and a ring running out from the hull (VEGA says the rest).</summary>
        private static void EscortEnrageFx(EscortCruiserRig rig)
        {
            Vector3 at = rig.transform.position;
            float r = EscortCruiserLook.TargetRadius(rig.Hull.HalfSize);
            FxKit.Flash(at, EscortWindowHot, r * 1.2f * FxKit.FlashScale, 0.3f);
            FxKit.Ring(at, Vector3.zero, MegaCol, r * 0.3f, r * 1.5f, 0.9f, thickness: 0.1f, intensity: 2.2f);
            FxLights.Flash(at, MegaCol, 3f, r * 3f, 0.6f);
        }

        /// <summary>Turns the model so its barrel points at its quarry: at once the first time, eased afterwards.</summary>
        private void FaceEscortQuarry(string id, EscortCruiserRig rig)
        {
            var tr = rig.transform;
            if (!TryEscortQuarry(id, tr.position, out var quarry))
            {
                return;
            }

            var to = quarry - tr.position;
            if (to.sqrMagnitude < 1f)
            {
                return;
            }

            var want = Quaternion.LookRotation(to.normalized, Vector3.up);
            tr.rotation = rig.Faced ? Quaternion.Slerp(tr.rotation, want, Mathf.Clamp01(Time.deltaTime * 1.6f)) : want;
            rig.Faced = true;
        }

        /// <summary>Whom the boss model looks at: while its mega laser charges, the pilot the shot is for; otherwise the
        /// nearest pilot's ship (the NPC traders are nobody's quarry).</summary>
        private bool TryEscortQuarry(string id, Vector3 from, out Vector3 quarry)
        {
            quarry = default;
            if (_view._megaEntityId == id && _view.Game.WorldTime < _view._megaUntil
                && _view.TryHeavyTarget(_view._megaTargetId, _view._megaTargetId == _view.Game.LocalPlayerId, out var aimed))
            {
                quarry = aimed.position;
                return true;
            }

            float best = float.MaxValue;
            if (_view._ship != null)
            {
                quarry = _view._ship.transform.position;
                best = (quarry - from).sqrMagnitude;
            }

            foreach (var kv in _view._remotePlayers)
            {
                var root = kv.Value.Root;
                if (root == null || kv.Key.StartsWith("npc:", System.StringComparison.Ordinal))
                {
                    continue;
                }

                float d = (root.transform.position - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    quarry = root.transform.position;
                }
            }

            return best < float.MaxValue;
        }

        /// <summary>#3900: the escort cruiser comes out of hyperspace, or jumps away: the warp streak of every ship, much
        /// bigger, and its own sound. It arrives more than 200 units out — further than any positional cue carries — so
        /// the sound is a 2D cue, softer with the distance. A missing clip falls back to the raider's sting.</summary>
        internal void EscortCruiserWarp(Vector3 at, bool arriving)
        {
            var dir = _view.Camera != null ? (at - _view.Camera.transform.position) : Vector3.forward;
            float distance = dir.magnitude;
            dir = Vector3.Cross(distance > 0.01f ? dir / distance : Vector3.forward, Vector3.up);
            SpaceFx.WarpZip(at, dir.sqrMagnitude > 1e-4f ? dir : Vector3.right, arriving, EscortWarpSize);

            var audio = ClientAudio.Instance;
            if (audio == null)
            {
                return;
            }

            float vol = Mathf.Clamp(1.15f - (distance / 500f), 0.35f, 1f);
            if (arriving)
            {
                audio.Cue(audio.Has("cruiser_warp_in") ? "cruiser_warp_in" : "raider_warp_in", vol);
            }
            else if (audio.Has("cruiser_warp_out"))
            {
                audio.Cue("cruiser_warp_out", vol);
            }
            else
            {
                audio.At("raider_warp_in", at, 1.2f, 1f);
            }
        }

        /// <summary>The boss model of an entity, or null (it is no boss, or its model is gone).</summary>
        internal EscortCruiserRig EscortRig(string id)
            => id != null && _escortRigs.TryGetValue(id, out var rig) && rig != null ? rig : null;

        /// <summary>A cruiser's rough radius: the plain one's 4.5, the boss's by its hull (half its length: the scan box and the
        /// widest frame).</summary>
        internal float CruiserTargetRadius(NetCombatEntity e)
        {
            var rig = EscortRig(e.Id);
            return rig != null ? EscortCruiserLook.TargetRadius(rig.Hull.HalfSize) : 4.5f;
        }

        /// <summary>A destroyed cruiser's explosion size: the plain one's 2.2, the boss's by its hull.</summary>
        internal float CruiserExplosionScale(string id)
        {
            var rig = EscortRig(id);
            return rig != null ? EscortCruiserLook.ExplosionScale(rig.Hull.HalfSize) : 2.2f;
        }

        /// <summary>#4739: whether the ship's nose points at the boss's hull, anywhere from bow to stern — the same question the
        /// server asks (<see cref="EscortCruiserAim"/>), without its extra reach. False for everything that is no boss.
        /// Positions in the flight's own coordinates.</summary>
        internal bool NoseMeetsHull(NetCombatEntity e, Vector3 nose, Vector3 aim, out float along)
        {
            along = 0f;
            var rig = EscortRig(e.Id);
            if (rig == null)
            {
                return false;
            }

            var bow = rig.transform.localRotation * Vector3.forward;
            return EscortCruiserAim.NoseMeetsHull(Shared(nose), Shared(aim), new Vector3f(e.X, e.Y, e.Z), Shared(bow), rig.Hull.HalfSize, 0f, out along);
        }

        /// <summary>#4739: the point of the boss's hull a line from <paramref name="from"/> meets — first along
        /// <paramref name="aim"/>, else on the way to its middle. <paramref name="middle"/> for everything that is no boss, and
        /// for a pilot inside the hull. World coordinates.</summary>
        internal Vector3 HullPoint(string id, Vector3 from, Vector3 middle, Vector3? aim = null)
        {
            var rig = EscortRig(id);
            var hull = rig != null ? rig.Hull.Hull : null;
            if (hull == null)
            {
                return middle;
            }

            var start = rig.transform.InverseTransformPoint(from);
            var way = rig.transform.InverseTransformDirection(aim ?? (middle - from)).normalized;
            float at = hull.DistanceToHull(Shared(start), Shared(way));
            if (at < 0f && aim != null)
            {
                way = -start.normalized;
                at = hull.DistanceToHull(Shared(start), Shared(way));
            }

            return at > 0.5f ? rig.transform.TransformPoint(start + (way * at)) : middle;
        }

        /// <summary>#4739: how well the nose points at the boss's hull ("target ahead" and the ship scanner; smaller = better).
        /// False when it is no boss or outside the cone. <paramref name="to"/> is the way from the ship to its middle, in the
        /// flight's own coordinates.</summary>
        internal bool AheadScore(string id, Vector3 to, Vector3 nose, float cone, out float score)
        {
            score = float.MaxValue;
            var rig = EscortRig(id);
            return rig != null
                && EscortCruiserSight.AheadScore(Shared(to), Shared(rig.transform.localRotation * Vector3.forward), rig.Hull.HalfSize, Shared(nose), cone, out score);
        }

        /// <summary>#4739: the radius of the bracket frame round an entity: <paramref name="radius"/>, and for the boss the size its
        /// hull has on the screen right now, small from the bow and wide from the side.</summary>
        internal float FrameRadius(string id, float radius)
        {
            var rig = EscortRig(id);
            if (rig == null || _view.Camera == null)
            {
                return radius;
            }

            var cam = _view.Camera.transform;
            var tr = rig.transform;
            return EscortCruiserSight.FrameRadius(Shared(tr.InverseTransformPoint(cam.position)), Shared(tr.InverseTransformDirection(cam.right)),
                Shared(tr.InverseTransformDirection(cam.up)), rig.Hull.HalfSize, radius * 1.25f); // its near side looks longer than it is
        }

        /// <summary>#4739: where the next spark of an ion pulse jumps: somewhere along the side of the boss's hull that
        /// <paramref name="from"/> sees, a little in front of it. <paramref name="middle"/> for everything that is no boss.</summary>
        internal Vector3 SparkPoint(string id, Vector3 from, Vector3 middle)
        {
            var rig = EscortRig(id);
            if (rig == null)
            {
                return middle;
            }

            var half = rig.Hull.HalfSize;
            var inside = rig.transform.TransformPoint(new Vector3(0f, Random.Range(-0.5f, 0.5f) * half.Y, Random.Range(-0.8f, 0.8f) * half.Z));
            var at = HullPoint(id, from, middle, inside - from);
            return at + ((from - at).normalized * 0.6f);
        }

        /// <summary>#4739: the boss was hit: a short white glow on the hull in front of the pilot. The block material has no white
        /// flash, so without it only the windows and the engines would answer.</summary>
        internal void HitGlow(string id)
        {
            var rig = EscortRig(id);
            if (rig == null || _view._ship == null)
            {
                return;
            }

            Vector3 from = _view._ship.transform.position;
            Vector3 at = HullPoint(id, from, rig.transform.position);
            FxKit.Flash(at + ((from - at).normalized * 0.6f), Color.white, 5f * FxKit.FlashScale, 0.16f);
        }

        /// <summary>#4739: the box of the boss's hull in its own frame (its shield bubble); null for everything else.</summary>
        internal Bounds? HullBounds(string id)
        {
            var rig = EscortRig(id);
            return rig != null
                ? new Bounds(Vector3.zero, new Vector3(rig.Hull.HalfSize.X, rig.Hull.HalfSize.Y, rig.Hull.HalfSize.Z) * 2f)
                : (Bounds?)null;
        }

        private static Vector3f Shared(Vector3 v) => new Vector3f(v.x, v.y, v.z);

        /// <summary>What the lock-on label calls a cruiser: the boss by its own name.</summary>
        internal string CruiserName(NetCombatEntity e)
            => EscortRig(e.Id) != null
                ? _view.Loc(EscortCruiserRules.NameKey, "Escort cruiser")
                : _view.Loc("ui.scan.subject.cruiser", "Guardian cruiser");

        /// <summary>Whether the HUD's boss bar shows this entity's hull — then no small health bar floats over it.</summary>
        internal bool BossBarSpeaksFor(string id) => _view.Game.BossBar.SpeaksFor(id, _view.Game.WorldTime);

        /// <summary>The flight view closes: no boss model is left, and a mega laser still charging ends with the scene.</summary>
        internal void ResetEscortCruisers()
        {
            _escortRigs.Clear();
            _view._megaRun++;
            _view._megaUntil = 0f;
            _view._megaWarnUntil = 0f;
        }
    }
}
