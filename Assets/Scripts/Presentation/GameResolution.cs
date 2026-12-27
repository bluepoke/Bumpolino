using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>In how many pixels the game is drawn on this PC. The picture always fills the screen.</summary>
    public static class GameResolution
    {
        static ScreenSize ownBefore;

        /// <summary>The screen that the game is on. Tests put a pretended one here.</summary>
        public static IMonitor Monitor { get; set; } = new ThisMonitor();

        /// <summary>From the smallest to the largest.</summary>
        public static IReadOnlyList<ScreenSize> Offered => ScreenSize.Fitting(Monitor.Supported, Monitor.Own);

        /// <summary>The one that was chosen, or that of the screen if there was no choice or it doesn't fit this screen.</summary>
        public static ScreenSize Of(GameOptions options) => options.Resolution is { } chosen && Offered.Contains(chosen) ? chosen : Monitor.Own;

        public static bool IsOwn(ScreenSize size) => size.Equals(Monitor.Own);

        /// <summary>Whoever takes that of the screen also gets that of another one later.</summary>
        public static void Choose(GameOptions options, ScreenSize size)
        {
            options.Resolution = IsOwn(size) ? null : size;
            Set(options);
        }

        public static void Set(GameOptions options)
        {
            var own = ownBefore = Monitor.Own;
            // Without a display there is nothing to set.
            if (own.Height > 0) Monitor.Show(Of(options).InShapeOf(own));
        }

        /// <summary>To be called in every frame in the menu, in case the game was moved to another screen.</summary>
        public static void Follow(GameOptions options)
        {
            if (!IsOwn(ownBefore)) Set(options);
        }

        // Unity remembers the last one by itself, even if the screen is another one now.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SetAsRemembered() => Set(GameOptions.Load());

        public interface IMonitor
        {
            /// <summary>What Windows uses on it.</summary>
            ScreenSize Own { get; }

            /// <summary>All that it can show, some of them several times.</summary>
            IEnumerable<ScreenSize> Supported { get; }

            void Show(ScreenSize size);
        }

        sealed class ThisMonitor : IMonitor
        {
            // Unity only changes to it at the end of the frame.
            ScreenSize? wanted;

            public ScreenSize Own => new ScreenSize(Screen.mainWindowDisplayInfo.width, Screen.mainWindowDisplayInfo.height);

            public IEnumerable<ScreenSize> Supported => Screen.resolutions.Select(one => new ScreenSize(one.width, one.height));

            public void Show(ScreenSize size)
            {
                if (size.Equals(wanted ?? new ScreenSize(Screen.width, Screen.height))) return;
                wanted = size;
                Screen.SetResolution(size.Width, size.Height, FullScreenMode.FullScreenWindow);
            }
        }
    }
}
