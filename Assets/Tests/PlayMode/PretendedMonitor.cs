using System.Collections.Generic;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;

namespace Bumpolino.Tests
{
    /// <summary>A screen that tests can choose, because every PC has another one.</summary>
    sealed class PretendedMonitor : GameResolution.IMonitor
    {
        public ScreenSize Own { get; set; } = new ScreenSize(1920, 1080);

        public IEnumerable<ScreenSize> Supported { get; set; } =
            new[] { (1920, 1200), (1920, 1080), (1920, 1080), (1366, 768), (1280, 720), (1024, 768) }.Select(size => new ScreenSize(size.Item1, size.Item2)).ToArray();

        /// <summary>What the game is drawn in now.</summary>
        public ScreenSize Shown { get; private set; }

        public void Show(ScreenSize size) => Shown = size;
    }
}
