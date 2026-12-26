// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// One post of the city buildings (#4208, #4211, #4212, #4213): the person a building of a city of terrain generation 52
/// houses. Unlike an <see cref="NpcProfession"/> a city post has no post block, no item and no recipe — it exists only
/// where a settlement module carries its marker, never at a player's base or on a station.
/// </summary>
public sealed class CityPost
{
    public CityPost(string marker, string role, string theme, string function, string held, string activity,
        string look = "", IReadOnlyList<string>? heldChoices = null)
    {
        Marker = marker;
        Role = role;
        Theme = theme;
        Function = function;
        Held = held;
        ActivityKey = "npc.activity." + activity;
        Look = look;
        HeldChoices = heldChoices ?? Array.Empty<string>();
    }

    /// <summary>The post marker in the building's module — also the resident's job key (<c>ServerNpc.Job</c>).</summary>
    public string Marker { get; }

    /// <summary>The job key of the person at this post: the same string as the marker.</summary>
    public string Job => Marker;

    /// <summary>"vendor" for a post where someone trades (market + trade-or-talk), "settler" otherwise.</summary>
    public string Role { get; }

    /// <summary>The market theme a trading post sells (its counter in market.json), "" otherwise.</summary>
    public string Theme { get; }

    /// <summary>The building function (<c>StructureRoles</c>) whose module carries the marker.</summary>
    public string Function { get; }

    /// <summary>What the person carries (a render hint for the client, one of the <c>npc_*</c> props), "" = empty-handed.</summary>
    public string Held { get; }

    /// <summary>The nameplate activity while at work.</summary>
    public string ActivityKey { get; }

    /// <summary>The client look key of the person (<c>NetNpc.Look</c>), "" = the plain avatar.</summary>
    public string Look { get; }

    /// <summary>What a person of this post may carry instead of <see cref="Held"/> — one of these, picked once per person
    /// (<see cref="HeldFor"/>). Empty for a post whose people all carry <see cref="Held"/>.</summary>
    public IReadOnlyList<string> HeldChoices { get; }

    /// <summary>What the person of pick <paramref name="pick"/> (any non-negative number, e.g. a draw of the person's own
    /// generator) carries: one of <see cref="HeldChoices"/>, else <see cref="Held"/>.</summary>
    public string HeldFor(int pick) => HeldChoices.Count == 0 ? Held : HeldChoices[(int)((uint)pick % (uint)HeldChoices.Count)];

    /// <summary>The nameplate key (<c>npc.role.&lt;marker&gt;</c>), sent as <c>NetNpc.NameKey</c>.</summary>
    public string NameKey => "npc.role." + Marker;

    /// <summary>Whether the person trades (a vendor of <see cref="Theme"/>).</summary>
    public bool Trades => Role == "vendor";
}

/// <summary>
/// The posts and the clock of the city buildings (docs/developer/CITY_BUILDINGS.md): the marker names the settlement
/// modules carry, the nameplate keys the client reads, and the small table of the people. The server turns each post
/// marker of an intact settlement into one resident (<c>GameServerCityPosts.cs</c>) and each <see cref="Clock"/> marker
/// into a place point of kind <c>PlacePointKinds.Clock</c>. A settlement without these markers — every settlement of an
/// older world — is not touched.
/// </summary>
public static class CityPosts
{
    /// <summary>The mayor's post in the Bürgerhaus (town hall).</summary>
    public const string Mayor = "mayor";

    /// <summary>The pharmacist's post behind the pharmacy's counter.</summary>
    public const string Pharmacist = "pharmacist";

    /// <summary>The mechanic's post in the tuning garage.</summary>
    public const string Mechanic = "mechanic";

    /// <summary>The police officer's post behind the police station's counter (#4480): a settler in the old SPS armour who
    /// wants to found the SPS again.</summary>
    public const string PoliceOfficer = "police_officer";

    /// <summary>The waiter's post behind the restaurant's counter (#4593): white shirt, bow tie and dark waistcoat.</summary>
    public const string Waiter = "waiter";

    /// <summary>The cyborg trader's post behind the implant shop's counter (#4619): sells cyber parts and wears some.</summary>
    public const string CyborgTrader = "cyborg_trader";

    /// <summary>The teacher's post in the school's classroom (#4682), beside the board.</summary>
    public const string Teacher = "teacher";

    /// <summary>The scrap dealer's post (#4683) behind the open counter of the house beside the scrapyard.</summary>
    public const string ScrapDealer = "scrap_dealer";

    /// <summary>The firefighter's post (#4684) in the fire station's hall, beside the engine.</summary>
    public const string Firefighter = "firefighter";

    /// <summary>The middle of a clock tower's head: the client draws a dial on the four faces around it.</summary>
    public const string Clock = "clock";

    /// <summary>The mayor's nameplate key — the client recognises the mayor by it (talking to the mayor opens the feedback
    /// form).</summary>
    public const string MayorNameKey = "npc.role.mayor";

    /// <summary>The pharmacist's nameplate key.</summary>
    public const string PharmacistNameKey = "npc.role.pharmacist";

    /// <summary>The mechanic's nameplate key.</summary>
    public const string MechanicNameKey = "npc.role.mechanic";

    /// <summary>The police officer's nameplate key.</summary>
    public const string PoliceOfficerNameKey = "npc.role.police_officer";

    /// <summary>The waiter's nameplate key.</summary>
    public const string WaiterNameKey = "npc.role.waiter";

    /// <summary>The cyborg trader's nameplate key.</summary>
    public const string CyborgTraderNameKey = "npc.role.cyborg_trader";

    /// <summary>The teacher's nameplate key.</summary>
    public const string TeacherNameKey = "npc.role.teacher";

    /// <summary>The scrap dealer's nameplate key.</summary>
    public const string ScrapDealerNameKey = "npc.role.scrap_dealer";

    /// <summary>The firefighter's nameplate key.</summary>
    public const string FirefighterNameKey = "npc.role.firefighter";

    /// <summary>The building functions of the posts (the city helper's <c>StructureRoles</c> names).</summary>
    public const string TownHallFunction = "town_hall";
    public const string PharmacyFunction = "pharmacy";
    public const string GarageFunction = "garage";
    public const string PoliceFunction = "police";
    public const string RestaurantFunction = "restaurant";
    public const string ImplantShopFunction = "implant_shop";
    public const string SchoolFunction = "school";
    public const string ScrapyardFunction = "scrapyard";
    public const string FireStationFunction = "fire_station";

    /// <summary>The market theme the pharmacist sells: the doctor's goods (no trade of its own).</summary>
    public const string PharmacyTheme = "medics";

    /// <summary>The market theme the police officer sells (#4480): binoculars, shock gloves, light weapons, shock cuffs.</summary>
    public const string PoliceTheme = "police";

    /// <summary>The market theme the waiter sells (#4593): the restaurant's menu — the plates, the meats and the four drinks.</summary>
    public const string RestaurantTheme = "restaurant";

    /// <summary>The market theme the cyborg trader sells (#4619): the five cyber parts of tier I, one or two of them a day.</summary>
    public const string ImplantShopTheme = "implant_shop";

    /// <summary>The market theme the scrap dealer sells (#4683): plain parts, simple tools and a spare part for a ship; buys
    /// scrap at the return machine's rate.</summary>
    public const string ScrapTheme = "scrap";

    /// <summary>The market theme the firefighter sells (#4684): water and drinks, first aid, a helmet and the crew's food.</summary>
    public const string FireTheme = "fire";

    /// <summary>The police officer's look (#4480): the escort wing's Guardian armour with blue lights, drawn by the client
    /// exactly like the story's sleeper (<c>EscortGuardLook</c>) — but a look key of its own, so nothing that finds the
    /// sleeper by his look (<c>sps_guard</c>) ever takes an officer for him.</summary>
    public const string PoliceOfficerLook = "sps_police";

    /// <summary>The waiter's look (#4593): an ordinary person with the shirt, the bow tie and the waistcoat drawn over the
    /// figure by the client (<c>WaiterLook</c>). An older client draws the plain person.</summary>
    public const string WaiterLook = "waiter";

    /// <summary>The cyborg trader's look (#4619): an ordinary person with cyborg parts drawn over the figure by the client
    /// (<c>CyborgLook</c>, picked by the person's own seed). An older client draws the plain person.</summary>
    public const string CyborgLook = "cyborg";

    /// <summary>The looks of the town life's keepers (#4682-#4684): an ordinary person with glasses and a scarf, in work
    /// overalls, or in a fire jacket with bright stripes and a red helmet, drawn over the figure by the client
    /// (<c>TownLifeLook</c>). An older client draws the plain person.</summary>
    public const string TeacherLook = "teacher";
    public const string ScrapDealerLook = "scrap_dealer";
    public const string FirefighterLook = "firefighter";

    /// <summary>The Guardian weapons an officer may carry (#4480): one of them per officer, picked once (a held item key the
    /// client draws with its lights turned blue).</summary>
    public static readonly IReadOnlyList<string> PoliceWeapons = new[] { "guardian_sword", "guardian_spear", "guardian_laser" };

    /// <summary>The posts (append only). The people are spawned in the order of the settlement's markers, not of
    /// this table.</summary>
    public static readonly IReadOnlyList<CityPost> All = new[]
    {
        // The mayor: an ordinary resident at the desk of the Bürgerhaus, with the town's ledger (the sage's tome prop).
        new CityPost(Mayor, "settler", string.Empty, TownHallFunction, "npc_book", "working"),
        // The pharmacist: a vendor of the doctor's goods, so the trade window works with no trade of its own.
        new CityPost(Pharmacist, "vendor", PharmacyTheme, PharmacyFunction, "npc_medkit", "trading"),
        // The mechanic: an ordinary resident beside the tuning console, hammer in hand.
        new CityPost(Mechanic, "settler", string.Empty, GarageFunction, "npc_hammer", "working"),
        // The police officer (#4480): a vendor of a little police gear behind the station's counter, in the old SPS armour,
        // with one Guardian weapon.
        new CityPost(PoliceOfficer, "vendor", PoliceTheme, PoliceFunction, string.Empty, "trading", PoliceOfficerLook, PoliceWeapons),
        // The waiter (#4593): a vendor of the restaurant's menu behind its counter, in a white shirt with a bow tie.
        new CityPost(Waiter, "vendor", RestaurantTheme, RestaurantFunction, string.Empty, "trading", WaiterLook),
        // The cyborg trader (#4619): a vendor of cyber parts behind the implant shop's counter, wearing some.
        new CityPost(CyborgTrader, "vendor", ImplantShopTheme, ImplantShopFunction, string.Empty, "trading", CyborgLook),
        // The teacher (#4682): an ordinary resident at the board of the school, with a book. Sells nothing.
        new CityPost(Teacher, "settler", string.Empty, SchoolFunction, "npc_book", "teaching", TeacherLook),
        // The scrap dealer (#4683): a vendor of used parts who also buys scrap, in overalls, hammer in hand.
        new CityPost(ScrapDealer, "vendor", ScrapTheme, ScrapyardFunction, "npc_hammer", "trading", ScrapDealerLook),
        // The firefighter (#4684): a vendor of water, first aid and the crew's food beside the engine, in the fire jacket.
        new CityPost(Firefighter, "vendor", FireTheme, FireStationFunction, string.Empty, "trading", FirefighterLook),
    };

    private static readonly Dictionary<string, CityPost> ByMarkerMap = Build();

    private static Dictionary<string, CityPost> Build()
    {
        var map = new Dictionary<string, CityPost>(StringComparer.Ordinal);
        foreach (var p in All)
        {
            map[p.Marker] = p;
        }

        return map;
    }

    /// <summary>The post whose marker this is, or false.</summary>
    public static bool TryGet(string? marker, [NotNullWhen(true)] out CityPost? post)
    {
        post = ByMarker(marker);
        return post != null;
    }

    /// <summary>The post whose marker (or job key) this is, or null.</summary>
    public static CityPost? ByMarker(string? marker) => marker != null && ByMarkerMap.TryGetValue(marker, out var p) ? p : null;

    /// <summary>The post of a resident's job key, or null — the job key is the marker.</summary>
    public static CityPost? ByJob(string? job) => ByMarker(job);

    /// <summary>Whether a marker is one of the posts (not the clock).</summary>
    public static bool IsPost(string? marker) => marker != null && ByMarkerMap.ContainsKey(marker);
}
