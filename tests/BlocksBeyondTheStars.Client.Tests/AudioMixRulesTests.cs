// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#3249 distance profiles, voice budget and roof occlusion; #3241 the stylised vacuum.</summary>
public sealed class AudioMixRulesTests
{
    [Theory]
    [InlineData("step_rock_2", AudioRange.Small)]
    [InlineData("wing_flap", AudioRange.Small)]
    [InlineData("eat", AudioRange.Small)]
    [InlineData("drink", AudioRange.Small)] // #4187: a sip carries as far as a bite
    [InlineData("creature_call_bark", AudioRange.Medium)]
    [InlineData("mine_stone", AudioRange.Medium)]
    [InlineData("sandworm_breach", AudioRange.Large)]
    [InlineData("giant_stomp", AudioRange.Large)]
    [InlineData("ship_destroyed", AudioRange.Huge)]
    [InlineData("ship_landing", AudioRange.Huge)]
    [InlineData("engine_thrust", AudioRange.Huge)]
    [InlineData("mega_laser_charge", AudioRange.Huge)] // #3900: the escort cruiser's barrel, heard across its stand-off
    [InlineData("mega_laser_fire", AudioRange.Huge)]
    [InlineData("cruiser_warp_in", AudioRange.Huge)]
    [InlineData("heavy_shot_charge", AudioRange.Medium)] // the classic heavy shot keeps its curve
    [InlineData("geyser_erupt", AudioRange.Wide)] // #4314: no longer the giants' Large profile
    [InlineData("animal_cow_moo_a", AudioRange.Medium)] // #4315: a recorded voice keeps the voices' curve
    [InlineData(null, AudioRange.Medium)]
    public void Range_IsPickedByCueId(string? id, AudioRange expected) => Assert.Equal(expected, AudioMixRules.RangeFor(id));

    [Fact]
    public void Distances_GrowWithTheRange_AndMediumKeepsTheOldCurve()
    {
        Assert.Equal((4f, 20f), AudioMixRules.Distances(AudioRange.Medium));
        float last = 0f;
        foreach (var r in new[] { AudioRange.Small, AudioRange.Medium, AudioRange.Wide, AudioRange.Large, AudioRange.Huge })
        {
            var (min, max) = AudioMixRules.Distances(r);
            Assert.True(min < max);
            Assert.True(max > last, $"{r} must carry farther than the range before it");
            last = max;
        }
    }

    [Theory]
    [InlineData("creature_call_hiss", AudioCategory.Creature)]
    [InlineData("creature_large_hostile_hurt", AudioCategory.Creature)]
    [InlineData("wing_flap_2", AudioCategory.Foley)]
    [InlineData("slither_loop", AudioCategory.Foley)]
    [InlineData("mine_metal", AudioCategory.Other)]
    [InlineData("creature_step", AudioCategory.Foley)] // the generated creatures' footfalls stay foley
    [InlineData("animal_cow_moo_a", AudioCategory.Creature)] // #4315: the recorded voices join the creature budget
    [InlineData("animal_dog_bark_b", AudioCategory.Creature)]
    [InlineData("soundi_call_07", AudioCategory.Creature)]
    [InlineData("soundrak_scream_2", AudioCategory.Creature)]
    [InlineData("quali_song_1", AudioCategory.Creature)]
    [InlineData("soundeling_coo_3", AudioCategory.Creature)]
    [InlineData("geyser_erupt", AudioCategory.Geyser)] // #4314
    public void Category_IsPickedByCueId(string id, AudioCategory expected) => Assert.Equal(expected, AudioMixRules.CategoryFor(id));

    /// <summary>#4314: the eruption profile. Every eruption plays within 48 m (<see cref="VentRules.EruptionRange"/>); on the old
    /// Large profile (10–80 m) the farthest one was still at 46 % amplitude. Now it is silent inside the eruption range, and
    /// at most two eruptions sound at once.</summary>
    [Fact]
    public void Geysers_FadeOutInsideTheEruptionRange_AndAtMostTwoSoundAtOnce()
    {
        var (min, max) = AudioMixRules.Distances(AudioMixRules.RangeFor("geyser_erupt"));
        Assert.Equal((6f, 40f), (min, max));
        Assert.True(max < VentRules.EruptionRange, "an eruption at the edge of the eruption range must be silent");
        float at20 = 1f - (20f - min) / (max - min); // Unity's linear rolloff
        Assert.InRange(at20, 0.55f, 0.62f); // ≈ −4.6 dB (the Large profile gave 0.86)

        int budget = AudioMixRules.BudgetFor(AudioCategory.Geyser);
        Assert.Equal(2, budget);
        Assert.False(AudioMixRules.Admit(budget, budget, 30f, 12f)); // a third, farther eruption stays silent
        Assert.True(AudioMixRules.Admit(budget, budget, 8f, 30f)); // a nearer one replaces the farthest
    }

    [Fact]
    public void Budget_AdmitsUnderTheCap_AndAtTheCapOnlyNearer()
    {
        int budget = AudioMixRules.BudgetFor(AudioCategory.Foley);
        Assert.True(AudioMixRules.Admit(budget - 1, budget, 30f, 5f));
        Assert.False(AudioMixRules.Admit(budget, budget, 12f, 10f));
        Assert.True(AudioMixRules.Admit(budget, budget, 4f, 10f));
        Assert.Equal(int.MaxValue, AudioMixRules.BudgetFor(AudioCategory.Other));
    }

    [Fact]
    public void Occlusion_NeedsDifferentRoofs_AndSomeDistance()
    {
        Assert.True(AudioMixRules.Occluded(listenerRoofed: true, sourceRoofed: false, distance: 12f));
        Assert.True(AudioMixRules.Occluded(listenerRoofed: false, sourceRoofed: true, distance: 12f));
        Assert.False(AudioMixRules.Occluded(listenerRoofed: true, sourceRoofed: true, distance: 12f));
        Assert.False(AudioMixRules.Occluded(listenerRoofed: true, sourceRoofed: false, distance: 2f));
    }

    [Fact]
    public void Vacuum_OnSpacewalksAndAirlessSurfaces_NeverInsideACabin()
    {
        Assert.True(VacuumAudio.InVacuum(eva: true, onFootInSpace: false, airlessWorld: false, aboard: false, onStation: false));
        Assert.True(VacuumAudio.InVacuum(eva: false, onFootInSpace: false, airlessWorld: true, aboard: false, onStation: false));
        Assert.False(VacuumAudio.InVacuum(eva: false, onFootInSpace: false, airlessWorld: true, aboard: true, onStation: false));
        Assert.False(VacuumAudio.InVacuum(eva: false, onFootInSpace: true, airlessWorld: false, aboard: false, onStation: true));
        Assert.False(VacuumAudio.InVacuum(eva: false, onFootInSpace: false, airlessWorld: false, aboard: false, onStation: false));
    }

    [Fact]
    public void Vacuum_TouchedSoundsStayClear_FarOnesAreMuffled_AndNothingNeedsAirThere()
    {
        Assert.Equal((false, VacuumAudio.ContactLevel), VacuumAudio.Shape(1f));
        Assert.Equal((true, VacuumAudio.RemoteLevel), VacuumAudio.Shape(15f));
        Assert.True(VacuumAudio.NeedsAir("sonic_boom"));
        Assert.True(VacuumAudio.NeedsAir("wind_light"));
        Assert.False(VacuumAudio.NeedsAir("step_rock"));
        Assert.True(VacuumAudio.IsAirless(planetAirless: false, spaceSky: false, atmosphereDensity: 0f));
        Assert.False(VacuumAudio.IsAirless(planetAirless: false, spaceSky: false, atmosphereDensity: 0.8f));
    }
}
