// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Client.FlightCockpit;
using BlocksBeyondTheStars.Networking.Messages;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The first-person flight view of a Guardian ship (#4676): what its AI sees. Plain UI under the flight HUD, no
    /// full-screen effect: a soft dark-red edge, fine scan lines, corner frames, a ring round the middle, brackets with
    /// distance and hull at the nearest few ships, stations, wrecks and rocks, and two columns of running numbers where the
    /// HUD leaves room. The rules are in <see cref="GuardianSight"/>.
    /// <para>
    /// Nothing blinks. The lines drift and the ring turns slowly; with "reduce motion" both stand still and the numbers stop.
    /// The object the target lock or the scanner frames keeps that one frame. Labels and numbers change a few times a
    /// second, the numbers without allocating.
    /// </para>
    /// </summary>
    internal sealed class GuardianSightView
    {
        /// <summary>Under everything else on screen: the player's own HUD frame (6), the labels (8), the HUD (10, 12).</summary>
        private const int SortingOrder = 5;

        private const float CornerX = 0.31f, CornerY = 0.30f, CornerLen = 46f, CornerThick = 2f, RingSize = 300f, StatusRowH = 40f;

        /// <summary>The share of the edge's strength while the visor draws the HUD: its picture lies under this canvas then.</summary>
        private const float EdgeUnderVisor = 0.55f;

        private static readonly Color Edge = new Color(0.34f, 0.015f, 0.01f, 0.52f), Lines = new Color(1f, 0.16f, 0.10f, 0.045f),
            Frame = new Color(1f, 0.24f, 0.16f, 0.38f), Ring = new Color(1f, 0.26f, 0.18f, 0.34f), Digits = new Color(1f, 0.30f, 0.20f, 0.42f),
            Enemy = new Color(1f, 0.30f, 0.20f, 0.95f), Other = new Color(0.95f, 0.46f, 0.38f, 0.55f);

        private readonly GuardianSightTargets _targets = new GuardianSightTargets();
        private readonly List<(string Id, SpaceView.RemoteAvatar Pilot)> _ships = new List<(string, SpaceView.RemoteAvatar)>(); // the other pilots and traders in view
        private readonly SpaceTargetFrame[] _brackets = new SpaceTargetFrame[GuardianSight.MaxBrackets];
        private readonly string[] _marked = new string[GuardianSight.MaxBrackets];
        private readonly Image[] _corners = new Image[8];
        private readonly TMP_Text[] _columns = new TMP_Text[2];
        private readonly HudRect[] _places = new HudRect[2];
        private readonly List<HudRect> _taken = new List<HudRect>();
        private readonly char[] _digits = new char[GuardianNumbers.Length((int)(GuardianSightLayout.MaxH / GuardianSightLayout.RowH))];

        private Canvas _canvas;
        private RectTransform _rect, _ring;
        private RawImage _edge, _lines;
        private Texture2D _lineTex, _edgeTex, _ringTex;
        private Vector2 _size;
        private float _nextStep, _drift;
        private int _step;

        internal void Show(SpaceView view)
        {
            EnsureBuilt();
            if (!_canvas.enabled)
            {
                _canvas.enabled = true;
                _nextStep = 0f;
                _edge.color = UiKit.HudCamera != null ? new Color(Edge.r, Edge.g, Edge.b, Edge.a * EdgeUnderVisor) : Edge;
            }

            var size = _rect.rect.size;
            if (size != _size)
            {
                _size = size;
                PlaceCorners();
            }

            Move();
            bool step = Time.unscaledTime >= _nextStep;
            if (step)
            {
                _nextStep = Time.unscaledTime + (1f / GuardianSight.NumbersPerSecond);
                _step += UiKit.ReducedMotion ? 0 : 1;
                PlaceNumbers();
            }

            DrawBrackets(view, step);
        }

        internal void Hide()
        {
            if (_canvas != null && _canvas.enabled)
            {
                _canvas.enabled = false;
            }
        }

        internal void Destroy()
        {
            foreach (Object owned in new Object[] { _canvas != null ? _canvas.gameObject : null, _lineTex, _edgeTex, _ringTex })
            {
                if (owned != null)
                {
                    Object.Destroy(owned);
                }
            }
        }

        // ---------------- The picture ----------------

        private void EnsureBuilt()
        {
            if (_canvas != null)
            {
                return;
            }

            _canvas = UiKit.CreateCanvas("Guardian Sight", UiKit.HudRefW, UiKit.HudRefH, userScalable: true);
            _canvas.sortingOrder = SortingOrder;
            if (_canvas.TryGetComponent<GraphicRaycaster>(out var clicks))
            {
                clicks.enabled = false; // nothing on it takes a click
            }

            _canvas.enabled = false;
            _rect = (RectTransform)_canvas.transform;
            _size = Vector2.zero;
            if (_edgeTex == null)
            {
                _edgeTex = EdgeTexture();
                _lineTex = LineTexture();
                _ringTex = RingTexture();
            }

            _edge = Layer(_rect, "Edge", own: false).gameObject.AddComponent<RawImage>();
            _edge.texture = _edgeTex;
            _edge.raycastTarget = false;
            BuildCorners();

            // The moving parts have a canvas of their own: only they are batched anew when they move.
            var moving = Layer(_rect, "Moving", own: true);
            _lines = Layer(moving, "Lines", own: false).gameObject.AddComponent<RawImage>();
            _lines.texture = _lineTex;
            _lines.color = Lines;
            _lines.raycastTarget = false;
            var ring = NewRect(moving, "Ring").gameObject.AddComponent<RawImage>();
            ring.texture = _ringTex;
            ring.color = Ring;
            ring.raycastTarget = false;
            _ring = ring.rectTransform;
            _ring.sizeDelta = new Vector2(RingSize, RingSize);

            var numbers = Layer(_rect, "Numbers", own: true);
            for (int i = 0; i < _columns.Length; i++)
            {
                _columns[i] = UiText.Add(numbers, 0f, 0f, GuardianSightLayout.ColumnW, GuardianSightLayout.MaxH, string.Empty, 13f, Digits,
                    i == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight);
                _columns[i].richText = false;
                _places[i] = default;
            }

            var targets = Layer(_rect, "Targets", own: true);
            for (int i = 0; i < _brackets.Length; i++)
            {
                _brackets[i] = new SpaceTargetFrame(targets, "Mark" + i, chargeRing: false);
                _marked[i] = null;
            }
        }

        private static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        private static RectTransform Layer(Transform parent, string name, bool own)
        {
            var rt = NewRect(parent, name);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            if (own)
            {
                UiKit.AddSubCanvas(rt.gameObject);
            }

            return rt;
        }

        private void BuildCorners()
        {
            for (int i = 0; i < _corners.Length; i++)
            {
                var bar = NewRect(_rect, "Corner" + i).gameObject.AddComponent<Image>();
                bar.sprite = UiKit.SolidSprite;
                bar.color = Frame;
                bar.raycastTarget = false;
                bar.rectTransform.sizeDelta = i % 2 == 0 ? new Vector2(CornerLen, CornerThick) : new Vector2(CornerThick, CornerLen);
                _corners[i] = bar;
            }
        }

        private void PlaceCorners()
        {
            for (int i = 0; i < _corners.Length; i++)
            {
                float sx = (i / 2) % 2 == 0 ? -1f : 1f, sy = i < 4 ? 1f : -1f;
                float x = sx * _size.x * CornerX, y = sy * _size.y * CornerY;
                _corners[i].rectTransform.anchoredPosition = i % 2 == 0
                    ? new Vector2(x - (sx * CornerLen * 0.5f), y)
                    : new Vector2(x, y - (sy * CornerLen * 0.5f));
            }

            _lines.uvRect = new Rect(0f, _drift, 1f, _size.y / GuardianSight.LinePitch);
        }

        private void Move()
        {
            if (UiKit.ReducedMotion)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            _drift = Mathf.Repeat(_drift + (dt * GuardianSight.LineDrift / GuardianSight.LinePitch), 1f); // up through the texture = down the screen
            _lines.uvRect = new Rect(0f, _drift, 1f, _size.y / GuardianSight.LinePitch);
            _ring.localRotation = Quaternion.Euler(0f, 0f, _ring.localEulerAngles.z - (dt * GuardianSight.RingTurn));
        }

        // ---------------- The running numbers ----------------

        private void PlaceNumbers()
        {
            float w = _size.x, h = _size.y;
            _taken.Clear();
            _taken.Add(new HudRect(0f, 0f, 260f, HudUi.VitalsBottomY + StatusRowH)); // location, vitals, credits, ship status
            _taken.Add(new HudRect(HudZones.CommsX, h - 330f, HudZones.CommsW, 330f)); // VEGA's speech and its folded tab
            // The right column is laid out in the HUD's 1536 frame; on a wider picture the edge beside it is free.
            _taken.Add(new HudRect(HudZones.RightEdge - TouchHudLayout.PlanetCardW, 0f, TouchHudLayout.PlanetCardW,
                HudZones.PlanetCardUp ? h : Mathf.Max(HudZones.FreeContextTop, HudZones.SpaceRadarBottom) + 12f));
            _taken.Add(new HudRect(0f, h - 48f, w, 48f)); // the key hint
            var touch = HudZones.Touch;
            for (int i = 0; i < touch.Controls.Count; i++)
            {
                _taken.Add(touch.Controls[i]);
            }

            for (int i = 0; i < _columns.Length; i++)
            {
                var place = GuardianSightLayout.Column(w, h, right: i == 1, _taken);
                var column = _columns[i];
                int rows = GuardianSightLayout.Rows(place);
                if (column.enabled != rows > 0)
                {
                    column.enabled = rows > 0;
                }

                if (rows == 0)
                {
                    continue;
                }

                if (!place.Equals(_places[i]))
                {
                    _places[i] = place;
                    UiKit.Place(column.gameObject, place.X, place.Y, place.W, place.H);
                }

                column.SetCharArray(_digits, 0, GuardianNumbers.Fill(_digits, rows, _step, i + 1));
            }
        }

        // ---------------- The brackets ----------------

        private void DrawBrackets(SpaceView view, bool step)
        {
            int shown = 0;
            if (view.Game.Space != null && view._root != null)
            {
                var entities = view.Game.Space.Entities;
                _targets.Clear();
                PickEntities(view, entities);
                PickShips(view);
                for (; shown < _targets.Count; shown++)
                {
                    int pick = _targets[shown];
                    if (pick >= 0)
                    {
                        var e = entities[pick];
                        PlaceBracket(view, shown, e.Id, WorldOf(view, e), view.EscortCruisers.FrameRadius(e.Id, view.Scanner.TargetRadius(e)), e.Hostile, e.Hull, e.HullMax, step);
                    }
                    else
                    {
                        // The distance only: how much hull another ship has left is not sent.
                        var (id, pilot) = _ships[~pick];
                        PlaceBracket(view, shown, id, pilot.Ship.transform.position, RadiusOf(pilot), hostile: false, 0f, 0f, step);
                    }
                }
            }

            for (; shown < _brackets.Length; shown++)
            {
                _brackets[shown].Hide();
                _marked[shown] = null;
            }
        }

        private void PickEntities(SpaceView view, NetCombatEntity[] entities)
        {
            if (entities == null)
            {
                return;
            }

            string scanned = view.Scanner._scanFrame != null && view.Scanner._scanFrame.Visible ? view.Scanner._scanTargetKey : null;
            for (int i = 0; i < entities.Length; i++)
            {
                var e = entities[i];
                if (e == null || !GuardianSight.Marks(e.Kind) || view.TargetLock.IsLockedEntity(e.Id) || Scanned(scanned, e.Id))
                {
                    continue; // the lock and the scanner have their own frame on it
                }

                Offer(view, i, WorldOf(view, e));
            }
        }

        /// <summary>The ships of the other pilots and of the traders: they come with the players, not with the things in space.
        /// A place in <see cref="_ships"/> is offered as its complement, below zero.</summary>
        private void PickShips(SpaceView view)
        {
            _ships.Clear();
            foreach (var other in view._remotePlayers)
            {
                var pilot = other.Value;
                if (pilot.Ship == null || !pilot.Ship.activeInHierarchy || view.TargetLock.IsLockedPilot(other.Key))
                {
                    continue; // no ship out here (a spacewalk, a trader gone into the clouds), or the lock has its frame on it
                }

                Offer(view, ~_ships.Count, pilot.Ship.transform.position);
                _ships.Add((other.Key, pilot));
            }
        }

        private void Offer(SpaceView view, int pick, Vector3 world)
        {
            var screen = view.Camera.WorldToScreenPoint(world);
            if (screen.z > 0f && screen.x > 0f && screen.y > 0f && screen.x < Screen.width && screen.y < Screen.height)
            {
                _targets.Offer(pick, DistanceTo(view, world));
            }
        }

        private static float DistanceTo(SpaceView view, Vector3 world)
            => Vector3.Distance(view._ship.transform.localPosition, view._root.transform.InverseTransformPoint(world));

        /// <summary>A ship whose pilot is on a spacewalk is drawn at full size (<c>SpaceView.PlaceRemoteShip</c>).</summary>
        private static float RadiusOf(SpaceView.RemoteAvatar pilot)
            => pilot.Eva && pilot.Voxel ? SpaceTargetLock.PilotLockRadius / SpaceView.FlightShipScale : SpaceTargetLock.PilotLockRadius;

        /// <summary>The scanner's key for an entity is "e:" and its id (<c>SpaceScanner.ScanTarget.Key</c>).</summary>
        private static bool Scanned(string key, string id)
            => key != null && id != null && key.Length == id.Length + 2 && key[0] == 'e' && key.EndsWith(id, System.StringComparison.Ordinal);

        private void PlaceBracket(SpaceView view, int slot, string id, Vector3 world, float radius, bool hostile, float hull, float hullMax, bool step)
        {
            var screen = view.Camera.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, null, out var at);
            float r = radius * view._root.transform.lossyScale.x;
            var rim = view.Camera.WorldToScreenPoint(world + (view.Camera.transform.right * r));
            float half = SpaceTargeting.LockFrameHalf(Vector2.Distance(screen, rim) / Mathf.Max(0.01f, _canvas.scaleFactor));
            var colour = hostile ? Enemy : Other;
            var frame = _brackets[slot];
            frame.Place(at, half, TargetFrameShape.Corners, colour, hostile ? 2.5f : 1.5f);
            if (step || !string.Equals(_marked[slot], id, System.StringComparison.Ordinal))
            {
                _marked[slot] = id;
                frame.SetLabel(GuardianSight.Label(DistanceTo(view, world), hull, hullMax, view.Loc("ui.space.km_fmt", null)), colour);
            }
        }

        /// <summary>Where a thing is drawn: its model, else its hull, else where the server has it — like the target lock.</summary>
        private static Vector3 WorldOf(SpaceView view, NetCombatEntity e)
        {
            if (view._entities.TryGetValue(e.Id, out var model) && model != null && model.activeSelf)
            {
                return model.transform.position;
            }

            return view._structs.TryGetValue(e.Id, out var hull) && hull != null
                ? view._root.transform.TransformPoint(hull.Pos)
                : view._root.transform.TransformPoint(new Vector3(e.X, e.Y, e.Z));
        }

        // ---------------- Its three small textures ----------------

        /// <summary>Clear in the middle, soft towards the edges and fullest in the corners.</summary>
        private static Texture2D EdgeTexture()
            => Paint(96, 96, TextureWrapMode.Clamp, (x, y) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.42f, Mathf.Sqrt((x * x) + (y * y)))));

        /// <summary>One line of the scan pattern: it repeats down the picture.</summary>
        private static Texture2D LineTexture()
            => Paint(1, 8, TextureWrapMode.Repeat, (x, y) => Mathf.Max(0f, 1f - (Mathf.Abs(y) * 2.2f)));

        /// <summary>A thin ring in four arcs with a finer dashed one inside.</summary>
        private static Texture2D RingTexture()
            => Paint(256, 256, TextureWrapMode.Clamp, (x, y) =>
            {
                float d = Mathf.Sqrt((x * x) + (y * y)), turn = Mathf.Repeat(Mathf.Atan2(y, x) / (2f * Mathf.PI), 1f);
                float quarter = Mathf.Repeat(turn * 4f, 1f), tick = Mathf.Repeat(turn * 72f, 1f);
                float outer = quarter > 0.12f && quarter < 0.88f ? Mathf.Clamp01(1.6f - (Mathf.Abs(d - 0.95f) * 110f)) : 0f;
                float inner = tick < 0.35f ? Mathf.Clamp01(2.6f - (Mathf.Abs(d - 0.88f) * 90f)) * 0.7f : 0f;
                return Mathf.Max(outer, inner);
            });

        private static Texture2D Paint(int w, int h, TextureWrapMode wrap, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float a = alpha(((x + 0.5f) / w * 2f) - 1f, ((y + 0.5f) / h * 2f) - 1f);
                    px[(y * w) + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
