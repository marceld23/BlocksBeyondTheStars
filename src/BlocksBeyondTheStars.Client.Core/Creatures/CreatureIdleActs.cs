// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The small things an animal does while it stands about.</summary>
    public enum CreatureAct : byte
    {
        None,
        Look,        // looks to one side, then to the other
        Eat,         // head to the ground, nibbles a few seconds, looks up chewing
        Sniff,       // nose low, swinging slowly from side to side
        Scratch,     // a hind leg comes up and scratches the throat or the flank
        Shake,       // shakes itself, the wave runs from the head to the tail
        Stretch,     // a bow at the front with a yawn
        Doze,        // head sinks, the ears fall back
        Preen,       // a bird turns its beak into its own wing
        TailSwat,    // one swing of the tail
        EarFlick,    // one ear flicks
        WeightShift, // leans from one leg to the other
        Threat,      // a hostile one ducks its head and shows the mouth
    }

    /// <summary>How an animal is minded, which decides what it does most.</summary>
    public enum CreatureMood : byte
    {
        Calm,   // grazes most of the time
        Alert,  // skittish: looks about, never dozes
        Even,   // a bit of everything
        Fierce, // hostile: never grazes, threatens instead
    }

    /// <summary>What a body has to act with. Filled once per rig; <see cref="CreatureIdleActs.AllowedFor"/> turns it into the
    /// set of acts that read on this body.</summary>
    public struct CreatureActBody
    {
        public bool Head;       // a head on a pivot
        public int Legs;
        public bool Tail;
        public bool Ears;
        public bool Wings;      // folded on the ground
        public bool Upright;    // stands on two legs like a person (biped, Sounder, robot, crystal being)
        public bool Heavy;      // a titan: too big to shake or to scratch itself
        public bool Stiff;      // a building-sized or solid body: no act at all
        public bool Floats;     // drifts or swims: nothing to stand on
    }

    /// <summary>How the body is bent at one moment of an act. Angles in degrees on the rig's axes (+ pitch nose down, + yaw to
    /// the right, + roll right side up); everything adds onto the ordinary pose.</summary>
    public struct CreatureActPose
    {
        public float Graze;      // 0 … 1: how far the head goes to the ground (the reach itself comes from the body)
        public float HeadPitch;
        public float HeadYaw;
        public float HeadRoll;
        public float BodyPitch;
        public float BodyRoll;
        public float BodyDrop;   // share of the leg length
        public float Jaw;        // opening on top of whatever the voice does
        public float TailYaw;
        public float TailLift;
        public float EarPitch;   // both ears, + forward
        public float EarFlop;    // both ears sideways, for the shake
        public float EarFlick;   // one ear
        public float Lid;        // 0 open … 1 shut
        public float WingLift;   // the wing on the acting side
        public float Leg;        // 0 … 1: how far the scratching leg is up
        public float LegBeat;    // −1 … 1: the scratching itself

        /// <summary>The same pose at a share of its strength — how every act fades in and out.</summary>
        public CreatureActPose Scaled(float w) => new CreatureActPose
        {
            Graze = Graze * w,
            HeadPitch = HeadPitch * w,
            HeadYaw = HeadYaw * w,
            HeadRoll = HeadRoll * w,
            BodyPitch = BodyPitch * w,
            BodyRoll = BodyRoll * w,
            BodyDrop = BodyDrop * w,
            Jaw = Jaw * w,
            TailYaw = TailYaw * w,
            TailLift = TailLift * w,
            EarPitch = EarPitch * w,
            EarFlop = EarFlop * w,
            EarFlick = EarFlick * w,
            Lid = Lid * w,
            WingLift = WingLift * w,
            Leg = Leg * w,
            LegBeat = LegBeat,
        };
    }

    /// <summary>
    /// The catalogue of idle acts: which body may do which, how often each mood picks it, how long it takes and how the body
    /// moves through it. Before this every animal had one gesture — a graze was a single bow of two seconds — and began it only
    /// after three to six seconds of standing, which most animals never reached because the server walks them on.
    /// <para>Every act has a rule for bodies that lack the part it needs: no hind legs, no scratching; no neck, the head and a
    /// little of the body go down instead; a body without a head does nothing at all here and keeps its own idle motion.</para>
    /// Unity-free and without any randomness of its own, so all clients that watch the same animal see it do the same thing.
    /// </summary>
    public static class CreatureIdleActs
    {
        /// <summary>The number of acts, <see cref="CreatureAct.None"/> included.</summary>
        public const int Count = (int)CreatureAct.Threat + 1;

        /// <summary>The furthest an act brings the lids down. Only sleep and a blink shut them: an animal that stood about with
        /// its eyes nearly closed looked bored, and some animal of a herd always did.</summary>
        public const float AwakeLid = 0.3f;

        private const float Tau = 2f * (float)Math.PI;

        // How often a mood picks an act, in the enum's order (None first).
        private static readonly int[][] Weights =
        {
            //      None Look Eat Sniff Scratch Shake Stretch Doze Preen Tail Ear Shift Threat
            new[] { 0, 10, 40, 10, 7, 6, 5, 6, 12, 7, 5, 5, 0 },    // Calm
            new[] { 0, 28, 16, 16, 5, 5, 2, 0, 10, 8, 14, 5, 0 },   // Alert
            new[] { 0, 18, 22, 14, 9, 8, 6, 4, 12, 8, 7, 8, 0 },    // Even
            new[] { 0, 22, 0, 14, 6, 8, 4, 0, 6, 8, 4, 6, 30 },     // Fierce
        };

        // Shortest and longest an act takes (seconds), same order.
        private static readonly float[] Shortest = { 0f, 1.5f, 3.6f, 1.6f, 1.4f, 1.05f, 2.0f, 4.0f, 1.8f, 0.7f, 0.45f, 1.3f, 0.8f };
        private static readonly float[] Longest = { 0f, 2.4f, 6.4f, 2.6f, 2.2f, 1.25f, 2.6f, 7.0f, 2.8f, 0.9f, 0.6f, 2.0f, 1.2f };

        /// <summary>The bit of an act in an allowed-set.</summary>
        public static int Bit(CreatureAct act) => 1 << (int)act;

        /// <summary>The acts this body can show.</summary>
        public static int AllowedFor(in CreatureActBody body)
        {
            if (body.Stiff || !body.Head)
            {
                return 0;
            }

            int can = Bit(CreatureAct.Look);
            if (body.Ears)
            {
                can |= Bit(CreatureAct.EarFlick);
            }

            if (body.Floats)
            {
                return can;
            }

            if (body.Legs > 0)
            {
                can |= Bit(CreatureAct.WeightShift);
            }

            if (body.Upright)
            {
                return can;
            }

            can |= Bit(CreatureAct.Sniff) | Bit(CreatureAct.Doze);
            if (body.Tail && body.Legs > 0)
            {
                can |= Bit(CreatureAct.TailSwat);
            }

            if (body.Legs > 0)
            {
                can |= Bit(CreatureAct.Eat) | Bit(CreatureAct.Threat);
                can |= body.Heavy ? 0 : Bit(CreatureAct.Shake);
            }

            if (body.Legs >= 4 && !body.Heavy)
            {
                can |= Bit(CreatureAct.Stretch);
                can |= body.Legs <= 5 ? Bit(CreatureAct.Scratch) : 0; // a six-legger's middle legs are in the way
            }

            return body.Wings && body.Legs == 2 ? can | Bit(CreatureAct.Preen) : can;
        }

        /// <summary>What a bird on its perch still does of <paramref name="can"/>: there is no ground in front of it.</summary>
        public static int OnPerch(int can) => can & (Bit(CreatureAct.Look) | Bit(CreatureAct.Preen) | Bit(CreatureAct.Shake)
            | Bit(CreatureAct.Doze) | Bit(CreatureAct.EarFlick) | Bit(CreatureAct.TailSwat));

        /// <summary>Whether an animal finds something to eat here: a plant at its mouth, or soft ground that something grows
        /// in. On rock, metal and ice it only sniffs.</summary>
        /// <param name="ground">Key of the block it stands on.</param>
        /// <param name="cover">Key of the cell above that block.</param>
        public static bool IsFood(string? ground, string? cover)
        {
            string over = cover ?? string.Empty;
            if (over.StartsWith("flora_", StringComparison.Ordinal) || FootstepSurface.CoverCueFor(over) is "step_grass" or FootstepSurface.LeavesCue)
            {
                return true;
            }

            string under = ground ?? string.Empty;
            return FootstepSurface.CueFor(under) is "step_grass" or FootstepSurface.LeavesCue
                || under.Contains("dirt", StringComparison.Ordinal) || under.Contains("soil", StringComparison.Ordinal)
                || under.Contains("mud", StringComparison.Ordinal);
        }

        /// <summary>The next act: the same animal picks the same one in the same moment on every client.</summary>
        /// <param name="seed">The animal.</param>
        /// <param name="slot">The moment, counted on the world's clock.</param>
        /// <param name="mood">What it does most.</param>
        /// <param name="can">The acts its body allows.</param>
        /// <param name="standing">How long it has been standing: nobody dozes off or stretches the moment it stops.</param>
        /// <param name="last">What it did before — repeated only when that was eating.</param>
        public static CreatureAct Pick(int seed, long slot, CreatureMood mood, int can, float standing, CreatureAct last)
        {
            var row = Weights[(int)mood];
            int total = 0;
            for (int i = 1; i < Count; i++)
            {
                total += Fits((CreatureAct)i, can, standing, last) ? row[i] : 0;
            }

            if (total <= 0)
            {
                return (can & Bit(CreatureAct.Look)) != 0 ? CreatureAct.Look : CreatureAct.None;
            }

            int roll = Math.Min(total - 1, (int)(Roll(seed, slot, 3) * total));
            for (int i = 1; i < Count; i++)
            {
                roll -= Fits((CreatureAct)i, can, standing, last) ? row[i] : 0;
                if (roll < 0)
                {
                    return (CreatureAct)i;
                }
            }

            return CreatureAct.Look;
        }

        /// <summary>How long the act takes, <paramref name="roll"/> 0 … 1 between its shortest and its longest.</summary>
        public static float Length(CreatureAct act, float roll)
            => Shortest[(int)act] + ((Longest[(int)act] - Shortest[(int)act]) * Clamp01(roll));

        /// <summary>A stable number in [0, 1) from the animal, the moment and a purpose.</summary>
        public static float Roll(int seed, long slot, int salt)
        {
            unchecked
            {
                ulong h = ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL) ^ ((ulong)slot * 0xC2B2AE3D27D4EB4FUL) ^ ((ulong)(uint)salt * 0x165667B19E3779F9UL);
                h ^= h >> 33;
                h *= 0xFF51AFD7ED558CCDUL;
                h ^= h >> 33;
                h *= 0xC4CEB9FE1A85EC53UL;
                h ^= h >> 33;
                return (uint)(h >> 40) / 16777216f;
            }
        }

        /// <summary>The seed of an animal from its id, the same on every client and in every session.</summary>
        public static int SeedOf(string? id)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char ch in id ?? string.Empty)
                {
                    h = (h ^ ch) * 16777619;
                }

                return (int)h;
            }
        }

        /// <summary>The pose at <paramref name="t"/> seconds into an act of <paramref name="length"/> seconds.
        /// <paramref name="side"/> (+1 right, −1 left) is the side it favours this time.</summary>
        public static CreatureActPose Pose(CreatureAct act, float t, float length, float side)
        {
            if (act == CreatureAct.None || t < 0f || t > length)
            {
                return default;
            }

            switch (act)
            {
                case CreatureAct.Eat: return Eating(t, length, side);
                case CreatureAct.Sniff: return Sniffing(t, length, side);
                case CreatureAct.Scratch: return Scratching(t, length, side);
                case CreatureAct.Shake: return Shaking(t, length);
                case CreatureAct.Stretch: return Stretching(t, length);
                case CreatureAct.Doze: return Dozing(t, length);
                case CreatureAct.Preen: return Preening(t, length, side);
                case CreatureAct.Threat: return Threatening(t, length);
                case CreatureAct.Look: return Looking(t, length, side);
                case CreatureAct.TailSwat: return new CreatureActPose { TailYaw = 30f * side * Wave(t / length) };
                case CreatureAct.EarFlick: return new CreatureActPose { EarFlick = 24f * Wave(1.5f * t / length) };
                default:
                    float lean = Hold(t, length, 0.45f, 0.45f);
                    return new CreatureActPose { BodyRoll = 2.6f * side * lean, BodyDrop = 0.02f * lean, HeadRoll = -1.5f * side * lean };
            }
        }

        /// <summary>While eating: the share of the act spent with the nose on the ground; after it the animal looks up and
        /// chews.</summary>
        public const float EatDownShare = 0.68f;

        /// <summary>The chewing jaw (degrees), <paramref name="t"/> seconds on any clock.</summary>
        public static float ChewDeg(float t) => 7f * (0.5f - (0.5f * (float)Math.Cos(t * Tau * 1.9f)));

        private static bool Fits(CreatureAct act, int can, float standing, CreatureAct last)
        {
            if ((can & Bit(act)) == 0 || (act == last && act != CreatureAct.Eat && act != CreatureAct.Threat))
            {
                return false;
            }

            return act switch
            {
                CreatureAct.Doze => standing > 6f,
                CreatureAct.Stretch => standing > 2.5f,
                _ => true,
            };
        }

        private static CreatureActPose Eating(float t, float length, float side)
        {
            float down = length * EatDownShare;
            float graze = Hold(t, down, 0.8f, 0.6f);
            float nibble = Smooth((graze - 0.85f) / 0.15f);
            float chew = t > down ? Hold(t - down, length - down, 0.2f, 0.3f) : 0f;
            return new CreatureActPose
            {
                Graze = graze,
                HeadPitch = (3f * nibble * (float)Math.Sin(t * Tau * 2.4f)) - (5f * chew),
                HeadYaw = side * 9f * graze * (float)Math.Sin(t * 1.1f),
                Jaw = (9f * nibble * (0.5f + (0.5f * (float)Math.Sin(t * Tau * 2.4f)))) + (chew * ChewDeg(t)),
                EarPitch = -4f * graze,
            };
        }

        private static CreatureActPose Sniffing(float t, float length, float side)
        {
            float low = Hold(t, length, 0.45f, 0.4f);
            return new CreatureActPose
            {
                Graze = 0.7f * low,
                HeadYaw = side * 22f * low * Wave(1.5f * t / length),
                HeadPitch = 1.6f * low * (float)Math.Sin(t * Tau * 4.5f),
                EarPitch = 8f * low,
            };
        }

        private static CreatureActPose Scratching(float t, float length, float side)
        {
            float up = Hold(t, length, 0.35f, 0.3f);
            float going = Smooth((up - 0.7f) / 0.3f);
            return new CreatureActPose
            {
                Leg = up,
                LegBeat = going * (float)Math.Sin(t * Tau * 6f),
                HeadYaw = side * 22f * up, // toward the foot, not onto it: on a long body it scratches the flank
                HeadPitch = 9f * up,
                HeadRoll = (-side * 9f * up) + (2f * going * (float)Math.Sin(t * Tau * 6f)),
                BodyRoll = side * 4f * up, // the weight goes onto the other hind leg
                BodyPitch = -3f * up,
                Lid = 0.15f * up,
                EarPitch = -10f * up,
            };
        }

        private static CreatureActPose Shaking(float t, float length)
        {
            // One wave, three places: the head starts, the body follows, the tail ends it.
            float beat = (float)Math.Sin(t * Tau * 5.2f);
            float head = Window(t / length, 0f, 0.62f);
            float body = Window(t / length, 0.16f, 0.8f);
            float tail = Window(t / length, 0.36f, 1f);
            return new CreatureActPose
            {
                HeadRoll = 15f * head * beat,
                EarFlop = 24f * head * beat,
                BodyRoll = 3.5f * body * (float)Math.Sin((t * Tau * 5.2f) - 1.1f),
                TailYaw = 26f * tail * (float)Math.Sin((t * Tau * 5.2f) - 2.2f),
                Lid = AwakeLid * head,
            };
        }

        private static CreatureActPose Stretching(float t, float length)
        {
            float bow = Hold(t, length, 0.65f, 0.55f);
            float yawn = Window(t / length, 0.25f, 0.8f);
            return new CreatureActPose
            {
                BodyPitch = 7f * bow,
                BodyDrop = 0.05f * bow,
                HeadPitch = -18f * bow,
                Jaw = 20f * yawn,
                Lid = AwakeLid * yawn,
                TailLift = 14f * bow,
                EarPitch = -12f * yawn,
            };
        }

        private static CreatureActPose Dozing(float t, float length)
        {
            float sink = Hold(t, length, 1.4f, 0.35f);
            return new CreatureActPose
            {
                HeadPitch = sink * (17f + (3f * (float)Math.Sin(t * 1.3f))),
                Lid = 0.5f * AwakeLid * sink,
                EarPitch = -9f * sink,
                BodyDrop = 0.02f * sink,
            };
        }

        private static CreatureActPose Preening(float t, float length, float side)
        {
            float turned = Hold(t, length, 0.4f, 0.35f);
            return new CreatureActPose
            {
                HeadYaw = side * 52f * turned,
                HeadPitch = turned * (18f + (5f * (float)Math.Sin(t * Tau * 3f))),
                HeadRoll = -side * 8f * turned,
                WingLift = 15f * turned,
                Lid = 0.15f * turned,
            };
        }

        private static CreatureActPose Threatening(float t, float length)
        {
            float duck = Hold(t, length, 0.18f, 0.3f);
            return new CreatureActPose
            {
                HeadPitch = 15f * duck,
                Jaw = 12f * duck,
                BodyDrop = 0.06f * duck,
                EarPitch = -24f * duck,
                HeadYaw = 3f * duck * (float)Math.Sin(t * Tau * 2.5f),
            };
        }

        private static CreatureActPose Looking(float t, float length, float side)
        {
            float half = length * 0.5f;
            float one = Hold(t, half, 0.22f, 0.2f);
            float two = t > half ? Hold(t - half, half, 0.25f, 0.25f) : 0f;
            float up = Hold(t, length, 0.25f, 0.3f);
            return new CreatureActPose
            {
                HeadYaw = side * ((30f * one) - (22f * two)),
                HeadPitch = -6f * up,
                EarPitch = 9f * up,
            };
        }

        /// <summary>Rises smoothly, holds, falls smoothly.</summary>
        private static float Hold(float t, float length, float rise, float fall)
        {
            float up = rise + fall > length ? length * 0.5f : rise;
            float down = rise + fall > length ? length * 0.5f : fall;
            return Smooth(t / Math.Max(1e-3f, up)) * Smooth((length - t) / Math.Max(1e-3f, down));
        }

        /// <summary>One smooth hump between two moments of the act.</summary>
        private static float Window(float f, float from, float to)
        {
            float x = Clamp01((f - from) / Math.Max(1e-3f, to - from));
            return (float)Math.Sin(x * Math.PI);
        }

        private static float Wave(float turns) => (float)Math.Sin(turns * Tau);

        private static float Smooth(float t)
        {
            float x = Clamp01(t);
            return x * x * (3f - (2f * x));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
