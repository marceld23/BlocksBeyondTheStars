// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// <c>/incident</c> (#4152), the admin's way to try a random mini event on purpose: <c>list</c> shows the open incidents and
/// the keys, <c>start &lt;key&gt;</c> starts one where the admin stands — no schedule, no quiet check, but the place must fit,
/// be free and the handler agree — and <c>stop</c> ends the one at the admin's place. World management like
/// <c>/festival</c>: the role is the gate (a family world keeps cheats off and still wants to try one). The answers are
/// locale tokens (<c>@srv.incident.*</c>, the argument after the colon fills <c>{name}</c>); a list row is technical.
/// </summary>
public sealed partial class GameServer
{
    private void AdminIncident(PlayerSession session, string? argument)
    {
        string[] words = (argument ?? string.Empty).Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string verb = words.Length > 0 ? words[0].ToLowerInvariant() : "list";
        switch (verb)
        {
            case "list":
                AdminIncidentList(session);
                break;
            case "start" when words.Length >= 2:
                AdminIncidentStart(session, words[1].ToLowerInvariant());
                break;
            case "stop":
                AdminIncidentStop(session);
                break;
            default:
                Send(session, new ServerMessage { Text = "@srv.incident.usage" });
                break;
        }
    }

    private void AdminIncidentList(PlayerSession session)
    {
        var open = _incidents.Where(i => !i.Ended).ToList();
        Send(session, new ServerMessage
        {
            Text = open.Count == 0 ? "@srv.incident.list_none" : "@srv.incident.list_header:" + open.Count.ToString(CultureInfo.InvariantCulture),
        });
        foreach (var inc in open)
        {
            int left = (int)Math.Max(0, inc.ExpiresAt - _uptime);
            Send(session, new ServerMessage
            {
                Text = $"{inc.Key} · {inc.Id} · {inc.Place} {inc.LocationId} · {left} s · {IncidentPlayers(inc).Count} · stage {inc.Stage}",
            });
        }

        Send(session, new ServerMessage { Text = "@srv.incident.list_keys:" + string.Join(" ", _content.Incidents.Select(d => d.Key)) });
    }

    private void AdminIncidentStart(PlayerSession session, string key)
    {
        if (_content.FindIncident(key) is not { } def || !IncidentHandlers.ContainsKey(key))
        {
            Reject(session, "admin", "@srv.incident.unknown");
            return;
        }

        var place = IncidentPlaceOf(session);
        string? refusal = place.Kind == IncidentPlaceKind.None ? "@srv.incident.no_place"
            : !place.Fits(def.Where) ? "@srv.incident.wrong_place:" + def.Where
            : IncidentAt(place.Id) is not null ? "@srv.incident.place_busy"
            : null;
        if (refusal is null && TryStartIncident(session, def, place) is { } inc)
        {
            CheatLog(session.State, $"/incident start {key} ({inc.Id})");
            Send(session, new ServerMessage { Text = "@srv.incident.started:" + key });
            return;
        }

        Reject(session, "admin", refusal ?? "@srv.incident.not_feasible");
    }

    private void AdminIncidentStop(PlayerSession session)
    {
        if (IncidentOf(session) is not { } inc)
        {
            Reject(session, "admin", "@srv.incident.none_here");
            return;
        }

        EndIncident(inc, completed: false);
        Send(session, new ServerMessage { Text = "@srv.incident.stopped:" + inc.Key });
    }
}
