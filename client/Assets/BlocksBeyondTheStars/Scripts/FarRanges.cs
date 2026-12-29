// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.FarTerrain;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The mountains on the horizon behind the last land the far view shows: a ring around the camera on which the sky dome's own
    /// shader (<c>BlocksBeyondTheStars/Atmosphere</c>) draws closed rows of block ranges, each paler than the one before it — four on
    /// High, three on Medium (<see cref="AirLook.RangeStyle"/>). They are a picture, not land one can walk to — but where they
    /// stand comes from the world: beyond the far view this asks the
    /// generator in 64 directions whether there is land and how high it is, so the open sea keeps its clean line and a world of
    /// plains has low tables where a world of peaks has peaks. Only in clear air, on worlds that have air, and only while the far
    /// view is on; bad weather hides them with the rest of the distance. Desktop presets from Medium up; on the others the ring is
    /// not drawn and the generator not asked.
    /// <para>On a world without air the same ring draws a thin glow along the horizon instead (<see cref="AirLook.ThinGlow"/>): added
    /// light, no mountains, no depth.</para>
    /// </summary>
    public sealed class FarRanges : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        private const int Directions = 64;
        private const int Steps = 5;          // how many places per direction are asked
        private const int Edges = 3;          // and how many inside the far view, for the height of its last land
        private const int Places = Steps + Edges;
        private const int PerFrame = 6;       // places asked in one frame
        private const float AskAgain = 220f;  // metres the player walks before the horizon is asked again
        private const float LowestEdge = -0.45f; // the ring's mesh reaches down to -0.55

        private static readonly int LookId = Shader.PropertyToID("_Sc_RangeLook");
        private static readonly int LandId = Shader.PropertyToID("_Sc_RangeLand");
        private static readonly int EdgeId = Shader.PropertyToID("_Sc_RangeEdge");
        private static readonly int SinkId = Shader.PropertyToID("_Sc_RangeSink");
        private static readonly int AirFarId = Shader.PropertyToID("_Sc_AirFar");
        private static readonly int StyleId = Shader.PropertyToID("_Sc_RangeStyle");
        private static readonly int ThinGlowId = Shader.PropertyToID("_Sc_ThinGlow");

        private static readonly int RangesId = Shader.PropertyToID("_Ranges");
        private static readonly int DepthOnId = Shader.PropertyToID("_DepthOn");
        private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");

        private readonly float[] _asked = new float[Directions]; // the round being asked
        private readonly float[] _goal = new float[Directions];  // the last complete one
        private readonly float[] _now = new float[Directions];   // what is drawn, moving toward it
        private readonly Vector4[] _packed = new Vector4[Directions / 4];
        // The same three for the edge of the land before the ranges: the height (world Y) that would stand on that edge at the end of
        // the far view. A height and no slope, so the edge follows the eye at once when the player climbs or flies.
        private readonly float[] _edgeAsked = new float[Directions], _edgeGoal = new float[Directions], _edgeNow = new float[Directions];
        private readonly Vector4[] _edgePacked = new Vector4[Directions / 4];
        private MeshRenderer _ring;
        private Material _material;
        private FarTerrainSource _source;
        private int _askedRange; // the far view's range this round asks beyond
        private Vector3 _askedFrom;
        private float _askedEye; // the eye's height at that place
        private int _next;    // the next place to ask, Directions × Places = the round is complete
        private bool _known;  // one round is complete: from then on changes ease in
        private bool _told;   // the shaders know of ranges

        private void Awake()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/Atmosphere");
            if (shader == null)
            {
                enabled = false;
                return;
            }

            _material = new Material(shader) { name = "FarRanges", renderQueue = 2498 }; // after all land, before stars and dome
            _material.SetFloat(RangesId, 1f);
            _material.SetFloat(DepthOnId, 1f);
            var ring = new GameObject("FarRanges");
            ring.transform.SetParent(transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = BuildRing();
            _ring = ring.AddComponent<MeshRenderer>();
            _ring.sharedMaterial = _material;
            _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ring.receiveShadows = false;
            _ring.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _ring.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            _ring.enabled = false;
        }

        private void OnDestroy()
        {
            Forget();
            Shader.SetGlobalVector(StyleId, Vector4.zero);
            if (_material != null)
            {
                Destroy(_material);
            }
        }

        private void LateUpdate()
        {
            if (_ring == null || Camera == null || Game == null)
            {
                return;
            }

            // Every frame and not with the ranges: the far land asks for it as well, before the first round is complete and after a change
            // of the preset, when Low must have its own look back.
            Shader.SetGlobalVector(StyleId, AirLook.RangeStyle());

            var far = Game.FarView;
            var env = Game.Environment;
            var source = far != null && far.ActiveRange > 0 ? far.MainThreadSource : null;
            bool open = source != null && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium
                && !Game.SpaceViewActive && string.IsNullOrEmpty(Game.StationName) && !Game.OnFootInSpace
                && env != null && !env.SpaceSky && env.AtmosphereDensity > 0.05f;
            if (open)
            {
                Ask(source, far.ActiveRange);
            }

            if (ThinGlow())
            {
                Forget();
                return;
            }

            float clear = open && _known && !LookProbe.RangesOff ? Shader.GetGlobalVector(AirFarId).w : 0f; // the air's own clearness (Sky.Mist.cs)
            float air = AirSkyRules.Air(Game.Views.FarSight is { } sight ? sight.Space01 : 0f); // up in a ship they go with the glow of the air
            clear *= air;
            _ring.enabled = clear > 0.02f;
            if (!_ring.enabled)
            {
                Forget();
                return;
            }

            _material.SetFloat(BrightnessId, air); // the sky they are made of is the dome's
            Publish(source, clear);
            Draw(1f);
        }

        /// <summary>The thin glow over the ground of a world without air, where <see cref="Sky"/> has given it a colour. The flight view,
        /// a station and open space have no ground. Returns whether this frame is the glow's.</summary>
        private bool ThinGlow()
        {
            if (!AirLook.AirlessGround(Game) || Shader.GetGlobalVector(ThinGlowId).w <= 0f)
            {
                return false;
            }

            _ring.enabled = true;
            Draw(2f);
            return true;
        }

        /// <summary>No ranges stand there any more: the last land ends in the plain haze again (FarTerrain.shader).</summary>
        private void Forget()
        {
            if (_told)
            {
                Shader.SetGlobalVector(LookId, Vector4.zero);
                _told = false;
            }
        }

        /// <summary>Puts the ring around the eye; <paramref name="what"/> = 1 the ranges, 2 the thin glow (<c>_Ranges</c>).</summary>
        private void Draw(float what)
        {
            _material.SetFloat(RangesId, what);
            _material.SetFloat(DepthOnId, what > 1.5f ? 0f : 1f); // the glow is light: the stars behind it stay
            float r = Mathf.Max(200f, Camera.farClipPlane) * 0.4f; // its depth is the shader's; the size only has to stay in view
            _ring.transform.SetPositionAndRotation(Camera.transform.position, Quaternion.identity);
            _ring.transform.localScale = new Vector3(r, r, r);
        }

        /// <summary>Asks the generator a few places per frame; a complete round becomes the new horizon.</summary>
        private void Ask(FarTerrainSource source, int range)
        {
            var p = Game.PlayerPosition;
            if (source != _source || range != _askedRange)
            {
                _source = source;
                _askedRange = range; // the places lie at shares of it
                _known = false;
                Begin(p);
            }
            else if (_next >= Directions * Places && (new Vector2(p.x - _askedFrom.x, p.z - _askedFrom.z)).sqrMagnitude > AskAgain * AskAgain)
            {
                _known &= (new Vector2(p.x - _askedFrom.x, p.z - _askedFrom.z)).sqrMagnitude < 4f * AskAgain * AskAgain; // a teleport: the old horizon must not melt into the new one
                Begin(p);
            }

            for (int i = 0; i < PerFrame && _next < Directions * Places; i++, _next++)
            {
                int dir = _next / Places, place = _next % Places;
                float turn = ((dir / (float)Directions) - 0.5f) * Mathf.PI * 2f; // the shader's atan2(x, z) / 2π + 0.5
                float away = range * (place < Steps ? 1.05f + (0.28f * place) : 0.55f + (0.225f * (place - Steps)));
                int x = Mathf.RoundToInt(_askedFrom.x + (Mathf.Sin(turn) * away)), z = Mathf.RoundToInt(_askedFrom.z + (Mathf.Cos(turn) * away));
                int ground = source.GroundHeight(x, z);
                bool sea = source.SeaLevel != int.MinValue && ground < source.SeaLevel;
                if (place < Steps)
                {
                    float rise = Mathf.Clamp01((ground - source.Planet.BaseHeight) / Mathf.Max(8f, source.Planet.Amplitude * 1.5f));
                    _asked[dir] += sea ? 0f : (0.75f + (0.55f * rise)) / Steps;
                }
                else
                {
                    // The highest of the three as the eye sees them; from above that lies below the level line, over the sea too.
                    float slope = ((sea ? source.SeaLevel : ground + 1f) - _askedEye) / away;
                    _edgeAsked[dir] = Mathf.Max(_edgeAsked[dir], _askedEye + (slope * range));
                }

                if (_next == (Directions * Places) - 1)
                {
                    System.Array.Copy(_asked, _goal, Directions);
                    System.Array.Copy(_edgeAsked, _edgeGoal, Directions);
                    if (!_known)
                    {
                        System.Array.Copy(_goal, _now, Directions);
                        System.Array.Copy(_edgeGoal, _edgeNow, Directions);
                        _known = true;
                    }
                }
            }
        }

        private void Begin(Vector3 from)
        {
            _askedFrom = from;
            _askedEye = Camera.transform.position.y;
            _next = 0;
            System.Array.Clear(_asked, 0, Directions);
            System.Array.Fill(_edgeAsked, float.MinValue);
        }

        private void Publish(FarTerrainSource source, float clear)
        {
            float eye = Camera.transform.position.y + FarSightView.DropAtDistance(_askedRange); // the land before them has sunk by so much
            for (int i = 0; i < Directions; i++)
            {
                _now[i] = Mathf.MoveTowards(_now[i], _goal[i], Time.deltaTime * 0.08f);
                // Open sea shows nothing. Where two of the five places are land the range stands at its full height: in between only
                // its highest tops would be left and hang over the horizon as loose islands.
                float shown = Mathf.Max(_now[i], 0.85f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.34f, _now[i]));
                _packed[i >> 2][i & 3] = shown;
                _edgeNow[i] = Mathf.MoveTowards(_edgeNow[i], _edgeGoal[i], Time.deltaTime * 0.01f * _askedRange);
                _edgePacked[i >> 2][i & 3] = Mathf.Clamp((_edgeNow[i] - eye) / _askedRange, LowestEdge, 0.09f);
            }

            var planet = source.Planet;
            float height = Mathf.Lerp(0.7f, 1.25f, Mathf.InverseLerp(6f, 26f, planet.Amplitude));
            float own = Mathf.Repeat((source.WorldId * 0.6180339f) + (planet.Key.Length * 0.137f), 1f);
            _told = true;
            Shader.SetGlobalVector(LookId, new Vector4(clear, height, own, Peaks(planet.TerrainStyle)));
            Shader.SetGlobalVectorArray(LandId, _packed);
            Shader.SetGlobalVectorArray(EdgeId, _edgePacked);
            // Only for the former three ranges, which stand on the level line: seen from high above they sink with the land before them.
            // On an ordinary summit they stay. The closed rows stand on the land's own edge and need none of it.
            float above = eye - planet.BaseHeight - planet.Amplitude - 110f;
            Shader.SetGlobalFloat(SinkId, Mathf.Max(Mathf.Clamp(above / (1.4f * Game.FarView.ActiveRange), 0f, 0.5f), FarSightView.Bend.DipSlope));
        }

        /// <summary>How far this kind of land rises in peaks (1) rather than in flat tables (0).</summary>
        private static float Peaks(string style) => style switch
        {
            "mountains" or "spires" or "karst" or "glacial" => 1f,
            "hills" or "downs" or "archipelago" => 0.7f,
            "mesa" or "tablelands" or "canyons" or "badlands" => 0.1f,
            _ => 0.4f,
        };

        /// <summary>A low wall around the eye, from the horizon up; the shader reads only the direction from it.</summary>
        private static Mesh BuildRing()
        {
            const int sectors = 48;
            var verts = new Vector3[(sectors + 1) * 2];
            var tris = new int[sectors * 6];
            for (int i = 0; i <= sectors; i++)
            {
                float around = i / (float)sectors * Mathf.PI * 2f;
                verts[i * 2] = new Vector3(Mathf.Sin(around), -0.55f, Mathf.Cos(around)); // room for the ranges to stand low when the player stands high (LowestEdge)
                verts[(i * 2) + 1] = verts[i * 2] + new Vector3(0f, 0.90f, 0f);
                if (i < sectors)
                {
                    int t = i * 6, v = i * 2;
                    tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                    tris[t + 3] = v + 2; tris[t + 4] = v + 1; tris[t + 5] = v + 3;
                }
            }

            var mesh = new Mesh { name = "FarRanges" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            return mesh;
        }
    }
}
