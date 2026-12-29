// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The struts and the ramp of the parked ships (#4796), from <see cref="LandedShipModel.GearLegs"/> and its neighbours. Every ship
    /// has one object of its own here, beside the hull and never under it: the hull's children are measured, copied and thrown away
    /// by others. A ship that is there already stands on its gear; a landing film brings it out (<see cref="FollowTouchdown(Transform, float, float)"/>);
    /// a hull that lifts off draws it in. The movement is <see cref="LandingGearPose"/>.
    /// </summary>
    public sealed partial class LandingGearView : MonoBehaviour
    {
        /// <summary>What a cell of the ramp is to somebody who walks on it: firm, and metal underfoot.</summary>
        private const string RampKey = "ship_ramp";

        private const int FilmFrames = 2; // a film that said nothing for longer is over

        private enum Stage : byte
        {
            Standing,

            /// <summary>The own ship is still in the air above its place.</summary>
            Waiting,

            /// <summary>On the flying stand-in of a landing film.</summary>
            Filming,

            /// <summary>Just touched down: the legs give, the ramp comes.</summary>
            Settling,
        }

        private sealed class Gear
        {
            public LandedShipModel Model;
            public LandingGearPlan Plan;
            public GameObject Hull;     // the parked hull; it lives on as long as its lift-off flies it
            public GameObject Root;
            public GameObject Walk;     // the colliders of the ramp
            public readonly List<Strut> Struts = new List<Strut>();
            public readonly List<Ramp> Ramps = new List<Ramp>();
            public readonly List<Transform> Ladders = new List<Transform>();
            public Stage Stage;
            public bool Landed;         // a film brought it down: it does not wait in the air again
            public int FilmedAt;        // the last frame of its film
            public float Since;         // seconds since the touchdown, or since it left
            public float Legs, RampShare, Press; // as shown last: 0 in the hull … 1 out
            public bool Posed;          // false = nothing of it was shown since it was built
            public bool Gone;           // the ship left, the rest draws in
            public float LeftLegs, LeftRamp; // the shares it left with
        }

        public GameBootstrap Game;

        private readonly Dictionary<string, Gear> _parked = new Dictionary<string, Gear>();
        private readonly List<Gear> _leaving = new List<Gear>();
        private readonly List<string> _gone = new List<string>();
        private Detail _detail;
        private int _epoch;

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (Game.WorldEpoch != _epoch)
            {
                _epoch = Game.WorldEpoch;
                DropAll(); // another world: nothing of the old one draws in over there
            }

            var detail = DetailNow();
            if (detail != _detail)
            {
                _detail = detail;
                foreach (var gear in _parked.Values)
                {
                    Build(gear);
                }

                _leaving.ForEach(Drop);
                _leaving.Clear();
            }

            SyncShips();
            foreach (var gear in _parked.Values)
            {
                Tick(gear);
            }

            TickLeaving();
        }

        private void OnDestroy()
        {
            DropAll();
            _meshes.Release();
        }

        /// <summary>One frame of the landing film of the own ship: the struts come out in its last second.</summary>
        public void FollowTouchdown(Transform stand, float stageTime, float descendSeconds) => Follow(OwnGear(), stand, stageTime, descendSeconds);

        /// <summary>One frame of the landing of somebody else's ship, whose parked <paramref name="hull"/> is hidden meanwhile.</summary>
        public void FollowTouchdown(GameObject hull, Transform stand, float stageTime, float descendSeconds)
            => Follow(GearOf(hull), stand, stageTime, descendSeconds);

        /// <summary>The own ship stands.</summary>
        public void Touched() => Touch(OwnGear());

        /// <summary>Somebody else's ship stands.</summary>
        public void Touched(GameObject hull) => Touch(GearOf(hull));

        /// <summary>What a ramp or a ladder is to the player's feet at a world cell: "ladder", the ramp's key, or null for neither. The
        /// cell under a ramp counts too, since the feet are half a block deep in the ramp's own.</summary>
        public string KeyAt(int x, int y, int z)
        {
            if (TryCell(x, y, z, out var gear, out _) || (TryCell(x, y + 1, z, out gear, out _) && !gear.Plan.IsLadder))
            {
                return gear.Plan.IsLadder ? "ladder" : RampKey;
            }

            return null;
        }

        /// <summary>The up-face of a ship's ladder at a world cell (2..5, away from the hull), or −1.</summary>
        public int LadderFaceAt(int x, int y, int z)
        {
            if (!TryCell(x, y, z, out var gear, out int yaw) || !gear.Plan.IsLadder)
            {
                return -1;
            }

            var (hx, hz) = ShapeCode.YawDirection(yaw);
            return ShapeCode.FaceFromDirection(-hx, 0, -hz);
        }

        /// <summary>The gear that stands in a world cell, also over the seam of a round world.</summary>
        private bool TryCell(int x, int y, int z, out Gear found, out int yaw)
        {
            foreach (var gear in _parked.Values)
            {
                var origin = gear.Model.Origin;
                if (Firm(gear) && gear.Plan.TryCell(WorldConstants.WrapDeltaX(x - origin.X, Game.Circumference), y - origin.Y, z - origin.Z, out yaw))
                {
                    found = gear;
                    return true;
                }
            }

            found = null;
            yaw = 0;
            return false;
        }

        /// <summary>The ship is down, so its ramp and its ladder hold somebody.</summary>
        private static bool Firm(Gear gear) => !gear.Gone && (gear.Stage == Stage.Standing || gear.Stage == Stage.Settling);

        /// <summary>Takes over the ships of this moment: new ones stand on their gear, changed ones get theirs again, and the gear of
        /// those that are gone draws in.</summary>
        private void SyncShips()
        {
            _gone.Clear();
            foreach (var kv in _parked)
            {
                if (!Game.LandedShips.ContainsKey(kv.Key))
                {
                    _gone.Add(kv.Key);
                }
            }

            foreach (string id in _gone)
            {
                Leave(_parked[id]);
                _parked.Remove(id);
            }

            foreach (var model in Game.LandedShips.Values)
            {
                if (!_parked.TryGetValue(model.StructureId, out var gear))
                {
                    gear = new Gear();
                    _parked.Add(model.StructureId, gear);
                }

                gear.Hull = Game.Views.LandedShips?.RootOf(model.StructureId);
                if (!ReferenceEquals(gear.Model, model))
                {
                    bool same = SameGear(gear.Model, model);
                    gear.Model = model;
                    if (!same)
                    {
                        gear.Plan = LandingGearPlan.Read(model.GearLegs, model.GearCells, model.GearLadder);
                        Build(gear);
                    }
                }
            }
        }

        /// <summary>Every message about a ship brings a new model; only another gear or another paint is worth building again.</summary>
        private static bool SameGear(LandedShipModel was, LandedShipModel now)
            => was != null && was.Hull == now.Hull && was.GearLadder == now.GearLadder
               && Same(was.GearLegs, now.GearLegs) && Same(was.GearCells, now.GearCells);

        private static bool Same(int[] a, int[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private void Tick(Gear gear)
        {
            bool inTheAir = !gear.Landed && gear.Model.OwnerId == Game.LocalPlayerId && Game.Views.Entry is { Route: AirRoute.AirToGround };
            switch (gear.Stage)
            {
                case Stage.Filming when Time.frameCount - gear.FilmedAt <= FilmFrames:
                    return;
                case Stage.Filming:
                    gear.Stage = Stage.Standing; // broken off before the touchdown
                    break;
                case Stage.Standing when inTheAir:
                    gear.Stage = Stage.Waiting;
                    break;
                case Stage.Waiting when !inTheAir:
                    gear.Stage = Stage.Standing;
                    break;
                case Stage.Settling:
                    gear.Since += Time.deltaTime;
                    if (gear.Since >= LandingGearPose.SettleSeconds)
                    {
                        gear.Stage = Stage.Standing;
                    }

                    break;
            }

            ShowParked(gear);
        }

        /// <summary>The gear of a ship that is down, or not yet to be seen, at the copy of its place nearest the player.</summary>
        private void ShowParked(Gear gear)
        {
            if (gear.Root == null)
            {
                return;
            }

            var origin = gear.Model.Origin;
            gear.Root.transform.SetPositionAndRotation(new Vector3(Game.SceneX(origin.X), origin.Y, Game.SceneZ(origin.Z)), Quaternion.identity);
            bool settling = gear.Stage == Stage.Settling;
            Pose(gear, 1f, settling ? LandingGearPose.RampOut(gear.Since) : 1f,
                settling ? LandingGearPose.Spring(gear.Since, !FxKit.CameraMotion) : 0f);
        }

        private void Follow(Gear gear, Transform stand, float stageTime, float descendSeconds)
        {
            if (gear == null || stand == null || (gear.Landed && stageTime >= descendSeconds))
            {
                return; // the film goes on a little after the touchdown
            }

            gear.Stage = Stage.Filming;
            gear.Landed = false;
            gear.FilmedAt = Time.frameCount;
            if (gear.Root != null)
            {
                gear.Root.transform.SetPositionAndRotation(stand.position, stand.rotation);
                Pose(gear, _detail == Detail.Box ? 1f : LandingGearPose.LegsOut(stageTime, descendSeconds), 0f, 0f);
            }
        }

        private void Touch(Gear gear)
        {
            if (gear == null || gear.Landed)
            {
                return;
            }

            gear.Landed = true;
            gear.Since = 0f;
            gear.Stage = _detail == Detail.Box ? Stage.Standing : Stage.Settling;
            ShowParked(gear);
        }

        /// <summary>The ship is gone: its gear draws in on the hull that lifts off, and nobody walks on it any more.</summary>
        private void Leave(Gear gear)
        {
            if (gear.Root == null || !gear.Posed || gear.Hull == null || gear.Stage == Stage.Waiting || _detail == Detail.Box)
            {
                Drop(gear);
                return;
            }

            gear.Since = 0f;
            gear.LeftLegs = gear.Legs;
            gear.LeftRamp = gear.RampShare;
            gear.Gone = true;
            gear.Walk.SetActive(false);
            _leaving.Add(gear);
        }

        private void TickLeaving()
        {
            for (int i = _leaving.Count - 1; i >= 0; i--)
            {
                var gear = _leaving[i];

                // The own hull is hidden until its lift-off film takes it, and a hull that nobody flies is destroyed (a logout, another
                // ship): legs without a ship would hang in the air.
                bool seen = gear.Hull != null && gear.Hull.GetComponentInChildren<Renderer>() is { enabled: true };
                gear.Since += seen ? Time.deltaTime : 0f;
                if (gear.Hull == null || gear.Since >= LandingGearPose.DrawInSeconds || Game.SpaceViewActive)
                {
                    Drop(gear);
                    _leaving.RemoveAt(i);
                    continue;
                }

                if (!seen)
                {
                    gear.Root.SetActive(false);
                    continue;
                }

                gear.Root.transform.SetPositionAndRotation(gear.Hull.transform.position, gear.Hull.transform.rotation);
                Pose(gear, gear.LeftLegs * LandingGearPose.LegsLeft(gear.Since), gear.LeftRamp * LandingGearPose.RampLeft(gear.Since), 0f);
            }
        }

        private Gear OwnGear()
        {
            foreach (var gear in _parked.Values)
            {
                if (gear.Model.OwnerId == Game.LocalPlayerId)
                {
                    return gear;
                }
            }

            return null;
        }

        private Gear GearOf(GameObject hull)
        {
            foreach (var gear in _parked.Values)
            {
                if (hull != null && gear.Hull == hull)
                {
                    return gear;
                }
            }

            return null;
        }

        private static void Drop(Gear gear)
        {
            if (gear.Root != null)
            {
                Destroy(gear.Root);
                gear.Root = null;
            }
        }

        private void DropAll()
        {
            foreach (var gear in _parked.Values)
            {
                Drop(gear);
            }

            foreach (var gear in _leaving)
            {
                Drop(gear);
            }

            _parked.Clear();
            _leaving.Clear();
            ReleasePaint();
        }
    }
}
