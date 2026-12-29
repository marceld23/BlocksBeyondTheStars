// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.Weather;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What the weather actually DOES to the world (#900). Before this, weather cost a few °C and put fires
/// out; now it can hurt you, help you and leave a mark:
/// <list type="bullet">
/// <item>Corrosive and falling weather (acid rain, ember fall, meteor shower) drains the suit and then
/// health — but only out in the open, so a roof is a real answer.</item>
/// <item>An ion storm is the inversion: dangerous to your instruments, but it CHARGES an exposed suit,
/// so bad weather becomes something you might go out into on purpose.</item>
/// <item>Rain waters the ground (planted flora regrows faster), a spore bloom fattens the harvest,
/// blowing dust and ionised air shorten scanner range, violent weather makes creatures hunker down.</item>
/// <item>Snow settles as real blocks on a hard budget — on open ground, never on what a player built and never right
/// beside one (#4352) — tracked in its own deposit table so the melt pass can never remove snow a player placed.</item>
/// <item>#4677: a sandstorm leaves drifts of the world's own sand through the very same pass (<see cref="WeatherDepositKind"/>);
/// what is special about sand lives in <c>GameServerSandDrifts</c>.</item>
/// </list>
/// Gated by the same "Environmental hazards" world option as the temperature hazard
/// (<see cref="Shared.Configuration.GameRules.TemperatureHazardsEnabled"/>) — no new rule, so a
/// save-baked <c>RulesOverride</c> cannot silently drop it.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Suit drain per second at full intensity, before the hazard tier scales it. Deliberately
    /// gentler than the temperature hazard: weather passes, and you can walk out of it.</summary>
    private const float WeatherSuitDrainPerSecond = 1.2f;

    /// <summary>Health per second once the suit is empty and you stay out in corrosive weather.</summary>
    private const float WeatherDamagePerSecond = 1.4f;

    /// <summary>An exposed suit gains this much per second in a full-strength ion storm — the reason to
    /// walk INTO the storm instead of away from it.</summary>
    private const float IonChargePerSecond = 2.6f;

    /// <summary>Seconds between snow accumulation/melt passes.</summary>
    private const double DepositInterval = 2.0;

    /// <summary>Cells the snow pass may place or melt in one go — the whole budget of the feature.</summary>
    private const int DepositsPerPass = 8;

    /// <summary>Hard ceiling on weather-placed cells per world, so a long blizzard cannot grow the save
    /// without bound. The drifts farthest from every player make room once it's reached (#4351).</summary>
    private const int MaxDepositsPerWorld = 2000;

    /// <summary>How far from a player snow may settle. Beyond it nobody would see it land anyway.</summary>
    private const int DepositRadius = 22;

    /// <summary>#4352: no drift settles this close to a player — sideways, up or down. It used to appear under their feet
    /// or in the cell they were about to build in, and pushed them aside.</summary>
    private const int SnowClearZone = 2;

    /// <summary>Warm seconds a deposited cell survives before it melts away.</summary>
    private const double DepositMeltSeconds = 45.0;

    /// <summary>The weakest weather (intensity 0..1) that lays anything down.</summary>
    private const float DepositMinIntensity = 0.25f;

    private ushort _weatherSnowId;
    private bool _weatherIdsResolved;

    /// <summary>One kind of weather deposit on the active world (#4677): the block it lays and its ledger. The settling and
    /// clearing passes take one of these, so snow and blown sand share the budget, the limit and the protected places.
    /// <paramref name="Sand"/> = the drifts of a sandstorm, which lie in tongues and keep clear of more (see
    /// <c>GameServerSandDrifts</c>).</summary>
    private readonly record struct WeatherDepositKind(ushort Block, Dictionary<Vector3i, double> Cells, bool Sand);

    /// <summary>The weather snow of the active world.</summary>
    private WeatherDepositKind SnowDeposits()
    {
        if (!_weatherIdsResolved)
        {
            _weatherIdsResolved = true;
            _weatherSnowId = _content.GetBlock("snow")?.NumericId.Value ?? 0;
        }

        return new WeatherDepositKind(_weatherSnowId, _worlds.Active.WeatherDeposits, Sand: false);
    }

    /// <summary>Per-tick weather gameplay: player effects first (cheap, per player), then the throttled
    /// snow pass. Called from <c>TickWeather</c>, so it already runs per resident world.</summary>
    private void TickWeatherEffects(double dt)
    {
        foreach (var session in JoinedInActiveWorld())
        {
            ApplyWeatherToPlayer(session, dt);
        }

        _worlds.Active.SinceWeatherDeposit += dt;
        if (_worlds.Active.SinceWeatherDeposit >= DepositInterval)
        {
            _worlds.Active.SinceWeatherDeposit = 0;
            TickWeatherDeposits();
        }
    }

    /// <summary>Corrosive/falling weather hurts, an ion storm charges — both only under open sky, and
    /// never to someone sheltered, aboard a ship or on a station.</summary>
    private void ApplyWeatherToPlayer(PlayerSession session, double dt)
    {
        var p = session.State;
        if (p.InEva || p.AboardShip || p.GodMode || session.OtherSide || p.Health <= 0f || InStation(p.PlayerId)) // #3904: no weather over there
        {
            return;
        }

        var (state, intensity) = BiomeWeatherAt(p.Position);
        if (intensity <= 0.01f)
        {
            return;
        }

        bool sheltered = RoofedAt(p.Position);
        if (state == "ion_storm")
        {
            // The one weather you WANT to be caught in: an exposed suit soaks up the charge.
            float max = MaxSuitEnergy(p); // #2297: a worn battery soaks up more
            if (!sheltered && p.SuitEnergy < max)
            {
                p.SuitEnergy = Math.Min(max, p.SuitEnergy + (float)(dt * IonChargePerSecond * intensity));
            }

            return;
        }

        if (!Rules.TemperatureHazardsEnabledFor(p.ModeOverride) || sheltered)
        {
            return;
        }

        // Acid eats through a suit, embers scorch it, meteorite grit shreds it. All three are survivable
        // and readable: the suit buffer goes first, health only once it's gone. #2063: acid bites by its PRECIPITATION,
        // not by the event's name — a storm that rains acid (a type's `precipitation`, the toxic storm) burns like acid rain.
        string precip = PrecipitationFor(state, CurrentTemperature(state, _dayFraction, p.Position));
        float bite = precip == "acid" ? (state == "toxic_storm" ? 1.3f : 1.0f)
            : state switch
            {
                "ember_fall" => 0.75f,
                "meteor_shower" => 0.6f,
                _ => 0f,
            };

        if (bite <= 0f)
        {
            return;
        }

        float scale = bite * intensity * Rules.HazardSeverityFactor;
        if (p.SuitEnergy > 0f)
        {
            p.SuitEnergy = Math.Max(0f, p.SuitEnergy - (float)(dt * WeatherSuitDrainPerSecond * scale));
        }
        else
        {
            DamagePlayer(p, (float)(dt * WeatherDamagePerSecond * scale));
        }
    }

    // ---------------- Queries other systems ask ----------------

    /// <summary>How fast a harvested plant grows back here right now: rain waters the ground, a dry
    /// season and a scorching sky slow it. 1 = the plain rate (#900). #3041: the four seasons on top — spring speeds it,
    /// autumn and winter slow it (<see cref="PlanetSeasons.GrowthFactor"/>), on a world with or without changing weather.
    /// #3993/#3994: the season at this cell — one season all year grows at the plain rate, the tropics too.</summary>
    private double WeatherRegrowFactor(Vector3i pos)
    {
        double season = ActiveSeasonAt(new Vector3f(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f)).Growth;
        if (_planetWeatherMode != "dynamic")
        {
            return season;
        }

        var at = new Vector3f(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);
        var (state, intensity) = BiomeWeatherAt(at);
        string precip = PrecipitationFor(state, CurrentTemperature(state, _dayFraction, at));
        double factor = precip switch
        {
            "rain" => 1.0 + 0.9 * intensity,     // a downpour nearly halves the wait
            "drizzle" => 1.0 + 0.5 * intensity,
            "sleet" or "snow" => 1.0,
            "acid" => 0.6,                        // corrosive rain is no help at all
            "ash" or "sandstorm" or "dust" => 0.75,
            _ => state == "heatwave" ? 0.65 : 1.0,
        };

        // The season leans on it too, so a dry spell is felt even between showers.
        return factor * (0.85 + 0.3 * _sim.Wetness(_systemTimeDays)) * season;
    }

    /// <summary>Test seam: how far a scan pulse reaches under the current sky (1 = unimpeded).</summary>
    public double WeatherScanFactorForTest() => WeatherScanFactor();

    /// <summary>Test seam: how fast harvested flora grows back at a cell right now (1 = the plain rate).</summary>
    public double WeatherRegrowFactorForTest(Vector3i pos) => WeatherRegrowFactor(pos);

    /// <summary>Scanner/beacon range multiplier for the current weather — blown grit and ionised air cut
    /// a pulse short (#900).</summary>
    private double WeatherScanFactor()
        => _weatherState switch
        {
            "ion_storm" => 0.45,
            "gale" => 0.7,
            "fog" => 0.65,
            "blizzard" => 0.6,
            "toxic_storm" => 0.6, // #2064
            "storm" => 0.8,
            _ => PrecipitationFor(_weatherState, 20f) == "sandstorm" ? 0.55 : 1.0,
        };

    /// <summary>Extra flora yield during a spore bloom — the harvest reason to head out into it.</summary>
    public int WeatherHarvestBonus()
        => _weatherState == "spore_bloom" && _weatherIntensity > 0.35f ? 1 : 0;

    /// <summary>How lively the fauna is right now: in violent weather animals hunker down (#900).</summary>
    public double WeatherCreatureActivity()
        => WeatherCatalog.Find(_weatherState)?.Family switch
        {
            WeatherFamily.Violent => 1.0 - 0.55 * _weatherIntensity,
            WeatherFamily.Exotic => 1.0 - 0.35 * _weatherIntensity,
            WeatherFamily.Obscuring => 1.0 - 0.2 * _weatherIntensity,
            _ => 1.0,
        };

    // ---------------- Snow and sand that settle (hard budget) ----------------

    /// <summary>Lays down and melts weather snow, and lays down and carries away sand drifts (#4677). Everything about this
    /// pass is bounded: it only runs every <see cref="DepositInterval"/> s, only near a player, places at most
    /// <see cref="DepositsPerPass"/> cells, and never exceeds <see cref="MaxDepositsPerWorld"/> per world
    /// — a blizzard must not be able to grow the save or flood the network.</summary>
    private void TickWeatherDeposits()
    {
        if (_content.GetPlanet(_worlds.Active.PlanetType)?.Void == true)
        {
            return;
        }

        var snow = SnowDeposits();
        var sand = SandDeposits();
        bool snowing = snow.Block != 0 && ShouldAccumulateSnow();
        bool sandstorm = sand.Block != 0 && SandstormAtAnyPlayer();
        if (!snowing && !sandstorm && snow.Cells.Count == 0 && sand.Cells.Count == 0)
        {
            return; // nothing to lay down or clear — don't open an empty transaction
        }

        // #1505: one commit per pass (deposits + melts), not one per cell.
        _repo.RunInTransaction(() =>
        {
            if (snowing)
            {
                AccumulateDeposits(snow);
            }

            MeltSnow(snow);
            if (sandstorm)
            {
                AccumulateDeposits(sand);
            }
            else
            {
                CarrySandAway(sand);
            }
        });
    }

    /// <summary>Snow only settles while snow is genuinely falling on this world.</summary>
    private bool ShouldAccumulateSnow()
    {
        if (_planetWeatherMode != "dynamic" || _weatherIntensity < DepositMinIntensity)
        {
            return false;
        }

        if (ActiveWorldHasHemispheres)
        {
            return SnowFallsNearAnyPlayer(); // #3994: a northern winter may snow while the south has summer
        }

        string precip = PrecipitationFor(_weatherState, CurrentTemperature(_weatherState, _dayFraction));
        return precip is "snow" && CurrentTemperature(_weatherState, _dayFraction) <= 1f;
    }

    private void AccumulateDeposits(WeatherDepositKind kind)
    {
        MakeRoomForDeposits(kind, MaxDepositsPerWorld - DepositsPerPass);
        int budget = Math.Min(DepositsPerPass, MaxDepositsPerWorld - kind.Cells.Count);
        int placed = 0;
        bool byLatitude = !kind.Sand && ActiveWorldHasHemispheres; // #3994
        foreach (var session in JoinedInActiveWorld())
        {
            if (placed >= budget)
            {
                break;
            }

            var p = session.State;
            if (p.InEva || p.AboardShip || (byLatitude && !SnowFallsAtLatitude(p.Position.Z))
                || (kind.Sand && !SandstormAt(session)))
            {
                continue;
            }

            for (int attempt = 0; attempt < DepositsPerPass * 2 && placed < budget; attempt++)
            {
                int x = (int)Math.Floor(p.Position.X) + _weatherDepositRng.Next(-DepositRadius, DepositRadius + 1);
                int z = (int)Math.Floor(p.Position.Z) + _weatherDepositRng.Next(-DepositRadius, DepositRadius + 1);
                if (!TryFindDepositSurface(kind, x, (int)Math.Round(p.Position.Y), z, out var cell))
                {
                    continue;
                }

                if (kind.Cells.ContainsKey(cell))
                {
                    continue;
                }

                if (kind.Sand)
                {
                    placed += LaySandTongue(kind, cell, budget - placed); // #4677: a small drift along the wind, not one lone cell
                    continue;
                }

                DepositAt(kind, cell, DepositMeltSeconds);
                placed++;
            }
        }
    }

    /// <summary>#4351: at the limit the drifts farthest from every player go, down to <paramref name="keep"/> and within the
    /// pass budget — only those outside the settling radius, so none vanishes beside anybody. A table that was full used to
    /// stop the snow on the whole world for good. Entries whose snow is long gone (a save from before #4351 kept them when a
    /// drift was shovelled) go first.</summary>
    private void MakeRoomForDeposits(WeatherDepositKind kind, int keep)
    {
        var deposits = kind.Cells;
        if (deposits.Count <= keep)
        {
            return;
        }

        var far = new List<(Vector3i Cell, int Distance)>();
        foreach (var cell in new List<Vector3i>(deposits.Keys))
        {
            if (_world.IsChunkLoaded(WorldConstants.WorldToChunk(cell)) && _world.GetBlockIfLoaded(cell).Value != kind.Block)
            {
                ForgetWeatherDeposit(deposits, cell);
            }
            else if (DistanceToNearestPlayer(cell) is var distance && distance > DepositRadius)
            {
                far.Add((cell, distance));
            }
        }

        far.Sort((a, b) => b.Distance.CompareTo(a.Distance));
        int gone = 0;
        foreach (var (cell, _) in far)
        {
            if (gone >= DepositsPerPass || deposits.Count <= keep)
            {
                break;
            }

            if (kind.Sand && SandDriftHeld(cell))
            {
                continue; // #4677: the limit pulls the ground from under nothing either
            }

            RemoveDrift(kind, cell);
            gone++;
        }
    }

    /// <summary>Blocks from a cell to the nearest joined player of the active world, the larger of the two horizontal
    /// distances (the settling area is a square); without any player everything is far.</summary>
    private int DistanceToNearestPlayer(Vector3i cell)
    {
        int nearest = int.MaxValue;
        foreach (var s in JoinedInActiveWorld())
        {
            var feet = s.State.Position.ToBlock();
            int dx = Math.Abs(WorldConstants.WrapDeltaX(cell.X - feet.X, _world.Circumference));
            int dz = Math.Abs(WorldConstants.WrapDeltaZ(cell.Z - feet.Z, _world.Circumference));
            nearest = Math.Min(nearest, Math.Max(dx, dz));
        }

        return nearest;
    }

    /// <summary>Lays one deposit block and tracks it for the clearing pass (memory + save row) with the seconds it lasts, under
    /// its canonical cell (#4351: near the longitude seam a raw one was never found again).</summary>
    private void DepositAt(WeatherDepositKind kind, Vector3i cell, double seconds)
    {
        cell = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        _world.SetBlock(cell, new BlockId(kind.Block));
        // Weather-placed blocks are still block edits, so clients MUST be told or they'd only
        // see the snow after a chunk reload. Blown sand says it was moved (#3173), so no drift sounds like somebody building.
        BroadcastToWorld(new BlockChanged { X = cell.X, Y = cell.Y, Z = cell.Z, Block = kind.Block, Moved = kind.Sand });
        kind.Cells[cell] = seconds;
        _repo.SaveWeatherDeposit(_world.LocationId, cell, kind.Block, seconds);
    }

    /// <summary>Takes a deposit's melt entry out of the table before its block slides away (#1367): snow and sand are
    /// granular, and a deposit that fell off a ledge used to lose its entry — fallen snow never melted. Null for
    /// anything that is not a tracked deposit. <see cref="TrackWeatherDeposit"/> puts it back where the block lands.</summary>
    private double? TakeWeatherDeposit(Vector3i cell)
    {
        cell = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        return ForgetWeatherDeposit(_worlds.Active.WeatherDeposits, cell, out double timer)
            || ForgetWeatherDeposit(_worlds.Active.SandDrifts, cell, out timer) ? timer : null;
    }

    private void TrackWeatherDeposit(Vector3i cell, ushort block, double timer)
    {
        cell = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        var cells = block == SnowDeposits().Block ? _worlds.Active.WeatherDeposits : _worlds.Active.SandDrifts;
        cells[cell] = timer;
        _repo.SaveWeatherDeposit(_world.LocationId, cell, block, timer);
    }

    private bool ForgetWeatherDeposit(Dictionary<Vector3i, double> deposits, Vector3i cell) => ForgetWeatherDeposit(deposits, cell, out _);

    private bool ForgetWeatherDeposit(Dictionary<Vector3i, double> deposits, Vector3i cell, out double timer)
    {
        if (!deposits.Remove(cell, out timer))
        {
            return false;
        }

        _repo.DeleteWeatherDeposit(_world.LocationId, cell);
        return true;
    }

    /// <summary>BlockSet hook (#4351): a drift's cell that holds anything but snow now — shovelled, built over, burnt, stamped —
    /// is no drift any more. Its entry used to stay: it counted toward the limit, used up the thaw budget, and took the snow
    /// block a player put there later.</summary>
    private void OnWeatherSnowCellSet(LoadedWorld world, Vector3i cell)
    {
        if (world.WeatherDeposits.Count == 0 || !world.WeatherDeposits.ContainsKey(cell)
            || world.World.GetBlockIfLoaded(cell).Value == (_content.GetBlock("snow")?.NumericId.Value ?? 0))
        {
            return;
        }

        world.WeatherDeposits.Remove(cell);
        _repo.DeleteWeatherDeposit(world.LocationId, cell);
    }

    /// <summary>Finds the air cell resting on the first solid block below the player's level in this
    /// column, if it sees the sky. Reads only already-loaded chunks — the pass never generates.</summary>
    private bool TryFindDepositSurface(WeatherDepositKind kind, int x, int fromY, int z, out Vector3i cell)
    {
        cell = default;
        for (int y = fromY + 8; y > fromY - 12; y--)
        {
            var here = _world.GetBlockIfLoaded(new Vector3i(x, y, z));
            if (here.Value == 0)
            {
                continue;
            }

            // Never stack snow on snow or lay it on a fluid or liquid surface (water, lava, oil, gas) — it would float.
            // #4677: blown sand lies on the world's own natural ground alone, which leaves out every road, floor, plant and field.
            if (kind.Sand
                    ? !IsDriftGround(kind, new Vector3i(x, y, z), here)
                    : here.Value == kind.Block || IsFluid(here.Value) || IsLiquid(here))
            {
                return false;
            }

            var above = new Vector3i(x, y + 1, z);
            if (_world.GetBlockIfLoaded(above).Value != 0 || !SkyExposed(above))
            {
                return false;
            }

            // #3135: the sky test reads only world blocks, so a parked hull did not shelter its own floor — drifts formed
            // inside the ship and lifted it a block on the next join. Nor does snow settle close to a player (#4352), nor in
            // a lift shaft (#3162): the platform is no block, so the drift would land under it and block the lift. And never
            // on what a player built (#4352): a roof in a blizzard was more shovelling than building. The painted snow cap
            // still covers it; natural ground, dug ground and generated villages keep their drifts.
            if (InShipInterior(above) || UnderParkedShip(above) || GearKeepsFree(above) || PlayerIsClose(above) || InLiftShaft(above) || IsPlayerBuilt(new Vector3i(x, y, z)))
            {
                return false;
            }

            cell = WorldConstants.CanonicalBlock(above, _world.Circumference);
            return true;
        }

        return false;
    }

    /// <summary>#4352: whether the cell lies in the clear zone around a joined player of the active world
    /// (<see cref="SnowClearZone"/> blocks to every side of their feet). It used to be their own cell alone (#3135).</summary>
    private bool PlayerIsClose(Vector3i cell)
    {
        foreach (var s in JoinedInActiveWorld())
        {
            var feet = s.State.Position.ToBlock();
            if (Math.Abs(cell.Y - feet.Y) <= SnowClearZone
                && Math.Abs(WorldConstants.WrapDeltaX(cell.X - feet.X, _world.Circumference)) <= SnowClearZone
                && Math.Abs(WorldConstants.WrapDeltaZ(cell.Z - feet.Z, _world.Circumference)) <= SnowClearZone)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>#3135: whether a cell holds a layer that comes and goes by itself — weather snow and blown sand (the clearing pass owns them)
    /// or a festival deposit. A parked ship must never stand on one (<c>PadSurfaceY</c> skips them): a winter drift on a
    /// sampled pad column lifted Lyxette's re-parked ship a block on the next join, the drift melted a minute later, and
    /// the hull hovered over his floor with him inside its raised floor. A built block under the snow still counts.</summary>
    private bool IsTransientDeposit(Vector3i cell)
    {
        var weather = _worlds.Active.WeatherDeposits;
        var sand = _worlds.Active.SandDrifts; // #4677
        if ((weather.Count > 0 || sand.Count > 0) && WorldConstants.CanonicalBlock(cell, _world.Circumference) is var at
            && (weather.ContainsKey(at) || sand.ContainsKey(at)))
        {
            return true;
        }

        return IsFestivalDeposit(cell);
    }

    /// <summary>Melts weather snow once the air turns warm, bounded to the same per-pass budget. Only cells in the deposit
    /// table are ever removed, so a player's own snow blocks are untouchable here. A drift whose chunk is not loaded keeps
    /// its entry and goes when somebody comes back (#4351: the entry used to be dropped and the block stayed for good).</summary>
    private void MeltSnow(WeatherDepositKind kind, bool force = false)
    {
        if (kind.Cells.Count == 0)
        {
            return;
        }

        bool byLatitude = ActiveWorldHasHemispheres; // #3994: each drift thaws by its own hemisphere's season
        bool warm = !byLatitude && CurrentTemperature(_weatherState, _dayFraction) > 2f;
        if (!byLatitude && !warm && !force)
        {
            return; // still freezing — the snow stays
        }

        ClearDeposits(kind, key => byLatitude ? ReferenceTemperatureAtLatitude(key.Z) > 2f : warm, force);
    }

    /// <summary>One clearing pass: ages every deposit <paramref name="ages"/> says yes to, loaded or not, and takes away those
    /// whose time is up (all of them with <paramref name="force"/>) — within the pass budget, only in loaded chunks, and not
    /// while <paramref name="held"/> (null = nothing) holds a cell.</summary>
    private void ClearDeposits(WeatherDepositKind kind, Func<Vector3i, bool> ages, bool force, Func<Vector3i, bool>? held = null)
    {
        var deposits = kind.Cells;
        var doomed = new List<Vector3i>(DepositsPerPass);
        foreach (var key in new List<Vector3i>(deposits.Keys))
        {
            if (ages(key))
            {
                deposits[key] -= DepositInterval;
            }

            if (doomed.Count < DepositsPerPass && (force || deposits[key] <= 0)
                && _world.IsChunkLoaded(WorldConstants.WorldToChunk(key)) && held?.Invoke(key) != true)
            {
                doomed.Add(key);
            }
        }

        foreach (var cell in doomed)
        {
            RemoveDrift(kind, cell);
        }
    }

    /// <summary>Takes one tracked drift away as if it had melted: its entry, its save row and its block. Only ever clears a
    /// cell that still holds the block the weather put there. A drift in a chunk that is not loaded goes from the store alone;
    /// nothing is generated for it.</summary>
    private void RemoveDrift(WeatherDepositKind kind, Vector3i cell)
    {
        if (!ForgetWeatherDeposit(kind.Cells, cell) || kind.Block == 0)
        {
            return;
        }

        if (!_world.IsChunkLoaded(WorldConstants.WorldToChunk(cell)))
        {
            if (_world.ClearStoredBlock(cell, new BlockId(kind.Block)))
            {
                MarkFarTileDirty(_worlds.Active, cell);
            }

            return;
        }

        if (_world.GetBlockIfLoaded(cell).Value == kind.Block)
        {
            _world.SetBlock(cell, new BlockId(0));
            // #3173: a thaw is not mining — Moved keeps the client's crumble and mining crunch off the melting drift.
            BroadcastToWorld(new BlockChanged { X = cell.X, Y = cell.Y, Z = cell.Z, Block = 0, Moved = true });
            OnSupportRemoved(cell); // #1367: sand someone dropped on the drift comes down with the thaw
        }
    }

    /// <summary>#3162: clears one tracked drift (weather snow or blown sand) at a cell as if it had melted (block, save row,
    /// broadcast) — the lift platform's way through its shaft. Only the pass's own drifts are in the tables, so a player's snow
    /// stays.</summary>
    private void ClearWeatherDepositAt(Vector3i cell)
    {
        cell = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        RemoveDrift(SnowDeposits(), cell);
        RemoveDrift(SandDeposits(), cell);
    }

    /// <summary>Test seam: lays a tracked weather-snow block at a cell exactly as a blizzard would.</summary>
    public void DepositWeatherSnowForTest(int x, int y, int z)
        => DepositAt(SnowDeposits(), new Vector3i(x, y, z), DepositMeltSeconds);

    /// <summary>Test seam: the cell the snow pass would lay a drift in for this column (false = none).</summary>
    internal bool SnowSurfaceForTest(int x, int fromY, int z, out Vector3i cell)
        => TryFindDepositSurface(SnowDeposits(), x, fromY, z, out cell);

    /// <summary>Test seam: one melt pass with the thaw forced (every tracked deposit within the pass budget goes).</summary>
    public void MeltWeatherSnowForTest() => MeltSnow(SnowDeposits(), force: true);

    /// <summary>Test seam: one settling pass, as in a snowfall.</summary>
    internal void AccumulateSnowForTest() => AccumulateDeposits(SnowDeposits());

    /// <summary>Test seam: makes room in the drift table down to <paramref name="keep"/> entries, as at the limit.</summary>
    internal void MakeRoomForSnowForTest(int keep) => MakeRoomForDeposits(SnowDeposits(), keep);

    /// <summary>Test seam: the cells the melt pass currently tracks on the active world.</summary>
    public IReadOnlyCollection<Vector3i> WeatherDepositCellsForTest => _worlds.Active.WeatherDeposits.Keys;

    // ---------------- Forecast (the weather scanner gadget) ----------------

    /// <summary>Reads the sky for a player: what it's doing here now, the next few episodes with their ETA,
    /// and how far off the nearest front is. The peek forks the model's RNG stream, so asking never nudges
    /// the world's actual weather (#900).</summary>
    private void SendWeatherForecast(PlayerSession session) => Send(session, BuildWeatherForecast(session));

    private WeatherForecast BuildWeatherForecast(PlayerSession session)
    {
        var (state, _) = BiomeWeatherAt(session.State.Position);
        var forecast = new WeatherForecast
        {
            Current = state,
            CurrentEndsInSeconds = (float)Math.Max(0, _sim.Duration - _sim.Elapsed),
            FrontDistance = (float)_sim.NearestFront(session.State.Position.X, _world.Circumference).Distance,
            SeasonWetness = (float)_sim.Wetness(_systemTimeDays),
        };

        foreach (var (next, startsIn, duration) in _sim.Forecast(WeatherForecastEpisodes, WeatherCtx()))
        {
            forecast.Upcoming.Add(new WeatherForecastEntry
            {
                State = next,
                StartsInSeconds = (float)startsIn,
                DurationSeconds = (float)duration,
            });
        }

        return forecast;
    }

    /// <summary>Test seam: the forecast the weather scanner would send this player right now.</summary>
    public WeatherForecast? WeatherForecastForTest(string playerId)
        => FindSessionByPlayerId(playerId) is { } s ? BuildWeatherForecast(s) : null;

    /// <summary>Restores this world's persisted weather snow and sand drifts so a restart doesn't strand cells that can
    /// never melt or blow away (mirrors <c>LoadFloraRegrow</c>).</summary>
    private void LoadWeatherDeposits()
    {
        // #3006: the table holds the weather snow AND the festivals' deposits (pumpkins …), told apart by the block. #4677: and
        // the sand of the storms — every other loose ground block, no festival lays one.
        ushort snow = _content.GetBlock("snow")?.NumericId.Value ?? 0;
        foreach (var d in _repo.ListWeatherDeposits(_world.LocationId))
        {
            bool sand = d.Block != snow && _content.BlockById(new BlockId(d.Block))?.Granular == true;
            if (d.Block == snow || snow == 0 || sand)
            {
                // #4351: rows from before were stored under raw cells near the longitude seam.
                var cell = WorldConstants.CanonicalBlock(d.WorldPosition, _world.Circumference);
                (sand ? _worlds.Active.SandDrifts : _worlds.Active.WeatherDeposits)[cell] = d.Timer;
                if (cell != d.WorldPosition)
                {
                    _repo.DeleteWeatherDeposit(_world.LocationId, d.WorldPosition);
                    _repo.SaveWeatherDeposit(_world.LocationId, cell, d.Block, d.Timer);
                }
            }
            else
            {
                _worlds.Active.FestivalDeposits[d.WorldPosition] = d.Block;
            }
        }
    }

    private readonly Random _weatherDepositRng = new(0x5D0F);
}
