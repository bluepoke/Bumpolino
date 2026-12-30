#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Diagnostics;
using System.Linq;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace Bumpolino.Networking
{
    /// <summary>Times the scripts and systems of each frame, but neither rendering nor what is done while it is paused.</summary>
    sealed class FrameCost
    {
        readonly Stopwatch clock = new Stopwatch();

        /// <summary>Of the last frame that is over.</summary>
        public float Milliseconds { get; private set; }

        public FrameCost()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            for (var i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type == typeof(Initialization)) RunFirst(ref loop.subSystemList[i], clock.Restart);
                if (loop.subSystemList[i].type == typeof(PostLateUpdate)) RunFirst(ref loop.subSystemList[i], Finish);
            }
            PlayerLoop.SetPlayerLoop(loop);

            static void RunFirst(ref PlayerLoopSystem phase, PlayerLoopSystem.UpdateFunction action) =>
                phase.subSystemList = phase.subSystemList.Prepend(new PlayerLoopSystem { type = typeof(FrameCost), updateDelegate = action }).ToArray();
        }

        public void Pause() => clock.Stop();

        public void GoOn() => clock.Start();

        void Finish()
        {
            clock.Stop();
            Milliseconds = (float)clock.Elapsed.TotalMilliseconds;
        }
    }
}
#endif
