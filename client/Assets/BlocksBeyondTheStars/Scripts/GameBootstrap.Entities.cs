// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// GameBootstrap's living things (#2912): planet enemies and the crosshair aiming, creatures, NPCs with their
    /// vendors and market, and companions.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>The living things' mirrored state as the server sent it (#4320) — the members below forward to it.</summary>
        private readonly EntityClientState _entities = new EntityClientState();

        /// <summary>This player's tamed-creature roster, for the Companions menu tab. Refreshed by the server.</summary>
        public CompanionList Companions => _entities.Companions;

        /// <summary>Live taming-ritual state (decoded mood + what the creature wants now), or null when no
        /// attempt is in progress. Drives the HUD taming prompt + response buttons.</summary>
        public TameProgress TameState => _entities.TameState;

        /// <summary>Badge flag: a creature was tamed since the player last opened the Companions tab.</summary>
        public bool NewCompanionUnseen => _entities.NewCompanionUnseen;
        public void MarkCompanionsSeen() => _entities.MarkCompanionsSeen();

        public NetCombatEntity[] PlanetEnemies => _entities.PlanetEnemies;

        /// <summary>#2670: the server clock of the tick <see cref="PlanetEnemies"/> belongs to (0 = an older server).</summary>
        public double PlanetEnemiesServerTime => _entities.PlanetEnemiesServerTime;

        /// <summary>#2670: that list's stamp on the render clock — taken ONCE when the list arrived (the clock sync learns from
        /// every call, so stamping per enemy would drag its offset).</summary>
        public double PlanetEnemiesLocalTime => _entities.PlanetEnemiesLocalTime;

        /// <summary>#3676: the guardian giant fights near the player — every <see cref="GuardianGiantStatus"/>, stamped on
        /// <see cref="WorldTime"/> as it arrives. The giant's view animates from it, the HUD's boss bar and the music read it.</summary>
        public GuardianGiantFight GuardianGiantFight { get; } = new GuardianGiantFight();

        /// <summary>#3901: the one boss the HUD's bar shows — the generic <see cref="BossStatus"/> (the escort cruiser in a
        /// flight), stamped on <see cref="WorldTime"/> as it arrives, merged with the giant's own status above. The boss
        /// bar, the boss music in space and the flight view (which cruiser is the boss, its phase) read it.</summary>
        public BossBarState BossBar { get; } = new BossBarState();

        /// <summary>#2664–#2670: maps the server's snapshot clock onto <see cref="WorldTime"/> for every planet-entity
        /// interpolator (animals, NPCs, machines, bandits) — one offset per connection, re-synced on a world reset.</summary>
        public ServerClockSync EntityClock { get; } = new ServerClockSync();

        // --- Crosshair enemy aiming (#693): published by PlayerController every frame ---

        /// <summary>Id of the enemy/creature currently under the crosshair (null = none) — drives the
        /// crosshair's hostile tint and keeps that entity's health bar always visible.</summary>
        public string AimedEnemyId { get; set; }

        /// <summary>Whether the active world's rules mandate auto-aim (defaults to ON before rules arrive).</summary>
        public bool AutoAimOn => Rules == null || Rules.AutoAim;

        /// <summary>The entity id of the local player's most recent shot + when it left — lets the entity
        /// views attribute an observed hull drop to "my hit" and flash the crosshair hit marker.</summary>
        public string LastShotTargetId { get; set; }
        public float LastShotTime { get; set; } = -999f;

        /// <summary>#2564: the last blow the server reported on the local player — who hit (entity id), from where, and
        /// when (on the <see cref="Time.time"/> clock). The HUD's damage marker points there; the attacker blinks red.</summary>
        public readonly HitSourceTracker LastHit = new HitSourceTracker();

        /// <summary>Live procedural creatures near the player (fauna), with their species descriptor.</summary>
        public NetCreature[] Creatures => _entities.Creatures;

        /// <summary>#2665: the server clock of the tick <see cref="Creatures"/> belongs to (0 = an older server).</summary>
        public double CreaturesServerTime => _entities.CreaturesServerTime;

        /// <summary>#2665: that list's stamp on the render clock — taken ONCE when the list arrived (see
        /// <see cref="PlanetEnemiesLocalTime"/>).</summary>
        public double CreaturesLocalTime => _entities.CreaturesLocalTime;

        /// <summary>#1998: world effects (thumps, stomps, breaches) waiting for the creature view to play them.</summary>
        public System.Collections.Generic.List<WorldFx> PendingWorldFx => _entities.PendingWorldFx;

        /// <summary>Settlement / station NPCs (vendors, quartermasters, settlers) near the player.</summary>
        public NetNpc[] Npcs => _entities.Npcs;

        /// <summary>Relationship stage per live NPC id (#1118, locale keys like <c>npc.stage.known</c>) —
        /// per receiver, absent = stranger. Nameplates append it so a known face reads as one.</summary>
        public System.Collections.Generic.Dictionary<int, string> NpcStandings => _entities.NpcStandings;

        /// <summary>#2601: villagers with a personal wish for this player, per live NPC id — 1 = an offer (a gold "!" over
        /// the head), 2 = a held wish ready to hand over ("?"). Arrives with the standings; empty from an older server.</summary>
        public System.Collections.Generic.Dictionary<int, byte> NpcWishMarks => _entities.NpcWishMarks;

        /// <summary>The "People you know" roster (#1118), friendliest first — filled on request
        /// (<c>SendRequestKnownNpcs</c>) for the Character tab.</summary>
        public NetKnownNpc[] KnownNpcs => _entities.KnownNpcs;

        /// <summary>#2613: the person E talks to right now — the nearest NPC within <see cref="InteractReach.TalkReach"/>,
        /// measured the short way round both seams (NPCs arrive canonical, the player's position runs unbounded), or null.
        /// THE one picker: PlayerController's E and the HUD's "Talk to … (E)" prompt both ask this, so the prompt never
        /// names someone E would not reach — and a settler across X = 0 from where the game loaded is talkable at all.</summary>
        public NetNpc NearestTalkableNpc()
            => InteractReach.NearestTalkableNpc(Npcs, PlayerPosition.x, PlayerPosition.y, PlayerPosition.z, Circumference);

        /// <summary>#2626: the vendor the player can start trading with right now — the nearest vendor within
        /// <c>MarketStock.TradeReach</c>, measured the short way round both seams, or null. THE one picker: the "Trade"
        /// prompt (<see cref="NearVendor"/>), E's trade-or-talk, the trade screen's binding and the crafting menu's market
        /// page all ask it, and <see cref="VendorReach"/> mirrors the server's trade reach (<c>MarketStock.TradeReach</c>).</summary>
        public NetNpc NearestTradingVendor()
            => VendorReach.NearestVendor(Npcs, PlayerPosition.x, PlayerPosition.y, PlayerPosition.z, Circumference);

        /// <summary>True when a settlement/station vendor stands within trading reach — the player can buy and sell for
        /// credits at their stall (the server also allows the ship's own console aboard).</summary>
        public bool NearVendor => NearestTradingVendor() != null;

        /// <summary>Whether the player can trade right now (aboard ship at the console, or at a vendor).</summary>
        public bool MarketAvailable => Aboard || NearVendor;

        /// <summary>The trade theme of the closest vendor NPC within trading reach (miner, grocer, doctor, …), or empty
        /// when none stands by — aboard, the ship's own console has no theme.</summary>
        public string NearestVendorTheme => NearestTradingVendor()?.Theme ?? string.Empty;

        /// <summary>The in-game day the rotating counter lots and the travelling merchant's mixed stock go by — the server's
        /// <c>MarketDay</c> (the system clock of <c>WorldEnvironment.SystemTimeDays</c>).</summary>
        public long MarketDay => Environment != null ? (long)System.Math.Floor(Environment.SystemTimeDays) : 0;

        /// <summary>A creature was tamed: the Companions tab gets its badge, and — #3034, the "tamed → name prompt" of
        /// CREATURE_TAMING.md that never was — the name popup opens right away, filled with the name the server gave it. Enter
        /// keeps a typed name (the server screens it like a rename), Esc keeps the given one. #3361: a story companion comes with
        /// a suggested name ("Muffin" for the Soundi) — the prompt says so and has it filled in.</summary>
        private void OnCompanionTamed(TameResult m)
        {
            _entities.OnCompanionTamed();
            string id = m.CompanionId, given = m.CompanionName ?? string.Empty;
            if (string.IsNullOrEmpty(id))
            {
                return;
            }

            string suggested = m.SuggestedName ?? string.Empty;
            string title = suggested.Length > 0
                ? string.Format(Localizer?.Get("ui.companion.name_prompt_suggested") ?? "Name your new friend — how about \"{0}\"?", suggested)
                : Localizer?.Get("ui.companion.name_prompt") ?? "Name your companion";
            Context.Panel<BeaconLabelUi>()?.Open(title, suggested.Length > 0 ? suggested : given, name =>
            {
                if (!string.IsNullOrWhiteSpace(name) && name != given)
                {
                    Network?.SendSetCompanionName(id, name);
                }
            });
        }

        /// <summary>Start's subscriptions for the world's entities: companions and taming, enemies, creatures, world
        /// effects and NPCs. Called once from <see cref="Start"/>, before the transport connects.</summary>
        private void WireEntities()
        {
            Network.CompanionsReceived += m => _entities.OnCompanions(m);
            Network.TameProgressReceived += m => _entities.OnTameProgress(m);
            Network.TameResultReceived += m =>
            {
                _entities.OnTameEnded(); // the ritual ended — close the HUD prompt
                if (m == null) return;
                if (m.Success) OnCompanionTamed(m); // badge the Companions tab, ask for its name (#3034)
                if (!string.IsNullOrEmpty(m.MessageKey)) ShowMessage(Localizer?.Get(m.MessageKey) ?? m.MessageKey);
            };
            // #2670: one render-clock stamp per list
            Network.PlanetEnemiesReceived += m => _entities.OnPlanetEnemies(m, t => EntityClock.ToLocal(t, WorldTime));
            Network.GuardianGiantStatusReceived += m => GuardianGiantFight.Receive(m, WorldTime); // #3676
            Network.BossStatusReceived += m => BossBar.Receive(m, WorldTime); // #3901: the generic boss bar's feed
            Network.SpaceClosed += _ => BossBar.Leave(BossSources.Space); // the flight closed: its boss's bar goes with it
            // #2665: one render-clock stamp per list
            Network.CreaturesReceived += m => _entities.OnCreatures(m, t => EntityClock.ToLocal(t, WorldTime));
            Network.WorldFxReceived += m => _entities.OnWorldFx(m);
            Network.NpcsReceived += m => _entities.OnNpcs(m);
            // #2601: the wish markers ride on the same per-player message (null from an older server's payload).
            Network.NpcStandingsReceived += m => _entities.OnNpcStandings(m);
            Network.KnownNpcsReceived += m => _entities.OnKnownNpcs(m);
        }
    }
}
