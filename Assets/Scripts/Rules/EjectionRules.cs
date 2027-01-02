using System;

namespace Bumpolino.Rules
{
    /// <summary>Decides which impacts are Crashes and leads through the Ejection. Repeatable like the other race rules.</summary>
    public static class EjectionRules
    {
        /// <summary>Until the Driver hits the ground for the first time.</summary>
        public const float SecondsInAir = 0.8f;

        /// <summary>With tumbling and lying still.</summary>
        public const float SecondsOfFlying = 1.8f;
        public const float SecondsToGetUp = 1.3f;
        public const float SecondsToClimbIn = 0.4f;
        public const float SecondsOfProtection = 3f;

        /// <summary>From then on the Driver climbs in, wherever the Vehicle is. Leaves some room to the 5 seconds that it may take.</summary>
        const float LatestToClimbIn = 4.5f;

        /// <summary>m/s. A concrete block is that hard at about half the top speed, another Vehicle only when both drive towards each other or it is much heavier.</summary>
        public const float WeakestCrash = 14f;

        /// <summary>m/s. Of the hardest Crash that still looks and feels different from others.</summary>
        const float HardestJolt = 32f;

        /// <summary>m/s</summary>
        const float RunningSpeed = 7f;

        /// <summary>Whether an impact ejects a Driver who sits in the Vehicle and is not protected.</summary>
        public static bool IsCrash(EjectionState state, Impact impact) => state.Phase == EjectionPhase.Seated && impact.Jolt >= WeakestCrash;

        /// <summary>What a Crash leads to.</summary>
        public static EjectionState Begin(Impact impact) => new EjectionState { Phase = EjectionPhase.Flying, Jolt = impact.Jolt };

        /// <summary>How violent a Crash is to look at and to feel, from 0 for the weakest to 1.</summary>
        /// <param name="jolt">m/s by which it changed the speed of the Vehicle.</param>
        public static float ViolenceOf(float jolt) => Math.Clamp((jolt - WeakestCrash) / (HardestJolt - WeakestCrash), 0f, 1f);

        /// <summary>Lets the Driver sit in the Vehicle at once if they are out, as after a Reset.</summary>
        public static EjectionState CutShort(EjectionState state) =>
            state.IsDriverOut ? new EjectionState { Phase = EjectionPhase.Protected } : state;

        /// <param name="hasReachedVehicle">Whether the Driver stands next to the Vehicle.</param>
        /// <param name="seconds">How long the step takes.</param>
        public static EjectionState Step(EjectionState state, bool hasReachedVehicle, float seconds)
        {
            if (state.Phase == EjectionPhase.Seated) return state;

            state.SecondsInPhase += seconds;
            state.SecondsSinceCrash += seconds;
            return state.Phase switch
            {
                EjectionPhase.Flying when state.SecondsInPhase >= SecondsOfFlying => GoOnTo(EjectionPhase.GettingUp),
                EjectionPhase.GettingUp when state.SecondsInPhase >= SecondsToGetUp => GoOnTo(EjectionPhase.RunningBack),
                EjectionPhase.RunningBack when hasReachedVehicle || state.SecondsSinceCrash >= LatestToClimbIn => GoOnTo(EjectionPhase.ClimbingIn),
                EjectionPhase.ClimbingIn when state.SecondsInPhase >= SecondsToClimbIn => GoOnTo(EjectionPhase.Protected),
                EjectionPhase.Protected when state.SecondsInPhase >= SecondsOfProtection => default,
                _ => state
            };

            EjectionState GoOnTo(EjectionPhase phase) => new EjectionState { Phase = phase, SecondsSinceCrash = state.SecondsSinceCrash, Jolt = state.Jolt };
        }

        /// <summary>How fast the Driver runs, in m/s. Hurries if the Vehicle is far away, to be there in time.</summary>
        /// <param name="metres">To the Vehicle.</param>
        public static float SpeedToRun(EjectionState state, float metres)
        {
            const float Moment = 0.1f;
            return Math.Max(RunningSpeed, metres / Math.Max(Moment, LatestToClimbIn - Moment - state.SecondsSinceCrash));
        }
    }
}
