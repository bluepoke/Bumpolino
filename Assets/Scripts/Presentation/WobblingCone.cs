using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the huge ice cream cone on the roof of the ice cream van wobble: it lags behind whenever the Vehicle changes its
    /// speed, the ice more than the cone, and is squashed when it lands. The eyes in the ice roll, each as it likes. Only for the eye.
    /// </summary>
    public sealed class WobblingCone : MonoBehaviour
    {
        const float SecondsPerStep = 1f / 120f;
        const float LongestFrame = 0.1f;

        // m/s that count at once, however hard the Vehicle hits something or is put somewhere else.
        const float HardestJolt = 7f;

        // Degrees
        const float MostLean = 22f;
        const float MostLeanOfIce = 16f;
        const float MostRoll = 38f;

        const float MostStretch = 0.2f;

        // Degrees per second, when it has just been put on the roof.
        const float FirstPush = 170f;

        [SerializeField, Tooltip("Bends where it sits in the cone")] Transform ice;
        [SerializeField, Tooltip("Turn around the middle of their eyes")] Transform[] pupils;

        readonly Spring lean = new Spring(swingsPerSecond: 1.7f, damping: 0.16f, push: 6f);
        readonly Spring leanOfIce = new Spring(swingsPerSecond: 2.6f, damping: 0.14f, push: 6.5f);
        readonly Spring stretch = new Spring(swingsPerSecond: 3.2f, damping: 0.18f, push: 0.05f);
        Spring[] rolls;
        Quaternion[] ahead;
        Rigidbody body;
        Vector3 lastVelocity;

        void Awake()
        {
            body = GetComponentInParent<Vehicle>().GetComponent<Rigidbody>();
            rolls = new Spring[pupils.Length];
            ahead = new Quaternion[pupils.Length];
            for (var i = 0; i < pupils.Length; i++)
            {
                rolls[i] = new Spring(swingsPerSecond: 1.5f + 0.7f * i, damping: 0.1f, push: 11f);
                ahead[i] = pupils[i].localRotation;
            }
        }

        void OnEnable()
        {
            lastVelocity = body.linearVelocity;
            lean.Speed = new Vector2(FirstPush, 0.4f * FirstPush);
        }

        void LateUpdate()
        {
            var jolt = Vector3.ClampMagnitude(transform.parent.InverseTransformDirection(body.linearVelocity - lastVelocity), HardestJolt);
            lastVelocity = body.linearVelocity;
            // To the side and lengthwise. It stays behind.
            var lag = new Vector2(-jolt.x, -jolt.z);
            lean.Move(lag);
            leanOfIce.Move(lag);
            stretch.Move(new Vector2(0f, -jolt.y));
            foreach (var roll in rolls) roll.Move(lag + new Vector2(0f, -jolt.y));

            transform.localRotation = Tilt(lean.Within(MostLean));
            ice.localRotation = Tilt(leanOfIce.Within(MostLeanOfIce));
            var height = 1f + stretch.Within(MostStretch).y;
            var width = 1f / Mathf.Sqrt(height);
            ice.localScale = new Vector3(width, height, width);
            for (var i = 0; i < pupils.Length; i++)
            {
                var roll = rolls[i].Within(MostRoll);
                pupils[i].localRotation = ahead[i] * Quaternion.Euler(-roll.y, roll.x, 0f);
            }
        }

        /// <param name="towards">Degrees to the right and to the front.</param>
        static Quaternion Tilt(Vector2 towards) => Quaternion.Euler(towards.y, 0f, -towards.x);

        /// <summary>Something that swings around its place in two directions.</summary>
        sealed class Spring
        {
            readonly float stiffness;
            readonly float friction;
            readonly float push;
            Vector2 place;

            /// <param name="damping">1 if it doesn't swing at all.</param>
            /// <param name="push">How much faster it gets for each m/s.</param>
            public Spring(float swingsPerSecond, float damping, float push)
            {
                var pace = swingsPerSecond * 2f * Mathf.PI;
                stiffness = pace * pace;
                friction = 2f * damping * pace;
                this.push = push * pace;
            }

            public Vector2 Speed { get; set; }

            public void Move(Vector2 jolt)
            {
                Speed += jolt * push;
                // Small steps, so that it swings the same however long a frame takes.
                var left = Mathf.Min(Time.deltaTime, LongestFrame);
                for (; left > 0f; left -= SecondsPerStep)
                {
                    var step = Mathf.Min(left, SecondsPerStep);
                    Speed += (-stiffness * place - friction * Speed) * step;
                    place += Speed * step;
                }
            }

            /// <summary>Where it is, but never further away than this. The closer to it, the harder it gets.</summary>
            public Vector2 Within(float most) => place.normalized * (most * (float)System.Math.Tanh(place.magnitude / most));
        }
    }
}
