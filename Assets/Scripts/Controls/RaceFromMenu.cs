using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Sets up the Race on this Track as chosen in the menu. Whoever starts the game here comes to the menu first.</summary>
    [RequireComponent(typeof(Race), typeof(LocalPlayers), typeof(Bots))]
    public sealed class RaceFromMenu : MonoBehaviour
    {
        void Start()
        {
            if (RaceSetup.Current is not { } setup)
            {
                RaceSetup.GoToMenu();
                return;
            }
            // Only in tests, which let them in themselves.
            if (setup.Players.Count == 0) return;

            var race = GetComponent<Race>();
            race.Laps = setup.Settings.Laps;
            race.HasRefuelling = setup.Settings.HasRefuelling;
            var bots = GetComponent<Bots>();
            bots.enabled = setup.Settings.Bots != null;
            if (setup.Settings.Bots is { } level) bots.Level = level;
            foreach (var player in setup.Players) GetComponent<LocalPlayers>().Join(player);
        }
    }
}
