using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Tells the Players on this PC when to start, their laps or points and Power-Ups, how much of a Derby is left, the Goals in Autoball and where the Ball is, and the result of all that and of the Cup. In a
    /// Split Screen what belongs to one Player is in their Half.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RaceDisplay : MonoBehaviour
    {
        const float SecondsGreenIsShown = 1.5f;
        const float SecondsOutIsShown = 2f;
        const float SecondsBalloonIsShown = 3.5f;

        /// <summary>From left to right, like their Goals.</summary>
        static readonly Team[] Teams = { Team.Stripes, Team.Dots };

        // Of the plate for the winner of a Cup, as in its style.
        const float ShareOfWidth = 0.96f;
        const float RoomBesideWinner = 168f;

        [SerializeField] Contest race;
        [SerializeField] LocalPlayers players;
        [SerializeField, Tooltip("None if there is no such thing")] CupCeremony ceremony;

        readonly List<Label> laps = new List<Label>();
        readonly List<VisualElement> powerUps = new List<VisualElement>();
        readonly List<VisualElement> pennants = new List<VisualElement>();
        readonly List<Label> secondsToTomato = new List<Label>();
        readonly List<Label> personalMessages = new List<Label>();
        IReadOnlyList<PlayerView> views;
        VisualElement divider;
        VisualElement playerDisplays;
        VisualElement messages;
        VisualElement lights;
        List<VisualElement> lamps;
        VisualElement results;
        VisualElement standings;
        (Vehicle vehicle, string howFar)[] listed = new (Vehicle, string)[0];
        VisualElement places;
        VisualElement names;
        VisualElement champion;
        VisualElement scoreboard;
        Label clock;
        BallArrows ballArrows;
        VisualElement last;
        VisualElement symbolOfLast;
        Label nameOfLast;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            divider = root.Q("divider");
            playerDisplays = root.Q("player-displays");
            messages = root.Q("messages");
            lights = root.Q("lights");
            lamps = lights.Query("lamp").ToList();
            results = root.Q("race-results");
            standings = root.Q("cup-standings");
            places = root.Q("places");
            names = root.Q("names");
            champion = root.Q("champion");
            clock = root.Q<Label>("clock");
            ballArrows = new BallArrows(root.Q("ball-arrows"));
            scoreboard = root.Q("scoreboard");
            if (race is Autoball && scoreboard.childCount == 1)
            {
                foreach (var team in Teams) ShowTeam(Add(scoreboard, new VisualElement(), "team"), team);
                scoreboard[1].SendToBack();
            }
            last = root.Q("last");
            last.Clear();
            symbolOfLast = Add(last, new VisualElement(), "symbol");
            nameOfLast = Add(last, new Label(), "message");
            views = null;
        }

        void Update()
        {
            if (views != SplitScreen.Views) StartAfresh();
            for (var i = laps.Count; i < players.Vehicles.Count; i++) AddPlayer(players.Vehicles[i]);

            var progresses = players.Vehicles.Select(race.ProgressOf).ToArray();
            var isOver = race.Clock.Phase == RacePhase.Over;
            for (var i = 0; i < progresses.Length; i++)
            {
                var isNews = !isOver && progresses[i].IsOut && players.Vehicles[i].SecondsOut < SecondsBalloonIsShown;
                laps[i].text = progresses[i].IsOut ? Texts.Get(isNews ? NewsFor(players.Vehicles[i]) : "knockout.out") : HowFar(players.Vehicles[i]);
                laps[i].parent.EnableInClassList("news", isNews);
                if (race is Autoball teams) ShowTeam(pennants[i], teams.TeamOf(players.Vehicles[i]));
                ShowPowerUp(powerUps[i], players.Vehicles[i].GetComponent<PowerUps>().State.Carried);
                ShowTomato(i);
                Show(personalMessages[i], isOver ? "" : MessageFor(progresses[i]), around: personalMessages[i].parent);
            }
            ShowLights(race.Clock);
            Show(clock, TextFor(race.Clock));
            // Beside the Goals.
            foreach (var team in scoreboard.Query("team").ToList()) Show(team, clock.text != "" && race.Clock.Phase is RacePhase.Underway or RacePhase.Over && !IsGreenShown(race.Clock));
            ballArrows.Show(isOver ? null : (race as Autoball)?.Ball, views);
            ShowLast((race as Race)?.LastOne);
            if (SplitScreen.AreResultsDue(race) && champion.childCount == 0 && HaveResultsChanged())
            {
                results.Clear();
                standings.Clear();
                if (Stage is { } stage)
                {
                    Add(results, new Label(TextFor(stage)), "heading");
                    results.parent.AddToClassList("side-by-side");
                    ListCupStandings();
                }
                if (race is Autoball autoball) ListTeams(autoball);
                else ListResults();
            }
            if (ceremony && ceremony.IsShowing && champion.childCount == 0) ShowCeremony();
        }

        /// <summary>Null in a single Race.</summary>
        static CupStage? Stage => RaceSetup.Current?.Stage;

        /// <summary>For other views than before.</summary>
        void StartAfresh()
        {
            views = SplitScreen.Views;
            Show(divider, views.Count > 1);
            playerDisplays.Clear();
            messages.Clear();
            laps.Clear();
            powerUps.Clear();
            pennants.Clear();
            secondsToTomato.Clear();
            personalMessages.Clear();
        }

        void AddPlayer(Vehicle vehicle)
        {
            var plate = AddPlate(PlaceFor(vehicle, playerDisplays), "player", vehicle);
            if (race is Autoball) pennants.Add(Add(plate, new VisualElement(), "team"));
            laps.Add(Add(plate, new Label(), "lap"));
            powerUps.Add(Add(plate, new VisualElement(), "power-up"));
            secondsToTomato.Add(Add(powerUps[powerUps.Count - 1], new Label(), "seconds-to-tomato"));
            personalMessages.Add(Add(AddPlate(PlaceFor(vehicle, messages), "personal", vehicle), new Label(), "message"));
        }

        /// <summary>In the place of the Power-Up, faint and with the seconds that are left until it can be dropped.</summary>
        void ShowTomato(int player)
        {
            var balloon = players.Vehicles[player].GetComponent<Balloon>();
            var seconds = balloon.IsThere ? Mathf.CeilToInt(balloon.SecondsToTomato) : 0;
            powerUps[player].EnableInClassList("tomato", balloon.IsThere);
            powerUps[player].EnableInClassList("not-ready", seconds > 0);
            Show(secondsToTomato[player], seconds > 0 ? seconds.ToString() : "");
        }

        /// <summary>The part of an element across the screen that is in the Half of a Player. All of it if the screen is not split.</summary>
        VisualElement PlaceFor(Vehicle vehicle, VisualElement across)
        {
            if (views.Count == 1) return across;
            var part = SplitScreen.ViewOf(vehicle).Camera.rect;
            var half = Add(across, new VisualElement(), "half");
            half.style.left = Length.Percent(100f * part.xMin);
            half.style.width = Length.Percent(100f * part.width);
            return half;
        }

        void ShowLights(RaceClock now)
        {
            var isGreen = IsGreenShown(now);
            Show(lights, isGreen || now.Phase == RacePhase.Lights);
            for (var i = 0; i < lamps.Count; i++)
            {
                lamps[i].EnableInClassList("red", i < now.RedLights);
                lamps[i].EnableInClassList("green", isGreen);
            }
        }

        /// <summary>Whoever is going to be out of a Knockout soon. Null to show nobody.</summary>
        void ShowLast(Vehicle vehicle)
        {
            Show(last, vehicle);
            if (!vehicle) return;
            ShowMarker(symbolOfLast, vehicle.GetComponent<MarkerBearer>().Marker);
            nameOfLast.text = Texts.Get("knockout.last", NameOf(vehicle));
        }

        static bool IsGreenShown(RaceClock now) => now.Phase == RacePhase.Underway && now.SecondsInPhase < SecondsGreenIsShown;

        string TextFor(RaceClock now) => now.Phase switch
        {
            RacePhase.Gathering when players.Vehicles.Count > 0 =>
                (Stage is { } stage ? TextFor(stage) + "\n" : "") + Texts.Get(race.Kind, "starts-in", Mathf.CeilToInt(now.SecondsLeft)),
            RacePhase.Underway when IsGreenShown(now) => Texts.Get("race.go"),
            RacePhase.Underway when race is Derby derby => MinutesAndSeconds(Mathf.CeilToInt(derby.SecondsLeft)),
            // It is above the results then.
            RacePhase.Over when results.childCount > 0 => "",
            RacePhase.Underway or RacePhase.Over when race is Autoball autoball => TextFor(autoball.Game, now.Phase == RacePhase.Over),
            RacePhase.LastChance => Texts.Get("race.ends-in", Mathf.CeilToInt(now.SecondsLeft)),
            _ => ""
        };

        /// <summary>The Goals of both Teams, and below that what goes on at the moment or who has won.</summary>
        static string TextFor(AutoballGame game, bool isOver) => $"{GoalsIn(game)}\n" + (isOver ? WhoHasWon(game)
            : game.Stage == AutoballStage.Cheering ? Texts.Get("autoball.goal")
            : game.Stage == AutoballStage.KickOff ? Mathf.CeilToInt(AutoballRules.SecondsToKickOff(game)).ToString()
            : (AutoballRules.IsExtraTime(game) ? Texts.Get("autoball.next-goal-wins") + " " : "") + MinutesAndSeconds(Mathf.CeilToInt(AutoballRules.SecondsLeft(game))));

        static string GoalsIn(AutoballGame game) => Texts.Get("autoball.goals", NameOf(Team.Stripes), game.GoalsOf(Team.Stripes), game.GoalsOf(Team.Dots), NameOf(Team.Dots));

        static string WhoHasWon(AutoballGame game) => game.Leading is { } winner ? Texts.Get("autoball.winner", NameOf(winner)) : Texts.Get("autoball.draw");

        static string NameOf(Team team) => Texts.Get($"team.{team}");

        static string MinutesAndSeconds(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        /// <summary>Whether they are not listed like that yet. On a PC that follows the Host the last news of them can come a little late.</summary>
        bool HaveResultsChanged()
        {
            var now = race.Standings.Select(vehicle => (vehicle, HowFar(vehicle) + OwnGoalsOf(vehicle))).ToArray();
            if (now.SequenceEqual(listed)) return false;
            listed = now;
            return true;
        }

        string TextFor(CupStage stage) => Texts.Get(race is Derby ? "cup.derby" : "cup.race", stage.Race, stage.Races);

        void ListResults()
        {
            foreach (var vehicle in race.Standings)
            {
                var row = AddPlate(results, "result", vehicle);
                Add(row, new Label(Ordinal(race.PositionOf(vehicle))), "position");
                Add(row, new NameLabel { text = NameOf(vehicle) }, "name");
                Add(row, new Label(HowFar(vehicle)), "lap");
            }
        }

        /// <summary>
        /// Side by side, the winner first. The place within a Team means nothing. All Goals of a Team are there: those of its
        /// Players and the own Goals of the others.
        /// </summary>
        void ListTeams(Autoball autoball)
        {
            Add(results, new Label(WhoHasWon(autoball.Game)), "heading");
            var teams = Add(results, new VisualElement(), "team-columns");
            foreach (var team in Teams.OrderByDescending(autoball.Game.GoalsOf))
            {
                var column = Add(teams, new VisualElement(), "team-column");
                var plate = Add(column, new VisualElement(), "team-plate");
                plate.AddToClassList("plate");
                ShowTeam(Add(plate, new VisualElement(), "team"), team);
                Add(plate, new Label(NameOf(team)), "team-name");
                Add(plate, new Label(autoball.Game.GoalsOf(team).ToString()), "team-goals");
                foreach (var vehicle in race.Standings.Where(vehicle => autoball.TeamOf(vehicle) == team))
                {
                    var row = AddPlate(column, "result", vehicle);
                    Add(row, new NameLabel { text = NameOf(vehicle) }, "name");
                    var goals = Add(row, new VisualElement(), "goals");
                    Add(goals, new Label(HowFar(vehicle)), "lap");
                    if (OwnGoalsOf(vehicle) is var own and not "") Add(goals, new Label(own), "own-goals");
                }
                var others = TeamRules.Other(team);
                var given = race.Standings.Where(vehicle => autoball.TeamOf(vehicle) == others).Sum(vehicle => autoball.ScoreOf(vehicle).OwnGoals);
                if (given > 0) Add(column, new Label(Texts.Get("autoball.own-goals-of", NameOf(others), given)), "plate").AddToClassList("given-goals");
            }
        }

        /// <summary>Empty if there are none.</summary>
        string OwnGoalsOf(Vehicle vehicle) => race is Autoball autoball && autoball.ScoreOf(vehicle).OwnGoals is var own and > 0 ? Texts.Get("autoball.own-goals", own) : "";

        void ListCupStandings()
        {
            Add(standings, new Label(Texts.Get("cup.standings")), "heading");
            var overall = race.CupStandings;
            for (var i = 0; i < overall.Count; i++)
            {
                var (vehicle, points) = overall[i];
                var row = AddPlate(standings, "standing", vehicle);
                Add(row, new Label(Ordinal(i + 1)), "position");
                Add(row, new NameLabel { text = NameOf(vehicle) }, "name");
                Add(row, new Label($"+{points - race.CupPointsOf(vehicle)}"), "gained");
                Add(row, new Label(points.ToString()), "points");
            }
        }

        /// <summary>The podium has to be seen, so only the overall standings stay, beside it.</summary>
        void ShowCeremony()
        {
            Show(results, false);
            Show(places, false);
            Show(names, false);
            standings.parent.RemoveFromClassList("side-by-side");
            standings.parent.AddToClassList("beside-podium");
            AddSymbol(champion, ceremony.Winner.GetComponent<MarkerBearer>().Marker);
            Add(champion, new NameLabel(() => ShareOfWidth * champion.parent.layout.width - RoomBesideWinner) { text = Texts.Get("cup.winner", NameOf(ceremony.Winner)) }, "winner");
            Show(champion, true);
        }

        string NameOf(Vehicle vehicle) =>
            race.PlayerNumberOf(vehicle) is { } number ? Texts.NameOf(race.PlayerNameOf(vehicle), number) : Texts.Get("bot");

        static string MessageFor(RaceProgress progress) => progress.SecondsLeftOfStartBoost > 0f ? Texts.Get("race.boost") : "";

        /// <summary>For a Player who has just been thrown out. In their display, because in the middle it would hide those who are still in.</summary>
        static string NewsFor(Vehicle vehicle) => vehicle.SecondsOut < SecondsOutIsShown ? "knockout.you-are-out"
            : vehicle.GetComponent<Balloon>().IsThere ? "knockout.balloon" : "knockout.out";

        /// <summary>The lap of a Vehicle, the one after which it was out of a Knockout, its points in a Derby, or its Goals in Autoball.</summary>
        string HowFar(Vehicle vehicle) => race switch
        {
            Derby derby => Texts.Get("derby.points", derby.ScoreOf(vehicle).Points),
            Race { IsKnockout: true } knockout when race.ProgressOf(vehicle).IsOut => Texts.Get("knockout.out-in-lap", knockout.LapOfGoingOut(vehicle)),
            Race { IsKnockout: true } when race.ProgressOf(vehicle).HasFinished => Texts.Get("knockout.won"),
            Autoball autoball => Texts.Get("autoball.achieved", autoball.ScoreOf(vehicle).Goals),
            Race when race.ProgressOf(vehicle).HasFinished => Texts.Get("race.finished"),
            Race { Configuration: var configuration } => Texts.Get("race.lap", race.ProgressOf(vehicle).LapOf(configuration), configuration.Laps),
            _ => ""
        };

        static string Ordinal(int position) => Texts.Get($"position.{position}");

        /// <summary>A row that begins with the Player Marker of a Vehicle.</summary>
        static VisualElement AddPlate(VisualElement parent, string kind, Vehicle vehicle)
        {
            var plate = Add(parent, new VisualElement(), kind);
            plate.AddToClassList("plate");
            AddSymbol(plate, vehicle.GetComponent<MarkerBearer>().Marker);
            return plate;
        }
    }
}
