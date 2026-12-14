// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>The status toast's lifetime rules (#1860), pure so the headless tests can pin them: how long a
    /// message holds before it fades, how the fade runs, and when it counts as gone. A long message holds longer, so it
    /// can be read (#4386). So do warnings; they are recognised by the resolved text's opening ("Warning:" / "Warnung:" /
    /// "Life support lost" …) because the HUD only ever sees the localized line, never its key.</summary>
    public static class HudToastPolicy
    {
        public const float HoldNormalSeconds = 8f;
        public const float HoldWarningSeconds = 15f;

        /// <summary>The longest hold: a message with more to read has the chat history as its second copy.</summary>
        public const float HoldMaxSeconds = 20f;

        /// <summary>#4386: the reading time of a message — a moment to notice it, then a child's reading speed.</summary>
        public const float NoticeSeconds = 2f, CharactersPerSecond = 13f;

        public const float FadeSeconds = 0.5f;

        /// <summary>Openings of the localized warning lines (EN + DE) — ui.base.air_lost, ui.station.air_lost,
        /// ui.base.air_left and the server's located leak lines. Ordinal, case-sensitive: these are our own strings.</summary>
        private static readonly string[] WarningPrefixes =
        {
            "Warning", "Warnung", "⚠", "Life support lost", "Lebenserhaltung verloren",
        };

        public static bool IsWarning(string? message)
        {
            if (message is null || message.Length == 0)
            {
                return false;
            }

            string trimmed = message.TrimStart();
            for (int i = 0; i < WarningPrefixes.Length; i++)
            {
                if (trimmed.StartsWith(WarningPrefixes[i], System.StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Seconds the toast stays fully visible before the fade-out starts: the reading time, at least the plain
        /// hold (a warning's is longer) and at most <see cref="HoldMaxSeconds"/>.</summary>
        public static float HoldSeconds(string? message)
        {
            float least = IsWarning(message) ? HoldWarningSeconds : HoldNormalSeconds;
            float reading = NoticeSeconds + (ReadingLength(message) / CharactersPerSecond);
            return System.Math.Min(HoldMaxSeconds, System.Math.Max(least, reading));
        }

        /// <summary>How much there is to read, in letters: a Chinese, Japanese or Korean character carries about two.</summary>
        private static int ReadingLength(string? message)
        {
            int length = 0;
            foreach (char c in message ?? string.Empty)
            {
                length += c >= '\u2E80' && c <= '\uFFEF' && !char.IsSurrogate(c) ? 2 : 1;
            }

            return length;
        }

        /// <summary>Alpha at <paramref name="age"/> seconds: 1 through the hold, then a linear fade to 0.</summary>
        public static float Alpha(float age, float hold)
        {
            if (age <= hold)
            {
                return 1f;
            }

            float a = 1f - ((age - hold) / FadeSeconds);
            return a < 0f ? 0f : a > 1f ? 1f : a;
        }

        /// <summary>True once the hold and the fade have both run out.</summary>
        public static bool Expired(float age, float hold) => age >= hold + FadeSeconds;
    }
}
