// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The city services on foot (#4194–#4198): E at a machine of a city's supermarket hall. What the aimed block is decides it
    /// (<see cref="CityMachineAim"/>): a trade machine opens the trade screen bound to the machine (<see cref="VendorTradeUI"/>
    /// in machine mode — its theme's counter only, bought and sold for credits), the arcade machine plays the one game its cell holds in the Arcade
    /// (<see cref="ArcadeUI"/>, the cube games' host — keyboard, pad and touch alike), the parcel station opens the player's own
    /// locker on the crate screen (<see cref="CrateUi"/>, addressed by <see cref="ParcelLockers.IdForSceneCell"/>). The server
    /// checks every trade, star and locker move itself.
    /// </summary>
    public sealed partial class PlayerController
    {
        /// <summary>The machine facts of the aimed block <paramref name="key"/> on <paramref name="cell"/>, and the game an aimed
        /// arcade machine holds (<see cref="GameBootstrap.AimedArcadeGame"/>, the HUD's prompt names it).</summary>
        private void GatherAimedCityMachineFacts(string key, Vector3Int cell)
        {
            var def = string.IsNullOrEmpty(key) ? null : Game.Content?.GetBlock(key);
            string game = CityMachineAim.KindOf(def) == InteractKind.ArcadeMachine ? ArcadeMachineGame(cell) : string.Empty;
            CityMachineAim.Apply(_facts, def, game);
            Game.AimedArcadeGame = game;
        }

        // The last arcade machine looked at and its game — the crosshair rests on one cell for many frames.
        private Vector3Int _arcadeCell = new Vector3Int(int.MinValue, 0, 0);
        private string _arcadeCellGame = string.Empty;

        /// <summary>The game the arcade machine on the scene cell <paramref name="cell"/> holds ("" without a catalogue).</summary>
        private string ArcadeMachineGame(Vector3Int cell)
        {
            if (cell == _arcadeCell)
            {
                return _arcadeCellGame;
            }

            var catalog = MinigameCatalog.Load();
            if (catalog == null || catalog.Broken)
            {
                return string.Empty;
            }

            var keys = new System.Collections.Generic.List<string>(catalog.Games.Count);
            foreach (var e in catalog.Games)
            {
                keys.Add(e.key);
            }

            _arcadeCell = cell;
            _arcadeCellGame = CityMachineAim.ArcadeGame(cell.x, cell.y, cell.z, Game.Circumference, keys);
            return _arcadeCellGame;
        }

        /// <summary>E at a city machine: the screen of the machine under the crosshair.</summary>
        private void UseAimedCityMachine(InteractKind kind)
        {
            var cell = _aim.Cell;
            switch (kind)
            {
                case InteractKind.TradeMachine:
                    if (Game.Content?.GetBlock(_aim.BlockKey) is { } def && !string.IsNullOrEmpty(def.TradeTheme))
                    {
                        Menu?.OpenTradeMachine(cell.x, cell.y, cell.z, def.NameKey, def.TradeTheme);
                    }

                    break;
                case InteractKind.ArcadeMachine:
                    string game = ArcadeMachineGame(cell);
                    if (game.Length > 0)
                    {
                        Menu?.OpenArcadeMachine(game);
                    }

                    break;
                case InteractKind.ParcelStation:
                    Game?.Context.Panel<CrateUi>()?.Open(ParcelLockers.IdForSceneCell(cell.x, cell.y, cell.z, Game.Circumference), System.Array.Empty<string>());
                    break;
            }
        }
    }
}
