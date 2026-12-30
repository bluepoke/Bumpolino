using Bumpolino.Rules;
using Bumpolino.Simulation;

namespace Bumpolino.Networking
{
    /// <summary>The Power-Ups of a Vehicle on their way from the Host.</summary>
    public struct PowerUpSnapshot
    {
        public int Carried;
        public bool IsButtonDown;
        public float SecondsLeftOfTurbo;
        public float SecondsLeftOfShield;
        public float SecondsLeftOfSlipping;
        public float SecondsLeftOfGiant;
        public float SecondsLeftOfSpring;
        public float SecondsLeftOfPunch;
        public float PunchAside;
        public float PunchAhead;
        public float SecondsLeftOfMagnet;
        public float SecondsLeftOfBees;
        public float BeesFromX;
        public float BeesFromY;
        public float BeesFromZ;
        public float SecondsLeftOfHorn;
        public float SecondsLeftOfScare;

        public static PowerUpSnapshot Of(PowerUps powerUps) => new PowerUpSnapshot
        {
            Carried = (int)powerUps.State.Carried,
            IsButtonDown = powerUps.State.IsButtonDown,
            SecondsLeftOfTurbo = powerUps.State.SecondsLeftOfTurbo,
            SecondsLeftOfShield = powerUps.State.SecondsLeftOfShield,
            SecondsLeftOfSlipping = powerUps.State.SecondsLeftOfSlipping,
            SecondsLeftOfGiant = powerUps.State.SecondsLeftOfGiant,
            SecondsLeftOfSpring = powerUps.State.SecondsLeftOfSpring,
            SecondsLeftOfPunch = powerUps.State.SecondsLeftOfPunch,
            PunchAside = powerUps.State.PunchAside,
            PunchAhead = powerUps.State.PunchAhead,
            SecondsLeftOfMagnet = powerUps.State.SecondsLeftOfMagnet,
            SecondsLeftOfBees = powerUps.State.SecondsLeftOfBees,
            BeesFromX = powerUps.State.BeesFromX,
            BeesFromY = powerUps.State.BeesFromY,
            BeesFromZ = powerUps.State.BeesFromZ,
            SecondsLeftOfHorn = powerUps.State.SecondsLeftOfHorn,
            SecondsLeftOfScare = powerUps.State.SecondsLeftOfScare
        };

        public void HandTo(PowerUps powerUps) => powerUps.Accept(new PowerUpState
        {
            Carried = (PowerUp)Carried,
            IsButtonDown = IsButtonDown,
            SecondsLeftOfTurbo = SecondsLeftOfTurbo,
            SecondsLeftOfShield = SecondsLeftOfShield,
            SecondsLeftOfSlipping = SecondsLeftOfSlipping,
            SecondsLeftOfGiant = SecondsLeftOfGiant,
            SecondsLeftOfSpring = SecondsLeftOfSpring,
            SecondsLeftOfPunch = SecondsLeftOfPunch,
            PunchAside = PunchAside,
            PunchAhead = PunchAhead,
            SecondsLeftOfMagnet = SecondsLeftOfMagnet,
            SecondsLeftOfBees = SecondsLeftOfBees,
            BeesFromX = BeesFromX,
            BeesFromY = BeesFromY,
            BeesFromZ = BeesFromZ,
            SecondsLeftOfHorn = SecondsLeftOfHorn,
            SecondsLeftOfScare = SecondsLeftOfScare
        });
    }
}
