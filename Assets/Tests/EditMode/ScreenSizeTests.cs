using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Which resolutions fit a screen.</summary>
    public class ScreenSizeTests
    {
        // As a monitor lists them, for several refresh rates.
        static readonly ScreenSize[] Supported = new[]
        {
            (640, 480), (800, 600), (1024, 768), (1280, 720), (1280, 720), (1280, 800), (1280, 1024), (1360, 768), (1366, 768), (1600, 900), (1600, 1200),
            (1680, 1050), (1920, 1080), (1920, 1080), (1920, 1200), (2560, 1080), (2560, 1440), (3440, 1440), (640, 360)
        }.Select(size => new ScreenSize(size.Item1, size.Item2)).ToArray();

        [TestCase(1920, 1080, "1280 × 720, 1366 × 768, 1600 × 900, 1920 × 1080, 2560 × 1440")]
        [TestCase(1920, 1200, "1280 × 800, 1680 × 1050, 1920 × 1200")]
        [TestCase(3440, 1440, "2560 × 1080, 3440 × 1440")]
        [TestCase(1600, 1200, "800 × 600, 1024 × 768, 1600 × 1200")]
        [TestCase(1280, 1024, "900 × 720, 1125 × 900, 1280 × 1024")]
        public void Only_those_in_the_shape_of_the_screen_fit_each_of_them_once(int width, int height, string expected) =>
            Assert.That(string.Join(", ", ScreenSize.Fitting(Supported.Reverse(), new ScreenSize(width, height))), Is.EqualTo(expected));

        [Test]
        public void A_wide_screen_that_supports_no_other_wide_size_still_has_a_choice()
        {
            var own = new ScreenSize(2560, 1080);
            Assert.That(string.Join(", ", ScreenSize.Fitting(Supported.Where(size => size.Height != 1440), own)), Is.EqualTo("1707 × 720, 2133 × 900, 2560 × 1080"));
        }

        [TestCase(1536, 864)]
        [TestCase(800, 480)]
        public void That_of_the_screen_itself_always_fits(int width, int height)
        {
            var own = new ScreenSize(width, height);
            Assert.That(ScreenSize.Fitting(Supported, own), Has.Member(own));
            Assert.That(ScreenSize.Fitting(new ScreenSize[0], own), Has.Member(own));
        }

        [TestCase(1366, 768, 1920, 1080, 1365)]
        [TestCase(2560, 1080, 3440, 1440, 2580)]
        [TestCase(1280, 720, 1920, 1080, 1280)]
        [TestCase(1366, 768, 1366, 768, 1366)]
        public void The_picture_gets_exactly_the_shape_of_the_screen(int width, int height, int screenWidth, int screenHeight, int expected) =>
            Assert.That(new ScreenSize(width, height).InShapeOf(new ScreenSize(screenWidth, screenHeight)), Is.EqualTo(new ScreenSize(expected, height)));
    }
}
