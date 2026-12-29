// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>What the head does with a face.</summary>
    public enum HeadMove : byte
    {
        None,

        /// <summary>The figure's own nod.</summary>
        Nod,

        /// <summary>A small one, of somebody who listens.</summary>
        SmallNod,

        /// <summary>A slow shake: a friendly no.</summary>
        SlowShake,
    }

    /// <summary>One step of a reaction: a face for a time, a tilt of the head and a movement at its start.</summary>
    public readonly struct PersonBeat
    {
        public PersonBeat(PersonFace face, float seconds, HeadMove move = HeadMove.None, bool tilts = false)
        {
            Face = face;
            Seconds = seconds;
            Move = move;
            Tilts = tilts;
        }

        public PersonFace Face { get; }

        /// <summary>0 = there is no such step.</summary>
        public float Seconds { get; }

        public HeadMove Move { get; }

        public bool Tilts { get; }
    }

    /// <summary>What counts more when two things happen at once; the higher one stays.</summary>
    public enum ReactionRank : byte
    {
        None,
        Conversation,
        Reaction,
        Startle,
    }

    /// <summary>A reaction of one or two steps.</summary>
    public readonly struct PersonReaction
    {
        public PersonReaction(ReactionRank rank, PersonBeat first, PersonBeat then = default, bool atOnce = false)
        {
            Rank = rank;
            First = first;
            Then = then;
            AtOnce = atOnce;
        }

        public ReactionRank Rank { get; }

        public PersonBeat First { get; }

        public PersonBeat Then { get; }

        /// <summary>To the player who talks to it: never put off for the others' sake.</summary>
        public bool AtOnce { get; }
    }

    /// <summary>How a line ends, the same in every language of the game.</summary>
    public enum LineTone : byte
    {
        Plain,
        Lively,
        Question,
        Dots,
    }

    /// <summary>
    /// Which face goes with what happens to somebody (#4781). In this order: the kind and the gesture the server sends, the mark of a
    /// line (<see cref="LineFaces"/>), its punctuation. No word lists: punctuation reads the same in all languages. Startled people
    /// are surprised and then a little annoyed, never afraid, and nobody ever cries.
    /// </summary>
    public static class NpcReactionRules
    {
        public const float GreetingSeconds = 2.5f, JoySeconds = 1.6f, StartleSeconds = 1.6f, FrownSeconds = 0.8f, ShakeSeconds = 1.2f;

        /// <summary>The head shows a question for this long at most: then it is up to the player.</summary>
        private const float LongestLine = 4f;

        private static readonly char[] Closers = "\"'»«”“’‘)]}」』》〉*_ \t\r\n".ToCharArray();

        private static readonly PersonFace Smiling = new PersonFace(FaceMood.Smile);

        /// <summary>A smile with raised brows: hello.</summary>
        private static readonly PersonFace Hello = new PersonFace(FaceMood.Smile, 1f, FaceMood.Surprised);

        /// <summary>The tone of a line, from its end.</summary>
        public static LineTone ToneOf(string? text)
        {
            string said = (text ?? string.Empty).TrimEnd(Closers);
            if (said.Length == 0)
            {
                return LineTone.Plain;
            }

            char last = said[said.Length - 1], before = said.Length > 1 ? said[said.Length - 2] : ' ';
            if (last == '?' || last == '？' || ((last == '!' || last == '！') && (before == '?' || before == '？')))
            {
                return LineTone.Question;
            }

            if (last == '…' || last == '⋯' || (last == '.' && before == '.') || (last == '。' && before == '。'))
            {
                return LineTone.Dots;
            }

            return said.IndexOf('!') >= 0 || said.IndexOf('！') >= 0 ? LineTone.Lively : LineTone.Plain;
        }

        /// <summary>How long a line is spoken without a voice: as long as somebody reads it.</summary>
        public static float SpokenSeconds(string? text, float longest = LongestLine)
        {
            float seconds = 0.045f * (text?.Length ?? 0);
            return seconds < 1.2f ? 1.2f : seconds > longest ? longest : seconds;
        }

        /// <summary>The face of a new bubble.</summary>
        public static PersonReaction Greeting(byte kind, byte gesture, string? text, byte mark, bool child)
        {
            if (gesture == NpcGestures.HandsUp)
            {
                return Startled(child);
            }

            switch (kind)
            {
                case NpcGreetingKinds.Alert:
                    return Startled(child);
                case NpcGreetingKinds.Welcome:
                case NpcGreetingKinds.Cheer:
                    return new PersonReaction(ReactionRank.Reaction, new PersonBeat(new PersonFace(FaceMood.Joy), JoySeconds), new PersonBeat(Smiling, 2f));
                case NpcGreetingKinds.Chatter:
                    return new PersonReaction(ReactionRank.Conversation, Line(text, mark, nods: false));
                case NpcGreetingKinds.Addressed when mark != LineFaces.None:
                    return new PersonReaction(ReactionRank.Reaction, Line(text, mark, nods: false), atOnce: true);
                default:
                    var then = ToneOf(text) == LineTone.Question ? Line(text, mark, nods: false) : default;
                    return new PersonReaction(ReactionRank.Reaction, new PersonBeat(Hello, GreetingSeconds), then, atOnce: kind == NpcGreetingKinds.Addressed);
            }
        }

        /// <summary>The face of a gesture that comes without a line; <see cref="ReactionRank.None"/> = none of its own.</summary>
        public static PersonReaction Gesture(byte gesture, bool child) => gesture switch
        {
            NpcGestures.HandsUp => Startled(child),
            NpcGestures.LookUp => new PersonReaction(ReactionRank.Reaction, new PersonBeat(new PersonFace(FaceMood.Surprised), 1.2f), new PersonBeat(Smiling, 3f)),
            NpcGestures.Wave => new PersonReaction(ReactionRank.Reaction, new PersonBeat(Hello, GreetingSeconds)),
            NpcGestures.Cheer => new PersonReaction(ReactionRank.Reaction, new PersonBeat(new PersonFace(FaceMood.Joy), JoySeconds), new PersonBeat(Smiling, 1f)),
            NpcGestures.Dance => new PersonReaction(ReactionRank.Reaction, new PersonBeat(new PersonFace(FaceMood.Joy), 3.2f)),
            NpcGestures.Clap or NpcGestures.Bow => new PersonReaction(ReactionRank.Reaction, new PersonBeat(Smiling, 1.8f)),
            _ => default,
        };

        /// <summary>One nods to another in passing.</summary>
        public static PersonReaction PassingNod
            => new PersonReaction(ReactionRank.Conversation, new PersonBeat(new PersonFace(FaceMood.Smile, PersonFace.Soft), 1f));

        /// <summary>A shot nearby: wide eyes, then a short frown; a child laughs about it. Never fear.</summary>
        public static PersonReaction Startled(bool child)
            => new PersonReaction(ReactionRank.Startle, new PersonBeat(new PersonFace(FaceMood.Surprised), StartleSeconds),
                child ? new PersonBeat(Smiling, 1.2f) : new PersonBeat(new PersonFace(FaceMood.Annoyed, PersonFace.Soft), FrownSeconds));

        /// <summary>The vendor cannot take the trade: sorry, no.</summary>
        public static PersonReaction TradeRefused
            => new PersonReaction(ReactionRank.Reaction, new PersonBeat(new PersonFace(FaceMood.Worried, PersonFace.Soft), 1.5f, HeadMove.SlowShake), atOnce: true);

        /// <summary>The trade is done; the nod is the thanks' own.</summary>
        public static PersonReaction TradeDone => new PersonReaction(ReactionRank.Reaction, new PersonBeat(Smiling, 1.5f), atOnce: true);

        /// <summary>
        /// A line of the dialogue window: the answer, then the next thing said after an empty line. The first one gets a nod, a tilt or
        /// a shake, the second one only a face and a tilt. The <paramref name="opening"/> line is a hello.
        /// </summary>
        public static PersonReaction Dialogue(string? text, byte mark, bool opening)
        {
            string answer = text ?? string.Empty, next = string.Empty;
            int gap = answer.IndexOf("\n\n", System.StringComparison.Ordinal);
            if (gap >= 0)
            {
                next = answer.Substring(gap + 2);
                answer = answer.Substring(0, gap);
            }

            if (opening && mark == LineFaces.None)
            {
                bool asks = ToneOf(text) == LineTone.Question;
                return new PersonReaction(ReactionRank.Reaction, new PersonBeat(Hello, GreetingSeconds), asks ? Line(text, 0, nods: false) : default, atOnce: true);
            }

            var first = Line(answer, mark, nods: !opening);
            var then = next.Length > 0 && ToneOf(next) == LineTone.Question ? Line(next, 0, nods: false) : default;
            return new PersonReaction(ReactionRank.Reaction, first, then, atOnce: true);
        }

        /// <summary>The face of one line: its mark, or its punctuation.</summary>
        public static PersonBeat Line(string? text, byte mark, bool nods)
        {
            float seconds = SpokenSeconds(text);
            var nod = nods ? HeadMove.Nod : HeadMove.None;
            switch (mark)
            {
                case LineFaces.None:
                    break;
                case LineFaces.No:
                    return new PersonBeat(default, seconds, HeadMove.SlowShake);
                case LineFaces.Sorry:
                    return new PersonBeat(new PersonFace(FaceMood.Worried, PersonFace.Soft), seconds, HeadMove.SlowShake);
                case (byte)FaceMood.Curious:
                    return new PersonBeat(new PersonFace(FaceMood.Curious), seconds, tilts: true);
                case (byte)FaceMood.Smile:
                case (byte)FaceMood.Joy:
                    return new PersonBeat(new PersonFace((FaceMood)mark), seconds, nod);
                default:
                    return mark < (byte)FaceMood.Asleep ? new PersonBeat(new PersonFace((FaceMood)mark), seconds) : new PersonBeat(default, seconds, nod);
            }

            return ToneOf(text) switch
            {
                LineTone.Question => new PersonBeat(new PersonFace(FaceMood.Curious), seconds, tilts: true),
                LineTone.Dots => new PersonBeat(new PersonFace(FaceMood.Thinking), seconds),
                LineTone.Lively => new PersonBeat(Smiling, seconds, nod),
                _ => new PersonBeat(default, seconds, nod),
            };
        }
    }

    /// <summary>The face a player's figure makes with an emote (#4781). The face at rest stays the player's own.</summary>
    public static class EmoteMoods
    {
        /// <summary>The mood and how long it stays; 0 seconds = the face does not change.</summary>
        public static (FaceMood Mood, float Seconds) For(byte emote) => emote switch
        {
            PlayerEmotes.Wave => (FaceMood.Smile, 1.8f),
            PlayerEmotes.Cheer => (FaceMood.Joy, 1.8f),
            PlayerEmotes.Dance => (FaceMood.Joy, EmoteCurves.DanceSeconds + 0.4f),
            _ => (FaceMood.Neutral, 0f),
        };
    }
}
