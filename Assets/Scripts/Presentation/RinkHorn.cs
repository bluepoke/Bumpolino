using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the horn of the bumper car rink sound when the Derby starts and when it ends.</summary>
    public sealed class RinkHorn : MonoBehaviour
    {
        [SerializeField] Contest race;

        Loudspeaker loudspeaker;
        RacePhase phase;

        void Awake() => loudspeaker = FindAnyObjectByType<Loudspeaker>();

        void Start() => phase = race.Clock.Phase;

        void LateUpdate()
        {
            var now = race.Clock.Phase;
            if (now == phase) return;
            phase = now;
            if (loudspeaker && now is RacePhase.Underway or RacePhase.Over) loudspeaker.Play(Sound.FunfairHorn);
        }
    }
}
