// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Guardian train's chase on the client (#4507). The wagons themselves are drawn by <see cref="TrainView"/> (a dark,
    /// five-wide grid with roof turrets); this view adds what only the chase has:
    /// <list type="bullet">
    /// <item>the parts — the roof cannons and the head — come in the planet enemy list, but their snapshot lags the moving
    /// train. Every frame their points are set from the drawn wagons, so the crosshair's analytic aim
    /// (<c>PlayerController.AimPlanetEnemies</c>) finds the turret where the eye sees it. <see cref="WorldEntities"/> builds
    /// no robot model for them (<see cref="IsPart"/>);</item>
    /// <item>a cannon's shot (<c>WorldFx</c> "guardian_cannon") is a red laser from its turret to the target;</item>
    /// <item>the blackout: at a line end the train turns round with its head leading again
    /// (<see cref="GuardianTrainStatus.BlackoutSeconds"/>) — a chaser's screen goes black for that moment, which hides the
    /// snap of the drawn train and of the chaser's own frame.</item>
    /// </list>
    /// Purely cosmetic: the server holds the parts' health, the shots' damage and the turn.
    /// </summary>
    [DefaultExecutionOrder(-30)] // after TrainView (−40) has posed the wagons, before the player aims
    public sealed class GuardianTrainView : MonoBehaviour
    {
        public GameBootstrap Game;
        public TrainView Trains;

        /// <summary>The cannon's laser colour: Guardian red, HDR for the bloom.</summary>
        private static readonly Color ShotColor = new Color(2.4f, 0.25f, 0.2f, 1f);

        private Canvas _canvas; // a scene root — kept so OnDestroy can take it along (#2936)
        private Image _black;
        private float _blackLeft;
        private float _blackTotal = 1f;
        private bool _subscribed;
        private WeaponFx _weapons;

        /// <summary>Whether a planet enemy is one of the Guardian train's parts (drawn as part of its wagon, not as a robot).</summary>
        public static bool IsPart(NetCombatEntity e)
            => e != null && (e.Variant == GuardianTrainRules.CannonVariant || e.Variant == GuardianTrainRules.HeadVariant);

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (!_subscribed && Game.Network != null)
            {
                Game.Network.GuardianTrainStatusReceived += OnStatus;
                Game.Network.WorldFxReceived += OnWorldFx;
                Game.Network.PlanetEnemyDefeated += OnPartDown;
                _subscribed = true;
            }

            PinParts();
            FadeBlackout();
        }

        /// <summary>Sets each part's point from its drawn wagon: the turret on the roof, the head's face at the front.</summary>
        private void PinParts()
        {
            var enemies = Game.PlanetEnemies;
            if (enemies == null || Trains == null)
            {
                return;
            }

            foreach (var e in enemies)
            {
                if (!IsPart(e) || !GuardianTrainRules.TryParsePart(e.Id, out string trainId, out int wagon, out bool head)
                    || !Trains.TryGetWagon(RailRules.FrameId(trainId, head ? 0 : wagon), out var root))
                {
                    continue;
                }

                var local = head ? GuardianTrainRules.HeadLocal : GuardianTrainRules.CannonLocal;
                var p = root.TransformPoint(new Vector3(local.X, local.Y, local.Z));
                e.X = p.x; // a scene point is a valid world point (the X/Z wrap maps it back to the nearest copy)
                e.Y = p.y;
                e.Z = p.z;
            }
        }

        private void OnWorldFx(WorldFx fx)
        {
            if (fx == null || fx.Kind != "guardian_cannon" || Game == null)
            {
                return;
            }

            var muzzle = Game.ScenePos(fx.X, fx.Y, fx.Z);
            if (GuardianTrainRules.TryParsePart(fx.Item, out string trainId, out int wagon, out bool head) && !head
                && Trains != null && Trains.TryGetWagon(RailRules.FrameId(trainId, wagon), out var root))
            {
                var c = GuardianTrainRules.CannonLocal;
                muzzle = root.TransformPoint(new Vector3(c.X, c.Y + 0.6f, c.Z)); // the turret as drawn this frame
            }

            var target = Game.ScenePos(fx.ToX, fx.ToY, fx.ToZ);
            ClientAudio.Instance?.At("enemy_attack", muzzle, 0.8f);
            _weapons ??= FindAnyObjectByType<WeaponFx>();
            if (_weapons != null)
            {
                _weapons.Shoot(muzzle, target, ShotColor);
            }
        }

        /// <summary>A cannon shot down (or the head broken) bursts on its wagon; the wagon itself turns to scrap with the next
        /// train list (its item gains the broken suffix).</summary>
        private void OnPartDown(PlanetEnemyDefeated m)
        {
            if (m == null || Trains == null || !GuardianTrainRules.TryParsePart(m.Id, out string trainId, out int wagon, out bool head)
                || !Trains.TryGetWagon(RailRules.FrameId(trainId, head ? 0 : wagon), out var root))
            {
                return;
            }

            var local = head ? GuardianTrainRules.HeadLocal : GuardianTrainRules.CannonLocal;
            var at = root.TransformPoint(new Vector3(local.X, local.Y, local.Z));
            ClientAudio.Instance?.At("enemy_die", at, 0.7f);
            _weapons ??= FindAnyObjectByType<WeaponFx>();
            if (_weapons != null)
            {
                _weapons.Flash(at, new Color(1f, 0.55f, 0.2f), head ? 4f : 2.5f);
                _weapons.Sparks(at, new Color(1f, 0.4f, 0.2f), 12);
            }
        }

        /// <summary>A turn at the line end blacks out the screen of a player who rides that train (a chaser).</summary>
        private void OnStatus(GuardianTrainStatus status)
        {
            if (status == null || status.BlackoutSeconds <= 0f || Game == null
                || !RailRules.TryParseFrame(Game.InTrain, out string trainId, out _) || trainId != status.TrainId)
            {
                return;
            }

            EnsureUi();
            _blackTotal = Mathf.Max(0.2f, status.BlackoutSeconds);
            _blackLeft = _blackTotal;
        }

        /// <summary>Black at once, held for most of the time, then a short fade back in.</summary>
        private void FadeBlackout()
        {
            if (_black == null)
            {
                return;
            }

            if (_blackLeft <= 0f)
            {
                _black.color = new Color(0f, 0f, 0f, 0f);
                return;
            }

            _blackLeft -= Time.deltaTime;
            float fade = 0.35f * _blackTotal;
            float a = _blackLeft >= fade ? 1f : Mathf.Clamp01(_blackLeft / fade);
            _black.color = new Color(0f, 0f, 0f, a);
        }

        private void EnsureUi()
        {
            if (_black != null)
            {
                return;
            }

            _canvas = UiKit.CreateCanvas("GuardianTrainBlackout");
            _canvas.sortingOrder = 79; // over the HUD, under the death flash
            _black = UiKit.AddImage(_canvas.transform, 0, 0, 1920, 1080, UiKit.SolidSprite, new Color(0f, 0f, 0f, 0f));
            _black.raycastTarget = false; // never swallow input — a brief overlay
        }

        private void OnDestroy()
        {
            if (_subscribed && Game?.Network != null)
            {
                Game.Network.GuardianTrainStatusReceived -= OnStatus;
                Game.Network.WorldFxReceived -= OnWorldFx;
                Game.Network.PlanetEnemyDefeated -= OnPartDown;
            }

            // A scene-root canvas — it goes with the rig, or every world join leaves one more behind (#2936).
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }
    }
}
