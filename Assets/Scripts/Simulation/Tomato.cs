using System.Collections.Generic;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// A tomato from a Balloon. From the beginning it is where it is going to land, where the ground is slippery for a while afterwards.
    /// All of that depends only on when it was dropped, so that it is the same on all PCs, also when they repeat steps.
    /// </summary>
    public sealed class Tomato : MonoBehaviour
    {
        /// <summary>m around it that are slippery. Far less than of an oil slick.</summary>
        public const float Radius = 1.6f;

        static readonly List<Tomato> AllThere = new List<Tomato>();

        Contest contest;
        float? droppedAt;
        bool isDecidedByHost;

        public static IReadOnlyList<Tomato> All => AllThere;

        /// <summary>Seconds since the green light.</summary>
        public float DroppedAt => droppedAt ?? 0f;

        /// <summary>The number of the Player Marker of whoever has dropped it.</summary>
        public int Thrower { get; private set; }

        public float SecondsSinceDropped => droppedAt is { } then ? Mathf.Max(0f, (float)contest.SecondsSinceGreen - then) : 0f;

        public bool HasLanded => SecondsSinceDropped >= BalloonRules.SecondsOfFall;

        /// <summary>Until it has dried up.</summary>
        public float SecondsLeft => Mathf.Max(0f, BalloonRules.SecondsOfFall + BalloonRules.SecondsOfPatch - SecondsSinceDropped);

        /// <summary>Whether a place on the ground is slippery because of one.</summary>
        public static bool IsAt(Vector3 place)
        {
            foreach (var tomato in AllThere)
                if (Vector3.Distance(tomato.transform.position, place) < Radius && tomato.HasLanded && tomato.SecondsLeft > 0f) return true;
            return false;
        }

        void Awake() => contest = FindAnyObjectByType<Contest>();

        // The Editor keeps it from one start of the game to the next.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => AllThere.Clear();

        void OnEnable() => AllThere.Add(this);

        void OnDisable() => AllThere.Remove(this);

        /// <param name="now">Seconds since the green light.</param>
        /// <param name="thrower">The number of a Player Marker.</param>
        internal void Drop(float now, int thrower)
        {
            droppedAt = now;
            Thrower = thrower;
        }

        /// <summary>Takes over what the Host knows. From then on only the Host takes it away.</summary>
        public void Accept(float now, int thrower)
        {
            isDecidedByHost = true;
            Drop(now, thrower);
        }

        void FixedUpdate()
        {
            if (!isDecidedByHost && SecondsLeft == 0f) Destroy(gameObject);
        }
    }
}
