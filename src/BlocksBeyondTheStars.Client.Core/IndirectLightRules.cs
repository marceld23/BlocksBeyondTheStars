// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Unity-free numbers of the shade under the real-time indirect light (#4371; the light itself: #4361, ADR 0023).
    /// The traced light took the place of the block shader's two flat fills — the sky ambient by the baked skylight and
    /// the indoor fill — and alone it left shaded places far darker than they were: it counts how much sky a spot really
    /// sees (a wall half at most, a forest floor under closed crowns about a tenth), its sky is a little darker than
    /// the fill was, and the dark block textures bounce little of the sun. Calculated at noon against the classic
    /// picture: a wall in open shade 54 %, the foot of a cliff 32 %, a forest floor 23 %. With the two shares below:
    /// 82 %, 60 % and 50 %. The Unity side (<c>IndirectLight</c>, <c>AtmosphereProbe</c>) publishes and applies them.
    /// </summary>
    public static class IndirectLightRules
    {
        /// <summary>The share of the two flat fills that stays under the traced light. The fill follows the baked
        /// skylight, so a cave or a tunnel (fill ~0) stays as dark as it is.</summary>
        public const float ClassicFillShare = 0.3f;

        /// <summary>The share by day under the open sky: the shade is lighter there and shows more of the sky's hue. The
        /// sun's own share grew with it (<c>GameLook.SunShare</c>), so sun and shade stay equally far apart.</summary>
        public const float OpenDayFillShare = 0.45f;

        /// <summary>How far the open day's share counts, 0..1: nothing until the sun stands well above the horizon (at night
        /// and in the evening the shade stays deep), nothing where rooms are lit by a fill of their own
        /// (<paramref name="interiorFill"/>) and nothing underground.</summary>
        /// <param name="sunHeight">The sun's height by the clock: 1 at noon, 0 at sunrise and sunset.</param>
        /// <param name="interiorFill">The indoor fill the block shader adds, 0 in the open.</param>
        /// <param name="underground">1 under rock, 0 above ground.</param>
        public static float OpenDay(float sunHeight, float interiorFill, float underground)
        {
            float high = Clamp01((sunHeight - 0.25f) / 0.3f);
            return high * high * (3f - (2f * high)) * (1f - Clamp01(interiorFill)) * (1f - Clamp01(underground));
        }

        /// <summary>The share of the two flat fills that stays, by <see cref="OpenDay"/>.</summary>
        public static float FillShare(float openDay)
            => ClassicFillShare + ((OpenDayFillShare - ClassicFillShare) * Clamp01(openDay));

        /// <summary>How much of the mesher's edge shade the traced light is spared (0 = shaded in full, 1 = not at
        /// all). The traced light is already weaker in a corner; the full edge shade on top darkened corners twice.</summary>
        public const float EdgeShadeSpare = 0.5f;

        /// <summary>What the interior fill aboard a ship or a station still counts as light for the eye adaptation
        /// (1 = in full): with the traced light on only the share of the fill that is left, so a room without lamps
        /// nearby earns part of the dark boost.</summary>
        public static float InteriorFillShare(bool tracedLight) => tracedLight ? ClassicFillShare : 1f;

        /// <summary>How far the traced light in open shade takes the hue the shade has on the tiers without it (0 = keeps its own,
        /// 1 = all of it). What sunlit sand throws back is orange, so the shade of a plain had the colour of its sunlit side and
        /// the picture was one colour; its brightness and direction stay as traced. Under roofs, in caves, in corners and near
        /// melt the block shader leaves it alone. Less than half: the shade is the ground's own colour, darker and a little
        /// cooler. At two thirds, with the whole hue for the rays' sky and a veil of a third, golden sand turned to grey clay
        /// in the shade.</summary>
        public const float ShadeLean = 0.36f;

        /// <summary>The most the sky of the rays takes of the shade's hue (<see cref="ShadeHueShare"/>). That sky lights everything the
        /// sun does not reach, the lit ground too, and the lean above comes on top.</summary>
        public const float ShadeHueMost = 0.3f;

        /// <summary>How much of the shade's hue the sky of the rays takes, 0..<see cref="ShadeHueMost"/>, by how much day it is
        /// (<c>_Sc_LookDay.x</c>). The rays' sky is the haze's colour, orange in the evening and a warm grey over ice, while the
        /// open shade is lit by the cool sky above; at night that colour is a deep blue already and stays.</summary>
        public static float ShadeHueShare(float byDay)
        {
            float t = Clamp01(byDay / 0.35f);
            return ShadeHueMost * t * t * (3f - (2f * t));
        }

        /// <summary>The share of the baked light of crystals and glowing plants that stays at night under the traced light. They are
        /// small and few, and the rays spread what little they give: at the 35 % that is right for melt they lit no ground. The
        /// baked light does not say what it comes from, so on natural ground a white or a blue lamp keeps as much; built walls
        /// and snow stay at the share of melt.</summary>
        public const float NaturalNightShare = 0.72f;

        /// <summary>How much stronger melt shines into the rays than its face looks: the picture of melt has to stay below white
        /// to show its crust and its flow, while the light it throws on the walls around it does not.</summary>
        public const float MeltRayGain = 4f;

        /// <summary>The same for crystals and glowing plants after sunset and while the player is under rock. By day they shine as
        /// they look, because the sun outshines them, and on a world whose ground is crystal they always do: such worlds
        /// nearly burnt out.</summary>
        public const float NaturalRayGain = 2.5f;

        /// <summary>How far the day outshines crystals and glowing plants, 0..1: in full until the sun has set, however low it
        /// stands and also without air, as the block shader takes it for their baked light (<c>BbtsLampDay</c>).
        /// <see cref="OpenDay"/> is no measure of that, it ends long before the evening.</summary>
        /// <param name="byDay">The look's day (<c>_Sc_LookDay.x</c>).</param>
        /// <param name="sunHeight">The height of the direction to the sun (<c>_Sc_LookSunDir.y</c>).</param>
        /// <param name="outdoors">1 on a planet, 0 in a station and in the flight view (<c>_Sc_LookDay.y</c>).</param>
        /// <param name="underground">1 under rock, where no day comes, 0 above ground.</param>
        public static float GlowDay(float byDay, float sunHeight, float outdoors, float underground)
        {
            float up = Clamp01((sunHeight + 0.22f) / 0.24f);
            float day = System.Math.Max(Clamp01(byDay), up * up * (3f - (2f * up)));
            return day * Clamp01(outdoors) * (1f - Clamp01(underground));
        }

        /// <summary>The steps between night and day in which the crystals' gain follows: every step has Unity read the block
        /// materials for the rays again.</summary>
        public const int RayDaySteps = 8;

        /// <summary><see cref="GlowDay"/> as the crystals' gain follows it, in steps of 1 / <see cref="RayDaySteps"/>.</summary>
        public static float RayDay(float day) => (float)System.Math.Round(Clamp01(day) * RayDaySteps) / RayDaySteps;

        /// <summary>How much stronger a block's glow is to the rays than to the eye.</summary>
        /// <param name="melt">Lava.</param>
        /// <param name="natural">A crystal or a glowing plant. Lamps, screens and ores shine as they look.</param>
        /// <param name="day"><see cref="GlowDay"/>.</param>
        public static float RayGain(bool melt, bool natural, float day)
            => melt ? MeltRayGain : natural ? NaturalRayGain + ((1f - NaturalRayGain) * Clamp01(day)) : 1f;

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
