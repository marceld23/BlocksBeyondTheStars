// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Concurrent;
using BlocksBeyondTheStars.Shared.Security;

namespace BlocksBeyondTheStars.WorldHost;

/// <summary>Everything a client needs to enter a hosted world: the wss endpoint for browsers, the
/// host:port for native UDP clients, and a short-lived join token proving the control plane vouched
/// for this player.</summary>
public sealed record JoinGrant(
    string WorldId,
    string DisplayName,
    string WssUrl,
    string NativeHost,
    int NativePort,
    string JoinToken,
    long TokenExpiresUnix);

/// <summary>
/// The allocation core of the control plane: "give me world X" — route to the running instance, or wake
/// it (start container, wait for its /status to answer) and then route. Per-world locking serializes
/// concurrent wakes of the same world; different worlds wake in parallel. The instance does the rest
/// itself (idle shutdown, join-token enforcement, owner bootstrap — the Phase-0 server features).
/// </summary>
public sealed class WorldOrchestrator
{
    /// <summary>Join tokens are one-shot handshake material, so a short life keeps a leaked token
    /// near-useless — but the browser deep-link must survive the FIRST WebGL download (tens of MB on a
    /// slow line): the token is minted before the page loads and verified only once the engine joins.
    /// 10 minutes covers that cold path; native joins still use it within seconds.</summary>
    private const int JoinTokenTtlSeconds = 600;

    /// <summary>Wrong-password budget per account+world before the cooldown answer: generous enough for a
    /// family fumbling a shared password, tight enough to make guessing pointless (the window is 15 min).</summary>
    private const int PasswordAttemptsPerWindow = 10;

    /// <summary>The game server's exit code for a world saved by a newer build (<c>GameServer.SaveTooNewExitCode</c>,
    /// #2223). WorldHost does not reference the game server, so the number is mirrored here; a test pins both.</summary>
    public const int SaveTooNewExitCode = 3;

    private const string NotFoundError = "World not found.";
    private const string NoCapacityError = "No capacity available right now — please try again later.";

    /// <summary>The answer when a world is not up within the wake timeout, or its last stop is still saving then.</summary>
    public const string NotUpInTimeError = "The world did not come up in time — please try again.";

    /// <summary>The wake answer for a world whose save the server image refused as too new (#2464) — mapped to the
    /// <c>world_needs_newer_server</c> code.</summary>
    public const string SaveTooNewError =
        "This world was saved by a newer version of the game — it opens again once this server is updated.";

    /// <summary>How long a "save too new" mark stops new starts of the SAME server image (#2464). Long enough that
    /// joins and the arcade keep-awake pass never become a restart loop; short enough that a floating image tag
    /// (<c>:latest</c>, a rebuilt <c>:local</c>) that now carries a newer server is tried again by itself. A changed
    /// image tag, an uploaded save and the operator's wake button retry at once.</summary>
    public const int SaveTooNewRecheckSeconds = 30 * 60;

    private readonly WorldHostConfig _config;
    private readonly HostRegistry _registry;
    private readonly IInstanceLauncher _launcher;
    private readonly Func<WorldRecord, Task<bool>> _healthProbe;
    private readonly WorldHostMetrics _metrics;
    private readonly RateLimiter _passwordAttempts;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _wakeLocks = new();
    private readonly ConcurrentQueue<(string WorldId, string Image)> _saveTooNew = new();
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

    public WorldOrchestrator(
        WorldHostConfig config,
        HostRegistry registry,
        IInstanceLauncher launcher,
        Func<WorldRecord, Task<bool>>? healthProbe = null,
        WorldHostMetrics? metrics = null,
        RateLimiter? passwordAttempts = null)
    {
        _config = config;
        _registry = registry;
        _launcher = launcher;
        _healthProbe = healthProbe ?? DefaultProbeAsync;
        _metrics = metrics ?? new WorldHostMetrics();
        _passwordAttempts = passwordAttempts ?? new RateLimiter(PasswordAttemptsPerWindow, TimeSpan.FromMinutes(15));
    }

    /// <summary>Default probe: the instance's WS gateway answers /status once the server is up. Two
    /// routes to it: host loopback via the world's published tcp port (WorldHost running ON the host,
    /// dev), or the container's name on the shared docker network (WorldHost running IN a container —
    /// its loopback can never reach host-published ports, so BBS_WH_PROBE_VIA_NETWORK is required there).</summary>
    private async Task<bool> DefaultProbeAsync(WorldRecord world)
    {
        string url = _config.ProbeViaDockerNetwork
            ? $"http://bbs-world-{world.Id}:31415/status"
            : $"http://127.0.0.1:{world.HostPort}/status";
        try
        {
            using var response = await Http.GetAsync(url).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Reads an instance's live /status JSON (joined players etc.) for the admin UI; null when
    /// the instance is unreachable. Same routing rule as the health probe.</summary>
    public async Task<string?> ReadInstanceStatusAsync(WorldRecord world)
    {
        string url = _config.ProbeViaDockerNetwork
            ? $"http://bbs-world-{world.Id}:31415/status"
            : $"http://127.0.0.1:{world.HostPort}/status";
        try
        {
            using var response = await Http.GetAsync(url).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync().ConfigureAwait(false) : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Ensures the world's instance is up (waking it if needed) and returns the join grant for
    /// this player, or a player-safe error.</summary>
    public async Task<(JoinGrant? Grant, string Error)> JoinAsync(string worldId, AccountRecord account, string playerName, string? password = null)
    {
        playerName = (playerName ?? string.Empty).Trim();
        if (playerName.Length is < 1 or > 24 || playerName.Any(char.IsControl))
        {
            return (null, "Player name must be 1-24 printable characters.");
        }

        // Developer-reserved names are protected as IN-GAME identities too, not only as account names —
        // otherwise any account could impersonate "Justus" inside a world. Developer accounts (claimed
        // with the operator's code at signup) may use them freely.
        if (!account.IsDeveloper && _registry.IsReservedName(playerName))
        {
            return (null, "This player name is reserved.");
        }

        // Kid-facing name hygiene applies to in-game identities too, not only account/world names.
        if (_registry.IsBlockedName(playerName))
        {
            return (null, "Please choose a different player name.");
        }

        // Community-rules enforcement happens at the join grant — the choke point every hosted-world
        // entry goes through, regardless of which client asked.
        if (account.IsBanned)
        {
            return (null, string.IsNullOrEmpty(account.BanReason)
                ? "This account is banned."
                : $"This account is banned: {account.BanReason}");
        }

        if (account.AcceptedTermsVersion < _config.TermsVersion)
        {
            return (null, "The community rules have changed — please accept them on the portal first.");
        }

        // Fleet operator (issue #495): the operator must be able to enter ANY world on the fleet — private,
        // password-protected, whatever — because oversight of worlds where kids play is the point of observer
        // mode, and those are rarely the public password-free ones. The gate is deliberately double-locked:
        // the account must be a developer account (only claimable with the secret ReservedClaimCode at
        // signup) AND the join name must be a configured fleet-admin name (which config load auto-reserves,
        // so nobody else can hold it). A stolen password alone gets neither.
        bool fleetOperator = account.IsDeveloper && _config.IsFleetAdminName(playerName);

        // The world owner's own ban list (#497): the fleet ban above is the operator's lever, this one
        // belongs to whoever owns the world. Checked at the same choke point, so it holds for every client —
        // but never against the fleet operator: a world owner must not be able to block oversight of their
        // own world (#495), and a ban list would otherwise be the easiest way to do exactly that.
        if (!fleetOperator && _registry.FindWorldBan(worldId, account.Id, playerName) is { } worldBan)
        {
            return (null, string.IsNullOrEmpty(worldBan.Reason)
                ? "The owner of this world has blocked you."
                : $"The owner of this world has blocked you: {worldBan.Reason}");
        }

        // World password gate (#250/#251) — enforced BEFORE the wake, at token issuance (the one choke
        // point every hosted join passes), so an unauthorized join can neither enter nor wake the world.
        // The owner always bypasses their own world's password; so does the fleet operator (above).
        if (_registry.GetWorld(worldId) is { } gated
            && !string.IsNullOrEmpty(gated.PasswordHash)
            && gated.OwnerAccountId != account.Id
            && !fleetOperator)
        {
            string attemptKey = account.Id + "|" + gated.Id;
            if (_passwordAttempts.IsExhausted(attemptKey))
            {
                return (null, "Too many password attempts — please wait a few minutes.");
            }

            if (string.IsNullOrEmpty(password))
            {
                // The normal first contact with a protected world — the client shows the prompt on this
                // answer, so an empty try costs no attempt budget.
                return (null, "This world needs a password.");
            }

            if (!PasswordHasher.Verify(password, gated.PasswordHash))
            {
                _passwordAttempts.TryPass(attemptKey); // burn budget on WRONG guesses only
                return (null, "Wrong world password.");
            }
        }

        var (world, error) = await EnsureRunningAsync(worldId).ConfigureAwait(false);
        if (world is null)
        {
            return (null, error);
        }

        _metrics.JoinGranted();
        _registry.TouchWorldActive(world.Id); // real player interest — resets the archive-inactivity clock

        // The owner's ban pick list (#497) — but never the operator: observer mode is invisible by design
        // (#495/#487), and listing the operator among "who has been here" would hand the world owner the
        // one thing that mode exists to withhold.
        if (!fleetOperator)
        {
            _registry.RecordWorldVisitor(world.Id, account.Id, playerName);
        }

        long expires = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + JoinTokenTtlSeconds;
        string token = HostedJoinToken.Create(world.JoinSecret, world.Id, account.Id, playerName, expires);
        return (new JoinGrant(
            WorldId: world.Id,
            DisplayName: world.DisplayName,
            WssUrl: $"wss://{world.Subdomain}.{_config.BaseDomain}",
            NativeHost: _config.PublicHost,
            NativePort: world.HostPort,
            JoinToken: token,
            TokenExpiresUnix: expires), string.Empty);
    }

    /// <summary>Route-or-wake: the running instance is reused; a stopped (or crashed-out) one is started
    /// and awaited until its /status probe answers or the wake timeout expires. A world whose save this server
    /// image already refused as too new (#2464) is not started again — it answers <see cref="SaveTooNewError"/>
    /// at once — unless <paramref name="retryRefusedSave"/> (the operator's wake button) asks for a fresh try.</summary>
    public async Task<(WorldRecord? World, string Error)> EnsureRunningAsync(string worldId, bool retryRefusedSave = false)
    {
        if (_registry.GetWorld(worldId) is not { } world)
        {
            return (null, NotFoundError);
        }

        var gate = _wakeLocks.GetOrAdd(world.Id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            world = _registry.GetWorld(world.Id)!; // re-read under the lock: a parallel join may have woken it

            if (world.Status is WorldStatus.Running or WorldStatus.Starting && _launcher.IsRunning(world.ContainerId))
            {
                if (world.Status == WorldStatus.Starting)
                {
                    return await AwaitHealthyAsync(world).ConfigureAwait(false);
                }

                return (world, string.Empty);
            }

            // Archived world: transparently restore its saves first — from the player's side an archived
            // world is just one that takes a moment longer to wake.
            if (world.Status == WorldStatus.Archived)
            {
                SavePaths.RestoreFromArchive(_config, world.Id);
                _registry.SetWorldStatus(world.Id, WorldStatus.Stopped, string.Empty);
            }

            // Registry says active but the container is gone (idle shutdown, crash, host reboot) — reconcile,
            // then fall through to a fresh start.
            if (world.Status != WorldStatus.Stopped && world.Status != WorldStatus.Archived)
            {
                _registry.SetWorldStatus(world.Id, WorldStatus.Stopped, string.Empty);
            }

            // #2464: this image already refused the save as written by a newer build. Starting it again would
            // only repeat the refusal — for every join, and every 30 s for a kept-awake arcade world.
            if (retryRefusedSave)
            {
                _registry.ClearSaveTooNew(world.Id);
            }
            else if (WakeBlockedBySaveTooNew(world))
            {
                return (null, SaveTooNewError);
            }

            return await StartOnceDrainedAsync(world.Id).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Starts a stopped world. It may still be saving, and starting removes its container and would cut the save off,
    /// so that is waited for (#4750). The wait can take a while and an owner may delete the world meanwhile, which takes no
    /// wake lock: the row and the fleet are looked at again behind it, and once more behind the start.</summary>
    private async Task<(WorldRecord? World, string Error)> StartOnceDrainedAsync(string worldId)
    {
        if (FleetIsFull())
        {
            return (null, NoCapacityError);
        }

        if (!await WaitUntilDrainedAsync(worldId).ConfigureAwait(false))
        {
            return (null, NotUpInTimeError);
        }

        if (_registry.GetWorld(worldId) is not { } world)
        {
            return (null, NotFoundError);
        }

        if (FleetIsFull())
        {
            return (null, NoCapacityError);
        }

        try
        {
            _registry.SetWorldStatus(worldId, WorldStatus.Starting, string.Empty);
            string containerId = _launcher.Start(world);
            _registry.SetWorldStatus(worldId, WorldStatus.Starting, containerId);
        }
        catch (Exception)
        {
            _registry.SetWorldStatus(worldId, WorldStatus.Stopped, string.Empty);
            return (null, "The world could not be started — please try again in a moment.");
        }

        if (_registry.GetWorld(worldId) is not { } started)
        {
            _launcher.Remove(worldId); // deleted while it started: nobody could ever stop this container again
            return (null, NotFoundError);
        }

        _metrics.Woke();
        return await AwaitHealthyAsync(started).ConfigureAwait(false);
    }

    /// <summary>Capacity gate: per-instance memory caps bound ONE world, this bounds the SUM — MaxActive × InstanceMemory is
    /// sized to fit the host, so overload becomes a friendly "try again" instead of an OOM lottery.</summary>
    private bool FleetIsFull()
        => _config.MaxActiveInstances > 0 && _registry.ListActiveWorlds().Count >= _config.MaxActiveInstances;

    /// <summary>Waits, under the wake lock, until a world's old container is down. The registry reads "stopped" from the
    /// moment somebody presses Stop, while the instance drains and saves behind it. False when it is still up after the wake
    /// timeout: then the stop is asked for again (harmless while one is pending), and the next join finds the world down.</summary>
    private async Task<bool> WaitUntilDrainedAsync(string worldId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(_config.WakeTimeoutSeconds);
        while (_launcher.IsWorldRunning(worldId))
        {
            if (DateTimeOffset.UtcNow >= deadline)
            {
                StopContainerInBackground(DockerCliLauncher.ContainerName(worldId));
                return false;
            }

            await Task.Delay(500).ConfigureAwait(false);
        }

        return true;
    }

    private async Task<(WorldRecord? World, string Error)> AwaitHealthyAsync(WorldRecord world)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(_config.WakeTimeoutSeconds);
        bool died = false;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await _healthProbe(world).ConfigureAwait(false))
            {
                _registry.SetWorldStatus(world.Id, WorldStatus.Running, world.ContainerId);
                _registry.ClearSaveTooNew(world.Id); // this image opens the save after all (#2464)
                return (_registry.GetWorld(world.Id), string.Empty);
            }

            if (!_launcher.IsRunning(world.ContainerId))
            {
                died = true;
                break; // died during boot — no point waiting out the timeout
            }

            await Task.Delay(500).ConfigureAwait(false);
        }

        // #2464: the game server refuses a save a newer build wrote and exits with its own code. That is not a
        // wake failure worth retrying — the world needs a newer server image. Remember which image said so.
        bool saveTooNew = died && _launcher.ExitCode(world.ContainerId) == SaveTooNewExitCode;

        _launcher.Stop(world.ContainerId);
        _registry.SetWorldStatus(world.Id, WorldStatus.Stopped, string.Empty);
        if (saveTooNew)
        {
            _registry.MarkSaveTooNew(world.Id, _config.ServerImage, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            _saveTooNew.Enqueue((world.Id, _config.ServerImage));
            return (null, SaveTooNewError);
        }

        return (null, NotUpInTimeError);
    }

    /// <summary>True when the current server image already refused this world's save as written by a newer build
    /// (#2464) — what the portal and the fleet page show as "needs a newer server". The mark of another image
    /// does not count: a fleet update may well open the save.</summary>
    public bool NeedsNewerServer(WorldRecord world) => world.NeedsNewerServerThan(_config.ServerImage);

    /// <summary>Whether a wake of this world is skipped because of that mark: the same image, refused less than
    /// <see cref="SaveTooNewRecheckSeconds"/> ago. The arcade picker skips such worlds too.</summary>
    public bool WakeBlockedBySaveTooNew(WorldRecord world)
        => NeedsNewerServer(world)
           && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - world.SaveTooNewUnix < SaveTooNewRecheckSeconds;

    /// <summary>Worlds whose wake the server image refused as "save too new" since this was last called (#2464),
    /// emptied by the read — the reaper logs them, once per refusal, so the operator learns about a fleet image
    /// that lags behind its players' saves.</summary>
    public IReadOnlyList<(string WorldId, string Image)> DrainSaveTooNewWorlds()
    {
        var drained = new List<(string, string)>();
        while (_saveTooNew.TryDequeue(out var entry))
        {
            drained.Add(entry);
        }

        return drained;
    }

    /// <summary>Stops a world's instance on request (the owner's "stop now"; the usual path is the
    /// instance's own idle shutdown). BLOCKS until the container is down — use
    /// <see cref="StopWorldInBackground"/> on anything that answers an HTTP request.</summary>
    public void StopWorld(WorldRecord world)
    {
        _launcher.Stop(world.ContainerId);
        _registry.SetWorldStatus(world.Id, WorldStatus.Stopped, string.Empty);
    }

    /// <summary>Same stop, off the request path (issue #519). `docker stop` waits out the container's
    /// stop-timeout (180 s) while the instance drains and saves, and the CLI wrapper waits 120 s on top —
    /// doing that inline meant the admin UI hung for two minutes and the browser gave up before the
    /// redirect ever arrived. The registry is marked stopped IMMEDIATELY so the operator's next page
    /// render is truthful; the container goes down behind it.</summary>
    public void StopWorldInBackground(WorldRecord world)
    {
        string containerId = world.ContainerId; // captured before SetWorldStatus clears it
        _registry.SetWorldStatus(world.Id, WorldStatus.Stopped, string.Empty);
        StopContainerInBackground(containerId);
    }

    private void StopContainerInBackground(string containerId)
    {
        // LongRunning = its OWN thread, not a pooled one. `docker stop` blocks for as long as the world takes
        // to drain (up to the 180 s stop-timeout), and parking a thread-pool thread for minutes is how you
        // starve every other request on a busy host — the very thing this method exists to avoid.
        BackgroundStopForTest = Task.Factory.StartNew(
            () =>
            {
                try
                {
                    _launcher.Stop(containerId);
                }
                catch (InvalidOperationException)
                {
                    // The CLI could not even be started (no docker on this host). Nobody is awaiting this
                    // task, so swallow it exactly like the launcher's own best-effort stop rather than
                    // leaving a faulted task nobody observes; the reaper still reconciles container state.
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach,
            TaskScheduler.Default);
    }

    /// <summary>Test seam: the drain started by the last <see cref="StopWorldInBackground"/>, so a test can
    /// await it instead of racing it. Nothing in production reads this — the whole point is not to wait.</summary>
    public Task? BackgroundStopForTest { get; private set; }

    /// <summary>How long <see cref="IsDownAsync"/> waits for a container that is still saving after a stop.</summary>
    public TimeSpan DrainPatience { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Whether a world is stopped and its container really down (#4737). "Stopped" alone is not enough: the
    /// registry says so the moment the owner presses Stop, while the instance still saves. That mostly takes a few
    /// seconds, so this waits a little before it says no.</summary>
    public async Task<bool> IsDownAsync(string worldId)
    {
        var deadline = DateTimeOffset.UtcNow + DrainPatience;
        while (_registry.GetWorld(worldId) is { Status: WorldStatus.Stopped })
        {
            if (!_launcher.IsWorldRunning(worldId))
            {
                return true;
            }

            if (DateTimeOffset.UtcNow >= deadline)
            {
                return false;
            }

            await Task.Delay(500).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>Runs <paramref name="work"/> on a world's save files while nobody can wake the world (#4737): under its wake
    /// lock, with status and container read again. False, and nothing done, when the world is up or being woken.</summary>
    public async Task<bool> WhileDownAsync(string worldId, Action work)
    {
        var gate = _wakeLocks.GetOrAdd(worldId, _ => new SemaphoreSlim(1, 1));
        if (!await gate.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false))
        {
            return false; // a join is waking it right now
        }

        try
        {
            if (_registry.GetWorld(worldId) is not { Status: WorldStatus.Stopped } || _launcher.IsWorldRunning(worldId))
            {
                return false;
            }

            work();
            return true;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Emergency lever: kills the instance outright (SIGKILL, no drain, no save) for a container
    /// that will not go down on its own. Everything since the last autosave is lost, so this is the
    /// operator's last resort, never the normal stop. Fast enough to stay on the request path.</summary>
    public void KillWorld(WorldRecord world)
    {
        _launcher.Kill(world.ContainerId);
        _registry.SetWorldStatus(world.Id, WorldStatus.Stopped, string.Empty);
    }

    /// <summary>
    /// Removes a world for good: stop the instance first (so no container keeps running under a deleted
    /// registry row), drop the now-unreachable container object, optionally erase the saves, then delete
    /// the registry row last — a crash mid-way leaves a stopped world, never an orphan container.
    /// <paramref name="purgeSaves"/> false keeps <c>&lt;WorldsDir&gt;/&lt;id&gt;</c> (and the archive copy)
    /// on disk for manual recovery, matching the owner-facing delete; true erases both.
    /// </summary>
    public void DeleteWorld(WorldRecord world, bool purgeSaves)
    {
        StopWorld(world);
        _launcher.Remove(world.Id);
        if (purgeSaves)
        {
            SavePaths.DeleteWorldData(_config, world.Id);
        }

        _registry.DeleteWorld(world.Id);
    }

    /// <summary>Pushes a maintenance announcement (#249) into one running instance via its token-gated
    /// POST /announce. Kind: 0 = info, 1 = restart countdown of <paramref name="seconds"/>, 2 = cancel.
    /// False when announcements are unconfigured or the instance did not accept.</summary>
    public async Task<bool> AnnounceInstanceAsync(WorldRecord world, byte kind, string? text, int seconds)
    {
        if (string.IsNullOrEmpty(_config.AnnounceToken))
        {
            return false;
        }

        string url = _config.ProbeViaDockerNetwork
            ? $"http://bbs-world-{world.Id}:31415/announce"
            : $"http://127.0.0.1:{world.HostPort}/announce";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("X-Announce-Token", _config.AnnounceToken);
            request.Content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new { kind, text = text ?? string.Empty, seconds }),
                System.Text.Encoding.UTF8, "application/json");
            using var response = await Http.SendAsync(request).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Drops a player from one running instance via its token-gated <c>POST /kick</c> — the same
    /// channel and the same token as the announcement above. A ban only decides the NEXT join; without this
    /// the player keeps playing until they disconnect on their own. False when the instance is asleep,
    /// unreachable or the kick channel is unconfigured.</summary>
    public async Task<bool> KickInstanceAsync(WorldRecord world, string playerName, string? reason)
    {
        if (string.IsNullOrEmpty(_config.AnnounceToken) || string.IsNullOrWhiteSpace(playerName))
        {
            return false;
        }

        if (world.Status is not (WorldStatus.Running or WorldStatus.Starting))
        {
            return false; // nobody is in there to kick — waking a world to kick nobody would be absurd
        }

        string url = _config.ProbeViaDockerNetwork
            ? $"http://bbs-world-{world.Id}:31415/kick"
            : $"http://127.0.0.1:{world.HostPort}/kick";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("X-Announce-Token", _config.AnnounceToken);
            request.Content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new { playerName, reason = reason ?? string.Empty }),
                System.Text.Encoding.UTF8, "application/json");
            using var response = await Http.SendAsync(request).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Kicks an account out of every world it is currently in — what a fresh fleet ban needs.
    /// Instances only know in-game names, so the visitor log is what makes this possible at all; a player
    /// who never joined a hosted world has nothing to kick. Returns how many kicks were accepted.</summary>
    public async Task<int> KickAccountEverywhereAsync(string accountId)
    {
        var byWorld = _registry.ListVisitorNamesForAccount(accountId)
            .Select(v => (World: _registry.GetWorld(v.WorldId), v.PlayerName))
            .Where(v => v.World is { Status: WorldStatus.Running or WorldStatus.Starting })
            .ToList();
        if (byWorld.Count == 0)
        {
            return 0;
        }

        // '@key' = a locale key the client resolves in the player's language; the ban REASON is deliberately
        // not carried here — the player reads it in full on the ban screen at their next login.
        var results = await Task.WhenAll(byWorld.Select(v =>
            KickInstanceAsync(v.World!, v.PlayerName, "@ui.kick.banned"))).ConfigureAwait(false);
        return results.Count(ok => ok);
    }

    /// <summary>Fans a maintenance announcement out to one world or the whole fleet (every active
    /// instance), in parallel with the shared 3 s HTTP timeout so one dead instance can't stall the
    /// operation. Returns (reached, targeted) for the operator's feedback line.</summary>
    public async Task<(int Reached, int Targets)> AnnounceAsync(byte kind, string? text, int seconds, string? worldId = null)
    {
        var targets = worldId is null
            ? _registry.ListActiveWorlds()
            : _registry.GetWorld(worldId) is { } single ? new List<WorldRecord> { single } : new List<WorldRecord>();

        if (targets.Count == 0)
        {
            return (0, 0);
        }

        var results = await Task.WhenAll(targets.Select(w => AnnounceInstanceAsync(w, kind, text, seconds))).ConfigureAwait(false);
        return (results.Count(ok => ok), targets.Count);
    }

    /// <summary>Reconciles registry state with reality: a world marked active whose container has exited
    /// (idle shutdown is the normal case) is marked stopped, so joins wake it cleanly and world lists tell
    /// the truth. Called periodically by the host's background loop. Each world is reconciled under its
    /// wake lock (#415): the container probe takes seconds, and writing a stale Stopped/"" over a wake
    /// that happened in that window would make the next join `docker rm -f` the freshly started container.
    /// A held lock means a join is waking or probing the world right now — skip it this pass.</summary>
    public int Reap()
    {
        int reaped = 0;
        foreach (var world in _registry.ListActiveWorlds())
        {
            var gate = _wakeLocks.GetOrAdd(world.Id, _ => new SemaphoreSlim(1, 1));
            if (!gate.Wait(0))
            {
                continue;
            }

            try
            {
                // Re-read under the lock: the listed row may predate a wake that has since run.
                if (_registry.GetWorld(world.Id) is not { } fresh
                    || fresh.Status is not (WorldStatus.Running or WorldStatus.Starting))
                {
                    continue;
                }

                if (!_launcher.IsRunning(fresh.ContainerId))
                {
                    _registry.SetWorldStatus(fresh.Id, WorldStatus.Stopped, string.Empty);
                    _registry.TouchWorldActive(fresh.Id); // it WAS just running — inactivity starts now
                    reaped++;
                }
            }
            finally
            {
                gate.Release();
            }
        }

        _metrics.Reaped(reaped);
        return reaped;
    }

    /// <summary>Archives stopped worlds whose last activity predates the configured window: saves move
    /// to the archive folder, status flips to archived. Joining later restores them transparently.
    /// Time is passed in so the sweep is testable; returns the number archived.</summary>
    public int ArchiveSweep(long nowUnix)
    {
        if (_config.ArchiveAfterMonths <= 0)
        {
            return 0;
        }

        long cutoff = nowUnix - (long)_config.ArchiveAfterMonths * 30 * 86400;
        int archived = 0;
        foreach (var world in _registry.ListArchiveCandidates(cutoff))
        {
            var gate = _wakeLocks.GetOrAdd(world.Id, _ => new SemaphoreSlim(1, 1));
            if (!gate.Wait(0))
            {
                continue; // a join is waking this world right now — clearly not archive material
            }

            try
            {
                // Re-read under the lock (#416): the candidate row may predate a wake. A woken world is
                // no longer Stopped; one that woke and idle-stopped again since the listing shows a fresh
                // last-start. Both must be spared, and the live-container guard must use the FRESH
                // container id — the stale candidate row always carries "", so IsRunning("") proves nothing.
                if (_registry.GetWorld(world.Id) is not { } fresh
                    || fresh.Status != WorldStatus.Stopped
                    || fresh.LastStartedUnix >= cutoff
                    || _launcher.IsRunning(fresh.ContainerId))
                {
                    continue;
                }

                SavePaths.MoveToArchive(_config, world.Id);
                _registry.SetWorldStatus(world.Id, WorldStatus.Archived, string.Empty);
                archived++;
            }
            finally
            {
                gate.Release();
            }
        }

        _metrics.Archived(archived);
        return archived;
    }
}
