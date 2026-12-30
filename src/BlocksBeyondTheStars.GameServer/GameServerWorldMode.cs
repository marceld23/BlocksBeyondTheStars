// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The world mode by chat command (#1927). The modes of the new-world screen used to be creation-only launch flags baked into
/// the save. <c>/gamemode explorer|adventure|creative|sandbox|hard</c> sets the same switches on a running world: saved with
/// it (rules override + metadata), sent to everyone at once. What a mode is made of stands in <see cref="WorldModes"/>, the
/// one table the server, the save's sidecar and the client share. Leaving Creative or Sandbox grants nothing new and takes
/// nothing back. World management like the per-player <c>/mode</c> (#1121), so the admin role is the gate, not the cheats
/// option.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The world's mode (<see cref="WorldModes"/>), read back from the switches it sets.</summary>
    private string CurrentWorldMode() => WorldModes.Of(Rules, _meta.HasCreativeHeadStart());

    /// <summary>The world was created with the new pace (<see cref="Shared.State.WorldMetadata.PacingVersion"/>): the later
    /// story thresholds and the wait before "The Guardian". An older world keeps its own.</summary>
    internal bool NewPacing => _meta.PacingVersion >= 1;

    /// <summary>Hard Survival in a world with the new pace: machines come back faster, and because of that a destroyed one
    /// counts half for the story. An older world keeps both as they were, also when <c>/gamemode hard</c> is set on it.</summary>
    internal bool HardPacing => NewPacing && CurrentWorldMode() == WorldModes.Hard;

    /// <summary>The mode's name as the new-world screen shows it, in the reader's language.</summary>
    private string WorldModeName(string locale, string mode) => Localize(locale, WorldModes.NameKey(mode));

    /// <summary><c>/gamemode [explorer|adventure|creative|sandbox|hard]</c>: without a word it names the current mode.</summary>
    private void AdminSetWorldMode(PlayerSession session, string? argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
        {
            Send(session, new ServerMessage
            {
                Text = Localize(session.Locale, "srv.worldmode.current").Replace("{mode}", WorldModeName(session.Locale, CurrentWorldMode())),
            });
            return;
        }

        if (WorldModes.FromWord(argument) is not { } mode)
        {
            Reject(session, "admin", "@srv.worldmode.usage");
            return;
        }

        bool downgrade = !WorldModes.HasHeadStart(mode) && WorldModes.HasHeadStart(CurrentWorldMode());
        ApplyWorldMode(mode);
        _meta.RulesOverride = Rules.Clone(); // the world owns its rules — the next launch reads them from the save
        _repo.SaveMetadata(_meta);

        foreach (var s in _sessions.Values)
        {
            if (!s.Joined)
            {
                continue;
            }

            SendRules(s);
            Serve(s); // the ship/world cursors belong to this player for the grants and the cargo dump
            ApplyCreativeGrants(s); // Creative/Sandbox: everyone online gets the unlocks now, not on their next join
            SendInventory(s);
            SendOwnedShips(s);
            SendPlayerState(s); // CanFly follows the mode
            LessonsFollowTheMode(s); // #4837: no open food lesson in a Sandbox
            Send(s, new ServerMessage
            {
                Text = Localize(s.Locale, "srv.worldmode.set")
                    .Replace("{player}", session.State.Name)
                    .Replace("{mode}", WorldModeName(s.Locale, mode)),
            });
        }

        Serve(session);
        if (downgrade)
        {
            Send(session, new ServerMessage { Text = Localize(session.Locale, "srv.worldmode.kept") });
        }

        CheatLog(session.State, $"set the world mode to {mode}");
    }

    /// <summary>The switches behind a mode (<see cref="WorldModes.Apply"/>) — what the new-world screen passes at creation.</summary>
    private void ApplyWorldMode(string mode)
    {
        bool extras = WorldModes.HasHeadStart(mode);
        bool wasFatal = Rules.DeathPenalty == DeathPenalty.Revive;
        WorldModes.Apply(Rules, mode, CurrentWorldMode());
        if (wasFatal && Rules.DeathPenalty != DeathPenalty.Revive)
        {
            ReleaseFallenForRestart(); // whoever is watching right now may start again at the ship (GameServerFallen.cs)
        }

        _meta.CreativeUnlockAllBlueprints = extras;
        _meta.CreativeStartAllShips = extras;
        _meta.CreativeStarterKit = extras; // granted once per world (CreativeKitGranted) however often the mode flips
    }

    /// <summary>Test seam: switches the world's mode as <c>/gamemode</c> does (the rules only, no command checks).</summary>
    public void ApplyWorldModeForTest(string mode) => ApplyWorldMode(mode);

    /// <summary>Test seam: the world's current mode word.</summary>
    public string WorldModeForTest() => CurrentWorldMode();
}
