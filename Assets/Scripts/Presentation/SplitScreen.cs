using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Gives each of two Players on this PC a Half of the screen with a camera of their own, if that is what was chosen in
    /// the menu. Otherwise there is a single view on the whole screen.
    /// </summary>
    // Before everything that asks what is shown where.
    [DefaultExecutionOrder(-50)]
    public sealed class SplitScreen : MonoBehaviour
    {
        /// <summary>With any other number of Players the screen is never split.</summary>
        public const int Halves = 2;

        // The first of two each, as they are named in the Tag Manager.
        const int LayersOfHalves = 26;
        const int LayersOfPuddles = 28;

        // Built into Unity as "Water".
        const int UsualLayerOfPuddles = 4;

        /// <summary>The layers of the Puddles in all views, as a mask.</summary>
        public const int AllPuddles = 1 << UsualLayerOfPuddles | 1 << LayersOfPuddles | 1 << LayersOfPuddles + 1;

        static readonly PlayerView[] Whole = { new PlayerView(null, null, 0, UsualLayerOfPuddles) };

        static SplitScreen current;

        [SerializeField] LocalPlayers players;
        [SerializeField, Tooltip("On the camera for the whole screen, which shows the left half when it is split")] SharedZoom zoom;

        PlayerView[] halves;
        SharedZoom rightZoom;
        GameOptions options;
        int everything;
        bool isUnited;
        bool isInterrupted;

        /// <summary>One, or the left and the right Half. Always the same list as long as nothing changes.</summary>
        public static IReadOnlyList<PlayerView> Views => current && current.halves != null ? current.halves : Whole;

        /// <summary>Whether any of the views shows from the front how somebody wins.</summary>
        public static bool IsFinishShown => Views.Any(view => view.Camera && view.Camera.TryGetComponent<FinishView>(out var finish) && finish.IsShowing);

        /// <summary>Whether it is time for the results: the Race is over, and nobody sees the finish or the Highlights any more.</summary>
        public static bool AreResultsDue(Contest race) => race.Clock.Phase == RacePhase.Over && !IsFinishShown && !Highlights.AreAwaited;

        /// <summary>For how long the results could have been seen by now, on the clock of the Race. Means nothing before they are due.</summary>
        public static float SecondsOfResults(Contest race) => race.Clock.SecondsInPhase - Highlights.SecondsTaken;

        /// <summary>Where a Player on this PC looks.</summary>
        public static PlayerView ViewOf(Vehicle own) => Views.FirstOrDefault(view => view.Owner == own) ?? Views[0];

        /// <summary>Gives the whole screen to the main camera for the rest of the Race.</summary>
        public static void Unite()
        {
            if (!current) return;
            current.isUnited = true;
            current.ShowWhole();
        }

        /// <summary>Gives the whole screen to the main camera for some time, and then back to the Halves if there were any.</summary>
        public static void Interrupt(bool isInterrupted)
        {
            if (!current) return;
            current.isInterrupted = isInterrupted;
            if (isInterrupted) current.ShowWhole();
        }

        void Awake()
        {
            // Not those of the Race, which are the ones of the Host in a network game.
            options = GameOptions.Load();
            everything = zoom.GetComponent<Camera>().cullingMask;
        }

        void OnEnable() => current = this;

        void OnDisable()
        {
            if (current == this) current = null;
        }

        void Update()
        {
            var isSplit = halves != null;
            var isWanted = options.HasSplitScreen && !isUnited && !isInterrupted && players.Vehicles.Count == Halves && !IsAnyoneMissing;
            if (isSplit == isWanted) return;
            if (isSplit) ShowWhole();
            else Split();
        }

        /// <summary>In a network game the Vehicles arrive one after the other.</summary>
        bool IsAnyoneMissing => RaceSetup.Current is { IsShared: true } setup && players.Vehicles.Count < setup.Players.Count;

        void Split()
        {
            if (!rightZoom) rightZoom = MakeRightCamera();
            rightZoom.gameObject.SetActive(true);
            var leftPlayer = options.AreHalvesSwapped ? 1 : 0;
            halves = new[] { Give(zoom, 0, players.Vehicles[leftPlayer]), Give(rightZoom, 1, players.Vehicles[1 - leftPlayer]) };
        }

        PlayerView Give(SharedZoom half, int number, Vehicle owner)
        {
            half.Only = owner;
            var view = half.GetComponent<Camera>();
            view.rect = new Rect(number / (float)Halves, 0f, 1f / Halves, 1f);
            var other = 1 - number;
            view.cullingMask = everything & ~(1 << LayersOfHalves + other | 1 << LayersOfPuddles + other);
            return new PlayerView(view, owner, LayersOfHalves + number, LayersOfPuddles + number);
        }

        void ShowWhole()
        {
            if (halves == null) return;
            halves = null;
            rightZoom.gameObject.SetActive(false);
            zoom.Only = null;
            var view = zoom.GetComponent<Camera>();
            view.rect = new Rect(0f, 0f, 1f, 1f);
            view.cullingMask = everything;
        }

        SharedZoom MakeRightCamera()
        {
            var made = Instantiate(zoom);
            made.name = "Right Camera";
            made.tag = "Untagged";
            // Everything is heard once.
            if (made.TryGetComponent<AudioListener>(out var listener))
            {
                listener.enabled = false;
                Destroy(listener);
            }
            return made;
        }
    }
}
