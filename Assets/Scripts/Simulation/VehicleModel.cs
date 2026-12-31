using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A kind of Vehicle that can be chosen. Its asset is named as Players know it.</summary>
    [CreateAssetMenu(menuName = "Bumpolino/Vehicle Model")]
    public sealed class VehicleModel : ScriptableObject
    {
        [SerializeField] VehicleStats stats;
        [SerializeField, Tooltip("In the order of the parts in the Vehicle prefab. None where it lacks a part")] Mesh[] parts;
        [SerializeField, Tooltip("Says where on the bodywork the symbol is")] Material paint;
        [SerializeField] Material roof;
        [SerializeField, Tooltip("White lines and seats, which don't shine at night as the lamps do. None for most")] Mesh whiteParts;
        [SerializeField] Mesh tyre;
        [SerializeField] Mesh rim;
        [SerializeField, Tooltip("m"), Min(0.1f)] float wheelRadius = 0.45f;
        [SerializeField, Tooltip("Where the Driver sits (m)")] Vector3 driverPlace = new(-0.3f, 0.3f, 0.02f);
        [SerializeField, Tooltip("How high the engine sounds. 1 for a medium one, more for a small one"), Min(0.1f)] float enginePitch = 1f;
        [SerializeField, Tooltip("None for the usual one")] AudioClip engineSound;
        [SerializeField, Tooltip("Lightning flashes at the tip of its pole instead of exhaust fumes and flames")] bool isElectric;
        [SerializeField, Tooltip("m from the middle of the Vehicle. Only if it is electric")] Vector3 poleTip;

        public VehicleStats Stats => stats;

        /// <summary>1 for a medium engine, more for a small one.</summary>
        public float EnginePitch => enginePitch;

        /// <summary>Null for the usual one.</summary>
        public AudioClip EngineSound => engineSound;

        /// <summary>Has lightning at the tip of its pole instead of exhaust fumes and flames.</summary>
        public bool IsElectric => isElectric;

        /// <summary>In local space. Only if it is electric.</summary>
        public Vector3 PoleTip => poleTip;

        public IReadOnlyList<Mesh> Parts => parts;

        public Material Paint => paint;

        public Material Roof => roof;

        /// <summary>White lines and seats, which don't shine at night as the lamps do. Null for most.</summary>
        public Mesh WhiteParts => whiteParts;

        public Mesh Tyre => tyre;

        public Mesh Rim => rim;

        public float WheelRadius => wheelRadius;

        public Vector3 DriverPlace => driverPlace;
    }
}
