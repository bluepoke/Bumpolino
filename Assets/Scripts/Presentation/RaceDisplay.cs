using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bumpolino.Presentation
{
    /// <summary>Tells the Players on this PC how to join, their current laps and when the Race is over.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RaceDisplay : MonoBehaviour
    {
        const string HowToJoin = "Join: Space (WASD), Enter (arrows) or gamepad A";

        [SerializeField] Race race;
        [SerializeField] LocalPlayers players;

        readonly List<Label> laps = new List<Label>();
        readonly List<Label> warnings = new List<Label>();
        VisualElement lapRow;
        VisualElement messages;
        Label finish;
        Label join;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            lapRow = root.Q("laps");
            messages = root.Q("messages");
            finish = root.Q<Label>("finish");
            join = root.Q<Label>("join");
            laps.Clear();
            warnings.Clear();
        }

        void Update()
        {
            for (var i = laps.Count; i < players.Vehicles.Count; i++) AddPlayer(players.Vehicles[i]);

            var progresses = players.Vehicles.Select(race.ProgressOf).ToArray();
            for (var i = 0; i < progresses.Length; i++)
            {
                laps[i].text = progresses[i].HasFinished ? "Finished!" : $"Lap {progresses[i].LapOf(race.Configuration)} / {race.Configuration.Laps}";
                Show(warnings[i], progresses[i].HasMissedCheckpoint ? "Go back, you missed a part!" : "");
            }
            Show(finish, progresses.Length > 0 && progresses.All(progress => progress.HasFinished) ? "Finished!" : "");

            // Out of the way once the Race is well under way. Joining still works.
            var isEarly = progresses.All(progress => progress.LapOf(race.Configuration) == 1);
            Show(join, players.HaveRoom && isEarly ? HowToJoin : "");
            join.EnableInClassList("join-first", progresses.Length == 0);
        }

        void AddPlayer(Vehicle vehicle)
        {
            var colour = vehicle.GetComponent<VehiclePaint>().Colour;
            laps.Add(AddPlate(lapRow, "lap", colour));
            warnings.Add(AddPlate(messages, "warning", colour));
        }

        static Label AddPlate(VisualElement parent, string kind, Color colour)
        {
            var plate = new Label { name = kind, pickingMode = PickingMode.Ignore };
            plate.AddToClassList("plate");
            plate.AddToClassList(kind);
            plate.style.borderLeftColor = colour;
            parent.Add(plate);
            return plate;
        }

        static void Show(Label label, string text)
        {
            label.text = text;
            label.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
