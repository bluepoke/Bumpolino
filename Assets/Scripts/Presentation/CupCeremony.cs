using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Celebrates the winner of a Cup. Some time after its last Race the first three stand on a podium, and the
    /// camera goes there. On a Track it is on the start and finish straight, and in an Arena wherever it was put.
    /// </summary>
    // After everything else that moves the camera, and before whatever is put on the screen beside a Vehicle.
    [DefaultExecutionOrder(60)]
    public sealed class CupCeremony : MonoBehaviour
    {
        // Enough to read the results of the last Race.
        const float SecondsUntilBeginning = 6f;

        // Far enough for the finish line to be seen behind it.
        const float MetresPastLine = 9f;
        // m of road on both sides of its middle that it stands on.
        const int HalfOfPodium = 4;

        const float RideHeight = 0.75f;
        const float TurnedTowardsCamera = 155f;
        const float SwayAngle = 12f;
        const float SwaysPerSecond = 0.2f;
        const float HopHeight = 0.5f;
        const float HopsPerSecond = 1.1f;
        const float TrophyTurnsPerSecond = 0.25f;
        const float CameraSwayAngle = 7f;
        const float CameraSwaysPerSecond = 0.05f;
        const float SecondsBetweenBursts = 0.9f;

        [SerializeField] Contest race;
        [SerializeField] FinishConfetti confetti;
        [SerializeField] Vehicle vehiclePrefab;
        [SerializeField, Tooltip("Hidden until then")] GameObject podium;
        [SerializeField, Tooltip("From the first to the third")] Transform[] steps;
        [SerializeField] Transform trophy;
        [SerializeField] Transform cameraPlace;

        readonly List<Vehicle> vehicles = new List<Vehicle>();
        float seconds;
        float nextBurst;

        // Settled at the start, because the next Race is set up while this one is still shown.
        bool isLastRace;

        /// <summary>Whether it still has to begin after the Race.</summary>
        public bool IsAwaited => isLastRace && !IsShowing;

        public bool IsShowing { get; private set; }

        /// <summary>The Vehicle that has won the Cup. Only while this is showing.</summary>
        public Vehicle Winner { get; private set; }

        void Awake()
        {
            isLastRace = RaceSetup.Current is { Stage: { IsLastRace: true } };
            podium.SetActive(false);
        }

        void LateUpdate()
        {
            if (!IsShowing && !(isLastRace && IsTimeToBegin)) return;
            if (!IsShowing) Begin();
            seconds += Time.deltaTime;
            Move();
        }

        bool IsTimeToBegin => SplitScreen.AreResultsDue(race) && race.Clock.SecondsInPhase >= SecondsUntilBeginning;

        void Begin()
        {
            IsShowing = true;
            SplitScreen.Unite();
            ClearTrack();
            // Whoever still drives must not be noticed.
            if (Camera.main.TryGetComponent<CameraShake>(out var shake)) shake.enabled = false;
            if (race is Race { Track: var track }) PlaceOnStraight(track);
            podium.SetActive(true);
            var standings = race.CupStandings;
            Winner = standings[0].vehicle;
            for (var i = 0; i < steps.Length && i < standings.Count; i++) vehicles.Add(PutUp(standings[i].vehicle, steps[i]));
        }

        /// <summary>Hides whatever could stand in front of the podium or drive through it, with its lights and all that it throws up.</summary>
        void ClearTrack()
        {
            var inTheWay = race.Standings.Cast<Component>()
                .Concat(FindObjectsByType<Obstacle>())
                .Concat(FindObjectsByType<PowerUpCrate>())
                .Concat(FindObjectsByType<ExhaustFumes>())
                .Concat(FindObjectsByType<WheelDust>())
                .Concat(FindObjectsByType<Sparks>())
                .ToArray();
            foreach (var shown in inTheWay.SelectMany(thing => thing.GetComponentsInChildren<Renderer>(true))) shown.forceRenderingOff = true;
            foreach (var shining in inTheWay.SelectMany(thing => thing.GetComponentsInChildren<Light>(true))) shining.enabled = false;
        }

        /// <summary>Its front looks along the road, so that the finish line is behind it.</summary>
        void PlaceOnStraight(Track track)
        {
            var line = track.PointOf(0);
            var middle = track.PoseAt(line + MetresPastLine, 0f);
            // Level, and not sunk into a slope anywhere.
            var place = middle.position;
            for (var metres = -HalfOfPodium; metres <= HalfOfPodium; metres++)
                place.y = Mathf.Max(place.y, track.PoseAt(line + MetresPastLine + metres, 0f).position.y);
            podium.transform.SetPositionAndRotation(place, Quaternion.LookRotation(-Vector3.ProjectOnPlane(middle.forward, Vector3.up)));
        }

        /// <summary>One that looks the same, because the Vehicle itself may still be driving.</summary>
        Vehicle PutUp(Vehicle original, Transform step)
        {
            var vehicle = Instantiate(vehiclePrefab, step);
            vehicle.Model = original.Model;
            vehicle.GetComponent<MarkerBearer>().Wear(race.MarkerOf(original));
            vehicle.GetComponent<PlayerControls>().enabled = false;
            // It asks where the wheels touch the ground, which only a Vehicle that drives knows.
            vehicle.GetComponent<WheelVisuals>().enabled = false;
            var body = vehicle.GetComponent<Rigidbody>();
            body.isKinematic = true;
            // Only there to be looked at.
            body.detectCollisions = false;
            body.interpolation = RigidbodyInterpolation.None;
            return vehicle;
        }

        void Move()
        {
            for (var i = 0; i < vehicles.Count; i++)
            {
                var hop = i == 0 ? HopHeight * Mathf.Abs(Mathf.Sin(seconds * HopsPerSecond * Mathf.PI)) : 0f;
                var turn = TurnedTowardsCamera + Sway(SwaysPerSecond, SwayAngle, i);
                vehicles[i].transform.SetLocalPositionAndRotation(Vector3.up * (RideHeight + hop), Quaternion.Euler(0f, turn, 0f));
            }
            trophy.localRotation = Quaternion.Euler(0f, seconds * TrophyTurnsPerSecond * 360f, 0f);

            var view = Camera.main.transform;
            var middle = podium.transform.position;
            var distance = CameraFrame.TimesFurther(Camera.main);
            var around = Quaternion.Euler(0f, Sway(CameraSwaysPerSecond, CameraSwayAngle), 0f);
            view.SetPositionAndRotation(middle + around * (cameraPlace.position - middle) * distance, around * cameraPlace.rotation);

            if (seconds < nextBurst) return;
            nextBurst = seconds + SecondsBetweenBursts;
            var colour = Winner.GetComponent<MarkerBearer>().Marker.Colour;
            foreach (var i in new[] { 1, 2 }) confetti.Celebrate(steps[i].position + Vector3.up, colour);
        }

        float Sway(float perSecond, float angle, float ahead = 0f) => Mathf.Sin(seconds * perSecond * 2f * Mathf.PI + ahead) * angle;
    }
}
