// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What the woken Grand Technician says and sells (#4925, #4927). Its talk is written line by line in <c>data/dialogs.json</c>
/// (character <c>aquaris</c>, never any AI wording) and runs in this order:
/// <list type="number">
/// <item><c>aquaris_hum</c> — it only hums. The first answer brings VEGA's guess what its picture means: the plan of the Language
/// Memory, free for every player while it cannot speak (<c>aquaris:order</c>).</item>
/// <item><c>aquaris_wait</c> — it waits for the Language Memory. Somebody hands one over (<c>aquaris:give_memory</c>) and the
/// talk runs straight on into the next one.</item>
/// <item><c>aquaris_name</c> — once per player, for everybody who comes later too: what its people and it are called
/// (<c>aquaris:named</c>), with a present: the plan of its light stones and <see cref="AquarisPresentFluid"/> red fluid. Only from
/// here on a text may say the words to this player.</item>
/// <item><c>aquaris_talk</c> — again and again: its plans (<c>aquaris:plans</c>, the trade window), eight questions, and the parts
/// back for a second Language Memory (<c>aquaris:return_memory</c>).</item>
/// </list>
/// The counter <see cref="MarketCounters.AquarisTheme"/> sells plans and nothing else, all of them every day.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The red fluid of the present in the naming talk.</summary>
    internal const int AquarisPresentFluid = 3;

    /// <summary>The blueprint of the present in the naming talk.</summary>
    internal const string AquarisPresentBlueprint = "aquaris_light";

    /// <summary>The talk in which it says what it is called.</summary>
    private const string AquarisNameDialog = "aquaris_name";

    /// <summary>The Codex page a player gets with the name (<see cref="CivilizationCodex.More"/>).</summary>
    internal const string AquarisCodexPage = "aquaris";

    /// <summary>The name over the talk panel: its own in the player's language (the packet's name is empty, so that every client
    /// shows the text of the name key), everybody else's coined one.</summary>
    private string DialogNameOf(PlayerSession session, ServerNpc npc)
        => AquarisSystem.IsTechnician(npc) ? Localize(session.Locale, _aquarisSystem.NameKeyFor(session.State)) : npc.Name;

    /// <summary>The name a player's client shows over its head, in the talk prompt and over the trade window: the key, in the
    /// player's own language. A client of an older release has no text for the key of its name and would show the raw key, so it
    /// gets the name as text beside the key of its people.</summary>
    private void NameTechnicianFor(PlayerSession session, NetNpc net)
    {
        net.NameKey = _aquarisSystem.NameKeyFor(session.State);
        if (net.NameKey == AquarisSystem.NameKey && !session.SupportsGoalSteps)
        {
            net.Name = Localize(session.Locale, net.NameKey);
            net.NameKey = AquarisSystem.UnnamedKey;
        }
    }

    /// <summary>A talk with the woken Grand Technician: only the dialogs written for it (the first one whose conditions hold) —
    /// no greeting, no welcome, no wish, no memory of people, no AI wording, nothing a settler would say. Without a dialog that
    /// holds it hums.</summary>
    private bool TryAquarisTalk(PlayerSession session, ServerNpc npc)
    {
        if (!AquarisSystem.IsTechnician(npc))
        {
            return false;
        }

        _aquarisSystem.Meet(session);
        var dialog = AllDialogs(session).FirstOrDefault(d => string.Equals(d.Character, AquarisSystem.Look, StringComparison.OrdinalIgnoreCase)
            && d.Nodes.Count > 0
            && !(d.OncePerPlayer && session.State.Milestones.Contains(DialogDoneMilestonePrefix + d.Key + ":done"))
            && ConditionTextsHold(d.VisibleIf, session));
        if (dialog is null)
        {
            Send(session, new NpcGreeting
            {
                NpcId = npc.Id,
                Name = DialogNameOf(session, npc),
                Role = npc.Role,
                Text = Localize(session.Locale, "dlg.aquaris_hum.r_hum"),
                GreetingId = NextGreetingId(),
            });
            return true;
        }

        OpenNpcDialog(session, npc, string.Empty, dialog);
        return true;
    }

    /// <summary>A reply's consequence <c>aquaris:&lt;operation&gt;</c> (the class comment lists them). When it cannot do what the
    /// reply asks for, it only hums.</summary>
    private void ApplyAquarisConsequence(PlayerSession session, string operation)
    {
        bool done = operation switch
        {
            "order" => OrderLanguageMemory(session),
            "give_memory" => GiveLanguageMemory(session),
            "return_memory" => ReturnLanguageMemory(session),
            "named" => TellAquarisName(session),
            "plans" => ShowAquarisPlans(session),
            _ => false,
        };
        if (!done)
        {
            _dialogResponseOverride = Localize(session.Locale, "dlg.aquaris_hum.r_hum");
        }
    }

    /// <summary>Its picture of stones is an order, and VEGA notes the plan. Who knows it already just sees the picture again.</summary>
    private bool OrderLanguageMemory(PlayerSession session)
    {
        GiveBlueprint(session, AquarisSystem.MemoryItem);
        return true;
    }

    /// <summary>Hands over a Language Memory; the talk runs on in the one where it says its name. When another player was quicker,
    /// nothing is taken and the talk runs on all the same, from its start.</summary>
    private bool GiveLanguageMemory(PlayerSession session)
    {
        var result = _aquarisSystem.GiveMemory(session);
        if (result is not (AquarisMemoryResult.Given or AquarisMemoryResult.SpeaksAlready))
        {
            return false;
        }

        bool given = result == AquarisMemoryResult.Given;
        if (given)
        {
            Send(session, new ServerMessage { Text = Localize(session.Locale, "srv.technician.memory_given") });
        }

        if (session.Npc.Conversation is { } talk && AllDialogs(session).FirstOrDefault(d => d.Key == AquarisNameDialog) is { Nodes.Count: > 1 } naming)
        {
            talk.Dialog = naming;
            talk.NextNode = given ? 1 : 0;
            _dialogResponseOverride = Localize(session.Locale, given ? "dlg.aquaris_wait.r_give" : "dlg.aquaris_wait.r_late");
        }

        return true;
    }

    /// <summary>A Language Memory nobody needs any more goes back into its parts: exactly what its recipe takes.</summary>
    private bool ReturnLanguageMemory(PlayerSession session)
    {
        if (!_aquarisSystem.AnyoneSpeaks || _content.Recipes.Values.FirstOrDefault(r => r.Key == AquarisSystem.MemoryItem) is not { } recipe
            || !session.State.Inventory.Remove(AquarisSystem.MemoryItem, 1))
        {
            return false;
        }

        GiveFromTechnician(session, recipe.Inputs.Select(i => (i.Item, i.Count)));
        return true;
    }

    /// <summary>It says what its people and it are called — the one place where a player learns the words — and has a present for
    /// whoever asked. Once per player.</summary>
    private bool TellAquarisName(PlayerSession session)
    {
        if (!_aquarisSystem.AnyoneSpeaks)
        {
            return false;
        }

        if (!_aquarisSystem.TellName(session))
        {
            return true; // told before: no second present
        }

        GiveBlueprint(session, AquarisPresentBlueprint, "srv.unlock.done");
        GiveFromTechnician(session, new[] { (AquarisSystem.FluidItem, AquarisPresentFluid) });
        AddAquarisCodexPage(session);
        return true;
    }

    /// <summary>Puts things into the player's backpack; what does not fit floats beside them.</summary>
    private void GiveFromTechnician(PlayerSession session, IEnumerable<(string Item, int Count)> things)
    {
        Serve(session);
        var pool = new MaterialPool(_content, session.State, _ship);
        foreach (var (item, count) in things)
        {
            pool.Add(item, count);
        }

        SendInventory(session);
        SpillPoolOverflow(session, pool, session.State.Position.ToBlock());
    }

    /// <summary>The Codex gets a page of its own beside the one of the people who vanished, which stays as it is. No knowledge
    /// points: nothing was scanned.</summary>
    private void AddAquarisCodexPage(PlayerSession session)
    {
        var page = _content.GetCivilization(TechnicianCivilization)?.Codex.More.Find(m => m.Key == AquarisCodexPage);
        string key = CivilizationRules.DiscoveryKey(TechnicianCivilization, AquarisCodexPage);
        if (page is null || !session.State.Scanned.Add(key))
        {
            return;
        }

        string name = Localize(session.Locale, page.TitleKey);
        session.State.ScannedNames[key] = name;
        var where = SiteFor(session);
        if (where is not null)
        {
            session.State.ScannedWhere[key] = where;
        }

        Send(session, DiscoveryDelta(session, key, name, where));
    }

    // ---------------- Its plans (#4927) ----------------

    /// <summary>The trade window opens after the line.</summary>
    private bool ShowAquarisPlans(PlayerSession session)
    {
        if (!KnowsAquarisPlans(session.State))
        {
            return false;
        }

        _dialogAction = NpcDialogState.ActionTrade;
        return true;
    }

    /// <summary>It sells to whoever it told its name — so never before it speaks.</summary>
    private bool KnowsAquarisPlans(PlayerState player)
        => _aquarisSystem.AnyoneSpeaks && player.Milestones.Contains(AquarisSystem.NamedMilestone);

    /// <summary>The counter of the woken technician <paramref name="npcId"/> within vendor reach, or null: nobody there, or the
    /// player does not know of its plans. It has no purse: it never buys.</summary>
    private MarketPlace? AquarisPlace(PlayerSession session, int npcId)
        => KnowsAquarisPlans(session.State) && _npcs.FirstOrDefault(n => n.Id == npcId && AquarisSystem.IsTechnician(n)) is { } technician
           && WrapDistSq(session.State.Position, technician.Pos) <= MarketStock.VendorReach * (double)MarketStock.VendorReach
            ? Keyed(new MarketPlace { Theme = MarketCounters.AquarisTheme, Vendor = technician }, "aquaris|" + _world.LocationId, MarketPurses.None)
            : null;

    private static bool IsAquarisPlace(MarketPlace place) => place.Theme == MarketCounters.AquarisTheme;
}
