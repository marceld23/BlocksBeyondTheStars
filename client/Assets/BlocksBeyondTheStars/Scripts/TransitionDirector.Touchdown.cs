// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The own touchdown on the surface (#3140): the cloud cover parts on the own ship high above its pad, sinking down on
    /// its engine fire — slowing as it nears the ground, the dust in the ground's colour racing out from under it — until
    /// it settles with a thump, the engines spool down and steam vents; then the camera glides into the player's eyes. A
    /// render-only stand-in flies (the real hull keeps its colliders on the pad, hidden meanwhile), so nothing the server
    /// placed ever moves. #3258: the shot plan watches from outside only while a spot can see the descent; the rest (the
    /// last metres and the thump, or all of it) plays from the cockpit, and the way home from there glides through the
    /// cabin when it is open, else blinks.
    /// </summary>
    public sealed partial class TransitionDirector
    {
        private const float DescendSeconds = TransitionFlightPath.DescendSeconds;
        private const float SettleSeconds = TransitionFlightPath.SettleSeconds;
        private const float EyeSeconds = TransitionFlightPath.EyeSeconds;

        private GameObject _stand;          // the flying stand-in (touchdown) or the adopted hull (lift-off)
        private GameObject _hiddenHull;     // the real parked hull, hidden while its stand-in flies
        private GameObject _standDoor;      // #3159: the stand-in's closed hatch door (its own meshes)
        private List<(Vector3 Local, float Size)> _exhausts;
        private Bounds _hullBox;            // the hull's box at rest (world)
        private Vector3 _restPos;
        private float _drop;
        private Color _dust;
        private int _light;
        private bool _impact;
        private Vector3 _spot;

        /// <summary>#4793: the ship hangs <paramref name="drop"/> blocks over its place after a flight over the planet; the touchdown
        /// is played from there.</summary>
        public void ClaimAirTouchdown(float drop) => Game.Views.Entry?.BeginGround(drop);

        /// <summary>#4795: the parked ship stands in the scene, so <see cref="BeginAirTouchdown"/> can start.</summary>
        internal bool AirTouchdownReady => Camera != null && _stage == Stage.Idle && OwnLandedShip() is { } model
            && Game.Views.LandedShips != null && Game.Views.LandedShips.RootOf(model.StructureId) != null;

        /// <summary>#4793: starts the touchdown out of the air, without a cover. False when it cannot start (yet).</summary>
        internal bool BeginAirTouchdown(float drop)
        {
            if (_stage != Stage.Idle || !BeginTouchdown(drop))
            {
                return false;
            }

            HoldScreen(true);
            return true;
        }

        /// <param name="drop">How high over its place the ship begins, 0 = as high as the shot wants it.</param>
        private bool BeginTouchdown(float drop = 0f)
        {
            var model = OwnLandedShip();
            var root = model != null ? Game.Views.LandedShips?.RootOf(model.StructureId) : null;
            if (root == null || Camera == null)
            {
                return false;
            }

            _hullBox = ShipCinematicFx.RenderBounds(root);
            if (_hullBox.size.sqrMagnitude < 0.01f)
            {
                return false;
            }

            _hiddenHull = root;
            _stand = ShipCinematicFx.CloneRenderers(root, "TouchdownShip");
            ShipCinematicFx.SetRenderersEnabled(root, false);
            // #3159: the stand-in flies with the ship's own doors (copied while it still stands at rest), the real ones stay out
            // of the shot until it is down; a ship whose doors are not in yet gets its hatch shut by the plan.
            _standDoor = DoorView.ShipDoorsFor(Game.Views.Doors, DoorBox(), _stand.transform, model);
            HideRealHatch(true);
            _restPos = root.transform.position;
            _drop = drop > 0f ? drop : TransitionFlightPath.TouchdownDrop(_hullBox.size.y);
            _stand.transform.position = _restPos + Vector3.up * _drop;
            PrepareShipFx(model);
            _impact = false;
            PlanShot(TransitionShotStage.Touchdown, model, Mathf.Max(10f, _hullBox.extents.magnitude * 1.6f), 2.2f);
            TakeCamera();
            if (_plan != null && _plan.HasOutside)
            {
                AimShot(_spot, _stand.transform.position + (_hullBox.center - _restPos), 0f);
            }
            else
            {
                GoInside(0f); // #3258: no spot sees the descent — the cover opens on the cockpit
            }

            ClientAudio.Instance?.Cue("engine_thrust", 0.7f);
            SetStage(Stage.Touchdown);
            return true;
        }

        private void PrepareShipFx(LandedShipModel model)
        {
            _exhausts = ShipMeshBuilder.ExhaustPoints(Game.Content, model.Cells, Vector3.zero, model.Shapes);
            _dust = ShipCinematicFx.GroundColor(Game, CellBelow(model));
            if (_light != 0)
            {
                FxLights.Remove(_light);
            }

            _light = FxLights.Attach(_stand.transform, _hullBox.center - _restPos + Vector3.down * (_hullBox.extents.y + 1.5f),
                new Color(1f, 0.62f, 0.3f), 0f, 18f, flicker: true);
        }

        private void UpdateTouchdown(float dt)
        {
            if (_stand == null)
            {
                FinishTouchdown();
                return;
            }

            if (!_impact)
            {
                HideRealHatch(true); // #3159: a door list that came in meanwhile built the real doors afresh
            }

            if (SkipRequested() && _stageTime < DescendSeconds + SettleSeconds)
            {
                _stageTime = DescendSeconds + SettleSeconds; // straight to the glide home, the ship down on its pad
            }

            float t = Mathf.Clamp01(_stageTime / DescendSeconds);
            var pose = TransitionFlightPath.Touchdown(_stageTime, _drop);
            _stand.transform.SetPositionAndRotation(_restPos + new Vector3(pose.X, pose.Y, pose.Z), Quaternion.Euler(pose.RotX, 0f, pose.RotZ));
            DescentFx(t, pose.Y);
            Game.Views.LandingGear?.FollowTouchdown(_stand.transform, _stageTime, DescendSeconds); // #4796
            if (t >= 1f && !_impact)
            {
                Impact();
            }

            TouchdownShot();
            ShowPilot();
            if (AtEye)
            {
                FinishTouchdown();
            }
        }

        /// <summary>#3258: the touchdown's camera — outside while the plan (and the safety net) say a spot sees the stand-in,
        /// with the push-in as it settles; into the cockpit at the planned cut or the moment the view gets blocked; then home
        /// to the eyes: a glide where the way is clear, else a blink.</summary>
        private void TouchdownShot()
        {
            if (_mode == ShotMode.Outside && !_toEye)
            {
                var centre = _stand.transform.position + (_hullBox.center - _restPos);
                bool cut = _plan != null && _plan.OutsideTo < _plan.Duration && _stageTime >= _plan.OutsideTo;
                if (cut || OutsideBlocked(centre))
                {
                    GoInside(0f);
                }
                else
                {
                    float push = Mathf.Clamp01((_stageTime - DescendSeconds) / SettleSeconds);
                    MoveShot(Vector3.Lerp(_spot, Vector3.Lerp(_spot, centre, 0.25f), push), centre);
                }
            }

            if (_homing || _stageTime < DescendSeconds + SettleSeconds)
            {
                return;
            }

            _homing = true;
            bool glide = _mode == ShotMode.Outside ? EyeGlideClear() : _cabinGlide;
            if (glide)
            {
                BlendToEye(EyeSeconds);
            }
            else
            {
                Blink(FinishTouchdown);
            }
        }

        private void DescentFx(float t, float height)
        {
            float power = _impact ? Mathf.Clamp01(1f - (_stageTime - DescendSeconds) * 1.6f) : Mathf.Lerp(0.55f, 1f, t);
            var fallback = _hullBox.center - _restPos + Vector3.down * _hullBox.extents.y;
            ShipCinematicFx.EngineFire(_stand.transform, _exhausts, fallback, Vector3.down, power);
            FxLights.Set(_light, new Color(1f, 0.62f, 0.3f), 3.2f * power);
            var ground = new Vector3(_hullBox.center.x, _hullBox.min.y, _hullBox.center.z);
            float near = Mathf.Clamp01(1f - height / 14f);
            ShipCinematicFx.DustSwirl(ground, _hullBox.extents.magnitude + 2f, near * power, _dust);
            if (_impact)
            {
                ShipCinematicFx.Steam(_hullBox, Mathf.Clamp01(1.4f - (_stageTime - DescendSeconds)));
            }

            FxCamera.Hold(EngineTremble.Level(power, height, 14f)); // up to the thump, and out with the engines
        }

        private void Impact()
        {
            _impact = true;
            // #3159: the stand-in stands exactly at rest now — the real doors take over from its copies (so the glide into the
            // cabin passes the real inner doors, not a gap where they were).
            HideRealHatch(false);
            ShipCinematicFx.DestroyWithMeshes(_standDoor);
            _standDoor = null;
            var ground = new Vector3(_hullBox.center.x, _hullBox.min.y, _hullBox.center.z);
            ShipCinematicFx.DustBurst(ground, _hullBox.extents.magnitude + 1f, _dust);
            FxCamera.AddTrauma(0.32f);
            PadRumble.Landing(true);
            ClientAudio.Instance?.Cue("ship_touchdown", 0.95f);
            Game.Views.LandingGear?.Touched();
        }

        private void FinishTouchdown()
        {
            EndCinematic();
            SetStage(Stage.Idle);
        }

        /// <summary>Drops the stand-in and the engine light and shows the real hull again.</summary>
        private void EndShipCinematic()
        {
            if (_light != 0)
            {
                FxLights.Remove(_light);
                _light = 0;
            }

            if (_stand != null)
            {
                if (_hiddenHull != null)
                {
                    ShipCinematicFx.DestroyWithMeshes(_standDoor); // its door copies' meshes are the stand-in's only own ones
                    Destroy(_stand); // a stand-in shares the parked hull's meshes — they stay
                }
                else
                {
                    ShipCinematicFx.DestroyWithMeshes(_stand); // an adopted hull owns its meshes (its doors' copies too)
                }
            }

            ShipCinematicFx.SetRenderersEnabled(_hiddenHull, true);
            HideRealHatch(false);
            _hullBox = default; // #3159: the next cinematic measures its own — no later restore reaches into this one's box
            _stand = null;
            _standDoor = null;
            _hiddenHull = null;
        }

        /// <summary>#3159: the box the parked ship's doors stand in — its hull box, a little wider (a door sits in the outer wall).</summary>
        private Bounds DoorBox()
        {
            var box = _hullBox;
            box.Expand(1.5f);
            return box;
        }

        /// <summary>#3159: the parked ship's real doors (<see cref="DoorView"/> entities, not part of the hull) stay out of a shot
        /// that flies the ship — they would stand alone on the pad while the stand-in comes down or the hull rises.</summary>
        private void HideRealHatch(bool hidden)
        {
            if (_hullBox.size.sqrMagnitude < 0.01f)
            {
                return;
            }

            Game?.Views.Doors?.SetDoorsHiddenWithin(DoorBox(), hidden);
        }

        /// <summary>The world cell just under the middle of a parked hull (the hull box is meshed at its model's origin).</summary>
        private Vector3i CellBelow(LandedShipModel model)
        {
            var local = _hullBox.center - _restPos;
            int bottom = Mathf.FloorToInt(_hullBox.min.y - _restPos.y);
            return new Vector3i(model.Origin.X + Mathf.FloorToInt(local.x), model.Origin.Y + bottom - 1, model.Origin.Z + Mathf.FloorToInt(local.z));
        }

        private LandedShipModel OwnLandedShip()
        {
            foreach (var m in Game.LandedShips.Values)
            {
                if (m.OwnerId == Game.LocalPlayerId)
                {
                    return m;
                }
            }

            return null;
        }
    }
}
