using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>Decides which moments of a contest are its Highlights, and for how long each is shown.</summary>
    public static class HighlightRules
    {
        /// <summary>How fast everything moves in them. 1 is as usual.</summary>
        public const float Speed = 0.5f;

        /// <summary>For how long the screen is dark before each, and after the last one.</summary>
        public const float SecondsBetween = 0.3f;

        const int Most = 3;

        // Of the contest, whatever kind it is.
        const float SecondsOfEach = 2f;

        // Whoever is ejected by the same collision, or by the next one of a pile-up.
        const float SecondsOfOneMoment = 1.5f;
        const float MetresOfOneMoment = 15f;

        /// <summary>That it begins before the moment itself. The rest comes after it.</summary>
        public static float SecondsBefore(HighlightKind kind) => kind switch
        {
            // The shot is worth more than the cheering.
            HighlightKind.Goal => 1.3f,
            // Until the Balloon is open or the Driver is gone.
            HighlightKind.EjectorSeat => 0.5f,
            _ => 0.7f
        };

        /// <summary>That it goes on after the moment itself.</summary>
        public static float SecondsAfter(HighlightKind kind) => SecondsOfEach - SecondsBefore(kind);

        /// <summary>How long all of them take together.</summary>
        /// <param name="count">How many there are.</param>
        public static float SecondsToShow(int count) => count == 0 ? 0f : count * SecondsOfEach / Speed + (count + 1) * SecondsBetween;

        /// <summary>Decides whether another moment is worth more than those chosen so far. To be called with one after the other.</summary>
        /// <returns>Those that are worth it now, in the order in which they are to be shown.</returns>
        public static IReadOnlyList<Highlight> Choose(IReadOnlyList<Highlight> chosen, Highlight next)
        {
            var all = chosen.ToList();
            // Only the last one decides the Knockout.
            if (next.Kind == HighlightKind.EjectorSeat) all.RemoveAll(one => one.Kind == HighlightKind.EjectorSeat);
            foreach (var same in all.Where(one => AreSame(one, next)).ToArray())
            {
                all.Remove(same);
                next = Join(same, next);
            }
            all.Add(next);
            return all.OrderByDescending(one => one.Kind)
                .ThenByDescending(one => one.HasPlayer)
                .ThenByDescending(one => one.Kind == HighlightKind.Crash ? one.Violence : one.Seconds)
                .Take(Most)
                .OrderBy(PlaceInShow)
                .ThenBy(one => one.Seconds)
                .ToArray();
        }

        /// <summary>Goals first. The ejector seat has the last word.</summary>
        static int PlaceInShow(Highlight highlight) => highlight.Kind switch { HighlightKind.Goal => 0, HighlightKind.Crash => 1, _ => 2 };

        static bool AreSame(Highlight one, Highlight other)
        {
            var (x, y, z) = (one.Place.x - other.Place.x, one.Place.y - other.Place.y, one.Place.z - other.Place.z);
            return System.Math.Abs(one.Seconds - other.Seconds) <= SecondsOfOneMoment && x * x + y * y + z * z <= MetresOfOneMoment * MetresOfOneMoment;
        }

        /// <returns>The one that is worth more, with a Player if there is one in either.</returns>
        static Highlight Join(Highlight one, Highlight other)
        {
            var isOther = other.Kind > one.Kind || other.Kind == one.Kind && other.Violence > one.Violence;
            var best = isOther ? other : one;
            return new Highlight(best.Kind, best.Seconds, best.Place, one.HasPlayer || other.HasPlayer, best.Violence);
        }
    }
}
