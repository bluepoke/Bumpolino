using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// The Power-Up that a Vehicle carries and those that have an effect on it. The state is all there is to know,
    /// so that a step can be repeated from an earlier one (see ADR 0001).
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(Ejection))]
    public sealed class PowerUps : MonoBehaviour
    {
        // m behind the middle of the Vehicle, clear of its own wheels.
        const float BehindVehicle = 4.6f;

        [SerializeField, Tooltip("Dropped behind the Vehicle")] OilSlick oilSlick;

        Rigidbody body;
        Ejection ejection;
        bool isDecidedByHost;

        public PowerUpState State { get; private set; }

        /// <summary>False for whoever does not know how to use them.</summary>
        public bool CanCollect { get; set; } = true;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            ejection = GetComponent<Ejection>();
        }

        /// <summary>Takes over what the Host knows. From then on this PC drops no oil slicks itself.</summary>
        public void Accept(PowerUpState state)
        {
            isDecidedByHost = true;
            State = state;
        }

        /// <summary>Takes a Power-Up out of a crate.</summary>
        /// <returns>False if there is no room for it or nobody to take it.</returns>
        public bool TryCollect(PowerUp found)
        {
            if (!CanCollect || ejection.State.IsDriverOut || !PowerUpRules.HasRoom(State)) return false;
            State = PowerUpRules.Collect(State, found);
            return true;
        }

        /// <summary>The Vehicle has driven into an oil slick.</summary>
        public void Slip() => State = PowerUpRules.Slip(State);

        /// <summary>The Vehicle was placed on the Track again.</summary>
        public void CalmDown() => State = PowerUpRules.AfterReset(State);

        /// <summary>Lets the time of a step pass.</summary>
        /// <param name="isButtonDown">Whether the Player holds the button for the Power-Up.</param>
        /// <param name="canUse">Whether the Driver is there and may drive.</param>
        public void Step(bool isButtonDown, bool canUse, float deltaTime)
        {
            PowerUp used;
            (State, used) = PowerUpRules.Step(State, isButtonDown, canUse, deltaTime);
            if (used == PowerUp.OilSlick && !isDecidedByHost) DropOilSlick();
        }

        void DropOilSlick()
        {
            var forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up).normalized;
            if (Ground.At(body.position - forward * BehindVehicle) is not { } ground) return;
            Instantiate(oilSlick, ground.point, Quaternion.FromToRotation(Vector3.up, ground.normal));
        }
    }
}
