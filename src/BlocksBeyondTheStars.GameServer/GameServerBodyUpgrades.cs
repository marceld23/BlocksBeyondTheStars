// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Bionics and cyberware (#4531) on the server: the facade of <see cref="BodyUpgradeSystem"/> (ADR 0019) — the members
/// sibling partials and hosts call, each one line delegating, and the explicit <see cref="IBodyUpgradeHost"/>
/// implementation.
/// </summary>
public sealed partial class GameServer : IBodyUpgradeHost
{
    private BodyStats BodyOf(PlayerState p) => _bodyUpgradeSystem.Of(p);

    private bool BodyChangeHere(PlayerSession session) => _bodyUpgradeSystem.ChangeHere(session);

    /// <summary>#4540: one place's reveal pass — near players find it, Eagle Eyes from further away.</summary>
    private void FindPlace(string revealKey, IEnumerable<PlayerSession> players, System.Func<PlayerSession, double> gapTo, float range,
        System.Func<PlayerSession, string> nameFor)
        => _bodyUpgradeSystem.FindPlace(revealKey, players, gapTo, range, nameFor);

    // The equipment and the temperature system ask through their own hosts.
    bool IEquipmentHost.BodyChangeRefused(PlayerSession session, int slot) => _bodyUpgradeSystem.ChangeRefused(session, slot);

    void IEquipmentHost.OnBodyPartInstalled(PlayerSession session) => _bodyUpgradeSystem.OnInstalled(session);

    BodyStats ITemperatureHost.BodyOf(PlayerState p) => BodyOf(p);

    // IBodyUpgradeHost: each member delegates to the server's own member of the same name (never to the interface member,
    // which would recurse).
    bool IBodyUpgradeHost.NearHealTankBlock(PlayerState player) => NearHealTankBlock(player);

    // #4619: measured to the trader's post, not to the person, so the shop stays the place when the trader is out.
    bool IBodyUpgradeHost.NearImplantShop(PlayerState player, float reach)
        => _npcs.Any(n => IsCyborgTrader(n) && WrapDistSq(player.Position, n.HasWork ? n.Work : n.Pos) <= reach * (double)reach);

    bool IBodyUpgradeHost.IsVisitingShip(string playerId) => IsVisitingShip(playerId);

    ShipState IBodyUpgradeHost.ShipOf(PlayerSession session) => ShipOf(session);

    void IBodyUpgradeHost.Advance(PlayerSession session, string counter, int amount) => Advance(session, counter, amount);

    bool IBodyUpgradeHost.PoiRevealed(string revealKey) => _meta.RevealedPois.Contains(revealKey);

    void IBodyUpgradeHost.RevealPoi(string revealKey) => RevealPoi(revealKey);
}
