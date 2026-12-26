// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Who may attack this player under the rules the server sent — the one answer for the views on foot and in flight
    /// (#4668). A view plays an attack (a lunge, a bite, a laser bolt, its sound) only when the matching question says yes, so
    /// no machine, robber or animal ever looks like an attacker in a world where nothing can hurt the player. The server
    /// decides about damage by the same rules; this is only what the player sees and hears.
    /// <para>Before the first rules arrive, and with an older server that leaves a value empty, the answer is yes: a real
    /// attack that nobody sees would be worse than one shown a moment too long.</para>
    /// </summary>
    public static class HostileActivity
    {
        private const string Sandbox = "Creative"; // GameMode.Creative: the mode the menu calls Sandbox
        private const string Off = "Off";          // AlienActivity.Off

        /// <summary>Whether this player plays in Sandbox. The rules carry the mode of the receiving player, a per-player
        /// mode included.</summary>
        public static bool InSandbox(ServerRules? rules) => rules != null && rules.GameMode == Sandbox;

        /// <summary>Whether anything on foot may attack this player: neither they nor the world itself is in Sandbox. A player
        /// with a Survival mode of their own in a Sandbox world is not attacked on foot either — nothing attacks there.</summary>
        private static bool FootAttacks(ServerRules rules) => !InSandbox(rules) && rules.FootHostiles != Off;

        /// <summary>Whether the machines on foot may attack.</summary>
        public static bool MachinesAttack(ServerRules? rules) => rules == null || (FootAttacks(rules) && rules.PlanetEnemies != Off);

        /// <summary>Whether animals may attack: they follow the machines' switch.</summary>
        public static bool CreaturesAttack(ServerRules? rules) => MachinesAttack(rules);

        /// <summary>Whether robbers may attack.</summary>
        public static bool BanditsAttack(ServerRules? rules) => rules == null || (FootAttacks(rules) && rules.Bandits != Off);

        /// <summary>Whether a machine (or, with <paramref name="bandit"/>, a robber) the server calls hostile is a threat to
        /// this player: it turns to them, brings the tense music and plays its attack.</summary>
        public static bool Threatens(ServerRules? rules, bool hostile, bool bandit)
            => hostile && (bandit ? BanditsAttack(rules) : MachinesAttack(rules));

        /// <summary>Whether hostile ships may fire on this player's ship (#2712). The player's own mode alone decides: in space a
        /// Survival player is hunted in a Sandbox world too.</summary>
        public static bool ShipsAttack(ServerRules? rules) => !InSandbox(rules);
    }
}
