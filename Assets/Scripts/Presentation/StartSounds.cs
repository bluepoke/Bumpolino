using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the traffic lights of the start be heard.</summary>
    [RequireComponent(typeof(Loudspeaker))]
    public sealed class StartSounds : MonoBehaviour
    {
        [SerializeField] Contest race;

        Loudspeaker loudspeaker;
        int redLights;

        void Awake() => loudspeaker = GetComponent<Loudspeaker>();

        void LateUpdate()
        {
            var now = race.Clock;
            if (now.RedLights > redLights) loudspeaker.Play(Sound.RedLight);
            if (redLights > 0 && now.Phase == RacePhase.Underway) loudspeaker.Play(Sound.GreenLight);
            redLights = now.RedLights;
        }
    }
}
