using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>A kind of Vehicle that can be chosen. Its asset is named as Players know it.</summary>
    [CreateAssetMenu(menuName = "Bumpolino/Vehicle Model")]
    public sealed class VehicleModel : ScriptableObject
    {
        // Front left, front right, rear left, rear right.
        const int FirstRearWheel = 2;

        [SerializeField] VehicleStats stats;
        [SerializeField, Tooltip("In the order of the parts in the Vehicle prefab. None where it lacks a part")] Mesh[] parts;
        [SerializeField, Tooltip("Says where on the bodywork the symbol is")] Material paint;
        [SerializeField] Material roof;
        [SerializeField, Tooltip("White lines and seats, which don't shine at night as the lamps do. None for most")] Mesh whiteParts;
        [SerializeField] Mesh tyre;
        [SerializeField] Mesh rim;
        [SerializeField, Tooltip("m"), Min(0.1f)] float wheelRadius = 0.45f;
        [SerializeField, Tooltip("None if all wheels are the same")] Mesh rearTyre;
        [SerializeField, Tooltip("None if all wheels are the same")] Mesh rearRim;
        [SerializeField, Tooltip("m. Only if the rear wheels are different"), Min(0.1f)] float rearWheelRadius = 0.45f;
        [SerializeField, Tooltip("Where the Driver sits (m)")] Vector3 driverPlace = new(-0.3f, 0.3f, 0.02f);
        [SerializeField, Tooltip("How high the engine sounds. 1 for a medium one, more for a small one"), Min(0.1f)] float enginePitch = 1f;
        [SerializeField, Tooltip("None for the usual one")] AudioClip engineSound;
        [SerializeField, Tooltip("Lightning flashes at the tip of its pole instead of exhaust fumes and flames")] bool isElectric;
        [SerializeField, Tooltip("m from the middle of the Vehicle. Only if it is electric")] Vector3 poleTip;
        [SerializeField, Tooltip("Puffs out of a chimney instead of the exhausts at the rear")] bool hasChimney;
        [SerializeField, Tooltip("m from the middle of the Vehicle. Only if it has a chimney")] Vector3 chimneyTip;
        [SerializeField, Tooltip("Goes round and round as long as it has a Turbo. None for most")] AudioClip turboSound;
        [SerializeField, Tooltip("A huge ice cream cone wobbles on its roof")] bool hasIceCreamCone;
        [SerializeField, Tooltip("Those on the left and those on the right, which flash in turn. None for no blue lights")] Mesh[] blueLights = { };
        [SerializeField, Tooltip("Those of each colour, which swell and fade in turn. None for no coloured lights")] Mesh[] colouredLights = { };

        public VehicleStats Stats => stats;

        /// <summary>1 for a medium engine, more for a small one.</summary>
        public float EnginePitch => enginePitch;

        /// <summary>Null for the usual one.</summary>
        public AudioClip EngineSound => engineSound;

        /// <summary>Has lightning at the tip of its pole instead of exhaust fumes and flames.</summary>
        public bool IsElectric => isElectric;

        /// <summary>In local space. Only if it is electric.</summary>
        public Vector3 PoleTip => poleTip;

        /// <summary>Puffs out of a chimney instead of the exhausts at the rear.</summary>
        public bool HasChimney => hasChimney;

        /// <summary>In local space. Only if it has a chimney.</summary>
        public Vector3 ChimneyTip => chimneyTip;

        /// <summary>Goes round and round as long as it has a Turbo. Null for most.</summary>
        public AudioClip TurboSound => turboSound;

        /// <summary>A huge ice cream cone wobbles on its roof.</summary>
        public bool HasIceCreamCone => hasIceCreamCone;

        /// <summary>Has some that flash.</summary>
        public bool HasBlueLights => blueLights.Length > 0;

        public IReadOnlyList<Mesh> Parts => parts;

        /// <param name="side">0 for those on the left, 1 for those on the right.</param>
        /// <returns>Null if it has none.</returns>
        public Mesh BlueLightsOn(int side) => HasBlueLights ? blueLights[side] : null;

        /// <summary>Has some that swell and fade.</summary>
        public bool HasColouredLights => colouredLights.Length > 0;

        /// <param name="colour">From 0, in the order of the Vehicle prefab.</param>
        /// <returns>Null if it has none.</returns>
        public Mesh ColouredLightsOf(int colour) => HasColouredLights ? colouredLights[colour] : null;

        public Material Paint => paint;

        public Material Roof => roof;

        /// <summary>White lines and seats, which don't shine at night as the lamps do. Null for most.</summary>
        public Mesh WhiteParts => whiteParts;

        public Vector3 DriverPlace => driverPlace;

        /// <param name="wheel">Front left, front right, rear left, rear right, from 0.</param>
        public Mesh TyreOf(int wheel) => HasOwnSize(wheel) ? rearTyre : tyre;

        /// <param name="wheel">As in <see cref="TyreOf"/>.</param>
        public Mesh RimOf(int wheel) => HasOwnSize(wheel) ? rearRim : rim;

        /// <summary>In m.</summary>
        /// <param name="wheel">As in <see cref="TyreOf"/>.</param>
        public float WheelRadiusOf(int wheel) => HasOwnSize(wheel) ? rearWheelRadius : wheelRadius;

        bool HasOwnSize(int wheel) => rearTyre && wheel >= FirstRearWheel;
    }
}
