// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.FlightCockpit
{
    /// <summary>What a display of the dashboard shows.</summary>
    public enum CockpitDisplayKind
    {
        Speed,
        Hull,
        Shield,
        Boost,
        Attitude,
    }

    /// <summary>The picture the cockpit is laid out for. Lengths are in half picture heights.</summary>
    public readonly struct CockpitView : IEquatable<CockpitView>
    {
        public CockpitView(float aspect, float hudHalf, bool touch = false, float touchStrip = 0f, float keyHint = 0f)
        {
            Aspect = Math.Min(Math.Max(aspect, 0.4f), 4f);
            HudHalf = Math.Max(0f, hudHalf);
            Touch = touch;
            TouchStrip = touch ? Math.Max(0f, touchStrip) : 0f;
            KeyHint = Math.Max(0f, keyHint);
        }

        /// <summary>Picture width over picture height.</summary>
        public float Aspect { get; }

        /// <summary>Half the width of the flight strip at the bottom of the HUD (instruments and systems bar).</summary>
        public float HudHalf { get; }

        /// <summary>On-screen touch controls are up: the displays go into the strip under them.</summary>
        public bool Touch { get; }

        /// <summary>How high the strip under the touch controls is.</summary>
        public float TouchStrip { get; }

        /// <summary>How far the HUD's line of keys at the lower edge reaches up; it grows with the UI scale.</summary>
        public float KeyHint { get; }

        public bool Equals(CockpitView other)
            => Aspect.Equals(other.Aspect) && HudHalf.Equals(other.HudHalf) && Touch == other.Touch
               && TouchStrip.Equals(other.TouchStrip) && KeyHint.Equals(other.KeyHint);

        public override bool Equals(object? obj) => obj is CockpitView other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Aspect, HudHalf, Touch, TouchStrip, KeyHint);
    }

    /// <summary>A flat panel of the dashboard, seen from the eye: a point of the picture on it has one depth.</summary>
    public readonly struct CockpitPlane
    {
        private readonly float _topY, _topZ, _bottomY, _bottomZ;

        /// <param name="topV">Height of the panel's upper edge in the picture.</param>
        /// <param name="topZ">Depth of the upper edge.</param>
        /// <param name="bottomV">Height of the lower edge in the picture.</param>
        /// <param name="bottomZ">Depth of the lower edge.</param>
        public CockpitPlane(float topV, float topZ, float bottomV, float bottomZ)
        {
            _topY = topV * topZ;
            _topZ = topZ;
            _bottomY = bottomV * bottomZ;
            _bottomZ = bottomZ;
        }

        /// <summary>The depth of the panel where the picture's height is <paramref name="v"/>.</summary>
        public float DepthAt(float v)
        {
            float t = ((v * _topZ) - _topY) / ((_bottomY - _topY) - (v * (_bottomZ - _topZ)));
            return _topZ + ((_bottomZ - _topZ) * t);
        }
    }

    /// <summary>Where a display sits: a rectangle of the picture on a panel.</summary>
    public readonly struct CockpitSlot
    {
        private readonly CockpitPlane _plane;

        public CockpitSlot(CockpitDisplayKind kind, float x0, float x1, float v0, float v1, CockpitPlane plane)
        {
            Kind = kind;
            X0 = x0;
            X1 = x1;
            V0 = v0;
            V1 = v1;
            _plane = plane;
        }

        public CockpitDisplayKind Kind { get; }

        public float X0 { get; }

        public float X1 { get; }

        /// <summary>The lower edge.</summary>
        public float V0 { get; }

        /// <summary>The upper edge.</summary>
        public float V1 { get; }

        public float Width => X1 - X0;

        public float Height => V1 - V0;

        /// <summary>The place at (<paramref name="x"/>, <paramref name="y"/>) of the display, 0…1 from its lower left
        /// corner, a hair in front of its frame.</summary>
        public Vector3 At(float x, float y)
        {
            float v = V0 + (Height * y);
            return CockpitMeshData.At(X0 + (Width * x), v, _plane.DepthAt(v) * CockpitLayout.DisplayRise);
        }
    }

    /// <summary>
    /// The cockpit of ordinary ships in the first-person flight view (#4676), laid out for one picture shape: two slanted
    /// side struts, a slim upper frame with rounded corners, the dashboard along the lower edge with a raised console in
    /// front of the pilot, up to five small displays and a few buttons and lights. Everything is a box with free corners,
    /// given as places in the picture (half picture heights from the middle) and a depth — so the layout holds for every
    /// field of view, and a test can check that the middle of the picture stays free (<see cref="FreeWidth"/>,
    /// <see cref="FreeHeight"/>), leaning included. No Unity types; the view builds one mesh from it.
    /// </summary>
    public sealed class CockpitLayout
    {
        /// <summary>The share of the picture's width and height in the middle that no part ever reaches into.</summary>
        public const float FreeWidth = 0.70f, FreeHeight = 0.65f;

        /// <summary>How far in front of their panel a display's frame and its picture lie, as a share of the depth.</summary>
        internal const float BezelRise = 0.985f, DisplayRise = 0.98f;

        /// <summary>The parts run on this far past the picture's edge: leaning never shows where they end.</summary>
        private const float Overhang = 0.25f, OutV = 1.25f;

        private const float FrameNearZ = 0.80f, FrameFarZ = 0.98f;
        private const float Bevel = 0.04f; // the frame's darker inner edge
        private const float DisplayTop = -0.785f, DisplayBottom = -0.912f, SlotGap = 0.022f, MaxSlotW = 0.30f, MinSlotW = 0.15f;
        private const float TouchDepth = 0.56f;

        /// <summary>The edges of the open window: the upper frame, the dashboard's hood and the raised console.</summary>
        private const float WindowTop = 0.915f, WindowBottom = -0.72f, ConsoleTop = -0.70f;

        /// <summary>The lower and upper end of the slanted edge in the window's upper corners, and how far it reaches in.</summary>
        private const float CornerLow = 0.72f, CornerHigh = 0.925f, CornerReach = 0.20f;

        /// <summary>Over this last stretch before the window's edge the star's glare on the HUD fades out.</summary>
        private const float GlareFade = 0.05f;

        /// <summary>The side panels that face the pilot, and the raised console between them.</summary>
        private static readonly CockpitPlane SidePlane = new CockpitPlane(-0.77f, 0.82f, -OutV, 0.68f);
        private static readonly CockpitPlane ConsolePlane = new CockpitPlane(-0.73f, 0.77f, -OutV, 0.58f);
        private static readonly CockpitPlane TouchPlane = new CockpitPlane(-0.80f, TouchDepth, -OutV, TouchDepth);

        private readonly CockpitView _view;
        private readonly CockpitPalette _paint;
        private readonly float _k;        // narrow windows get slimmer struts
        private readonly float _console;  // half the console's width
        private readonly float _slotBottom; // the lower edge of the displays beside the flight strip

        private CockpitLayout(CockpitView view, CockpitPalette paint)
        {
            _view = view;
            _paint = paint;
            _k = Math.Min(1f, view.Aspect / 1.2f);
            _console = Math.Min(0.46f, 0.30f * view.Aspect);

            // Over the line of keys at every UI scale; one so big that it leaves no room lies over them.
            _slotBottom = Math.Min(Math.Max(DisplayBottom, view.KeyHint - 1f + 0.012f), DisplayTop - 0.05f);
        }

        /// <summary>Everything that stands still: one mesh, one draw call.</summary>
        public CockpitMeshData Mesh { get; } = new CockpitMeshData();

        /// <summary>The displays, from left to right.</summary>
        public List<CockpitSlot> Slots { get; } = new List<CockpitSlot>();

        public static CockpitLayout Build(CockpitView view, CockpitPalette paint)
        {
            var layout = new CockpitLayout(view, paint);
            layout.AddFrame();
            layout.AddDashboard();
            if (view.Touch)
            {
                layout.AddTouchSlots();
            }
            else
            {
                layout.AddSideSlots();
            }

            foreach (var slot in layout.Slots)
            {
                layout.AddBezel(slot);
            }

            return layout;
        }

        /// <summary>The strip at the bottom of the picture that no touch control over the middle columns reaches, in half
        /// picture heights (0 without touch).</summary>
        public static float TouchStripOf(TouchReservation touch, float halfWidth)
        {
            if (touch == null || !touch.Any || touch.CanvasH <= 0f)
            {
                return 0f;
            }

            float half = touch.CanvasH / 2f, centre = touch.CanvasW / 2f, lowest = 0f;
            for (int i = 0; i < touch.Controls.Count; i++)
            {
                var control = touch.Controls[i];
                if (control.OverlapsX(centre - (halfWidth * half), centre + (halfWidth * half)))
                {
                    lowest = Math.Max(lowest, control.Bottom);
                }
            }

            return Math.Max(0f, touch.CanvasH - lowest) / half;
        }

        /// <summary>Half the width of the row of displays under the touch controls.</summary>
        public static float TouchRowHalf(float aspect) => Math.Min(0.85f, 0.55f * aspect);

        /// <summary>How much of a light far behind the cockpit comes through the window at a place in the picture: 1 in the
        /// open, 0 behind a strut, the upper frame or the dashboard, with a short fade before the edge. The star's lens flare
        /// lies on the HUD, over the cockpit, and asks this so that it does not shine through the ship.</summary>
        public float Window(float hx, float v)
        {
            hx = Math.Abs(hx);
            float side = Inner(v) - hx, top = WindowTop - v;
            float bottom = v - (hx < _console - 0.03f ? ConsoleTop : WindowBottom);

            // The slanted edge from (lowX, CornerLow) up to (highX, CornerHigh).
            float lowX = Inner(CornerLow), run = lowX - CornerX(), rise = CornerHigh - CornerLow;
            float corner = (((lowX - hx) * rise) + ((CornerLow - v) * run)) / (float)Math.Sqrt((run * run) + (rise * rise));
            float inside = Math.Min(Math.Min(side, top), Math.Min(bottom, corner));
            return inside >= GlareFade ? 1f : inside > 0f ? inside / GlareFade : 0f;
        }

        /// <summary>Where the slanted edge of an upper corner meets the upper frame.</summary>
        private float CornerX() => Inner(1f) - (CornerReach * _k);

        /// <summary>The inner edge of the right strut at the picture height <paramref name="v"/>.</summary>
        private float Inner(float v)
        {
            float limit = (FreeWidth * _view.Aspect) + (0.045f * _k);
            float bottom = Math.Max(limit, _view.Aspect - (0.10f * _k)), top = Math.Max(limit, _view.Aspect - (0.19f * _k));
            return bottom + ((top - bottom) * (v + 1f) / 2f);
        }

        // Struts, upper frame and the slanted pieces that round off the upper corners.
        private void AddFrame()
        {
            float a = _view.Aspect, outer = a + Overhang, bevel = Bevel * _k;
            for (int s = -1; s <= 1; s += 2)
            {
                Mesh.Box(CockpitPartKind.Strut,
                    Quad(s, FrameNearZ, outer, -OutV, Inner(-OutV) + bevel, -OutV, Inner(OutV) + bevel, OutV, outer, OutV),
                    Quad(s, FrameFarZ, outer, -OutV, Inner(-OutV), -OutV, Inner(OutV), OutV, outer, OutV),
                    _paint.Frame, _paint.FrameDark);

                Mesh.Box(CockpitPartKind.Gusset,
                    Quad(s, FrameNearZ + 0.01f, outer, 0.76f, Inner(0.76f) + bevel, 0.76f, CornerX() + bevel, 0.965f, outer, OutV),
                    Quad(s, FrameFarZ, outer, CornerLow, Inner(CornerLow), CornerLow, CornerX(), CornerHigh, outer, OutV),
                    _paint.Frame, _paint.FrameDark);

                // A small steady lamp on each strut, over the dashboard.
                float lamp = Inner(-0.55f) + bevel;
                Mesh.Box(CockpitPartKind.Lamp,
                    Quad(s, FrameNearZ * 0.985f, lamp + (0.012f * _k), -0.62f, lamp + (0.012f * _k), -0.50f, lamp + (0.026f * _k), -0.50f, lamp + (0.026f * _k), -0.62f),
                    Quad(s, FrameNearZ, lamp + (0.010f * _k), -0.625f, lamp + (0.010f * _k), -0.495f, lamp + (0.028f * _k), -0.495f, lamp + (0.028f * _k), -0.625f),
                    _paint.Accent, _paint.Accent, glows: true);
            }

            Mesh.Box(CockpitPartKind.UpperFrame,
                Quad(1, FrameNearZ, -outer, OutV, -outer, 0.955f, outer, 0.955f, outer, OutV),
                Quad(1, FrameFarZ, -outer, OutV, -outer, WindowTop, outer, WindowTop, outer, OutV),
                _paint.Frame, _paint.FrameDark);
        }

        // The hood over the dashboard, the panels under it and the raised console in the middle.
        private void AddDashboard()
        {
            float outer = _view.Aspect + Overhang, c = _console;
            for (int s = -1; s <= 1; s += 2)
            {
                Mesh.Box(CockpitPartKind.Coaming,
                    Quad(s, FrameNearZ, c - 0.02f, -0.775f, c - 0.02f, -0.755f, outer, -0.755f, outer, -0.775f),
                    Quad(s, 1.05f, c - 0.02f, -0.80f, c - 0.02f, WindowBottom, outer, WindowBottom, outer, -0.80f),
                    _paint.FrameDark, _paint.Frame);
                Mesh.Box(CockpitPartKind.SidePanel,
                    Panel(s, c - 0.02f, outer, -OutV, -0.77f, SidePlane, 1f),
                    Quad(s, 1.05f, c - 0.02f, -OutV, c - 0.02f, -0.78f, outer, -0.78f, outer, -OutV),
                    _paint.Panel, _paint.PanelDark);
            }

            Mesh.Box(CockpitPartKind.Console,
                new[]
                {
                    CockpitMeshData.At(-c - 0.05f, -OutV, 0.58f), CockpitMeshData.At(-c, -0.73f, 0.77f),
                    CockpitMeshData.At(c, -0.73f, 0.77f), CockpitMeshData.At(c + 0.05f, -OutV, 0.58f),
                },
                new[]
                {
                    CockpitMeshData.At(-c - 0.05f, -OutV, 1f), CockpitMeshData.At(-c + 0.03f, ConsoleTop, 0.98f),
                    CockpitMeshData.At(c - 0.03f, ConsoleTop, 0.98f), CockpitMeshData.At(c + 0.05f, -OutV, 1f),
                },
                _paint.Panel, _paint.Frame);

            if (!_view.Touch)
            {
                AddButtons(-c * 0.8f, c * 0.8f, -0.965f, -0.795f, 8, 3, ConsolePlane);
            }
        }

        // Beside the HUD's flight strip: speed, hull and shield on the right, buttons, attitude and boost on the left.
        private void AddSideSlots()
        {
            float from = Math.Max(_console + 0.05f, _view.HudHalf + 0.02f);
            float room = Inner(DisplayBottom) - 0.03f - from;
            int count = (room - (2f * SlotGap)) / 3f >= MinSlotW ? 3 : 2;
            float w = Math.Min(MaxSlotW, (room - ((count - 1) * SlotGap)) / count);
            if (w < 0.03f)
            {
                return; // a sliver of a window, or a HUD scaled over the whole width: a dashboard without displays
            }

            float At(int i) => from + (i * (w + SlotGap));
            if (count == 3)
            {
                AddButtons(-At(2) - w, -At(2), _slotBottom, DisplayTop, 4, 2, SidePlane);
                Slot(CockpitDisplayKind.Attitude, -At(1) - w, w);
                Slot(CockpitDisplayKind.Boost, -At(0) - w, w);
                Slot(CockpitDisplayKind.Speed, At(0), w);
                Slot(CockpitDisplayKind.Hull, At(1), w);
                Slot(CockpitDisplayKind.Shield, At(2), w);
                return;
            }

            Slot(CockpitDisplayKind.Speed, -At(1) - w, w);
            Slot(CockpitDisplayKind.Boost, -At(0) - w, w);
            Slot(CockpitDisplayKind.Hull, At(0), w);
            Slot(CockpitDisplayKind.Shield, At(1), w);
        }

        private void Slot(CockpitDisplayKind kind, float x0, float w)
            => Slots.Add(new CockpitSlot(kind, x0, x0 + w, _slotBottom, DisplayTop, SidePlane));

        // One slim row under the touch controls.
        private void AddTouchSlots()
        {
            const float bottom = -0.975f;
            float top = Math.Min(-1f + _view.TouchStrip - 0.012f, bottom + 0.13f);
            if (top - bottom < 0.035f)
            {
                return;
            }

            float half = TouchRowHalf(_view.Aspect), w = Math.Min(MaxSlotW, ((2f * half) - (4f * SlotGap)) / 5f);
            float x = -((5f * w) + (4f * SlotGap)) / 2f;
            var kinds = new[] { CockpitDisplayKind.Attitude, CockpitDisplayKind.Boost, CockpitDisplayKind.Speed, CockpitDisplayKind.Hull, CockpitDisplayKind.Shield };
            foreach (var kind in kinds)
            {
                Slots.Add(new CockpitSlot(kind, x, x + w, bottom, top, TouchPlane));
                x += w + SlotGap;
            }
        }

        private void AddBezel(in CockpitSlot slot)
        {
            var plane = _view.Touch ? TouchPlane : SidePlane;
            float rim = Math.Min(0.008f, slot.Height * 0.1f);
            Mesh.Box(CockpitPartKind.Bezel,
                Panel(1, slot.X0 - rim, slot.X1 + rim, slot.V0 - rim, slot.V1 + rim, plane, BezelRise),
                Panel(1, slot.X0 - (1.5f * rim), slot.X1 + (1.5f * rim), slot.V0 - (1.5f * rim), slot.V1 + (1.5f * rim), plane, 1f),
                _paint.FrameDark, _paint.PanelDark);
        }

        /// <summary>A grid of small raised buttons; every few of them are lit, steadily.</summary>
        private void AddButtons(float x0, float x1, float v0, float v1, int columns, int rows, CockpitPlane plane)
        {
            float w = (x1 - x0) / columns, h = (v1 - v0) / rows;
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < columns; col++)
                {
                    float cx = x0 + ((col + 0.5f) * w), cv = v0 + ((row + 0.5f) * h);
                    float hw = w * 0.33f, hh = h * 0.28f;
                    int pick = ((row * 5) + (col * 3)) % 8;
                    bool lit = pick < 3;
                    int rgb = pick switch { 0 => _paint.Accent, 1 => CockpitPalette.Amber, 2 => CockpitPalette.Green, _ => _paint.Button };
                    Mesh.Box(CockpitPartKind.Button,
                        Panel(1, cx - (hw * 0.85f), cx + (hw * 0.85f), cv - (hh * 0.8f), cv + (hh * 0.8f), plane, 0.988f),
                        Panel(1, cx - hw, cx + hw, cv - hh, cv + hh, plane, 1f),
                        rgb, _paint.PanelDark, lit);
                }
            }
        }

        /// <summary>A rectangle of the picture on a panel, pulled <paramref name="rise"/> of the way toward the eye.</summary>
        private static Vector3[] Panel(int side, float x0, float x1, float v0, float v1, CockpitPlane plane, float rise)
        {
            float low = plane.DepthAt(v0) * rise, high = plane.DepthAt(v1) * rise;
            return new[]
            {
                CockpitMeshData.At(side * x0, v0, low), CockpitMeshData.At(side * x0, v1, high),
                CockpitMeshData.At(side * x1, v1, high), CockpitMeshData.At(side * x1, v0, low),
            };
        }

        /// <summary>Four places of the picture at one depth, mirrored to the left with <paramref name="side"/> −1.</summary>
        private static Vector3[] Quad(int side, float z, float ax, float av, float bx, float bv, float cx, float cv, float dx, float dv)
            => new[]
            {
                CockpitMeshData.At(side * ax, av, z), CockpitMeshData.At(side * bx, bv, z),
                CockpitMeshData.At(side * cx, cv, z), CockpitMeshData.At(side * dx, dv, z),
            };
    }
}
