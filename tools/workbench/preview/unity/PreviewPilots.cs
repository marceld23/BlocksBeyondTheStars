// Preview tool (tools/workbench, never part of the game): the pilot of a ship with an open cockpit, and the view from the seat, both by the game's own code.
#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>Pictures that belong to every ship with an open cockpit: near the seat from three sides, as the flight camera sees it, from
    /// far away (there a weak device draws the simple figure) and in first person, straight ahead and in a turn.</summary>
    internal static class PreviewPilots
    {
        /// <summary>The flight view's own lens.</summary>
        private const float FlightLens = 80f;

        public static IEnumerator Take(FlightStage stage, Transform ship, string key, string folder)
        {
            var pilot = OpenCockpitPilot.On(ship.gameObject);
            if (pilot == null)
            {
                yield break;
            }

            ship.localRotation = Quaternion.identity;
            pilot.Show(true);
            var views = new (string Name, string Label, Vector3 Eye, Vector3 At, float Lens)[]
            {
                ("bow", "Pilot von vorn", new Vector3(-1.7f, 1.7f, 4.6f), new Vector3(0f, 0.4f, 0.6f), 42f),
                ("side", "Pilot von der Seite", new Vector3(-4.2f, 1.0f, 0.9f), new Vector3(0f, 0.35f, 0.7f), 42f),
                ("behind", "Pilot von hinten", new Vector3(1.8f, 1.9f, -2.8f), new Vector3(0f, 0.3f, 0.8f), 45f),
                ("chase", "Flugkamera", new Vector3(0f, 4.5f, -13f), new Vector3(0f, 0.5f, 0f), FlightLens),
                ("far", "50 Bloecke weit weg", new Vector3(-11f, 7f, 21.4f), Vector3.zero, 12f),
            };
            foreach (var v in views)
            {
                stage.Look(v.Eye, v.At, v.Lens);
                for (float until = Time.unscaledTime + 0.7f; Time.unscaledTime < until;)
                {
                    yield return null; // the pilot looks twice a second how far away the camera is
                }

                yield return stage.Take(folder, key + "_pilot_" + v.Name, key, v.Label, frames: 60);
                Debug.Log($"[Preview] {key} {v.Name}: {Drawn(ship)}");
            }

            pilot.Show(false);
            stage.Camera.fieldOfView = FlightLens;
            foreach (var (name, label, lean) in new[] { ("seat", "Ich-Sicht", 0f), ("seat_turn", "Ich-Sicht in der Kurve", 14f) })
            {
                pilot.PlaceEye(stage.Camera.transform, Quaternion.Euler(0f, 0f, lean));
                yield return stage.Take(folder, key + "_pilot_" + name, key, label);
            }

            ship.localRotation = Quaternion.identity;
        }

        /// <summary>The ship of another player: the pilot in that player's colours.</summary>
        public static IEnumerator TakeOther(PreviewDriver d, FlightStage stage, SpaceShipDesign design, string key, string folder)
        {
            var root = stage.Trader(design);
            var pilot = OpenCockpitPilot.Attach(root.GetChild(0).gameObject, d.Content, design);
            if (pilot != null)
            {
                pilot.Other("another", 0x8D5A3C, 0xC83232, 0xE0E0E0, 0x303038).Show(true);
                stage.Look(new Vector3(-1.7f, 1.7f, 4.6f), new Vector3(0f, 0.4f, 0.6f), 42f);
                yield return stage.Take(folder, key + "_pilot_other", key, "anderer Spieler", frames: 60);
            }

            stage.Clear(root);
            yield return null;
        }

        private static string Drawn(Transform ship)
        {
            var parts = ship.GetComponentInChildren<PlayerAvatar>().GetComponentsInChildren<MeshRenderer>();
            return $"{parts.Count(p => p.enabled)} parts of the figure, {parts.Count(p => p.enabled && p.forceRenderingOff)} of them left out";
        }
    }
}
#endif
