using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Leads all PCs through the same Race or Derby. The Host watches it. The others go on from what the Host said last, so that
    /// the light turns green for everybody in the same step.
    /// </summary>
    // Before the Vehicles, for the same reason as the Race itself.
    [DefaultExecutionOrder(-10)]
    public sealed partial class NetworkRace : GhostBehaviour
    {
        GhostField<RaceClockSnapshot> clock;
        Contest race;

        public override void Awake()
        {
            base.Awake();
            race = FindAnyObjectByType<Contest>();
        }

        public override void PredictionPhysicsUpdate(PredictionPhysicsUpdateContext context)
        {
            if (IsServer) race.Step(context.TickedDeltaTime);
            else clock.Value.HandTo(race, context.TickedDeltaTime);
            clock.Value = RaceClockSnapshot.Of(race);
        }
    }
}
