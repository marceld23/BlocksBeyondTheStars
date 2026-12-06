// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A self-contained, live faced-avatar preview rendered into a <see cref="RenderTexture"/> for showing in a
    /// uGUI panel (the in-game colour menu, B25). It builds a real <see cref="PlayerAvatar"/> (same faced body as
    /// the in-world figure + the avatar editor) at an isolated far-away spot, lit by its own short-range point
    /// light, and renders it with a dedicated camera — so nothing in the game world is touched. Recolour live
    /// with <see cref="SetColors"/>; the model slowly rotates while active.
    /// </summary>
    public sealed class AvatarPreviewRig : MonoBehaviour
    {
        public RenderTexture Texture { get; private set; }

        /// <summary>Turn the figure all the way round instead of swaying (see <see cref="Update"/>): the
        /// appearance editor needs the painted back and the outer arm shown, not just the face.</summary>
        public bool FullTurntable;

        /// <summary>Set before <see cref="EnsureBuilt"/> by the appearance editor — its camera gets the shared fixed look
        /// light (<see cref="LookPreview"/>), the same in the main menu and in a world, switchable to the neutral studio
        /// light. Off for every other rig (the submission picture, the screenshot capture keep the studio light). The
        /// figure is the world's own: rounded parts as in the world (<c>PlayerAvatar.Round.cs</c>), and the painted face and body paint exactly as painted — the
        /// animals' "calmer hide" (<c>CreatureBuilder.CalmHide</c>) never reaches an avatar.</summary>
        public bool WorldLook;

        private Camera _cam;
        private PlayerAvatar _avatar;
        private Transform _model;
        private bool _active;

        // Far from any terrain/player so the main camera never sees it and the point light touches nothing else.
        private static readonly Vector3 BaseOrigin = new Vector3(0f, 100000f, 0f);

        // ⚠ Two rigs may live at once (the Character tab's preview and the one inside the appearance editor):
        // each rig therefore stands in its OWN slot, or both cameras would frame two overlapping avatars —
        // the same hazard SetActive already guards against for a rig that is merely idle (B53).
        private Vector3 _origin = BaseOrigin;

        // #4290: the framing. The suited figure is far taller than the ~1.85 m the camera once assumed: the head sits at
        // 1.86 m, the suit helmet reaches ~2.15 m and the titanium helmet's crest ~2.30 m — and a helmet's front is nearer
        // to the camera than the figure's axis, so it leaves the picture first. The camera frames a 0 … FigureTop figure with
        // FrameMargin above and below, counted at the depth of the nearest front (NearestFront before the axis), along the
        // same slight 3/4 view from the lit −Z side as before. Smaller in the picture, never cut, whatever helmet is worn.
        private const float FigureTop = 2.35f, FrameMargin = 0.14f, NearestFront = 0.4f;
        private static readonly Vector3 ViewDirection = new Vector3(-0.85f, 0f, -3.95f).normalized;

        /// <param name="slot">Which parking spot this rig occupies. Any two rigs alive at the same time must
        /// pass different slots.</param>
        public void EnsureBuilt(Color skin, Color torso, Color arms, Color legs, int slot = 0)
        {
            if (_avatar != null)
            {
                return;
            }

            _origin = BaseOrigin + new Vector3(slot * 80f, 0f, 0f);

            Texture = new RenderTexture(440, 660, 16) { name = "AvatarPreviewRT" };

            var camGo = new GameObject("AvatarPreviewCam");
            camGo.transform.SetParent(transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.targetTexture = Texture;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.04f, 0.07f, 0.12f, 1f);
            _cam.fieldOfView = 30f;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 20f;
            // Frame the WHOLE FIGURE (slight 3/4 angle) so all four part colours — skin, torso, arms, legs —
            // are visible at once; this is a colour preview, so head-to-toe must fit (a head-and-shoulders
            // portrait hid the legs). Viewed from the −Z side: the LitColor shader keys off a FIXED light from
            // (0.4, 0.7, −0.55) — the −Z side — so we view (and turn the avatar to face) that side so the front
            // catches the key light. #4290: aimed at the middle of the tallest look and stood back until it fits with a
            // margin (see FigureTop) — the old fixed spot (0.95 m, ~4 m away) cut the helmet off in the Inventory and on Me.
            float aimY = FigureTop / 2f;
            float distance = (aimY + FrameMargin) / Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + NearestFront;
            _cam.transform.position = _origin + ViewDirection * distance + new Vector3(0f, aimY + 0.1f, 0f); // a touch from above
            _cam.transform.LookAt(_origin + new Vector3(0f, aimY, 0f));
            if (WorldLook)
            {
                LookPreview.Attach(_cam); // the "as in the world" light
            }

            var lightGo = new GameObject("AvatarPreviewLight");
            lightGo.transform.SetParent(transform, false);
            var lamp = lightGo.AddComponent<Light>();
            lamp.type = LightType.Point;       // localized — won't light the rest of the scene
            lamp.range = 16f;
            lamp.intensity = 1.5f;
            lamp.transform.position = _origin + new Vector3(-1.5f, 2.4f, -3.2f); // front-side fill (camera side)

            _model = new GameObject("AvatarPreviewModel").transform;
            _model.SetParent(transform, false);
            _model.position = _origin;
            _model.localRotation = Quaternion.Euler(0f, 180f, 0f); // face the −Z camera (the lit side)
            _avatar = _model.gameObject.AddComponent<PlayerAvatar>();
            _avatar.Build(skin, torso, arms, legs, spacesuit: true); // preview the player's suited look
            _avatar.SetVisible(true);

            SetActive(false);
        }

        /// <summary>The "as in the world" / "pixels only" switch over the bottom of the picture of this rig on
        /// <paramref name="parent"/> — only for a <see cref="WorldLook"/> rig.</summary>
        public void AddLookToggle(Transform parent, float x, float y, float w, float h, System.Func<string, string> localize)
        {
            if (WorldLook)
            {
                LookPreview.AddToggle(parent, x, y, w, h, localize);
            }
        }

        public void SetColors(Color skin, Color torso, Color arms, Color legs) => _avatar?.ApplyColors(skin, torso, arms, legs);

        /// <summary>Shows the player's custom pixel face on the preview figure (empty restores the default).</summary>
        public void SetFace(string face) => _avatar?.SetFace(face);

        /// <summary>Shows one of the player's body paintings on the preview figure (#874).</summary>
        public void SetBodyPaint(int part, string pixels) => _avatar?.SetBodyPaint(part, pixels);

        /// <summary>Dresses the preview figure in the worn gear (#4286) — the <see cref="BlocksBeyondTheStars.Shared.State.GearLook"/>
        /// mask the in-world figure wears; 0 takes every piece off again (the Me tab shows the skin alone).</summary>
        public void SetGear(int mask) => _avatar?.SetGear(mask);

        /// <summary>#4285: render the figure on every n-th frame only (1 = every frame). The Inventory shows it whenever the
        /// console opens, so Potato and the browser draw it at a third of the frame rate; the RenderTexture keeps the last
        /// picture in between.</summary>
        public int RenderEvery = 1;

        /// <summary>Enables/disables rendering. Toggles the MODEL too (not just the camera) so an inactive rig's
        /// avatar isn't left in the scene where the other preview's camera would pick it up (B53).</summary>
        public void SetActive(bool on)
        {
            _active = on;
            if (_cam != null)
            {
                _cam.enabled = on;
            }

            if (_model != null)
            {
                _model.gameObject.SetActive(on);
            }
        }

        private void Update()
        {
            if (_active && _model != null)
            {
                // Gently sway around the face-toward-camera pose (±20°) instead of a full turntable, so the face
                // is always shown to the player (the point of the preview) and never spins to the unlit back.
                // In the appearance editor it DOES turn all the way: there the whole point is checking the side
                // you just painted, and a back you cannot see is a back you cannot judge.
                float yaw = FullTurntable ? 180f + Time.time * 26f : 180f + Mathf.Sin(Time.time * 0.7f) * 20f;
                _model.localRotation = Quaternion.Euler(0f, yaw, 0f);
                if (_cam != null)
                {
                    _cam.enabled = RenderEvery <= 1 || Time.frameCount % RenderEvery == 0; // #4285: a skipped frame keeps the last picture
                }
            }
        }

        private void OnDestroy()
        {
            if (Texture != null)
            {
                Texture.Release();
                Destroy(Texture);
            }
        }
    }
}
