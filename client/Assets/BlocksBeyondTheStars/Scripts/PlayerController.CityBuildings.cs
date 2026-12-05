// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The city buildings on foot (#4209, #4215): E at a city's mayor opens the game's feedback form — the one the feedback key
    /// opens — instead of a dialogue line (<see cref="MayorTalk"/>; when the form cannot open, E is the ordinary talk), and E at
    /// the tuning console of a garage opens the garage's screen (<see cref="TuningGarageUI"/>), where the mechanic fits a module
    /// to the parked ship. The server checks every fit itself.
    /// </summary>
    public sealed partial class PlayerController
    {
        /// <summary>#4215: the tuning console fact for the aimed block <paramref name="key"/> on the scene cell
        /// <paramref name="cell"/> — a console, the player within the server's reach of it (<see cref="TuningConsoleAim"/>).</summary>
        private void GatherAimedTuningConsoleFact(string key, Vector3Int cell)
        {
            var p = Game.PlayerPosition;
            TuningConsoleAim.Apply(_facts, key, p.x, p.y, p.z, cell.x, cell.y, cell.z, Game.Circumference);
        }

        /// <summary>#4215: E at the tuning console under the crosshair — the garage's screen, bound to that console.</summary>
        private void OpenAimedTuningConsole()
        {
            var cell = _aim.Cell;
            Menu?.OpenTuningGarage(cell.x, cell.y, cell.z);
        }

        /// <summary>#4209: E at a person: when E picked a city's mayor and the feedback form can open, it opens (with the mayor's
        /// line) and true comes back — no talk intent goes out. False for anybody else, or when the form cannot open: the caller
        /// sends the ordinary talk.</summary>
        private bool OpenMayorFeedback()
        {
            var npc = VendorReach.ById(Game.Npcs, Game.InteractNpcId);
            var feedback = Game.Views.Feedback;
            if (npc == null || feedback == null || !MayorTalk.OpensFeedback(npc.NameKey, feedback.CanLaunchInWorld))
            {
                return false;
            }

            return feedback.OpenForMayor();
        }
    }
}
