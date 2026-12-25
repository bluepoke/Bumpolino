using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Floats above the Track with a Power-Up inside. Whoever has room for it takes it by driving through.</summary>
    public sealed class PowerUpCrate : MonoBehaviour
    {
        const float Radius = 1f;

        static readonly Collider[] Found = new Collider[16];

        [SerializeField, Tooltip("Takes its place in a network game")] GameObject networkVersion;

        float secondsUntilBack;
        bool isDecidedByHost;

        public GameObject NetworkVersion => networkVersion;

        /// <summary>Not taken at the moment.</summary>
        public bool IsThere => secondsUntilBack == 0f;

        /// <summary>Takes over what the Host has decided. From then on nobody takes it on this PC alone.</summary>
        public void Accept(bool isThere)
        {
            isDecidedByHost = true;
            secondsUntilBack = isThere ? 0f : 1f;
        }

        void FixedUpdate()
        {
            if (!isDecidedByHost) Step(Time.fixedDeltaTime);
        }

        /// <summary>Lets the time of a step pass and looks who drives through.</summary>
        public void Step(float deltaTime) =>
            secondsUntilBack = PowerUpRules.StepCrate(secondsUntilBack, IsThere && TryGiveAway(), deltaTime);

        bool TryGiveAway()
        {
            var count = Physics.OverlapSphereNonAlloc(transform.position, Radius, Found);
            for (var i = 0; i < count; i++)
                if (Found[i].attachedRigidbody is { } body && body.TryGetComponent<PowerUps>(out var visitor)
                    && visitor.TryCollect(PowerUpRules.Draw(Random.value))) return true;
            return false;
        }
    }
}
