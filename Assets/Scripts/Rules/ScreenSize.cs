using System;
using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>How many pixels a picture has, and which of them fit a screen.</summary>
    public readonly struct ScreenSize : IEquatable<ScreenSize>
    {
        // Below that the texts are too small to be read.
        const int FewestLines = 600;

        // For screens that support no other size of their shape, as many wide ones do. The game doesn't need their support,
        // because its picture is only stretched to the screen.
        static readonly int[] UsualLines = { 720, 900, 1080, 1440, 1800, 2160 };

        // What is sold as 21:9 differs by more than 1 %, but 5:4 and 4:3 or 16:9 and 16:10 by more than 6 %.
        const float LargestDifference = 0.02f;

        public ScreenSize(int width, int height) => (Width, Height) = (width, height);

        public int Width { get; }

        public int Height { get; }

        float Ratio => (float)Width / Height;

        /// <summary>From the smallest to the largest. Of several with the same height, which would all look the same, only the one that fits best.</summary>
        /// <param name="supported">In any order, and more than once if there are several refresh rates.</param>
        /// <param name="own">That of the screen itself, which is always part of them.</param>
        public static IReadOnlyList<ScreenSize> Fitting(IEnumerable<ScreenSize> supported, ScreenSize own)
        {
            var fitting = supported.Where(size => size.Height >= FewestLines && size.DifferenceTo(own) <= LargestDifference).ToArray();
            if (fitting.All(own.Equals)) fitting = UsualLines.Where(lines => lines < own.Height).Select(lines => new ScreenSize(0, lines).InShapeOf(own)).ToArray();
            return fitting.Append(own)
                .GroupBy(size => size.Height).OrderBy(sameHeight => sameHeight.Key)
                .Select(sameHeight => sameHeight.OrderBy(size => size.DifferenceTo(own)).First()).ToArray();
        }

        /// <summary>As high as this one but exactly in the shape of the screen, so that there are neither bars nor distortion.</summary>
        public ScreenSize InShapeOf(ScreenSize screen) => Equals(screen) ? this : new ScreenSize((int)Math.Round((double)Height * screen.Width / screen.Height), Height);

        /// <summary>How much wider or narrower it is, as a share.</summary>
        float DifferenceTo(ScreenSize screen) => Math.Abs(Ratio / screen.Ratio - 1f);

        public bool Equals(ScreenSize other) => Width == other.Width && Height == other.Height;

        public override bool Equals(object other) => other is ScreenSize size && Equals(size);

        public override int GetHashCode() => (Width, Height).GetHashCode();

        public override string ToString() => $"{Width} × {Height}";
    }
}
