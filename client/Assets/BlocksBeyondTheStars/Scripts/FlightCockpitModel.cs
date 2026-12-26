// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.FlightCockpit;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The 3D cockpit round the first-person flight camera (#4676): <see cref="CockpitLayout"/> and
    /// <see cref="CockpitDisplayMesh"/> say what stands where, this class turns it into two meshes on the camera — the
    /// standing parts and the displays, one draw call each. Both use shaders every build has (vertex colours, and the
    /// world-text shader with a plain white texture), so there is nothing to compile and nothing to load.
    /// <para>
    /// The meshes are built for a view whose half height is 1 at depth 1; the holder is stretched by the tangent of half the
    /// camera's field of view, so the cockpit keeps its place in the picture at every setting and while a boost widens the
    /// view. The light of the system's star is worked out per face and baked into the vertex colours when the ship has
    /// turned; it needs no light source and casts no shadow. The displays are redrawn when a number on them changes.
    /// </para>
    /// </summary>
    internal sealed class FlightCockpitModel
    {
        /// <summary>Half the width of the HUD's flight strip (instruments, systems bar) in HUD units.</summary>
        private const float HudStripHalf = 270f;

        /// <summary>The upper edge of the HUD's short line of keys, bottom right (SpaceView.PlaceFlightHint), in HUD units.</summary>
        private const float KeyHintTop = 34f;

        /// <summary>The faces are lit anew when the way to the star has turned by more than about two degrees.</summary>
        private const float RelightDot = 0.9994f;

        /// <summary>The displays are looked at this often; between two looks they stand still.</summary>
        private const float DisplaySeconds = 0.1f;

        private readonly CockpitLean _lean = new CockpitLean();
        private readonly CockpitDisplayMesh _pictures = new CockpitDisplayMesh();
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Color> _colours = new List<Color>();
        private readonly List<int> _triangles = new List<int>();

        private GameObject _holder;
        private Mesh _bodyMesh, _displayMesh;
        private Material _bodyMat, _displayMat;
        private MeshRenderer _displays;
        private CockpitLayout _layout;
        private CockpitView _picture;
        private CockpitReadout _readout;
        private Vector3 _litFrom;
        private int _hullRgb = -1, _displayQuads = -1;
        private float _nextLook, _yaw, _pitch;
        private bool _shown;

        internal void Show(SpaceView view)
        {
            EnsureBuilt();
            var camera = view.Camera;
            if (_holder.transform.parent != camera.transform)
            {
                _holder.transform.SetParent(camera.transform, false);
            }

            bool fresh = !_shown;
            if (fresh)
            {
                _shown = true;
                _holder.SetActive(true);
                _yaw = view._yaw;
                _pitch = view._pitch;
            }

            FollowPicture(view);
            Light(camera.transform);
            Lean(view, camera);

            // F10: the cockpit is part of the ship and stays, its displays go dark with the rest of the HUD.
            bool lit = !GameBootstrap.HudHidden;
            if (_displays.enabled != lit)
            {
                _displays.enabled = lit;
                fresh |= lit;
            }

            if (lit && (fresh || Time.unscaledTime >= _nextLook))
            {
                _nextLook = Time.unscaledTime + DisplaySeconds;
                RefreshDisplays(view, fresh);
            }
        }

        /// <summary>How much of the star's glare comes through the window at a point of the screen
        /// (<see cref="CockpitLayout.Window"/>), with the cockpit as far leaned as it is.</summary>
        internal float WindowAt(Vector2 screen)
        {
            if (_layout == null)
            {
                return 1f;
            }

            float hx = ((screen.x / Mathf.Max(1f, Screen.width) * 2f) - 1f) * _picture.Aspect, v = (screen.y / Mathf.Max(1f, Screen.height) * 2f) - 1f;
            return _layout.Window(hx - _lean.X, v - _lean.Y);
        }

        internal void Hide()
        {
            if (_shown)
            {
                _shown = false;
                if (_holder != null) // a teardown can take the camera, and the cockpit with it, first
                {
                    _holder.SetActive(false);
                }
            }
        }

        internal void Destroy()
        {
            foreach (Object owned in new Object[] { _holder, _bodyMesh, _displayMesh, _bodyMat, _displayMat })
            {
                if (owned != null)
                {
                    Object.Destroy(owned);
                }
            }
        }

        private void EnsureBuilt()
        {
            if (_holder != null)
            {
                return;
            }

            _layout = null; // the old holder went with its camera: everything is laid out anew
            _hullRgb = -1;
            if (_bodyMat == null)
            {
                _bodyMat = new Material(Shader.Find("BlocksBeyondTheStars/VertexColorOpaque") ?? Shader.Find("Sprites/Default")) { name = "Cockpit" };
                _displayMat = new Material(Shader.Find("BlocksBeyondTheStars/WorldText") ?? Shader.Find("Sprites/Default"))
                {
                    name = "Cockpit Displays",
                    mainTexture = Texture2D.whiteTexture,
                };
                _bodyMesh = new Mesh { name = "Cockpit" };
                _displayMesh = new Mesh { name = "Cockpit Displays" };
                _displayMesh.MarkDynamic();
            }

            _holder = new GameObject("FlightCockpit");
            AddPart("Body", _bodyMesh, _bodyMat);
            _displays = AddPart("Displays", _displayMesh, _displayMat);
            _holder.SetActive(false);
            _shown = false;
        }

        private MeshRenderer AddPart(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_holder.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = go.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.receiveShadows = false;
            shown.lightProbeUsage = LightProbeUsage.Off;
            shown.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shown.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; // it rides with the camera
            return shown;
        }

        /// <summary>Lays the cockpit out again when the window, the UI scale, the touch controls or the hull's paint changed.</summary>
        private void FollowPicture(SpaceView view)
        {
            float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height), aspect = view.Camera.aspect;
            float unit = Mathf.Min(w / UiKit.HudRefW, h / UiKit.HudRefH) * UiKit.UserScale; // pixels per HUD unit (CreateCanvas)
            var touch = HudZones.Touch;
            var picture = new CockpitView(aspect, HudStripHalf * unit / (h / 2f), touch.Any,
                CockpitLayout.TouchStripOf(touch, CockpitLayout.TouchRowHalf(aspect)), KeyHintTop * unit / (h / 2f));
            if (_layout != null && picture.Equals(_picture) && _hullRgb == view.Game.HullRgb)
            {
                return;
            }

            _picture = picture;
            _hullRgb = view.Game.HullRgb;
            _layout = CockpitLayout.Build(picture, CockpitPalette.For(_hullRgb));
            FillBody();
            _displayQuads = -1; // the displays moved
        }

        private void FillBody()
        {
            var mesh = _layout.Mesh;
            _points.Clear();
            _normals.Clear();
            foreach (var p in mesh.Vertices)
            {
                _points.Add(new Vector3(p.X, p.Y, p.Z));
            }

            foreach (var face in mesh.Faces)
            {
                var n = new Vector3(face.Normal.X, face.Normal.Y, face.Normal.Z);
                for (int i = 0; i < 4; i++)
                {
                    _normals.Add(n);
                }
            }

            _bodyMesh.Clear();
            _bodyMesh.SetVertices(_points);
            _bodyMesh.SetNormals(_normals);
            FillQuads(mesh.Faces.Count);
            _bodyMesh.SetTriangles(_triangles, 0);
            _bodyMesh.RecalculateBounds();
            _litFrom = Vector3.one * 9f; // no direction: the next Light() paints it
        }

        private void FillQuads(int quads)
        {
            _triangles.Clear();
            for (int q = 0; q < quads; q++)
            {
                int at = q * 4;
                _triangles.Add(at);
                _triangles.Add(at + 1);
                _triangles.Add(at + 2);
                _triangles.Add(at);
                _triangles.Add(at + 2);
                _triangles.Add(at + 3);
            }
        }

        /// <summary>The star's light on the cockpit, per face, whenever the ship has turned far enough to see it.</summary>
        private void Light(Transform eye)
        {
            var to = Sky.SpaceSunDir;
            to = to.sqrMagnitude > 1e-6f ? eye.InverseTransformDirection(to.normalized) : Vector3.zero;
            bool same = to == Vector3.zero ? _litFrom == Vector3.zero : Vector3.Dot(to, _litFrom) > RelightDot && _litFrom.sqrMagnitude < 2f;
            if (same)
            {
                return;
            }

            _litFrom = to;
            var sun = new System.Numerics.Vector3(to.x, to.y, to.z);
            _colours.Clear();
            foreach (var face in _layout.Mesh.Faces)
            {
                var c = ShaderColor.Srgb(Rgb((uint)face.Rgb)) * (face.Glows ? 1f : CockpitPalette.Shade(face.Normal, sun));
                c.a = 1f;
                for (int i = 0; i < 4; i++)
                {
                    _colours.Add(c);
                }
            }

            _bodyMesh.SetColors(_colours);
        }

        private void Lean(SpaceView view, Camera camera)
        {
            float dt = Time.deltaTime;
            if (dt > 1e-4f)
            {
                float turn = Mathf.DeltaAngle(_yaw, view._yaw) / dt, nod = Mathf.DeltaAngle(_pitch, view._pitch) / dt;
                float thrust = view.EngineFx.HelmThrottle * (view._boost.Active ? 1.5f : 1f);
                _lean.Step(dt, turn, nod, thrust, _picture, still: UiKit.ReducedMotion || !FxKit.CameraMotion);
            }

            _yaw = view._yaw;
            _pitch = view._pitch;
            float tan = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var holder = _holder.transform;
            holder.localPosition = new Vector3(_lean.X * tan, _lean.Y * tan, _lean.Z);
            holder.localRotation = Quaternion.Euler(0f, 0f, _lean.Roll);
            holder.localScale = new Vector3(tan, tan, 1f);
        }

        private void RefreshDisplays(SpaceView view, bool force)
        {
            var status = view.Game.ShipCombat;
            var now = CockpitReadout.Of(view.ShownSpeed, view.EngineFx.HelmThrottle,
                status != null ? status.Hull : 0f, status != null ? status.HullMax : 0f,
                status != null ? status.Shield : 0f, status != null ? status.ShieldMax : 0f,
                view._boost.Charge, view.BoostSeconds, view._boost.Active, -view._pitch);
            if (!force && _displayQuads >= 0 && now == _readout)
            {
                return;
            }

            _readout = now;
            _pictures.Draw(_layout.Slots, now);
            _points.Clear();
            _colours.Clear();
            for (int i = 0; i < _pictures.Vertices.Count; i++)
            {
                var p = _pictures.Vertices[i];
                _points.Add(new Vector3(p.X, p.Y, p.Z));
                uint argb = _pictures.Colours[i];
                var c = ShaderColor.Srgb(Rgb(argb));
                c.a = (argb >> 24) / 255f;
                _colours.Add(c);
            }

            int quads = _points.Count / 4;
            bool sameShape = quads == _displayQuads;
            if (!sameShape)
            {
                _displayMesh.Clear();
            }

            _displayMesh.SetVertices(_points);
            _displayMesh.SetColors(_colours);
            if (!sameShape)
            {
                _displayQuads = quads;
                FillQuads(quads);
                _displayMesh.SetTriangles(_triangles, 0);
                _displayMesh.RecalculateBounds();
            }
        }

        private static Color Rgb(uint rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }
}
