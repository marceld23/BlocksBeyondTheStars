// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How much a graphics preset draws of the parts that are measured against each other (#4885), as one table: a number that a
    /// measurement moves is moved here and nowhere else. The preset is the index of <see cref="QualityCalibration"/> (Potato 0 ·
    /// Low 1 · Medium 2 · High 3). Whether a device may have a part at all (the browser, a phone) stays with the caller.
    /// </summary>
    public static class GraphicsTierRules
    {
        // The columns of every row: Potato, Low, Medium, High.
        private static readonly int[] Msaa = { 1, 1, 1, 4 };
        private static readonly int[] MsaaNoSmaa = { 1, 1, 2, 4 };
        private static readonly float[] Shadow = { 0f, 40f, 50f, 90f };
        private static readonly float[] Crowns = { 0f, 0f, 18f, 48f };
        private static readonly float[] CrownCast = { 0f, 0f, 12f, 28f };
        private static readonly float[] TuftEnd = { 0f, 0f, 40f, 0f };
        private static readonly float[] Tufts = { 0f, 0f, 5000f, 0f };
        private static readonly float[] Halos = { 0f, 0f, 2.5f, 8f };

        /// <summary>How far the sun's shadows reach on High on a desktop computer, in metres; its four cascades are cut for it.</summary>
        public const float DesktopHighShadowReach = 150f;

        /// <summary>Samples per pixel of the edge smoothing in the drawing itself. Medium's edges are smoothed by the pass after it
        /// (SMAA); a player who switches that off gets two samples, so the edges are never left without any smoothing.</summary>
        public static int MsaaSamples(int preset, bool smaa) => At(smaa ? Msaa : MsaaNoSmaa, preset);

        /// <summary>Whether SMAA is the only smoothing a preset has, because it draws fewer samples on its account. Then every camera that
        /// draws to the screen needs SMAA, also one that takes nothing else of the preset's look: SMAA belongs to the camera, the
        /// samples to all of them.</summary>
        public static bool SmaaReplacesSamples(int preset, bool smaa)
            => smaa && MsaaSamples(preset, smaa: true) < MsaaSamples(preset, smaa: false);

        /// <summary>How far from the eye the sun's shadows reach, in metres (0 = none).</summary>
        /// <param name="preset">The preset's index.</param>
        /// <param name="desktop">A desktop computer: High reaches further there.</param>
        public static float ShadowReach(int preset, bool desktop)
            => desktop && preset >= QualityCalibration.High ? DesktopHighShadowReach : At(Shadow, preset);

        /// <summary>Whether the background goes soft behind what the player looks at. The blur behind an open menu is another matter:
        /// every preset that has it keeps it.</summary>
        public static bool FocusBlur(int preset) => preset >= QualityCalibration.High;

        /// <summary>Whether the far haze gets its blur pass. The softer far textures (<see cref="DistanceSoftLook.TextureFade"/>) need
        /// no pass and stay on every preset.</summary>
        public static bool SoftDistanceBlur(int preset) => preset >= QualityCalibration.High;

        /// <summary>How far from the eye the near crowns are drawn as clusters of small cubes, in metres (0 = none). On Medium the tufts
        /// begin where they end (<see cref="TuftReach"/>), so the two rows are moved together with the tufts' budget.</summary>
        public static float CrownRange(int preset) => At(Crowns, preset);

        /// <summary>How far from the eye the near crowns cast the shadow of their own shape, in metres; beyond it the closed crown
        /// casts.</summary>
        public static float CrownShadowReach(int preset) => At(CrownCast, preset);

        /// <summary>Where the last leaf tufts behind the near crowns end, in metres (0 = no tufts).</summary>
        public static float TuftReach(int preset) => At(TuftEnd, preset);

        /// <summary>How many leaf tufts a frame may draw before their reach shrinks.</summary>
        public static float TuftBudget(int preset) => At(Tufts, preset);

        /// <summary>How much picture all glow cards around the eye may cover together, in screens.</summary>
        public static float HaloScreens(int preset) => At(Halos, preset);

        private static T At<T>(T[] row, int preset) => row[System.Math.Max(0, System.Math.Min(row.Length - 1, preset))];
    }
}
