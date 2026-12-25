// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The flame of an engine: a white-hot ball in the nozzle inside a wide soft glow, and out of it a long cone in the
    /// jet's colour with a short hot heart. It reads the jet's own emission and colours, so it grows with the throttle, grows on
    /// and turns orange with the boost, and goes out with the engine; the jet's particles are only the sparks in it.
    /// Desktop presets from Medium up; the others keep the particle jet alone, also when the preset changes in flight.</summary>
    public sealed class EngineFlameCore : MonoBehaviour
    {
        /// <summary>Where on the jet's colour-over-lifetime the flame takes its hue: past the pale root, before the dark tip.</summary>
        private const float MantleAge = 0.3f;

        /// <summary>How far the flame is drawn in front of its place, toward the eye (metres): a glow fades out within half a metre
        /// of the surface behind it, and a ship is drawn at half its size, so the root would be gone for a whole block.</summary>
        private const float TowardEye = 0.5f;

        /// <summary>The size of the jet's particles beside the drawn flame, as a share of their own: thin sparks, not blobs.</summary>
        private const float SparkSize = 0.4f;

        /// <summary>How much longer a flame is drawn that points at the eye (in nozzle sizes).</summary>
        private const float EndOnLength = 5f;

        /// <summary>How far the white heart reaches into the flame, as a share of its length: about half of it, so that one sees white
        /// fire in a blue cone and not a blue cone behind a lamp.</summary>
        private const float HeartLength = 0.52f, PlainHeartLength = 0.32f;

        private ParticleSystem _jet;
        private LineRenderer _mantle, _heart;
        private MeshRenderer _ball, _halo;
        private float _size, _fullRate, _shown;
        private bool _srgbJet;
        private bool _fine;       // the preset draws the flame, and the jet is the sparks in it
        private bool _white;      // drawn with the longer and whiter heart (SpaceLook)
        private Vector2 _jetSize; // the jet's own particle sizes, smallest and largest
        private Color _jetStart = Color.clear;

        /// <summary>Hangs a flame on <paramref name="jet"/>, set up and with its particle sizes final (new ones go through <see cref="Resize"/>).
        /// <paramref name="srgbJet"/>: the jet's start colour is an sRGB pick (the own ship's thrusters) and not already linear
        /// (<see cref="SpaceFx.EnginePlume"/>).</summary>
        public static void Attach(ParticleSystem jet, float size, float fullRate, bool srgbJet = false)
        {
            if (jet == null || !HighDetails.DesktopClass || !HasMaterials())
            {
                return;
            }

            var go = new GameObject("FlameCore");
            go.transform.SetParent(jet.transform, false);
            var flame = go.AddComponent<EngineFlameCore>();
            flame._jet = jet;
            flame._size = Mathf.Max(0.3f, size);
            flame._fullRate = Mathf.Max(1f, fullRate);
            flame._srgbJet = srgbJet;
            flame._halo = Card(go.transform, "NozzleGlow", _haloMat);
            flame._mantle = Line(go.transform, "Mantle", _mantleMat);
            flame._heart = Line(go.transform, "Heart", _heartMat);
            flame._ball = Card(go.transform, "NozzleHeat", _ballMat);

            var own = jet.main.startSize;
            flame._jetSize = new Vector2(own.constantMin, own.constantMax);
            flame.FollowPreset();
        }

        /// <summary>The jet was given new particle sizes after <see cref="Attach"/>: they are its own from now on, and the flame takes
        /// the <paramref name="size"/> that goes with them.</summary>
        public static void Resize(ParticleSystem jet, float size)
        {
            var flame = jet != null ? jet.GetComponentInChildren<EngineFlameCore>(true) : null;
            if (flame == null)
            {
                return; // no flame on this device: the particles are the whole jet
            }

            var own = jet.main.startSize;
            flame._jetSize = new Vector2(own.constantMin, own.constantMax);
            flame._size = Mathf.Max(0.3f, size);
            flame.Dress(flame._fine);
        }

        private void FollowPreset()
        {
            bool fine = FxKit.Preset >= QualityPreset.Medium;
            if (fine != _fine)
            {
                Dress(fine);
            }
        }

        /// <summary>Beside the flame the jet's particles are thin streaks along their flight; on a preset without the flame they are the
        /// whole jet again.</summary>
        private void Dress(bool fine)
        {
            if (!_jet.TryGetComponent<ParticleSystemRenderer>(out var streaks))
            {
                return;
            }

            _fine = fine;
            streaks.renderMode = fine ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            streaks.velocityScale = 0.07f;
            streaks.lengthScale = 1.6f;
            streaks.freeformStretching = true; // seen from behind the ship they keep their size
            var main = _jet.main;
            var sizes = _jetSize * (fine ? SparkSize : 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(sizes.x, sizes.y);
        }

        private static MeshRenderer Card(Transform parent, string name, Material material)
        {
            var card = ShipNavLights.GlowCard(parent, name, material, Color.clear);
            card.forceRenderingOff = true; // LateUpdate lights it; "enabled" stays with whoever hides the whole ship
            return card;
        }

        private static LineRenderer Line(Transform parent, string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false; // it hangs on the nozzle
            line.sharedMaterial = material;
            line.textureMode = LineTextureMode.Stretch; // the cone is in the texture
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 4;
            line.forceRenderingOff = true;
            return line;
        }

        private void OnDestroy()
        {
            foreach (var card in new[] { _ball, _halo })
            {
                if (card != null && card.TryGetComponent<MeshFilter>(out var filter))
                {
                    Destroy(filter.sharedMesh);
                }
            }
        }

        private void LateUpdate()
        {
            if (_jet == null)
            {
                return;
            }

            FollowPreset();

            // The boost burns more than the full throttle's rate; the flame grows on with it.
            // A parked ship's jet is cut by its emission module alone (SpaceView.Entities), and the rate stays as it was.
            var burn = _jet.emission;
            float want = _jet.isEmitting && burn.enabled ? Mathf.Clamp(burn.rateOverTime.constant / _fullRate, 0f, 1.4f) : 0f;
            _shown = Mathf.MoveTowards(_shown, want, Time.deltaTime * 2.5f);
            var eye = _fine && _shown > 0.02f ? Camera.main : null;
            bool on = eye != null;
            _mantle.forceRenderingOff = _heart.forceRenderingOff = _ball.forceRenderingOff = _halo.forceRenderingOff = !on;
            if (!on)
            {
                return;
            }

            var nozzle = _jet.transform.position;
            transform.position = Vector3.MoveTowards(nozzle, eye.transform.position, TowardEye);
            float breath = 0.94f + 0.12f * Mathf.PerlinNoise(Time.time * 2.4f, _size); // slow: never a flicker
            // From behind, where the flight camera sits, a flame is seen almost end-on and would hide behind its own nozzle: there
            // it is drawn out longer, so that a beam is left of it.
            float endOn = Mathf.InverseLerp(0.6f, 0.95f, Mathf.Abs(Vector3.Dot(_jet.transform.forward, (eye.transform.position - nozzle).normalized)));
            float length = (1.8f + (4.6f * _shown) + (EndOnLength * endOn * Mathf.Clamp01(_shown * 2f))) * _size * breath;
            Stretch(_mantle, length, Mathf.Lerp(1.6f, 2.3f, _shown));
            bool white = SpaceLook.Fine;
            Stretch(_heart, length * (white ? HeartLength : PlainHeartLength), Mathf.Lerp(1.15f, 1.6f, _shown));

            var turn = eye.transform.rotation;
            _ball.transform.rotation = turn;
            _ball.transform.localScale = Vector3.one * (Mathf.Lerp(1.15f, 1.65f, _shown) * _size);
            _halo.transform.rotation = turn;
            _halo.transform.localScale = Vector3.one * (Mathf.Lerp(2.6f, 5.4f, _shown) * _size * breath);
            TakeJetColour(white);
        }

        private void Stretch(LineRenderer line, float length, float width)
        {
            for (int i = 0; i < 4; i++)
            {
                line.SetPosition(i, new Vector3(0f, 0f, length * i / 3f));
            }

            // A line's width is in world units, whatever its transform's scale: a ship drawn small needs a thin flame.
            line.widthMultiplier = width * _size * Mathf.Abs(transform.lossyScale.x);
        }

        /// <summary>The flame wears the jet's own colour. The gradient is only read when the start colour moved: the boost
        /// changes both together, and reading a gradient allocates.</summary>
        private void TakeJetColour(bool white)
        {
            var start = _jet.main.startColor.color;
            if (start == _jetStart && white == _white)
            {
                return;
            }

            _jetStart = start;
            _white = white;
            _heart.sharedMaterial = white ? _heartMat : _plainHeartMat;
            var gradient = _jet.colorOverLifetime.color.gradient;
            var over = gradient != null ? gradient.Evaluate(MantleAge) : Color.white;
            var pick = new Color(start.r * over.r, start.g * over.g, start.b * over.b);
            var hue = _srgbJet ? FxKit.Lin(pick) : pick;
            hue.a = 1f;
            _mantle.startColor = Color.Lerp(hue, Color.white, white ? 0.22f : 0.12f);
            _mantle.endColor = new Color(hue.r * 0.6f, hue.g * 0.6f, hue.b * 0.9f, 1f);
            var hot = Color.Lerp(hue, Color.white, white ? 0.72f : 0.6f);
            _heart.startColor = _heart.endColor = hot;
            Paint(_ball, hot);
            Paint(_halo, hue);
        }

        private static void Paint(MeshRenderer card, Color linear) =>
            card.GetComponent<MeshFilter>().sharedMesh.colors = new[] { linear, linear, linear, linear };

        private static Material _mantleMat, _heartMat, _plainHeartMat, _ballMat, _haloMat;

        /// <summary>Whether a material is a part of a flame, and so not of a hull.</summary>
        internal static bool IsFlame(Material material) => material == _ballMat || material == _haloMat;

        /// <summary>The materials, shared by every engine of every ship: the additive particle shader with the flame's shapes
        /// in small textures drawn here. False without the shader.</summary>
        private static bool HasMaterials()
        {
            if (_mantleMat != null && _heartMat != null && _plainHeartMat != null && _ballMat != null && _haloMat != null)
            {
                return true;
            }

            var shader = Shader.Find("BlocksBeyondTheStars/Particle");
            if (shader == null)
            {
                return false;
            }

            _mantleMat = Shape(shader, "FlameMantle", 128, 48, 2.8f, (u, v) => Cone(u, v, 0.12f, 0.56f, 1.0f, 1.3f));
            _heartMat = Shape(shader, "FlameHeart", 128, 48, 4.2f, (u, v) => Cone(u, v, 0.05f, 0.32f, 1.5f, 1.6f));
            _plainHeartMat = Shape(shader, "FlameHeartPlain", 128, 48, 3.2f, (u, v) => Cone(u, v, 0.07f, 0.36f, 2.2f, 2f));
            _ballMat = Shape(shader, "FlameBall", 64, 64, 3.6f, (u, v) =>
            {
                float r = Radius(u, v);
                return (1.25f * Mathf.Exp(-Mathf.Pow(r / 0.36f, 4f))) + (0.35f * Mathf.Pow(1f - r, 2.2f));
            });
            _haloMat = Shape(shader, "FlameHalo", 64, 64, 0.55f, (u, v) => Mathf.Pow(1f - Radius(u, v), 2.6f));
            return true;
        }

        private static float Radius(float u, float v) => Mathf.Clamp01(new Vector2((u * 2f) - 1f, v).magnitude);

        /// <summary>A flame seen from the side: as wide as the nozzle at its root (u = 0), drawn out to a point, with soft flanks
        /// that never reach the edge of the strip (v = -1 … 1).</summary>
        private static float Cone(float u, float v, float tip, float root, float taper, float fade)
        {
            float left = 1f - u;
            float across = v / (tip + (root * Mathf.Pow(left, taper)));
            return Mathf.Exp(-2.4f * across * across) * Mathf.Pow(left, fade) * Mathf.Clamp01(u / 0.03f) * Mathf.Clamp01((1f - Mathf.Abs(v)) / 0.2f);
        }

        private static Material Shape(Shader shader, string name, int width, int height, float intensity, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                px[(y * width) + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x / (width - 1f), (y / (height - 1f) * 2f) - 1f)));
            }

            tex.SetPixels(px);
            tex.Apply();
            var material = new Material(shader) { name = name, mainTexture = tex };
            material.SetFloat(IntensityId, intensity);
            return material;
        }

        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    }
}
