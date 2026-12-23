using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bumpolino.Presentation
{
    /// <summary>Tells the Player the current lap and when the Race is over.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RaceDisplay : MonoBehaviour
    {
        [SerializeField] Race race;

        Label lap;
        Label message;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            lap = root.Q<Label>("lap");
            message = root.Q<Label>("message");
        }

        void Update()
        {
            var progress = race.Progress;
            lap.text = $"Lap {progress.LapOf(race.Configuration)} / {race.Configuration.Laps}";
            message.text = progress.HasFinished ? "Finished!" : progress.HasMissedCheckpoint ? "Go back, you missed a part!" : "";
            message.style.display = message.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
