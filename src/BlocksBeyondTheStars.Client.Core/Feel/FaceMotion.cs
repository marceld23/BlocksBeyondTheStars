// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>How much of a face is worth moving, by its size on the screen.</summary>
    public enum FaceDetail : byte
    {
        /// <summary>Too far away: the face at rest.</summary>
        Rest,

        /// <summary>Only what still reads: shut eyes and an open mouth.</summary>
        Coarse,

        Full,
    }

    /// <summary>
    /// One face in time (#4778): it goes into a mood in 0.18 s and lets go of it in 0.45 s, blinks at its own times, turns the pupils,
    /// speaks in five shapes that change about eight times a second, and gasps at a startle. All numbers, no Unity; whoever draws the
    /// face steps it and reads <see cref="Shown"/>.
    /// </summary>
    public sealed class FaceMotion
    {
        /// <summary>The head's height on the screen, in pixels, from which on the whole face moves, or only its coarse part.</summary>
        public const float FullPixels = 24f, CoarsePixels = 16f;

        /// <summary>Seconds a mood takes to come, and to go.</summary>
        public const float EaseIn = 0.18f, EaseOut = 0.45f;

        /// <summary>How long one shape of the talking mouth lasts on average.</summary>
        public const float SyllableSeconds = 0.125f;

        private const float BlinkSeconds = 0.13f, TiredBlinkSeconds = 0.32f, DrowsyLid = 0.5f;

        // The pupils' reach in the eye, in units of the head.
        private const float GlanceSide = 0.04f, GlanceUp = 0.03f, GlanceDown = 0.02f;

        private readonly int _seed;
        private FacePose _target, _mood, _mouth, _shown;
        private float _talkLeft, _speech, _clock, _gaspLeft, _gaspSeconds = 1f;
        private float _nextBlink, _blinkAt = 1f;
        private int _blinks, _syllable = -1;
        private bool _twice;
        private float _glanceXWanted, _glanceYWanted, _glanceX, _glanceY;

        public FaceMotion(int seed, in FaceShape face)
        {
            _seed = seed;
            _clock = (Hash(seed, 71) & 0xFF) / 25.6f; // nobody speaks in step with somebody else
            _nextBlink = EmoteCurves.BlinkGap(seed, 0);
            Face = face;
        }

        public FaceShape Face { get; set; }

        /// <summary>The mood the face goes to, or shows.</summary>
        public FaceMood Mood { get; private set; }

        /// <summary>How strongly it is to show, 0 to 1.</summary>
        public float Strength { get; private set; }

        /// <summary>The pose of this frame at full detail.</summary>
        public ref readonly FacePose Pose => ref _shown;

        public bool Speaks => _talkLeft > 0f;

        /// <summary>The face goes to <paramref name="mood"/> by itself. <paramref name="brows"/> takes the brows of another mood, for a
        /// mixed feeling: a greeting is a smile with the brows of a surprise, an ill person is tired with worried brows.</summary>
        public void SetMood(FaceMood mood, float strength = 1f, FaceMood? brows = null)
        {
            Mood = mood;
            Strength = mood == FaceMood.Neutral && brows == null ? 0f : Clamp(strength, 0f, 1f);
            var full = FaceExpressions.Of(mood, Face);
            if (brows is { } other)
            {
                full = full.WithBrowsOf(FaceExpressions.Of(other, Face));
            }

            _target = FacePose.Lerp(default, full, Strength);
        }

        /// <summary>Where the pupils go: -1 to 1 to the figure's right and up.</summary>
        public void Glance(float x, float y)
        {
            _glanceXWanted = Clamp(x, -1f, 1f) * GlanceSide;
            y = Clamp(y, -1f, 1f);
            _glanceYWanted = y * (y > 0f ? GlanceUp : GlanceDown);
        }

        public void Talk(float seconds) => _talkLeft = Math.Max(_talkLeft, seconds);

        /// <summary>The wide-eyed "oh!" of a startle (#3769); 0 ends it.</summary>
        public void Gasp(float seconds)
        {
            _gaspLeft = Math.Max(0f, seconds);
            _gaspSeconds = Math.Max(0.01f, seconds);
        }

        /// <summary>What <paramref name="pixels"/> of head height are worth; a face that has moved keeps moving a little longer, so one
        /// on the line does not flicker.</summary>
        public static FaceDetail DetailOf(float pixels, FaceDetail before)
        {
            float full = before == FaceDetail.Full ? FullPixels * 0.9f : FullPixels, coarse = before == FaceDetail.Rest ? CoarsePixels : CoarsePixels * 0.9f;
            return pixels >= full ? FaceDetail.Full : pixels >= coarse ? FaceDetail.Coarse : FaceDetail.Rest;
        }

        /// <summary>One frame. <paramref name="shut"/>: asleep or defeated; <paramref name="drowsy"/>: awake in bed.</summary>
        public void Step(float dt, bool shut = false, bool drowsy = false)
        {
            if (dt <= 0f)
            {
                return;
            }

            _clock += dt;
            float k = 1f - (float)Math.Exp(-dt * 3f / (Strength > 0f ? EaseIn : EaseOut));
            _mood = FacePose.Lerp(_mood, _target, k);
            if (FacePose.Apart(_mood, _target) < 0.0006f)
            {
                _mood = _target; // a face at rest is exactly at rest
            }

            float look = 1f - (float)Math.Exp(-dt * 14f);
            _glanceX = Settle(_glanceX, shut ? 0f : _glanceXWanted, look);
            _glanceY = Settle(_glanceY, shut ? 0f : _glanceYWanted, look);

            var pose = _mood;
            Speak(dt, ref pose);
            float gasp = GaspNow(dt);
            if (gasp > 0f)
            {
                pose = FacePose.Lerp(pose, Startled, gasp);
            }

            pose.GazeX += _glanceX;
            pose.GazeY += _glanceY;
            float blink = Blink(dt, still: shut || gasp > 0f || Mood is FaceMood.Surprised or FaceMood.Asleep);
            pose.LidUp = Math.Max(pose.LidUp, shut ? 1f : Math.Max(blink, drowsy ? DrowsyLid : 0f));
            _shown = pose;
        }

        /// <summary>The pose to draw at <paramref name="detail"/>.</summary>
        public FacePose Shown(FaceDetail detail)
        {
            switch (detail)
            {
                case FaceDetail.Full:
                    return _shown;
                case FaceDetail.Coarse:
                    bool shut = _shown.LidUp > 0.8f, open = _shown.Open > 0.05f;
                    return new FacePose { LidUp = shut ? 1f : 0f, Open = open ? _shown.Open : 0f, MouthWider = open ? _shown.MouthWider : 0f };
                default:
                    return default;
            }
        }

        /// <summary>The face of a startle: the surprise, its mouth wider.</summary>
        public static FacePose Startled
        {
            get
            {
                var pose = FaceExpressions.Of(FaceMood.Surprised);
                pose.Open = FaceExpressions.MostOpen;
                pose.MouthWider = -0.15f;
                return pose;
            }
        }

        /// <summary>The shape of the talking mouth in syllable <paramref name="count"/> of the person with <paramref name="seed"/>: never the
        /// same twice in a row, shut about every fourth time.</summary>
        public static int TalkShape(int seed, int count)
        {
            if (count % 4 == 0)
            {
                return 0;
            }

            // The three open shapes between two shut ones are three different ones of E, A, O and F.
            int start = (int)(Hash(seed, count / 4) % 24u), first = start % 4, second = (first + 1 + (start / 4 % 3)) % 4;
            int third = Third(first, second, start / 12);
            return 1 + ((count % 4) switch { 1 => first, 2 => second, _ => third });
        }

        private static int Third(int first, int second, int pick)
        {
            for (int i = 0; ; i++)
            {
                if (i != first && i != second && pick-- <= 0)
                {
                    return i;
                }
            }
        }

        private void Speak(float dt, ref FacePose pose)
        {
            bool speaks = _talkLeft > 0f;
            _talkLeft = Math.Max(0f, _talkLeft - dt);
            _speech = Settle(_speech, speaks ? 1f : 0f, 1f - (float)Math.Exp(-dt * (speaks ? 40f : 14f)));
            if (_speech <= 0f)
            {
                return;
            }

            if (speaks)
            {
                _syllable = SyllableAt(_clock);
            }

            var shape = FaceExpressions.Talking(speaks ? TalkShape(_seed, _syllable) : 0);
            if (shape.Open <= 0f)
            {
                // A shut mouth between two sounds still shows half of the smile or the frown.
                (shape.Smile, shape.CornerL, shape.CornerR) = (pose.Smile * 0.5f, pose.CornerL * 0.5f, pose.CornerR * 0.5f);
            }

            float teeth = shape.Teeth;
            _mouth = FacePose.Lerp(_mouth, shape, 1f - (float)Math.Exp(-dt * 34f));
            _mouth.Teeth = teeth; // a bar of teeth is there or not
            float own = pose.Teeth;
            pose = pose.WithMouthOf(FacePose.Lerp(pose, _mouth, _speech));
            pose.Teeth = _speech > 0.5f ? teeth : own;
        }

        /// <summary>The number of the syllable at <paramref name="time"/>: seven to nine a second, uneven like speech.</summary>
        private static int SyllableAt(float time)
        {
            float beat = (time / SyllableSeconds) + (0.35f * (float)Math.Sin(time * 5.3f)) + 1f;
            return Math.Max(0, (int)beat);
        }

        private float GaspNow(float dt)
        {
            if (_gaspLeft <= 0f)
            {
                return 0f;
            }

            _gaspLeft = Math.Max(0f, _gaspLeft - dt);
            return AvatarGestures.HandsUp(1f - (_gaspLeft / _gaspSeconds)).Gasp;
        }

        private float Blink(float dt, bool still)
        {
            if (still)
            {
                _blinkAt = 1f;
                return 0f;
            }

            if (_blinkAt < 1f)
            {
                _blinkAt = Math.Min(1f, _blinkAt + (dt / (Mood == FaceMood.Tired ? TiredBlinkSeconds : BlinkSeconds)));
                if (_blinkAt >= 1f && _twice)
                {
                    _twice = false;
                    _blinkAt = 0f;
                }
            }
            else if ((_nextBlink -= dt) <= 0f)
            {
                _blinks++;
                _blinkAt = 0f;
                _twice = Hash(_seed, _blinks) % 5u == 0u;
                _nextBlink = EmoteCurves.BlinkGap(_seed, _blinks);
            }

            return _blinkAt < 1f ? Math.Min(1f, 1.25f * (float)Math.Sin(Math.Max(0.12f, _blinkAt) * Math.PI)) : 0f;
        }

        private static float Settle(float now, float wanted, float k)
        {
            now += (wanted - now) * k;
            return Math.Abs(wanted - now) < 0.0004f ? wanted : now;
        }

        private static float Clamp(float v, float least, float most) => v < least ? least : v > most ? most : v;

        private static uint Hash(int seed, int salt)
        {
            uint h = unchecked(((uint)seed * 2654435761u) ^ ((uint)salt * 40503u));
            h ^= h >> 15;
            h = unchecked(h * 2246822519u);
            return h ^ (h >> 13);
        }
    }
}
