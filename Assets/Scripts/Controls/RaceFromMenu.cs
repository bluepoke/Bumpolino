using System.Linq;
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
            if (setup.Players.Count == 0 && !setup.IsShared) return;

            var race = GetComponent<Race>();
            race.Laps = setup.Options.Laps;
            race.HasRefuelling = setup.Options.HasRefuelling;
            var bots = GetComponent<Bots>();
            if (setup.IsShared)
            {
                // The Host does both for all PCs.
                race.enabled = bots.enabled = false;
                return;
            }

            // A device can be unplugged by the time they race again.
            var players = setup.Players.Where(player => DeviceShare.Connected().Contains(player.Share)).ToArray();
            if (players.Length == 0)
            {
                RaceSetup.GoToMenu();
                return;
            }

            bots.enabled = setup.Options.Bots != null;
            if (setup.Options.Bots is { } level) bots.Level = level;
            foreach (var player in players) GetComponent<LocalPlayers>().Join(player);
        }
    }
}
