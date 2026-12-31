using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Sets up the Race on this Track, or the Derby in this Arena, as chosen in the menu, or the one behind the title. Whoever starts the game here comes to the menu first.</summary>
    [RequireComponent(typeof(Contest), typeof(LocalPlayers), typeof(Bots))]
    public sealed class RaceFromMenu : MonoBehaviour
    {
        const int BotsForShow = 4;

        void Start()
        {
            if (RaceSetup.Current is not { } setup)
            {
                RaceSetup.GoToMenu();
                return;
            }
            if (setup.IsForShow)
            {
                PutOnShow();
                return;
            }
            GetComponent<Contest>().Venue.Weather = setup.Weather;
            // Only in tests, which let them in themselves.
            if (setup.Players.Count == 0 && !setup.IsShared) return;

            var contest = GetComponent<Contest>();
            if (contest is Race race)
            {
                race.IsKnockout = setup.Options.Contest == ContestKind.Knockout;
                race.Laps = setup.Options.Laps;
                race.HasRefuelling = setup.Options.HasRefuelling;
            }
            var bots = GetComponent<Bots>();
            if (setup.IsShared)
            {
                // The Host does both for all PCs.
                contest.enabled = bots.enabled = false;
                return;
            }

            // A device can be unplugged by the time they race again.
            var connected = DeviceShare.Connected();
            var players = Enumerable.Range(0, setup.Players.Count).Where(i => connected.Contains(setup.Players[i].Share)).ToArray();
            // Those who are left may be too few for the contest. The menu says so.
            if (players.Length == 0 || ContestRules.ProblemWith(setup.Options.Contest, players.Select(i => setup.Players[i].Team).ToArray(), setup.Options.Bots != null) != null)
            {
                RaceSetup.GoToMenu();
                return;
            }

            bots.enabled = setup.Options.Bots != null;
            if (setup.Options.Bots is { } choice) bots.Choice = choice;
            var grid = setup.Cup == null ? null : new CupGrid(setup.Cup, players.Select(i => CupGrid.RacerAt("", i)), bots.enabled);
            bots.Grid = grid;
            for (var i = 0; i < players.Length; i++) GetComponent<LocalPlayers>().Join(setup.Players[players[i]], grid?.Players[i]);
        }

        /// <summary>Nobody has to get ready, so the Bots are off at once.</summary>
        void PutOnShow()
        {
            var race = GetComponent<Race>();
            race.Laps = RaceConfiguration.Endless;
            race.HasRefuelling = true;
            GetComponent<Bots>().TakePlaces(BotsForShow);
            race.SkipStart();
        }
    }
}
