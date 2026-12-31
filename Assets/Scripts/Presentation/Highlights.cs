using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the best moments of a contest once more in slow motion, after its end and before the results. Each PC shows what it has
    /// recorded itself. Anyone on this PC can skip them, and no other PC notices. The contest goes on beneath all the time.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    // After everything that moves or shows something, and before whatever draws it once more or puts something beside it.
    [DefaultExecutionOrder(95)]
    public sealed class Highlights : MonoBehaviour
    {
        // Whoever presses something at that moment means something else.
        const float SecondsToLetGo = 1f;

        static Highlights current;

        [SerializeField] Contest race;
        [SerializeField] LocalPlayers players;

        VisualElement whole;
        VisualElement screen;
        VisualElement curtain;
        Label skip;
        HighlightWatcher watcher;
        IReadOnlyList<Highlight> chosen = new Highlight[0];
        bool isWanted;
        bool isShowing;
        bool isDone;

        // Since this scene has begun, without the time in which the contest was paused.
        float now;
        float secondsShown;
        float secondsTaken;

        /// <summary>Whether they are on the screen.</summary>
        public static bool AreShown => current && current.isShowing;

        /// <summary>Whether the results have to wait for them.</summary>
        public static bool AreAwaited => current && current.IsWanted && !current.isDone;

        /// <summary>For how long they have kept the results back.</summary>
        public static float SecondsTaken => current ? current.secondsTaken : 0f;

        /// <summary>Nobody watches on the Server or behind the title.</summary>
        bool IsWanted => isWanted && players.Vehicles.Count > 0;

        void Awake() =>
            // The option is that of this PC, not that of the Leader in a network game.
            isWanted = GameOptions.Load().HasHighlights && RaceSetup.Current is not { IsForShow: true } && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        void OnEnable()
        {
            current = this;
            watcher = new HighlightWatcher(race);
            var root = GetComponent<UIDocument>().rootVisualElement;
            whole = root.Q("race-display");
            screen = root.Q("highlights");
            curtain = root.Q("highlights-curtain");
            skip = root.Q<Label>("highlights-skip");
        }

        void OnDisable()
        {
            if (isShowing) Finish();
            watcher.Close();
            if (current == this) current = null;
        }

        void LateUpdate()
        {
            // Everything stands still while the contest is paused.
            if (isDone || !IsWanted || Time.deltaTime == 0f) return;
            if (isShowing) GoOn();
            else if (race.Clock.Phase != RacePhase.Gathering) Watch();
        }

        void Watch()
        {
            now += Time.deltaTime;
            foreach (var moment in watcher.Watch(now)) chosen = HighlightRules.Choose(chosen, moment);
            if (race.Clock.Phase != RacePhase.Over || SplitScreen.IsFinishShown || chosen.Any(moment => now < EndOf(moment))) return;
            if (chosen.Count == 0) isDone = true;
            else Begin();
        }

        static float EndOf(Highlight moment) => moment.Seconds + HighlightRules.SecondsAfter(moment.Kind);

        void Begin()
        {
            isShowing = true;
            screen.Q<Label>("highlights-heading").text = Texts.Get("highlights.heading");
            whole.AddToClassList("shows-highlights");
            Show(skip, "");
            Show(screen, true);
        }

        void GoOn()
        {
            secondsShown += Time.deltaTime;
            if (secondsShown >= SecondsToLetGo) Show(skip, Texts.Get("highlights.skip"));
            if (secondsShown >= HighlightRules.SecondsToShow(chosen.Count) || secondsShown >= SecondsToLetGo && DeviceShare.Connected().Any(share => share.Pressed(MenuButton.Confirm))) Finish();
        }

        void Finish()
        {
            isShowing = false;
            isDone = true;
            secondsTaken = race.Clock.SecondsInPhase;
            whole.RemoveFromClassList("shows-highlights");
            Show(screen, false);
        }
    }
}
