// Preview tool (tools/workbench, never part of the game): the vehicles of the planets (speeder, boat, Guardian speeder) in daylight on plain
// ground or water, built by SpeederView itself, and the miniature in the hand, built by HeldItem itself (#4771).
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    internal static class PreviewVehicles
    {
        private const float HoverHeight = 1.3f, FloatHeight = 0.35f; // PlayerVehicleDrive: the driver's feet above the ground / the water
        private const float Morning = 0.4f;

        private static readonly (string Kind, string Item, string Label)[] Kinds =
        {
            ("speeder", "speeder", "Gleiter"), ("boat", "boat", "Boot"), ("guardian_speeder", "guardian_speeder", "Waechter-Gleiter"),
        };

        /// <summary>The camera in the vehicle's own frame (the driver's feet at the origin, the bow toward +Z). At speed the driver's legs go as they do in the game.</summary>
        private static readonly (string Name, string Label, Vector3 Eye, Vector3 At, float Lens, string Driver)[] Views =
        {
            ("front", "vorn", new Vector3(4.1f, 2.3f, 6.1f), new Vector3(0f, 0.55f, 0f), 38f, "no"),
            ("stern", "Heck", new Vector3(-4.1f, 2.5f, -6.1f), new Vector3(0f, 0.5f, -0.1f), 38f, "no"),
            ("side", "Seite", new Vector3(8.1f, 0.9f, 0f), new Vector3(0f, 0.6f, 0f), 38f, "no"),
            ("above", "oben", new Vector3(0f, 8.2f, -0.9f), new Vector3(0f, 0.5f, 0f), 38f, "no"),
            ("driver", "mit Fahrer", new Vector3(-4.6f, 2.0f, 4.4f), new Vector3(0f, 0.8f, 0f), 38f, "stands"),
            ("chase", "Spielkamera, in Fahrt", new Vector3(0f, 2.4f, -5.5f), new Vector3(0f, 1.0f, 0f), 75f, "runs"),
            ("eye", "Augen des Fahrers", new Vector3(0f, 1.6f, 0f), new Vector3(0f, 1.3f, 1f), 75f, "no"),
        };

        public static IEnumerator Run(PreviewDriver d)
        {
            var levels = new[] { (QualityPreset.High, "vehicles"), (QualityPreset.Medium, "vehicles_medium"), (QualityPreset.Low, "vehicles_low"), (QualityPreset.Potato, "vehicles_potato") };
            string asked = d.Only.FirstOrDefault(o => o.StartsWith("level=", StringComparison.OrdinalIgnoreCase));
            var kinds = Kinds.Where(k => !d.Only.Any(o => Kinds.Any(x => x.Kind == o)) || d.Only.Contains(k.Kind)).ToList();
            foreach (var (preset, folder) in levels)
            {
                if (asked != null && !string.Equals(asked.Substring(6), preset.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (d.Only.Length == 0)
                {
                    Shot.Fresh(Path.Combine(d.Out, folder));
                }

                d.Apply(preset);
                yield return Level(d, Path.Combine(d.Out, folder), kinds, whole: preset == QualityPreset.High);
            }
        }

        private static IEnumerator Level(PreviewDriver d, string folder, List<(string Kind, string Item, string Label)> kinds, bool whole)
        {
            var stage = new FlightStage(d);
            var game = stage.Game;
            game.SpaceViewActive = false;
            Reach.Set(game, "Environment", new WorldEnvironment { TimeOfDay = Morning, CloudDensity = 0.1f, AtmosphereDensity = 0.3f, FloraTint = 0x6FA84A, SkyColor = 0x7FB6EE });
            game.PlayerPosition = Vector3.zero;
            game.SetCaptureEnvironment(Morning, "clear");
            game.RequestCaptureSnap();
            HeldItem.MeshKitResolver = () => (game.Content, game.Atlas, game.ChunkMaterial, game.ChunkMaterialTransparent);
            HeldItem.ModelResolver = key => game.Content.GetItem(key)?.HeldModel;

            var host = new GameObject("PreviewSpeeders");
            host.SetActive(false);
            var view = host.AddComponent<SpeederView>(); // asleep: its builder and its placing are called by hand
            view.Game = game;
            var land = Ground(d, stage, "grass", null);
            var lake = Ground(d, stage, "sand", "water");
            Action tick = null;
            d.EachUpdate = () => tick?.Invoke();
            yield return PreviewDriver.Frames(10);
            foreach (var (kind, item, label) in kinds)
            {
                bool boat = kind == "boat";
                land.SetActive(!boat);
                lake.SetActive(boat);
                float y = boat ? FloatHeight : HoverHeight;
                var said = new NetSpeeder { Id = "preview", OwnerId = "preview", DriverId = "somebody", Kind = kind, Y = y };
                var obj = Activator.CreateInstance(typeof(SpeederView).GetNestedType("Obj", BindingFlags.NonPublic), true);
                var root = new GameObject("Vehicle");
                Reach.Set(obj, "Root", root);
                Reach.Set(obj, "Design", string.Empty);
                Reach.Set(obj, "HullColor", 0);
                Reach.Call(view, "BuildMesh", said, obj);
                yield return null;
                Count(root, kind + " " + d.Settings.Preset);

                var body = new GameObject("Driver");
                body.transform.position = new Vector3(0f, y, 0f);
                var driver = body.AddComponent<PlayerAvatar>();
                driver.Build(new Color(0.85f, 0.66f, 0.5f), new Color(0.95f, 0.55f, 0.15f), new Color(0.95f, 0.55f, 0.15f), new Color(0.25f, 0.3f, 0.4f), spacesuit: true);
                driver.SetVisible(true);
                string pose = "no";
                tick = () =>
                {
                    Reach.Call(view, "PositionAndAnimate", said, obj);
                    if (pose == "runs")
                    {
                        Reach.TrySet(driver, "_speedSmooth", 13f);
                    }
                };

                foreach (var shot in Views.Where(v => whole || v.Name is "front" or "stern" or "driver"))
                {
                    pose = shot.Driver;
                    body.SetActive(pose != "no");
                    var up = new Vector3(0f, y, 0f);
                    stage.Look(up + shot.Eye, up + shot.At, shot.Lens);
                    yield return stage.Take(folder, kind + "_" + shot.Name, label + (Array.IndexOf(Views, shot) < 4 ? "" : ", in Fahrt"), shot.Label, 24);
                }

                body.SetActive(false);
                root.SetActive(false);
                var hand = new GameObject("Hand").transform;
                hand.position = new Vector3(0f, 1.5f, 0f);
                var held = HeldItem.Build(hand, HeldItem.Kind.Vehicle, Color.gray, null, item);
                Count(held, kind + " in the hand, " + d.Settings.Preset);
                stage.Look(hand.position + new Vector3(-0.30f, 0.26f, -0.42f), hand.position + new Vector3(0f, 0.01f, 0.18f), 38f);
                yield return stage.Take(folder, kind + "_hand", label + ", in Fahrt", "in der Hand", 24);

                tick = null;
                UnityEngine.Object.Destroy(hand.gameObject);
                UnityEngine.Object.Destroy(body);
                UnityEngine.Object.Destroy(root);
                yield return null;
            }

            HeldItem.MeshKitResolver = null;
            HeldItem.ClearItemResolvers();
            HeldItem.ReleasePartMaterials(); // the miniatures' cache too: the next level builds its own
            UnityEngine.Object.Destroy(land);
            UnityEngine.Object.Destroy(lake);
            UnityEngine.Object.Destroy(host);
            stage.Dispose();
            yield return PreviewDriver.Frames(3);
        }

        /// <summary>Plain ground at height 0, or water that stands to height 0 over a bed four blocks down.</summary>
        private static GameObject Ground(PreviewDriver d, FlightStage stage, string bed, string fluid)
        {
            const int Reach4 = 4, Size = WorldConstants.ChunkSize;
            var content = d.Content;
            BlockId floor = content.GetBlock(bed).NumericId, wet = fluid != null ? content.GetBlock(fluid).NumericId : BlockId.Air;
            int top = fluid != null ? -4 : 0;
            BlockId At(int x, int y, int z) => y < top ? floor : y < 0 ? wet : BlockId.Air;
            var root = new GameObject("Ground " + bed);
            for (int cx = -Reach4; cx < Reach4; cx++)
            {
                for (int cz = -Reach4; cz < Reach4; cz++)
                {
                    var chunk = new ChunkData(new ChunkCoord(cx, -1, cz));
                    for (int x = 0; x < Size; x++)
                    {
                        for (int y = 0; y < Size; y++)
                        {
                            for (int z = 0; z < Size; z++)
                            {
                                chunk.Set(x, y, z, At(x, y - Size, z));
                            }
                        }
                    }

                    var (mesh, collider) = ChunkMesher.Build(chunk, content, At, stage.Game.Atlas);
                    UnityEngine.Object.Destroy(collider);
                    var go = new GameObject("Chunk");
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(cx * Size, -Size, cz * Size);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = new[] { stage.Game.ChunkMaterial, stage.Game.ChunkMaterialTransparent };
                }
            }

            return root;
        }

        private static long Triangles(Mesh mesh) => Enumerable.Range(0, mesh.subMeshCount).Sum(i => (long)mesh.GetIndexCount(i)) / 3;

        private static void Count(GameObject root, string what)
        {
            var meshes = root.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).ToList();
            int solid = meshes.Where(f => f.transform.parent == root.transform && f.sharedMesh.subMeshCount > 1).Sum(f => f.sharedMesh.vertexCount);
            Debug.Log($"[Preview] {what}: {meshes.Sum(f => f.sharedMesh.vertexCount)} vertices in {meshes.Count} meshes, the hull {solid}, triangles {meshes.Sum(f => Triangles(f.sharedMesh))}, collider triangles {root.GetComponentsInChildren<MeshCollider>().Where(c => c.sharedMesh != null).Sum(c => Triangles(c.sharedMesh))}, box {FlightStage.SolidBounds(root.transform)}");
        }
    }
}
#endif
