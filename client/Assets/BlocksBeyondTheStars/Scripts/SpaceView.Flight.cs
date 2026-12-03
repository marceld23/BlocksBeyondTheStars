// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Flying the ship: the launch and landing sequences, a transit's arrival (#1614), the re-entry and launch-cloud
    /// effects, the VEGA autopilot, cruise control, the flight camera and the resolution of the space waypoint (#597).
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>The launch and landing sequences: the landing is the cinematic descent (#3140, SpaceView.Descent.cs), the
        /// launch the climb out of the clouds or out of a station's hangar (#3141/#3142, SpaceView.Ascent.cs).</summary>
        private void UpdateSequence(bool rising)
        {
            if (!rising)
            {
                UpdateDescent();
                return;
            }

            UpdateAscent();
        }

        /// <summary>#1614: the arrival of a transit's warp in the destination's system. The ship holds, hands-off, until
        /// the warp has played, then reports it; the server lands the ship and the usual descent takes over.</summary>
        private void UpdateTransitArrival()
        {
            _seq += Time.deltaTime;
            if (!Game.SpaceAutomaticTransit)
            {
                _phase = Phase.Cruise; // the transit ended in flight (a refused landing) — the pilot takes over
                return;
            }

            if (_seq >= TransitWarpHold)
            {
                HoldForTransit();
            }
        }

        /// <summary>#1614: reports the played stage once, then waits for the server's next stage. Should no answer ever
        /// come (a lost packet), the pilot gets the controls back after <see cref="TransitFallback"/> instead of hanging.</summary>
        private void HoldForTransit()
        {
            if (!_transitLaunchDone)
            {
                _transitLaunchDone = true;
                _transitWait = 0f;
                Game.Network?.SendTransitLaunchDone();
            }

            _transitWait += Time.deltaTime;
            if (_transitWait > TransitFallback)
            {
                _phase = Phase.Cruise;
            }
        }

        /// <summary>#1614: whether the transit's next stage is the warp rather than the landing — its destination is not
        /// a body of this flight's system, or it has none ("Hyperjump to this system" ends in flight).</summary>
        private bool TransitWarpsNext()
        {
            if (!Game.SpaceAutomaticTransit)
            {
                return false;
            }

            if (_landDestBody == null)
            {
                return true;
            }

            foreach (var b in _landables)
            {
                if (b.Id == _landDestBody)
                {
                    return false;
                }
            }

            return true;
        }

        // VEGA autopilot (Mk2+ AI core): hands-off cruise toward the nearest station / landable body.
        private bool _autopilot;

        private void SetAutopilot(bool on)
        {
            if (_autopilot == on)
            {
                return;
            }

            _autopilot = on;
            Game.ShowMessage(Loc(on ? "ui.vega.autopilot.on" : "ui.vega.autopilot.off",
                on ? "Autopilot engaged" : "Autopilot disengaged"));
        }

        /// <summary>The autopilot's destination: the nearest space station, else the nearest landable body.
        /// Returns the point to fly at plus the squared arrival distance (just outside dock/land range).</summary>
        private bool TryAutopilotTarget(out Vector3 target, out float arriveSq)
        {
            // A waypoint the player set on the system chart (#597) outranks the default pick — that is
            // the whole point of setting one. Falls through to nearest-station/nearest-body without one.
            if (TryResolveSpaceWaypoint(out target, out arriveSq))
            {
                return true;
            }

            Vector3 pos = _ship != null ? _ship.transform.localPosition : Vector3.zero;
            target = Vector3.zero;
            arriveSq = 0f;
            float bestSq = float.MaxValue;

            var space = Game.Space;
            if (space != null)
            {
                foreach (var e in space.Entities)
                {
                    if (e.Kind != "SpaceStation")
                    {
                        continue;
                    }

                    var sp = new Vector3(e.X, e.Y, e.Z);
                    float sq = (sp - pos).sqrMagnitude;
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        // #1917: a station with a known hangar is flown to the point in front of its mouth; #3615: a giant
                        // wreck to the point in front of its hull.
                        StationFlightTarget(e, pos, out target, out arriveSq);
                    }
                }
            }

            if (bestSq == float.MaxValue)
            {
                foreach (var body in _landables)
                {
                    float sq = (body.Pos - pos).sqrMagnitude;
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        target = body.Pos;
                        float approach = body.Radius + KeepOutMargin + LandBand * 0.5f;
                        arriveSq = approach * approach;
                    }
                }
            }

            return bestSq != float.MaxValue;
        }

        private void UpdateCruise()
        {
            if (_ship == null)
            {
                return;
            }

            // Report our position so the server runs authoritative collisions against asteroids/entities and
            // the other players in this instance can see our ship. Sent BEFORE the menu/prompt early-outs
            // below: behind the star map, the pad chooser or the destruction prompt this is the client's only
            // payload, and the server drops sessions silent for 90 s (#964/#1008). After the ship was
            // destroyed the server has already removed us from the instance and ignores the intent — but
            // receiving it still stamps the heartbeat.
            _moveSendTimer -= Time.deltaTime;
            if (_moveSendTimer <= 0f)
            {
                _moveSendTimer = 0.08f; // ~12 Hz
                Game.Network?.SendShipMove(_ship.transform.localPosition, _yaw);
            }

            // #2724: whom K docks with and what the visit prompt says — kept current behind a menu too, so the docked line
            // and the Actions list never read a stale frame. E's share of it is decided below, beside the station and body.
            UpdateVisit(_ship.transform.localPosition);
            _interactGoesOver = false;
            _interactAsksPartner = false;

            // #2277: the target lock follows the instance every cruise frame (destroyed, gone, out of range, a new
            // attacker); its keys are read only while the helm takes input — not behind a menu, the chat or the pad map.
            UpdateTargetLock(Time.deltaTime, FlightInputAllowed && !_confirmLand);

            // Hold position while a menu is open (e.g. the Tab star map, used to hyperspace-jump to another
            // system), while the ship-destruction "Weiter" prompt is up, or while the player is typing (the
            // chat box, any focused field — #1858: "E" typed into the chat used to dock the ship), so flight
            // input doesn't fight the UI / swing the camera behind the modal. #2724: and while a visit to the docked
            // friend's ship is on its way behind the veil.
            if (!FlightInputAllowed || _visitWait >= 0f)
            {
                return;
            }

            // Landing opens a pad chooser (item 38): pick a free landing pad with a number key, Esc cancels.
            // No accidental drop to the surface — you choose where you touch down.
            if (_confirmLand)
            {
                // Esc — or pad B (#1043): the land map is stick-navigable, so the pad needs a back-out too.
                if (InputMap.Down(InputAction.UiCancel))
                {
                    Game.MarkMenuInputHandled(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
                    if (!CloseBasePadList()) // #3070: an open base's pad list closes first, back to the map
                    {
                        CancelLandChooser();
                    }

                    return;
                }

                var pads = Game.LandingPadsBody == _choosePadBody ? Game.LandingPads : null;
                if (pads == null)
                {
                    ShowPadLoading(); // #3151: the chooser is there at once, with a spinner, while the list comes
                }

                // #3151: a first approach makes the server search the body's pads first — ~10 s on a slow laptop (#3068),
                // which the old 5 s + 5 s gave up on. With the panel saying what happens, it waits up to 30 s in all.
                if (pads == null && Time.time - _padRequestAt > (_padRequestRetried ? 22f : 8f))
                {
                    // No reply — one silent re-request, then give control back instead of freezing
                    // the flight on "Reading landing pads…" forever (#956).
                    if (!_padRequestRetried)
                    {
                        _padRequestRetried = true;
                        _padRequestAt = Time.time;
                        Game.Network?.SendRequestLandingPads(_choosePadBody);
                    }
                    else
                    {
                        Game.ShowMessage(Loc("ui.space.pad_timeout", "No landing data from the server - please try again."));
                        CancelLandChooser();
                        return;
                    }
                }

                if (pads != null)
                {
                    // Show the planet map with the landing pads on it; the player clicks a free pad to touch down
                    // there. Number keys 1–9 mirror clicking, for keyboard players.
                    ShowLandMap(pads);
                    RefreshLandWeather(force: false); // #2176: the weather layer follows the server's snapshots
                    for (int i = 0; i < pads.Length && i < 9; i++)
                    {
                        // #999: key N selects the pad LABELLED N (Index + 1), not array slot N — today the
                        // server sends pads in index order so both agree, but any reordered/filtered list
                        // would silently land the ship on the wrong pad.
                        // #3070: base pads (Index -1, addressed by their cell) never take a number key.
                        var pad = System.Array.Find(pads, p => !p.Base && p.Index == i);
                        if (pad != null && _basePadListGo == null
                            && (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) && !pad.Occupied)
                        {
                            LandOnPad(pad.Index);
                            break;
                        }
                    }
                }

                return; // hold position while choosing
            }

            // L opens the pad chooser for the body you launched from (landing on a nearby body is E).
            if (InputMap.Down(InputAction.FlightPadChooser))
            {
                OpenPadChooser(Game.StarMap != null ? Game.StarMap.ActiveLocationId : string.Empty);
                return;
            }

            // M: the system chart (#597) — a clickable top-down map of this system to set a nav waypoint.
            // Opening it takes menu ownership, so the ship holds position until it closes (like Tab).
            if (Map != null && InputMap.Down(InputAction.FlightMap))
            {
                Map.Open();
                return;
            }

            // F: leave the helm and step inside the ship — walk around its interior while it floats here.
            // (From inside, the airlock starts an EVA — there is no direct cockpit→EVA any more.)
            if (InputMap.Down(InputAction.FlightEnterInterior))
            {
                _enteringInterior = true;
                Game.BeginWorldTransition(); // veil immediately — stepping inside has no descent to mask (B34)
                Game.Network?.SendEnterShip();
                return;
            }

            // P: VEGA autopilot (needs an AI Core Mk2 aboard) — flies toward the nearest station, else the
            // nearest landable body, and hands back control on arrival or any manual input.
            if (InputMap.Down(InputAction.FlightAutopilot))
            {
                if (_autopilot)
                {
                    SetAutopilot(false);
                }
                else if (Game.AiCoreTier >= 2)
                {
                    SetAutopilot(true);
                }
                else
                {
                    Game.ShowMessage(Loc("ui.vega.autopilot.none", "Autopilot requires an AI Core Mk2"));
                }
            }

            // #4155: the main drive failed (an incident) — no autopilot while it is down.
            bool driveDown = Game.IncidentEffects.ShipFault;
            if (driveDown && _autopilot)
            {
                SetAutopilot(false);
            }

            float fwd, strafe;
            if (_autopilot && TryAutopilotTarget(out var apTarget, out float apArriveSq))
            {
                // Manual input takes the helm back instantly.
                if (Mathf.Abs(InputMap.MoveY()) > 0.25f || Mathf.Abs(InputMap.MoveX()) > 0.25f)
                {
                    SetAutopilot(false);
                }
                else if ((apTarget - _ship.transform.localPosition).sqrMagnitude <= apArriveSq)
                {
                    SetAutopilot(false); // arrived — the E dock/land prompt takes over
                    StopFlightDrift();   // the autopilot parks the ship: no coasting on past the dock range
                }
                else
                {
                    // Steer the nose onto the target and cruise at full throttle.
                    Vector3 to = (apTarget - _ship.transform.localPosition).normalized;
                    float wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    float wantPitch = -Mathf.Asin(Mathf.Clamp(to.y, -1f, 1f)) * Mathf.Rad2Deg;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, wantYaw, 60f * Time.deltaTime);
                    _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(wantPitch, -80f, 80f), 45f * Time.deltaTime);
                }
            }

            if (_autopilot)
            {
                fwd = 1f;
                strafe = 0f;
            }
            else
            {
                _yaw += InputMap.LookX() * LookSpeed * _shipTurnMul;
                _pitch = Mathf.Clamp(_pitch - InputMap.LookY() * LookSpeed * _shipTurnMul, -80f, 80f);
                fwd = CaptureForward();
                strafe = InputMap.MoveXRaw(); // raw: the ship's own spool-up shapes the motion (SpaceView.Feel.cs)
            }

            if (driveDown)
            {
                // #4155: no thrust and no boost (it needs thrust) — the ship drifts: the thrust it had runs down as for a
                // let-go stick, and it may still turn.
                fwd = 0f;
                strafe = 0f;
            }

            ApplyHelmThrottle(fwd); // #3920: the flame, the engine sound and THR show this, never the raw stick (SpaceView.EngineFx.cs)
            UpdateManeuvers(fwd, strafe); // #3753/#3754: the barrel roll and the boost (SpaceView.Maneuvers.cs)

            // The ship has mass: the thrust builds up, a let-go stick coasts out, the hull leans into the turn. The
            // heading it FLIES on is the unrolled one.
            var rot = Quaternion.Euler(_pitch, _yaw, 0f);
            var move = FlightStep(rot, fwd, strafe);
            _ship.transform.localRotation = BankedRotation(rot);
            var pos = _ship.transform.localPosition + move;
            if (pos.magnitude > FlightClamp)
            {
                pos = pos.normalized * FlightClamp;
            }

            // Keep-out: never let the ship penetrate a body — push it back out to the sphere surface, so it
            // slides around the planet instead of flying in. This is the "auto-adjust the flight direction"
            // that stops you from getting too close / accidentally dropping onto the planet.
            foreach (var ob in _keepOut)
            {
                Vector3 d = pos - ob.Pos;
                float dist = d.magnitude;
                if (dist < ob.Radius && dist > 0.0001f)
                {
                    pos = ob.Pos + d / dist * ob.Radius;
                }
            }

            // Stations are solid too. A station whose voxel hull is here (#1917) blocks block by block — the ship
            // slides along the hull and can fly between its modules right up to the hangar mouth; one still drawn
            // as the placeholder model keeps its sphere shell (the board range is far larger than either).
            pos = ResolveStationHullMove(_ship.transform.localPosition, pos);
            var keepSpace = Game.Space;
            if (keepSpace != null)
            {
                foreach (var e in keepSpace.Entities)
                {
                    if (e.Kind != "SpaceStation" || _structs.ContainsKey(e.Id))
                    {
                        continue;
                    }

                    Vector3 sp = new Vector3(e.X, e.Y, e.Z);
                    Vector3 d = pos - sp;
                    float dist = d.magnitude;
                    float keep = StationKeepOut * Mathf.Max(1f, e.Scale); // bigger tiers have a bigger hull shell
                    if (dist < keep && dist > 0.0001f)
                    {
                        pos = sp + d / dist * keep;
                    }
                }
            }

            // #3420: rocks are solid as well — asteroids, wreckage fragments and the wreck. The ship stops at a rock's surface
            // and slides along it instead of drifting through; ramming one fast still costs shield/hull (the server decides).
            pos = ResolveRockMove(_ship.transform.localPosition, pos);

            SettleFlightVelocity(_ship.transform.localPosition, pos); // what a body, a hull or a rock blocked is gone
            _ship.transform.localPosition = pos;

            // System-scale flight: the nearest other body within approach range is the land target; press E
            // to land on it. With none in range, L returns you to the body you launched from.
            _landTargetId = null;
            _landTargetName = null;
            _landTargetSq = float.MaxValue;
            foreach (var body in _landables)
            {
                float approach = body.Radius + KeepOutMargin + LandBand; // just outside its keep-out shell
                float sq = (body.Pos - pos).sqrMagnitude;
                if (sq <= approach * approach && sq < _landTargetSq)
                {
                    _landTargetId = body.Id;
                    _landTargetName = body.Name;
                    _landTargetSq = sq;
                }
            }

            // Boarding: find the nearest station in range — measured to its hull (#1917); E boards it (the server
            // validates the range the same way).
            _nearStationId = null;
            _nearStationSq = float.MaxValue;
            var space = Game.Space;
            if (space != null)
            {
                float best = BoardRange;
                foreach (var e in space.Entities)
                {
                    if (e.Kind != "SpaceStation")
                    {
                        continue;
                    }

                    float dist = StationDistance(e, _ship.transform.localPosition);
                    if (dist < best)
                    {
                        best = dist;
                        _nearStationId = e.Id;
                        _nearStationName = StationLabel(e.Name, e.Id); // the lively places: with its purpose, once known
                        _boardTargetPos = new Vector3(e.X, e.Y, e.Z);
                        _nearStationSq = dist * dist;
                    }
                }
            }

            // #2242: a wormhole within reach takes E before anything else (rifts open far from planets and stations).
            UpdateNearWormhole(pos);
            UpdateNearAnomaly(pos); // #2588: flying up to an anomaly says what it is (it is not a wormhole)

            // #2724: docked with a friend whose ship floats parked within reach, E goes over to it — unless a station or a
            // body is closer (the same "whichever you're closest to" rule). A friend at the helm can only be asked: E then
            // tells them (the server's toast) while nothing else wants the key.
            if (_nearWormholeId == null)
            {
                float visitSq = _visit.Distance * _visit.Distance;
                bool visitCloser = (_nearStationId == null || visitSq <= _nearStationSq) && (_landTargetId == null || visitSq <= _landTargetSq);
                _interactGoesOver = _visit.Prompt == BlocksBeyondTheStars.Client.Core.ShipVisitPrompt.GoOver && visitCloser;
                _interactAsksPartner = _visit.Prompt == BlocksBeyondTheStars.Client.Core.ShipVisitPrompt.PartnerFlying
                    && _visit.Distance <= BlocksBeyondTheStars.Client.Core.ShipVisitRules.VisitRange
                    && _nearStationId == null && _landTargetId == null;
            }

            // E is the context action while flying: fly through a wormhole, go over to the docked friend's ship, dock with a
            // station you're next to, or — like docking — land on a planet/moon you've flown up close to (the server flies
            // the descent). CruiseInteractChoice is the one rule; the board prompt asks it too (#2934). L stays as the
            // "return to the body you launched from" shortcut.
            if (InputMap.Down(InputAction.Interact))
            {
                switch (CruiseInteractChoice())
                {
                    case CruiseInteractTarget.Wormhole:
                        BeginWormholeTransit();
                        break;
                    case CruiseInteractTarget.GoOver:
                        BeginVisit(); // #2724: over to the docked friend's ship
                        break;
                    case CruiseInteractTarget.AskPartner:
                        // #2724: the friend is flying — ask anyway; the server says "step inside your ship" to them and why to us.
                        // Behind the veil like any visit: if they stepped inside since the last flight snapshot the server takes
                        // us over at once (no landing descent); its "is flying" refusal lifts the veil again straight away.
                        BeginVisit();
                        break;
                    case CruiseInteractTarget.Station:
                        // Whichever you're closest to wins: dock the station or land on the body. The dock-approach animation
                        // (into the hangar, #1917) plays first; the board intent goes out on its completion.
                        BeginDocking(fromSpacewalk: false);
                        break;
                    case CruiseInteractTarget.Body:
                        // One press opens the planet map; you pick the pad to land on there (item 38 / B?).
                        OpenPadChooser(_landTargetId);
                        break;
                    default: // nothing in reach, or the friend is flying out of reach (the prompt only says so)
                        SayAnomalyHintOnInteract(); // #2588: E at an anomaly said nothing — now it says how to read it
                        break;
                }
            }

            // Ship-systems quick-bar: 1–9 pick the active system, LMB uses it. The laser auto-locks the best
            // target ahead (mines asteroids + fights hostiles); the tractor beam sweeps in nearby salvage.
            RebuildSystems();
            MaybeSayAnomalyHint(); // #2238: an unscanned anomaly nearby — VEGA points at the scanner
            MaybeSayScannerHints(Time.deltaTime); // #2247: "every ship has a scanner" on an early flight, whatever is selected
            for (int n = 0; n < _systems.Count && n < 9; n++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + n))
                {
                    _selectedSystem = n;
                }
            }

            // Device-neutral cycle (#1044): the hotbar scroll — mouse wheel, pad d-pad ◄►, touch ◄► — steps
            // through the systems, wrapping. Neither pad nor touch has number keys, and the wheel is
            // otherwise idle while piloting; the EVA hotbar already accepts the same scroll.
            if (_systems.Count > 1)
            {
                float step = InputMap.HotbarScroll();
                if (step > 0f)
                {
                    _selectedSystem = (_selectedSystem + _systems.Count - 1) % _systems.Count;
                }
                else if (step < 0f)
                {
                    _selectedSystem = (_selectedSystem + 1) % _systems.Count;
                }
            }

            var sys = _systems[_selectedSystem];
            if (sys.Kind != "scanner")
            {
                StopScanner(); // #2237: switching away cancels a scan in progress and hides the lock brackets
            }

            if (sys.Kind == "laser")
            {
                var target = BestFireTarget(sys.WeaponKey);
                _fireTargetId = target?.Id;
                if (target != null && WeaponReady(sys.WeaponKey) && InputMap.PrimaryHeld())
                {
                    StartWeaponCooldown(sys.WeaponKey); // this weapon's own — the others stay ready
                    FireAt(target, sys.WeaponKey);
                }
            }
            else if (sys.Kind == "scanner")
            {
                UpdateScanner(Time.deltaTime); // #2237: aim, hold until the ring is full, read the target
            }
            else // tractor
            {
                // Auto-lock the nearest salvage drop (like the laser) so the reticle confirms what you'll pull —
                // a blind radius sweep was impossible to aim in 3D, where depth is hard to judge.
                var drop = BestTractorTarget();
                _fireTargetId = drop?.Id;
                if (Game.WorldTime >= _tractorReadyAt && InputMap.PrimaryDown())
                {
                    _tractorReadyAt = Game.WorldTime + 0.6f;
                    ActivateTractor(drop);
                }
            }
        }

        /// <summary>Places the flight camera, then adds the shared camera feel (#2152): trauma shake, kick and FOV punch.</summary>
        private void PlaceCamera()
        {
            PlaceCameraBase();
            FxCamera.Sample(Time.deltaTime, out var feel, out float fovPunch);
            if (Camera != null && _ship != null)
            {
                Camera.transform.localRotation *= Quaternion.Euler(feel);
                if (_flightFov > 1f)
                {
                    Camera.fieldOfView = _flightFov + fovPunch;
                }
            }
        }

        private void PlaceCameraBase()
        {
            if (_ship == null)
            {
                return;
            }

            // EVA: first-person from the suit, looking where you steer.
            if (_eva)
            {
                Camera.transform.localPosition = _evaPos;
                Camera.transform.localRotation = Quaternion.Euler(_evaPitch, _evaYaw, 0f);
                if (_shake > 0.001f)
                {
                    Camera.transform.localPosition += Random.insideUnitSphere * (_shake * 0.5f);
                }

                return;
            }

            // #3140–#3142: the landing descent, the climb out of the atmosphere (or the hangar) and the dock approach fly
            // their own cinematic cameras.
            if (PlaceTransitionCamera())
            {
                if (_shake > 0.001f)
                {
                    Camera.transform.localPosition += Random.insideUnitSphere * (_shake * 0.5f);
                }

                return;
            }

            var sp = _ship.transform.localPosition;
            var rot = CameraHeading(); // the heading without the hull's lean (SpaceView.Feel.cs)
            if (_viewMode == 1)
            {
                // Cockpit: just ahead of the ship, facing its heading — the horizon takes a share of the lean.
                _chaseValid = false;
                Camera.transform.localPosition = sp + rot * new Vector3(0f, 0.7f, 1.9f);
                Camera.transform.localRotation = FxKit.CameraMotion
                    ? rot * Quaternion.Euler(0f, 0f, _bank * Feel.FlightFeel.CockpitBankShare)
                    : rot;
            }
            else
            {
                // Third-person: behind and above, looking at the ship; the camera trails its place a little.
                Camera.transform.localPosition = ChaseCamera(sp + rot * new Vector3(0f, 4.5f, -13f));
                Camera.transform.localRotation = Quaternion.LookRotation((sp + Vector3.up * 0.5f) - Camera.transform.localPosition, Vector3.up);
            }

            if (_shake > 0.001f)
            {
                Camera.transform.localPosition += Random.insideUnitSphere * (_shake * 0.5f);
            }
        }

        /// <summary>Arrival distance for a wreck waypoint (#1664): inside the mining beam's reach (40) and the
        /// server's manifest-reading approach range (45), so arriving IS visiting.</summary>
        private const float WreckArriveRange = 30f;

        /// <summary>Arrival distance for a waiting trader ship (#4156/#4157): inside the server's hand-over range (16).</summary>
        private const float TraderArriveRange = 12f;

        /// <summary>Resolves the player's space waypoint (#597) to a scene position + squared arrival
        /// distance: a landable body id (arrive just outside land range), a station entity id (arrive in
        /// dock range), or a free point (arrive within a small fixed radius). False when no waypoint is
        /// set or an id no longer resolves in this space instance (a stale target counts as cleared).</summary>
        public bool TryResolveSpaceWaypoint(out Vector3 target, out float arriveSq)
        {
            target = Vector3.zero;
            arriveSq = 100f; // free-point arrival: within 10 units
            if (Game == null)
            {
                return false;
            }

            string id = Game.SpaceWaypointId;
            if (!string.IsNullOrEmpty(id))
            {
                foreach (var b in _landables)
                {
                    bool isHome = id == HomeWaypointId && string.IsNullOrEmpty(b.Id);
                    if (isHome || b.Id == id)
                    {
                        target = b.Pos;
                        float approach = b.Radius + KeepOutMargin + LandBand * 0.5f;
                        arriveSq = approach * approach;
                        return true;
                    }
                }

                var space = Game.Space;
                if (space != null)
                {
                    foreach (var e in space.Entities)
                    {
                        if (e.Kind == "SpaceStation" && e.Id == id)
                        {
                            // #1917: in front of the hangar mouth; #3615: a giant wreck in front of its hull.
                            StationFlightTarget(e, _ship != null ? _ship.transform.localPosition : Vector3.zero, out target, out arriveSq);
                            return true;
                        }

                        if (e.Kind == "Wreck" && e.Id == id)
                        {
                            // The system's derelict (#1664): a chart target like a station, arrive in salvage range.
                            target = new Vector3(e.X, e.Y, e.Z);
                            arriveSq = WreckArriveRange * WreckArriveRange;
                            return true;
                        }

                        if (IsEncounterWaypointKind(e.Kind) && e.Id == id)
                        {
                            // #2241/#2242: a life pod, an anomaly or a wormhole — fly up to it (the rift: into its prompt range).
                            target = new Vector3(e.X, e.Y, e.Z);
                            arriveSq = EncounterArriveRange * EncounterArriveRange;
                            return true;
                        }
                    }

                    // #4156/#4157: a trader ship that waits for help (an incident) — its pose travels with the pilots'.
                    if (id.StartsWith("npc:", System.StringComparison.Ordinal) && space.Players != null)
                    {
                        foreach (var pilot in space.Players)
                        {
                            if (pilot.PlayerId == id)
                            {
                                target = new Vector3(pilot.X, pilot.Y, pilot.Z);
                                arriveSq = TraderArriveRange * TraderArriveRange;
                                return true;
                            }
                        }
                    }
                }

                return false;
            }

            if (Game.SpaceWaypointPos.HasValue)
            {
                target = Game.SpaceWaypointPos.Value;
                return true;
            }

            return false;
        }
    }
}
