// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The in-world camera item (item: <c>camera</c>). Right-clicking the held camera photographs the
    /// player's current view — WITHOUT the HUD — and saves it as a JPG via <see cref="PhotoStore"/> (per
    /// world). Capture is purely client-side; there is no server round-trip.
    ///
    /// The photo is the player's own frame: <see cref="CameraFrameGrab"/> copies what the view camera has drawn before the
    /// visor lays the HUD over it, so it shows the same light, anti-aliasing and grade as the screen. The hand and the block
    /// frame belong to that picture and step aside for the one frame, right before the shutter flash.
    /// Known limit: with the player's own 3D resolution below 100 % the screen shows the picture after URP's sharpening upscaler,
    /// which runs behind every pass a copy can be made in. The photo is stretched plainly and a little softer than the screen.
    ///
    /// Where that copy cannot be made — in the browser, where a WebGPU blit may come out upside down, and when the view camera
    /// did not draw — a throwaway clone of the view camera renders into a texture as it did for every photo before. The HUD
    /// is not in that one either: its layer is culled out of the view camera and the visor's pass runs on the live camera only
    /// (<see cref="VisorHud"/>). The clone gets the live camera's URP data (<see cref="UrpCameraClone"/>, #2809), so it carries the
    /// post stack, but not the traced indirect light, the HDR working buffer or the multisampling.
    /// </summary>
    public sealed class CameraTool : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Source;      // the player's view camera (set by the rig)

        private const float Cooldown = 0.6f; // anti-spam; the camera costs no energy
        private float _readyAt;
        private PhotoStore _store;
        private long _storeSeed = long.MinValue;
        private bool _aside;       // the hand and the block frame are hidden for the photo being taken
        private bool _cleanBefore; // what a capture run had set (GameBootstrap.CaptureCleanView)

        /// <summary>Right-click handler from <see cref="PlayerController"/>. Returns true if a capture started.</summary>
        public bool TryCapture()
        {
            if (Source == null || Game == null || _aside || Time.unscaledTime < _readyAt)
            {
                return false;
            }

            _readyAt = Time.unscaledTime + Cooldown;
            StartCoroutine(CaptureRoutine());
            return true;
        }

        /// <summary>True where the view camera's own frame can be copied; the browser renders a clone.</summary>
        private static bool GrabsOwnFrame => Application.platform != RuntimePlatform.WebGLPlayer;

        private IEnumerator CaptureRoutine()
        {
            DateTime taken = DateTime.UtcNow;
            StepAside(true);
            yield return null; // the hand and the block frame hide in their own Update

            Texture2D shot = null;
            if (GrabsOwnFrame)
            {
                yield return GrabOwnFrame(tex => shot = tex);
                if (shot == null)
                {
                    yield return null;
                }
            }

            if (shot == null && Source != null)
            {
                yield return RenderClone(tex => shot = tex);
            }

            StepAside(false);
            byte[] jpg = Encode(shot);
            var entry = jpg != null ? StoreForCurrentWorld()?.Add(jpg, taken) : null;
            if (entry != null)
            {
                Game.ShowMessage(Game.Localizer?.Get("ui.photos.saved") ?? "Photo saved");
                ClientAudio.Instance?.Cue("camera_shutter");
                StartCoroutine(FlashRoutine());
            }
        }

        /// <summary>Copies the frame the view camera draws anyway. Gives null when it drew none.</summary>
        private IEnumerator GrabOwnFrame(Action<Texture2D> done)
        {
            var rt = NewTarget(depthBits: 0);
            CameraFrameGrab.Arm(Source, rt);
            yield return new WaitForEndOfFrame();
            if (CameraFrameGrab.Disarm())
            {
                StepAside(false);
                yield return GpuReadback.ReadInto(rt, TextureFormat.RGB24, done);
            }

            rt.Release();
            Destroy(rt);
        }

        /// <summary>Renders the view once more through a throwaway clone of the view camera.</summary>
        private IEnumerator RenderClone(Action<Texture2D> done)
        {
            // Rendering into a target texture means the clone never draws to the screen. Letting the active render
            // pipeline draw it (enabled) keeps this correct under both Built-in and URP.
            var rt = NewTarget(depthBits: 24);
            var camGo = new GameObject("PhotoCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(Source); // FOV, clip planes and the HUD-excluded culling mask
            // CopyFrom skips the URP camera data: without this the photo rendered without the post stack (bloom, grade,
            // tonemap) and with no opaque texture for the heat-haze quad (#2809, the clip recorder's #2405).
            UrpCameraClone.Sync(Source, cam, Game.Settings != null ? Game.Settings.RendererIndex : -1);
            cam.transform.SetPositionAndRotation(Source.transform.position, Source.transform.rotation);
            cam.targetTexture = rt;
            cam.enabled = true;
            Sky.WorldCameras.Add(cam); // the photo shows the world, haze included (#2393)

            // Wait until the end of this frame, by which point the pipeline has rendered our camera into the RT.
            yield return new WaitForEndOfFrame();
            cam.enabled = false;
            StepAside(false);

            // Read the RT back through GpuReadback (#2390): a synchronous ReadPixels where the API allows it, an
            // async request on WebGPU (the photo then lands a frame or two later — the shutter sound waits for it).
            yield return GpuReadback.ReadInto(rt, TextureFormat.RGB24, done);
            Sky.WorldCameras.Remove(cam);
            cam.targetTexture = null;
            Destroy(camGo);
            rt.Release();
            Destroy(rt);
        }

        private static RenderTexture NewTarget(int depthBits)
        {
            var rt = new RenderTexture(Mathf.Max(2, Screen.width), Mathf.Max(2, Screen.height), depthBits, RenderTextureFormat.ARGB32)
            {
                name = "PhotoRT",
            };
            rt.Create();
            return rt;
        }

        /// <summary>The shot as a JPG, or null when there is none. Takes the texture.</summary>
        private static byte[] Encode(Texture2D shot)
        {
            if (shot == null)
            {
                Debug.LogWarning("[CameraTool] capture failed: readback returned nothing.");
                return null;
            }

            try
            {
                return shot.EncodeToJPG(92);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CameraTool] capture failed: {ex.Message}");
                return null;
            }
            finally
            {
                Destroy(shot);
            }
        }

        /// <summary>Hides the hand and the block frame for the photo, or puts back what was set before it.</summary>
        private void StepAside(bool aside)
        {
            if (aside == _aside || Game == null)
            {
                return;
            }

            _aside = aside;
            if (aside)
            {
                _cleanBefore = Game.CaptureCleanView;
            }

            Game.CaptureCleanView = aside || _cleanBefore;
        }

        /// <summary>The photo store for the world the player is currently in (keyed by world seed). Reused
        /// across shots; rebuilt if the world changes (e.g. after a hyperjump to a different seed).</summary>
        public PhotoStore StoreForCurrentWorld()
        {
            long seed = Game != null ? Game.WorldSeed : 0L;
            if (_store == null || _storeSeed != seed)
            {
                _store?.UnloadTextures();
                _store = PhotoStore.Open(seed);
                _storeSeed = seed;
            }

            return _store;
        }

        // A brief white flash overlay so a capture is felt, drawn on its own top-most canvas (so it never
        // ends up in the photo, which was already read back before this runs).
        private IEnumerator FlashRoutine()
        {
            var go = new GameObject("PhotoFlash");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760; // above the HUD
            var img = go.AddComponent<Image>();
            float peak = FxKit.ReduceFlashes ? 0.18f : 0.55f; // #2152: Reduce flashes softens the shutter flash
            img.color = new Color(1f, 1f, 1f, peak);
            img.raycastTarget = false;

            float t = 0f;
            const float dur = 0.22f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                img.color = new Color(1f, 1f, 1f, Mathf.Lerp(peak, 0f, t / dur));
                yield return null;
            }

            Destroy(go);
        }

        private void OnDestroy()
        {
            if (_aside)
            {
                CameraFrameGrab.Disarm(); // the world went away under a photo
                StepAside(false);
            }

            _store?.UnloadTextures();
        }
    }
}
