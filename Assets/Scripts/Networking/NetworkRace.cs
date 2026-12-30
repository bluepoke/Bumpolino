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

        // Only in Autoball.
        GhostField<AutoballSnapshot> autoballSnapshot;
        Contest race;

        public override void Awake()
        {
            base.Awake();
            race = FindAnyObjectByType<Contest>();
        }

        public override void PredictionPhysicsUpdate(PredictionPhysicsUpdateContext context)
        {
            var autoball = race as Autoball;
            if (IsServer) race.Step(context.TickedDeltaTime);
            else
            {
                // First, because its time goes on together with the clock.
                if (autoball) autoballSnapshot.Value.HandTo(autoball);
                clock.Value.HandTo(race, context.TickedDeltaTime);
            }
            clock.Value = RaceClockSnapshot.Of(race);
            if (autoball) autoballSnapshot.Value = AutoballSnapshot.Of(autoball);
        }
    }
}
