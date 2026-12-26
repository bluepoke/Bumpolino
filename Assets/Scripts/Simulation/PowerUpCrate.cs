using System.Collections.Generic;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Floats above the Track with a Power-Up inside. Whoever has room for it takes it by driving through. A short time
    /// later it is back somewhere else on the road. Without a Track it stays where it is.
    /// </summary>
    public sealed class PowerUpCrate : MonoBehaviour
    {
        const float Radius = 1f;
        const float HeightAboveRoad = 1.1f;
        const float RoomToEdge = 1.8f;

        // m around it without any Vehicle or Obstacle, so that nobody gets it by chance and it can be reached.
        const float RoomAround = 5f;
        const int MostAttempts = 50;

        // Leaves enough time for it to burst before, and for the other PCs to know the new place before it is there.
        const float SecondsBeforeToMove = 2f;

        static readonly List<PowerUpCrate> AllThere = new List<PowerUpCrate>();
        static readonly Collider[] Found = new Collider[16];

        [SerializeField, Tooltip("Takes its place in a network game")] GameObject networkVersion;

        Track track;
        Race race;
        bool isPlaced;
        float secondsUntilBack;
        bool isDecidedByHost;

        public GameObject NetworkVersion => networkVersion;

        /// <summary>Whether they are taken at the moment or not.</summary>
        internal static IReadOnlyList<PowerUpCrate> All => AllThere;

        /// <summary>Not taken at the moment.</summary>
        public bool IsThere => secondsUntilBack == 0f;

        void Awake()
        {
            track = FindAnyObjectByType<Track>();
            race = FindAnyObjectByType<Race>();
        }

        // The Editor keeps them from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => AllThere.Clear();

        void OnEnable() => AllThere.Add(this);

        void OnDisable() => AllThere.Remove(this);

        /// <summary>Takes over what the Host has decided. From then on nobody takes it on this PC alone.</summary>
        public void Accept(bool isThere)
        {
            isDecidedByHost = true;
            secondsUntilBack = isThere ? 0f : 1f;
        }

        void FixedUpdate()
        {
            if (!isDecidedByHost) Step(Time.fixedDeltaTime);
        }

        /// <summary>Lets the time of a step pass and looks who drives through.</summary>
        public void Step(float deltaTime)
        {
            if (!isPlaced) MoveToAnotherPlace();
            var before = secondsUntilBack;
            secondsUntilBack = PowerUpRules.StepCrate(before, IsThere && TryGiveAway(), deltaTime);
            if (before > SecondsBeforeToMove && secondsUntilBack <= SecondsBeforeToMove) MoveToAnotherPlace();
        }

        void MoveToAnotherPlace()
        {
            isPlaced = true;
            if (!track) return;

            for (var attempt = 0; attempt < MostAttempts; attempt++)
            {
                var room = track.RoadWidth / 2f - RoomToEdge;
                var metres = Random.Range(0f, track.Length);
                var place = track.PoseAt(metres, Random.Range(-room, room));
                transform.SetPositionAndRotation(place.position + place.rotation * Vector3.up * HeightAboveRoad, place.rotation);
                // Fast Vehicles would fly over it on a Jump.
                if (!track.IsFlownOver(track.NearestPoint(transform.position)) && IsFree(transform.position)) return;
            }
        }

        static bool IsFree(Vector3 place)
        {
            var count = Physics.OverlapSphereNonAlloc(place, RoomAround, Found, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (Found[i].attachedRigidbody) return false;
            return true;
        }

        bool TryGiveAway()
        {
            var count = Physics.OverlapSphereNonAlloc(transform.position, Radius, Found);
            for (var i = 0; i < count; i++)
                if (Found[i].attachedRigidbody is { } body && body.TryGetComponent<PowerUps>(out var visitor)
                    && visitor.TryCollect(PowerUpRules.Draw(Random.value, HowFarBack(visitor.GetComponent<Vehicle>())))) return true;
            return false;
        }

        /// <returns>From 0 for the first one to 1 for the last one. In the middle if there is no Race.</returns>
        float HowFarBack(Vehicle visitor)
        {
            if (!race || race.Standings.Count < 2) return 0.5f;
            return Mathf.Clamp01((race.PositionOf(visitor) - 1f) / (race.Standings.Count - 1f));
        }
    }
}
