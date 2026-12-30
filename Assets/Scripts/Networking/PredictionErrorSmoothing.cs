using System;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Netcode;
using Unity.Transforms;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Lets Vehicles glide to where the Host says they are instead of jumping there when this PC has
    /// predicted a Bump differently. After a Swap they do jump.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [BurstCompile]
    public unsafe partial class PredictionErrorSmoothing : SystemBase
    {
        const float CorrectionPerSnapshot = 0.2f;
        const float LongestGlide = 6f;

        static readonly PortableFunctionPointer<GhostPredictionSmoothing.SmoothingActionDelegate> Glide =
            new PortableFunctionPointer<GhostPredictionSmoothing.SmoothingActionDelegate>(GlideTowards);

        protected override void OnCreate() => RequireForUpdate<GhostPredictionSmoothing>();

        protected override void OnUpdate()
        {
            SystemAPI.GetSingleton<GhostPredictionSmoothing>().RegisterSmoothingAction<LocalTransform, SwappedPlaces>(EntityManager, Glide);
            Enabled = false;
        }

        [BurstCompile(DisableDirectCall = true)]
        [AOT.MonoPInvokeCallback(typeof(GhostPredictionSmoothing.SmoothingActionDelegate))]
        static void GlideTowards(IntPtr correctedData, IntPtr shownData, IntPtr userData)
        {
            if (userData != IntPtr.Zero && UnsafeUtility.AsRef<SwappedPlaces>((void*)userData).IsNew) return;
            ref var corrected = ref UnsafeUtility.AsRef<LocalTransform>((void*)correctedData);
            ref var shown = ref UnsafeUtility.AsRef<LocalTransform>((void*)shownData);
            if (math.distance(corrected.Position, shown.Position) > LongestGlide) return;
            corrected.Position = math.lerp(shown.Position, corrected.Position, CorrectionPerSnapshot);
            corrected.Rotation = math.slerp(shown.Rotation, corrected.Rotation, CorrectionPerSnapshot);
        }
    }

    /// <summary>What the smoothing has to know about a Vehicle, and only on a PC that follows the Host.</summary>
    struct SwappedPlaces : IComponentData
    {
        /// <summary>Whether the Host has told in this frame that it has swapped places.</summary>
        public bool IsNew;
    }
}
