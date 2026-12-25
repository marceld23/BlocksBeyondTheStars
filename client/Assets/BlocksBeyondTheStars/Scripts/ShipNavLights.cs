// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The position lights of a voxel ship in flight: red to port, green to starboard, white at the stern — on the
    /// outermost blocks of whatever hull the player built. Only a picture: they light nothing, and only the white one
    /// swells slowly. Desktop presets from Medium up.</summary>
    public sealed class ShipNavLights : MonoBehaviour
    {
        /// <summary>The size of a coloured glow (<see cref="SpaceLook"/>: a small halo round a lamp; else a ball of light on the wing),
        /// of the coloured lens in it and of the stern light, in metres. The lens covers its lamp block nearly to the edges.</summary>
        private const float GlowSize = 1.9f, PlainGlowSize = 2.3f, LensSize = 1.45f, SternSize = 0.95f;

        /// <summary>The lens' height over its width: a lamp on a wing is seen at a slant.</summary>
        private const float LensHeight = 0.7f;

        private const int SternSlot = 2, Slots = 5;

        /// <summary>How far a lamp is drawn in front of its place, toward the eye (metres): a glow fades out within half a metre of
        /// the surface behind it, and a lamp sits right on its hull.</summary>
        internal const float TowardEye = 0.45f;

        /// <summary>The same for a side light: the top of the wing under it runs toward the eye.</summary>
        private const float SideTowardEye = 0.8f;

        private static readonly Color Port = new Color(1f, 0.10f, 0.06f), Starboard = new Color(0.10f, 1f, 0.22f), Stern = new Color(0.85f, 0.92f, 1f);

        private readonly Transform[] _lamps = new Transform[Slots];
        private readonly Vector3[] _places = new Vector3[Slots]; // on the hull, in the ship's own frame
        private bool _hidden; // the preset draws none

        /// <summary>Hangs the lights on a hull of <paramref name="cells"/> whose pivot is <paramref name="centre"/> — again after
        /// its blocks changed: the ones it has go.</summary>
        public static void Attach(Transform ship, Dictionary<Vector3i, BlockId> cells, Vector3 centre, GameContent content)
        {
            if (ship == null || !HighDetails.DesktopClass)
            {
                return;
            }

            foreach (var old in ship.GetComponentsInChildren<ShipNavLights>(true))
            {
                Destroy(old.gameObject);
            }

            var material = FxKit.GlowMaterial();
            if (material == null || cells == null || cells.Count == 0)
            {
                return;
            }

            var go = new GameObject("NavLights");
            go.transform.SetParent(ship, false);
            var lights = go.AddComponent<ShipNavLights>();
            lights.AddColoured(0, material, Mount(cells, Outermost(cells, c => -c.x, centre, content), centre, Vector3.left), Port);
            lights.AddColoured(1, material, Mount(cells, Outermost(cells, c => c.x, centre, content), centre, Vector3.right), Starboard);
            lights.Add(SternSlot, material, Middle(Outermost(cells, c => c.y - (c.z * 0.5f), centre, null), centre) + (Vector3.up * 0.62f), Stern);
        }

        /// <summary>The place of a side light at its block: on top where nothing stands there — that is where a wing carries its lamp
        /// and where the flight camera sees it — else on the outer side.</summary>
        private static Vector3 Mount(Dictionary<Vector3i, BlockId> cells, Vector3i block, Vector3 centre, Vector3 outward)
            => Middle(block, centre) + (cells.ContainsKey(new Vector3i(block.X, block.Y + 1, block.Z))
                ? outward * 0.62f
                : (outward * 0.15f) + (Vector3.up * 0.55f));

        private static Vector3 Middle(Vector3i cell, Vector3 centre) => new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f) - centre;

        /// <summary>The block that lies farthest out by <paramref name="reach"/>; among equals a lamp block (looked up
        /// in <paramref name="content"/>), then the one nearest to the hull's middle, so both wing lamps sit on the same line.</summary>
        private static Vector3i Outermost(Dictionary<Vector3i, BlockId> cells, System.Func<Vector3, float> reach, Vector3 centre, GameContent content)
        {
            var best = default(Vector3i);
            float bestReach = float.MinValue, bestOff = float.MaxValue;
            foreach (var cell in cells)
            {
                var at = Middle(cell.Key, centre);
                float r = reach(at);
                if (r < bestReach - 0.01f)
                {
                    continue;
                }

                bool lamp = content?.BlockById(cell.Value)?.Key.StartsWith("light_", System.StringComparison.Ordinal) == true;
                float off = Mathf.Abs(at.z) + Mathf.Abs(at.y) - (lamp ? 1000f : 0f);
                if (r > bestReach + 0.01f || (r > bestReach - 0.01f && off < bestOff))
                {
                    best = cell.Key;
                    bestReach = Mathf.Max(bestReach, r);
                    bestOff = off;
                }
            }

            return best;
        }

        /// <summary>A side light: its glow and, under it, a lens in the full colour. The lamp block below burns white, and light added
        /// to white stays white; the lens covers it.</summary>
        private void AddColoured(int slot, Material glow, Vector3 at, Color colour)
        {
            Add(slot, glow, at, colour);
            var lens = LensMaterial();
            if (lens != null)
            {
                Add(slot + SternSlot + 1, lens, at, Color.Lerp(colour, Color.black, 0.1f));
            }
        }

        private void Add(int slot, Material material, Vector3 at, Color colour)
        {
            _lamps[slot] = GlowCard(transform, "NavLight" + slot, material, FxKit.Lin(colour)).transform;
            _lamps[slot].localPosition = at;
            _lamps[slot].localScale = Vector3.one * SizeOf(slot);
            _places[slot] = at;
        }

        private static float SizeOf(int slot) => slot > SternSlot ? LensSize : slot == SternSlot ? SternSize : SpaceLook.Fine ? GlowSize : PlainGlowSize;

        private static Material _lensMat;

        /// <summary>A soft-edged disc that covers what is behind it, drawn before every glow; one for all ships.</summary>
        private static Material LensMaterial()
        {
            if (_lensMat != null)
            {
                return _lensMat;
            }

            var shader = Shader.Find("BlocksBeyondTheStars/ParticleAlpha");
            if (shader == null)
            {
                return null;
            }

            const int n = 32;
            float core = SpaceLook.Off ? 0.45f : 0.62f, rim = SpaceLook.Off ? 0.95f : 0.92f; // a lamp's own crisp rim, not one more glow
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "NavLens", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float r = new Vector2(((i % n) + 0.5f) / n - 0.5f, ((i / n) + 0.5f) / n - 0.5f).magnitude * 2f;
                px[i] = new Color(1f, 1f, 1f, 0.96f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(core, rim, r)));
            }

            tex.SetPixels(px);
            tex.Apply();
            _lensMat = new Material(shader) { name = "NavLens", mainTexture = tex, renderQueue = 2999 };
            _lensMat.SetFloat("_KeepSharp", 0f);
            return _lensMat;
        }

        /// <summary>Whether a renderer is only such a glow and not a part of the hull: it does not count when a ship is measured or
        /// breaks apart.</summary>
        internal static bool IsGlowCard(Renderer renderer)
        {
            var material = renderer.sharedMaterial;
            return material != null && (material == FxKit.GlowMaterial() || material == _lensMat || EngineFlameCore.IsFlame(material));
        }

        /// <summary>A one-metre square that shows a glow in the given (linear) colour. Its owner turns it to the eye and destroys
        /// its mesh.</summary>
        internal static MeshRenderer GlowCard(Transform parent, string name, Material material, Color linear)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.colors = new[] { linear, linear, linear, linear };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>Shows or hides the lights when the graphics preset crosses Medium ("enabled" stays with whoever hides the whole
        /// ship).</summary>
        private void FollowPreset()
        {
            bool hidden = FxKit.Preset < QualityPreset.Medium;
            if (hidden == _hidden)
            {
                return;
            }

            _hidden = hidden;
            foreach (var lamp in _lamps)
            {
                if (lamp != null && lamp.TryGetComponent<MeshRenderer>(out var card))
                {
                    card.forceRenderingOff = hidden;
                }
            }
        }

        private void LateUpdate()
        {
            FollowPreset();
            var eye = _hidden ? null : Camera.main;
            if (eye == null)
            {
                return;
            }

            float beat = FxKit.ReducedEffects || FxKit.ReduceFlashes ? 1f : 0.82f + (0.18f * Mathf.Sin(Time.time * 2.2f)); // about once in three seconds
            for (int i = 0; i < _lamps.Length; i++)
            {
                if (_lamps[i] != null)
                {
                    var place = transform.TransformPoint(_places[i]);
                    float near = i == SternSlot ? TowardEye : SideTowardEye;
                    _lamps[i].SetPositionAndRotation(Vector3.MoveTowards(place, eye.transform.position, near), eye.transform.rotation);
                    // On a spacewalk the ship stands at full size within reach: there its lamp blocks shine alone, and no disc hangs before the work.
                    float size = SizeOf(i) * (i == SternSlot ? beat : 1f) * Mathf.InverseLerp(0.95f, 0.55f, transform.lossyScale.x);
                    _lamps[i].localScale = new Vector3(size, i > SternSlot ? size * LensHeight : size, size);
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var lamp in _lamps)
            {
                if (lamp != null && lamp.TryGetComponent<MeshFilter>(out var filter))
                {
                    Destroy(filter.sharedMesh);
                }
            }
        }
    }
}
