// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The living things around the player as the server sent them (#4320): the companions and a taming in progress, the
    /// planet's enemies and creatures with the server clock of their lists, the world effects waiting for the creature view,
    /// the NPCs with this player's standings and wish marks, and the "People you know" roster. Unity-free, so the rules run in
    /// the headless client tests (the <see cref="StoryClientState"/> precedent); GameBootstrap holds one instance per world
    /// session and forwards its members here under their old names. The render-clock stamps are computed by the rig (they
    /// need its world clock) and handed in; the pickers that measure from the player's position stay there.
    /// </summary>
    public sealed class EntityClientState
    {
        /// <summary>#1998: the most world effects that wait for the creature view (later ones are dropped).</summary>
        public const int WorldFxCap = 64;

        /// <summary>This player's tamed-creature roster, for the Companions menu tab.</summary>
        public CompanionList Companions { get; private set; } = new CompanionList();

        /// <summary>The live taming ritual, or null when no attempt is in progress.</summary>
        public TameProgress? TameState { get; private set; }

        /// <summary>Badge flag: a creature was tamed since the player last opened the Companions tab.</summary>
        public bool NewCompanionUnseen { get; private set; }

        public NetCombatEntity[] PlanetEnemies { get; private set; } = Array.Empty<NetCombatEntity>();

        /// <summary>#2670: the server clock of the tick <see cref="PlanetEnemies"/> belongs to (0 = an older server).</summary>
        public double PlanetEnemiesServerTime { get; private set; }

        /// <summary>#2670: that list's stamp on the render clock, taken once when the list arrived.</summary>
        public double PlanetEnemiesLocalTime { get; private set; }

        public NetCreature[] Creatures { get; private set; } = Array.Empty<NetCreature>();

        /// <summary>#2665: the server clock of the tick <see cref="Creatures"/> belongs to (0 = an older server).</summary>
        public double CreaturesServerTime { get; private set; }

        /// <summary>#2665: that list's stamp on the render clock, taken once when the list arrived.</summary>
        public double CreaturesLocalTime { get; private set; }

        /// <summary>#1998: world effects (thumps, stomps, breaches) waiting for the creature view to play them.</summary>
        public List<WorldFx> PendingWorldFx { get; } = new List<WorldFx>();

        public NetNpc[] Npcs { get; private set; } = Array.Empty<NetNpc>();

        /// <summary>Relationship stage per live NPC id (#1118, locale keys); absent = stranger.</summary>
        public Dictionary<int, string> NpcStandings { get; } = new Dictionary<int, string>();

        /// <summary>#2601: a personal wish per live NPC id — 1 = an offer ("!"), 2 = a held wish ready to hand over ("?").</summary>
        public Dictionary<int, byte> NpcWishMarks { get; } = new Dictionary<int, byte>();

        /// <summary>The "People you know" roster (#1118), friendliest first.</summary>
        public NetKnownNpc[] KnownNpcs { get; private set; } = Array.Empty<NetKnownNpc>();

        public void MarkCompanionsSeen() => NewCompanionUnseen = false;

        public void OnCompanions(CompanionList? m) => Companions = m ?? new CompanionList();

        /// <summary>A taming attempt's state; an ended (inactive) one closes the HUD prompt.</summary>
        public void OnTameProgress(TameProgress? m) => TameState = (m != null && m.Active) ? m : null;

        /// <summary>The ritual ended — the HUD prompt closes, whatever the outcome.</summary>
        public void OnTameEnded() => TameState = null;

        /// <summary>A creature was tamed: the Companions tab gets its badge.</summary>
        public void OnCompanionTamed() => NewCompanionUnseen = true;

        /// <summary>The planet's enemies, with the server tick they belong to and that tick on the render clock.</summary>
        public void OnPlanetEnemies(PlanetEnemyList m, Func<double, double> toLocal)
        {
            PlanetEnemies = m.Enemies;
            PlanetEnemiesServerTime = m.ServerTime;
            PlanetEnemiesLocalTime = toLocal(m.ServerTime); // #2670: one stamp per list
        }

        /// <summary>The creatures near the player, with the server tick they belong to and that tick on the render clock.</summary>
        public void OnCreatures(CreatureList m, Func<double, double> toLocal)
        {
            Creatures = m.Creatures;
            CreaturesServerTime = m.ServerTime;
            CreaturesLocalTime = toLocal(m.ServerTime); // #2665: one stamp per list
        }

        /// <summary>A world effect waits for the creature view — beyond <see cref="WorldFxCap"/> waiting, it is dropped.</summary>
        public void OnWorldFx(WorldFx m)
        {
            if (PendingWorldFx.Count < WorldFxCap)
            {
                PendingWorldFx.Add(m);
            }
        }

        public void OnNpcs(NpcList m) => Npcs = m.Npcs;

        /// <summary>This player's standings with the NPCs around, and (#2601) the wish markers riding on the same message:
        /// both replace the last ones; a held wish (2) wins over an offer (1) for the same NPC.</summary>
        public void OnNpcStandings(NpcStandingList m)
        {
            NpcStandings.Clear();
            for (int i = 0; i < m.NpcIds.Length && i < m.StageKeys.Length; i++)
            {
                NpcStandings[m.NpcIds[i]] = m.StageKeys[i];
            }

            NpcWishMarks.Clear();
            foreach (int id in m.WishNpcIds ?? Array.Empty<int>())
            {
                NpcWishMarks[id] = 1;
            }

            foreach (int id in m.WishReadyNpcIds ?? Array.Empty<int>())
            {
                NpcWishMarks[id] = 2;
            }
        }

        public void OnKnownNpcs(KnownNpcList m) => KnownNpcs = m.People ?? Array.Empty<NetKnownNpc>();

        /// <summary>A world change: the new world re-sends its own lists, but only those it HAS — a peaceful world sends no
        /// enemy list (issue #412 M5). The NPC ids (and their standings and wishes) are per world as well.</summary>
        public void ResetWorld()
        {
            PlanetEnemies = Array.Empty<NetCombatEntity>();
            Creatures = Array.Empty<NetCreature>();
            Npcs = Array.Empty<NetNpc>();
            NpcStandings.Clear(); // #1118: per-world NPC ids — the new world re-sends its own standings
            NpcWishMarks.Clear(); // #2601: same ids, same reason
        }
    }
}
