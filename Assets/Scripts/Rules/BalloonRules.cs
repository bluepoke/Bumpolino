using System;
using System.Collections.Generic;

namespace Bumpolino.Rules
{
    /// <summary>Decides where the Balloon of a Player who is out of a Knockout goes, and when it drops a tomato. Repeatable like the other race rules.</summary>
    public static class BalloonRules
    {
        /// <summary>From the ejector seat until the Balloon is where it belongs. The first tomato is ready then.</summary>
        public const float SecondsToOpen = 2.5f;

        public const float SecondsBetweenTomatoes = 8f;

        /// <summary>How long a tomato falls, while its shadow shows where it lands.</summary>
        public const float SecondsOfFall = 1f;

        /// <summary>How long the ground is slippery where a tomato has landed.</summary>
        public const float SecondsOfPatch = 5f;

        const float LeastSteer = 0.5f;
        const float SteerLetGo = 0.25f;

        /// <param name="state">The one of a Player without a Balloon opens it.</param>
        /// <param name="steer">From -1 to the left to 1 to the right.</param>
        /// <param name="isButtonDown">Whether the Player holds the button for the Power-Up.</param>
        /// <param name="stillIn">The numbers of the Player Markers of all who are, from the first to the last, and whether a Player on the same PC drives there.</param>
        /// <param name="now">Seconds since the green light.</param>
        /// <returns>Also whether it drops a tomato in this step.</returns>
        public static (BalloonState state, bool drops) Step(BalloonState state, float steer, bool isButtonDown, IReadOnlyList<(int marker, bool isNeighbour)> stillIn, float now)
        {
            if (stillIn.Count == 0) return (state, false);
            // What the Player still does from driving does not count.
            if (!state.IsThere) return (new BalloonState { IsThere = true, Above = Choose(stillIn), ReadyAt = now + SecondsToOpen, IsSteering = true, IsButtonDown = true }, false);

            var place = PlaceOf(state.Above, stillIn);
            if (place == null) state.Above = Choose(stillIn);
            else if (!state.IsSteering && Math.Abs(steer) >= LeastSteer)
            {
                state.Above = stillIn[(place.Value + (steer > 0f ? stillIn.Count - 1 : 1)) % stillIn.Count].marker;
                state.IsSteering = true;
            }
            if (Math.Abs(steer) < SteerLetGo) state.IsSteering = false;

            var drops = isButtonDown && !state.IsButtonDown && now >= state.ReadyAt;
            state.IsButtonDown = isButtonDown;
            if (drops) state.ReadyAt = now + SecondsBetweenTomatoes;
            return (state, drops);
        }

        /// <summary>From 0 right after one was dropped to 1 when the next one is ready.</summary>
        public static float ShareOfTomato(BalloonState state, float now) => Math.Clamp(1f - (state.ReadyAt - now) / SecondsBetweenTomatoes, 0f, 1f);

        static int Choose(IReadOnlyList<(int marker, bool isNeighbour)> stillIn)
        {
            foreach (var (marker, isNeighbour) in stillIn)
                if (isNeighbour) return marker;
            return stillIn[0].marker;
        }

        static int? PlaceOf(int marker, IReadOnlyList<(int marker, bool isNeighbour)> stillIn)
        {
            for (var i = 0; i < stillIn.Count; i++)
                if (stillIn[i].marker == marker) return i;
            return null;
        }
    }
}
