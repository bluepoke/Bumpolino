using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>How far an Ejection has got, on its way from the Host.</summary>
    public struct EjectionSnapshot
    {
        public int Phase;
        public float SecondsInPhase;
        public float SecondsSinceCrash;
        public float Jolt;
        public Vector3 DriverPlace;
        public float DriverFacing;

        public static EjectionSnapshot Of(Ejection ejection) => new EjectionSnapshot
        {
            Phase = (int)ejection.State.Phase,
            SecondsInPhase = ejection.State.SecondsInPhase,
            SecondsSinceCrash = ejection.State.SecondsSinceCrash,
            Jolt = ejection.State.Jolt,
            DriverPlace = ejection.DriverPlace,
            DriverFacing = ejection.DriverFacing
        };

        public void HandTo(Ejection ejection) => ejection.Accept(new EjectionState
        {
            Phase = (EjectionPhase)Phase,
            SecondsInPhase = SecondsInPhase,
            SecondsSinceCrash = SecondsSinceCrash,
            Jolt = Jolt
        }, DriverPlace, DriverFacing);
    }
}
