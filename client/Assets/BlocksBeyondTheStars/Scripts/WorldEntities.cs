// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Renders planet enemies as the story's **grey, circuit-plated three-eyed Guardian robots** (retheme) at the positions
    /// the server reports (<c>GameBootstrap.PlanetEnemies</c>) — a hunched dark-grey armoured body with grasping arms,
    /// digitigrade legs, antenna-like sensor spikes and a row of three glowing RED sensor "eyes" (the red
    /// lights the settlers fear). Self-animated like <see cref="PlayerAvatar"/>/creatures: a speed-driven
    /// stalk cycle, an idle sweep, a swipe lunge when hostile and close, a hurt flinch on hull drops, and
    /// **robotic** growl/attack/hurt/die SFX (`enemy_growl`/`enemy_hurt`/`enemy_attack`/`enemy_die` — ElevenLabs
    /// servo-whir / metallic-clang / electric-zap / power-down, since every planet enemy is now a Guardian
    /// machine). The server stays authoritative over spawns/positions/deaths; the player attacks with F.
    /// </summary>
    public sealed partial class WorldEntities : MonoBehaviour
    {
        public GameBootstrap Game;

        private sealed class Entry
        {
            public GameObject Root;
            public Transform ArmL, ArmR, LegL, LegR, Head, Body;
            public Vector3 Settled;       // interpolated world position
            public Vector3 Vel;           // the drawn curve's velocity (blocks/s)
            public float SpeedSmooth;     // #2670: the walk cycle reads this low-passed speed
            public MotionInterpolator Interp = new MotionInterpolator(initialInterval: 0.15, minDelay: 0.12, maxDelay: 0.8); // #2670
            public BlocksBeyondTheStars.Networking.Messages.NetCombatEntity LastPushed; // the list entry last fed to Interp (a new list brings new objects)
            public float WalkPhase;
            public float Seed;            // per-enemy phase/variation offset
            public float PrevHull = -1f;
            public float NextGrowl;
            public float NextAttack;
            public float AttackUntil;     // claw-swipe window
            public float FlinchUntil;     // hurt recoil window
            public float Pitch;
            public bool IsDrone;          // flying scan-drone variant (hovers; no limb animation)
            public bool IsBandit;         // humanoid robber (upright gait, talks before it fights)
            public bool IsGunner;         // ranged bandit variant (tracer shots instead of claw swipes)
            public bool PrevStaggered;    // #2278: to detect the daze starting (one dizzy cue per push)
            public bool Down;             // #4481: a robber knocked down by the shock cuffs lies on the ground
            public float NextDazeSpark;   // #2278: paces a dazed robot's sparks
            public float NextBlink;       // #2564: Time.time from which the attacker's red blink may play again
            public TankSpiderParts Spider; // #3096: the tank spider's legs and tank (null for every other machine)
            public BanditRig Bandit;       // #3094: a robber's human figure (null for every machine)
            public RobotIdle Idle;         // #3095: a Guardian robot's idle fidgets (null for drones, robbers and the spider)
            public GuardianRig Guardian;   // #4373: a robot variant's weapon and extras (WorldEntities.Guardians.cs)
        }

        private readonly Dictionary<string, Entry> _enemies = new();

        // Reused across frames — per-Update allocations are steady-state GC churn (worst on WebGL).
        private readonly HashSet<string> _seenScratch = new();
        private readonly List<string> _staleScratch = new();
        private bool _subscribed;
        private WeaponFx _weapons; // shared VFX layer (laser beams), resolved lazily
        private static Material _hideMat, _hideDarkMat, _eyeMat, _clawMat;

        /// <summary>Range at which a hovering scan-drone opens fire on the player (blocks). Ground robots have
        /// no ranged attack — they only claw in melee.</summary>
        private const float DroneFireRange = 16f;

        /// <summary>Range at which a hostile bandit gunner fires its tracer (mirrors the server's damage aura).</summary>
        private const float BanditGunFireRange = 8f;

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (!_subscribed && Game.Network != null)
            {
                Game.Network.PlanetEnemyDefeated += OnDefeated;
                Game.Network.SentryShotReceived += OnSentryShot;
                Game.Network.WorldFxReceived += OnWorldFx; // #3096: a tank spider's burst
                Game.Network.BlockChanged += OnGiantBlockChanged; // #3676: a stirring guardian giant's eye flickers
                Game.Network.WorldFxReceived += OnGiantWorldFx;   // #3676: a guardian giant's shock wave pushes the player
                Game.Network.WorldFxReceived += OnThrownBlockFx;  // #3766: a thrown block flies
                Game.Network.WorldFxReceived += OnBlastCubeFx;    // #4100: a Blast Cube beeps and goes off
                Game.Network.WorldFxReceived += OnArrestFx;       // #4481: a robber is cuffed
                _subscribed = true;
            }

            // Everything below runs on the world clock rather than on frame time (#908): while the server holds
            // the world for the pause menu, bandits and beasts stop stepping, growling, lunging and firing —
            // an enemy that kept mauling the player through the "Pause" dialog was the loudest tell of all.
            var seen = _seenScratch;
            seen.Clear();
            var cam = Camera.main; // for the floating health bars (#692)
            Game.NearestHostileSqr = float.MaxValue; // recomputed below; the music director ducks when one is close (#1174)
            int circ = Game.Circumference;
            foreach (var e in Game.PlanetEnemies)
            {
                seen.Add(e.Id);
                if (e.Kind == GuardianGiantRules.NetKind)
                {
                    FeedGuardianGiant(e); // #3676: drawn by its own view, with the boss bar (WorldEntities.GuardianGiants.cs)
                    continue;
                }

                if (GuardianTrainView.IsPart(e))
                {
                    continue; // #4507: a Guardian train's cannon or head is part of its wagon (TrainView, GuardianTrainView)
                }

                if (_gone.TryGetValue(e.Id, out float goneAt) && Time.time - goneAt < 3f)
                {
                    continue; // #2154: already breaking apart / beaming out — a late list must not rebuild it
                }

                if (!_enemies.TryGetValue(e.Id, out var en))
                {
                    en = e.Kind == "ScanDrone" ? BuildDrone(e.Id, transform, e.Variant == EnemyCatalog.ScanDroneCommander) // #4449
                        : e.Kind == "Bandit" || e.Kind == "BanditGunner" ? BuildBandit(e.Id, e.Name, transform, e.Kind == "BanditGunner")
                        : e.Kind == "TankSpider" ? BuildTankSpider(e.Id, transform) // #3096
                        : Build(e.Id, transform, GuardianKeyOf(e)); // #3032: the hunter has a look of its own, #4373 so has every variant
                    en.Settled = new Vector3(e.X, e.Y, e.Z);
                    _enemies[e.Id] = en;
                }

                // #2670: buffered snapshot interpolation on the server clock, like the animals — the old lerp toward the
                // newest 5 Hz snapshot made a patrol pulse five times a second, and the walk cycle with it.
                if (!ReferenceEquals(e, en.LastPushed))
                {
                    en.LastPushed = e;
                    bool stamped = Game.PlanetEnemiesServerTime > 0;
                    double at = Game.PlanetEnemiesLocalTime; // stamped once, when the list arrived
                    en.Interp.Push(at, new BlocksBeyondTheStars.Shared.Geometry.Vector3f(e.X, e.Y, e.Z),
                        new BlocksBeyondTheStars.Shared.Geometry.Vector3f(e.VelX, e.VelY, e.VelZ), stamped, 0f, 0, circ);
                }

                if (en.Interp.Sample(Game.WorldTime, circ, out var drawn))
                {
                    en.Settled = new Vector3(drawn.Position.X, drawn.Position.Y, drawn.Position.Z);
                    en.Vel = new Vector3(drawn.Velocity.X, drawn.Velocity.Y, drawn.Velocity.Z);
                }

                // Face the walk direction (or the player when hostile and close — it stalks you).
                Vector3 scenePos = Game.ScenePos(en.Settled.x, en.Settled.y, en.Settled.z);
                Vector3 vel = en.Vel;
                vel.y = 0f;
                Vector3 toPlayer = Game.PlayerPosition - scenePos;
                toPlayer.y = 0f;
                // A player who has fled into their ship is off-limits: the server already drops them as a
                // target (no hunt, no proximity damage), so mirror that here — the machine stops stalking and
                // holds its fire instead of staring at / shooting the hull.
                bool playerAboard = Game.Aboard;
                bool nearPlayer = toPlayer.sqrMagnitude < 64f;
                // #4668: under rules without attacks (Sandbox, machines or robbers off) nobody here looks like an attacker.
                bool hostile = HostileActivity.Threatens(Game.Rules, e.Hostile, en.IsBandit);
                if (hostile && !playerAboard)
                {
                    float hostileSqr = (Game.PlayerPosition - scenePos).sqrMagnitude;
                    if (hostileSqr < Game.NearestHostileSqr)
                    {
                        Game.NearestHostileSqr = hostileSqr;
                    }
                }
                TickGuardian(en, e, hostile, scenePos, toPlayer); // #4373: whom a robot with a gun aims at, its shots and its flame
                en.Down = en.IsBandit && e.Pose == BlocksBeyondTheStars.Networking.Messages.GuardianPose.KnockedDown; // #4481: AnimateBandit lays him down
                // A bandit faces you even while peaceful — it's walking up to TALK (the hold-up), not to graze.
                bool facesPlayer = en.Guardian is { Aims: true } || ((hostile || en.IsBandit) && nearPlayer && !playerAboard);
                Vector3 face = facesPlayer ? toPlayer : vel;
                if (face.sqrMagnitude > 0.01f)
                {
                    en.Root.transform.rotation = Quaternion.Slerp(
                        en.Root.transform.rotation, Quaternion.LookRotation(face.normalized), Game.WorldDeltaTime * 6f);
                }

                en.Root.transform.position = scenePos;
                // #2670: the drawn speed through a short low-pass (it used to be the distance left to the newest snapshot
                // divided by the frame time — a number that pulsed with every packet).
                en.SpeedSmooth += (vel.magnitude - en.SpeedSmooth) * (1f - Mathf.Exp(-Game.WorldDeltaTime / 0.08f));
                if (en.Spider != null)
                {
                    AnimateTankSpider(en, e, en.SpeedSmooth); // #3096: eight legs and a tank (WorldEntities.TankSpider.cs)
                }
                else
                {
                    Animate(en, en.SpeedSmooth, hostile);
                }

                // #2564: the machine or bandit the server just named as the player's attacker blinks red, so the eye finds
                // what the HUD's damage marker points at (about once a second while its aura keeps hurting).
                if (Time.time >= en.NextBlink && Game.LastHit.IsFreshFrom(e.Id, Time.time, CreatureView.AttackerBlinkFreshSeconds))
                {
                    en.NextBlink = Time.time + CreatureView.AttackerBlinkInterval;
                    FxDefeat.AttackerBlink(en.Root);
                }

                var audio = ClientAudio.Instance;
                if (audio != null)
                {
                    // Periodic menacing growl, spatialised at the enemy (bandits are people — no robot growls; nor does a training
                    // robot of a station growl at its visitors, #4376).
                    if (!en.IsBandit && en.Guardian?.Key != EnemyCatalog.TrainingGuardian && Game.WorldTime >= en.NextGrowl)
                    {
                        en.NextGrowl = Game.WorldTime + Random.Range(6f, 14f);
                        audio.At("enemy_growl", en.Root.transform.position, en.Pitch * MachineJitter(), 0.9f);
                    }

                    // Hurt flinch + bark on a hull drop (the player's hit landed).
                    if (en.PrevHull >= 0f && e.Hull < en.PrevHull - 0.25f)
                    {
                        en.FlinchUntil = Game.WorldTime + 0.25f;
                        FxDefeat.HitFlash(en.Root, 1f); // #2154: the hit reads on the body
                        audio.At("enemy_hurt", en.Root.transform.position, en.Pitch * MachineJitter(), 0.9f);
                    }

                    // #2278: a shock-glove push dazes it — a dizzy cue as it starts; meanwhile it neither shoots nor claws.
                    if (e.Staggered && !en.PrevStaggered)
                    {
                        audio.At("glove_stagger", en.Root.transform.position, en.IsBandit ? Random.Range(0.95f, 1.08f) : 0.85f, 0.8f);
                    }

                    // Hostile attack (throttled). Hovering drones snipe with a red laser from afar; ground
                    // robots only claw in melee range. Suppressed entirely once the player is aboard the ship —
                    // they've broken off pursuit, so no laser bolts or claw swipes follow them inside.
                    if (hostile && !playerAboard && !e.Staggered && Game.WorldTime >= en.NextAttack)
                    {
                        if (en.IsDrone)
                        {
                            if (toPlayer.sqrMagnitude < DroneFireRange * DroneFireRange && CanSeePlayer(scenePos))
                            {
                                en.NextAttack = Game.WorldTime + Random.Range(0.7f, 1.3f);
                                en.AttackUntil = Game.WorldTime + 0.18f; // brief charge/recoil tic
                                FireDroneLaser(en, audio);
                            }
                        }
                        else if (en.IsGunner)
                        {
                            // Bandit gunner: tracer shots at aura range (cosmetic — the server aura damages).
                            if (toPlayer.sqrMagnitude < BanditGunFireRange * BanditGunFireRange && CanSeePlayer(scenePos))
                            {
                                en.NextAttack = Game.WorldTime + Random.Range(0.8f, 1.5f);
                                en.AttackUntil = Game.WorldTime + 0.2f;
                                FireDroneLaser(en, audio);
                            }
                        }
                        else if (en.Spider == null && en.Guardian is not { Shoots: true } // #3096: the tank spider never claws
                            && toPlayer.sqrMagnitude < (en.Guardian?.Key == EnemyCatalog.Legionary ? 11f : 7f)) // #4449: the spear reaches a quarter further
                        {
                            en.NextAttack = Game.WorldTime + Random.Range(1.4f, 2.8f);
                            en.AttackUntil = Game.WorldTime + 0.35f;
                            audio.At("enemy_attack", en.Root.transform.position, en.Pitch * MachineJitter());
                        }
                    }
                }

                en.PrevHull = e.Hull;
                en.PrevStaggered = e.Staggered;
                if (e.Staggered)
                {
                    // #2278: stars circle a dazed bandit's head; a dazed machine fizzes with sparks instead.
                    FxShots.Daze(en.Root.transform.position + (Vector3.up * (en.IsDrone ? 0.8f : en.IsBandit ? BanditDazeHeight(en) : 2.15f)), 0.32f,
                        robot: !en.IsBandit, ref en.NextDazeSpark);
                }

                // Floating health bar over machines + bandits (#692); also attributes hull drops to the
                // local player's latest shot for the crosshair hit marker. Same fade band as NPC nameplates.
                EnemyHealthBars.Push(Game, cam, e.Id, en.Root.transform.position + Vector3.up * (en.IsBandit ? BanditHeadTop + 0.1f : 2.1f),
                    e.Hull, e.HullMax, friendly: false, fadeStart: 18f, fadeEnd: 28f, occlude: true); // #2531
            }

            TickGuardianGiants(); // #3676

            // Remove enemies whose entity is gone (killed / out of range).
            if (_enemies.Count > seen.Count)
            {
                var stale = _staleScratch;
                stale.Clear();
                foreach (var id in _enemies.Keys)
                {
                    if (!seen.Contains(id))
                    {
                        stale.Add(id);
                    }
                }

                foreach (var id in stale)
                {
                    Destroy(_enemies[id].Root);
                    _enemies.Remove(id);
                    EnemyHealthBars.Forget(id);
                }
            }
        }

        // #2154: enemies already handed to a defeat effect, with when — skipped by the list sync for a moment.
        private readonly System.Collections.Generic.Dictionary<string, float> _gone = new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>The fallen enemy's defeat, kid-friendly (#2154, docs/user/PARENTS.md): a machine falls apart into
        /// its cube parts with sparks and little bolts; a bandit is chased away — it beams out in a rising teleport
        /// column, never "dies". Used to be a death bark while the body simply vanished on the next list.</summary>
        private void OnDefeated(BlocksBeyondTheStars.Networking.Messages.PlanetEnemyDefeated m)
        {
            if (!_enemies.TryGetValue(m.Id, out var en))
            {
                return;
            }

            _enemies.Remove(m.Id);
            EnemyHealthBars.NoteDefeated(Game, m.Id); // the killing blow's tick: no list ever shows this hull empty
            EnemyHealthBars.Forget(m.Id);
            _gone[m.Id] = Time.time;
            if (en.IsBandit)
            {
                var root = en.Root;
                FxDefeat.BeamOut(root, new Color(0.55f, 0.8f, 1f), () =>
                {
                    if (root != null)
                    {
                        Destroy(root);
                    }
                });
                return;
            }

            if (en.Spider != null)
            {
                TankSpiderDefeated(en); // #3096: it bursts or, shot in time, only pops
                return;
            }

            ClientAudio.Instance?.At("enemy_die", en.Root.transform.position, en.Pitch * MachineJitter());
            FxDefeat.BreakApart(en.Root, new Color(1f, 0.75f, 0.35f), robot: true);
            Destroy(en.Root);
        }

        /// <summary>A base sentry fired (#1214) — purely cosmetic. The damage is server-authoritative and
        /// already carried by the enemy broadcasts, so a tracer that arrives late (or is dropped, or whose
        /// target has already despawned) costs nothing: it is simply not drawn.</summary>
        private void OnSentryShot(BlocksBeyondTheStars.Networking.Messages.SentryShot m)
        {
            // The barrel in the scene: nearest the player across the world's seam, like the bodies the tracer ends on.
            var muzzle = Game.ScenePos(m.X, m.Y, m.Z);
            if (!SentryShotEnd(m, muzzle, out var hit, out bool impact))
            {
                return;
            }

            _weapons ??= FindAnyObjectByType<WeaponFx>();
            // The cyan the base machinery uses, not the enemies' red — or (#3398) the colour of the weapon a hunter robot fights with.
            var tracer = m.ColorRgb != 0
                ? new Color(((m.ColorRgb >> 16) & 0xFF) / 255f, ((m.ColorRgb >> 8) & 0xFF) / 255f, (m.ColorRgb & 0xFF) / 255f)
                : new Color(0.45f, 0.92f, 1f);
            _weapons?.Shoot(muzzle, hit, tracer, impact);
            ClientAudio.Instance?.At("sentry_shot", muzzle, 1f);
        }

        /// <summary>Where the tracer of a <see cref="BlocksBeyondTheStars.Networking.Messages.SentryShot"/> ends, false
        /// when there is nothing to draw. A shot with a target ends on that body. A shot with none (#4523, the Guardian
        /// speeder's laser fired into the open) carries its own end relative to the barrel; <paramref name="impact"/> is
        /// then only set when the beam ends on a block instead of fading at the end of the weapon's reach.</summary>
        private bool SentryShotEnd(BlocksBeyondTheStars.Networking.Messages.SentryShot m, Vector3 muzzle, out Vector3 hit, out bool impact)
        {
            impact = true;
            if (m.Free)
            {
                hit = muzzle + new Vector3(m.EndX - m.X, m.EndY - m.Y, m.EndZ - m.Z);
                impact = m.EndsOnBlock;
                return true;
            }

            // #1699: a sentry also answers hostile WILDLIFE, and animals live in the creature list rather than in
            // this view's enemy dictionary — resolve the tracer's far end from whichever holds it.
            if (_enemies.TryGetValue(m.TargetId, out var target))
            {
                hit = target.Root.transform.position;
                return true;
            }

            if (FindCreatureScenePos(m.TargetId) is { } creaturePos)
            {
                hit = creaturePos;
                return true;
            }

            hit = default;
            return false;
        }

        /// <summary>Scene position of a live creature by id, or null when the id is not one (#1699). Reads the
        /// same snapshot <see cref="CreatureView"/> draws from, so the tracer lands on the body the player
        /// sees; a target that has already despawned simply gets no tracer.</summary>
        private Vector3? FindCreatureScenePos(string id)
        {
            foreach (var c in Game.Creatures)
            {
                if (c.Id == id)
                {
                    return Game.ScenePos(c.X, c.Y, c.Z);
                }
            }

            return null;
        }

        /// <summary>Whether a ranged attacker at <paramref name="shooter"/> has a clear sight line to the
        /// player's chest (#1004). The server gates its hunt lock AND its damage on line-of-sight, so a
        /// player who ducks into a cave takes no hits — but the ranged fire effect used to key on range
        /// alone, so a drone hovering outside visibly sniped them straight through the rock. Mirrors the
        /// server's sight rule: a non-air block whose definition is missing or <c>Solid</c> occludes, and
        /// so do water/lava; endpoint cells are skipped (the bodies aren't occluders).</summary>
        private bool CanSeePlayer(Vector3 shooter)
        {
            if (Game?.World == null)
            {
                return true; // no world to sample — keep the effect rather than silently muting combat
            }

            Vector3 chest = Game.PlayerPosition + Vector3.up * 0.9f; // where the beam aims
            return SightLine.Clear(IsSightBlockingCell, IsFluidCell,
                BlocksBeyondTheStars.Shared.World.WorldConstants.FluidSightRange,
                shooter.x, shooter.y, shooter.z, chest.x, chest.y, chest.z);
        }

        /// <summary>Sight-blocking test for one world cell — the client twin of the server's sight march.
        /// <c>GetBlock</c> canonicalises seam coordinates and reads unloaded chunks as air (clear), which is
        /// the right lenient default for a cosmetic effect. Fluids are NOT counted here since #1698: they no
        /// longer wall sight off, they spend it — see <see cref="IsFluidCell"/>.</summary>
        private bool IsSightBlockingCell(int wx, int wy, int wz)
        {
            var id = Game.World.GetBlock(wx, wy, wz);
            if (id.IsAir)
            {
                return false;
            }

            var def = Game.Content?.BlockById(id);
            return def == null || def.Solid;
        }

        /// <summary>Whether a cell is water or lava — murk that a sightline can cross a few cells of before it
        /// closes (#1698), rather than a wall. Client twin of the server's fluid test.</summary>
        private bool IsFluidCell(int wx, int wy, int wz)
        {
            var id = Game.World.GetBlock(wx, wy, wz);
            return !id.IsAir && Game.Content?.BlockById(id) is { Key: "water" or "lava" };
        }

        /// <summary>A ranged attacker's shot: a short laser beam to the player (with a little scatter) plus the
        /// attack zap. The scan-drone fires a red bolt from its sensor eye; a bandit gunner fires a cold blue one
        /// from its blaster muzzle. Cosmetic only — the server's proximity aura applies the actual damage, so this
        /// is a render-side mirror of the space <c>UpdateHostileFire</c> tracers.</summary>
        private void FireDroneLaser(Entry en, ClientAudio audio)
        {
            audio?.At("enemy_attack", en.Root.transform.position, en.Pitch * MachineJitter());

            _weapons ??= FindAnyObjectByType<WeaponFx>();
            if (_weapons == null || Game == null)
            {
                return;
            }

            // Muzzle (world space): the bandit's blaster tip in its weapon hand (#3094: the human rig's held gun), the tip of a
            // robot's laser or rifle (#4373), or the drone's glowing eye. Aim at the player's chest with slight scatter.
            Vector3 muzzle = en.Bandit != null ? BanditMuzzle(en)
                : en.Guardian != null ? GuardianMuzzle(en)
                : en.Body.TransformPoint(new Vector3(0f, -0.02f, 0.26f));
            Vector3 target = Game.PlayerPosition + Vector3.up * 0.9f
                + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.2f, 0.2f), Random.Range(-0.3f, 0.3f));
            _weapons.Shoot(muzzle, target, ShotColorOf(en));
        }

        /// <summary>A hovering scan-drone: a gentle bob + a slow scanning yaw; no limbs to pose.</summary>
        private void AnimateDrone(Entry en)
        {
            float pitch = Mathf.Sin((Game.WorldTime + en.Seed) * 2f) * 4f;
            if (Game.WorldTime < en.AttackUntil)
            {
                pitch -= 12f; // a brief nose-up recoil kick when it fires
            }

            en.Body.localRotation = Quaternion.Euler(pitch, (Game.WorldTime * 50f) % 360f, 0f);
        }

        /// <summary>Drives the stalk/attack/flinch pose from movement + state (no Animator — procedural).</summary>
        private void Animate(Entry en, float speed, bool hostile)
        {
            if (en.IsDrone)
            {
                AnimateDrone(en);
                return;
            }

            if (en.Bandit != null)
            {
                AnimateBandit(en, hostile); // #3094: a robber is a person on the human rig (WorldEntities.Bandits.cs)
                return;
            }

            float moving = Mathf.Clamp01(speed / 2.5f);
            en.WalkPhase += Game.WorldDeltaTime * (3f + speed * 1.6f);
            float t = Game.WorldTime + en.Seed;

            float swing = Mathf.Sin(en.WalkPhase) * Mathf.Lerp(4f, 38f, moving);
            float armL = -swing, armR = swing, legL = swing, legR = -swing;
            float bodyPitch = Mathf.Lerp(10f, 18f, moving); // the machines stalk hunched
            float headYaw = moving < 0.05f ? Mathf.Sin(t * 0.6f) * 18f : 0f; // slow menacing look-around

            if (hostile)
            {
                // Arms raised, claws forward when hunting.
                armL = Mathf.Min(armL, -28f) - 14f;
                armR = Mathf.Min(armR, -28f) - 14f;
            }

            if (Game.WorldTime < en.AttackUntil)
            {
                // Claw swipe: the right arm whips from raised to a downward slash.
                float k = 1f - (en.AttackUntil - Game.WorldTime) / 0.35f;
                armR = Mathf.Lerp(-130f, 45f, Mathf.SmoothStep(0f, 1f, k));
                bodyPitch += 8f * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI); // lunge into the swipe
            }

            if (Game.WorldTime < en.FlinchUntil)
            {
                bodyPitch -= 14f; // recoil back when hit
            }

            en.ArmL.localRotation = Quaternion.Euler(armL, 0f, -12f);
            en.ArmR.localRotation = Quaternion.Euler(armR, 0f, 12f);
            en.LegL.localRotation = Quaternion.Euler(legL, 0f, 0f);
            en.LegR.localRotation = Quaternion.Euler(legR, 0f, 0f);
            en.Body.localRotation = Quaternion.Euler(bodyPitch, 0f, 0f);
            en.Head.localRotation = Quaternion.Euler(-bodyPitch * 0.6f, headYaw, 0f); // head counteracts the hunch
            PoseGuardian(en, hostile); // #4373: the arms on the weapon, a flier's legs, a beaten training robot's hanging head

            // #3095: left alone, a robot looks at its hands, rolls its shoulders or scans around now and then.
            ApplyRobotIdle(en, moving < 0.05f && !hostile && Game.WorldTime >= en.AttackUntil && Game.WorldTime >= en.FlinchUntil);
        }

        /// <summary>#3032: a still model of a planet enemy for the Codex portrait (<see cref="EnemyPortraitRig"/>) — the very
        /// builders of the live ones, with a fixed id so the look never changes — under <paramref name="parent"/>.</summary>
        internal static GameObject BuildPortraitModel(string enemyKey, Transform parent)
        {
            const string id = "codex-portrait";
            var en = enemyKey switch
            {
                EnemyCatalog.ScanDrone => BuildDrone(id, parent),
                EnemyCatalog.ScanDroneCommander => BuildDrone(id, parent, commander: true), // #4449
                EnemyCatalog.TankSpider => BuildTankSpider(id, parent), // #3096
                EnemyCatalog.Bandit => BuildBandit(id, null, parent, gunner: false),
                EnemyCatalog.BanditGunner => BuildBandit(id, null, parent, gunner: true),
                _ => Build(id, parent, enemyKey), // the robots: the plain one, its variants (#4373) and the hunter
            };
            return en.Root;
        }

        /// <summary>Builds the blocky alien fiend: hunched textured torso, horned head with glowing eyes,
        /// clawed arms and digitigrade legs hanging from animation pivots. Per-enemy size/pitch variation.
        /// <para>#3032: the hunter (the server's <c>AlienMonster</c>, "the toughest Guardian on the
        /// ground") was the same robot with a random size; it now stands a head taller in heavier armour — shoulder
        /// plates, a reactor on its back, one wide visor instead of the three eyes and blades along its forearms.</para>
        /// <para>#4373: <paramref name="key"/> is the robot's enemy key: every variant is this body in its own plates
        /// (<see cref="SkinOf"/>) with its own extras and weapon (<see cref="DressGuardian"/>).</para></summary>
        private static Entry Build(string id, Transform parent, string key)
        {
            var skin = SkinOf(key);
            int h = Hash(id);
            float size = RobotSize(h, key);
            var en = new Entry
            {
                Seed = (h & 0x3ff) * 0.137f,
                Pitch = 0.85f + ((h >> 5) % 17) / 17f * 0.35f,    // 0.85..1.2 voice variation
                Idle = new RobotIdle(h),                           // #3095: its own rhythm of idle fidgets
            };

            var root = new GameObject(key == EnemyCatalog.Hunter ? "Hunter" : "Enemy");
            root.transform.SetParent(parent, true); // under the game root → not leaked into menus/editors
            root.transform.localScale = Vector3.one * size;
            en.Root = root;

            // Body pivot at the hip so the hunch pitches the whole torso.
            en.Body = Pivot(root.transform, new Vector3(0f, 0.95f, 0f));
            Cube(en.Body, "Torso", new Vector3(0f, 0.32f, 0f), new Vector3(0.62f, 0.7f, 0.42f), skin.Plates);
            Cube(en.Body, "Pelvis", new Vector3(0f, -0.06f, 0f), new Vector3(0.5f, 0.24f, 0.36f), skin.Joints);
            bool bareBack = key == EnemyCatalog.GuardianJetpack || key == EnemyCatalog.TrainingGuardian; // a pack, a target
            if (!bareBack)
            {
                // Dorsal spikes along the back.
                Cube(en.Body, "Spike1", new Vector3(0f, 0.62f, -0.18f), new Vector3(0.1f, 0.22f, 0.1f), skin.Trim);
                Cube(en.Body, "Spike2", new Vector3(0f, 0.44f, -0.24f), new Vector3(0.08f, 0.18f, 0.08f), skin.Trim);
            }

            // Head on the body so it hunches with it; horns + a row of glowing eyes. An antenna or a crown takes the horns' place.
            en.Head = Pivot(en.Body, new Vector3(0f, 0.78f, 0.08f));
            Cube(en.Head, "Skull", new Vector3(0f, 0.1f, 0f), new Vector3(0.4f, 0.34f, 0.4f), skin.Plates);
            Cube(en.Head, "Jaw", new Vector3(0f, -0.06f, 0.12f), new Vector3(0.3f, 0.12f, 0.24f), skin.Joints);
            if (!bareBack && key != EnemyCatalog.CoreGuard && key != EnemyCatalog.ArchiveGuard // #4448: its crown band stands there
                && key != EnemyCatalog.Legionary) // #4449: it wears bigger golden horns (DressLegionary)
            {
                Cube(en.Head, "HornL", new Vector3(-0.16f, 0.3f, -0.04f), new Vector3(0.08f, 0.22f, 0.08f), skin.Trim);
                Cube(en.Head, "HornR", new Vector3(0.16f, 0.3f, -0.04f), new Vector3(0.08f, 0.22f, 0.08f), skin.Trim);
            }

            var eyes = AddRobotEyes(en.Head, key);

            // Clawed arms from shoulder pivots on the body, digitigrade legs from hip pivots on the root (they carry the body).
            en.ArmL = BuildRobotArm(en.Body, -0.4f, skin);
            en.ArmR = BuildRobotArm(en.Body, 0.4f, skin);
            en.LegL = BuildRobotLeg(root.transform, -0.18f, skin);
            en.LegR = BuildRobotLeg(root.transform, 0.18f, skin);
            DressGuardian(en, key, skin, eyes);
            return en;
        }

        private static Transform BuildRobotArm(Transform body, float x, GuardianSkin skin)
        {
            var arm = Pivot(body, new Vector3(x, 0.55f, 0f));
            Cube(arm, "ArmMesh", new Vector3(0f, -0.3f, 0f), new Vector3(0.16f, 0.62f, 0.16f), skin.Plates);
            Cube(arm, "Claw", new Vector3(0f, -0.66f, 0.06f), new Vector3(0.14f, 0.16f, 0.22f), skin.Trim);
            return arm;
        }

        private static Transform BuildRobotLeg(Transform root, float x, GuardianSkin skin)
        {
            var leg = Pivot(root, new Vector3(x, 0.95f, 0f));
            Cube(leg, "Thigh", new Vector3(0f, -0.28f, 0.04f), new Vector3(0.2f, 0.5f, 0.22f), skin.Plates);
            Cube(leg, "Shin", new Vector3(0f, -0.68f, -0.06f), new Vector3(0.16f, 0.4f, 0.16f), skin.Joints);
            Cube(leg, "Foot", new Vector3(0f, -0.9f, 0.08f), new Vector3(0.2f, 0.1f, 0.3f), skin.Trim);
            return leg;
        }

        /// <summary>Per-individual size from the id: a "bell" ±30 % (matching the fauna variance), so a pack reads as a mix of
        /// runts and big ones, most near the normal size; the hunter (#3032) a head taller than any robot, with little spread —
        /// and so the rare variants (#4374–#4376): the core's guard tall, the jetpack and the training robot about normal.</summary>
        private static float RobotSize(int h, string key)
        {
            uint uh = (uint)h;
            float sa = (uh & 0xFF) / 255f, sb = ((uh >> 8) & 0xFF) / 255f;
            float bell = ((sa + sb) * 0.5f) - 0.5f;
            return key switch
            {
                EnemyCatalog.Hunter or EnemyCatalog.Legionary => 1.25f + (bell * 0.2f), // #4449: the legionary is a hunter
                EnemyCatalog.CoreGuard or EnemyCatalog.ArchiveGuard => 1.15f + (bell * 0.08f), // #4448: as tall as the core's guard
                EnemyCatalog.GuardianJetpack or EnemyCatalog.TrainingGuardian => 1f + (bell * 0.1f),
                _ => 1f + (bell * 2f * 0.30f), // ~0.7..1.3, centred 1.0
            };
        }

        /// <summary>The robot's row of three red sensor eyes — or, on the hunter (#3032), one wide visor under a crest, on the
        /// jetpack robot (#4374) two visor slits. Returns the pivot they sit on (a robot that is down has them off).</summary>
        private static Transform AddRobotEyes(Transform head, string key)
        {
            var eyes = Pivot(head, Vector3.zero);
            if (key == EnemyCatalog.Hunter || key == EnemyCatalog.Legionary) // #4449: the legionary keeps the hunter's visor
            {
                Cube(eyes, "Visor", new Vector3(0f, 0.14f, 0.2f), new Vector3(0.34f, 0.07f, 0.03f), _eyeMat);
                Cube(head, "Crest", new Vector3(0f, 0.3f, -0.02f), new Vector3(0.06f, 0.1f, 0.34f), _hideDarkMat);
                return eyes;
            }

            if (key == EnemyCatalog.GuardianJetpack)
            {
                Cube(eyes, "SlitHigh", new Vector3(0f, 0.17f, 0.2f), new Vector3(0.32f, 0.04f, 0.03f), _eyeMat);
                Cube(eyes, "SlitLow", new Vector3(0f, 0.09f, 0.2f), new Vector3(0.24f, 0.03f, 0.03f), _eyeMat);
                return eyes;
            }

            Cube(eyes, "EyeL", new Vector3(-0.1f, 0.12f, 0.2f), new Vector3(0.09f, 0.06f, 0.03f), _eyeMat);
            Cube(eyes, "EyeR", new Vector3(0.1f, 0.12f, 0.2f), new Vector3(0.09f, 0.06f, 0.03f), _eyeMat);
            Cube(eyes, "EyeC", new Vector3(0f, 0.2f, 0.2f), new Vector3(0.06f, 0.05f, 0.03f), _eyeMat);
            return eyes;
        }

        /// <summary>#3032: the hunter's armour — shoulder plates, a glowing reactor on the back, blades along the forearms (not
        /// for the legionary, #4449, which carries the Guardian spear instead).</summary>
        private static void AddHunterArmour(Entry en, bool blades = true)
        {
            Cube(en.Body, "ShoulderL", new Vector3(-0.42f, 0.66f, 0f), new Vector3(0.3f, 0.14f, 0.36f), _hideDarkMat);
            Cube(en.Body, "ShoulderR", new Vector3(0.42f, 0.66f, 0f), new Vector3(0.3f, 0.14f, 0.36f), _hideDarkMat);
            Cube(en.Body, "Reactor", new Vector3(0f, 0.4f, -0.27f), new Vector3(0.3f, 0.3f, 0.12f), _hideDarkMat);
            Cube(en.Body, "ReactorCore", new Vector3(0f, 0.4f, -0.34f), new Vector3(0.14f, 0.14f, 0.04f), _eyeMat);
            if (!blades)
            {
                return;
            }

            Cube(en.ArmL, "BladeL", new Vector3(-0.1f, -0.42f, 0.08f), new Vector3(0.04f, 0.42f, 0.1f), _clawMat);
            Cube(en.ArmR, "BladeR", new Vector3(0.1f, -0.42f, 0.08f), new Vector3(0.04f, 0.42f, 0.1f), _clawMat);
        }

        /// <summary>Builds the flying scan-drone (P4): a small dark hovering pod with a single glowing RED
        /// scanner eye and three sensor fins — the ground counterpart of the space UFO. Dummy limb pivots keep
        /// the shared <see cref="Animate"/> null-safe (drones skip limb posing). The pod is grey plating and
        /// vanished against grey asteroid rock (#1840), so it also carries self-lit red accents (same unlit
        /// <see cref="_eyeMat"/> — red is the Guardian colour, never blue): an equatorial threat strip that
        /// reads from every side, caps on the three fin tips, an emitter under the belly and a wider eye. The one blue
        /// machine is the exception that proves the rule (#3295): the player's own friendly hunter robot — a companion,
        /// drawn by <c>CreatureBuilder.Robot</c>, never by this enemy view — wears the hunter's armour with LIGHT-blue
        /// lights (#7FE8FF), clearly apart from the robbers' #4dadff, so an enemy machine is still red without exception.</summary>
        private static Entry BuildDrone(string id, Transform parent, bool commander = false)
        {
            EnsureMaterials();
            int h = Hash(id);
            float size = 0.7f + ((h & 0xFF) / 255f) * 0.2f; // 0.7..0.9 — smaller than the ground robot
            var en = new Entry
            {
                Seed = (h & 0x3ff) * 0.137f,
                Pitch = 1.1f + ((h >> 5) % 17) / 17f * 0.3f,
                IsDrone = true,
            };

            var root = new GameObject(commander ? "ScanDroneCommander" : "ScanDrone");
            root.transform.SetParent(parent, true);
            root.transform.localScale = Vector3.one * size * (commander ? 1.4f : 1f); // #4449: the commander about 1.4 times
            en.Root = root;

            var skin = commander ? SkinOf(EnemyCatalog.ScanDroneCommander) : null; // #4449: its darker plates
            en.Body = Pivot(root.transform, new Vector3(0f, 0.5f, 0f));
            Cube(en.Body, "Pod", new Vector3(0f, 0f, 0f), new Vector3(0.5f, 0.34f, 0.5f), skin != null ? skin.Plates : _hideMat);
            Cube(en.Body, "Underside", new Vector3(0f, -0.18f, 0f), new Vector3(0.3f, 0.12f, 0.3f), skin != null ? skin.Joints : _hideDarkMat);
            if (skin != null)
            {
                AddCommanderEyeAndWings(en.Body, skin); // #4449: one huge round eye, long wings instead of the side fins
            }
            else
            {
                Cube(en.Body, "Eye", new Vector3(0f, -0.02f, 0.26f), new Vector3(0.24f, 0.1f, 0.06f), _eyeMat); // red scanner (wider since #1840)
                Cube(en.Body, "FinL", new Vector3(-0.34f, 0.04f, 0f), new Vector3(0.2f, 0.05f, 0.16f), _clawMat);
                Cube(en.Body, "FinR", new Vector3(0.34f, 0.04f, 0f), new Vector3(0.2f, 0.05f, 0.16f), _clawMat);
                Cube(en.Body, "FinCapL", new Vector3(-0.45f, 0.04f, 0f), new Vector3(0.04f, 0.06f, 0.17f), _eyeMat);
                Cube(en.Body, "FinCapR", new Vector3(0.45f, 0.04f, 0f), new Vector3(0.04f, 0.06f, 0.17f), _eyeMat);
            }

            Cube(en.Body, "FinB", new Vector3(0f, 0.04f, -0.34f), new Vector3(0.16f, 0.05f, 0.2f), _clawMat);

            // #1840: self-lit red accents so the grey pod never disappears against grey asteroid rock. All on
            // the body pivot, so they bob and yaw with it. The strip pokes 0.01 out of the pod on every side
            // at mid-height (visible from any angle); the caps sit just past the fin tips; the emitter hangs
            // below the underside block.
            Cube(en.Body, "ThreatStrip", new Vector3(0f, 0f, 0f), new Vector3(0.52f, 0.03f, 0.52f), _eyeMat);
            Cube(en.Body, "FinCapB", new Vector3(0f, 0.04f, -0.45f), new Vector3(0.17f, 0.06f, 0.04f), _eyeMat);
            Cube(en.Body, "Emitter", new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.12f, 0.12f), _eyeMat);

            en.Head = en.Body; // the eye sits on the body
            // Dummy limb pivots so the shared Animate() never null-refs (drones skip limb posing).
            en.ArmL = Pivot(root.transform, Vector3.zero);
            en.ArmR = Pivot(root.transform, Vector3.zero);
            en.LegL = Pivot(root.transform, Vector3.zero);
            en.LegR = Pivot(root.transform, Vector3.zero);
            return en;
        }

        // LitColor's shader DEFAULTS are _Floor 0.35 / _Fill 0 — every other humanoid/creature material in
        // the game runs at 0.62 / 0.3 (see PlayerAvatar.AvatarFloor); without this lift, bandits and
        // Guardians rendered ~2× darker than everyone else on their shadow side (#711).
        private const float EntityFloor = 0.62f;
        private const float EntityFill = 0.3f;

        /// <summary>Applies the shared ambient floor + fill to a LitColor material (no-op on the Unlit fallback).</summary>
        private static Material WithFill(Material m)
        {
            if (m.HasProperty("_Floor"))
            {
                m.SetFloat("_Floor", EntityFloor);
                m.SetFloat("_Fill", EntityFill);
            }

            return m;
        }

        private static Transform Pivot(Transform parent, Vector3 localPos)
        {
            var t = new GameObject("Pivot").transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        private static void Cube(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col); // visual only — the server owns combat/positions
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>Shared materials for the Guardian robot (story retheme): grey circuit-plated armour (lit +
        /// tinted, casts shadows via LitColor's URP pass), darker joints, mid-grey metal trim (the limbs,
        /// antennae + feet that used to be bone/horn), and unlit glowing RED sensor "eyes" — the three red
        /// lights the settlers fear. The <c>enemy_robot</c> tile (#1338) carries the plating look AND its
        /// brightness: unlike <c>CreatureBuilder</c>, this loader does not lift tiles toward white, so the
        /// tile is authored at its final greys and the plating tint stays near 1. Before #1337 the plating
        /// was a flat 0.13 tint — on screen an 8–18 % black silhouette that vanished against dark ground
        /// and the night sky. Without the tile (a stripped build) the same greys are used flat.</summary>
        private static void EnsureMaterials()
        {
            if (_hideMat != null)
            {
                return;
            }

            var lit = Shader.Find("BlocksBeyondTheStars/LitColor") ?? Shader.Find("Unlit/Color");
            var unlit = Shader.Find("Unlit/Color") ?? lit;
            var plateTex = ModelKit.LoadTex("enemy_robot"); // circuit-plating tile (flat dark grey if absent)
            bool tiled = plateTex != null;
            var plating = tiled ? new Color(0.95f, 0.95f, 0.97f) : new Color(0.40f, 0.41f, 0.44f); // dark-grey plates (tile shows through)
            var joints = tiled ? new Color(0.55f, 0.55f, 0.58f) : new Color(0.22f, 0.22f, 0.25f);  // near-black joints keep the two-tone
            _hideMat = WithFill(new Material(lit) { color = ShaderColor.Srgb(plating) });
            _hideDarkMat = WithFill(new Material(lit) { color = ShaderColor.Srgb(joints) });
            if (tiled)
            {
                _hideMat.mainTexture = plateTex;
                _hideDarkMat.mainTexture = plateTex;
            }

            _clawMat = WithFill(new Material(lit) { color = ShaderColor.Srgb(new Color(0.52f, 0.54f, 0.58f)) }); // plain metal trim / antennae / feet
            _eyeMat = new Material(unlit) { color = ShaderColor.Srgb(new Color(1f, 0.18f, 0.14f)) };             // glowing red sensors (bloom picks it up)
        }

        private static int Hash(string id)
        {
            int h = 0;
            foreach (char c in id ?? string.Empty)
            {
                h = h * 31 + c;
            }

            return h & 0x7fffffff;
        }

        /// <summary>Per-utterance pitch jitter (#876) — subtler than the fauna's (machines are more
        /// uniform), but enough that repeated growls/zaps stop sounding bit-identical.</summary>
        private static float MachineJitter() => Random.Range(0.95f, 1.05f);

        private void OnDestroy()
        {
            if (_subscribed && Game?.Network != null)
            {
                Game.Network.PlanetEnemyDefeated -= OnDefeated;
                Game.Network.SentryShotReceived -= OnSentryShot;
                Game.Network.WorldFxReceived -= OnWorldFx;
                Game.Network.BlockChanged -= OnGiantBlockChanged;
                Game.Network.WorldFxReceived -= OnGiantWorldFx;
                Game.Network.WorldFxReceived -= OnThrownBlockFx;
                Game.Network.WorldFxReceived -= OnBlastCubeFx;
                Game.Network.WorldFxReceived -= OnArrestFx;
            }

            DisposeGuardianGiants();
        }
    }
}
