using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets bees fly to the Vehicle from whoever has sent them, buzz around the head of the Driver and fly away again.</summary>
    [RequireComponent(typeof(PowerUps), typeof(Vehicle))]
    public sealed class BeeSwarmLook : MonoBehaviour
    {
        const int Bees = 16;

        // m
        const float WidthInFlight = 1.1f;
        const float Nearest = 0.8f;
        const float Farthest = 1.9f;
        const float AboveDriver = 0.7f;
        const float HighestArc = 7f;
        const float ShareOfArc = 0.25f;

        const float TurnsPerSecond = 0.9f;
        const float SecondsToLeave = 0.9f;
        const float SpeedOfLeaving = 11f;
        const float DegreesPerSecond = 900f;

        [SerializeField, Tooltip("Faces forwards. Copied for each of them")] Transform bee;
        [SerializeField, Tooltip("What they buzz around")] Transform driver;

        Transform[] bees;
        PowerUps powerUps;
        Vehicle vehicle;
        float secondsLeftToLeave;

        void Awake()
        {
            powerUps = GetComponent<PowerUps>();
            vehicle = GetComponent<Vehicle>();
            bee.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var state = powerUps.State;
            var areThere = state.AreBeesComing || state.HasBees;
            secondsLeftToLeave = areThere ? SecondsToLeave : Mathf.Max(0f, secondsLeftToLeave - Time.deltaTime);
            if (bees == null && !areThere) return;
            bees ??= Create();
            for (var i = 0; i < Bees; i++)
            {
                var isNew = !bees[i].gameObject.activeSelf;
                bees[i].gameObject.SetActive(secondsLeftToLeave > 0f);
                if (secondsLeftToLeave > 0f) Move(bees[i], i, state, areThere, isNew);
            }
        }

        void Move(Transform shown, int number, PowerUpState state, bool areThere, bool isNew)
        {
            var before = shown.position;
            var place = areThere ? PlaceOf(number, state) : before + LeavingWay(number) * (SpeedOfLeaving * Time.deltaTime);
            var way = place - before;
            // Never far from where it is headed, although it goes along with the Vehicle.
            if (isNew) shown.rotation = transform.rotation;
            else if (way.sqrMagnitude > 0.0001f) shown.rotation = Quaternion.RotateTowards(shown.rotation, Quaternion.LookRotation(way), DegreesPerSecond * Time.deltaTime);
            shown.position = place;
            shown.localScale = bee.localScale * Mathf.Clamp01(3f * secondsLeftToLeave / SecondsToLeave);
        }

        Vector3 PlaceOf(int number, PowerUpState state)
        {
            var goal = driver.position + Vector3.up * (AboveDriver * vehicle.Size);
            var around = Around(number);
            if (state.HasBees) return goal + around * (Mathf.Lerp(Nearest, Farthest, Chance(number, 3)) * vehicle.Size);

            var share = Mathf.Clamp01(1f - (state.SecondsLeftOfBees - PowerUpRules.SecondsOfBees) / PowerUpRules.SecondsOfBeeFlight);
            // Some are faster than others, but all get there in time.
            share = Mathf.Pow(share, Mathf.Lerp(0.9f, 1.5f, Chance(number, 4)));
            var from = new Vector3(state.BeesFromX, state.BeesFromY, state.BeesFromZ) + Vector3.up * AboveDriver;
            var height = Mathf.Min(HighestArc, Vector3.Distance(from, goal) * ShareOfArc) * 4f * share * (1f - share);
            return Vector3.Lerp(from, goal, share) + Vector3.up * height + around * WidthInFlight;
        }

        /// <summary>Which way from the middle of the swarm a bee is at the moment.</summary>
        static Vector3 Around(int number)
        {
            var turns = Time.time * TurnsPerSecond * Mathf.Lerp(0.7f, 1.3f, Chance(number, 1)) + Chance(number, 2);
            var angle = turns * 2f * Mathf.PI * (number % 2 == 0 ? 1f : -1f);
            var height = Mathf.Sin(turns * 2f * Mathf.PI * 1.7f + number);
            return new Vector3(Mathf.Cos(angle), 0.45f * height, Mathf.Sin(angle));
        }

        static Vector3 LeavingWay(int number)
        {
            var angle = number * 2f * Mathf.PI / Bees;
            return new Vector3(Mathf.Cos(angle), 0.6f + 0.6f * Chance(number, 5), Mathf.Sin(angle)).normalized;
        }

        /// <returns>From 0 to 1, always the same for the same bee.</returns>
        static float Chance(int number, int of) => Mathf.Repeat(Mathf.Sin(number * 12.9898f + of * 78.233f) * 43758.5453f, 1f);

        Transform[] Create()
        {
            var created = new Transform[Bees];
            for (var i = 0; i < Bees; i++) created[i] = Instantiate(bee, transform);
            return created;
        }
    }
}
