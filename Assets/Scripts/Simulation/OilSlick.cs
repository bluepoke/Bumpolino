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

        static readonly List<OilSlick> All = new List<OilSlick>();

        float age;

        /// <summary>In a network game the Host lets it dry up for everybody.</summary>
        public bool IsDecidedByHost { get; set; }

        public float SecondsLeft => Mathf.Max(0f, PowerUpRules.SecondsOfOilSlick - age);

        /// <summary>Whether a place on the ground is covered by one.</summary>
        public static bool IsAt(Vector3 place)
        {
            foreach (var slick in All)
                if (Vector3.Distance(slick.transform.position, place) < Radius) return true;
            return false;
        }

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => All.Clear();

        void OnEnable() => All.Add(this);

        void OnDisable() => All.Remove(this);

        void FixedUpdate() => Step(Time.fixedDeltaTime);

        /// <summary>Lets the time of a step pass.</summary>
        public void Step(float deltaTime)
        {
            age += deltaTime;
            if (SecondsLeft == 0f && !IsDecidedByHost) Destroy(gameObject);
        }
    }
}
