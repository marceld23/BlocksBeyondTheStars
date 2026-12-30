// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Festivals;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary><c>data/festival_calendars.json</c> and the templates its doors unlock (#3315, #3320, #3321): the shipped Advent
/// calendar as decided, its English and German texts, the validator that catches a broken calendar, frame or skin — and
/// the companion-only body plans (#3322) that no wild species may wear.</summary>
public sealed class FestivalCalendarContentTests
{
    private static readonly Lazy<GameContent> Shipped = new(() => TestContent.Fresh());

    [Fact]
    public void TheAdventCalendar_IsShapedAsDecided()
    {
        var advent = Assert.Single(Shipped.Value.FestivalCalendars, c => c.Key == "advent");
        Assert.Equal("christmas", advent.Festival);
        Assert.Equal((12, 1), (advent.StartMonth, advent.StartDay));
        Assert.Equal(24, advent.Doors);
        Assert.Equal((1, 6), (advent.CatchUpMonth, advent.CatchUpDay));
        Assert.Equal(2, advent.PicksPerDoor);
        Assert.InRange(advent.Pool.Count, 18, 24);
        Assert.All(advent.Pool, e => Assert.NotNull(Shipped.Value.GetItem(e.Item)));
        Assert.Equal(new[] { 6, 12, 24 }, advent.Specials.Select(s => s.Door).OrderBy(d => d));
        Assert.Equal("skin:christmas", FestivalCalendarRules.SpecialOf(advent, 6)!.Cosmetic);
        Assert.Equal("hudframe:christmas_lights", FestivalCalendarRules.SpecialOf(advent, 12)!.Cosmetic);
        Assert.Equal("star_bell", Assert.Single(FestivalCalendarRules.SpecialOf(advent, 24)!.Items).Item);
        Assert.Equal(Enumerable.Range(1, 24), advent.Layout.OrderBy(d => d));
        Assert.NotEqual(Enumerable.Range(1, 24), advent.Layout); // shuffled like a real calendar
        Assert.True(Shipped.Value.CosmeticExists("hudframe:christmas_lights"));
        Assert.True(Shipped.Value.CosmeticExists("skin:christmas"));
        Assert.False(Shipped.Value.CosmeticExists("skin:no_such_skin"));
    }

    /// <summary>Needs the keys of this package in <c>data/locales/en.json</c> and <c>de.json</c>.</summary>
    [Fact]
    public void TheCalendarAndRudolpho_HaveTheirTexts_InEnglishAndGerman()
    {
        var en = Shipped.Value.CreateLocalizer(GameLocale.English);
        var de = Shipped.Value.CreateLocalizer(GameLocale.German);
        var keys = Shipped.Value.FestivalCalendars.SelectMany(c => new[] { c.NameKey, c.VegaKey })
            .Concat(new[]
            {
                "ui.calendar.bag_full", "item.star_bell.name", "item.star_bell.desc", "creature.reindeer.name", "ui.scan.reindeer",
                "srv.reindeer.surface_only", "srv.reindeer.step_outside", "srv.reindeer.already_active", "srv.reindeer.deployed",
                "srv.reindeer.sent_home", "srv.reindeer.no_food",
            });
        foreach (string key in keys)
        {
            Assert.True(en.Has(key), $"en.json lacks {key}");
            Assert.True(de.Has(key), $"de.json lacks {key}");
        }
    }

    [Fact]
    public void TheValidator_CatchesBrokenCalendars()
    {
        var content = TestContent.Fresh();

        Assert.Contains("unknown festival", Problem(content, c => c.Festival = "no_such_festival"));
        Assert.Contains("doors must be", Problem(content, c => c.Doors = 32));
        Assert.Contains("not a date of every year", Problem(content, c => (c.StartMonth, c.StartDay) = (2, 29)));
        Assert.Contains("before the last door", Problem(content, c => (c.CatchUpMonth, c.CatchUpDay) = (12, 20)));
        Assert.Contains("unknown item", Problem(content, c => c.Pool[0].Item = "no_such_item"));
        Assert.Contains("1 ≤ min ≤ max", Problem(content, c => (c.Pool[0].Min, c.Pool[0].Max) = (5, 2)));
        Assert.Contains("1 ≤ min ≤ max", Problem(content, c => c.Pool[0].Weight = 0));
        Assert.Contains("twice", Problem(content, c => c.Pool[1].Item = c.Pool[0].Item));
        Assert.Contains("picksPerDoor", Problem(content, c => c.PicksPerDoor = 0));
        Assert.Contains("appear once", Problem(content, c => c.Specials[1].Door = c.Specials[0].Door));
        Assert.Contains("appear once", Problem(content, c => c.Specials[0].Door = 25));
        Assert.Contains("unknown cosmetic", Problem(content, c => c.Specials[0].Cosmetic = "hudframe:no_such_frame"));
        Assert.Contains("unknown item", Problem(content, c => c.Specials[2].Items[0].Item = "no_such_item"));
        Assert.Contains("neither a cosmetic nor items", Problem(content, c => (c.Specials[0].Cosmetic, c.Specials[0].Items) = (string.Empty, new List<ItemAmount>())));
        Assert.Contains("layout", Problem(content, c => c.Layout = c.Layout.Take(23).Append(1).ToArray()));
    }

    [Fact]
    public void TheValidator_ChecksTheHudFramesAndSkins()
    {
        var content = TestContent.Fresh();
        string tile = new('1', BodyPaint.ChunkPixels);

        content.SetHudFrames(new HudFrameCatalog { Frames = { new HudFrameDefinition { Key = "christmas_lights", Unlock = "calendar", Corner = tile, Top = tile, Side = tile, Bottom = tile } } });
        content.Validate(); // a full, valid frame

        Assert.Contains("corner tile", FrameProblem(content, f => f.Corner = tile.Substring(1)));
        Assert.Contains("top tile", FrameProblem(content, f => f.Top = new string('w', BodyPaint.ChunkPixels)));
        Assert.Contains("side tile", FrameProblem(content, f => f.Side = new string('A', BodyPaint.ChunkPixels))); // the editor writes lower case
        Assert.Contains("unlock", FrameProblem(content, f => f.Unlock = "shop"));
        Assert.Contains("twinkle colours", FrameProblem(content, f => f.TwinkleColors = new[] { "red" }));

        string torso = new('2', BodyPaint.ExpectedLength(BodyPaint.Torso));
        content.SetSkins(new SkinCatalog { Skins = { new SkinDefinition { Key = "christmas", Unlock = "calendar", Colors = new[] { "", "#c0392b", "#ffffff", "#2e7d32" }, Paint = new[] { torso, "", "", "" } } } });
        content.Validate(); // empty colour = keep the player's own; empty paint = unpainted

        Assert.Contains("colors", SkinProblem(content, s => s.Colors = new[] { "#ffffff", "#ffffff", "#ffffff" }));
        Assert.Contains("colors", SkinProblem(content, s => s.Colors = new[] { "white", "", "", "" }));
        Assert.Contains("paint must be", SkinProblem(content, s => s.Paint = new[] { torso }));
        Assert.Contains("paint part 1", SkinProblem(content, s => s.Paint = new[] { torso, torso, "", "" }));

        // #3770: a template may carry a painted face — one 32 x 32 chunk, or none.
        string face = new('3', BodyPaint.ChunkPixels);
        content.SetSkins(new SkinCatalog { Skins = { new SkinDefinition { Key = "christmas", Unlock = "calendar", Paint = new[] { torso, "", "", "" }, Face = face } } });
        content.Validate();
        Assert.True(content.Skins[0].HasFace);
        Assert.Contains("face must be", SkinProblem(content, s => s.Face = face.Substring(1)));
        Assert.Contains("face must be", SkinProblem(content, s => s.Face = new string('w', BodyPaint.ChunkPixels)));
    }

    [Fact]
    public void TheShippedSkinTemplates_AreNamedInBothLanguages_AndAFreeOneBringsAWholeLook()
    {
        // #3770: the first free template is a player's submitted skin — the three suit colours, all four paintings and
        // its painted face; the skin colour stays the wearer's own. Its name is the game's, never copied from the
        // submission — #4283 then named it after its painter's nickname, at the painter's request.
        var content = TestContent.Fresh();
        Assert.NotEmpty(content.Skins);
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            var loc = content.CreateLocalizer(locale);
            Assert.All(content.Skins, s => Assert.False(loc.Get(s.NameKey).StartsWith("[", StringComparison.Ordinal), s.NameKey));
        }

        var suit = Assert.Single(content.Skins, s => s.Key == "green_spacesuit");
        Assert.Equal(string.Empty, suit.Unlock); // free: it shows in the main menu's designer too
        Assert.True(suit.HasFace);
        Assert.Equal(BodyPaint.ChunkPixels, suit.Face.Length);
        Assert.Equal(BodyPaint.PartCount, suit.Paint.Length);
        Assert.All(suit.Paint, p => Assert.False(string.IsNullOrEmpty(p)));
        Assert.Equal(string.Empty, suit.Colors[0]);
        Assert.Equal("Layex", content.CreateLocalizer(GameLocale.English).Get(suit.NameKey)); // #4283, key unchanged
        Assert.Equal("Layex", content.CreateLocalizer(GameLocale.German).Get(suit.NameKey));

        Assert.False(Assert.Single(content.Skins, s => s.Key == "christmas").HasFace); // the festive outfit keeps the wearer's face
    }

    [Fact]
    public void TheSchoolClubsBlueSpacesuit_IsAFreeTemplate_WithItsFaceAndHelmet()
    {
        // #4032: the school club's "Mein Skin" (by Jafar) taken over 1:1 — the default suit colours, an unpainted suit, the
        // painted helmet and the painted blue face. Its name is the game's, never the player's.
        var content = TestContent.Fresh();
        var suit = Assert.Single(content.Skins, s => s.Key == "blue_spacesuit");
        Assert.Equal(string.Empty, suit.Unlock);
        Assert.True(suit.HasFace);
        Assert.Equal(BodyPaint.ChunkPixels, suit.Face.Length);
        Assert.Equal(BodyPaint.PartCount, suit.Paint.Length);
        Assert.False(string.IsNullOrEmpty(suit.Paint[BodyPaint.Helmet])); // the helmet drawing
        Assert.Equal(new[] { string.Empty, "#3373cc", "#3373cc", "#404052" }, suit.Colors);
        Assert.Equal("Blue spacesuit", content.CreateLocalizer(GameLocale.English).Get(suit.NameKey));
        Assert.Equal("Blauer Raumanzug", content.CreateLocalizer(GameLocale.German).Get(suit.NameKey));
    }

    [Fact]
    public void LayexsScreelitSuit_IsAFreeTemplate_WithItsFaceAndAllFourPaintings()
    {
        // #4282: Layex's second submitted skin taken over 1:1 — the dark suit with the neon-blue stripes, the tall helmet
        // with the blue visor and the black face with one green dot; the skin colour stays the wearer's own.
        var content = TestContent.Fresh();
        var suit = Assert.Single(content.Skins, s => s.Key == "sps_astronaut");
        Assert.Equal(string.Empty, suit.Unlock);
        Assert.True(suit.HasFace);
        Assert.Equal(BodyPaint.ChunkPixels, suit.Face.Length);
        Assert.Equal(BodyPaint.PartCount, suit.Paint.Length);
        Assert.All(suit.Paint, p => Assert.False(string.IsNullOrEmpty(p)));
        Assert.Equal(new[] { string.Empty, "#8c4cb2", "#404052", "#404052" }, suit.Colors);
        Assert.Equal("Screelit", content.CreateLocalizer(GameLocale.English).Get(suit.NameKey)); // #4484, key unchanged
        Assert.Equal("Screelit", content.CreateLocalizer(GameLocale.German).Get(suit.NameKey));
    }

    [Fact]
    public void Drayeck_IsAFreeTemplate_TheScreelitSuitWithANewTorso()
    {
        // #4483: Justus' submission "Drayeck" — the Screelit suit (sps_astronaut) with a new torso: a chest plate with three
        // light tubes and shoulder pads. Arms, legs and helmet are the same paintings; the name is a proper name in every
        // language.
        var content = TestContent.Fresh();
        var suit = Assert.Single(content.Skins, s => s.Key == "drayeck");
        var screelit = Assert.Single(content.Skins, s => s.Key == "sps_astronaut");
        Assert.Equal(string.Empty, suit.Unlock);
        Assert.True(suit.HasFace);
        Assert.Equal(BodyPaint.PartCount, suit.Paint.Length);
        Assert.Equal(screelit.Colors, suit.Colors);
        Assert.NotEqual(screelit.Paint[BodyPaint.Torso], suit.Paint[BodyPaint.Torso]);
        Assert.Equal(screelit.Paint[BodyPaint.Arms], suit.Paint[BodyPaint.Arms]);
        Assert.Equal(screelit.Paint[BodyPaint.Legs], suit.Paint[BodyPaint.Legs]);
        Assert.Equal(screelit.Paint[BodyPaint.Helmet], suit.Paint[BodyPaint.Helmet]);
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            Assert.Equal("Drayeck", content.CreateLocalizer(locale).Get(suit.NameKey));
        }
    }

    [Fact]
    public void Maguett_IsAFreeTemplate_TheScreelitSuitWithTurquoiseLights()
    {
        // #4616: Justus' submission "Maguett", the team mate of Drayeck and Screelit: colours and helmet of the Screelit suit,
        // small changes on the torso, the arms, the legs and the visor frame of the face. A proper name in every language.
        var content = TestContent.Fresh();
        var suit = Assert.Single(content.Skins, s => s.Key == "maguett");
        var screelit = Assert.Single(content.Skins, s => s.Key == "sps_astronaut");
        Assert.Equal(string.Empty, suit.Unlock);
        Assert.True(suit.HasFace);
        Assert.Equal(BodyPaint.PartCount, suit.Paint.Length);
        Assert.Equal(screelit.Colors, suit.Colors);
        Assert.Equal(screelit.Paint[BodyPaint.Helmet], suit.Paint[BodyPaint.Helmet]);
        Assert.NotEqual(screelit.Paint[BodyPaint.Torso], suit.Paint[BodyPaint.Torso]);
        Assert.NotEqual(screelit.Paint[BodyPaint.Arms], suit.Paint[BodyPaint.Arms]);
        Assert.NotEqual(screelit.Paint[BodyPaint.Legs], suit.Paint[BodyPaint.Legs]);
        Assert.NotEqual(screelit.Face, suit.Face);

        // #4686: the painter's second version took the place of the first under the same key. It shows in a turquoise line
        // round the inside of the visor frame, a dark blue line across both cuffs and rounded blue lamps on the chest.
        const char turquoise = 'f', darkBlue = 's';
        Assert.Equal("ccsc" + new string(turquoise, 24) + "cscc", Row(suit.Face, 0, 1));
        Assert.StartsWith(new string(darkBlue, 13), Row(suit.Paint[BodyPaint.Arms], 0, 26), StringComparison.Ordinal);
        Assert.StartsWith(new string(darkBlue, 14), Row(suit.Paint[BodyPaint.Arms], 4, 26), StringComparison.Ordinal);
        Assert.Equal("sssgggsscssggggggggggsscssgggsss", Row(suit.Paint[BodyPaint.Torso], 0, 17));

        // #4851: the third version adds a turquoise collar, a turquoise buckle plate and a band round the hips on the torso,
        // lamps on the lower back, and draws the left side of the hips like the right one.
        const char blue = 'c';
        Assert.Equal(blue + new string(turquoise, 30) + blue, Row(suit.Paint[BodyPaint.Torso], 0, 2));
        Assert.Equal("fffffcssfsschffffffhcssfsscfffff", Row(suit.Paint[BodyPaint.Torso], 0, 22));
        Assert.Equal(new string(turquoise, 32), Row(suit.Paint[BodyPaint.Torso], 0, 30));
        Assert.Equal("ggggcffffcggggggggggggcffffcgggg", Row(suit.Paint[BodyPaint.Torso], 2, 20));
        Assert.Equal(Row(suit.Paint[BodyPaint.Torso], 3, 28), Row(suit.Paint[BodyPaint.Torso], 1, 28));
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            Assert.Equal("Maguett", content.CreateLocalizer(locale).Get(suit.NameKey));
        }
    }

    [Fact]
    public void MaguettsOldDrawings_AreReplacedOnWhoeverStillWearsOne()
    {
        // #4686 "The old one shall go", again in #4851: the fingerprints are those of the drawings shipped by the releases
        // before, so whoever still wears one of them untouched gets today's.
        var suit = Assert.Single(TestContent.Fresh().Skins, s => s.Key == "maguett");
        Assert.Equal(new[] { "fb89a3696b478011", "1042b673e74d448b" }, suit.Replaces);
        Assert.Equal("91eed1697dc7d6b7", SkinDrawings.Fingerprint(suit.Paint, suit.Face)); // tools/gen_festive_skins.py says the same
    }

    [Fact]
    public void ANewVersionOfASkin_TakesOnlyAnUntouchedOldDrawing()
    {
        // The two fingerprints were computed by tools/gen_festive_skins.py, which writes them into the file.
        Assert.Equal("ba987cdfa315153b", SkinDrawings.Fingerprint(null, null));
        Assert.Equal("5ef57c785068e1c2", SkinDrawings.Fingerprint(new[] { "0v", "", "1", "" }, "abc"));

        var old = new[] { "0v", "", "1", "" };
        var skins = new List<SkinDefinition>
        {
            new() { Key = "other", Paint = old, Face = "abc" }, // the drawing of a template today is no old one
            new() { Key = "mine", Paint = new[] { "vv", "", "1", "" }, Face = "abc", Replaces = new[] { "0000000000000000", "5ef57c785068e1c2" } },
        };
        Assert.Equal("mine", SkinDrawings.NewVersionOf(skins, old, "abc")?.Key);
        Assert.Null(SkinDrawings.NewVersionOf(skins, new[] { "0u", "", "1", "" }, "abc")); // one pixel of their own
        Assert.Null(SkinDrawings.NewVersionOf(skins, old, "abd"));                          // a face of their own
        Assert.Null(SkinDrawings.NewVersionOf(skins, new[] { "0v", "1", "", "" }, "abc")); // the same pixels on another part
        Assert.Null(SkinDrawings.NewVersionOf(skins, skins[1].Paint, "abc"));               // the new one already
        Assert.Null(SkinDrawings.NewVersionOf(null, old, "abc"));
    }

    /// <summary>One row of 32 pixels of a painting's chunk.</summary>
    private static string Row(string paint, int chunk, int row) => paint.Substring((chunk * BodyPaint.ChunkPixels) + (row * 32), 32);

    [Theory]
    [InlineData("sps_astronaut")]
    [InlineData("drayeck")]
    [InlineData("maguett")]
    public void TheHelmetCross_SitsInTheMiddle_AndMeetsTheSidesAtEveryEdge(string key)
    {
        // #4511: the top of the helmet reads from in front, the back from behind (PlayerAvatar.PaintMesh.cs, FaceU), so
        // their columns run against each other: a stripe three pixels wide, which cannot sit in the exact middle of 32, breaks
        // at the edge. Four pixels wide on 14-17, like the stripes on the legs, it is the same from every side.
        const int n = 32, left = 0, back = 1, right = 2, top = 4;
        string helmet = Assert.Single(TestContent.Fresh().Skins, s => s.Key == key).Paint[BodyPaint.Helmet];
        char Pixel(int chunk, int column, int row) => helmet[(chunk * BodyPaint.ChunkPixels) + (row * n) + column];

        // The edge row of each side, and the row or column of the top that touches it - both in the side's own order.
        string EdgeOf(int chunk) => string.Concat(Enumerable.Range(0, n).Select(i => Pixel(chunk, i, 0)));
        Assert.Equal(EdgeOf(back), string.Concat(Enumerable.Range(0, n).Select(i => Pixel(top, n - 1 - i, 0))));
        Assert.Equal(EdgeOf(left), string.Concat(Enumerable.Range(0, n).Select(i => Pixel(top, n - 1, n - 1 - i))));
        Assert.Equal(EdgeOf(right), string.Concat(Enumerable.Range(0, n).Select(i => Pixel(top, 0, i))));
        Assert.True(EdgeOf(back).Distinct().Count() > 1, "The back has no stripe at the edge, so this test compares nothing.");

        for (int row = 0; row < n; row++)
        {
            for (int column = 0; column < n; column++)
            {
                Assert.Equal(Pixel(top, column, row), Pixel(top, n - 1 - column, row)); // left and right alike
                Assert.Equal(Pixel(top, column, row), Pixel(top, column, n - 1 - row)); // front and back alike
            }
        }
    }

    [Fact]
    public void TheCompanionOnlyBodies_AreNeverWild()
    {
        Assert.True(GameContent.IsCompanionOnlyBodyPlan(CreatureBodyPlan.Robot));
        Assert.True(GameContent.IsCompanionOnlyBodyPlan(CreatureBodyPlan.Reindeer));
        Assert.False(GameContent.IsCompanionOnlyBodyPlan(CreatureBodyPlan.Standard));
        Assert.DoesNotContain(Shipped.Value.AuthoredCreatures.Values, a => GameContent.IsCompanionOnlyBodyPlan(a.BodyPlan));

        foreach (var planet in Shipped.Value.Planets.Values)
        {
            for (long seed = 1; seed <= 12; seed++)
            {
                var roster = CreatureGenerator.GenerateRoster(planet, seed * 7919, WorldDescription.CurrentTerrainGeneration, Shipped.Value.AuthoredCreaturesFor(planet));
                Assert.DoesNotContain(roster, s => GameContent.IsCompanionOnlyBodyPlan(s.BodyPlan));
            }
        }
    }

    private static string Problem(GameContent content, Action<FestivalCalendarDefinition> breakIt)
    {
        var copy = ShippedAdventCopy();
        breakIt(copy);
        content.SetFestivalCalendars(new FestivalCalendarCatalog { Calendars = { copy } });
        return Failure(content, () => content.SetFestivalCalendars(new FestivalCalendarCatalog { Calendars = { ShippedAdventCopy() } }));
    }

    /// <summary>A deep copy of the shipped Advent calendar, free to break.</summary>
    private static FestivalCalendarDefinition ShippedAdventCopy()
        => JsonSerializer.Deserialize<FestivalCalendarDefinition>(JsonSerializer.Serialize(Shipped.Value.FindFestivalCalendar("advent")!))!;

    private static string FrameProblem(GameContent content, Action<HudFrameDefinition> breakIt)
    {
        var frame = new HudFrameDefinition { Key = "christmas_lights", Unlock = "calendar" };
        breakIt(frame);
        content.SetHudFrames(new HudFrameCatalog { Frames = { frame } });
        return Failure(content, () => content.SetHudFrames(new HudFrameCatalog { Frames = { new HudFrameDefinition { Key = "christmas_lights" } } }));
    }

    private static string SkinProblem(GameContent content, Action<SkinDefinition> breakIt)
    {
        var skin = new SkinDefinition { Key = "christmas", Unlock = "calendar" };
        breakIt(skin);
        content.SetSkins(new SkinCatalog { Skins = { skin } });
        return Failure(content, () => content.SetSkins(new SkinCatalog { Skins = { new SkinDefinition { Key = "christmas" } } }));
    }

    /// <summary>The validator's complaints (one string), then the content put right again for the next case.</summary>
    private static string Failure(GameContent content, Action repair)
    {
        var ex = Assert.Throws<ContentValidationException>(content.Validate);
        repair();
        return string.Join("\n", ex.Problems);
    }
}
