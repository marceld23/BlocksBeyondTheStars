// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using TMPro;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The landing pads in sight on the pilot's screen (#4797). Free: four corners and a circle. The player's own: a closed square and a
    /// house. Taken: corners and a cross. Locked: corners and a lock. The chosen pad is larger, in a second frame with an arrow on it.
    /// The chosen and the nearest one are pointed at from the edge of the screen when they are out of the picture. The marks hang on
    /// the flight display's canvas and stand still but for the way the world moves; they cost the same at every graphics level.
    /// </summary>
    public sealed class PadMarksUi : MonoBehaviour
    {
        private const float HeightSeconds = 1f;  // so long a height counts
        private const float OverPad = 1.5f;      // blocks
        private const float ReadWithin = 170f;   // a mark this near to the middle of the screen says its name
        private const float EdgeMargin = 40f;    // pixels

        public AtmosphereFlight Flight;

        private static readonly Color Chosen = Color.white;

        private readonly List<PadMarkSign> _signs = new List<PadMarkSign>();
        private readonly Dictionary<LandingPadRef, (float Top, float Until)> _heights = new Dictionary<LandingPadRef, (float Top, float Until)>();
        private RectTransform _root;
        private SpaceEdgeMarker _toChosen, _toNearest;
        private AirGroundSource _ground;
        private int _epoch;

        private GameBootstrap Game => Flight != null ? Flight.Game : null;

        /// <summary>What a mark is called: "Pad 3", a base's own name for its pad, or the name of the whole base or city.</summary>
        internal static string NameOf(PadMark mark, NetLandingPad[] pads, Func<string, string> loc)
        {
            var pad = mark.Pad;
            if (!pad.Base)
            {
                return loc("ui.air.pad_name").Replace("{0}", (pad.Index + 1).ToString());
            }

            return !mark.WholeBase ? BasePadText.Name(pad, pads, loc)
                : pad.City ? loc("ui.cityport.title").Replace("{city}", pad.BaseName)
                : BasePadText.BaseName(pad.BaseName, loc);
        }

        // Late, so that the ship and the camera stand where they are drawn.
        private void LateUpdate()
        {
            bool show = Game != null && Game.Airborne && Flight.ShipTransform != null && Flight.Camera != null && !Game.MenuOpen
                && !GameBootstrap.HudHidden && Game.Localizer != null && Game.Views.FlightHud is { Root: not null };
            if (show && _root == null)
            {
                Build(Game.Views.FlightHud.Root);
            }

            if (_root != null && _root.gameObject.activeSelf != show)
            {
                _root.gameObject.SetActive(show);
            }

            if (show)
            {
                ShowMarks();
            }
        }

        private void OnDestroy()
        {
            if (_root != null)
            {
                Destroy(_root.gameObject);
            }
        }

        private void Build(Transform canvas)
        {
            var go = new GameObject("PadMarks", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            go.transform.SetAsFirstSibling(); // behind the readings and the pad list
            _root = go.GetComponent<RectTransform>();
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;
            UiKit.AddSubCanvas(go); // moves every frame: a batch of its own
            _signs.Clear();
            _toNearest = new SpaceEdgeMarker(_root, "ToTheNearest", 24f, withLabel: true);
            _toChosen = new SpaceEdgeMarker(_root, "ToTheChosen", 30f, withLabel: true);
        }

        private void ShowMarks()
        {
            if (_ground == null || _epoch != Game.WorldEpoch)
            {
                _epoch = Game.WorldEpoch;
                _ground = new AirGroundSource(Game);
                _heights.Clear();
            }

            var sight = Flight.Pads;
            int used = 0;
            foreach (var mark in sight.Marks)
            {
                if (used == _signs.Count)
                {
                    _signs.Add(new PadMarkSign(_root));
                }

                used += ShowMark(_signs[used], mark) ? 1 : 0;
            }

            for (int i = used; i < _signs.Count; i++)
            {
                _signs[i].Hide();
            }

            PointTo(_toChosen, sight.Selected, Chosen, doubled: true);
            PointTo(_toNearest, ReferenceEquals(sight.Nearest, sight.Selected) ? null : sight.Nearest, UiKit.Cyan, doubled: false);
        }

        private bool ShowMark(PadMarkSign sign, PadMark mark)
        {
            var place = OnScreen(mark);
            if (!place.OnScreen)
            {
                return false;
            }

            var at = ToCanvas(place.X, place.Y);
            float scale = UiKit.UserScale * (mark.Selected ? 1.25f : Mathf.Lerp(1f, 0.7f, mark.Distance / PadSight.MaxRange));
            bool named = mark.Selected || mark.Nearest || at.magnitude < ReadWithin * UiKit.UserScale;
            sign.Show(at, scale, mark.Look, mark.Selected, named ? LineOf(mark) : string.Empty);
            return true;
        }

        private void PointTo(SpaceEdgeMarker marker, PadMark mark, Color colour, bool doubled)
        {
            if (mark == null || OnScreen(mark) is not { OnScreen: false } edge)
            {
                marker.Hide();
                return;
            }

            marker.Place(ToCanvas(edge.X, edge.Y), edge.AngleDeg, colour, hollow: !doubled, doubled, UiKit.UserScale);
            marker.SetLabel(DistanceOf(mark) + " m");
        }

        private (bool OnScreen, float X, float Y, float AngleDeg) OnScreen(PadMark mark)
        {
            var at = Flight.Camera.WorldToScreenPoint(FarSightView.Bent(Game.ScenePos(mark.X, HeightOf(mark), mark.Z)));
            return SpaceTargeting.EdgePlacement(at.x, at.y, at.z, Screen.width, Screen.height, margin: EdgeMargin);
        }

        private Vector2 ToCanvas(float x, float y)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, new Vector2(x, y), null, out var at);
            return at;
        }

        /// <summary>A base knows how high its pads are; an old pad lies on the ground, and the list does not say how high that is.</summary>
        private float HeightOf(PadMark mark)
        {
            var pad = mark.Pad;
            if (pad.Base)
            {
                return (mark.WholeBase ? pad.BaseY : pad.CellY) + 1f + OverPad;
            }

            if (_heights.TryGetValue(mark.Ref, out var known) && Time.time < known.Until)
            {
                return known.Top;
            }

            int x = SquareMiddle(WorldConstants.WrapX(pad.X, Game.Circumference)), z = SquareMiddle(WorldConstants.WrapZ(pad.Z, Game.Circumference));
            float top = (_ground.TryBuiltTop(x, z, out float built) ? built : _ground.SeedTop(x, z)) + OverPad;
            _heights[mark.Ref] = (top, Time.time + HeightSeconds);
            return top;
        }

        private static int SquareMiddle(int at)
            => (Mathf.FloorToInt(at / (float)FlightHeights.CellSize) * FlightHeights.CellSize) + (FlightHeights.CellSize / 2);

        private string LineOf(PadMark mark)
        {
            var loc = Game.Localizer;
            string state = loc.Get(mark.Look switch
            {
                PadLook.Own => "ui.air.pad_own",
                PadLook.Taken => "ui.air.pad_taken",
                PadLook.Locked => "ui.air.pad_locked",
                _ => "ui.air.pad_free",
            });
            return loc.Get("ui.air.pad_line").Replace("{1}", DistanceOf(mark)).Replace("{2}", state).Replace("{0}", NameOf(mark, Flight.PadList, loc.Get));
        }

        private static string DistanceOf(PadMark mark)
            => (mark.Distance < 100f ? Mathf.RoundToInt(mark.Distance) : Mathf.RoundToInt(mark.Distance / 10f) * 10).ToString();
    }

    /// <summary>One mark of <see cref="PadMarksUi"/>, drawn from lines: every state has a shape of its own.</summary>
    internal sealed class PadMarkSign
    {
        private const float Half = 22f, Corner = 10f, Wide = 30f, Thick = 4f, Shade = 4f;

        private static readonly Color Dark = new Color(0.02f, 0.05f, 0.10f, 0.75f); // readable over snow
        private static readonly Color Grey = new Color(0.78f, 0.80f, 0.84f);
        private static readonly Color Orange = new Color(1f, 0.62f, 0.25f);
        private static readonly Color Green = new Color(0.45f, 0.95f, 0.55f);

        private readonly RectTransform _root;
        private readonly GameObject[] _looks = new GameObject[(int)PadLook.Own + 1]; // built when first needed
        private readonly TMP_Text _label;
        private GameObject _frame;
        private string _text = string.Empty;

        internal PadMarkSign(Transform parent)
        {
            _root = Group(parent, "Pad");
            _label = UiText.Add(_root, -170f, Wide + 4f, 340f, 28f, string.Empty, 20f, UiKit.TextCol, TextAnchor.MiddleCenter, look: UiText.Look.Outline);
            _label.richText = false; // players name their pads
            UiText.Fit(_label, 13f);
        }

        internal void Hide()
        {
            if (_root != null && _root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(false);
            }
        }

        internal void Show(Vector2 at, float scale, PadLook look, bool chosen, string text)
        {
            _root.gameObject.SetActive(true);
            _root.anchoredPosition = at;
            _root.localScale = new Vector3(scale, scale, 1f);
            if (_looks[(int)look] == null)
            {
                _looks[(int)look] = Draw(look);
            }

            for (int i = 0; i < _looks.Length; i++)
            {
                if (_looks[i] != null)
                {
                    _looks[i].SetActive(i == (int)look);
                }
            }

            if (chosen && _frame == null)
            {
                _frame = DrawFrame();
            }

            if (_frame != null)
            {
                _frame.SetActive(chosen);
            }

            if (_text != text)
            {
                _text = text;
                _label.text = text;
            }
        }

        /// <summary>A point without a size, so that its children count from the middle, y down.</summary>
        private static RectTransform Group(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private GameObject Draw(PadLook look)
        {
            var at = Group(_root, look.ToString());
            switch (look)
            {
                case PadLook.Own:
                    Path(at, Green, true, (-Half, -Half), (Half, -Half), (Half, Half), (-Half, Half));
                    Path(at, Green, false, (-12f, 0f), (0f, -11f), (12f, 0f));
                    Path(at, Green, false, (-8f, 0f), (-8f, 10f), (8f, 10f), (8f, 0f));
                    break;
                case PadLook.Taken:
                    Corners(at, Grey);
                    Path(at, Grey, false, (-9f, -9f), (9f, 9f));
                    Path(at, Grey, false, (9f, -9f), (-9f, 9f));
                    break;
                case PadLook.Locked:
                    Corners(at, Orange);
                    Path(at, Orange, false, (-5f, 0f), (-5f, -9f), (5f, -9f), (5f, 0f));
                    UiKit.AddImage(at, -9f, 0f, 18f, 13f, UiKit.SolidSprite, Orange);
                    break;
                default:
                    Corners(at, UiKit.Cyan);
                    UiKit.AddImage(at, -13f, -13f, 26f, 26f, SpaceTargetHud.RingSprite, UiKit.Cyan);
                    break;
            }

            return at.gameObject;
        }

        /// <summary>Of the chosen pad: a second frame round the first, and an arrow on it.</summary>
        private GameObject DrawFrame()
        {
            var at = Group(_root, "Chosen");
            Path(at, Color.white, true, (-Wide, -Wide), (Wide, -Wide), (Wide, Wide), (-Wide, Wide));
            var arrow = UiKit.AddImage(at, 0f, 0f, 24f, 20f, UiKit.TriangleSprite, Color.white).rectTransform;
            arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.anchoredPosition = new Vector2(0f, Wide + 18f);
            arrow.localRotation = Quaternion.Euler(0f, 0f, 180f); // down onto the pad
            return at.gameObject;
        }

        private static void Corners(Transform at, Color colour)
        {
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? -1f : 1f, y = (i & 2) == 0 ? -1f : 1f;
                Path(at, colour, false, (x * (Half - Corner), y * Half), (x * Half, y * Half), (x * Half, y * (Half - Corner)));
            }
        }

        /// <summary>A line through these points, with a dark one under it.</summary>
        private static void Path(Transform at, Color colour, bool closed, params (float X, float Y)[] points)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < points.Length - (closed ? 0 : 1); i++)
                {
                    var (a, b) = (points[i], points[(i + 1) % points.Length]);
                    FlightHud.Stroke(at, a.X, a.Y, b.X, b.Y, pass == 0 ? Thick + Shade : Thick, pass == 0 ? Dark : colour);
                }
            }
        }
    }
}
