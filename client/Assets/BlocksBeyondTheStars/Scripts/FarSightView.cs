// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How far the player sees and how the land sinks behind the horizon seen from a flying ship (#4792). On foot everything
    /// here answers what the far view itself does, and the land is flat. After a landing it takes a few seconds to get back
    /// there.</summary>
    [DefaultExecutionOrder(-50)] // before the sky, the far land and everything that asks where a point is seen
    public sealed class FarSightView : MonoBehaviour
    {
        private const float AskSeconds = 0.25f;
        private const float BendSeconds = 3f;       // the horizon does not nod each time a new row of land is wanted at the rim
        private const float GroundSeconds = 4f;     // nor jump as the ship crosses a mountain
        private const float StrengthPerSecond = 0.7f;
        private const float AloftSeconds = 2f;
        private const float ChunksUpTo = 140f;      // a little under the height above which the server sends no ground (blocks)
        private const float SampleBlocks = 128f;
        private const int Samples = 9;

        private static readonly int BendId = Shader.PropertyToID("_Sc_FarBend");
        private static FarSightView s_current;

        public GameBootstrap Game;
        public Camera Camera;

        private readonly float[] _ground = new float[Samples];
        private FarUnderlayView _underlay;
        private bool _over;          // in the air, or on the way back to what the eye on foot sees
        private bool _arrived;       // the next flight begins in the air of a world just reached
        private bool _chunksBelow;   // it began on the ground: the chunks under the ship are land as well
        private bool _underlaid;
        private int _epoch = -1, _nextSample;
        private float _askIn, _want, _ready, _end, _bendRadius, _groundMean, _strength;

        /// <summary>The bend of the land in this frame; flat on foot.</summary>
        public static FarBendState Bend { get; private set; }

        /// <summary>How far the finished land reaches (blocks).</summary>
        public int Range => _over ? Mathf.Min(ActiveRange, Mathf.Max((int)_ready, (int)AirSight.LeastRange)) : ActiveRange;

        /// <summary>Where the last land ends that is drawn (blocks): the finished land, or the planet's map under it.</summary>
        public int LandEnd => _over ? Mathf.Clamp((int)_end, Range, ActiveRange) : ActiveRange;

        /// <summary>Where the haze has to be complete (blocks): behind the horizon while land or map lies there, else at the end of the
        /// land.</summary>
        public int HazeSight => _over ? Mathf.Min(LandEnd, Mathf.Max(Range, (int)Mathf.Max(_bendRadius, FarBend.LeastRadius))) : ActiveRange;

        /// <summary>0 = the sky of the world, 1 = the black of space.</summary>
        public float Space01 { get; private set; }

        /// <summary>How far the pilot's better sight through bad weather counts, 0 on foot to 1: a landing in a storm does not shut the
        /// view at the touchdown.</summary>
        public float Aloft { get; private set; }

        private int ActiveRange => Game != null && Game.FarView != null ? Game.FarView.ActiveRange : 0;

        /// <summary>How much of the clear air's long veil counts, 0 to 1: it needs land well beyond the streamed chunks, which end at
        /// <paramref name="ring"/>. 1 on foot, as soon as there is far land at all.</summary>
        public float VeilShare(float ring) => _over ? Mathf.InverseLerp(ring, Mathf.Min(1.5f * ring, ActiveRange), HazeSight) : 1f;

        /// <summary>How far a point of the scene sinks (blocks).</summary>
        public static float DropAt(Vector3 scenePos)
        {
            if (Bend.Curve <= 0f || s_current == null || s_current.Camera == null)
            {
                return 0f;
            }

            var eye = s_current.Camera.transform.position;
            return DropAtDistance(new Vector2(scenePos.x - eye.x, scenePos.z - eye.z).magnitude);
        }

        /// <summary>How far a point at this distance from the camera sinks (blocks).</summary>
        public static float DropAtDistance(float distance) => FarBend.Drop(Bend, distance);

        /// <summary>Where the player sees a point of the scene.</summary>
        public static Vector3 Bent(Vector3 scenePos) => scenePos + (Vector3.down * DropAt(scenePos));

        private void OnEnable()
        {
            s_current = this;
            Flatten();
        }

        private void OnDisable()
        {
            Flatten();
            if (s_current == this)
            {
                s_current = null;
            }
        }

        private void Start()
        {
            var light = gameObject.AddComponent<LandingLight>();
            light.Game = Game;
        }

        private void Update()
        {
            if (Game == null || Camera == null)
            {
                return;
            }

            if (Game.SpaceViewActive || _epoch != Game.WorldEpoch)
            {
                Flatten();
                _arrived = true;
                _epoch = Game.WorldEpoch;
            }

            bool airborne = Game.Airborne;
            if (Game.SpaceViewActive || (!_over && !airborne))
            {
                if (!Game.SpaceViewActive)
                {
                    _arrived = false;
                    _ready = ActiveRange; // a take-off starts from what the eye on foot sees
                }

                return;
            }

            if (!_over)
            {
                Begin();
            }

            if (Game.InSpace && !airborne)
            {
                return; // on the way out the last picture of the world stays until the space view takes over
            }

            FollowLand(airborne);
            FollowGround(airborne);
            float s = Space01;
            Space01 = airborne ? AirSkyRules.Space01(Game.PlayerPosition.y, Game.Air.Ceiling) : Mathf.MoveTowards(s, 0f, Time.deltaTime);
            Aloft = Mathf.MoveTowards(Aloft, airborne ? 1f : 0f, Time.deltaTime / AloftSeconds);
            if (!airborne && _strength <= 0f && Space01 <= 0f && Aloft <= 0f && _ready >= ActiveRange)
            {
                Flatten();
            }
        }

        private void Begin()
        {
            _over = true;
            _underlay = _underlay != null ? _underlay : GetComponent<FarUnderlayView>();
            _chunksBelow = !_arrived;
            Aloft = _arrived ? 1f : 0f;
            _strength = 0f;
            _askIn = 0f;
            _want = AskReady(airborne: true);
            _ready = _arrived ? _want : Mathf.Max(_ready, ChunkRing);
            _end = _ready;
            _bendRadius = Mathf.Max(_ready, FarBend.LeastRadius);
            _nextSample = 0;
            for (int i = 0; i < Samples; i++)
            {
                SampleGround();
            }

            _groundMean = GroundMean();
        }

        /// <summary>Back to the flat land and the plain sight of the eye on foot.</summary>
        private void Flatten()
        {
            _over = false;
            _strength = 0f;
            Space01 = 0f;
            Aloft = 0f;
            Bend = default;
            Shader.SetGlobalVector(BendId, Vector4.zero);
        }

        /// <summary>How far the streamed chunks reach.</summary>
        private float ChunkRing => Game.StreamViewDistanceChunks * WorldConstants.ChunkSize;

        /// <summary>The radius of the finished land, or on the ground the one the eye on foot will have.</summary>
        private float AskReady(bool airborne)
        {
            if (!airborne)
            {
                // With the far view switched off its land goes away again a little later: the haze closes before that.
                return Game.FarViewBlocks > 0 ? ActiveRange : Mathf.Min(ActiveRange, ChunkRing);
            }

            float ready = Game.FarView != null ? Game.FarView.ReadyRadius(Game.PlayerPosition) : 0f;
            return Mathf.Max(ready, _chunksBelow ? ChunkRing : AirSight.LeastRange);
        }

        /// <summary>Lets the finished radius, the end of the land and the radius the land bends by follow what is built.</summary>
        private void FollowLand(bool airborne)
        {
            bool underlaid = airborne && _underlay != null && _underlay.Shown;
            _askIn -= Time.deltaTime;
            if (_askIn <= 0f || underlaid != _underlaid || !airborne)
            {
                _askIn = AskSeconds;
                _underlaid = underlaid;
                _want = AskReady(airborne);
            }

            float dt = Time.deltaTime;
            _ready = AirSight.Follow(_ready, _want, dt);
            _end = Mathf.Max(_ready, AirSight.Follow(_end, underlaid ? Mathf.Max(ActiveRange, _want) : _want, dt));
            _bendRadius = Mathf.Lerp(_bendRadius, Mathf.Max(_ready, FarBend.LeastRadius), 1f - Mathf.Exp(-dt / BendSeconds));
        }

        /// <summary>The height over the land around, and the bend that belongs to it.</summary>
        private void FollowGround(bool airborne)
        {
            SampleGround();
            _groundMean = Mathf.Lerp(_groundMean, GroundMean(), 1f - Mathf.Exp(-Game.WorldDeltaTime / GroundSeconds));
            float height = Camera.transform.position.y - _groundMean;
            _chunksBelow &= height < ChunksUpTo;

            _strength = Mathf.MoveTowards(_strength, airborne ? FarBend.Strength(height) : 0f, StrengthPerSecond * Time.deltaTime);
            Bend = FarBend.For(height, Game.ChunkDrawDistanceNow, _bendRadius, _strength);
            Shader.SetGlobalVector(BendId, Bend.Curve > 0f ? new Vector4(Bend.Start, Bend.Curve, Bend.DipSine, FarBend.MaxDrop) : Vector4.zero);
        }

        /// <summary>Asks the generator for one of nine places around the ship, so a flight costs one place a frame.</summary>
        private void SampleGround()
        {
            var source = Game.FarView != null ? Game.FarView.MainThreadSource : null;
            int i = _nextSample;
            _nextSample = (i + 1) % Samples;
            var p = Game.PlayerPosition;
            if (source == null)
            {
                _ground[i] = p.y; // nothing is known of the land yet: the ship counts as standing on it, and nothing bends
                return;
            }

            float x = p.x + (((i % 3) - 1) * SampleBlocks), z = p.z + (((i / 3) - 1) * SampleBlocks);
            _ground[i] = Mathf.Max(source.GroundHeight(Mathf.FloorToInt(x), Mathf.FloorToInt(z)), source.SeaLevel);
        }

        private float GroundMean()
        {
            float sum = 0f;
            foreach (float y in _ground)
            {
                sum += y;
            }

            return sum / Samples;
        }
    }
}
