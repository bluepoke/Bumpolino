using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Floats above the Track or the Arena with a Power-Up inside. Whoever has room for it takes it by driving through. A short
    /// time later it is back somewhere else. Without a Track or an Arena it stays where it is.
    /// </summary>
    public sealed class PowerUpCrate : MonoBehaviour
    {
        const float Radius = 1f;
        const float HeightAboveGround = 1.1f;
        const float RoomToEdge = 1.8f;

        // m around it without any Vehicle, Obstacle or other crate, so that nobody gets it by chance and it can be reached.
        const float RoomAround = 5f;
        const int MostAttempts = 50;

        // Leaves enough time for it to burst before, and for the other PCs to know the new place before it is there.
        const float SecondsBeforeToMove = 2f;

        static readonly List<PowerUpCrate> AllThere = new List<PowerUpCrate>();
        static readonly Collider[] Found = new Collider[16];

        [SerializeField, Tooltip("Takes its place in a network game")] GameObject networkVersion;

        Venue venue;
        Contest contest;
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
            venue = FindAnyObjectByType<Venue>();
            contest = FindAnyObjectByType<Contest>();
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
            if (!venue) return;

            for (var attempt = 0; attempt < MostAttempts; attempt++)
            {
                if (venue.RandomPlace(RoomToEdge) is not { } place) continue;
                transform.SetPositionAndRotation(place.position + place.rotation * Vector3.up * HeightAboveGround, place.rotation);
                if (IsFree(transform.position)) return;
            }
        }

        bool IsFree(Vector3 place)
        {
            foreach (var other in AllThere)
                if (other != this && Vector3.Distance(other.transform.position, place) < RoomAround) return false;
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
                    && visitor.TryCollect(PowerUpRules.Draw(Random.value, HowFarBack(visitor.GetComponent<Vehicle>()), contest ? contest.LeftOutPowerUps : null))) return true;
            return false;
        }

        /// <returns>From 0 for the first one to 1 for the last one. In the middle if there is neither a Race nor a Derby.</returns>
        float HowFarBack(Vehicle visitor)
        {
            var vehicles = contest ? contest.StillIn.Count() : 0;
            return vehicles < 2 ? 0.5f : Mathf.Clamp01((contest.PositionOf(visitor) - 1f) / (vehicles - 1f));
        }
    }
}
