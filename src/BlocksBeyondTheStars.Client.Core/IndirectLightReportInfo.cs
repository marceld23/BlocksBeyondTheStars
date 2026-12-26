// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Threading;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What <see cref="IndirectLightGuard"/> knew when Unity's traced light failed (#4671). The crash reporter, which builds
    /// its report on whatever thread logged the exception, reads <see cref="Current"/> — an immutable snapshot, there only
    /// once the light failed since the game started.
    /// </summary>
    public sealed class IndirectLightReportInfo
    {
        /// <summary>The report key of the block of numbers.</summary>
        public const string Key = "indirectLight";

        private static IndirectLightReportInfo? s_current;

        /// <summary>Frames between the failing frame and the last one before it that used the light (1 = none skipped,
        /// -1 = it was the first one).</summary>
        public int IdleFrames { get; internal set; }

        /// <summary>The longest such gap since the light was built. Near Unity's 64 = the guard's limit is too high.</summary>
        public int LongestIdleFrames { get; internal set; }

        /// <summary>Frames since the light was built in which the gameplay camera began and drew nothing with it.</summary>
        public int BlindFrames { get; internal set; }

        /// <summary>Frames since the light was built (-1 = never by the guard). Small = a fresh one failed, so the cause is
        /// not that Unity lost track of an idle one.</summary>
        public int FramesSinceBuilt { get; internal set; }

        /// <summary>How often the light was built since the game started.</summary>
        public int Renewals { get; internal set; }

        /// <summary>Seconds since the world was entered (-1 = in no world).</summary>
        public int SecondsInSession { get; internal set; }

        /// <summary>Failures in this session, this one included.</summary>
        public int Failures { get; internal set; }

        /// <summary>The session goes on with the classic light.</summary>
        public bool GivenUp { get; internal set; }

        /// <summary>The last failure, or null. Safe to read from any thread.</summary>
        public static IndirectLightReportInfo? Current
        {
            get => Volatile.Read(ref s_current);
            set => Volatile.Write(ref s_current, value);
        }

        /// <summary>Adds the numbers to a report's <c>reportJson</c> under <see cref="Key"/>.</summary>
        public void WriteTo(IDictionary<string, object> reportJson)
            => reportJson[Key] = new Dictionary<string, object>
            {
                ["idleFrames"] = IdleFrames,
                ["longestIdleFrames"] = LongestIdleFrames,
                ["blindFrames"] = BlindFrames,
                ["framesSinceBuilt"] = FramesSinceBuilt,
                ["renewals"] = Renewals,
                ["secondsInSession"] = SecondsInSession,
                ["failures"] = Failures,
                ["givenUp"] = GivenUp,
            };

        /// <summary>One line for the player's log.</summary>
        public override string ToString()
            => $"idle={IdleFrames} longestIdle={LongestIdleFrames} blind={BlindFrames} sinceBuilt={FramesSinceBuilt} renewals={Renewals} "
               + $"inSession={SecondsInSession}s failures={Failures} givenUp={GivenUp}";
    }
}
