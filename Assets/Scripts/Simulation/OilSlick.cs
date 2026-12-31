using System.Collections.Generic;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A round patch of oil on the Track that Vehicles slip on. Dries up after a while.</summary>
    public sealed class OilSlick : MonoBehaviour
    {
        /// <summary>m</summary>
        public const float Radius = 2.2f;

        static readonly List<OilSlick> AllThere = new List<OilSlick>();

        bool isDecidedByHost;

        public static IReadOnlyList<OilSlick> All => AllThere;

        /// <summary>Seconds since it was dropped.</summary>
        public float Age { get; private set; }

        public float SecondsLeft => Mathf.Max(0f, PowerUpRules.SecondsOfOilSlick - Age);

        /// <summary>Whether a place on the ground is covered by one.</summary>
        public static bool IsAt(Vector3 place)
        {
            foreach (var slick in AllThere)
                if (Vector3.Distance(slick.transform.position, place) < Radius) return true;
            return false;
        }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => AllThere.Clear();

        void OnEnable() => AllThere.Add(this);

        void OnDisable() => AllThere.Remove(this);

        /// <summary>Takes over what the Host knows. From then on only the Host lets it dry up.</summary>
        public void Accept(float age)
        {
            isDecidedByHost = true;
            Age = age;
        }

        void FixedUpdate()
        {
            if (!isDecidedByHost) Step(Time.fixedDeltaTime);
        }

        /// <summary>Lets the time of a step pass.</summary>
        public void Step(float deltaTime)
        {
            Age += deltaTime;
            if (SecondsLeft == 0f) Destroy(gameObject);
        }
    }
}
