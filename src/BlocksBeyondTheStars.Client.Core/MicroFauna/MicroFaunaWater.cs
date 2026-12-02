// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The micro-fauna's rules for the water (#4149). Every water on every world used to hold the same five kinds; now the
    /// roster follows the world's habitat (<see cref="MicroFaunaRules.HabitatOf"/>), the zone of the cell (the surface, the
    /// open water, the bed — <see cref="FaunaColumns.ProbeWater{TColumn}"/>), whether it is a pond or a sea, and the light:
    /// by night, and in the dark of the deep or of a cave lake at any hour, the glowing kinds appear. Only water hosts
    /// them — not lava, oil, gas or Ressaw. Pure data and helpers.
    /// </summary>
    public static class MicroFaunaWater
    {
        /// <summary>The share of the new aquatic kinds a world hosts (the five kinds of the first hour are on every world).</summary>
        public const double HostedShare = 0.75;

        /// <summary>A swimmer this close to the player (blocks) turns away and speeds up — a school parts when the player
        /// swims into it. The scanner reaches further (5 blocks), so a fleeing fish can still be scanned.</summary>
        public const float FleeRadius = 3f;

        /// <summary>How much faster a fleeing swimmer is.</summary>
        public const float FleeSpeed = 2.2f;

        /// <summary>How the waters of a habitat are stocked.</summary>
        private enum Waters
        {
            None,
            Warm,   // reefs: tropical and ocean worlds
            Mild,   // temperate ponds and seas
            Marsh,  // swamps
            Cold,
            Exotic, // crystal, fungal and alien worlds: glowing life at any hour
            Harsh,  // the rare water of an ashen world
        }

        private static Waters WatersOf(MicroHabitat habitat) => habitat switch
        {
            MicroHabitat.Shore or MicroHabitat.Tropical => Waters.Warm,
            MicroHabitat.Temperate or MicroHabitat.Floral or MicroHabitat.Savanna or MicroHabitat.Barren or MicroHabitat.Arid => Waters.Mild,
            MicroHabitat.Swamp => Waters.Marsh,
            MicroHabitat.Cold => Waters.Cold,
            MicroHabitat.Crystal or MicroHabitat.Fungal or MicroHabitat.Alien => Waters.Exotic,
            MicroHabitat.Ember or MicroHabitat.Ashen => Waters.Harsh,
            _ => Waters.None, // a lifeless world's water is empty; a gas world has none
        };

        /// <summary>0 = nothing lives in this world's water, up to 1.2 = a reef. Scales the target population while the
        /// player is under water.</summary>
        public static float Richness(MicroHabitat habitat) => WatersOf(habitat) switch
        {
            Waters.Warm => habitat == MicroHabitat.Shore ? 1.2f : 1.1f,
            Waters.Marsh => 1.0f,
            Waters.Mild => habitat is MicroHabitat.Barren or MicroHabitat.Arid ? 0.5f : 0.9f,
            Waters.Exotic => 0.8f,
            Waters.Cold => 0.6f,
            Waters.Harsh => 0.3f,
            _ => 0f,
        };

        /// <summary>
        /// The weighted kinds for one water cell: a kind listed more often spawns more often. <paramref name="sea"/> and
        /// <paramref name="dark"/> are the probe's (<see cref="WaterSpot"/>); a cave lake is dark too. Places in
        /// <see cref="MicroFaunaKinds.All"/>; empty only where the water is empty.
        /// </summary>
        public static void Kinds(MicroHabitat habitat, WaterZone zone, bool sea, bool dark, bool night, List<int> into)
        {
            into.Clear();
            Waters waters = WatersOf(habitat);
            if (waters == Waters.None)
            {
                return;
            }

            switch (zone)
            {
                case WaterZone.Surface: Surface(into, waters, sea); break;
                case WaterZone.Bed: Bed(into, waters, sea); break;
                default: Open(into, waters, sea); break;
            }

            if (night || dark || waters == Waters.Exotic)
            {
                Glow(into, waters, zone, sea, dark);
            }

            if (into.Count == 0)
            {
                Add(into, "fish", 1); // never empty — a lone fish beats nothing
            }
        }

        private static void Add(List<int> into, string key, int weight)
        {
            int index = MicroFaunaKinds.Index(key);
            for (int k = 0; k < weight && index >= 0; k++)
            {
                into.Add(index);
            }
        }

        // The top cell: the strider runs on it (not on cold or harsh water), and the small fry keeps close under it.
        private static void Surface(List<int> into, Waters waters, bool sea)
        {
            if (waters is Waters.Cold)
            {
                Add(into, "fish", 1);
                Add(into, "krill", 1);
                return;
            }

            if (waters is not Waters.Harsh)
            {
                Add(into, "strider", sea ? 2 : 3);
            }

            Add(into, "fish", 2);
            if (!sea)
            {
                Add(into, "waterbeetle", 2);
                Add(into, "tadpole", waters is Waters.Marsh ? 3 : 1);
            }
        }

        private static void Open(List<int> into, Waters waters, bool sea)
        {
            switch (waters)
            {
                case Waters.Warm: WarmOpen(into, sea); break;
                case Waters.Marsh:
                    Add(into, "tadpole", 3);
                    Add(into, "waterbeetle", 2);
                    Add(into, "eel", 2);
                    Add(into, "fish", 2);
                    break;
                case Waters.Cold:
                    Add(into, "krill", sea ? 4 : 1);
                    Add(into, "fish", sea ? 2 : 1);
                    Add(into, "jellyfish", sea ? 1 : 0);
                    break;
                case Waters.Exotic:
                    Add(into, "fish", 2);
                    Add(into, "jellyfish", 2);
                    break;
                case Waters.Harsh:
                    Add(into, "fish", 1);
                    Add(into, "waterbeetle", 1);
                    break;
                default: MildOpen(into, sea); break;
            }
        }

        private static void WarmOpen(List<int> into, bool sea)
        {
            if (sea)
            {
                Add(into, "reeffish", 4);
                Add(into, "fish", 2);
                Add(into, "seahorse", 2);
                Add(into, "jellyfish", 2);
                Add(into, "puffer", 1);
                Add(into, "ray", 1);
                Add(into, "eel", 1);
            }
            else
            {
                Add(into, "fish", 3);
                Add(into, "reeffish", 1);
                Add(into, "tadpole", 2);
                Add(into, "waterbeetle", 1);
            }
        }

        private static void MildOpen(List<int> into, bool sea)
        {
            if (sea)
            {
                Add(into, "fish", 4);
                Add(into, "jellyfish", 1);
                Add(into, "eel", 1);
                Add(into, "ray", 1);
            }
            else
            {
                Add(into, "fish", 2);
                Add(into, "tadpole", 2);
                Add(into, "waterbeetle", 1);
            }
        }

        // The cell over the ground: the bed walkers, and a fish that noses along the floor.
        private static void Bed(List<int> into, Waters waters, bool sea)
        {
            Add(into, "fish", 1);
            switch (waters)
            {
                case Waters.Warm:
                    Add(into, "crab", 3);
                    Add(into, "starfish", 3);
                    Add(into, "shrimp", 2);
                    break;
                case Waters.Marsh:
                    Add(into, "shrimp", 2);
                    Add(into, "crab", 1);
                    Add(into, "tadpole", 1);
                    break;
                case Waters.Cold:
                    Add(into, "shrimp", 2);
                    Add(into, "starfish", 1);
                    break;
                case Waters.Exotic:
                    Add(into, "starfish", 2);
                    Add(into, "shrimp", 1);
                    break;
                case Waters.Harsh:
                    Add(into, "shrimp", 1);
                    break;
                default:
                    Add(into, "shrimp", 2);
                    Add(into, "crab", sea ? 2 : 1);
                    Add(into, "starfish", sea ? 1 : 0);
                    break;
            }
        }

        // By night, in the dark and on the exotic worlds: the plankton glitters, the glowing jellies rise, and where no
        // light reaches at all the lantern fish hunts. The strider's surface cell gets the plankton only.
        private static void Glow(List<int> into, Waters waters, WaterZone zone, bool sea, bool dark)
        {
            if (waters is Waters.Harsh)
            {
                return;
            }

            Add(into, "glowplankton", waters is Waters.Exotic ? 2 : 3);
            if (zone == WaterZone.Surface)
            {
                return;
            }

            if (sea || dark || waters is Waters.Exotic)
            {
                Add(into, "glowjelly", 2);
            }

            if (dark)
            {
                Add(into, "lanternfish", 3);
            }
        }
    }
}
