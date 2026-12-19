// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The admin-mode cue (#4473, replacing the text-only badge of #487/#3509): while the session is in the invisible admin
    /// mode (or the fleet's <c>/spectate</c>) an amber frame runs round the whole screen and a pill with a crossed-out eye
    /// sits at the top centre; the visible admin view of an official hosted world gets a calmer cyan frame and a pill
    /// without the eye. Under the pill, the open reports, unread direct lines and the followed player (from
    /// <see cref="AdminPanelUi"/>).
    /// <para>
    /// The frame is the point: an admin who forgets being invisible "fixes" a world nobody sees them in, and a line of text
    /// at the top was easy to read past. So the frame stays — thinner — when the player switches the HUD off (F10) or a menu
    /// covers the screen; it steps aside only for what owns the picture (a cutscene, the cinematic camera, VEGA's prologue).
    /// Entering the mode lets the frame come in thick and settle (the server's own toast says what happened); under
    /// <see cref="UiKit.ReducedMotion"/> it is simply there. The rules live in <see cref="AdminModeCueRules"/>.
    /// </para>
    /// <para>
    /// Its own flat canvas just below the HUD (sorting 9), so the frame hugs the real screen edges even while the visor
    /// pipeline curves the HUD. Nothing on it takes a click.
    /// </para>
    /// </summary>
    public sealed class AdminModeCue : MonoBehaviour
    {
        public GameBootstrap Game;

        private const int SortingOrder = 9;
        private const float PillY = 30f, PillH = 28f, PillRim = 2f, IconSize = 20f, PadL = 10f, Gap = 6f, PadR = 14f;
        private const float CountsGap = 3f, CountsH = 18f, CountsW = 640f;
        private const float GlowFactor = 4f, EdgeAlpha = 0.85f, GlowAlpha = 0.14f;
        private const float FadeSeconds = 0.6f, EnterBoost = 1.5f, CountsSeconds = 0.25f;

        private static readonly Color Plate = new Color(0.02f, 0.04f, 0.08f, 0.88f);

        private readonly Image[] _edges = new Image[4];
        private readonly Image[] _glows = new Image[4];
        private Canvas _canvas;
        private CanvasGroup _group;
        private RectTransform _pill;
        private Image _pillRim, _pillPlate, _icon;
        private TMP_Text _label, _counts;
        private AdminCueKind _kind = AdminCueKind.None;
        private Localizer _labelLoc, _countsLoc;
        private float _enteredAt = -10f, _nextCounts, _edge = -1f;
        private int _reports = -1, _unread = -1;
        private string _follow;

        /// <summary>Puts the cue on the world rig's root; it builds its canvas the first time a cue shows.</summary>
        public static AdminModeCue Attach(GameObject root, GameBootstrap game)
        {
            var cue = root.AddComponent<AdminModeCue>();
            cue.Game = game;
            return cue;
        }

        private void LateUpdate()
        {
            if (Game == null)
            {
                return;
            }

            byte mode = Game.Network != null ? Game.Network.AdminMode : AdminModes.Off;
            var kind = AdminModeCueRules.Kind(mode, Game.Spectating, Game.WatchingFallen);
            bool sceneOwnsScreen = Game.VegaPrologueActive || Game.CinematicCameraActive || GameBootstrap.Cutscenes.HudHidden;
            var frame = AdminModeCueRules.Frame(kind, sceneOwnsScreen, GameBootstrap.PlayerHudOff, Game.ScreenMenuOpen);
            if (frame == AdminFrameStyle.Hidden)
            {
                Hide();
                if (kind == AdminCueKind.None)
                {
                    _kind = AdminCueKind.None; // the next entry comes in with the frame's settle again
                }

                return;
            }

            EnsureBuilt();
            if (kind != _kind)
            {
                _kind = kind;
                _enteredAt = Time.unscaledTime;
                _labelLoc = null;
                _countsLoc = null;
                Recolour();
            }

            Animate(frame);
            bool pill = AdminModeCueRules.ShowsPill(frame);
            if (_pill.gameObject.activeSelf != pill)
            {
                _pill.gameObject.SetActive(pill);
                _counts.gameObject.SetActive(pill);
            }

            if (pill)
            {
                RefreshLabel();
                RefreshCounts();
            }

            if (!_canvas.enabled)
            {
                _canvas.enabled = true;
            }
        }

        private void Hide()
        {
            if (_canvas != null && _canvas.enabled)
            {
                _canvas.enabled = false;
            }
        }

        // The frame's thickness and the cue's alpha: on entry it fades in thick and settles within FadeSeconds.
        private void Animate(AdminFrameStyle frame)
        {
            float target = frame == AdminFrameStyle.Full ? AdminModeCueRules.FullEdge : AdminModeCueRules.ThinEdge;
            float t = UiKit.ReducedMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - _enteredAt) / FadeSeconds);
            float ease = 1f - ((1f - t) * (1f - t));
            _group.alpha = ease;
            float edge = target * (1f + (EnterBoost * (1f - ease)));
            if (!Mathf.Approximately(edge, _edge))
            {
                _edge = edge;
                SetEdges(edge);
            }
        }

        private void Recolour()
        {
            Color ink = AdminModeCueRules.IsAmber(_kind) ? UiKit.Warn : UiKit.Cyan;
            for (int i = 0; i < 4; i++)
            {
                _edges[i].color = new Color(ink.r, ink.g, ink.b, EdgeAlpha);
                _glows[i].color = new Color(ink.r, ink.g, ink.b, GlowAlpha);
            }

            _pillRim.color = ink;
            _icon.color = ink;
            _label.color = ink;
            _counts.color = ink;
            _icon.gameObject.SetActive(_kind != AdminCueKind.Visible); // the eye says "invisible" — the admin view is not
        }

        private void RefreshLabel()
        {
            var loc = Game.Localizer;
            if (loc == null || ReferenceEquals(loc, _labelLoc))
            {
                return;
            }

            _labelLoc = loc;
            _label.text = AdminModeCueRules.PillLabel(loc.Get(AdminModeCueRules.LabelKey(_kind)));
            bool eye = _icon.gameObject.activeSelf;
            float textX = PillRim + PadL + (eye ? IconSize + Gap : 0f);
            float textW = Mathf.Ceil(_label.GetPreferredValues(_label.text, 2000f, PillH).x);
            float w = textX + textW + PadR + PillRim;
            float h = PillH + (2f * PillRim);
            _pill.sizeDelta = new Vector2(w, h);
            _pillRim.rectTransform.sizeDelta = new Vector2(w, h);
            _pillPlate.rectTransform.sizeDelta = new Vector2(w - (2f * PillRim), PillH);
            var labelRect = _label.rectTransform;
            labelRect.anchoredPosition = new Vector2(textX, -PillRim);
            labelRect.sizeDelta = new Vector2(textW + 2f, PillH);
        }

        // The open reports, unread direct lines and the followed player — composed only when something in it changed.
        private void RefreshCounts()
        {
            if (Time.unscaledTime < _nextCounts && _countsLoc != null)
            {
                return;
            }

            _nextCounts = Time.unscaledTime + CountsSeconds;
            var loc = Game.Localizer;
            var panel = _kind != AdminCueKind.Spectator && Game.Context != null ? Game.Context.Panel<AdminPanelUi>() : null;
            int reports = panel != null ? panel.OpenReports : 0;
            int unread = panel != null ? panel.UnreadDirect : 0;
            string follow = panel != null ? panel.FollowingName : string.Empty;
            if (loc == null || (reports == _reports && unread == _unread && follow == _follow && ReferenceEquals(loc, _countsLoc)))
            {
                return;
            }

            _reports = reports;
            _unread = unread;
            _follow = follow;
            _countsLoc = loc;
            string line = reports > 0 || unread > 0
                ? loc.Get("ui.hud.admin_counts").Replace("{0}", reports.ToString()).Replace("{1}", unread.ToString())
                : string.Empty;
            if (!string.IsNullOrEmpty(follow))
            {
                string following = loc.Get("ui.hud.admin_following").Replace("{0}", follow);
                line = line.Length > 0 ? line + "  ·  " + following : following;
            }

            _counts.text = line;
        }

        private void EnsureBuilt()
        {
            if (_canvas != null)
            {
                return;
            }

            _canvas = UiKit.CreateCanvas("AdminModeCue", UiKit.HudRefW, UiKit.HudRefH, userScalable: true);
            _canvas.sortingOrder = SortingOrder;
            var raycaster = _canvas.GetComponent<GraphicRaycaster>();
            if (raycaster != null)
            {
                raycaster.enabled = false; // nothing on it is clickable
            }

            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            var root = _canvas.transform;
            for (int i = 0; i < 4; i++)
            {
                _glows[i] = AddEdge(root, i);
                _edges[i] = AddEdge(root, i);
            }

            BuildPill(root);
        }

        // Edge i: 0 top, 1 bottom, 2 left, 3 right — a strip anchored along that side of the screen.
        private static Image AddEdge(Transform parent, int side)
        {
            var go = new GameObject("AdminEdge", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = side switch { 0 => new Vector2(0f, 1f), 3 => new Vector2(1f, 0f), _ => Vector2.zero };
            rt.anchorMax = side switch { 1 => new Vector2(1f, 0f), 2 => new Vector2(0f, 1f), _ => Vector2.one };
            rt.pivot = side switch { 0 => new Vector2(0.5f, 1f), 1 => new Vector2(0.5f, 0f), 2 => new Vector2(0f, 0.5f), _ => new Vector2(1f, 0.5f) };
            rt.anchoredPosition = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.sprite = UiKit.SolidSprite;
            image.raycastTarget = false;
            return image;
        }

        private void SetEdges(float edge)
        {
            for (int i = 0; i < 4; i++)
            {
                bool across = i < 2;
                _edges[i].rectTransform.sizeDelta = across ? new Vector2(0f, edge) : new Vector2(edge, 0f);
                float glow = edge * GlowFactor;
                _glows[i].rectTransform.sizeDelta = across ? new Vector2(0f, glow) : new Vector2(glow, 0f);
            }
        }

        private void BuildPill(Transform root)
        {
            var go = new GameObject("AdminPill", typeof(RectTransform));
            go.transform.SetParent(root, false);
            _pill = (RectTransform)go.transform;
            AnchorTopCentre(_pill, PillY);
            float h = PillH + (2f * PillRim);
            _pillRim = UiKit.AddImage(_pill, 0f, 0f, h, h, UiKit.PillSprite, UiKit.Warn, Image.Type.Sliced);
            _pillPlate = UiKit.AddImage(_pill, PillRim, PillRim, h - (2f * PillRim), PillH, UiKit.PillSprite, Plate, Image.Type.Sliced);
            _icon = UiKit.AddImage(_pill, PillRim + PadL, PillRim + ((PillH - IconSize) / 2f), IconSize, IconSize,
                UiKit.Icon("hud_invisible"), UiKit.Warn);
            _label = UiText.Add(_pill, PillRim + PadL, PillRim, 10f, PillH, string.Empty, 16, UiKit.Warn,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            foreach (var graphic in _pill.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
            }

            _counts = UiText.Add(root, 0f, 0f, CountsW, CountsH, string.Empty, 14, UiKit.Warn, TextAnchor.MiddleCenter);
            UiText.Style(_counts, UiText.Look.Outline);
            _counts.raycastTarget = false;
            _counts.richText = false; // a followed player's name is player text
            var countsRect = _counts.rectTransform;
            AnchorTopCentre(countsRect, PillY + h + CountsGap);
            countsRect.sizeDelta = new Vector2(CountsW, CountsH);
        }

        private static void AnchorTopCentre(RectTransform rt, float y)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
        }

        private void OnDestroy()
        {
            // The canvas is a top-level object (not under the world root), like the HUD's own.
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
            }
        }
    }
}
