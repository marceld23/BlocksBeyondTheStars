// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The map area of the planet map (#4799): the whole planet, moved by dragging, keys or the right stick and zoomed by wheel,
    /// buttons, two fingers or the d-pad. It is built once per opening; moving and zooming only shifts what is there. The layers
    /// are in <c>PlanetMapView.Layers.cs</c>, the arithmetic in <see cref="PlanetMapViewport"/>; what the marks mean is
    /// <see cref="WorldMap"/>'s business.
    /// </summary>
    public sealed partial class PlanetMapView : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private const float WheelStep = 1.2f;
        private const float ButtonStep = 1.5f;
        private const float WindowsPerSecond = 0.9f; // keys and stick
        private const float HeldZoomRate = 1.4f;
        private const float ClickPixels = 8f; // a press that moved further than this was a drag
        private const float CalmSeconds = 0.1f; // labels and the caller's texts follow a moving map this often
        private const float WideBlocks = 2400f; // from here on the marks are smaller

        private static float s_lastAcross; // the zoom of the last opening, for this session

        private readonly List<Mark> _placed = new List<Mark>();
        private GameBootstrap _game;
        private RectTransform _rt;
        private RectTransform _marksRoot;
        private GameObject _cross;
        private PlanetMapViewport _view;
        private bool _follow = true; // the player stays in the middle until somebody moves the map
        private bool _dirty = true;
        private bool _calmDue = true;
        private float _calmAt;
        private bool _dragging;
        private Vector2 _dragLast;
        private bool _pinching;
        private float _pinchSpan;
        private Vector2 _pinchMiddle;

        /// <summary>Something on the map: it stays at its place in the world while the map moves.</summary>
        public sealed class Mark
        {
            public RectTransform Rt;

            /// <summary>The picture or letter itself — for a caller that turns it.</summary>
            public Graphic Graphic;

            public float X;
            public float Z;

            /// <summary>Its size on the map's border when the place is outside; 0 = it is not shown then.</summary>
            public float PinnedScale;

            /// <summary>Dims a mark on the border; null = it keeps its colour.</summary>
            public CanvasGroup Fade;

            /// <summary>#4894: hidden once the map shows more blocks across than this; 0 = always there.</summary>
            public float UpTo;

            /// <summary>Set for a name: names that would cover a later one are left out.</summary>
            public Text Label;
        }

        /// <summary>The map has moved or was zoomed; at most ten times a second.</summary>
        public event System.Action Moved;

        /// <summary>The player has picked a place, in the world's own coordinates.</summary>
        public event System.Action<float, float> Picked;

        public PlanetMapViewport View => _view;

        public string BodyId { get; private set; } = string.Empty;

        public int Circumference { get; private set; }

        public static PlanetMapView Create(GameBootstrap game, Transform root, float x, float y, float size)
        {
            var go = new GameObject("Map", typeof(RectTransform));
            go.transform.SetParent(root, false);
            UiKit.Place(go, x, y, size, size);
            var back = go.AddComponent<Image>(); // the bars above and below a whole planet, and what catches the pointer
            back.sprite = UiKit.SolidSprite;
            back.color = new Color(0.01f, 0.02f, 0.05f, 1f);
            var view = go.AddComponent<PlanetMapView>();
            view.Build(game);
            return view;
        }

        /// <summary>Puts the player in the middle and keeps them there.</summary>
        public void ShowPlayer()
        {
            _follow = true;
            ShowPlace(_game.PlayerPosition.x, _game.PlayerPosition.z);
        }

        public void ShowShip()
        {
            if (_game.ShipPosition is { } ship)
            {
                _follow = false;
                ShowPlace(ship.x, ship.z);
            }
        }

        public void ShowWholePlanet()
        {
            _follow = false;
            _view.WholePlanet();
            _dirty = true;
        }

        /// <summary>A step closer or wider, about the middle.</summary>
        public void StepZoom(bool closer) => ZoomAt(closer ? ButtonStep : 1f / ButtonStep, 0.5f, 0.5f);

        /// <summary>Takes a mark in; the last one lies on top and its name wins.</summary>
        public void Add(Mark mark)
        {
            _placed.Add(mark);
            MoveMark(mark);
            _calmDue = true;
            _calmAt = 0f;
        }

        public void Move(Mark mark, float x, float z)
        {
            mark.X = x;
            mark.Z = z;
            MoveMark(mark);
        }

        public void ClearMarks()
        {
            foreach (var mark in _placed)
            {
                if (mark.Rt != null)
                {
                    Destroy(mark.Rt.gameObject);
                }
            }

            _placed.Clear();
        }

        /// <summary>The parent of the marks.</summary>
        public Transform Marks => _marksRoot;

        private void Build(GameBootstrap game)
        {
            _game = game;
            _rt = (RectTransform)transform;
            Circumference = game.Circumference;
            BodyId = game.StarMap?.ActiveLocationId ?? string.Empty;
            _view = new PlanetMapViewport(Circumference);
            var layers = Child(_rt, "Layers");
            UiKit.AddSubCanvas(layers.gameObject); // a moving map does not rebuild the rest of the screen
            BuildLayers(layers);
            _marksRoot = Child(layers, "Marks");
            _cross = Child(layers, "Cross").gameObject;
            BuildCross(_cross.transform);
            _view.Show(game.PlayerPosition.x, game.PlayerPosition.z, s_lastAcross > 0f ? s_lastAcross : PlanetMapViewport.OpeningBlocksAcross);
            _dirty = true;
        }

        /// <summary>The cross a pad sets its waypoint with: light lines on dark ones, readable on any ground.</summary>
        private void BuildCross(Transform parent)
        {
            float middle = _rt.rect.width * 0.5f;
            foreach (var (w, h) in new[] { (34f, 3f), (3f, 34f) })
            {
                UiKit.AddImage(parent, middle - (w * 0.5f) - 1.5f, middle - (h * 0.5f) - 1.5f, w + 3f, h + 3f, UiKit.SolidSprite, WorldMap.DiscCol).raycastTarget = false;
            }

            foreach (var (w, h) in new[] { (34f, 3f), (3f, 34f) })
            {
                UiKit.AddImage(parent, middle - (w * 0.5f), middle - (h * 0.5f), w, h, UiKit.SolidSprite, UiKit.TextCol).raycastTarget = false;
            }

            parent.gameObject.SetActive(false);
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private void Update()
        {
            if (_game == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            Pinch();
            if (!_game.ChatTyping && !UiKit.TextFieldFocused())
            {
                KeysAndSticks(dt);
            }

            if (_follow)
            {
                Follow();
            }

            WatchLayers();
            if (_dirty)
            {
                _dirty = false;
                _calmDue = true;
                s_lastAcross = _view.BlocksAcross;
                MoveLayers();
                foreach (var mark in _placed)
                {
                    MoveMark(mark);
                }
            }

            if (_calmDue && Time.unscaledTime >= _calmAt)
            {
                _calmDue = false;
                _calmAt = Time.unscaledTime + CalmSeconds;
                ShowLabels();
                Moved?.Invoke();
            }
        }

        private void KeysAndSticks(float dt)
        {
            bool pad = InputMap.ActiveDevice == InputDeviceKind.Gamepad;
            if (_cross.activeSelf != pad)
            {
                _cross.SetActive(pad);
            }

            if (!pad)
            {
                float mx = InputMap.MoveXRaw(), my = InputMap.MoveYRaw();
                if (InputMap.ActiveDevice == InputDeviceKind.KeyboardMouse && (mx != 0f || my != 0f))
                {
                    if (EventSystem.current != null)
                    {
                        EventSystem.current.SetSelectedGameObject(null); // the arrows move the map, not the last button's frame
                    }

                    PanBy(mx * WindowsPerSecond * dt, my * WindowsPerSecond * dt);
                }

                return;
            }

            float sx = InputMap.PadScrollX(), sy = InputMap.PadScrollY();
            if (sx != 0f || sy != 0f)
            {
                PanBy(sx * WindowsPerSecond * dt, sy * WindowsPerSecond * dt);
            }

            float zoom = Mathf.Clamp(InputMap.PadDpadY() + InputMap.PadMenuTriggers(), -1f, 1f);
            if (zoom != 0f)
            {
                ZoomAt(Mathf.Exp(zoom * HeldZoomRate * dt), 0.5f, 0.5f);
            }

            if (InputMap.Down(InputAction.Interact))
            {
                Pick(0.5f, 0.5f);
            }
        }

        private void Follow()
        {
            var p = _game.PlayerPosition;
            if (_view.ToView(p.x, p.z, out float u, out float v) && Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f) < 0.002f)
            {
                return;
            }

            float x = _view.CentreX, z = _view.CentreZ;
            _view.Show(p.x, p.z, _view.BlocksAcross);
            _dirty |= x != _view.CentreX || z != _view.CentreZ; // with the whole height in view the middle stays on the equator
        }

        private void ShowPlace(float x, float z)
        {
            _view.Show(x, z, Mathf.Min(_view.BlocksAcross, WideBlocks * 0.5f)); // close enough to see where it is
            _dirty = true;
        }

        private void PanBy(float du, float dv)
        {
            _follow = false;
            _view.Pan(du, dv);
            _dirty = true;
        }

        private void ZoomAt(float factor, float u, float v)
        {
            _follow &= Mathf.Approximately(u, 0.5f) && Mathf.Approximately(v, 0.5f);
            _view.Zoom(factor, u, v);
            _dirty = true;
        }

        private void Pick(float u, float v)
        {
            if (Mathf.Abs(v - 0.5f) > _view.HeightShare * 0.5f)
            {
                return; // above or below the planet
            }

            _view.ToWorld(u, v, out float x, out float z);
            Picked?.Invoke(x, z);
        }

        // ---- marks ----

        private void MoveMark(Mark mark)
        {
            if (mark.Rt == null)
            {
                return;
            }

            bool inside = _view.ToView(mark.X, mark.Z, out float u, out float v);
            bool pinned = !inside && mark.PinnedScale > 0f && MapEdge.Pin(ref u, ref v);
            bool shown = (inside || pinned) && (mark.UpTo <= 0f || _view.BlocksAcross <= mark.UpTo);
            if (mark.Rt.gameObject.activeSelf != shown)
            {
                mark.Rt.gameObject.SetActive(shown);
            }

            if (!shown)
            {
                return;
            }

            mark.Rt.anchorMin = mark.Rt.anchorMax = new Vector2(u, v);
            if (mark.Label == null)
            {
                float scale = pinned ? mark.PinnedScale : _view.BlocksAcross > WideBlocks ? 0.75f : 1f;
                mark.Rt.localScale = new Vector3(scale, scale, 1f);
            }

            if (mark.Fade != null)
            {
                mark.Fade.alpha = pinned ? 0.7f : 1f;
            }
        }

        /// <summary>Shows the names that fit, the latest marks first; the others come back as soon as the map is close enough.</summary>
        private void ShowLabels()
        {
            var labels = _placed.FindAll(m => m.Label != null && m.Rt != null && m.Rt.gameObject.activeSelf);
            int n = labels.Count;
            var x = new float[n];
            var y = new float[n];
            var w = new float[n];
            var h = new float[n];
            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                var rt = labels[i].Rt;
                w[i] = labels[i].Label.preferredWidth;
                h[i] = labels[i].Label.fontSize + 2f;
                x[i] = rt.anchorMin.x * _rt.rect.width;
                y[i] = (rt.anchorMin.y * _rt.rect.height) + rt.anchoredPosition.y;
                order[i] = n - 1 - i;
            }

            var shown = GalaxyChartLayout.LabelsShown(x, y, w, h, order);
            for (int i = 0; i < n; i++)
            {
                labels[i].Label.enabled = shown[i];
            }
        }

        // ---- pointer ----

        public void OnScroll(PointerEventData e)
        {
            if (e.scrollDelta.y != 0f && TrySpot(e.position, e.enterEventCamera, out var spot))
            {
                ZoomAt(Mathf.Pow(WheelStep, Mathf.Clamp(e.scrollDelta.y, -1f, 1f)), spot.x, spot.y); // a touchpad sends many small steps
            }
        }

        public void OnBeginDrag(PointerEventData e) => _dragging = TrySpot(e.position, e.pressEventCamera, out _dragLast);

        public void OnDrag(PointerEventData e)
        {
            if (!_dragging || !TrySpot(e.position, e.pressEventCamera, out var spot))
            {
                return;
            }

            var step = _dragLast - spot;
            _dragLast = spot;
            if (!_pinching) // two fingers move the map themselves
            {
                PanBy(step.x, step.y);
            }
        }

        public void OnEndDrag(PointerEventData e) => _dragging = false;

        /// <summary>A click or tap sets the waypoint. A press that moved the map also ends in a click: it must not.</summary>
        public void OnPointerClick(PointerEventData e)
        {
            float limit = Mathf.Max(ClickPixels, EventSystem.current != null && InputMap.ActiveDevice == InputDeviceKind.Touch
                ? EventSystem.current.pixelDragThreshold // a finger wobbles more than a mouse
                : 0f);
            if (e.dragging || _dragging || _pinching || e.button != PointerEventData.InputButton.Left
                || (e.position - e.pressPosition).sqrMagnitude > limit * limit
                || !TrySpot(e.position, e.pressEventCamera, out var spot))
            {
                return;
            }

            Pick(spot.x, spot.y);
        }

        /// <summary>Two fingers: their distance zooms, their middle moves.</summary>
        private void Pinch()
        {
            if (Input.touchCount < 2)
            {
                _pinchSpan = 0f;
                _pinching &= Input.touchCount > 0; // until the last finger is up nothing counts as a tap
                return;
            }

            Vector2 a = Input.GetTouch(0).position, b = Input.GetTouch(1).position;
            if (!TrySpot((a + b) * 0.5f, null, out var middle))
            {
                return;
            }

            float span = Vector2.Distance(a, b);
            if (_pinchSpan > 1f && span > 1f)
            {
                PanBy(_pinchMiddle.x - middle.x, _pinchMiddle.y - middle.y);
                ZoomAt(span / _pinchSpan, middle.x, middle.y);
            }
            else if (!Inside(middle))
            {
                return; // the fingers are on something else
            }

            _pinching = true;
            _pinchSpan = span;
            _pinchMiddle = middle;
        }

        private static bool Inside(Vector2 spot) => spot.x >= 0f && spot.x <= 1f && spot.y >= 0f && spot.y <= 1f;

        /// <summary>A point of the screen as a share of the map; a drag may leave it.</summary>
        private bool TrySpot(Vector2 screen, Camera cam, out Vector2 spot)
        {
            bool hit = RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, screen, cam, out var local);
            var rect = _rt.rect;
            spot = new Vector2((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height);
            return hit;
        }

        private void OnDestroy() => ReleaseLayers();
    }
}
