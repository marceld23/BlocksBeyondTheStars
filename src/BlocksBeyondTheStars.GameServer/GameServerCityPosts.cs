// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The people of the city buildings (#4208, #4212, #4213; docs/developer/CITY_BUILDINGS.md): the mayor in the Bürgerhaus,
/// the pharmacist behind the pharmacy's counter, the mechanic in the tuning garage, — terrain generation 57, #4480 — the
/// police officer behind the police station's counter, — generation 60, #4593 — the waiter behind the restaurant's and —
/// generation 61, #4619 — the cyborg trader behind the implant shop's and — generation 63, #4682-#4684 — the teacher in the
/// school, the scrap dealer beside the scrapyard and the firefighter in the fire station (<see cref="CityPosts"/>). One resident per <c>mayor</c> / <c>pharmacist</c> / <c>mechanic</c> / <c>police_officer</c> /
/// <c>waiter</c> / <c>cyborg_trader</c> / <c>teacher</c> / <c>scrap_dealer</c> / <c>firefighter</c> marker of an intact settlement, in marker order, after
/// the profession residents and before the children — each from a generator of its own, so a settlement without these
/// markers (every settlement of a world before generation 52) spawns exactly the people it always did, and a settlement
/// with them keeps every other resident's name and look. Like the professions they come on top of the tier's resident
/// cap: a city at its cap still has its mayor, its pharmacist and its mechanic. Each LIVES in its building: the bed there
/// is set aside for the keeper before any other resident takes one (<see cref="ReserveCityPostBeds"/>). Nothing is stored —
/// the people are derived again from the settlement's markers whenever the world's residents are spawned (every boot).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>How far (blocks, horizontally) a city building's own bed lies from its keeper's marker at most — the largest
    /// of the buildings is 15 × 13, so a bed farther away is another house's.</summary>
    internal const float CityPostBedReach = 12f;

    /// <summary>
    /// Sets the bed of each city building aside for its keeper (#4208: the mayor lives in the Bürgerhaus): per post marker, in
    /// marker order, the bed nearest the marker within <see cref="CityPostBedReach"/> leaves <paramref name="beds"/> — before
    /// the resident count is taken and before any other resident picks a bed, so nobody else moves into the keeper's flat and
    /// a city with few beds (an Earth metropolis) never leaves its keeper without one. The list is parallel to the post
    /// markers (null = no bed in reach). A settlement without the markers gets an empty list and keeps every bed.
    /// From terrain generation 63 on (#4682) no keeper takes a child's bed, and a bed on the keeper's own lot goes before a
    /// nearer one of the neighbour's; older worlds keep the people and the beds they have.
    /// </summary>
    private List<Vector3i?> ReserveCityPostBeds(SettlementInstance settlement, List<Vector3i> beds)
    {
        var reserved = new List<Vector3i?>();
        bool ownHouse = _meta.Description.TerrainGeneration >= WorldDescription.TownLifeGeneration;
        var childrens = ownHouse ? new HashSet<Vector3i>(TakeChildBeds(settlement, new List<Vector3i>(beds))) : new HashSet<Vector3i>();
        foreach (var (type, pos) in settlement.Markers)
        {
            if (!CityPosts.IsPost(type))
            {
                continue;
            }

            int best = -1;
            double bestD = double.MaxValue;
            var lot = ownHouse ? LotAt(settlement, pos.ToBlock()) : null;
            for (int i = 0; i < beds.Count; i++)
            {
                if (childrens.Contains(beds[i]))
                {
                    continue;
                }

                double flat = WrapDistSq(pos, new Vector3f(beds[i].X, pos.Y, beds[i].Z)); // the horizontal part alone
                double d = WrapDistSq(pos, beds[i]) + System.Math.Abs(beds[i].Y - pos.Y) * 4.0; // the measure of TakeNearestBed
                d += lot is { } own && !OnLot(settlement, own, beds[i]) ? OtherHouse : 0.0;
                if (flat <= CityPostBedReach * CityPostBedReach && d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }

            reserved.Add(best < 0 ? null : beds[best]);
            if (best >= 0)
            {
                beds.RemoveAt(best);
            }
        }

        return reserved;
    }

    /// <summary>What a bed in another house counts farther than any bed on the keeper's own lot.</summary>
    private const double OtherHouse = 1e6;

    /// <summary>The lot of a planned settlement a cell lies on, or null (between the lots, or no planned settlement).</summary>
    private (int X, int Z, int W, int L)? LotAt(SettlementInstance settlement, Vector3i cell)
    {
        foreach (var lot in settlement.Layout?.Lots ?? System.Array.Empty<(int X, int Z, int W, int L)>())
        {
            if (OnLot(settlement, lot, cell))
            {
                return lot;
            }
        }

        return null;
    }

    private bool OnLot(SettlementInstance settlement, (int X, int Z, int W, int L) lot, Vector3i cell)
    {
        int x = WorldConstants.WrapDeltaX(cell.X - settlement.Min.X - lot.X, _world.Circumference), z = cell.Z - settlement.Min.Z - lot.Z;
        return x >= 0 && z >= 0 && x < lot.W && z < lot.L;
    }

    /// <summary>Test seam: the bed each keeper of a settlement would get if it stood in this world, per post marker — the post,
    /// the bed, and whether the bed lies on the post's own lot — and the children's beds that are left after it.</summary>
    internal (IReadOnlyList<(string Post, Vector3i? Bed, bool OwnLot)> Posts, int ChildBeds) CityPostBedsForTest(SettlementStructure layout)
    {
        var s = new SettlementInstance { Name = "test", Tier = layout.Tier, Layout = layout };
        foreach (var m in layout.Markers)
        {
            s.Markers.Add((m.Type, new Vector3f(m.LocalPos.X + 0.5f, m.LocalPos.Y + 0.5f, m.LocalPos.Z + 0.5f)));
        }

        var beds = SettlementBeds(s);
        var kept = ReserveCityPostBeds(s, beds);
        var posts = s.Markers.Where(m => CityPosts.IsPost(m.Type)).Select((m, i) => (m.Type, kept[i],
            kept[i] is { } bed && LotAt(s, m.Pos.ToBlock()) is { } lot && OnLot(s, lot, bed))).ToList();
        return (posts, TakeChildBeds(s, beds).Count);
    }

    /// <summary>One resident per city post marker of a settlement (see the class summary). Each sleeps in the bed set aside
    /// for it (<paramref name="postBeds"/>, parallel to the post markers) — else in the free bed nearest its post, or none —
    /// and takes a free evening seat.</summary>
    private void SpawnCityPostResidents(SettlementInstance settlement, List<Vector3i?> postBeds, List<Vector3i> freeBeds, List<Vector3i> seats, ref int seatCursor)
    {
        int next = 0;
        foreach (var (type, pos) in settlement.Markers)
        {
            if (!CityPosts.TryGet(type, out var post))
            {
                continue;
            }

            int index = next++;
            var rng = new System.Random(unchecked((int)(_meta.Seed ^ WorldGenerator.StableHash("citypost:" + settlement.Name + ":" + index))));
            var standing = new Vector3f(pos.X, (float)System.Math.Floor(System.Math.Max(settlement.Min.Y + 1f, pos.Y)), pos.Z);
            var npc = MakeNpc(post.Role, post.Trades ? post.Theme : SettlementTrade(settlement), robotic: false, standing, rng);
            npc.Settlement = settlement.Name;
            ApplyCityPost(npc, post, post.HeldChoices.Count > 0 ? rng.Next() : 0); // #4480: the officer's one Guardian weapon
            npc.Work = standing; // at the post by day, like a profession: the pharmacist behind the counter
            npc.HasWork = true;
            SetNpcBed(npc, (index < postBeds.Count ? postBeds[index] : null) ?? TakeNearestBed(freeBeds, standing));
            SetNpcSeat(npc, EveningSeatFor(settlement, seats, ref seatCursor, npc.Bed)); // a free one only (#2122)
            MarkFurnitureLooked(npc); // #2655: kept while they stand; it looks again only when furniture comes or goes
            int noFallback = 0; // a city post always has its marker — the fallback ordinal is never used
            npc.PersonKey = SettlementPersonKey(settlement, npc, pos, npc.Bed, ref noFallback); // #2598: <job>@<post cell>
            npc.RoutineEnabled = true;
            _npcs.Add(npc);
        }
    }

    /// <summary>Dresses a resident for its city post: role, job (the marker), nameplate key, look, what it carries (for the
    /// police officer one of the Guardian weapons, by <paramref name="heldPick"/>) and — at the pharmacy, the police
    /// station, the restaurant, the implant shop, the scrapyard and the fire station — the market theme it sells.</summary>
    private static void ApplyCityPost(ServerNpc npc, CityPost post, int heldPick)
    {
        npc.Role = post.Role;
        npc.Job = post.Job;
        npc.NameKey = post.NameKey;
        npc.Held = post.HeldFor(heldPick);
        if (post.Look.Length > 0)
        {
            npc.Look = post.Look; // #4480: the officer in the old SPS armour (never the sleeper's look); #4593: the waiter; #4619: the cyborg trader; #4682-#4684: the town life
        }

        if (post.Trades)
        {
            npc.Theme = post.Theme;
        }
    }

    /// <summary>Test seam: every city post resident of the active world (id, settlement, job, role, theme, nameplate, name,
    /// held, bed, work spot, person key), in spawn order.</summary>
    internal IReadOnlyList<(int Id, string Settlement, string Job, string Role, string Theme, string NameKey, string Name, string Held, Vector3i? Bed, Vector3f Work, string PersonKey)> CityPostResidentsForTest
        => _npcs.Where(n => CityPosts.IsPost(n.Job))
            .Select(n => (n.Id, n.Settlement, n.Job, n.Role, n.Theme, n.NameKey, n.Name, n.Held, n.Bed, n.Work, n.PersonKey)).ToList();

    /// <summary>Test seam (#4480): adds the person of city post <paramref name="marker"/> at <paramref name="pos"/>, dressed as
    /// a settlement would dress it (its held pick <paramref name="heldPick"/>), with no settlement and no leash. Returns its
    /// id.</summary>
    internal int AddCityPostResidentForTest(Vector3f pos, string marker, int heldPick = 0)
    {
        var post = CityPosts.ByMarker(marker)!;
        var npc = MakeNpc(post.Role, post.Theme, robotic: false, pos, new System.Random(_nextNpcId));
        ApplyCityPost(npc, post, heldPick);
        npc.PersonKey = "citypost:test:" + marker + "#" + npc.Id.ToString(CultureInfo.InvariantCulture);
        npc.Leash = 0f;
        _npcs.Add(npc);
        return npc.Id;
    }

    /// <summary>Test seam (#1793): the palette + look the client will render for every NPC.</summary>
    public IReadOnlyList<(int Id, string Role, bool IsRobot, uint SkinRgb, uint OutfitRgb, uint LegsRgb, string Look)> NpcLooksForTest
        => _npcs.Select(n => (n.Id, n.Role, n.IsRobot, n.SkinRgb, n.OutfitRgb, n.LegsRgb, n.Look)).ToList();

    /// <summary>Test seam: every NPC of the active world as one line — id, place, role, job, theme, nameplate, name, what it
    /// holds, its look, its spots, its bed and seat, its keys — in spawn order. Two runs that spawn the same people give the
    /// same lines.</summary>
    internal IReadOnlyList<string> NpcFingerprintForTest()
        => _npcs.Select(n => string.Join("|",
            n.Id.ToString(CultureInfo.InvariantCulture), n.Settlement, n.Role, n.Job, n.Theme, n.NameKey, n.Name, n.Held,
            n.IsRobot ? "robot" : "organic", n.SkinRgb.ToString("X6", CultureInfo.InvariantCulture),
            n.OutfitRgb.ToString("X6", CultureInfo.InvariantCulture), n.LegsRgb.ToString("X6", CultureInfo.InvariantCulture),
            n.Look, n.FaceSeed.ToString(CultureInfo.InvariantCulture), n.Size.ToString("R", CultureInfo.InvariantCulture),
            FingerprintOf(n.Home), FingerprintOf(n.Work), FingerprintOf(n.Rest), n.HasWork ? "work" : "-",
            n.Bed is { } bed ? FingerprintOf(bed) : "-", n.Seat is { } seat ? FingerprintOf(seat) : "-", n.BenchSeat ? "bench" : "-",
            n.PersonKey, n.CharacterId, n.RoutineEnabled ? "routine" : "-", n.IsChild ? "child" : "-", n.HasPet ? "pet" : "-"))
            .ToList();

    private static string FingerprintOf(Vector3f v)
        => v.X.ToString("R", CultureInfo.InvariantCulture) + "," + v.Y.ToString("R", CultureInfo.InvariantCulture) + ","
           + v.Z.ToString("R", CultureInfo.InvariantCulture);

    private static string FingerprintOf(Vector3i v)
        => v.X.ToString(CultureInfo.InvariantCulture) + "," + v.Y.ToString(CultureInfo.InvariantCulture) + ","
           + v.Z.ToString(CultureInfo.InvariantCulture);

    /// <summary>Test seam: spawns the people of every inhabited settlement of the active world again, as a boot does, from
    /// a world generator seeded with <paramref name="seed"/> (so two calls with one seed spawn the same people).</summary>
    internal void RespawnSettlementNpcsForTest(int seed) => Finish(SpawnSettlementNpcs(new System.Random(seed), WorldLoadPace.Whole));

    /// <summary>Test seam: the settlements of the active world — name, tier, whether ruined, and their markers.</summary>
    internal IReadOnlyList<(string Name, string Tier, bool Ruined, IReadOnlyList<(string Type, Vector3f Pos)> Markers)> SettlementInstancesForTest
        => _settlements.Select(s => (s.Name, s.Tier, s.Ruined, (IReadOnlyList<(string, Vector3f)>)s.Markers.ToList())).ToList();
}
