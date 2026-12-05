// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The city services under the crosshair (#4194–#4198) — what E does at one of the supermarket hall's machines, decided from
    /// the aimed block's definition alone (Unity-free, tested headless): a block with a <see cref="BlockDefinition.TradeTheme"/>
    /// opens its trade screen (that theme's counter), the arcade machine plays its game (<see cref="ArcadeMachines"/>), the parcel station opens the
    /// player's own locker (<see cref="ParcelLockers"/>).
    /// </summary>
    public static class CityMachineAim
    {
        /// <summary>What E does at the aimed block <paramref name="def"/>: <see cref="InteractKind.TradeMachine"/>,
        /// <see cref="InteractKind.ArcadeMachine"/>, <see cref="InteractKind.ParcelStation"/> — or <see cref="InteractKind.None"/>
        /// for any other block (or none).</summary>
        public static InteractKind KindOf(BlockDefinition? def)
            => def == null ? InteractKind.None
                : !string.IsNullOrEmpty(def.TradeTheme) ? InteractKind.TradeMachine
                : def.Key == ArcadeMachines.BlockKey ? InteractKind.ArcadeMachine
                : def.Key == ParcelLockers.BlockKey ? InteractKind.ParcelStation
                : InteractKind.None;

        /// <summary>Sets the three machine facts of <paramref name="facts"/> for the aimed block <paramref name="def"/>. An arcade
        /// machine counts only while it holds a game (<paramref name="arcadeGame"/> not empty — a broken catalogue holds none).</summary>
        public static void Apply(InteractFacts facts, BlockDefinition? def, string? arcadeGame)
        {
            var kind = KindOf(def);
            facts.TradeMachine = kind == InteractKind.TradeMachine;
            facts.ArcadeMachine = kind == InteractKind.ArcadeMachine && !string.IsNullOrEmpty(arcadeGame);
            facts.ParcelStation = kind == InteractKind.ParcelStation;
        }

        /// <summary>The game the arcade machine on the scene cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>)
        /// holds, from the client's catalogue keys IN CATALOGUE ORDER — the shared rule
        /// (<see cref="ArcadeMachines.GameForSceneCell"/>) over the games a data cube can hold
        /// (<see cref="Minigames.MinigameRegistry.CubeGames"/>, the first 21). A later game is handed out another way (the Start
        /// Sequence by its incident, #4154); a machine never gives it away.</summary>
        public static string ArcadeGame(int x, int y, int z, int circumference, IReadOnlyList<string> catalogueKeys)
        {
            int n = Minigames.MinigameRegistry.CubeGames(catalogueKeys.Count);
            var cubeGames = new List<string>(n);
            for (int i = 0; i < n; i++)
            {
                cubeGames.Add(catalogueKeys[i]);
            }

            return ArcadeMachines.GameForSceneCell(x, y, z, circumference, cubeGames);
        }
    }
}
