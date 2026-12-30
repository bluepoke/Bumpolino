using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets a kraken bob in the Sea, sway the arms that it holds up and look after the one that it swings across the road. Purely visual.</summary>
    public sealed class KrakenLook : MonoBehaviour
    {
        const float SecondsToBob = 4.5f;
        const float MetresToBob = 0.35f;
        const float SecondsToSway = 5.5f;
        const float DegreesToSway = 9f;
        const float BetweenArms = 1.9f;

        // Share of the way to its arm that the head turns, and degrees in a second.
        const float ShareOfTurn = 0.6f;
        const float TurningSpeed = 60f;

        [SerializeField, Tooltip("Looks to the back")] Transform body;
        [SerializeField] Transform[] arms = { };

        KrakenArm swinging;
        Vector3 usual;
        float heading;

        void Awake() => usual = body.localPosition;

        void LateUpdate()
        {
            // In a network game another one takes its place.
            if (!swinging) swinging = FindAnyObjectByType<KrakenArm>();
            var time = Time.time * 2f * Mathf.PI;
            body.localPosition = usual + Vector3.up * (MetresToBob * Mathf.Sin(time / SecondsToBob));
            if (swinging)
            {
                var way = transform.InverseTransformPoint(swinging.transform.position);
                heading = Mathf.MoveTowards(heading, ShareOfTurn * Vector3.SignedAngle(Vector3.back, new Vector3(way.x, 0f, way.z), Vector3.up), TurningSpeed * Time.deltaTime);
            }
            body.localRotation = Quaternion.Euler(0f, heading, 0f);
            for (var i = 0; i < arms.Length; i++)
            {
                var sway = time / SecondsToSway + i * BetweenArms;
                arms[i].localRotation = Quaternion.Euler(DegreesToSway * Mathf.Sin(sway), 2f * DegreesToSway * Mathf.Sin(0.7f * sway), DegreesToSway * Mathf.Cos(1.3f * sway));
            }
        }
    }
}
