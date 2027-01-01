// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Renders other players (M24): each <see cref="PlayerPresence"/> creates/updates a blocky
    /// avatar with the sender's colours and a floating nameplate; <see cref="PlayerLeft"/>
    /// removes it. Positions are interpolated toward the latest authoritative value. Presence
    /// is cosmetic — the server stays the source of truth.
    /// </summary>
    public sealed partial class RemotePlayers : MonoBehaviour
    {
        public GameBootstrap Game;
        public WeaponFx Weapons; // shared VFX layer, for remote jetpack thrust flames
        public TrainView Trains; // #2113: riders are placed relative to the wagons this client draws

        /// <summary>How far behind the newest presence packet remote avatars are rendered (B Tier1b). Must exceed
        /// the ~0.1 s presence interval so two snapshots usually straddle the render time; 0.15 s absorbs one
        /// late/dropped packet at the cost of seeing others ~150 ms in the past.</summary>
        public float InterpolationDelay = 0.15f;

        private sealed class Remote
        {
            public GameObject Go;
            public PlayerAvatar Avatar;
            public string Name;
            public RemoteEntityInterpolator Interp; // buffered snapshot interpolation of the reported pose (B Tier1b)
            public bool Jetpacking;        // show a thrust flame under the avatar while firing
            public ParticleSystem Thrust;  // the persistent flame emitter (#1511), created on first use; dies with Go
            public bool Seated;            // sit pose (#806) — avatar lowered onto the chair seat
            public bool Lying;             // #4573: in a bed — the reported position is its middle, the yaw points to its head
            public bool Climbing;          // #2193: on a wall or a ladder — climb pose, turned to face the wall
            public Vector3 LadderBack;     // how far it is drawn back from a ladder's plate right now, like the own figure
            public bool Crouching;         // #2435: the squat — pose folded, root lowered by the avatar's blend
            public Vector3f Reported;      // #2122: the newest reported world position (the seat check reads it)
            public string Frame = string.Empty; // #2113: aboard a train — the wagon frame and the offset in it
            public Vector3 Local;
            public bool Hidden;            // stealth field active, or the player is up in space — no avatar
            public bool LampOn;            // #3234: the suit lamp is lit — its beam lights this world (RemotePlayers.Lamps)
            public bool StonesLit;         // #4929: their light stones shine (RemotePlayers.Lamps)
            public int Gear = -1;          // the worn part (GearLook.Worn), cached so gear is only rebuilt on change
            public bool Gliding;           // #2296: the glider's wings are open
            public bool Roped;             // #2319: the energy rope is out
            public Vector3 RopeAnchor;     // where it holds (scene position)
            public LineRenderer RopeLine;  // the drawn rope, rented from the FX kit while it is out (#2322)
            public float SpringY;          // #2295: the last drawn height — its change is the vertical speed the coils read
            public bool SpringRising, SpringFalling; // #2295: the stretch / squash already played for this rise / fall
            public int Skin, Torso, Arms, Legs; // #1777: cached colours — re-applied when a presence carries new ones
            public string Held = "\0";     // cached held item key
            public double LastUpdate;      // when the newest presence arrived — drives the stale timeout (#958)
            public bool TimedOut;          // hidden because updates stopped (kept separate from Hidden: that
                                           // flag only toggles visibility on server-sent EDGES)
            public StepState Steps;        // #3239: footsteps read from the drawn body (RemotePlayers.Steps.cs)
            public float FellUntil;        // defeated: held where it fell until then (Time.time; 0 = not held — RemotePlayers.Feel.cs)
        }

        // Presence arrives at ~10 Hz for every subject inside the viewer's area of interest. When the stream
        // for a player stops — they left the AoI, boarded a station/ship interior, or launched to space —
        // there is no despawn message (#958), so without a timeout their avatar froze forever at the last
        // delivered position (e.g. standing inside the host's ship).
        private const double StaleHideSeconds = 3.0;
        private const double StaleDestroySeconds = 10.0;

        private readonly Dictionary<string, Remote> _remotes = new Dictionary<string, Remote>();
        private readonly Vector3f[] _ropeScratch = new Vector3f[RopeLine.PointCount]; // #2322

        /// <summary>#2322: gives a remote's rope line back to the kit (the rope let go, the avatar hides or goes away).</summary>
        private static void DropRope(Remote r)
        {
            if (r.RopeLine != null)
            {
                RopeFx.Return(r.RopeLine);
                r.RopeLine = null;
            }
        }

        /// <summary>The drawn avatar of another player (#2158: their shots and tools start at its hand), if any.</summary>
        public bool TryGetAvatar(string playerId, out PlayerAvatar avatar)
        {
            avatar = null;
            if (playerId != null && _remotes.TryGetValue(playerId, out var r) && r.Avatar != null)
            {
                avatar = r.Avatar;
                return true;
            }

            return false;
        }

        /// <summary>#2972: where another player's avatar stands now (feet, scene space) — false when they are not drawn here
        /// (timed out, up in space, behind a stealth field).</summary>
        public bool TryGetPosition(string playerId, out Vector3 position)
        {
            position = default;
            if (string.IsNullOrEmpty(playerId) || !_remotes.TryGetValue(playerId, out var r) || r.TimedOut || r.Hidden || r.Go == null)
            {
                return false;
            }

            position = r.Go.transform.position;
            return true;
        }

        /// <summary>#3505: <see cref="TryGetPosition"/> plus the way the avatar faces (yaw, degrees) — the admin view's Follow
        /// keeps behind the player.</summary>
        public bool TryGetPose(string playerId, out Vector3 position, out float yaw)
        {
            yaw = 0f;
            if (!TryGetPosition(playerId, out position))
            {
                return false;
            }

            yaw = _remotes[playerId].Go.transform.eulerAngles.y;
            return true;
        }

        /// <summary>#2725: whether another player is here with us right now — their presence still streams in (not timed out)
        /// and they are not hidden (up in space, or behind a stealth field). The host of a docking visit reads "Tom is
        /// visiting" from it while the guest walks in the host's ship.</summary>
        public bool IsPresent(string playerId)
            => !string.IsNullOrEmpty(playerId) && _remotes.TryGetValue(playerId, out var r) && !r.TimedOut && !r.Hidden;

        /// <summary>Custom pixel faces by player id. Kept separately so a face that arrives before the player's
        /// first presence (or after their avatar is rebuilt) is still applied.</summary>
        private readonly Dictionary<string, string> _faces = new Dictionary<string, string>();

        /// <summary>Body paintings by player id (#874), one slot per BodyPaint part — same cache pattern
        /// (and the same keep-across-world-reset rule) as the faces.</summary>
        private readonly Dictionary<string, string[]> _bodyPaints = new Dictionary<string, string[]>();
        private bool _subscribed;

        /// <summary>The first other player within <paramref name="range"/> of <paramref name="from"/>, or null —
        /// the same pick as <see cref="PlayersWithin"/>'s first entry, without building a list (#1554: this runs
        /// from PlayerInteractions' Update and LateUpdate every frame).</summary>
        public string FirstPlayerWithin(Vector3 from, float range)
        {
            float sq = range * range;
            foreach (var r in _remotes.Values)
            {
                if (!r.TimedOut && (r.Go.transform.position - from).sqrMagnitude <= sq)
                {
                    return r.Name;
                }
            }

            return null;
        }

        /// <summary>Names of other players within <paramref name="range"/> of <paramref name="from"/> (for dock/trade targeting).</summary>
        public List<string> PlayersWithin(Vector3 from, float range)
        {
            var result = new List<string>();
            float sq = range * range;
            foreach (var r in _remotes.Values)
            {
                if (!r.TimedOut && (r.Go.transform.position - from).sqrMagnitude <= sq)
                {
                    result.Add(r.Name);
                }
            }

            return result;
        }

        /// <summary>Whether another player sits on the seat cell (<paramref name="x"/>, <paramref name="y"/>,
        /// <paramref name="z"/>) as far as this client has heard (#2122) — the quick look before sitting down; the
        /// server has the final word. Train riders sit in a wagon, never on a chair cell.</summary>
        public bool AnySeatedOn(int x, int y, int z)
        {
            int circ = Game != null ? Game.Circumference : BlocksBeyondTheStars.Shared.World.WorldConstants.Circumference;
            foreach (var r in _remotes.Values)
            {
                if (r.Seated && !r.TimedOut && r.Frame.Length == 0
                    && SeatCells.Covers(r.Reported.X, r.Reported.Y, r.Reported.Z, x, y, z, circ))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Visible remote avatars as (name, scene position) — the heat signatures the thermal optic
        /// draws for other players. Hidden remotes (stealth field, or up in space) are skipped, so the scope
        /// cannot be used to defeat a stealth field.</summary>
        public IEnumerable<(string Name, Vector3 Scene)> Contacts()
        {
            foreach (var r in _remotes.Values)
            {
                if (!r.Hidden && !r.TimedOut && r.Go != null)
                {
                    yield return (r.Name, r.Go.transform.position);
                }
            }
        }

        private void Update()
        {
            if (!_subscribed && Game?.Network != null)
            {
                Game.Network.PlayerPresenceReceived += OnPresence;
                Game.Network.PlayerLeftReceived += OnLeft;
                Game.Network.PlayerFaceReceived += OnFace;
                Game.Network.PlayerBodyPaintReceived += OnBodyPaint;
                Game.Network.PlayerToolLookReceived += OnToolLook;
                Game.Network.WorldResetReceived += OnWorldReset;
                Game.Network.PlayerEmoteReceived += OnEmote; // emotes and body states (RemotePlayers.Feel.cs)
                _subscribed = true;
            }

            // Render each remote avatar from its snapshot interpolation buffer (B Tier1b): the pose is sampled at
            // a fixed delay behind the newest packet and interpolated along the SHORTEST wrap path on the torus
            // (the canonical coordinate jumps a whole world at a seam, which a plain lerp would sweep across).
            int circ = Game != null ? Game.Circumference : BlocksBeyondTheStars.Shared.World.WorldConstants.Circumference;
            double now = Time.timeAsDouble;

            // Stale timeout (#958): hide an avatar whose presence stream stopped, and drop it entirely a
            // few seconds later. A fresh presence packet revives it (OnPresence clears TimedOut).
            List<string> stale = null;
            foreach (var kv in _remotes)
            {
                var r = kv.Value;
                double age = now - r.LastUpdate;
                if (age > StaleDestroySeconds)
                {
                    (stale ??= new List<string>()).Add(kv.Key);
                }
                else if (!r.TimedOut && (age > StaleHideSeconds || (Game != null && Game.Air.Ships.All.ContainsKey(kv.Key))))
                {
                    // #4794: … or they sit in a ship over this planet, which FlyingShipView draws. Their next presence after the
                    // flight brings the figure back.
                    r.TimedOut = true;
                    r.Avatar.SetVisible(false);
                }
            }

            if (stale != null)
            {
                foreach (var id in stale)
                {
                    DropRope(_remotes[id]);
                    Destroy(_remotes[id].Go);
                    _remotes.Remove(id); // faces/body paints stay cached — they are per-player, not per-world
                }
            }

            foreach (var r in _remotes.Values)
            {
                // #2113: a rider is placed relative to the wagon as THIS client draws it — nobody slides through a wall.
                if (!HeldWhereItFell(r) && r.Frame.Length > 0 && Trains != null && Trains.TryGetWagon(r.Frame, out var wagon))
                {
                    var aboard = wagon.TransformPoint(r.Local);
                    r.Avatar.RideIn(wagon); // #4466: a standing rider must not run on the spot with the wagon's speed
                    if (r.Seated)
                    {
                        aboard.y -= PlayerAvatar.SeatDrop;
                    }

                    aboard.y -= PlayerAvatar.CrouchDrop * r.Avatar.CrouchBlend; // #2435: the folded legs are shorter

                    r.Go.transform.position = aboard;
                    r.Avatar.PlacedSwimOffset(Vector3.zero);
                    r.SpringY = aboard.y; // #2295: the wagon's motion is never a jump
                    if (r.Interp.Sample(now, circ, out _, out var wagonYaw))
                    {
                        r.Go.transform.rotation = Quaternion.Euler(0f, wagonYaw, 0f);
                    }
                }
                else if (!HeldWhereItFell(r) && r.Interp.Sample(now, circ, out var pos, out var yaw)) // a defeated figure stays where it fell for a moment
                {
                    var scene = Game != null ? Game.ScenePos(pos.X, pos.Y, pos.Z) : new Vector3(pos.X, pos.Y, pos.Z);
                    r.Avatar.RideIn(null); // #4466: on foot — the walk is measured in the world
                    if (r.Lying)
                    {
                        r.Avatar.LayInBed(scene, yaw); // #4573: like a sleeping settler
                        r.SpringY = scene.y;
                    }
                    else
                    {
                        PlaceOnFoot(r, scene, pos, yaw);
                    }
                }

                // Thrust flame under a jetpacking avatar: one persistent looping emitter per remote (#1511),
                // switched on/off instead of a fresh particle burst per frame.
                bool thrust = r.Jetpacking && !r.Hidden && !r.TimedOut;
                if (thrust && r.Thrust == null && Weapons != null && r.Go != null)
                {
                    r.Thrust = Weapons.CreateThrustFlame(r.Go.transform, new Vector3(0f, -0.1f, 0f), new Color(1f, 0.65f, 0.25f));
                }

                WeaponFx.SetThrust(r.Thrust, thrust);

                // #2322: the rope of a roped player — hand to anchor, humming like the player's own.
                if (r.Roped && !r.Hidden && !r.TimedOut && r.Go != null)
                {
                    if (r.RopeLine == null)
                    {
                        r.RopeLine = RopeFx.Rent(FxLook.ForItem(Game?.Content, RopeRules.ItemKey));
                    }

                    var hand = r.Avatar.TryMuzzle(out var tip) ? tip : r.Go.transform.position + Vector3.up * 1.2f;
                    RopeFx.Draw(r.RopeLine, hand, r.RopeAnchor, slack: false, Time.time, _ropeScratch);
                }
                else if (r.RopeLine != null)
                {
                    DropRope(r);
                }
            }

            TickRemoteSteps(); // #3239: the nearest players' footsteps and landings, once every body is posed
        }

        /// <summary>A figure that stands, walks, climbs, swims or sits: its root under the interpolated place, turned the way it
        /// looks.</summary>
        private void PlaceOnFoot(Remote r, Vector3 scene, Vector3f pos, float yaw)
        {
            if (r.Seated)
            {
                scene.y -= PlayerAvatar.SeatDrop; // drop the pelvis onto the chair seat (#806) — the pose bends the legs
            }

            scene.y -= PlayerAvatar.CrouchDrop * r.Avatar.CrouchBlend; // #2435: a squatting friend sits lower
            // #2193: a climber faces the wall they hang on, not where they look.
            float facing = r.Climbing && TryWallYaw(pos, yaw, out float wallYaw) ? wallYaw : yaw;
            var yawRot = Quaternion.Euler(0f, facing, 0f);
            r.LadderBack = Vector3.MoveTowards(r.LadderBack, r.Climbing ? LadderPlate.StandOff(Game, scene) : Vector3.zero,
                LadderRules.EaseSpeed * Time.deltaTime);
            var swim = r.Avatar.SwimTiltOffset + (Quaternion.Inverse(yawRot) * r.LadderBack); // #3860/#3924: a swimmer tilts with its swim, turned about its chest
            r.Go.transform.position = scene + (yawRot * swim);
            r.Go.transform.rotation = yawRot * r.Avatar.SwimTilt;
            r.Avatar.PlacedSwimOffset(swim);
            SpringFromMotion(r, scene.y);
        }

        /// <summary>#2295: rising faster than this (m/s) is a jump — the coils stretch once.</summary>
        private const float SpringRiseSpeed = 3.5f;

        /// <summary>#2295: falling faster than this (m/s) and then stopping is a landing — the coils squash once. Above the
        /// glider's 2.5 m/s sink, as on the own avatar.</summary>
        private const float SpringFallSpeed = 3f;

        /// <summary>#2295: another player's spring boots follow how their drawn body moves — a fast rise stretches the coils
        /// once, a fall that stops squashes them once. No wire field: the interpolated height says it all. Seated and
        /// climbing players are left out (the seat drop and the wall are no jumps).</summary>
        private static void SpringFromMotion(Remote r, float y)
        {
            float dt = Time.deltaTime;
            float vy = dt > 0f ? (y - r.SpringY) / dt : 0f;
            r.SpringY = y;
            if (r.Gear <= 0 || r.Seated || r.Climbing
                || !BlocksBeyondTheStars.Shared.State.GearLook.Has(r.Gear, BlocksBeyondTheStars.Shared.State.GearLook.SpringBoots))
            {
                r.SpringRising = false;
                r.SpringFalling = false;
                return;
            }

            if (vy > SpringRiseSpeed)
            {
                if (!r.SpringRising)
                {
                    r.SpringRising = true;
                    r.Avatar.SpringStretch();
                }
            }
            else if (vy < 0.5f)
            {
                r.SpringRising = false;
            }

            if (vy < -SpringFallSpeed)
            {
                r.SpringFalling = true;
            }
            else if (r.SpringFalling && vy > -0.5f)
            {
                r.SpringFalling = false;
                r.Avatar.SpringCompress();
            }
        }

        private static readonly (int X, int Z)[] WallDirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        /// <summary>#2193: the heading that faces the wall a remote climber hangs on — the solid neighbour at hand height
        /// in THIS client's copy of the world, the one closest to the reported look (a corner has two). No extra wire
        /// field: the presence only says "climbing". False when no wall is found (a free-standing ladder pole).</summary>
        private bool TryWallYaw(Vector3f pos, float lookYaw, out float wallYaw)
        {
            wallYaw = lookYaw;
            var world = Game?.World;
            var content = Game?.Content;
            if (world == null || content == null)
            {
                return false;
            }

            bool found = false;
            float best = float.MaxValue;
            int y = Mathf.FloorToInt(pos.Y + ClimbProbe.HandHeight);
            foreach (var (dx, dz) in WallDirs)
            {
                var def = content.BlockById(world.GetBlock(
                    Mathf.FloorToInt(pos.X + (dx * ClimbProbe.WallReach)), y, Mathf.FloorToInt(pos.Z + (dz * ClimbProbe.WallReach))));
                if (def == null || !PlayerController.IsCollidingKey(def.Key))
                {
                    continue;
                }

                float yaw = new WallHold(dx, dz, ClimbSurface.Normal).FacingYaw;
                float off = Mathf.Abs(Mathf.DeltaAngle(lookYaw, yaw));
                if (off < best)
                {
                    best = off;
                    wallYaw = yaw;
                    found = true;
                }
            }

            return found;
        }

        private void OnPresence(PlayerPresence m)
        {
            if (Game != null && m.PlayerId == Game.LocalPlayerId)
            {
                return; // never render ourselves
            }

            if (!_remotes.TryGetValue(m.PlayerId, out var r))
            {
                var go = new GameObject($"Player {m.Name}");
                go.transform.SetParent(transform, true); // under the game root → not leaked into menus/editors
                go.transform.position = Game != null ? Game.ScenePos(m.X, m.Y, m.Z) : new Vector3(m.X, m.Y, m.Z);
                var avatar = go.AddComponent<PlayerAvatar>();
                avatar.Build(Rgb(m.Skin), Rgb(m.Torso), Rgb(m.Arms), Rgb(m.Legs), spacesuit: true); // players wear the suit
                if (_faces.TryGetValue(m.PlayerId, out var face))
                {
                    avatar.SetFace(face); // a face we already received before this first presence
                }

                if (_bodyPaints.TryGetValue(m.PlayerId, out var paints))
                {
                    for (int part = 0; part < paints.Length; part++)
                    {
                        if (!string.IsNullOrEmpty(paints[part]))
                        {
                            avatar.SetBodyPaint(part, paints[part]); // body paintings received before the presence
                        }
                    }
                }

                avatar.SetVisible(true);
                r = new Remote
                {
                    Go = go, Avatar = avatar, Name = m.Name, Interp = new RemoteEntityInterpolator(InterpolationDelay),
                    Skin = m.Skin, Torso = m.Torso, Arms = m.Arms, Legs = m.Legs,
                    SpringY = go.transform.position.y, // #2295: no "jump" from the origin on the first frame
                };
                _remotes[m.PlayerId] = r;
            }

            // #1777: a suit recoloured in the game reaches everyone else — the colours used to be applied on the
            // first presence only, so the others kept seeing the creation-time look until they reconnected.
            if (m.Skin != r.Skin || m.Torso != r.Torso || m.Arms != r.Arms || m.Legs != r.Legs)
            {
                r.Skin = m.Skin;
                r.Torso = m.Torso;
                r.Arms = m.Arms;
                r.Legs = m.Legs;
                r.Avatar.ApplyColors(Rgb(m.Skin), Rgb(m.Torso), Rgb(m.Arms), Rgb(m.Legs));
            }

            r.Name = m.Name;
            r.LastUpdate = Time.timeAsDouble;
            if (r.TimedOut)
            {
                r.TimedOut = false;
                r.Avatar.SetVisible(!r.Hidden); // the stream resumed — revive unless server-stealthed
            }

            r.Reported = new Vector3f(m.X, m.Y, m.Z);
            ShowLying(r, BlocksBeyondTheStars.Shared.State.GearLook.Has(m.Gear, BlocksBeyondTheStars.Shared.State.GearLook.LyingInBed));
            r.Interp.Push(Time.timeAsDouble, r.Reported, m.Yaw);
            r.Jetpacking = m.Jetpacking;
            r.Frame = m.FrameId ?? string.Empty; // #2113
            r.Local = new Vector3(m.LocalX, m.LocalY, m.LocalZ);
            if (m.Seated != r.Seated)
            {
                r.Seated = m.Seated;
                r.Avatar.SetSeated(m.Seated);
            }

            if (m.Climbing != r.Climbing)
            {
                r.Climbing = m.Climbing;
                r.Avatar.SetClimbing(m.Climbing);
            }

            // #2435: the squat, #2434: the nod — both ride every presence, so a crouching, downward-looking friend reads
            // as exactly that from across the room (the avatar eases both, the 10 Hz steps never snap).
            if (m.Crouching != r.Crouching)
            {
                r.Crouching = m.Crouching;
                r.Avatar.SetCrouched(m.Crouching);
            }

            r.Avatar.SetLookPitch(m.Pitch);
            PoseSwimming(r.Avatar); // in water up to the chest: it swims (RemotePlayers.Feel.cs)

            // Stealth field active, or the player is up in SPACE (the server stealth-marks orbiters so
            // no frozen ghost avatar keeps standing at the pad they launched from): hide avatar + plate.
            if (m.Stealthed != r.Hidden)
            {
                r.Hidden = m.Stealthed;
                r.Avatar.SetVisible(!m.Stealthed || HeldWhereItFell(r)); // the fall is seen to its end; the hold's end hides it then
            }

            // The worn gear on the remote avatar: the presence carries the shared GearLook mask. Only its worn part dresses the
            // figure (#4917), so a lamp switch, a carried block or a bed does not build the gear anew; the states are read from
            // the whole mask.
            int worn = BlocksBeyondTheStars.Shared.State.GearLook.Worn(m.Gear);
            if (worn != r.Gear)
            {
                r.Gear = worn;
                r.Avatar.SetGear(worn);
            }

            // #3234: the suit lamp — the helmet lamp glows and the beam joins the shaders' remote lamps. Only with both lamp bits
            // (#4917): lit without a lamp means light stones (GearLook.LightStonesLit), which have no beam.
            r.StonesLit = BlocksBeyondTheStars.Shared.State.GearLook.LightStonesLit(m.Gear);
            bool lampOn = BlocksBeyondTheStars.Shared.State.GearLook.Has(m.Gear,
                BlocksBeyondTheStars.Shared.State.GearLook.Lamp | BlocksBeyondTheStars.Shared.State.GearLook.LampLit);
            if (lampOn != r.LampOn)
            {
                r.LampOn = lampOn;
                r.Avatar.SetLampLit(lampOn);
            }

            // #3766: a block held over the head with both hands (the block is the held item).
            r.Avatar.SetCarryingBlock(BlocksBeyondTheStars.Shared.State.GearLook.Has(m.Gear, BlocksBeyondTheStars.Shared.State.GearLook.CarryingOverhead));

            // #2296: the glider's wings open over a gliding player.
            if (m.Gliding != r.Gliding)
            {
                r.Gliding = m.Gliding;
                r.Avatar.SetGliding(m.Gliding);
            }

            // #2319/#2322: the energy rope — the anchor rides the presence while it holds; the line is drawn per frame.
            var ropeAnchor = m.Roped && Game != null ? Game.ScenePos(m.RopeX, m.RopeY, m.RopeZ) : Vector3.zero;
            if (m.Roped != r.Roped || (m.Roped && (ropeAnchor - r.RopeAnchor).sqrMagnitude > 1e-4f))
            {
                r.Roped = m.Roped;
                r.RopeAnchor = ropeAnchor;
                r.Avatar.SetRoped(m.Roped, ropeAnchor);
                if (!m.Roped)
                {
                    DropRope(r);
                }
            }

            // Held tool/weapon/block shown in the remote avatar's hand.
            if (m.Held != r.Held)
            {
                bool first = r.Held == "\0"; // the first sighting just shows it; every switch after it is drawn (#2778)
                r.Held = m.Held;
                var (kind, tint, blockKey) = HeldItem.For(Game?.Content, m.Held);
                r.Avatar.SetHeldItem(kind, tint, blockKey, m.Held, ToolLookOf(m.PlayerId, m.Held), animate: !first);
            }
        }

        // Tool looks (#1963): per player, base item key → merged parts. A look may arrive before or after the
        // presence update that says what the player holds, so both paths ask this table.
        private readonly Dictionary<string, Dictionary<string, List<BlocksBeyondTheStars.Shared.Definitions.HeldModelPart>>> _toolLooks
            = new Dictionary<string, Dictionary<string, List<BlocksBeyondTheStars.Shared.Definitions.HeldModelPart>>>();

        private IReadOnlyList<BlocksBeyondTheStars.Shared.Definitions.HeldModelPart> ToolLookOf(string playerId, string heldKey)
        {
            if (string.IsNullOrEmpty(heldKey) || playerId == null || !_toolLooks.TryGetValue(playerId, out var looks))
            {
                return null;
            }

            return looks.TryGetValue(BlocksBeyondTheStars.Shared.State.ItemKey.Base(heldKey), out var parts) ? parts : null;
        }

        private void OnToolLook(PlayerToolLook m)
        {
            if (m == null || string.IsNullOrEmpty(m.PlayerId) || (Game != null && m.PlayerId == Game.LocalPlayerId))
            {
                return; // our own looks are applied locally
            }

            if (!_toolLooks.TryGetValue(m.PlayerId, out var looks))
            {
                looks = new Dictionary<string, List<BlocksBeyondTheStars.Shared.Definitions.HeldModelPart>>(System.StringComparer.Ordinal);
                _toolLooks[m.PlayerId] = looks;
            }

            // Not trusted further than the server trusts a client: ToParts validates again and yields nothing for garbage.
            var parts = string.IsNullOrEmpty(m.Model) ? null : BlocksBeyondTheStars.Shared.State.ToolLook.ToParts(m.Model);
            if (parts == null || parts.Count == 0)
            {
                looks.Remove(m.ItemKey ?? string.Empty);
            }
            else if (looks.Count < BlocksBeyondTheStars.Shared.State.ToolLook.MaxLooksPerPlayer || looks.ContainsKey(m.ItemKey))
            {
                looks[m.ItemKey] = parts;
            }

            // If that player holds this very tool right now, rebuild what is in their hand.
            if (_remotes.TryGetValue(m.PlayerId, out var r) && r.Avatar != null && !string.IsNullOrEmpty(r.Held) && r.Held != "\0"
                && BlocksBeyondTheStars.Shared.State.ItemKey.Base(r.Held) == m.ItemKey)
            {
                var (kind, tint, blockKey) = HeldItem.For(Game?.Content, r.Held);
                r.Avatar.SetHeldItem(kind, tint, blockKey, r.Held, ToolLookOf(m.PlayerId, r.Held));
            }
        }

        private void OnFace(PlayerFace m)
        {
            if (Game != null && m.PlayerId == Game.LocalPlayerId)
            {
                return; // our own face is applied locally
            }

            _faces[m.PlayerId] = m.Pixels ?? string.Empty;
            if (_remotes.TryGetValue(m.PlayerId, out var r) && r.Avatar != null)
            {
                r.Avatar.SetFace(m.Pixels);
            }
        }

        private void OnBodyPaint(PlayerBodyPaint m)
        {
            if (Game != null && m.PlayerId == Game.LocalPlayerId)
            {
                return; // our own paintings are applied locally
            }

            if (m.Part < 0 || m.Part >= BodyPaintKit.PartCount)
            {
                return;
            }

            if (!_bodyPaints.TryGetValue(m.PlayerId, out var paints))
            {
                paints = new string[BodyPaintKit.PartCount];
                _bodyPaints[m.PlayerId] = paints;
            }

            paints[m.Part] = m.Pixels ?? string.Empty;
            if (_remotes.TryGetValue(m.PlayerId, out var r) && r.Avatar != null)
            {
                r.Avatar.SetBodyPaint(m.Part, paints[m.Part]);
            }
        }

        /// <summary>Changing world (planet ↔ station ↔ ship interior) wipes the remote avatars: presence is
        /// per-world, so the previous world's players would linger as frozen ghosts — still offering trade/dock
        /// prompts — at their old-world coordinates (issue #412 M6, mirrors <see cref="NpcView"/>). The new
        /// world's ~10 Hz presence stream repopulates whoever is really here. The face cache is deliberately
        /// KEPT: faces are per-player (not per-world) and the server only sends them on join or change, so a
        /// cleared cache could never be refilled for players we meet again.</summary>
        private void OnWorldReset(WorldReset m)
        {
            foreach (var r in _remotes.Values)
            {
                DropRope(r);
                Destroy(r.Go);
            }

            _remotes.Clear();
        }

        private void OnLeft(PlayerLeft m)
        {
            if (_remotes.TryGetValue(m.PlayerId, out var r))
            {
                DropRope(r);
                Destroy(r.Go);
                _remotes.Remove(m.PlayerId);
            }

            _faces.Remove(m.PlayerId);
            _bodyPaints.Remove(m.PlayerId);
        }

        private void LateUpdate()
        {
            // Modern uGUI nameplates via the shared label layer (replaces IMGUI GUI.Label).
            var cam = Camera.main;
            PublishRemoteLamps(cam); // #3234: after the avatars posed their heads this frame
            if (cam == null)
            {
                return;
            }

            var labels = ScreenLabelLayer.Instance;
            foreach (var r in _remotes.Values)
            {
                // #999: TimedOut hides the BODY within seconds (#958) — without checking it here the
                // nameplate kept floating in mid-air over the hidden avatar until the destroy timeout.
                if (!r.Hidden && !r.TimedOut)
                {
                    // Fade names out between 30 m and 45 m — a bit further than NPCs so mates stay recognisable.
                    labels.World(cam, r.Go.transform.position + Vector3.up * 2.1f, r.Name, UiKit.TextCol, false, 30f, 45f);
                }
            }
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }

            if (_subscribed && Game?.Network != null)
            {
                Game.Network.PlayerPresenceReceived -= OnPresence;
                Game.Network.PlayerLeftReceived -= OnLeft;
                Game.Network.PlayerFaceReceived -= OnFace;
                Game.Network.PlayerBodyPaintReceived -= OnBodyPaint;
                Game.Network.PlayerToolLookReceived -= OnToolLook;
                Game.Network.WorldResetReceived -= OnWorldReset;
                Game.Network.PlayerEmoteReceived -= OnEmote;
            }
        }

        private static Color Rgb(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
