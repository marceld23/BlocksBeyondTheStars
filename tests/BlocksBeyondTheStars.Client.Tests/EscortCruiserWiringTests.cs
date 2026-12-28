// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #3900/#3901 — the Unity side of the escort cruiser and the generic boss bar is thin, but PR CI never compiles it. This
/// guard reads the client scripts as text (the UI wiring guards' pattern) and keeps the few joints in place that connect
/// them to the tested Client.Core models: the boss status feeds <see cref="BossBarState"/>, the HUD's bar and the music
/// read it, a cruiser entity goes through the boss check, the mega laser branches off before the classic heavy shot
/// (which stays as it was), the boss's warp has its own picture, the Codex has its portrait — and every new sound id is
/// played behind a fallback, so a missing clip is silence or the older cue, never an error.
/// </summary>
public sealed class EscortCruiserWiringTests
{
    private static readonly string[] NewSounds = { "mega_laser_charge", "mega_laser_fire", "cruiser_warp_in", "cruiser_warp_out" };

    private static string ScriptsDir() => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Script(string name) => File.ReadAllText(Path.Combine(ScriptsDir(), name));

    [Fact]
    public void TheBossStatus_FeedsTheOneModel_TheBarAndTheMusicReadIt()
    {
        string entities = Script("GameBootstrap.Entities.cs");
        Assert.Contains("public BossBarState BossBar { get; } = new BossBarState();", entities);
        Assert.Contains("Network.BossStatusReceived += m => BossBar.Receive(m, WorldTime);", entities);
        Assert.Contains("Network.GuardianGiantStatusReceived += m => GuardianGiantFight.Receive(m, WorldTime);", entities); // the giant's feed stays
        Assert.Contains("BossBar.Leave(BossSources.Space)", entities);

        string bar = Script("HudUi.BossBar.cs");
        Assert.Contains("Game.BossBar.TryGetBar(Game.GuardianGiantFight, Game.WorldTime, Game.SpaceViewActive || Game.InSpace, out bar)", bar);
        Assert.Contains("loc.Get(nameKey)", bar);
        Assert.DoesNotContain("\"enemy.guardian_giant.name\"", bar); // no boss's name is hard-wired into the bar any more
        Assert.Contains("ShowBossShield(bar.Shield, fillW);", bar);
        Assert.Contains("bool rage = bar.Enraged;", bar);

        string music = ClientTestPaths.ScriptPartsText("ClientMusic");
        Assert.Contains("BossMusicRules.Plays(", music);
        Assert.Contains("spaceBossFighting: game.BossBar.SpaceBossFighting(game.WorldTime)", music);
        Assert.Contains("giantFighting: game.GuardianGiantFight.Fighting(game.WorldTime)", music);
        // The finale's music is asked before the boss fight's, so it wins in the Guardian's system.
        int finale = music.IndexOf("string finale = FinaleContext(game, inSpace);", StringComparison.Ordinal);
        int bossFight = music.IndexOf("if (BossFightPlays(game, inSpace))", StringComparison.Ordinal);
        Assert.True(finale >= 0 && bossFight > finale, "the finale context must be decided before the boss fight's");
    }

    [Fact]
    public void ACruiserEntity_GoesThroughTheBossCheck_AndTheBossHasItsOwnModel()
    {
        string view = ClientTestPaths.SpaceViewSources();
        Assert.Contains("\"Cruiser\" => EscortCruisers.BuildCruiserEntityModel(_root.transform, e),", view);
        // #4399: a view without a game (the PlayMode test's stand-in) builds the plain cruiser instead of throwing.
        Assert.Contains("if (game == null || !EscortCruiserLook.IsEscortCruiser(e.Kind, e.Scale, game.BossBar.IsSpaceBoss(e.Id, now)))", view);
        Assert.Contains("return BuildCruiserModel(parent);", view); // every other cruiser is the plain model
        Assert.Contains("public Vector3 Muzzle => transform.TransformPoint(_hull.Muzzle);", view); // the mega laser leaves the barrel
        Assert.Contains("case \"Cruiser\": return _view.EscortCruisers.CruiserTargetRadius(e);", view);
        Assert.Contains("\"Cruiser\" => EscortCruisers.CruiserExplosionScale(m.Id),", view);
        Assert.Contains("if (hostileShip && EscortCruisers.BossBarSpeaksFor(e.Id))", view); // no small health bar over the boss
        Assert.Contains("UpdateEscortCruisers();", view);
        Assert.Contains("ResetEscortCruisers();", view);

        Assert.Contains("EnemyCatalog.EscortCruiser => SpaceEscortCruisers.BuildEscortCruiserModel(parent, _game, picture: true),", Script("EnemyPortraitRig.cs"));
    }

    /// <summary>#4739: the flying boss is its own ship's hull, at the one scale of every ship in flight, built beside the game.</summary>
    [Fact]
    public void TheBoss_IsDrawnFromItsOwnShip_AtTheScaleOfEveryShipInFlight()
    {
        string hull = Script("EscortCruiserHullView.cs");
        Assert.Contains("_body.localScale = Vector3.one * EscortCruiserRules.FlightScale;", hull);
        Assert.Contains("Task.Run(() => EscortCruiserHull.Build(content))", hull);
        Assert.Contains("Task.Run(() => MeshChunk(hull, coord, content, atlas, lamps))", hull);
        Assert.Contains("Application.platform == RuntimePlatform.WebGLPlayer", hull); // no worker threads there: slices
        string scale = EscortCruiserRules.FlightScale.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains($"internal const float FlightShipScale = {scale}f;", Script("SpaceView.cs"));

        string combat = Script("SpaceView.Combat.cs");
        Assert.Contains("bool onHull = EscortCruisers.NoseMeetsHull(e, shipPos, fwd, out float hullAt);", combat);
        Assert.Contains("if (onHull || missSq <= radius * radius)", combat);
        Assert.Contains("float score = EscortCruiserSight.FireScore(align, dist, range, onHull, hullAt);", combat);
        string weapons = Script("SpaceView.Weapons.cs");
        Assert.Contains("Vector3 hit = ShotEnd(target);", weapons);
        // Both places that make a shield bubble take the hull's box, and the sparks of an ion pulse jump on the hull.
        Assert.Contains("ShieldFor(id, go.transform, EscortCruisers.HullBounds(id) ?? LocalBoundsOf(go))", weapons);
        Assert.Contains("ShieldFor(e.Id, host.transform, EscortCruisers.HullBounds(e.Id) ?? LocalBoundsOf(host))", weapons);
        Assert.Contains("EscortCruisers.SparkPoint(e.Id, _ship.transform.position, dazed.transform.position)", weapons);
        Assert.Contains("EscortCruisers.HitGlow(e.Id);", Script("SpaceView.Entities.cs"));

        // What lies ahead and how wide its frame is: by the hull the pilot sees, at every place that asks.
        Assert.Contains("_view.Scanner.AheadScore(e, to, fwd, cone, out float score)", Script("SpaceTargetLock.cs"));
        Assert.Contains("EscortCruisers.FrameRadius(_lockId, _lockRadius)", Script("SpaceTargetLock.cs"));
        Assert.Contains("EscortCruisers.FrameRadius(target.Id, target.Radius)", Script("SpaceScanner.cs"));
        Assert.Contains("EscortCruisers.FrameRadius(e.Id, view.Scanner.TargetRadius(e))", Script("GuardianSightView.cs"));
    }

    [Fact]
    public void TheMegaLaser_BranchesOffFirst_AndTheClassicHeavyShotStaysAsItWas()
    {
        string maneuvers = Script("SpaceView.Maneuvers.cs");
        int branch = maneuvers.IndexOf("MegaLaserAim.IsMegaLaser(m.Style)", StringComparison.Ordinal);
        int classic = maneuvers.IndexOf("ShowHeavyCharge(m.EntityId, from.position, Mathf.Clamp(m.Seconds, 0.2f, 6f), atMe);", StringComparison.Ordinal);
        Assert.True(branch >= 0 && classic > branch, "the mega laser must branch off before the classic heavy shot's code");
        Assert.Contains("SpaceCombatFx.HeavyBeam(from.position, end, HeavyCol);", maneuvers);
        Assert.Contains("loc.Get(\"ui.space.heavy_warn\")", maneuvers);

        string fx = Script("SpaceCombatFx.cs");
        Assert.Contains("public static void HeavyCharge(Func<Vector3?> at, float seconds, Color color)", fx); // untouched
        Assert.Contains("FxKit.Beam(from, to, color, 1.1f, 0.45f, mat);", fx);                              // the classic beam
        Assert.Contains("public static void MegaLaserCharge(Func<Vector3?> muzzle, Func<Vector3?> aim, float seconds, Color color, bool atMe)", fx);
        Assert.Contains("MegaLaserAim.Alpha(t, seconds, atMe, still), MegaLaserAim.Width(t, atMe)", fx);

        string mega = Script("SpaceView.MegaLaser.cs");
        Assert.Contains("loc.Get(\"ui.space.mega_laser_warn\")", mega);
        Assert.Contains("MegaLaserAim.Countdown(_megaWarnUntil - Game.WorldTime)", mega);
        Assert.Contains("SpaceCombatFx.MegaLaserBeam(from, to, MegaCol, onRock);", mega);
        Assert.Contains("FxCamera.AddTrauma(", mega); // the jolt goes through FxCamera, which honours the comfort settings

        var content = TestContent.Shared;
        Assert.True(MegaLaserAim.IsMegaLaser(content.Enemy(EnemyCatalog.EscortCruiser).Tier(EnemyTiers.Normal).HeavyShotStyle),
            "the boss's heavy shot is the style the client draws as the mega laser");
    }

    [Fact]
    public void TheBosssWarp_HasItsOwnPicture()
    {
        string combat = Script("SpaceView.Combat.cs");
        Assert.Contains("fx.Style == BlocksBeyondTheStars.Shared.Definitions.EscortCruiserRules.WarpStyle", combat);
        Assert.Contains("EscortCruiserWarp(at, fx.Arriving);", combat);
        Assert.Contains("SpaceFx.WarpZip(at, dir.sqrMagnitude > 1e-4f ? dir : Vector3.right, fx.Arriving);", combat); // every other ship's, unchanged
        Assert.Contains("public static void WarpZip(Vector3 at, Vector3 dir, bool arriving, float size = 1f)", Script("SpaceFx.cs"));
    }

    [Fact]
    public void EveryNewSound_IsPlayedBehindAFallback_AndABundledClipHasItsMeta()
    {
        string view = ClientTestPaths.SpaceViewSources();
        string audio = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "audio");
        foreach (string id in NewSounds)
        {
            Assert.Contains($"audio.Has(\"{id}\")", view); // asked for before it is played: a missing clip takes the fallback
            Assert.Equal(AudioRange.Huge, AudioMixRules.RangeFor(id));
            string clip = Path.Combine(audio, id + ".mp3");
            if (File.Exists(clip))
            {
                Assert.True(File.Exists(clip + ".meta"), $"{id}.mp3 is bundled without its .meta");
            }
        }

        // The fallbacks are clips the game ships.
        foreach (string fallback in new[] { "heavy_shot_charge", "heavy_shot_fire", "raider_warp_in" })
        {
            Assert.Contains($"\"{fallback}\"", view);
            Assert.True(File.Exists(Path.Combine(audio, fallback + ".mp3")), $"{fallback}.mp3 is not bundled");
        }
    }
}
