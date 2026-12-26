// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4373–#4376 (after Justus' drawings): the Guardian robots' variants. All of them are the one robot body of
    /// <see cref="Build"/>; this file gives each its plates, its extras and the weapon that belongs to its look:
    /// <list type="bullet">
    /// <item>the plain robot — grey — with the Guardian sword <b>or</b> the Guardian laser, the very models the player holds,
    /// their lights red where the player's glow blue (#4502);</item>
    /// <item>the jetpack robot (the Boarding Guardian, #4447) — light turquoise with red stripes, two red visor slits, an antenna,
    /// a jetpack with a flame while it flies and a turquoise rifle;</item>
    /// <item>the core's guard — near-black with golden trim and a golden crown of three prongs, its rifle trimmed in gold;</item>
    /// <item>the Archive Guardian (#4448) — the core's guard with the crown's band and jewel but no prongs;</item>
    /// <item>the training robot — white with red stripes, a target on its antenna and on its back, and a white rifle.</item>
    /// </list>
    /// What a robot does comes from the server (<see cref="NetCombatEntity.Pose"/>, <see cref="NetCombatEntity.Hostile"/>);
    /// the shots drawn here are cosmetic like every other machine's.
    /// </summary>
    public sealed partial class WorldEntities
    {
        /// <summary>The weapon of a robot variant and what it is doing (null for the hunter and every other machine).</summary>
        private sealed class GuardianRig
        {
            public string Key;
            public GameObject Weapon;    // the held model
            public Transform Hand;       // … and the pivot it hangs on, at the right claw
            public bool Shoots;          // laser or rifle; false = the sword
            public bool TwoHanded;       // a rifle: the left claw holds it too
            public Transform Eyes;       // off while a beaten training robot is down
            public Transform Pack;       // the jetpack
            public ParticleSystem Flame;
            public byte Pose;            // the server's GuardianPose
            public bool Aims;            // it has the player in its sights right now
            public float GunPitch = GunCarryPitch;
            public float Reach;          // how far its shots go (the data's attack range)
        }

        /// <summary>One variant's plates.</summary>
        private sealed class GuardianSkin
        {
            public Material Plates, Joints, Trim, Stripe;
        }

        /// <summary>A carried gun points this far (degrees) to the ground; an aimed one at the player.</summary>
        private const float GunCarryPitch = 32f;

        /// <summary>The flame of the jetpack robot: a hot red-orange, unlike a player's yellow one.</summary>
        private static readonly Color GuardianFlameColor = new Color(1f, 0.42f, 0.16f);

        private static readonly Color GuardianShotColor = new Color(1f, 0.2f, 0.12f);

        /// <summary>The training robot's harmless light flash: pale, not the machines' angry red.</summary>
        private static readonly Color TrainingShotColor = new Color(1f, 0.86f, 0.82f);

        private static readonly Dictionary<string, GuardianSkin> _guardianSkins = new Dictionary<string, GuardianSkin>();
        private static Texture2D _palePlateTex;

        /// <summary>Which robot a machine of the walking kinds is: a variant by its wire key (the core's guard shares the elite
        /// kind with the hunter), else the hunter or the plain robot by its kind.</summary>
        private static string GuardianKeyOf(NetCombatEntity e)
            => !string.IsNullOrEmpty(e.Variant) ? e.Variant
                : e.Kind == "AlienMonster" ? EnemyCatalog.Hunter
                : EnemyCatalog.GuardianRobot;

        // ---------------- The look ----------------

        /// <summary>The plates of a variant (made once, shared by every robot of its kind). The plain robot, the laser robot and
        /// the hunter keep the grey plating.</summary>
        private static GuardianSkin SkinOf(string key)
        {
            EnsureMaterials();
            if (_guardianSkins.TryGetValue(key, out var skin) && skin.Plates != null)
            {
                return skin;
            }

            var red = new Color(0.80f, 0.10f, 0.08f);
            skin = key switch
            {
                EnemyCatalog.GuardianJetpack => NewSkin(new Color(0.14f, 0.62f, 0.62f), new Color(0.05f, 0.28f, 0.30f), new Color(0.56f, 0.90f, 0.86f), red), // #4447: a lighter turquoise
                EnemyCatalog.CoreGuard or EnemyCatalog.ArchiveGuard => NewSkin(new Color(0.22f, 0.22f, 0.26f), new Color(0.12f, 0.12f, 0.15f), new Color(0.95f, 0.72f, 0.20f), red),
                EnemyCatalog.TrainingGuardian => NewSkin(new Color(1f, 1f, 1f), new Color(0.62f, 0.64f, 0.68f), new Color(0.80f, 0.82f, 0.86f), red),
                EnemyCatalog.ScanDroneCommander => NewSkin(new Color(0.30f, 0.31f, 0.34f), new Color(0.15f, 0.15f, 0.17f), new Color(0.40f, 0.41f, 0.45f), red), // #4449: darker than a scan drone
                _ => new GuardianSkin { Plates = _hideMat, Joints = _hideDarkMat, Trim = _clawMat },
            };
            _guardianSkins[key] = skin;
            return skin;
        }

        private static GuardianSkin NewSkin(Color plates, Color joints, Color trim, Color stripe)
        {
            var lit = Shader.Find("BlocksBeyondTheStars/LitColor") ?? Shader.Find("Unlit/Color");
            Material Plain(Color c) => WithFill(new Material(lit) { color = ShaderColor.Srgb(c) });
            var skin = new GuardianSkin { Plates = Plain(plates), Joints = Plain(joints), Trim = Plain(trim), Stripe = Plain(stripe) };
            if (PalePlating() is { } tile)
            {
                skin.Plates.mainTexture = tile;
                skin.Joints.mainTexture = tile;
            }

            return skin;
        }

        /// <summary>The robots' circuit plating lifted to a bright mean (<see cref="CoatBake.Normalize"/>, like the animals'
        /// hides), so a coloured or white plate keeps its colour — the tile itself is authored dark grey. Null without the
        /// tile: the plates are then flat.</summary>
        private static Texture2D PalePlating()
        {
            if (_palePlateTex != null)
            {
                return _palePlateTex;
            }

            byte[] raw = GameTextures.TileBytes("enemy_robot");
            if (raw == null || raw.Length != CoatBake.TileBytes)
            {
                return null;
            }

            _palePlateTex = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                name = "GuardianPalePlating",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
            };
            _palePlateTex.LoadRawTextureData(CoatBake.Normalize(raw));
            _palePlateTex.Apply();
            return _palePlateTex;
        }

        /// <summary>Gives a built robot body its variant's extras and its weapon, and poses it (the Codex portrait is this pose).
        /// The hunter keeps its own armour and its blades.</summary>
        private static void DressGuardian(Entry en, string key, GuardianSkin skin, Transform eyes)
        {
            if (key == EnemyCatalog.Legionary)
            {
                DressLegionary(en, eyes); // #4449: the hunter with golden horns and the Guardian spear (WorldEntities.Commanders.cs)
                return;
            }

            if (key == EnemyCatalog.Hunter)
            {
                AddHunterArmour(en);
                return;
            }

            var rig = new GuardianRig { Key = key, Eyes = eyes, Shoots = key != EnemyCatalog.GuardianRobot };
            en.Guardian = rig;
            switch (key)
            {
                case EnemyCatalog.GuardianJetpack:
                    AddStripes(en, skin);
                    AddAntenna(en.Head, skin, 0.34f);
                    Cube(en.Head, "AntennaTip", new Vector3(0f, 0.64f, -0.06f), new Vector3(0.07f, 0.07f, 0.07f), _eyeMat);
                    AddJetpack(en, rig, skin);
                    GiveRifle(en, rig, "#1f9c9c", "#8fe6dc", "#ff3322"); // #4447: follows the lighter plates
                    break;
                case EnemyCatalog.CoreGuard:
                case EnemyCatalog.ArchiveGuard: // #4448: the core's guard without the crown's three prongs
                    AddCrown(en.Head, skin, prongs: key == EnemyCatalog.CoreGuard);
                    AddGoldTrim(en, skin);
                    GiveRifle(en, rig, "#26262c", "#f2b833", "#ff3322");
                    break;
                case EnemyCatalog.TrainingGuardian:
                    AddStripes(en, skin);
                    AddAntenna(en.Head, skin, 0.26f);
                    AddTarget(en.Head, skin, new Vector3(0f, 0.72f, -0.06f), 0.34f, front: true);
                    AddTarget(en.Body, skin, new Vector3(0f, 0.38f, -0.215f), 0.46f, front: false);
                    GiveRifle(en, rig, "#eceef2", "#b9bec8", "#ffd8d0");
                    break;
                case EnemyCatalog.GuardianLaser:
                    GiveItem(en, rig, HeldItem.Kind.Gun, "guardian_laser", 1.5f);
                    break;
                default:
                    GiveItem(en, rig, HeldItem.Kind.Blade, "guardian_sword", 1.6f);
                    break;
            }

            if (rig.Shoots)
            {
                en.Idle = null; // it has its claws full: no looking at them, no rolling of the shoulders
                HoldGun(en, rig, 6f);
            }
            else
            {
                en.ArmR.localRotation = Quaternion.Euler(-42f, 0f, 12f);
                rig.Hand.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            }
        }

        /// <summary>Red bands round the chest, the arms and the thighs.</summary>
        private static void AddStripes(Entry en, GuardianSkin skin)
        {
            Cube(en.Body, "StripeHigh", new Vector3(0f, 0.52f, 0f), new Vector3(0.635f, 0.07f, 0.435f), skin.Stripe);
            Cube(en.Body, "StripeLow", new Vector3(0f, 0.16f, 0f), new Vector3(0.635f, 0.07f, 0.435f), skin.Stripe);
            foreach (var arm in new[] { en.ArmL, en.ArmR })
            {
                Cube(arm, "ArmStripeHigh", new Vector3(0f, -0.16f, 0f), new Vector3(0.175f, 0.06f, 0.175f), skin.Stripe);
                Cube(arm, "ArmStripeLow", new Vector3(0f, -0.4f, 0f), new Vector3(0.175f, 0.06f, 0.175f), skin.Stripe);
            }

            foreach (var leg in new[] { en.LegL, en.LegR })
            {
                Cube(leg, "LegStripe", new Vector3(0f, -0.3f, 0.04f), new Vector3(0.215f, 0.06f, 0.235f), skin.Stripe);
            }
        }

        private static void AddAntenna(Transform head, GuardianSkin skin, float length)
            => Cube(head, "Antenna", new Vector3(0f, 0.27f + (length * 0.5f), -0.06f), new Vector3(0.035f, length, 0.035f), skin.Trim);

        /// <summary>A round target — red, white, red — that stands off its mount toward the front or the back.</summary>
        private static void AddTarget(Transform parent, GuardianSkin skin, Vector3 at, float width, bool front)
        {
            float off = front ? 0.012f : -0.012f;
            for (int ring = 0; ring < 4; ring++)
            {
                float w = width * (1f - (ring * 0.27f));
                // A cylinder is two units high along its own Y; turned on its side it is a disc that faces Z.
                Part(parent, "Target" + ring, at + new Vector3(0f, 0f, off * ring), new Vector3(w, 0.012f, w),
                    ring % 2 == 0 ? skin.Stripe : skin.Plates, PrimitiveType.Cylinder, new Vector3(90f, 0f, 0f));
            }
        }

        /// <summary>The pack on the back, with two nozzles; its flame comes with the first flight.</summary>
        private static void AddJetpack(Entry en, GuardianRig rig, GuardianSkin skin)
        {
            rig.Pack = Pivot(en.Body, new Vector3(0f, 0.36f, -0.31f));
            Cube(rig.Pack, "Pack", Vector3.zero, new Vector3(0.46f, 0.52f, 0.2f), skin.Joints);
            Cube(rig.Pack, "PackStripe", new Vector3(0f, 0.12f, 0f), new Vector3(0.475f, 0.07f, 0.215f), skin.Stripe);
            Cube(rig.Pack, "TankL", new Vector3(-0.15f, 0.02f, -0.13f), new Vector3(0.13f, 0.44f, 0.1f), skin.Plates);
            Cube(rig.Pack, "TankR", new Vector3(0.15f, 0.02f, -0.13f), new Vector3(0.13f, 0.44f, 0.1f), skin.Plates);
            Cube(rig.Pack, "NozzleL", new Vector3(-0.15f, -0.31f, -0.04f), new Vector3(0.12f, 0.12f, 0.12f), skin.Trim);
            Cube(rig.Pack, "NozzleR", new Vector3(0.15f, -0.31f, -0.04f), new Vector3(0.12f, 0.12f, 0.12f), skin.Trim);
        }

        /// <summary>The golden crown: a band round the skull with a red jewel in front and — with <paramref name="prongs"/>, the
        /// core's guard — three prongs over the eyes, the middle one the tallest. The Archive Guardian (#4448) wears the band alone.</summary>
        private static void AddCrown(Transform head, GuardianSkin skin, bool prongs)
        {
            Cube(head, "CrownBand", new Vector3(0f, 0.29f, 0f), new Vector3(0.44f, 0.08f, 0.44f), skin.Trim);
            Cube(head, "CrownJewel", new Vector3(0f, 0.3f, 0.225f), new Vector3(0.07f, 0.05f, 0.02f), _eyeMat);
            if (!prongs)
            {
                return;
            }

            Cube(head, "ProngL", new Vector3(-0.16f, 0.41f, 0.16f), new Vector3(0.09f, 0.2f, 0.07f), skin.Trim);
            Cube(head, "ProngC", new Vector3(0f, 0.46f, 0.16f), new Vector3(0.1f, 0.3f, 0.07f), skin.Trim);
            Cube(head, "ProngR", new Vector3(0.16f, 0.41f, 0.16f), new Vector3(0.09f, 0.2f, 0.07f), skin.Trim);
        }

        /// <summary>The guard's golden edges: shoulder plates, belt, wrists and knees.</summary>
        private static void AddGoldTrim(Entry en, GuardianSkin skin)
        {
            Cube(en.Body, "ShoulderL", new Vector3(-0.42f, 0.66f, 0f), new Vector3(0.3f, 0.12f, 0.36f), skin.Plates);
            Cube(en.Body, "ShoulderR", new Vector3(0.42f, 0.66f, 0f), new Vector3(0.3f, 0.12f, 0.36f), skin.Plates);
            Cube(en.Body, "ShoulderRimL", new Vector3(-0.42f, 0.6f, 0f), new Vector3(0.32f, 0.04f, 0.38f), skin.Trim);
            Cube(en.Body, "ShoulderRimR", new Vector3(0.42f, 0.6f, 0f), new Vector3(0.32f, 0.04f, 0.38f), skin.Trim);
            Cube(en.Body, "Belt", new Vector3(0f, 0.04f, 0f), new Vector3(0.635f, 0.06f, 0.435f), skin.Trim);
            Cube(en.Body, "ChestRidge", new Vector3(0f, 0.36f, 0.215f), new Vector3(0.06f, 0.5f, 0.03f), skin.Trim);
            foreach (var arm in new[] { en.ArmL, en.ArmR })
            {
                Cube(arm, "Wrist", new Vector3(0f, -0.52f, 0f), new Vector3(0.18f, 0.06f, 0.18f), skin.Trim);
            }

            foreach (var leg in new[] { en.LegL, en.LegR })
            {
                Cube(leg, "Knee", new Vector3(0f, -0.5f, 0.09f), new Vector3(0.17f, 0.1f, 0.14f), skin.Trim);
            }
        }

        // ---------------- The weapons ----------------

        /// <summary>The pivot at the right claw a weapon hangs on.</summary>
        private static Transform WeaponHand(Entry en, GuardianRig rig, float scale)
        {
            rig.Hand = Pivot(en.ArmR, new Vector3(0f, -0.64f, 0.06f));
            rig.Hand.localScale = Vector3.one * scale;
            return rig.Hand;
        }

        /// <summary>A Guardian tool the player can carry too, drawn with its own model (<c>data/items.json</c>) — #4502: with its
        /// lights red (<see cref="EscortGuardLook.RedParts"/>), the core's colour, where the player's own glow blue.</summary>
        private static void GiveItem(Entry en, GuardianRig rig, HeldItem.Kind kind, string itemKey, float scale)
            => rig.Weapon = HeldItem.Build(WeaponHand(en, rig, scale), kind, GuardianShotColor, itemKey: itemKey,
                look: EscortGuardLook.RedParts(HeldItem.ModelResolver?.Invoke(itemKey)));

        /// <summary>The Guardian rifle in the colours of its bearer: body, trim and the glow of the muzzle; the two bands are red
        /// on every one of them.</summary>
        private static void GiveRifle(Entry en, GuardianRig rig, string body, string trim, string glow)
        {
            const string stripe = "#cc1a14";
            rig.TwoHanded = true;
            rig.Weapon = HeldItem.Build(WeaponHand(en, rig, 1.5f), HeldItem.Kind.Gun, GuardianShotColor, look: new List<HeldModelPart>
            {
                Box(0f, 0f, 0.08f, 0.07f, 0.11f, 0.32f, body, HeldMaterials.Metal),                 // receiver
                Box(0f, 0f, 0.00f, 0.078f, 0.118f, 0.03f, stripe, HeldMaterials.Plastic),           // the two red bands
                Box(0f, 0f, 0.15f, 0.078f, 0.118f, 0.03f, stripe, HeldMaterials.Plastic),
                Box(0f, 0.067f, 0.08f, 0.04f, 0.024f, 0.26f, trim, HeldMaterials.Metal),            // sight rail
                Box(0f, 0.02f, 0.35f, 0.036f, 0.036f, 0.24f, "#2a2c31", HeldMaterials.DarkMetal),   // barrel
                Box(0f, 0.02f, 0.45f, 0.062f, 0.062f, 0.035f, trim, HeldMaterials.Metal),           // muzzle ring
                Box(0f, 0.02f, 0.478f, 0.034f, 0.034f, 0.024f, glow, HeldMaterials.Energy, true),
                Box(0f, -0.10f, 0.14f, 0.05f, 0.11f, 0.07f, body, HeldMaterials.Metal),             // power cell
                Box(0f, -0.10f, 0.183f, 0.02f, 0.07f, 0.012f, glow, HeldMaterials.Energy, true),
                Box(0f, -0.10f, -0.03f, 0.05f, 0.13f, 0.06f, "#26282d", HeldMaterials.Rubber),      // grip
                Box(0f, -0.02f, -0.17f, 0.052f, 0.10f, 0.20f, body, HeldMaterials.Metal),           // stock
                Box(0f, -0.02f, -0.275f, 0.058f, 0.12f, 0.02f, trim, HeldMaterials.Metal),
            });
        }

        /// <summary>Both arms on the gun (the laser needs only the right one), the barrel <paramref name="pitch"/> degrees below
        /// level whatever the arm and the hunch do.</summary>
        private static void HoldGun(Entry en, GuardianRig rig, float pitch)
        {
            en.ArmR.localRotation = Quaternion.Euler(-40f, rig.TwoHanded ? -20f : 0f, 0f);
            if (rig.TwoHanded)
            {
                en.ArmL.localRotation = Quaternion.Euler(-66f, 40f, 0f);
            }

            rig.Hand.localRotation = Quaternion.Inverse(en.Body.localRotation * en.ArmR.localRotation) * Quaternion.Euler(pitch, 0f, 0f);
        }

        // ---------------- The live robot ----------------

        /// <summary>Before the pose: what the server says the robot is doing, whom it aims at, its flame — and its shots, at the
        /// reach the enemy data gives it. <paramref name="hostile"/>: it may attack this player under the world's rules (#4668);
        /// a training robot spars either way. Nobody is shot at aboard their own ship, like with every other machine.</summary>
        private void TickGuardian(Entry en, NetCombatEntity e, bool hostile, Vector3 scenePos, Vector3 toPlayer)
        {
            var rig = en.Guardian;
            if (rig == null)
            {
                return;
            }

            rig.Pose = e.Pose;
            if (rig.Eyes.gameObject.activeSelf == (e.Pose == GuardianPose.PoweredDown))
            {
                rig.Eyes.gameObject.SetActive(e.Pose != GuardianPose.PoweredDown);
            }

            if (rig.Pack != null)
            {
                FlyOnItsJetpack(rig);
            }

            if (!rig.Shoots)
            {
                return;
            }

            if (rig.Reach <= 0f)
            {
                rig.Reach = Game.Content?.Enemy(rig.Key).Tier(EnemyTiers.Normal).AttackRange ?? 10f;
            }

            bool fights = (hostile || e.Pose == GuardianPose.Training) && !Game.Aboard && !e.Staggered;
            rig.Aims = fights && toPlayer.sqrMagnitude < (rig.Reach + 2f) * (rig.Reach + 2f);
            float want = GunCarryPitch;
            if (rig.Aims)
            {
                float drop = scenePos.y + 1.3f - (Game.PlayerPosition.y + 0.9f);
                want = Mathf.Clamp(Mathf.Atan2(drop, Mathf.Max(0.5f, toPlayer.magnitude)) * Mathf.Rad2Deg, -55f, 55f);
            }

            rig.GunPitch = Mathf.MoveTowards(rig.GunPitch, want, Game.WorldDeltaTime * 140f);
            if (rig.Aims && Game.WorldTime >= en.NextAttack && toPlayer.sqrMagnitude < rig.Reach * rig.Reach
                && CanSeePlayer(scenePos + (Vector3.up * 1.4f)))
            {
                en.NextAttack = Game.WorldTime + Random.Range(0.8f, 1.4f);
                en.AttackUntil = Game.WorldTime + 0.2f;
                FireDroneLaser(en, ClientAudio.Instance);
            }
        }

        /// <summary>The flame burns while the pack carries the robot (made on the first flight: the effects live in the scene, a
        /// portrait has none).</summary>
        private void FlyOnItsJetpack(GuardianRig rig)
        {
            bool flying = rig.Pose == GuardianPose.Flying;
            if (flying && rig.Flame == null)
            {
                _weapons ??= FindAnyObjectByType<WeaponFx>();
                rig.Flame = _weapons != null ? _weapons.CreateThrustFlame(rig.Pack, new Vector3(0f, -0.4f, -0.04f), GuardianFlameColor) : null;
            }

            WeaponFx.SetThrust(rig.Flame, flying);
        }

        /// <summary>On top of the walk <see cref="Animate"/> just wrote: the arms on the weapon, the legs of a flier, a beaten
        /// training robot's hanging head.</summary>
        private void PoseGuardian(Entry en, bool hostile)
        {
            var rig = en.Guardian;
            if (rig == null)
            {
                return;
            }

            if (rig.Pose == GuardianPose.PoweredDown)
            {
                en.Body.localRotation = Quaternion.Euler(26f, 0f, 0f);
                en.Head.localRotation = Quaternion.Euler(44f, 0f, 0f);
                en.ArmL.localRotation = en.ArmR.localRotation = Quaternion.Euler(-26f, 0f, 0f); // straight down
                en.LegL.localRotation = en.LegR.localRotation = Quaternion.identity;
                rig.Hand.localRotation = Quaternion.Euler(70f, 0f, 0f);
                return;
            }

            if (rig.Pose == GuardianPose.Flying)
            {
                float sway = Mathf.Sin((Game.WorldTime + en.Seed) * 2.4f) * 5f;
                en.LegL.localRotation = Quaternion.Euler(26f + sway, 0f, 0f);
                en.LegR.localRotation = Quaternion.Euler(14f - sway, 0f, 0f);
            }

            if (!rig.Shoots)
            {
                rig.Hand.localRotation = Quaternion.Euler(hostile ? -12f : 28f, 0f, 0f); // raised to fight, low on a walk
                return;
            }

            float lean = Game.WorldTime < en.FlinchUntil ? -8f : rig.Aims ? 5f : 10f;
            float kick = Game.WorldTime < en.AttackUntil ? (en.AttackUntil - Game.WorldTime) / 0.2f : 0f;
            en.Body.localRotation = Quaternion.Euler(lean - (3f * kick), 0f, 0f);
            HoldGun(en, rig, rig.GunPitch - (7f * kick));
        }

        /// <summary>Where a robot's shot starts: the tip of its laser or rifle.</summary>
        private static Vector3 GuardianMuzzle(Entry en)
            => HeldItem.MuzzleOf(en.Guardian.Weapon, out var tip) ? tip : en.Root.transform.position + (Vector3.up * 1.3f);

        /// <summary>The colour of a ranged attacker's shot: human tech reads cold blue, the machines keep the angry red that matches
        /// the space hostiles, and a training robot only flashes pale light.</summary>
        private static Color ShotColorOf(Entry en)
            => en.IsBandit ? BanditEnergyColor
                : en.Guardian?.Key == EnemyCatalog.TrainingGuardian ? TrainingShotColor
                : GuardianShotColor;
    }
}
