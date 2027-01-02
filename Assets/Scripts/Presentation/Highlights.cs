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
        HighlightRecorder recorder;
        HighlightStage stage;
        Surroundings surroundings;
        HighlightCamera view;
        HighlightSounds sounds;
        readonly Dictionary<Highlight, HighlightFrame[]> moments = new Dictionary<Highlight, HighlightFrame[]>();
        int? shown;
        int? cheeredFor;
        float begin;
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

        /// <summary>Until the contest is faded in again.</summary>
        internal static bool HaveThePicture => AreShown && current.view != null;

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
            var root = GetComponent<UIDocument>().rootVisualElement;
            whole = root.Q("race-display");
            screen = root.Q("highlights");
            curtain = root.Q("highlights-curtain");
            skip = root.Q<Label>("highlights-skip");
        }

        void OnDisable()
        {
            if (isShowing) Finish();
            StopWatching();
            if (current == this) current = null;
        }

        /// <summary>Where a Vehicle is to be seen now, also if that was some time ago.</summary>
        public static RecordedVehicle PlaceOf(Vehicle vehicle) =>
            (AreShown && current.stage != null ? current.stage.PlaceOf(vehicle) : null) ?? HighlightRecorder.VehicleNow(vehicle);

        void Update()
        {
            if (view != null) view.PutBack();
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
            // Not before, because it remembers whatever happens until it is asked.
            if (recorder == null) (watcher, recorder) = (new HighlightWatcher(race), new HighlightRecorder(race));
            now += Time.deltaTime;
            recorder.Record(now);
            foreach (var moment in watcher.Watch(now)) chosen = HighlightRules.Choose(chosen, moment);
            KeepMoments();
            if (race.Clock.Phase != RacePhase.Over || SplitScreen.IsFinishShown || chosen.Any(moment => now < EndOf(moment))) return;
            if (chosen.Count > 0)
            {
                Begin();
                return;
            }
            isDone = true;
            StopWatching();
        }

        /// <summary>From then on nothing is remembered any more.</summary>
        void StopWatching()
        {
            if (recorder == null) return;
            watcher.Close();
            recorder.Close();
            (watcher, recorder) = (null, null);
        }

        /// <summary>Only those that are chosen by now, as soon as they are complete.</summary>
        void KeepMoments()
        {
            foreach (var gone in moments.Keys.Except(chosen).ToArray())
            {
                recorder.Drop(moments[gone]);
                moments.Remove(gone);
            }
            foreach (var moment in chosen)
                if (!moments.ContainsKey(moment) && now >= EndOf(moment)) moments[moment] = recorder.Keep(moment);
        }

        static float EndOf(Highlight moment) => moment.Seconds + HighlightRules.SecondsAfter(moment.Kind);

        void Begin()
        {
            isShowing = true;
            recorder.Stop();
            SplitScreen.Interrupt(true);
            stage = new HighlightStage(recorder);
            surroundings = new Surroundings(race.Venue, recorder.Renderers);
            foreach (var moment in chosen) surroundings.LookAt(new Vector3(moment.Place.x, moment.Place.y, moment.Place.z));
            view = new HighlightCamera(Camera.main, surroundings, race.Venue);
            if (recorder.Loudspeaker) sounds = new HighlightSounds(recorder.Loudspeaker);
            screen.Q<Label>("highlights-heading").text = Texts.Get("highlights.heading");
            whole.AddToClassList("shows-highlights");
            Show(skip, "");
            Show(screen, true);
        }

        void GoOn()
        {
            secondsShown += Time.deltaTime;
            Play();
            if (secondsShown >= SecondsToLetGo) Show(skip, Texts.Get("highlights.skip"));
            if (secondsShown >= HighlightRules.SecondsToShow(chosen.Count) || secondsShown >= SecondsToLetGo && DeviceShare.Connected().Any(share => share.Pressed(MenuButton.Confirm))) Finish();
        }

        /// <summary>The picture for this frame. Between two moments it is dark for an instant.</summary>
        void Play()
        {
            const float Dark = HighlightRules.SecondsBetween;
            var length = HighlightRules.SecondsToShow(chosen.Count);
            var ofEach = (length - Dark) / chosen.Count;
            var number = Mathf.FloorToInt((secondsShown - Dark / 2f) / ofEach);
            var sinceCut = Mathf.Min(Mathf.Repeat(secondsShown - Dark / 2f, ofEach), ofEach - Mathf.Repeat(secondsShown - Dark / 2f, ofEach));
            curtain.style.opacity = 1f - Mathf.Clamp01(sinceCut / (Dark / 2f));
            if (number < 0) return;
            if (number >= chosen.Count)
            {
                Leave();
                return;
            }
            stage.HideThings();
            var moment = chosen[number];
            var frames = moments[moment];
            var passed = (secondsShown - Dark - number * ofEach) * HighlightRules.Speed;
            if (shown != number)
            {
                shown = number;
                begin = view.Prepare(moment, frames);
                recorder.Particles.Begin(frames, begin + passed);
                if (sounds != null) sounds.Begin(begin + passed);
            }
            var seconds = begin + passed;
            if (moment.Kind == HighlightKind.Goal && seconds >= moment.Seconds && cheeredFor != number) CheerAgain(moment, number);
            var camera = Camera.main;
            view.Follow(seconds);
            stage.Show(frames, seconds, camera);
            recorder.Particles.MoveOn(frames, seconds);
            if (sounds != null) sounds.MoveOn(frames, seconds);
        }

        /// <summary>The Spectators are not recorded, but they know when to cheer.</summary>
        void CheerAgain(Highlight goal, int number)
        {
            cheeredFor = number;
            var spectators = FindAnyObjectByType<Spectators>();
            if (spectators && race is Autoball autoball) spectators.CheerAtGoal(autoball.ScoringAt(new Vector3(goal.Place.x, goal.Place.y, goal.Place.z)));
        }

        /// <summary>Everything is as it was before, and the contest is to be seen again.</summary>
        void Leave()
        {
            if (stage != null) stage.Leave();
            if (view != null) view.PutBack();
            if (surroundings != null) surroundings.Close();
            if (sounds != null) sounds.Leave();
            (stage, view, surroundings, sounds) = (null, null, null, null);
            SplitScreen.Interrupt(false);
        }

        void Finish()
        {
            Leave();
            moments.Clear();
            StopWatching();
            isShowing = false;
            isDone = true;
            secondsTaken = race.Clock.SecondsInPhase;
            whole.RemoveFromClassList("shows-highlights");
            Show(screen, false);
        }
    }
}
