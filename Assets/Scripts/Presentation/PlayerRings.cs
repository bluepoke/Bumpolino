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
    /// Shows the Players on this PC their position and their fuel where they look anyway: with a Fuel Ring around
    /// their Vehicle and a number on it, or a blinking pump symbol once the tank is empty. In the finish
    /// the number becomes a large badge. Above every Vehicle that finds a Power-Up its symbol flashes, and
    /// further above are the Player Names. In a Split Screen everybody sees only their own ring and number, but all of the
    /// symbols and names.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    // After the camera has moved, so that the numbers don't lag behind, and after the arrows to missed Checkpoints.
    [DefaultExecutionOrder(110)]
    public sealed class PlayerRings : MonoBehaviour
    {
        const float SecondsToGrow = 0.6f;
        const float LargestWhenChanged = 1.8f;

        static readonly string[] Medals = { "gold", "silver", "bronze" };

        [SerializeField] Contest race;
        [SerializeField] LocalPlayers players;
        [SerializeField] FuelRing ringPrefab;

        readonly List<FuelRing> rings = new List<FuelRing>();
        readonly List<FoundPowerUps> foundPowerUps = new List<FoundPowerUps>();
        readonly List<NameTags> nameTags = new List<NameTags>();
        readonly List<Dictionary<Vehicle, RingOnScreen>> ringsOnScreen = new List<Dictionary<Vehicle, RingOnScreen>>();
        readonly List<(int position, float changedAt)> shown = new List<(int, float)>();
        IReadOnlyList<PlayerView> views;
        MissedCheckpoints missed;

        void Awake() => missed = FindAnyObjectByType<MissedCheckpoints>();

        void LateUpdate()
        {
            if (!Camera.main) return;
            var numbers = GetComponent<UIDocument>().rootVisualElement.Q("places");
            while (numbers.childCount < players.Vehicles.Count) Add(numbers, new Label(), "place");

            if (views != SplitScreen.Views) StartAfresh(numbers.parent);
            foreach (var inView in ringsOnScreen) inView.Clear();

            var isOver = race.Clock.Phase == RacePhase.Over;
            for (var i = 0; i < players.Vehicles.Count; i++)
            {
                if (i == rings.Count) AddPlayer(players.Vehicles[i]);
                var view = SplitScreen.ViewOf(players.Vehicles[i]);
                var beginning = FuelRing.Beginning(view.Camera);
                var middle = players.Vehicles[i].transform.position;
                var radius = FuelRing.Radius * players.Vehicles[i].Size;
                var progress = race.ProgressOf(players.Vehicles[i]);
                view.Claim(rings[i].gameObject);
                rings[i].gameObject.SetActive(race is Race { HasRefuelling: true } && !isOver && !progress.HasFinished && !progress.IsOut);
                if (rings[i].gameObject.activeSelf) rings[i].Show(middle, beginning, radius, progress.Fuel, progress.IsLowOnFuel);

                var number = (Label)numbers[i];
                // Whoever finishes last would never see the badge otherwise.
                Show(number, race is not Autoball && !progress.IsOut && (!isOver || progress.HasFinished));
                ShowPosition(number, i, progress.HasFinished);
                if (progress.IsLimping) number.text = "";
                number.EnableInClassList("empty", progress.IsLimping);
                number.visible = !progress.IsLimping || FuelBlink.IsLit;
                var place = Put(number, numbers.layout.size, view.Camera, view.Camera.WorldToViewportPoint(Ground.Beside(Ground.At(middle), middle + beginning * radius).point));
                if (progress.IsOut) continue;
                ringsOnScreen[view == views[0] ? 0 : 1][players.Vehicles[i]] = new RingOnScreen(rings[i].gameObject.activeSelf ? AreaOf(middle, radius + FuelRing.Width / 2f, numbers.layout.size, view.Camera) : default, place);
            }
            for (var i = 0; i < views.Count; i++)
            {
                foundPowerUps[i].Show(race.Standings, numbers.parent.Q("found"), views[i].Camera);
                // The results say who is who.
                if (isOver) continue;
                var arrows = missed ? missed.ArrowsOnScreen(numbers.layout.size, views[i]) : Enumerable.Empty<Rect>();
                nameTags[i].Show(race, numbers.parent.Q("names"), views[i].Camera, ringsOnScreen[i], foundPowerUps[i], arrows);
            }
            Show(numbers.parent.Q("names"), !isOver);
        }

        /// <summary>For other views than before.</summary>
        void StartAfresh(VisualElement screen)
        {
            views = SplitScreen.Views;
            screen.Q("found").Clear();
            screen.Q("names").Clear();
            foundPowerUps.Clear();
            nameTags.Clear();
            ringsOnScreen.Clear();
            foreach (var _ in views)
            {
                foundPowerUps.Add(new FoundPowerUps());
                nameTags.Add(new NameTags());
                ringsOnScreen.Add(new Dictionary<Vehicle, RingOnScreen>());
            }
        }

        /// <summary>What a circle on the ground takes up on the screen.</summary>
        static Rect AreaOf(Vector3 middle, float radius, Vector2 screen, Camera view)
        {
            var turned = Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f);
            Vector2 Side(Vector3 way) => OnScreen(screen, view, view.WorldToViewportPoint(middle + turned * way * radius));
            return Rect.MinMaxRect(Side(Vector3.left).x, Side(Vector3.forward).y, Side(Vector3.right).x, Side(Vector3.back).y);
        }

        void AddPlayer(Vehicle vehicle)
        {
            rings.Add(Instantiate(ringPrefab, transform));
            shown.Add((race.PositionOf(vehicle), float.NegativeInfinity));
        }

        void ShowPosition(Label number, int player, bool hasFinished)
        {
            var position = race.PositionOf(players.Vehicles[player]);
            if (position != shown[player].position || hasFinished != number.ClassListContains("finished")) shown[player] = (position, Time.time);
            number.text = hasFinished ? Texts.Get($"position.{position}") : position.ToString();
            number.EnableInClassList("finished", hasFinished);
            for (var i = 0; i < Medals.Length; i++) number.EnableInClassList(Medals[i], hasFinished && position == i + 1);
            number.EnableInClassList("first", position == 1);
            number.EnableInClassList("threatened", race is Race { LastOne: var last } && last == players.Vehicles[player]);
            var share = Mathf.Clamp01((Time.time - shown[player].changedAt) / SecondsToGrow);
            number.style.scale = Vector2.one * Mathf.Lerp(LargestWhenChanged, 1f, share);
        }
    }
}
