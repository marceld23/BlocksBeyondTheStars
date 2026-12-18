// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The DISTRU protective suit on the server (#4446, Justus' idea of the DISTRU-Corporation on Toxica-Maxima): all four
/// <c>distruSuit</c> pieces worn (<see cref="SuitEquipment.DistruSuitComplete"/>) filter the air of a world whose air is
/// toxic (<see cref="Shared.Definitions.PlanetType.IsToxicAir"/>, the planet types with <c>atmosphere: "toxic"</c>):
/// <list type="bullet">
/// <item><b>The oxygen</b> takes the breathable world's path: the tank refills instead of draining, so the HUD's bar, its
/// low-oxygen alarm and the suffocation damage behave as under breathable air. The HUD names the filter as the source
/// (<see cref="DistruFilterSource"/> in <see cref="PlayerState.LifeSupportSource"/> — a new value of the existing byte, so
/// an older client simply shows no label). Natural healing does NOT come with it: the suit filters the air, it does not
/// make the world kind.</item>
/// <item><b>The corrosive air</b> (#2026) does nothing while the filter works — the full suit is deliberately above
/// <see cref="SuitEquipment.MaxCorrosionResistance"/>.</item>
/// <item><b>Nothing else changes</b>: toxic water still burns, and with the head under water, on a spacewalk, above the
/// atmosphere line, on an airless or a breathable world the suit is a suit like any other. Three pieces do nothing special
/// (each keeps out a little corrosion through its own <c>corrosionResistance</c>).</item>
/// <item><b>VEGA</b> says once per save, the first time the filter takes over, that the suit filters this air.</item>
/// </list>
/// Cost per player and tick: a few flag reads; the set check (one pass over the item table) runs only outdoors on a world
/// with toxic air.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The <see cref="PlayerState.LifeSupportSource"/> value of the DISTRU suit's filter (after 1 ship, 2 station,
    /// 3 base, 4 factory hall, 5 sky city).</summary>
    internal const byte DistruFilterSource = 6;

    /// <summary>The once-flag of VEGA's line (<c>vega.hint.distru_suit</c>).</summary>
    internal const string DistruSuitHintId = "distru_suit";

    /// <summary>#4446: whether the full DISTRU suit filters the air this player breathes right now — on foot outdoors (no
    /// spacewalk, below the atmosphere line, the head not under water) on a world whose air is toxic. Not inside a module of
    /// an SPS lab: it holds no air at all (the breathable world's rule), so there is nothing to filter.</summary>
    private bool DistruSuitFilters(PlayerState p, bool submerged)
        => !submerged && !p.InEva && !p.AboveAtmosphere && !_spaceSky
           && _world.Planet is { IsToxicAir: true, Void: false } && !InShipInterior(p.PlayerId) && !InSpsLab(p.Position)
           && SuitEquipment.DistruSuitComplete(_content.Items.Values, key => Wears(p, key));

    /// <summary>#4446: one tick of filtered air — the tank refills as under breathable air, the HUD names the filter and VEGA
    /// explains it the first time.</summary>
    private void BreatheThroughDistruFilter(PlayerSession session, float maxOxygen, double dt)
    {
        var p = session.State;
        p.Oxygen = System.Math.Min(maxOxygen, p.Oxygen + (float)(dt * 25));
        p.LifeSupportSource = DistruFilterSource;
        ShipAiHintOnce(session, DistruSuitHintId);
    }
}
