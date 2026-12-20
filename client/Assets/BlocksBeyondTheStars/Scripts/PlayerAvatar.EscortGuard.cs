// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The escort wing's guard (#3897, the sleeper — <see cref="EscortGuardLook"/>): the full Guardian armour set exactly
    /// as a player wears it (<c>PlayerAvatar.GearSets.cs</c>, style Guardian — helmet, chest, legs, boots), with its small
    /// lights BLUE (<c>EscortGuardLook.LightRgb</c>). Since #4502 the set's lights are blue on every figure, so he simply
    /// wears the set. Nothing here touches the gear mask on the wire.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>Dresses this figure as a guard of the escort wing. Call once, after <c>Build</c> (with the suit).</summary>
        public void SetEscortGuardLook()
        {
            if (_head == null)
            {
                return;
            }

            EnsureGearSetMaterials(); // the set's light is EscortGuardLook.LightRgb on every figure (#4502)
            SetGear(EscortGuardLook.GearMask);
        }
    }
}
