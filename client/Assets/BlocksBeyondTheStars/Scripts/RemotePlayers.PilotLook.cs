// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the pilot in another player's open cockpit looks like (#4785): that player's face, paintings, colours and gear
    /// as they arrived here, and the switch that keeps the standing figure out of the picture while the ship lands or lifts off
    /// with its pilot in the seat (<see cref="OpenCockpitPilot"/>).</summary>
    public sealed partial class RemotePlayers
    {
        internal string PilotFace(string playerId)
            => playerId != null && _faces.TryGetValue(playerId, out var face) ? face : null;

        internal string PilotPaint(string playerId, int part)
            => playerId != null && _bodyPaints.TryGetValue(playerId, out var paints) && part < paints.Length ? paints[part] : null;

        /// <summary>The gear that player wore when last seen on foot here; 0 for somebody never met.</summary>
        internal int PilotGear(string playerId)
            => playerId != null && _remotes.TryGetValue(playerId, out var r) && r.Gear > 0 ? r.Gear : 0;

        /// <summary>The name of a player seen here, or null.</summary>
        internal string NameOf(string playerId)
            => playerId != null && _remotes.TryGetValue(playerId, out var r) ? r.Name : null;

        internal bool TryPilotColours(string playerId, out int skin, out int torso, out int arms, out int legs)
        {
            skin = torso = arms = legs = 0;
            if (playerId == null || !_remotes.TryGetValue(playerId, out var r))
            {
                return false;
            }

            skin = r.Skin;
            torso = r.Torso;
            arms = r.Arms;
            legs = r.Legs;
            return true;
        }

        /// <summary>Keeps the standing figure hidden while its player sits in a flying ship. Called again each frame of the flight: a
        /// presence that comes in meanwhile shows it again.</summary>
        internal void SetAtTheHelm(string playerId, bool atTheHelm)
        {
            if (playerId == null || !_remotes.TryGetValue(playerId, out var r) || r.Avatar == null)
            {
                return;
            }

            bool visible = !atTheHelm && !r.Hidden && !r.TimedOut;
            if (r.Avatar.IsVisible != visible)
            {
                r.Avatar.SetVisible(visible);
            }
        }
    }
}
