// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the client knows about the ground round a walking body (<see cref="StandInGround"/>). Coordinates are the
    /// scene's: unbounded on both ground axes — the implementation wraps them round the world.</summary>
    public interface IStandInWorld
    {
        /// <summary>Whether the chunk of this cell ever had its collision (or has nothing to collide with) — not "is ready this
        /// very moment": a chunk that is being rebuilt still carries its old collision.</summary>
        bool Known(int x, int y, int z);

        /// <summary>Whether a block with a collider stands in this cell, by the streamed data; null while the chunk has not
        /// arrived.</summary>
        bool? Solid(int x, int y, int z);

        /// <summary>The height a body at <paramref name="feetY"/> stands at on the natural land of this column; false where the
        /// land is not known from the seed (no map of this world yet, a place without land).</summary>
        bool TryNaturalStand(int x, int z, float feetY, out float standY);
    }

    /// <summary>
    /// #4911: walking on where the ground has not arrived yet. On a slow machine (or a slow line) the player can be faster than
    /// the chunks; they used to step off the last one and fall through the world. There is no barrier and never a full stop —
    /// one must be able to walk round a whole world — so the body is carried on by a stand-in floor until the chunk is there:
    /// <list type="bullet">
    /// <item><b>On the surface</b> the floor is the natural land as the seed has it. Uphill the body rises at a limited speed
    /// (<see cref="RiseSpeed"/>), downhill it sinks at a limited one (<see cref="SinkSpeed"/>). Off a bridge or a roof that
    /// may go on it is let down to the land at that speed too, and put back up when the chunk shows that it does.</item>
    /// <item><b>Below the surface</b> (a cave, a shaft, a cellar), or where no land is known, the height is kept.</item>
    /// <item>The longer the ground is missing, the slower the walk (<see cref="SpeedScale"/>), so the chunks catch up.</item>
    /// <item>When the chunk arrives the body is put onto what really stands there (<see cref="Begin"/>).</item>
    /// </list>
    /// The closed top of the chunk BELOW a missing one is no ground: where the land is higher, the stand-in floor counts. A chunk
    /// whose blocks are here but whose collision is still being made is read by its blocks.
    /// <para><see cref="LandingIsReal"/> tells later code that a touch-down is none of the player's: no fall damage and no
    /// bounce comes from it. Unity-free; the frame is <see cref="Begin"/>, the movement's own rules, <see cref="Limit"/>.</para>
    /// </summary>
    public sealed class StandInGround
    {
        /// <summary>How fast (blocks/s) the body is lifted where the land rises faster than it walks.</summary>
        public const float RiseSpeed = 8f;

        /// <summary>The fastest fall (blocks/s) over missing ground, and how hard (blocks/s²) a faster one is braked to it.</summary>
        public const float SinkSpeed = 6f, SinkBrake = 80f;

        /// <summary>The walk keeps its full speed for this long (s), and is at <see cref="SlowestScale"/> after this long.</summary>
        public const float FullSpeedSeconds = 0.5f, SlowestAfterSeconds = 5f;

        /// <summary>The slowest the walk gets — never a stop.</summary>
        public const float SlowestScale = 0.35f;

        /// <summary>How much faster than it built up the slow-down goes again on real ground.</summary>
        public const float RecoverFactor = 3f;

        /// <summary>The "Stabilising position" hint shows from here on (s) — the settle freeze's own limit.</summary>
        public const float HintAfterSeconds = SpawnSettleGate.SettlingHintAfterSeconds;

        /// <summary>Feet at most this far (blocks) under the natural land still count as walking on it: a ditch, a sunken path.</summary>
        public const float SurfaceMargin = 1.6f;

        /// <summary>A real thing at the height the body left the real ground at is looked for only this near (blocks) to that
        /// place: a bridge, a roof, a wall walk.</summary>
        public const float BuiltReach = 16f;

        private const int ChunkSize = BlocksBeyondTheStars.Shared.World.WorldConstants.ChunkSize;
        private const int LiftOnSurface = 64, LiftBelow = 8;
        private const float Skin = 0.05f, BodyProbe = 0.1f, NearFloor = 0.3f, HopHeight = 2.5f, StepDown = 0.6f;

        private bool _engaged;      // the two below were chosen for this stretch of missing ground
        private bool _surface;      // the floor is the natural land (else: the kept height)
        private float _kept;
        private float _entryX, _entryY, _entryZ; // where the real ground was left
        private bool _entryRaised;  // … and that was well above the land: something built
        private bool _offBuilt;     // … and was left just now, walking: it may go on over there
        private bool _hasReal;
        private float _realX, _realY, _realZ;
        private float _atX, _atY, _atZ; // the last place over missing ground
        private float _missingFor;
        private bool _grace;
        private bool _carried;

        /// <summary>The ground under the body has not arrived; the rule carries it.</summary>
        public bool Missing { get; private set; }

        /// <summary>The body stands on the stand-in floor after the last <see cref="Limit"/> — what <c>isGrounded</c> is for
        /// real ground.</summary>
        public bool Standing { get; private set; }

        /// <summary>False while the stand-in floor carries the body, and up to and including the first touch of real ground after
        /// it. Whatever a landing does (fall damage, a bounce) must ask this first.</summary>
        public bool LandingIsReal { get; private set; } = true;

        /// <summary>The ground has been missing long enough to say so.</summary>
        public bool Hint => Missing && _missingFor >= HintAfterSeconds;

        /// <summary>The share of the walking speed the body has now.</summary>
        public float SpeedScale
        {
            get
            {
                float t = (_missingFor - FullSpeedSeconds) / (SlowestAfterSeconds - FullSpeedSeconds);
                return t <= 0f ? 1f : t >= 1f ? SlowestScale : 1f + ((SlowestScale - 1f) * t);
            }
        }

        /// <summary>The share of the asked speed the last <see cref="Limit"/> let through: 1 on real ground, <see cref="SpeedScale"/> over
        /// missing ground. Whoever reads a wall out of the speed the body really had must take this out first.</summary>
        public float Share { get; private set; } = 1f;

        /// <summary>A teleport, another world, or a way of moving with rules of its own: nothing carries over.</summary>
        public void Reset()
        {
            _engaged = _hasReal = _grace = _carried = false;
            _missingFor = 0f;
            Missing = Standing = false;
            LandingIsReal = true;
        }

        /// <summary>
        /// The start of a frame, with the feet at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>).
        /// <paramref name="realGround"/>: the physics stands on something. <paramref name="carried"/>: something that is no
        /// chunk is under the feet (a ship's deck, a lift) — the physics alone decides. True when the chunk has arrived and the
        /// body has to be put at <paramref name="place"/> — onto what really stands here.
        /// </summary>
        public bool Begin(IStandInWorld world, float x, float y, float z, bool realGround, bool carried, float dt,
            out (float X, float Y, float Z) place)
        {
            place = (x, y, z);
            bool was = Missing;
            _carried = carried;
            bool unknown = !carried && GroundUnknown(world, x, y, z);
            if (!unknown)
            {
                _engaged = false;
            }

            Missing = unknown && (TryFloor(world, x, z, y, NearFloor, out _) || (_engaged && _offBuilt));
            _missingFor = Missing ? _missingFor + dt : System.Math.Max(0f, _missingFor - (RecoverFactor * dt));
            _grace |= Missing || Standing;
            LandingIsReal = !_grace;
            if (Missing)
            {
                (_atX, _atY, _atZ) = (x, y, z);
                return false;
            }

            if (was && !unknown && !carried && Settle(world, x, y, z, out place))
            {
                return true;
            }

            if (realGround && !unknown)
            {
                _grace = false;
                _hasReal = true;
                (_realX, _realY, _realZ) = (x, y, z);
            }

            return false;
        }

        /// <summary>
        /// The end of a frame, just before the body moves: slows the walk (<see cref="SpeedScale"/>) and keeps the vertical speed
        /// from carrying the feet through the stand-in floor — exactly onto it at any frame rate. Sets <see cref="Standing"/>.
        /// </summary>
        public void Limit(IStandInWorld world, float x, float y, float z, ref float moveX, ref float moveZ, ref float verticalSpeed, float dt)
        {
            Standing = false;
            Share = 1f;
            if (_carried || dt <= 0f)
            {
                return;
            }

            if (Missing)
            {
                Share = SpeedScale;
                moveX *= Share;
                moveZ *= Share;
            }

            if (moveX != 0f && WallByData(world, x + (moveX * dt), y, z) && !WallByData(world, x, y, z))
            {
                moveX = 0f;
            }

            if (moveZ != 0f && WallByData(world, x + (moveX * dt), y, z + (moveZ * dt)) && !WallByData(world, x, y, z))
            {
                moveZ = 0f;
            }

            float drop = System.Math.Max(0f, -verticalSpeed * dt);
            if (!TryFloor(world, x + (moveX * dt), z + (moveZ * dt), y, drop, out float floor))
            {
                if (Missing)
                {
                    BrakeFall(ref verticalSpeed, dt);
                }

                return;
            }

            float reach = (floor - y) / dt;
            if (verticalSpeed <= reach)
            {
                verticalSpeed = reach > 0f ? System.Math.Min(reach, System.Math.Max(verticalSpeed, RiseSpeed)) : reach;
                Standing = true;
            }
            else
            {
                BrakeFall(ref verticalSpeed, dt);
            }
        }

        private static void BrakeFall(ref float verticalSpeed, float dt)
        {
            if (verticalSpeed < -SinkSpeed)
            {
                verticalSpeed = System.Math.Min(-SinkSpeed, verticalSpeed + (SinkBrake * dt));
            }
        }

        /// <summary>
        /// The stand-in floor for feet at <paramref name="feetY"/> in a column, looked for down to <paramref name="drop"/> blocks
        /// under them: false where the physics has the say (the chunk is there) or where there is nothing but open air by nature.
        /// Chunk by chunk from the feet down, so the closed top of a chunk below a missing one is never asked.
        /// </summary>
        public bool TryFloor(IStandInWorld world, float x, float z, float feetY, float drop, out float floor)
        {
            floor = 0f;
            int cx = Floor(x), cz = Floor(z);
            int body = LayerOf(feetY + BodyProbe);
            float lowest = feetY - drop - Skin;
            for (int layer = body; layer == body || ((layer + 1) * ChunkSize) > lowest; layer--)
            {
                int bottom = layer * ChunkSize, top = bottom + ChunkSize;
                bool known = world.Known(cx, bottom, cz);
                if (known || world.Solid(cx, bottom, cz).HasValue)
                {
                    if (!TrySolidBelow(world, cx, cz, System.Math.Min(Floor(feetY + StepDown), top - 1), System.Math.Max(bottom, Floor(lowest)), out int cell))
                    {
                        continue;
                    }

                    floor = cell + 1;
                    return !known; // a real floor: the physics stands on it
                }

                Engage(world, cx, cz, x, feetY, z);
                bool land = world.TryNaturalStand(cx, cz, feetY, out float natural);
                _surface |= land && natural <= _kept + StepDown; // out of the hillside: the land is under the feet again
                if (!_surface || !land)
                {
                    floor = layer == body ? _kept : top;
                    return true;
                }

                if (natural > bottom)
                {
                    floor = layer == body ? natural : System.Math.Min(natural, top);
                    return true;
                }
            }

            return false;
        }

        private static bool GroundUnknown(IStandInWorld world, float x, float y, float z)
        {
            int cx = Floor(x), cz = Floor(z);
            return !world.Known(cx, Floor(y + BodyProbe), cz) || !world.Known(cx, Floor(y - Skin), cz);
        }

        /// <summary>Missing ground is met: on the land, or below it? From the last real ground if that is right here (a step, a
        /// hop), else from where the body is.</summary>
        private void Engage(IStandInWorld world, int cx, int cz, float x, float feetY, float z)
        {
            if (_engaged)
            {
                return;
            }

            _engaged = true;
            bool fromReal = _hasReal && feetY >= _realY - StepDown && feetY <= _realY + HopHeight
                && Apart(x, z, _realX, _realZ) <= BuiltReach;
            _kept = fromReal ? _realY : feetY;
            (_entryX, _entryY, _entryZ) = fromReal ? (_realX, _realY, _realZ) : (x, feetY, z);
            _surface = world.TryNaturalStand(cx, cz, feetY, out float here) && feetY >= here - SurfaceMargin;
            bool land = world.TryNaturalStand(Floor(_entryX), Floor(_entryZ), _entryY, out float natural);
            _surface |= fromReal && land && _entryY >= natural - SurfaceMargin;
            _entryRaised = land && _entryY > natural + SurfaceMargin;
            _offBuilt = fromReal && _entryRaised;
        }

        /// <summary>The chunk is there: does the body stand somewhere it can stay? If not, where to put it.</summary>
        private bool Settle(IStandInWorld world, float x, float y, float z, out (float X, float Y, float Z) place)
        {
            place = (x, y, z);
            int cx = Floor(x), cz = Floor(z), feet = Floor(y + Skin);

            // Left on something built (a bridge, a wall walk) and carried on lower: back onto it, if it goes on here.
            if (_entryRaised && _entryY > y + StepDown && Apart(x, z, _entryX, _entryZ) <= BuiltReach
                && world.Known(Floor(_atX), Floor(_atY + BodyProbe), Floor(_atZ)))
            {
                for (int c = Floor(_entryY + StepDown); c > feet; c--)
                {
                    if (Stands(world, cx, c, cz))
                    {
                        place = (x, c, z);
                        return true;
                    }
                }
            }

            if (Free(world, cx, feet, cz))
            {
                return false; // the physics takes over from here
            }

            int reach = _surface ? LiftOnSurface : LiftBelow;
            for (int c = feet + 1; c <= feet + reach; c++)
            {
                if (Stands(world, cx, c, cz))
                {
                    place = (x, c, z);
                    return true;
                }
            }

            if (!_hasReal)
            {
                return false;
            }

            place = (_realX, _realY, _realZ); // solid rock where a cave was hoped for: back to where it ended
            return true;
        }

        /// <summary>A wall of at least two blocks that the streamed blocks already know and the physics does not.</summary>
        private static bool WallByData(IStandInWorld world, float x, float y, float z)
        {
            int cx = Floor(x), cy = Floor(y + 1f + BodyProbe), cz = Floor(z);
            return !world.Known(cx, cy, cz) && world.Solid(cx, cy, cz) == true;
        }

        private static bool TrySolidBelow(IStandInWorld world, int cx, int cz, int from, int to, out int cell)
        {
            for (cell = from; cell >= to; cell--)
            {
                if (world.Solid(cx, cell, cz) == true)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Free(IStandInWorld world, int cx, int cy, int cz)
            => world.Solid(cx, cy, cz) != true && world.Solid(cx, cy + 1, cz) != true;

        private static bool Stands(IStandInWorld world, int cx, int cy, int cz)
            => Free(world, cx, cy, cz) && world.Solid(cx, cy - 1, cz) == true;

        private static float Apart(float x0, float z0, float x1, float z1)
            => (float)System.Math.Sqrt(((x0 - x1) * (x0 - x1)) + ((z0 - z1) * (z0 - z1)));

        private static int LayerOf(float y) => Floor(y / ChunkSize);

        private static int Floor(float v) => (int)System.Math.Floor(v);
    }
}
