// Preview tool (tools/workbench, never part of the game): ship designs that are not in the game yet, read from a folder, with a pilot in the open seat.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using UnityEngine;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>The folder named by the environment variable BBTS_PREVIEW_DRAFT holds ships.json (a list as in the game's data) and one
    /// layout file per ship (its name is the layout key). They join the content of this run only.</summary>
    internal static class PreviewDrafts
    {
        private static readonly HashSet<string> Keys = new HashSet<string>();

        public static bool Has(string key) => Keys.Contains(key);

        public static void Join(GameContent content)
        {
            string dir = Environment.GetEnvironmentVariable("BBTS_PREVIEW_DRAFT");
            if (string.IsNullOrEmpty(dir))
            {
                return;
            }

            var ships = (Dictionary<string, ShipDefinition>)Field("_ships").GetValue(content);
            var layouts = (Dictionary<string, ShipLayout>)Field("_shipLayouts").GetValue(content);
            foreach (var ship in JsonSerializer.Deserialize<List<ShipDefinition>>(File.ReadAllText(Path.Combine(dir, "ships.json")), ContentLoader.JsonOptions))
            {
                var layout = JsonSerializer.Deserialize<ShipLayout>(File.ReadAllText(Path.Combine(dir, ship.Layout + ".json")), ContentLoader.JsonOptions);
                layout.Key = ship.Layout;
                layouts[layout.Key] = layout;
                ships[ship.Key] = ship;
                Keys.Add(ship.Key);
                Debug.Log($"[Preview] draft {ship.Key}: {layout.Cells.Count} cells");
            }
        }

        private static FieldInfo Field(string name) => typeof(GameContent).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>Pictures of a draft with its pilot: as on the owner's picture, near the seat, from behind and as the flight camera sees it.</summary>
        public static IEnumerator Take(PreviewDriver d, FlightStage stage, Transform ship, SpaceShipDesign design, string key, string folder)
        {
            var body = Seat(d, ship, key, design);
            var views = new (string Name, string Label, Vector3 Eye, Vector3 At, float Lens)[]
            {
                ("asked", "wie im Vorbild", new Vector3(-6.2f, 1.0f, 6.6f), new Vector3(0.4f, 0f, 0f), 40f),
                ("seat", "Sitz von vorn", new Vector3(-1.7f, 1.6f, 3.3f), new Vector3(0f, 0.1f, 0.6f), 45f),
                ("behind", "Sitz von hinten", new Vector3(2.0f, 1.9f, -2.6f), new Vector3(0f, 0.1f, 0.8f), 45f),
                ("chase", "Flugkamera", new Vector3(0f, 4.5f, -13f), Vector3.zero, 80f),
                ("top", "oben", new Vector3(0.01f, 11f, -0.5f), Vector3.zero, 45f),
            };
            ship.localRotation = Quaternion.identity;
            foreach (var v in views)
            {
                stage.Look(v.Eye, v.At, v.Lens);
                yield return stage.Take(folder, key + "_" + v.Name, key, v.Label);
            }

            UnityEngine.Object.Destroy(body);
        }

        private static GameObject Seat(PreviewDriver d, Transform ship, string key, SpaceShipDesign design)
        {
            var cells = d.Content.GetShipLayout(d.Content.GetShip(key).Layout).Cells;
            var seat = cells.First(c => FurnitureShapes.IsSeat(ShapeCode.ShapeOf(c.Shape)));
            var centre = new Vector3(Middle(design.X), Middle(design.Y), Middle(design.Z));
            var body = new GameObject("Pilot");
            body.transform.SetParent(ship, false);
            body.transform.localPosition = new Vector3(seat.X + 0.5f, seat.Y - PlayerAvatar.SeatDrop, seat.Z + 0.5f) - centre;
            var pilot = body.AddComponent<PlayerAvatar>();
            pilot.Build(new ClientSettings());
            pilot.SetVisible(true);
            pilot.SetSeated(true);
            return body;
        }

        private static float Middle(IEnumerable<int> at) => (at.Min() + at.Max() + 1) * 0.5f;
    }
}
#endif
