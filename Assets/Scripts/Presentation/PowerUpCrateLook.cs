using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets a crate float and turn, burst when it is taken and grow again when it is back.</summary>
    [RequireComponent(typeof(PowerUpCrate))]
    public sealed class PowerUpCrateLook : MonoBehaviour
    {
        const float DegreesPerSecond = 70f;
        const float FloatingHeight = 0.15f;
        const float FloatsPerSecond = 0.5f;
        const float SecondsToGrow = 0.4f;
        const float SecondsToBurst = 0.15f;
        const float BurstingSize = 1.6f;

        [SerializeField] Transform look;

        PowerUpCrate crate;
        float shareShown = 1f;

        void Awake() => crate = GetComponent<PowerUpCrate>();

        void Update()
        {
            shareShown = Mathf.MoveTowards(shareShown, crate.IsThere ? 1f : 0f, Time.deltaTime / (crate.IsThere ? SecondsToGrow : SecondsToBurst));
            look.gameObject.SetActive(shareShown > 0f);
            look.localScale = Vector3.one * (crate.IsThere ? shareShown : Mathf.Lerp(BurstingSize, 1f, shareShown));
            look.localPosition = Vector3.up * (Mathf.Sin(Time.time * FloatsPerSecond * 2f * Mathf.PI) * FloatingHeight);
            look.localRotation = Quaternion.Euler(0f, Time.time * DegreesPerSecond, 0f);
        }
    }
}
