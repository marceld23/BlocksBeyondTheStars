// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The flames of a player who flies by rocket: one under the feet for the jetpack, one at each pod for the rocket
    /// hang glider (#4919). Persistent looping emitters (#1511), made on first use and switched on and off.</summary>
    public sealed partial class RemotePlayers
    {
        private static readonly Color ThrustColor = new Color(1f, 0.65f, 0.25f);

        private void UpdateThrust(Remote r)
        {
            bool thrust = r.Jetpacking && !r.Hidden && !r.TimedOut;
            bool pods = thrust && GearLook.Has(r.Gear, GearLook.RocketGlider);
            if (thrust && Weapons != null && r.Go != null)
            {
                r.Thrust = PlaceFlame(r.Thrust, r.Go.transform, pods ? PlayerAvatar.PodNozzle(-1f) : new Vector3(0f, -0.1f, 0f));
                if (pods)
                {
                    r.ThrustTwin = PlaceFlame(r.ThrustTwin, r.Go.transform, PlayerAvatar.PodNozzle(1f));
                }
            }

            WeaponFx.SetThrust(r.Thrust, thrust);
            WeaponFx.SetThrust(r.ThrustTwin, pods);
        }

        private ParticleSystem PlaceFlame(ParticleSystem flame, Transform figure, Vector3 at)
        {
            if (flame == null)
            {
                return Weapons.CreateThrustFlame(figure, at, ThrustColor);
            }

            flame.transform.localPosition = at; // the gear may have changed since it was made
            return flame;
        }
    }
}
