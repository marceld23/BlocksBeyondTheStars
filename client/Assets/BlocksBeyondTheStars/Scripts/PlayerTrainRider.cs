// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The moving frame of a monorail train (#2113): parenting the body to the wagon (<see cref="UpdateTrainFrame"/>), the
    /// seat (<see cref="HoldTrainSeat"/>), boarding with E (<see cref="TrainInteract"/>), walk-on boarding
    /// (<see cref="StepAboardTrain"/>), crossing to the neighbouring wagon and the framed move report
    /// (<see cref="TrySendFramedMove"/>). A sibling component of <see cref="PlayerController"/>, added in its <c>Awake</c>
    /// on the player's GameObject; it reads the controller's wiring (<c>Player.Game</c>, <c>Player.Avatar</c>) on every
    /// use, because <see cref="WorldRig"/> assigns those only after the component exists.
    /// </summary>
    public sealed class PlayerTrainRider : MonoBehaviour
    {
        /// <summary>The player this component carries (set by <see cref="PlayerController"/> in its <c>Awake</c>).</summary>
        public PlayerController Player;

        // ---------------------------------------------------------------------------------------------------------
        // #2113: the moving frame — riding a monorail train
        // ---------------------------------------------------------------------------------------------------------

        private Transform _trainFrame;
        private string _trainFrameId = string.Empty;
        private TrainView _trainView;
        private const float TrainBoardReach = 2.6f;

        /// <summary>#4756: the parent the body has on foot (the game rig's root). A ride puts it back there: a body left at
        /// the scene root outlived the world and stood in the next one.</summary>
        private Transform _home;

        private void Awake() => _home = transform.parent; // the rig parents the body before it adds the controller

        /// <summary>The wagon the body is parented to while aboard, null on foot.</summary>
        internal Transform Frame => _trainFrame;

        /// <summary>The scene's train view, once a train lookup has found it (null before).</summary>
        internal TrainView View => _trainView;

        /// <summary>Keeps the body parented to the wagon named by the server (<see cref="GameBootstrap.InTrain"/>): the first
        /// time a frame appears the body is brought into the wagon's box and parented to it; when the server takes the
        /// frame away the body is released. Returns true while aboard.</summary>
        internal bool UpdateTrainFrame()
        {
            string frame = Player.Game != null ? Player.Game.InTrain : string.Empty;
            if (_leavingFrame.Length > 0)
            {
                if (frame == _leavingFrame)
                {
                    // #2129: we walked off on our side; until the server confirms, the frame it still names must not
                    // pull us back into the wagon.
                    if (_trainFrame != null)
                    {
                        LeaveTrainFrame();
                    }

                    return false;
                }

                _leavingFrame = string.Empty;
            }

            if (string.IsNullOrEmpty(frame))
            {
                if (_trainFrame != null)
                {
                    LeaveTrainFrame();
                }

                return false;
            }

            if (_trainView == null)
            {
                _trainView = Object.FindAnyObjectByType<TrainView>();
            }

            if (_trainView == null || !_trainView.TryGetWagon(frame, out var wagon))
            {
                return _trainFrame != null; // the list has not caught up: keep riding the last known wagon
            }

            if (_trainFrame != wagon || _trainFrameId != frame)
            {
                _trainFrame = wagon;
                _trainFrameId = frame;
                Player.ForgetSeat();
                transform.SetParent(wagon, true);
                Player.Avatar?.RideIn(wagon); // #4466: the walk is measured in the wagon — its speed is not ours
                var local = wagon.InverseTransformPoint(transform.position);
                var clamped = ClampInFrame(new Vector3f(local.x, local.y, local.z));
                bool wasEnabled = Player.Body.enabled;
                Player.Body.enabled = false;
                transform.position = wagon.TransformPoint(new Vector3(clamped.X, clamped.Y + 0.05f, clamped.Z));
                Player.Body.enabled = wasEnabled;
                Player.VerticalVelocity = 0f;
                _hasLastWagonPos = false; // #3459: a new wagon (or a new ride) measures its speed afresh
                _wagonVelocity = Vector3.zero;
                _exitRequestedAt = -10f;
            }

            if (Player.Game.TrainSeat < 0 && !Player.Body.enabled)
            {
                StandUpIntoAisle(); // #3472: stood up from a seat — into the aisle, then the controller
                Player.Body.enabled = true;
                Player.Avatar?.SetSeated(false);
            }

            TrackWagonVelocity();
            return true;
        }

        // ---------------------------------------------------------------------------------------------------------
        // #3458/#3459: leaving — no settle freeze, out through the door of a halted train, jumping off a moving one
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>The wagon's world velocity, from its own motion between frames (curves included), smoothed.</summary>
        private Vector3 _wagonVelocity;
        private Vector3 _lastWagonPos;
        private float _lastWagonTime;
        private bool _hasLastWagonPos;

        /// <summary>A gap between two samples longer than this (a menu, the cab panel, a cutscene skipped the frame update)
        /// starts the measurement over instead of dividing a long way by one frame.</summary>
        private const float WagonSampleGapSeconds = 0.25f;

        /// <summary>When we last asked the server to let us off (F, the door push): until it answers, no framed pose is sent —
        /// a wagon-local report arriving after the set-down would be read as a world position.</summary>
        private float _exitRequestedAt = -10f;
        private const float ExitRequestHoldSeconds = 1.5f;

        /// <summary>A wagon jump this fast between two frames is a re-placement (a seam shift, a resync), not motion.</summary>
        private const float WagonVelocityGlitch = 60f;

        /// <summary>We left the frame on our side (a walk-off or a jump-off), and where — the server's set-down is compared
        /// against it (<see cref="ConsumeExitSnap"/>).</summary>
        private bool _walkedOff;
        private Vector3 _walkedOffAt;
        private float _walkedOffSpeed;

        /// <summary>How long the rider has pressed into the door of a halted train, and when the exit was last asked for.</summary>
        private float _doorPushHeld;
        private float _doorPushLastX;

        private void TrackWagonVelocity()
        {
            if (_trainFrame == null)
            {
                _hasLastWagonPos = false;
                return;
            }

            var pos = _trainFrame.position;
            float now = Time.time;
            float dt = now - _lastWagonTime;
            if (_hasLastWagonPos && dt > 1e-4f && dt <= WagonSampleGapSeconds)
            {
                var v = (pos - _lastWagonPos) / dt;
                if (v.magnitude < WagonVelocityGlitch)
                {
                    _wagonVelocity = Vector3.Lerp(_wagonVelocity, v, 1f - Mathf.Exp(-10f * dt));
                }
            }

            _lastWagonPos = pos;
            _lastWagonTime = now;
            _hasLastWagonPos = true;
        }

        /// <summary>Asks the server to let us off (it finds a standing spot outside the door, #3458) and holds the framed pose
        /// reports until it answers.</summary>
        internal void RequestExit()
        {
            if (Player.Game == null || Player.Game.Network == null)
            {
                return;
            }

            _exitRequestedAt = Time.time;
            Player.Game.Network.SendExitTrain();
        }

        private bool ExitRequested => Time.time - _exitRequestedAt < ExitRequestHoldSeconds;

        /// <summary>Whether the ridden train runs (not halted, the wagon moving) — leaving it is a jump.</summary>
        private bool TrainMoving()
        {
            var train = Player.Game != null ? Player.Game.RiddenTrain : null;
            var v = _wagonVelocity;
            return train != null && !train.Halted && new Vector2(v.x, v.z).magnitude >= TrainExitRules.MinJumpSpeed;
        }

        /// <summary>Steps off on our side: report the spot in the frame (the server sets us down where we stepped off), stop
        /// riding at once and — off a moving train — keep half its speed plus a hop (#3459).</summary>
        private void WalkOff(Vector3f local, float yaw, float pitch)
        {
            bool moving = TrainMoving();
            var v = _wagonVelocity;
            Player.Game.Network.SendFramedMove(Player.Game.InTrain, local, yaw, pitch);
            _leavingFrame = Player.Game.InTrain;
            LeaveTrainFrame();
            _hasLastWagonPos = false;
            _walkedOff = true;
            _walkedOffAt = transform.position;
            _walkedOffSpeed = moving ? new Vector2(v.x, v.z).magnitude : 0f;
            if (moving)
            {
                var push = TrainExitRules.JumpPush(new Vector3f(v.x, v.y, v.z));
                Player.ApplyKnock(new Vector3(push.X, push.Y, push.Z));
            }
        }

        /// <summary>#3459: F on a moving train jumps off out of the door on our side (the other if a tunnel wall blocks it):
        /// the body steps just outside the door and walks off from there. False when the train stands or both doors are
        /// blocked — the caller sends the plain exit then (the server finds a standing spot).</summary>
        internal bool TryJumpOffMoving(float yaw, float pitch)
        {
            if (_trainFrame == null || Player.Game == null || Player.Game.Network == null || Player.Game.TrainSeat >= 0 || !TrainMoving()
                || Chasing())
            {
                return false; // #4507: a chaser lets go with the plain exit (the server sets them down)
            }

            var local = _trainFrame.InverseTransformPoint(transform.position);
            float side = local.x >= 0f ? 1f : -1f;
            float outward = RailRules.RiderHalfWidthOf(FrameItem()) + RailRules.LeaveMargin + 0.3f;
            float z = Mathf.Clamp(local.z, -TrainExitRules.DoorHalf + 0.2f, TrainExitRules.DoorHalf - 0.2f);
            foreach (float s in new[] { side, -side })
            {
                var l = new Vector3(s * outward, Mathf.Max(0.05f, local.y), z);
                var world = _trainFrame.TransformPoint(l);
                if (!BodyFitsAt(world))
                {
                    continue;
                }

                Player.Body.enabled = false;
                transform.position = world;
                Player.Body.enabled = true;
                WalkOff(new Vector3f(l.x, l.y, l.z), yaw, pitch);
                return true;
            }

            return false;
        }

        /// <summary>Whether the body's capsule fits at a spot (nothing but triggers there).</summary>
        private bool BodyFitsAt(Vector3 feet)
        {
            float r = Player.Body.radius * 0.9f;
            var bottom = feet + (Vector3.up * (r + 0.05f));
            var top = feet + (Vector3.up * Mathf.Max(r + 0.05f, Player.Body.height - r - 0.05f));
            return !Physics.CheckCapsule(bottom, top, r, PlayerController.WorldRayMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>#3458: a standing rider pressing outward into the door opening of a halted train for a moment leaves —
        /// the server sets them down on a real standing spot (a platform step included). Call once per frame while aboard.</summary>
        internal void StepDoorExit()
        {
            if (_trainFrame == null || Player.Game == null || Player.Game.Network == null || Player.Game.TrainSeat >= 0 || Chasing())
            {
                _doorPushHeld = 0f;
                return;
            }

            var dir = (transform.right * InputMap.MoveX()) + (transform.forward * InputMap.MoveY());
            var ld = _trainFrame.InverseTransformDirection(dir);
            var local = _trainFrame.InverseTransformPoint(transform.position);
            bool pressing = TrainExitRules.PressingIntoDoor(new Vector3f(local.x, local.y, local.z), ld.x, ld.z);
            var train = Player.Game.RiddenTrain;
            bool halted = train != null && train.Halted;
            // Only a body that is stuck counts: one walking freely out of the door is simply walking off (TrySendFramedMove).
            float absX = Mathf.Abs(local.x);
            bool stalled = TrainExitRules.Stalled(_doorPushLastX, absX, Time.deltaTime);
            _doorPushLastX = absX;
            _doorPushHeld = TrainExitRules.StepDoorPush(_doorPushHeld, pressing && stalled, halted, Time.deltaTime);
            if (TrainExitRules.DoorPushDone(_doorPushHeld) && !ExitRequested)
            {
                _doorPushHeld = 0f;
                RequestExit();
            }
        }

        /// <summary>#3458: whether the body must move to the server's set-down point — an F set-down always (plainly, no
        /// settle freeze); a walk-off only when the server's point is far from where we stepped off. Clears the walk-off.</summary>
        internal bool ConsumeExitSnap(Vector3 target)
        {
            bool walked = _walkedOff;
            _walkedOff = false;
            int circ = Player.Game != null ? Player.Game.Circumference : 0;
            return TrainExitRules.SnapToServer(walked, new Vector3f(_walkedOffAt.x, _walkedOffAt.y, _walkedOffAt.z),
                new Vector3f(target.x, target.y, target.z), circ, TrainExitRules.WalkOffTolerance(_walkedOffSpeed));
        }

        private void LeaveTrainFrame()
        {
            transform.SetParent(_home, true);
            Player.Avatar?.RideIn(null); // #4466: on foot again — the walk is measured in the world
            _trainFrame = null;
            _trainFrameId = string.Empty;
            ForgetHeldSeat();
            Player.LeaveBerthView();
            Player.Body.enabled = true;
            Player.Avatar?.SetSeated(false);
            Player.ApplyCameraMode();
        }

        /// <summary>The seat the body is parked on (frame + seat index), so sitting down turns it only once and standing up
        /// knows where the aisle beside it is (#3472).</summary>
        private string _heldSeatKey = string.Empty;
        private Vector3f _heldSeat;
        private bool _seatHeld;
        private bool _heldBerth;

        /// <summary>A seated rider is parked on the seat of the wagon, controller off (the seat is the frame's fixed point).
        /// The first frame on a seat turns the body the way the seat faces (#3471: across the aisle; #3473: a berth from its
        /// head toward its foot) — the look is free afterwards. Returns true on that first frame; <paramref name="berth"/> says
        /// whether the seat is a sleeper's berth (lying down).</summary>
        internal bool HoldTrainSeat(out bool berth)
        {
            berth = false;
            if (_trainFrame == null || !RailRules.TryParseFrame(Player.Game.InTrain, out _, out int wagonIndex))
            {
                return false;
            }

            var train = Player.Game.RiddenTrain;
            string item = train != null && train.Wagons != null && wagonIndex < train.Wagons.Length ? train.Wagons[wagonIndex] : string.Empty;
            var seats = RailRules.SeatOffsets(item);
            if (Player.Game.TrainSeat >= seats.Count)
            {
                return false;
            }

            var seat = seats[Player.Game.TrainSeat];
            berth = RailWagonLayout.IsBerthWagon(item);
            Player.Body.enabled = false;
            Player.VerticalVelocity = 0f;
            transform.position = _trainFrame.TransformPoint(new Vector3(seat.X, seat.Y, seat.Z));
            Player.Avatar?.SetSeated(!berth);
            string key = Player.Game.InTrain + "#" + Player.Game.TrainSeat;
            _seatHeld = true;
            _heldSeat = seat;
            _heldBerth = berth;
            if (key == _heldSeatKey)
            {
                return false;
            }

            _heldSeatKey = key;
            float facing = RailWagonLayout.SeatFacing(item, seat);
            var dir = _trainFrame.TransformDirection(new Vector3(Mathf.Sin(facing), 0f, Mathf.Cos(facing)));
            transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
            return true;
        }

        /// <summary>#3473: the pillow view's eye of the berth the rider lies in (world), false when not lying in one.</summary>
        internal bool BerthEyeWorld(out Vector3 eye)
        {
            eye = default;
            if (_trainFrame == null || !_seatHeld || !_heldBerth)
            {
                return false;
            }

            var e = RailWagonLayout.BerthEye(_heldSeat);
            eye = _trainFrame.TransformPoint(new Vector3(e.X, e.Y, e.Z));
            return true;
        }

        /// <summary>#3472: up from a seat — the body goes into the aisle beside it before the controller comes back on. The
        /// seat's own spot lies on its bench or berth cell, where the floor below has no face to stand on: a controller enabled
        /// there fell through the moving train.</summary>
        private void StandUpIntoAisle()
        {
            if (_seatHeld && _trainFrame != null)
            {
                var aisle = RailWagonLayout.StandUpPoint(_heldSeat);
                transform.position = _trainFrame.TransformPoint(new Vector3(aisle.X, aisle.Y + 0.05f, aisle.Z));
            }

            ForgetHeldSeat();
            Player.LeaveBerthView();
        }

        private void ForgetHeldSeat()
        {
            _seatHeld = false;
            _heldBerth = false;
            _heldSeatKey = string.Empty;
        }

        /// <summary>#3474: whether a seat of this wagon is in reach (the HUD's "sit down" prompt aboard).</summary>
        internal bool SeatInReach() => NearestSeat(out _, out _) >= 0;

        /// <summary>The nearest seat of the rider's wagon within reach (−1 for none, and none in the cab), with its train and wagon.</summary>
        private int NearestSeat(out string trainId, out int wagonIndex)
        {
            if (_trainFrame == null || !RailRules.TryParseFrame(Player.Game.InTrain, out trainId, out wagonIndex))
            {
                trainId = string.Empty;
                wagonIndex = -1;
                return -1;
            }

            var train = Player.Game.RiddenTrain;
            string item = train != null && train.Wagons != null && wagonIndex < train.Wagons.Length ? train.Wagons[wagonIndex] : string.Empty;
            if (item == RailRules.CabItemKey)
            {
                return -1;
            }

            var seats = RailRules.SeatOffsets(item);
            var local = _trainFrame.InverseTransformPoint(transform.position);
            int best = -1;
            float bestD = 1.3f;
            for (int i = 0; i < seats.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(local.x, local.z), new Vector2(seats[i].X, seats[i].Z));
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>E aboard: in the cab the panel opens; beside a seat you sit down. Returns true when it did something.</summary>
        internal bool TrainInteract()
        {
            if (_trainFrame == null || !RailRules.TryParseFrame(Player.Game.InTrain, out string trainId, out int wagonIndex))
            {
                return false;
            }

            int best = NearestSeat(out _, out _);
            if (best >= 0)
            {
                Player.Game.Network?.SendEnterTrain(trainId, wagonIndex, best);
                return true;
            }

            if (wagonIndex == 0 && Player.Game.RiddenTrain?.Kind != GuardianTrainRules.TrainKind) // #4505: no cab panel to steal
            {
                Player.Game?.Context.Panel<TrainCabUi>()?.Open(trainId);
                return true;
            }

            return false;
        }

        /// <summary>On foot: E beside a wagon boards it (your own train or an ally's — the server decides).</summary>
        internal bool TryBoardNearbyTrain()
        {
            // #3474: aboard, E is not a boarding — it re-boarded the own wagon and swallowed the talk to a passenger.
            if (_trainFrame != null || Player.Game?.Network == null || Player.Game.Trains == null || Player.Game.Trains.Length == 0)
            {
                return false;
            }

            if (_trainView == null)
            {
                _trainView = Object.FindAnyObjectByType<TrainView>();
            }

            if (_trainView == null)
            {
                return false;
            }

            var t = _trainView.NearestWagon(transform.position, out int wagon, out float dist);
            if (t == null || dist > TrainBoardReach)
            {
                return false;
            }

            Player.Game.Network.SendEnterTrain(t.Id, wagon, -1);
            return true;
        }

        /// <summary>The wagon box (a frame id) the feet were in last frame, empty for none — the edge trigger of
        /// <see cref="StepAboardTrain"/>.</summary>
        private string _wagonBox = string.Empty;

        /// <summary>#2129: the frame we walked off on our side, until the server's confirmation clears it.</summary>
        private string _leavingFrame = string.Empty;

        /// <summary>#2129: the neighbouring wagon we asked the server to move our frame to, and when.</summary>
        private string _crossingTo = string.Empty;
        private float _crossingSentAt;

        /// <summary>#2129: stepping into a wagon — through a door, the open end, or a jump onto a moving train — boards it,
        /// no E needed; before, the floor simply slid away under a player who was never a rider. Edge-triggered per wagon:
        /// one request per entry into a wagon's box, so a refused one (someone else's train) is not repeated every frame,
        /// and a rider set down beside the train or walking out at a stop has left the box before the next entry counts.</summary>
        internal void StepAboardTrain()
        {
            if (_trainFrame != null || !string.IsNullOrEmpty(Player.Game?.InTrain))
            {
                _wagonBox = Player.Game?.InTrain ?? string.Empty; // aboard: leaving this wagon's box re-arms the trigger
                return;
            }

            if (Player.Game?.Network == null || Player.Game.Trains == null || Player.Game.Trains.Length == 0)
            {
                _wagonBox = string.Empty;
                return;
            }

            if (_trainView == null)
            {
                _trainView = Object.FindAnyObjectByType<TrainView>();
            }

            int wagon = 0;
            var t = _trainView != null ? _trainView.WagonAt(transform.position, out wagon) : null;
            string box = t == null ? string.Empty : RailRules.FrameId(t.Id, wagon);
            if (box.Length > 0 && box != _wagonBox)
            {
                Player.Game.Network.SendEnterTrain(t.Id, wagon, -1);
            }

            _wagonBox = box;
        }

        /// <summary>#2129: the rider has left their wagon's box through an open end. Still inside the train — in the next
        /// wagon, or in the gap between two coupled wagons — the server is asked to move the frame to the wagon the feet
        /// are in (re-sent at most twice a second) and the caller keeps its reports inside the old wagon; true. Outside the
        /// train: false.</summary>
        private bool CrossToNeighbourWagon()
        {
            if (_trainView == null || !RailRules.TryParseFrame(Player.Game.InTrain, out string trainId, out int current))
            {
                return false;
            }

            var t = _trainView.WagonAt(transform.position, out int wagon);
            if (t == null || t.Id != trainId || wagon == current)
            {
                // Not inside another wagon of this train: in the gap between two wagons we hold, beyond the train we leave.
                var gap = _trainView.WagonAt(transform.position, out _, RailRules.WagonGap);
                return gap != null && gap.Id == trainId;
            }

            string frame = RailRules.FrameId(trainId, wagon);
            if (frame != _crossingTo || Time.time - _crossingSentAt > 0.5f)
            {
                _crossingTo = frame;
                _crossingSentAt = Time.time;
                Player.Game.Network.SendEnterTrain(trainId, wagon, -1);
            }

            return true;
        }

        /// <summary>#2113: the position report while aboard — the wagon-local pose in the train's frame, the crossing into
        /// the neighbouring wagon (#2129) and the walk-off. Returns true when it sent the report (the caller sends nothing
        /// else this time), false when the body is not riding a wagon the server names.</summary>
        internal bool TrySendFramedMove(float yaw, float pitch)
        {
            if (_trainFrame != null && !string.IsNullOrEmpty(Player.Game.InTrain))
            {
                if (ExitRequested)
                {
                    return true; // #3458: the server is setting us down — no wagon-local pose may arrive after that
                }

                // #2113: aboard — the pose is the wagon-local offset in the train's frame. Out of the box = we walked off.
                var local = _trainFrame.InverseTransformPoint(transform.position);
                var l = new Vector3f(local.x, local.y, local.z);
                if (Chasing())
                {
                    SendChaseMove(l, yaw, pitch); // #4507: flying beside the Guardian train, held in its chase box
                    return true;
                }

                if (RailRules.OutsideWagon(l, FrameItem()))
                {
                    // #2129: through the open end into the next wagon of the same train is not leaving — the frame moves
                    // there. Meanwhile the report stays inside the old wagon's box (the raw spot out here would read as
                    // walking off), and keeps flowing: the server drops a client silent for 90 s (#964).
                    if (CrossToNeighbourWagon())
                    {
                        Player.Game.Network.SendFramedMove(Player.Game.InTrain, RailRules.ClampLocal(l, FrameItem()), yaw, pitch);
                        return true;
                    }

                    // Walked off: report the spot in the frame, so the server sets us down where we stepped off (an
                    // ExitTrain would put us beside the wagon instead), and stop riding on our side at once — off a
                    // moving train with its momentum (#3459).
                    WalkOff(l, yaw, pitch);
                    return true;
                }

                Player.Game.Network.SendFramedMove(Player.Game.InTrain, l, yaw, pitch);
                return true;
            }

            return false;
        }

        // ---------------------------------------------------------------------------------------------------------
        // #4507: chasing the Guardian train — free jetpack flight beside its head, held in the chase box
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>The wagon item the frame names (empty when unknown): a Guardian wagon is wider than a passenger wagon.</summary>
        private string FrameItem()
        {
            var train = Player.Game != null ? Player.Game.RiddenTrain : null;
            if (train?.Wagons == null || !RailRules.TryParseFrame(Player.Game.InTrain, out _, out int index)
                || index < 0 || index >= train.Wagons.Length)
            {
                return string.Empty;
            }

            return train.Wagons[index];
        }

        /// <summary>#4507: whether the local player chases the ridden train (the server lists them in its chasers).</summary>
        internal bool Chasing()
        {
            var train = Player.Game != null ? Player.Game.RiddenTrain : null;
            return train?.Chasers != null && !string.IsNullOrEmpty(Player.Game.LocalPlayerId)
                && System.Array.IndexOf(train.Chasers, Player.Game.LocalPlayerId) >= 0;
        }

        /// <summary>A frame point clamped where the rider may be: a chaser into the chase box around the train, everybody
        /// else into their wagon.</summary>
        private Vector3f ClampInFrame(Vector3f local)
        {
            if (Chasing())
            {
                var train = Player.Game.RiddenTrain;
                return GuardianTrainRules.ClampChase(local, RailRules.TrainSpan(train.Wagons?.Length ?? 0));
            }

            return RailRules.ClampLocal(local, FrameItem());
        }

        /// <summary>#4507: a chaser's report — the body is kept in the chase box (it never falls behind or walks off) and the
        /// clamped point goes to the server, which clamps it the same way.</summary>
        private void SendChaseMove(Vector3f local, float yaw, float pitch)
        {
            var c = ClampInFrame(local);
            if ((new Vector3(c.X, c.Y, c.Z) - new Vector3(local.X, local.Y, local.Z)).sqrMagnitude > 0.0001f)
            {
                bool wasEnabled = Player.Body.enabled;
                Player.Body.enabled = false;
                transform.position = _trainFrame.TransformPoint(new Vector3(c.X, c.Y, c.Z));
                Player.Body.enabled = wasEnabled;
                if (Mathf.Abs(c.Y - local.Y) > 0.01f)
                {
                    Player.VerticalVelocity = 0f; // held at the box's floor or ceiling: no fall speed builds up
                }
            }

            Player.Game.Network.SendFramedMove(Player.Game.InTrain, c, yaw, pitch);
        }
    }
}
