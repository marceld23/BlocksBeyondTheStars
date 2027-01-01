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
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The server's side of the woken Grand Technician (#4924): the host of <see cref="AquarisSystem"/>, its tick step, its
/// talk (the dialogs of <c>data/dialogs.json</c> with the character <c>aquaris</c>) and the consequences <c>aquaris:…</c> of a
/// reply. No state here (ADR 0019).</summary>
public sealed partial class GameServer : IAquarisHost
{
    /// <summary>The civilization whose home world it sleeps on.</summary>
    internal const string TechnicianCivilization = "grosstechniker";

    private void TickAquaris(double dt) => _aquarisSystem.Tick(dt);

    List<AquarisRecord> IAquarisHost.AquarisAwake => _meta.AquarisAwake;

    IReadOnlyList<string> IAquarisHost.AquarisHomes
        => _meta.CivilizationHomes.TryGetValue(TechnicianCivilization, out var homes) ? homes : Array.Empty<string>();

    List<ServerNpc> IAquarisHost.Npcs => _npcs;

    /// <summary>A settler by role (it never trades on its own), the story character and the look <c>aquaris</c>, no name of its
    /// own in the packet — the client then shows the text of its name key — and no leash: it floats where it is.</summary>
    ServerNpc IAquarisHost.NewTechnician(AquarisRecord record)
    {
        int seed = unchecked((int)WorldGenerator.StableHash("aquaris:" + record.LocationId));
        var npc = MakeNpc("settler", "settlers", robotic: false, new Vector3f(record.X, record.Y, record.Z), new Random(seed));
        npc.NameKey = AquarisSystem.NameKeyOf(record);
        npc.Name = string.Empty;
        npc.CharacterId = AquarisSystem.Look;
        npc.Look = AquarisSystem.Look;
        npc.Size = 1.0f;
        npc.FaceSeed = 1;
        npc.Leash = 0f;
        return npc;
    }

    void IAquarisHost.BroadcastNpcs() => BroadcastNpcs();

    IEnumerable<PlayerSession> IAquarisHost.JoinedInActiveWorld() => JoinedInActiveWorld();

    bool IAquarisHost.InAnyBaseZone(Vector3i cell) => InAnyBaseZone(cell);

    bool IAquarisHost.IsTechnicianEye(Vector3i cell)
        => _world.GetBlockIfLoaded(cell) is { IsAir: false } id && id == (_content.GetBlock(AquarisSystem.EyeBlock)?.NumericId ?? BlockId.Air);

    AquarisCell IAquarisHost.AquarisCellAt(Vector3i cell)
    {
        if (!_world.IsChunkLoaded(WorldConstants.WorldToChunk(WorldConstants.CanonicalBlock(cell, _world.Circumference))))
        {
            return AquarisCell.Unknown;
        }

        var id = _world.GetBlock(cell);
        return id.IsAir || id.Value == _waterId ? AquarisCell.Open
            : IsFluid(id.Value) || IsLiquid(id) ? AquarisCell.Passable
            : IsBodyBlockingCell(cell.X, cell.Y, cell.Z) ? AquarisCell.Blocked : AquarisCell.Open;
    }

    /// <summary>The eye's cell after the waking. Where the sea touches it, it is sea from now on — set, not left to flow in: a
    /// bare hole would stay a bubble until something stirs the water, and waking the water would let it run on into an air
    /// pocket behind the eye. Elsewhere it is air, and a liquid beside it hears about that.</summary>
    void IAquarisHost.OpenEye(Vector3i eye)
    {
        bool sea = _waterId != 0 && new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) }
            .Any(d => _world.GetBlock(new Vector3i(eye.X + d.Item1, eye.Y + d.Item2, eye.Z + d.Item3)).Value == _waterId);
        var now = sea ? new BlockId(_waterId) : BlockId.Air;
        _world.SetBlock(eye, now);
        UntrackFluid(eye); // no level of its own: a full, still cell like the sea's
        BroadcastToWorld(new BlockChanged { X = eye.X, Y = eye.Y, Z = eye.Z, Block = now.Value, Moved = true });
        if (!sea && HasFluidNeighbor(eye))
        {
            OnFluidRemoved(eye);
        }

        OnSupportRemoved(eye);
    }

    int IAquarisHost.RefillTechnicianTanks()
    {
        var fluid = _content.GetBlock(AquarisSystem.FluidItem)?.NumericId ?? BlockId.Air;
        int filled = 0;
        foreach (var site in _civSites.Where(s => s.Civilization == TechnicianCivilization && s.Template.CivPool == CivilizationRules.PoolGiant))
        {
            var s = site.Structure;
            for (int x = 0; x < s.Width; x++)
            {
                for (int y = 0; y < s.Height; y++)
                {
                    for (int z = 0; z < s.Length; z++)
                    {
                        filled += s.Get(x, y, z) == fluid.Value && RefillTechnicianCell(site.Cell(new Vector3i(x, y, z)), fluid) ? 1 : 0;
                    }
                }
            }
        }

        return filled;
    }

    /// <summary>One cell of a tank: red fluid again where air or water stands now (never over a block somebody built).</summary>
    private bool RefillTechnicianCell(Vector3i cell, BlockId fluid)
    {
        var c = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        var now = _world.GetBlock(c);
        if (fluid.IsAir || !(now.IsAir || now.Value == _waterId))
        {
            return false;
        }

        _world.SetBlock(c, fluid);
        UntrackFluid(c);
        BroadcastToWorld(new BlockChanged { X = c.X, Y = c.Y, Z = c.Z, Block = fluid.Value, Moved = true });
        return true;
    }

    string IAquarisHost.BodyDisplayName(string bodyId) => BodyDisplayName(bodyId);

    string IAquarisHost.Localize(string localeCode, string key) => Localize(localeCode, key);

    string IAquarisHost.UtcNowIso() => WallUtcNowIso();

    void IAquarisHost.SaveAquaris(PlayerSession? player, Action? change)
        => _repo.RunInTransaction(() =>
        {
            change?.Invoke();
            _repo.SaveMetadata(_meta);
            if (player is not null)
            {
                _repo.SavePlayer(player.State);
            }
        });

    void IAquarisHost.SavePlayer(PlayerSession player) => _repo.SavePlayer(player.State);

    void IAquarisHost.SendVegaLine(PlayerSession session, string lineKey, byte kind) => SendVegaLine(session, lineKey, kind);

    bool IAquarisHost.HintsHeld(PlayerSession session) => HintMutedFor(session, 1) || TutorialHoldsHint(session, CivilizationHintId);

    void IAquarisHost.RaisePingAt(PlayerSession session, Vector3f at) => RaisePingAt(session, at);

    void IAquarisHost.SendPlanetPois(PlayerSession session) => SendPlanetPois(session);

    void IAquarisHost.CheatLog(PlayerState admin, string message) => CheatLog(admin, message);

    // ---------------- Its talk ----------------

    /// <summary>The name over the talk panel: its own in the player's language (the packet's name is empty, so that every client
    /// shows the text of the name key), everybody else's coined one.</summary>
    private string DialogNameOf(PlayerSession session, ServerNpc npc)
        => AquarisSystem.IsTechnician(npc) ? Localize(session.Locale, npc.NameKey) : npc.Name;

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

    /// <summary>A reply's consequence <c>aquaris:&lt;operation&gt;</c>: <c>give_memory</c> hands over a Language Memory
    /// (<see cref="AquarisSystem.GiveMemory"/>; when that fails it only hums), <c>named</c> notes that it told this player what
    /// its people call themselves.</summary>
    private void ApplyAquarisConsequence(PlayerSession session, string operation)
    {
        switch (operation)
        {
            case "give_memory":
                if (_aquarisSystem.GiveMemory(session) is not (AquarisMemoryResult.Given or AquarisMemoryResult.SpeaksAlready))
                {
                    _dialogResponseOverride = Localize(session.Locale, "dlg.aquaris_hum.r_hum");
                }

                break;
            case "named":
                _aquarisSystem.TellName(session);
                break;
        }
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam: one beat of the woken Grand Technician on the active world.</summary>
    internal void TickAquarisForTest() => TickAquaris(1.0);

    /// <summary>Test seam: the system itself.</summary>
    internal AquarisSystem AquarisForTest => _aquarisSystem;

    /// <summary>Test seam: whether everything hostile leaves the player alone right now.</summary>
    internal bool HostilesIgnoreForTest(PlayerSession session) => HostilesIgnore(session.State);

    /// <summary>Test seam: the figures of its look on the active world.</summary>
    internal IReadOnlyList<ServerNpc> AquarisFiguresForTest => _npcs.Where(AquarisSystem.IsTechnician).ToList();
}
