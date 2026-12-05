// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4147: the kind of place a world is for its micro-fauna — which small life it hosts and how much.</summary>
    public enum MicroHabitat
    {
        /// <summary>Nothing lives here: an airless body, or a world without flora and without creatures.</summary>
        None,
        Temperate,

        /// <summary>A temperate world with almost no flora (the rocky world): crawlers, no meadow insects.</summary>
        Barren,
        Floral,
        Tropical,
        Swamp,
        Savanna,

        /// <summary>An ocean world: the life of the beach, and crabs.</summary>
        Shore,
        Arid,
        Cold,
        Crystal,

        /// <summary>A hot ashen or lava world: the glowing kinds of the embers.</summary>
        Ember,

        /// <summary>A cool ashen world: sparse, no embers.</summary>
        Ashen,
        Fungal,
        Alien,

        /// <summary>A gas world: the drifters over the sea of gas (#2582).</summary>
        Gas,
    }

    /// <summary>
    /// The micro-fauna's rules for the land and the air (#4147, #4148): the habitat a planet type is, how rich it is and
    /// which kinds appear by day and by night, in the rain and in frost. Pure data and helpers — the client's
    /// <c>MicroFaunaView</c> reads them to decide what to spawn. The water has its own (<see cref="MicroFaunaWater"/>).
    /// <para>
    /// The habitat comes from the planet type's DATA, never from its key, so a new type joins by its data: the same inputs
    /// the creature hides use (<see cref="FaunaThemes.ThemeOf"/>: flora theme, base temperature, water abundance) — but
    /// not the <c>faunaTheme</c> override, which dresses animals and says nothing about the climate.
    /// </para>
    /// </summary>
    public static class MicroFaunaRules
    {
        /// <summary>An ashen world this warm or warmer is an <see cref="MicroHabitat.Ember"/> world.</summary>
        public const double EmberFromTemperature = 45.0;

        /// <summary>A temperate world with less flora than this is <see cref="MicroHabitat.Barren"/>.</summary>
        public const double BarrenBelowFloraDensity = 0.04;

        /// <summary>The local temperature (°C) under which it is frost: the fliers of a world that is not cold by nature
        /// stay down and the frost kinds come out. It follows the seasons, the night and the weather.</summary>
        public const float FrostBelowTemperature = 0f;

        /// <summary>The habitat of a planet type. An unknown type (null) is temperate, as the default roster was.</summary>
        public static MicroHabitat HabitatOf(PlanetType? planet)
        {
            if (planet == null)
            {
                return MicroHabitat.Temperate;
            }

            if (planet.SpaceSky || planet.Void || IsLifeless(planet))
            {
                return MicroHabitat.None;
            }

            if (planet.IsGasWorld)
            {
                return MicroHabitat.Gas;
            }

            string flora = planet.FloraTheme ?? string.Empty;
            double temperature = planet.BaseTemperature;
            if (flora is "tundra" or "alpine" || temperature <= -5.0)
            {
                return MicroHabitat.Cold;
            }

            bool ocean = planet.WaterAbundance is double water && water >= 0.9;
            switch (flora)
            {
                case "desert": return MicroHabitat.Arid;
                case "savanna": return MicroHabitat.Savanna;
                case "tropical": return ocean ? MicroHabitat.Shore : MicroHabitat.Tropical;
                case "swamp": return MicroHabitat.Swamp;
                case "fungal": return MicroHabitat.Fungal;
                case "crystal": return MicroHabitat.Crystal;
                case "ashen": return temperature >= EmberFromTemperature ? MicroHabitat.Ember : MicroHabitat.Ashen;
                case "alien": return MicroHabitat.Alien;
                case "floral": return MicroHabitat.Floral;
            }

            if (temperature >= 60.0)
            {
                return MicroHabitat.Ember; // lava worlds and other hot rock without a flora theme
            }

            if (ocean)
            {
                return MicroHabitat.Shore;
            }

            return planet.FloraDensity < BarrenBelowFloraDensity ? MicroHabitat.Barren : MicroHabitat.Temperate;
        }

        /// <summary>A world the data marks lifeless: no flora and no creatures (Mars, Venus, a toxic waste world). Its air
        /// and its water stay empty.</summary>
        private static bool IsLifeless(PlanetType planet)
            => planet.FloraDensity <= 0.0 && string.Equals(planet.CreatureAbundance, "none", StringComparison.OrdinalIgnoreCase);

        /// <summary>0 = no micro-fauna on the land, up to 1.3 = lush. Scales the target population.</summary>
        public static float Richness(MicroHabitat habitat) => habitat switch
        {
            MicroHabitat.Tropical or MicroHabitat.Floral => 1.3f,
            MicroHabitat.Swamp => 1.2f,
            MicroHabitat.Fungal => 1.1f,
            MicroHabitat.Temperate or MicroHabitat.Savanna => 1.0f,
            MicroHabitat.Alien => 0.9f,
            MicroHabitat.Shore => 0.7f,
            MicroHabitat.Crystal => 0.65f,
            MicroHabitat.Arid => 0.6f,
            MicroHabitat.Barren or MicroHabitat.Ember => 0.5f,
            MicroHabitat.Ashen => 0.45f,
            MicroHabitat.Cold or MicroHabitat.Gas => 0.4f, // #2582: a −120 °C toxic gale — a few drifters, not a meadow's worth
            _ => 0f,
        };

        /// <summary>The kind a habitat is known for (#2582, #4147): always hosted there, whatever the per-world subset
        /// rolled. Returns its place in <see cref="MicroFaunaKinds.All"/>, or -1 when the habitat has none.</summary>
        public static int SignatureKind(MicroHabitat habitat) => habitat switch
        {
            MicroHabitat.Gas => MicroFaunaKinds.Index("gasbag"),
            MicroHabitat.Crystal => MicroFaunaKinds.Index("prismwing"),
            MicroHabitat.Fungal => MicroFaunaKinds.Index("sporeling"),
            MicroHabitat.Cold => MicroFaunaKinds.Index("frostmite"),
            MicroHabitat.Shore => MicroFaunaKinds.Index("crab"),
            _ => -1,
        };

        /// <summary>#4148: the crawler on a cave's floor follows the world — a crystal beetle in a crystal world's cave, a
        /// sporeling in a fungal one — instead of the beetle everywhere. A place in <see cref="MicroFaunaKinds.All"/>.</summary>
        public static int CaveFloorKind(MicroHabitat habitat) => MicroFaunaKinds.Index(habitat switch
        {
            MicroHabitat.Crystal => "crystalbeetle",
            MicroHabitat.Fungal => "sporeling",
            MicroHabitat.Alien => "glimmerworm",
            MicroHabitat.Cold => "frostmite",
            MicroHabitat.Ember => "embersnail",
            _ => "beetle",
        });

        /// <summary>The weighted kinds under a roof (a cave, a tunnel): glow-worms on the ceiling, a pale cave moth in the
        /// passages and the habitat's floor crawler. Empty for <see cref="MicroHabitat.None"/>.</summary>
        public static void CaveKinds(MicroHabitat habitat, List<int> into)
        {
            into.Clear();
            if (habitat == MicroHabitat.None)
            {
                return;
            }

            int glowworm = MicroFaunaKinds.Index("glowworm"), cavemoth = MicroFaunaKinds.Index("cavemoth");
            for (int k = 0; k < 6; k++)
            {
                into.Add(glowworm);
            }

            into.Add(cavemoth);
            into.Add(cavemoth);
            int floor = CaveFloorKind(habitat);
            into.Add(floor);
            into.Add(floor);
        }

        /// <summary>
        /// The weighted kinds of the land and the air for a habitat right now: a kind listed more often spawns more often.
        /// <paramref name="wet"/> (rain, a storm) grounds most fliers and brings out worms, snails and frogs;
        /// <paramref name="freezing"/> (see <see cref="FrostBelowTemperature"/>) grounds them too and brings out the frost
        /// kinds on a world that is not cold by nature; <paramref name="season"/> (a <see cref="PlanetSeasons"/> name, or
        /// empty) adds a small accent. Places in <see cref="MicroFaunaKinds.All"/>. Empty only for
        /// <see cref="MicroHabitat.None"/>.
        /// <para>#4271: <paramref name="honeyKind"/> is the world's honey insect (<see cref="MicroFaunaHoney.KindIndex"/>):
        /// it takes every place of the bee — the same weights and the same place in the list — so nothing else moves. -1
        /// (or the bee itself) keeps the bee.</para>
        /// </summary>
        public static void SurfaceKinds(MicroHabitat habitat, bool night, bool wet, bool freezing, string? season, List<int> into,
            int honeyKind = -1)
        {
            into.Clear();
            if (habitat == MicroHabitat.None)
            {
                return;
            }

            var r = new Roster(into, night, wet, freezing, honeyKind);
            switch (habitat)
            {
                case MicroHabitat.Temperate: Temperate(r); break;
                case MicroHabitat.Barren: Barren(r); break;
                case MicroHabitat.Floral: Floral(r); break;
                case MicroHabitat.Tropical: Tropical(r); break;
                case MicroHabitat.Swamp: Swamp(r); break;
                case MicroHabitat.Savanna: Savanna(r); break;
                case MicroHabitat.Shore: Shore(r); break;
                case MicroHabitat.Arid: Arid(r); break;
                case MicroHabitat.Cold: Cold(r); break;
                case MicroHabitat.Crystal: Crystal(r); break;
                case MicroHabitat.Ember: Ember(r); break;
                case MicroHabitat.Ashen: Ashen(r); break;
                case MicroHabitat.Fungal: Fungal(r); break;
                case MicroHabitat.Alien: Alien(r); break;
                case MicroHabitat.Gas: Gas(r); break;
            }

            if (freezing && habitat is MicroHabitat.Temperate or MicroHabitat.Barren or MicroHabitat.Floral
                or MicroHabitat.Savanna or MicroHabitat.Shore or MicroHabitat.Swamp)
            {
                r.Add("snowflea", 2);
                r.Add("frostwing", 1);
            }

            if (!night && habitat is MicroHabitat.Temperate or MicroHabitat.Floral or MicroHabitat.Savanna)
            {
                SeasonAccent(r, season);
            }

            if (into.Count == 0)
            {
                r.Add("beetle", 1); // never empty — a lone beetle beats nothing
            }
        }

        /// <summary>One roster being filled, with the conditions its fliers depend on.</summary>
        private readonly struct Roster
        {
            private readonly List<int> _into;
            private readonly int _honeyKind;

            public Roster(List<int> into, bool night, bool wet, bool freezing, int honeyKind)
            {
                _into = into;
                Night = night;
                Wet = wet;
                Freezing = freezing;
                _honeyKind = honeyKind;
            }

            public bool Night { get; }

            public bool Wet { get; }

            public bool Freezing { get; }

            /// <summary>A kind that does not mind the weather.</summary>
            public void Add(string key, int weight)
            {
                int index = MicroFaunaKinds.Index(key);
                if (_honeyKind >= 0 && index == MicroFaunaHoney.BeeIndex)
                {
                    index = _honeyKind; // #4271: the world's honey insect in the bee's place
                }

                for (int k = 0; k < weight && index >= 0; k++)
                {
                    _into.Add(index);
                }
            }

            /// <summary>A flier: it thins out heavily in the rain and in frost.</summary>
            public void AddFly(string key, int weight)
                => Add(key, Wet || Freezing ? (weight >= 3 ? 1 : 0) : weight);

            /// <summary>A kind of the ground that hides in frost (the beetles and ants of a cold world on a mild day).</summary>
            public void AddMild(string key, int weight) => Add(key, Freezing ? 0 : weight);

            /// <summary>Worms, snails and frogs: out in the rain.</summary>
            public void AddWet(string key, int dry, int wet) => Add(key, Wet ? wet : dry);
        }

        private static void SeasonAccent(Roster r, string? season)
        {
            switch (season)
            {
                case PlanetSeasons.Spring:
                    r.AddFly("butterfly", 1);
                    r.AddFly("fluffseed", 2);
                    break;
                case PlanetSeasons.Summer:
                    r.Add("grasshopper", 1);
                    r.AddFly("bee", 1);
                    break;
                case PlanetSeasons.Autumn:
                    r.AddFly("fluffseed", 2);
                    r.Add("spider", 1);
                    break;
            }
        }

        private static void Temperate(Roster r)
        {
            if (r.Night)
            {
                r.AddFly("moth", 2);
                r.AddFly("firefly", 2);
                r.Add("wisp", 1); // the drifting light reads best after dark (#752)
                r.Add("beetle", 2);
                r.Add("spider", 1);
            }
            else
            {
                r.AddFly("butterfly", 3);
                r.AddFly("bee", 2);
                r.AddFly("fly", 2);
                r.AddFly("dragonfly", 1);
                r.AddFly("fluffseed", 2);
                r.Add("wisp", 1);
                r.Add("beetle", 2);
                r.Add("ant", 3);
                r.Add("ladybug", 2);
                r.Add("grasshopper", 2);
                r.Add("caterpillar", 1);
                r.Add("spider", 1);
            }

            r.AddWet("worm", 0, 3);
            r.AddWet("snail", 0, 2);
            r.AddWet("frog", 0, 2);
        }

        private static void Barren(Roster r)
        {
            r.Add("beetle", 2);
            r.Add("spider", 1);
            r.Add("wisp", 1);
            r.AddWet("worm", 0, 2);
            if (r.Night)
            {
                r.AddFly("moth", 1);
            }
            else
            {
                r.Add("ant", 2);
                r.AddFly("fly", 1);
            }
        }

        private static void Floral(Roster r)
        {
            if (r.Night)
            {
                r.AddFly("moth", 3);
                r.AddFly("firefly", 4);
                r.Add("wisp", 2);
                r.Add("beetle", 1);
                r.Add("spider", 1);
                r.Add("snail", 1);
            }
            else
            {
                r.AddFly("butterfly", 5);
                r.AddFly("bee", 4);
                r.AddFly("fluffseed", 3);
                r.AddFly("dragonfly", 1);
                r.Add("ladybug", 3);
                r.Add("grasshopper", 2);
                r.Add("caterpillar", 2);
                r.Add("ant", 2);
                r.Add("beetle", 1);
                r.Add("wisp", 1);
            }

            r.AddWet("worm", 0, 2);
            r.AddWet("snail", 0, 2);
        }

        private static void Tropical(Roster r)
        {
            if (r.Night)
            {
                r.AddFly("moth", 2);
                r.AddFly("firefly", 4);
                r.AddFly("gnat", 2);
                r.Add("wisp", 2);
                r.Add("sporedrifter", 3);
                r.Add("gasbag", 1);
                r.Add("beetle", 2);
                r.Add("spider", 1);
                r.Add("gecko", 1);
            }
            else
            {
                r.AddFly("butterfly", 4);
                r.AddFly("dragonfly", 2);
                r.AddFly("bee", 2);
                r.AddFly("fly", 2);
                r.AddFly("gnat", 2);
                r.Add("wisp", 1);
                r.Add("gasbag", 1);
                r.Add("beetle", 2);
                r.Add("ant", 3);
                r.Add("caterpillar", 2);
                r.Add("snail", 1);
                r.Add("spider", 1);
                r.Add("gecko", 2);
            }

            r.AddWet("worm", 1, 3);
            r.AddWet("snail", 0, 2);
            r.AddWet("frog", 2, 4);
        }

        private static void Swamp(Roster r)
        {
            if (r.Night)
            {
                r.AddFly("firefly", 4);
                r.AddFly("gnat", 3);
                r.AddFly("moth", 2);
                r.Add("wisp", 2);
                r.Add("sporedrifter", 3);
                r.Add("gasbag", 1);
                r.Add("beetle", 1);
                r.Add("spider", 1);
            }
            else
            {
                r.AddFly("dragonfly", 3);
                r.AddFly("gnat", 4);
                r.AddFly("butterfly", 2);
                r.AddFly("fly", 2);
                r.Add("wisp", 1);
                r.Add("gasbag", 1);
                r.Add("beetle", 2);
                r.Add("ant", 1);
                r.Add("caterpillar", 1);
                r.Add("spider", 1);
            }

            r.Add("frog", 4);
            r.Add("snail", 2);
            r.AddWet("worm", 2, 3);
        }

        private static void Savanna(Roster r)
        {
            if (r.Night)
            {
                r.AddFly("moth", 2);
                r.AddFly("firefly", 1);
                r.Add("wisp", 1);
                r.Add("spider", 1);
            }
            else
            {
                r.AddFly("butterfly", 2);
                r.AddFly("bee", 1);
                r.AddFly("fly", 2);
                r.AddFly("fluffseed", 2);
                r.Add("wisp", 1);
                r.Add("grasshopper", 4);
                r.Add("ant", 3);
                r.Add("ladybug", 1);
                r.Add("spider", 1);
            }

            r.Add("beetle", 2);
            r.Add("scarab", 2);
            r.AddWet("worm", 0, 3);
            r.AddWet("snail", 0, 2);
        }

        private static void Shore(Roster r)
        {
            r.Add("crab", 4);
            r.Add("beetle", 1);
            if (r.Night)
            {
                r.AddFly("moth", 2);
                r.AddFly("firefly", 2);
                r.Add("wisp", 2);
                r.Add("spider", 1);
            }
            else
            {
                r.AddFly("butterfly", 2);
                r.AddFly("dragonfly", 2);
                r.AddFly("fly", 2);
                r.Add("wisp", 1);
                r.Add("ant", 2);
                r.Add("gecko", 1);
            }

            r.AddWet("worm", 0, 2);
            r.AddWet("snail", 0, 2);
        }

        private static void Arid(Roster r)
        {
            r.Add("beetle", 2);
            r.Add("spider", 1);
            r.AddWet("worm", 0, 2);
            if (r.Night)
            {
                r.Add("sandscorpion", 3);
                r.Add("scarab", 2);
                r.Add("gecko", 1);
                r.AddFly("moth", 2);
            }
            else
            {
                r.AddFly("fly", 3);
                r.AddFly("sandskimmer", 3);
                r.Add("ashhopper", 2);
                r.Add("scarab", 3);
                r.Add("gecko", 2);
                r.Add("ant", 3);
            }
        }

        // Frost mites, snow fleas and frostwings do not mind the cold; the beetles, ants and the odd butterfly of an
        // alpine or boreal world come out only on a day above freezing.
        private static void Cold(Roster r)
        {
            if (r.Night)
            {
                r.Add("frostmite", 2);
                r.Add("snowflea", 2);
                r.Add("frostwing", 1);
                r.Add("wisp", 1);
                r.AddMild("beetle", 1);
                r.AddFly("moth", 1);
            }
            else
            {
                r.Add("frostmite", 3);
                r.Add("snowflea", 3);
                r.Add("frostwing", 2);
                r.AddMild("beetle", 2);
                r.AddMild("ant", 1);
                r.AddFly("fly", 1);
                r.AddFly("butterfly", 1);
            }
        }

        private static void Crystal(Roster r)
        {
            r.Add("crystalbeetle", 2);
            r.Add("shardhopper", 3);
            r.Add("beetle", 2);
            r.Add("spider", 1);
            if (r.Night)
            {
                r.AddFly("moth", 2);
            }
            else
            {
                r.AddFly("prismwing", 4);
                r.AddFly("fly", 2);
                r.Add("ant", 3);
            }
        }

        private static void Ember(Roster r)
        {
            r.Add("cinderfly", 3);
            r.Add("embersnail", 2);
            r.Add("beetle", 2);
            r.Add("spider", 1);
            if (r.Night)
            {
                r.Add("embermite", 4);
                r.AddFly("moth", 1);
            }
            else
            {
                r.Add("ashhopper", 3);
                r.Add("ant", 2);
                r.AddFly("fly", 2);
            }
        }

        private static void Ashen(Roster r)
        {
            r.Add("beetle", 2);
            r.Add("spider", 1);
            if (r.Night)
            {
                r.Add("wisp", 1);
                r.AddFly("moth", 1);
            }
            else
            {
                r.Add("ashhopper", 3);
                r.Add("ant", 1);
                r.AddFly("fly", 2);
            }
        }

        private static void Fungal(Roster r)
        {
            r.Add("snail", 2);
            r.AddWet("worm", 1, 3);
            if (r.Night)
            {
                r.Add("sporedrifter", 4);
                r.Add("glimmerworm", 3);
                r.Add("sporeling", 3);
                r.Add("gasbag", 1);
                r.Add("wisp", 2);
                r.Add("beetle", 1);
                r.AddFly("firefly", 2);
                r.AddFly("moth", 2);
            }
            else
            {
                r.Add("sporeling", 4);
                r.Add("glimmerworm", 2);
                r.Add("gasbag", 2);
                r.Add("wisp", 1);
                r.Add("beetle", 2);
                r.Add("ant", 2);
                r.Add("caterpillar", 1);
                r.AddFly("fly", 2);
            }
        }

        private static void Alien(Roster r)
        {
            r.Add("gasbag", 2);
            r.Add("spider", 2);
            if (r.Night)
            {
                r.Add("sporedrifter", 3);
                r.Add("glimmerworm", 4);
                r.Add("wisp", 3);
                r.Add("beetle", 1);
                r.AddFly("moth", 2);
            }
            else
            {
                r.Add("glimmerworm", 3);
                r.Add("wisp", 2);
                r.Add("beetle", 2);
                r.Add("ant", 1);
                r.AddFly("fly", 2);
            }
        }

        // #2582: the gas giant has its own roster instead of butterflies and bees in a −120 °C toxic gale — drifters that
        // suit a sea of cold gas (the gas-bag is its signature) and the cold crawler, which only finds a floor on the
        // decks and islands (#2581). Rain and frost make no difference: drifters ignore them and the frost mite is no flier.
        private static void Gas(Roster r)
        {
            if (r.Night)
            {
                r.Add("gasbag", 2);
                r.Add("sporedrifter", 3);
                r.Add("wisp", 2);
                r.Add("frostmite", 1);
            }
            else
            {
                r.Add("gasbag", 4);
                r.Add("wisp", 1);
                r.Add("frostmite", 2);
            }
        }
    }
}
