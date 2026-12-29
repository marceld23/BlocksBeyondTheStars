// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Several stills of one world in one run: the best vista spots around the player (<see cref="ClipSpec.vistaViews"/>)
    /// or one site seen from several sides (<see cref="ClipSpec.siteYaws"/>, camera "site"), one per frame. With the HUD on the
    /// player hovers at the spot instead of the recording camera (<see cref="ClipSpec.hoverHeight"/>).</summary>
    public sealed partial class ClipDirector
    {
        private const int ViewSettleFrames = 110;      // at LiveStillFps: the fall onto the ground, chunks, the traced light
        private const float ViewSettleSeconds = 3.5f;

        private int _view;
        private Bounds? _site;

        private static bool HasViews(ClipSpec clip) => clip.vistaViews > 1 || HasSite(clip);

        private static bool HasSite(ClipSpec clip) => clip.siteYaws != null && clip.siteYaws.Length > 0;

        /// <summary>The player or the camera stands still at a spot while the game runs on: it advances by ordinary frames then, not by
        /// the clip's (a still's 1 fps would let a whole second pass with each).</summary>
        private static bool StandsForViews(ClipSpec clip)
            => HasViews(clip) || clip.hoverHeight > 0f || (!string.IsNullOrEmpty(clip.vegaLine) && clip.fps == 1);

        private static int ViewFrames(ClipSpec clip, int frames)
            => HasSite(clip) ? clip.siteYaws.Length : clip.vistaViews > 1 ? clip.vistaViews : frames;

        /// <summary>Before the pose is settled for the first frame: the site's box is measured while the player still stands in it.</summary>
        private void MeasureSite(ClipSpec clip)
        {
            if (!HasSite(clip) || _pc == null)
            {
                return;
            }

            Vector3 feet = _pc.transform.position;
            if (clip.siteOf == "giant")
            {
                FollowGiant();
            }
            else if (clip.siteBox != null && clip.siteBox.Length == 6)
            {
                float[] b = clip.siteBox;
                _site = new Bounds(feet + new Vector3(b[0], b[1], b[2]), new Vector3(b[3], b[4], b[5]));
            }
            else
            {
                _site = _pc.Capture.CaptureBuiltBounds(feet, clip.siteRadius > 0 ? clip.siteRadius : 48);
            }

            Debug.Log($"[Clip] {clip.name}: site {(_site.HasValue ? _site.Value.ToString("F0") : "none found")} around {feet:F0}, sun {_sunDir}");
        }

        /// <summary>The box of the awake guardian giant nearest to the player (its server position, fourteen blocks tall).</summary>
        private void FollowGiant()
        {
            NetCombatEntity best = null;
            float bestDist = float.MaxValue;
            foreach (var e in _boot.PlanetEnemies ?? Array.Empty<NetCombatEntity>())
            {
                if (e == null || e.Kind != GuardianGiantRules.NetKind)
                {
                    continue;
                }

                float d = (new Vector3(e.X, e.Y, e.Z) - _pc.transform.position).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = e;
                }
            }

            if (best != null)
            {
                _site = new Bounds(new Vector3(best.X, best.Y + 7f, best.Z), new Vector3(10f, 15f, 10f));
            }
        }

        /// <summary>Before a frame: goes to the clip's next view, or once to the spot it hovers at, and stands there until the picture has
        /// settled.</summary>
        private IEnumerator NextView(ClipSpec clip, ClipLiveLens live, Camera viewCam, string cam, int frame)
        {
            bool views = HasViews(clip);
            if (_pc == null || (!views && (clip.hoverHeight <= 0f || frame > 0)))
            {
                yield break; // no view to take, or the one spot to hover at has been reached
            }

            _view = frame;
            if (clip.siteOf == "giant")
            {
                FollowGiant();
            }

            if (!HasSite(clip) && clip.vistaViews > 1 && !_pc.Capture.UseVistaView(frame, 4f))
            {
                Debug.LogWarning($"[Clip] {clip.name}: view {frame + 1} does not exist on this world.");
            }

            yield return SettleView(clip, live, viewCam, cam);
            _boot.RequestCaptureSnap();
            yield return null;
            Debug.Log($"[Clip] {clip.name}: view {frame + 1} at {(live != null ? viewCam.transform.position : _pc.transform.position):F0} "
                      + $"yaw={viewCam.transform.eulerAngles.y:F0} pitch={viewCam.transform.eulerAngles.x:F0} grounded={_pc.IsCaptureGrounded}");
        }

        /// <summary>Where a player with the HUD on hovers: at the "site" camera's place, else <see cref="ClipSpec.hoverHeight"/> blocks over
        /// the pose, lower under a ceiling.</summary>
        private Vector3 HoverSpot(ClipSpec clip, Camera viewCam, out float yaw, out float pitch)
        {
            if (HasSite(clip) && ComputeSitePose(clip, viewCam, out Vector3 eye, out Quaternion look))
            {
                yaw = look.eulerAngles.y;
                pitch = Mathf.DeltaAngle(0f, look.eulerAngles.x);
                return eye - PlayerController.FirstPersonEye;
            }

            Vector3 at = _pc.transform.position;
            float room = _pc.Capture.CaptureSightDistance(at + Vector3.up * 2f, Vector3.up, clip.hoverHeight + 2f);
            yaw = _pc.transform.eulerAngles.y;
            pitch = clip.camPitch;
            return at + Vector3.up * Mathf.Max(0f, Mathf.Min(clip.hoverHeight, room - 2f));
        }

        private IEnumerator SettleView(ClipSpec clip, ClipLiveLens live, Camera viewCam, string cam)
        {
            bool hovering = clip.hud && (HasSite(clip) || clip.hoverHeight > 0f);
            Vector3 hover = default;
            float hoverYaw = 0f, hoverPitch = 0f;
            if (hovering)
            {
                hover = HoverSpot(clip, viewCam, out hoverYaw, out hoverPitch);
                _pc.Capture.Hovering = true;
            }

            float until = Time.realtimeSinceStartup + ViewSettleSeconds;
            for (int i = 0; i < ViewSettleFrames || Time.realtimeSinceStartup < until; i++)
            {
                if (hovering)
                {
                    _pc.SetCapturePose(hover, hoverYaw, hoverPitch);
                }

                if (clip.siteOf == "giant" && !hovering)
                {
                    FollowGiant(); // it walks
                }

                if (i == ViewSettleFrames - 20)
                {
                    _boot.ShowMessage(string.Empty); // "Fly mode: on"
                }

                bool posed = ComputeCameraPose(cam, clip, viewCam, 0f, out var pos, out var rot);
                live?.Hold(posed, pos, rot);
                yield return null;
            }
        }

        /// <summary>The "site" camera: looks along <see cref="ClipSpec.siteYaws"/>[view] at the middle of the site's box from as far
        /// as the whole box needs, camPitch degrees down — steeper in steps while terrain or trees stand in the way.</summary>
        private bool ComputeSitePose(ClipSpec clip, Camera viewCam, out Vector3 pos, out Quaternion rot)
        {
            pos = default;
            rot = Quaternion.identity;
            if (_site == null || _pc == null)
            {
                return false;
            }

            FreeLens();
            Bounds box = _site.Value;
            float yaw = clip.siteYaws[Mathf.Clamp(_view, 0, clip.siteYaws.Length - 1)];
            float fov = clip.fov > 0f && !clip.hud ? clip.fov : viewCam.fieldOfView;
            float tanV = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), tanH = tanV * 16f / 9f;
            float s = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)), c = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad));
            float wide = box.size.x * c + box.size.z * s, deep = box.size.x * s + box.size.z * c;
            float fill = clip.siteFill > 0f ? clip.siteFill : 0.72f;
            float dist = Mathf.Max(box.size.y / tanV, wide / tanH) * 0.5f / fill + deep * 0.5f;
            float bestSight = -1f;
            for (float pitch = clip.camPitch; pitch <= Mathf.Max(clip.camPitch, 42f); pitch += 4f)
            {
                var look = Quaternion.Euler(pitch, yaw, 0f);
                Vector3 at = box.center - look * Vector3.forward * dist;
                float reach = Mathf.Max(4f, dist - deep * 0.55f), sight = reach;
                foreach (float side in new[] { -0.3f, 0f, 0.3f })
                {
                    Vector3 to = box.center + look * Vector3.right * (wide * side) + Vector3.up * (box.size.y * 0.1f);
                    sight = Mathf.Min(sight, _pc.Capture.CaptureSightDistance(at, to - at, reach));
                }

                if (sight > bestSight)
                {
                    bestSight = sight;
                    pos = at;
                    rot = look;
                }

                if (sight >= reach * 0.92f)
                {
                    break;
                }
            }

            _boot.CaptureLens = pos;
            return true;
        }
    }
}
