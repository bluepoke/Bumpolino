using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Leaves the rest of a tomato on the helmet of a Driver whom one has hit, until it has slid off.</summary>
    [RequireComponent(typeof(Vehicle), typeof(Ejection))]
    public sealed class SplatteredDriver : MonoBehaviour
    {
        const float SecondsOnHelmet = 4f;
        const float SecondsToSquash = 0.15f;
        const float SecondsToSlide = 1.2f;
        const float SlideAngle = 70f;

        [SerializeField, Tooltip("Sits on the helmet and turns around the middle of it")] Transform rest;

        Vehicle vehicle;
        int? tomatoesSeen;
        float seconds = float.PositiveInfinity;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            rest.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            seconds = vehicle.TomatoesTaken != (tomatoesSeen ?? vehicle.TomatoesTaken) ? 0f : seconds + Time.deltaTime;
            tomatoesSeen = vehicle.TomatoesTaken;
            var isThere = seconds < SecondsOnHelmet && !vehicle.IsOut;
            rest.gameObject.SetActive(isThere);
            if (!isThere) return;
            var sliding = Mathf.SmoothStep(0f, 1f, (seconds - SecondsOnHelmet + SecondsToSlide) / SecondsToSlide);
            rest.localRotation = Quaternion.Euler(-SlideAngle * sliding, 0f, 0f);
            rest.localScale = Vector3.one * (Mathf.Lerp(1.5f, 1f, seconds / SecondsToSquash) * (1f - 0.7f * sliding));
        }
    }
}
