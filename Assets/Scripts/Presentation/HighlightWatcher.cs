using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Notices everything in a contest that may be a Highlight. Only looks at what every PC knows, so that it is the same on one that
    /// follows the Host.
    /// </summary>
    sealed class HighlightWatcher
    {
        // The Host may tell only a moment after the collision that it was a Crash, and after a Goal who has scored it.
        const float SecondsToTurnOut = 0.5f;

        // Whatever happens later doesn't count any more.
        const float SecondsAfterEnd = 0.1f;

        readonly Contest contest;
        readonly Dictionary<Vehicle, Watched> watched = new Dictionary<Vehicle, Watched>();
        readonly List<Highlight> found = new List<Highlight>();
        float now;
        float? endedAt;

        // Those that there were before this PC has joined are not remembered as new.
        int? goals;
        (float seconds, Vector3 place)? goal;

        public HighlightWatcher(Contest contest) => this.contest = contest;

        public void Close()
        {
            foreach (var one in watched.Values) one.Close();
            watched.Clear();
        }

        /// <summary>To be called in every frame.</summary>
        /// <returns>What has happened since the last one.</returns>
        public IReadOnlyList<Highlight> Watch(float seconds)
        {
            now = seconds;
            found.Clear();
            if (contest.Clock.Phase == RacePhase.Over) endedAt ??= now;
            // The best one at the end, so that its ejector seat is shown if several are out at once.
            foreach (var vehicle in contest.Standings.Reverse())
            {
                if (!vehicle) continue;
                if (!watched.TryGetValue(vehicle, out var one)) watched[vehicle] = one = new Watched(vehicle, this);
                one.Watch();
            }
            if (contest is Autoball autoball) WatchGoals(autoball);
            return found;
        }

        void Add(HighlightKind kind, float seconds, Vector3 place, bool hasPlayer, float violence = 0f)
        {
            if (seconds <= (endedAt ?? seconds) + SecondsAfterEnd) found.Add(new Highlight(kind, seconds, (place.x, place.y, place.z), hasPlayer, violence));
        }

        bool IsPlayer(Vehicle vehicle) => contest.PlayerNumberOf(vehicle) != null;

        void WatchGoals(Autoball autoball)
        {
            var count = autoball.Game.GoalsOf(Team.Stripes) + autoball.Game.GoalsOf(Team.Dots);
            goals ??= count;
            if (count > goals && autoball.Ball) goal = (now, autoball.Ball.transform.position);
            goals = Mathf.Max(goals.Value, count);
            var hasTurnedOut = false;
            var isOfPlayer = false;
            foreach (var one in watched.Values) hasTurnedOut |= one.HasScored(autoball, ref isOfPlayer);
            if (goal is not var (seconds, place) || !hasTurnedOut && now - seconds < SecondsToTurnOut) return;
            Add(HighlightKind.Goal, seconds, place, isOfPlayer);
            goal = null;
            foreach (var one in watched.Values) one.RememberGoals(autoball);
        }

        /// <summary>A Vehicle, and everybody whom it has run into just now.</summary>
        sealed class Watched
        {
            readonly HighlightWatcher watcher;
            readonly Vehicle vehicle;
            readonly BumpCounter bumps;
            readonly Ejection ejection;
            readonly List<(Vehicle vehicle, float seconds)> met = new List<(Vehicle, float)>();
            bool wasFlying;
            bool wasOut;
            int goals;

            public Watched(Vehicle vehicle, HighlightWatcher watcher)
            {
                (this.vehicle, this.watcher) = (vehicle, watcher);
                bumps = vehicle.GetComponent<BumpCounter>();
                ejection = vehicle.GetComponent<Ejection>();
                (wasFlying, wasOut) = (IsFlying, vehicle.IsOut);
                if (watcher.contest is Autoball autoball) goals = GoalsOf(autoball);
                bumps.HitSomething += Remember;
            }

            bool IsFlying => ejection.State.Phase == EjectionPhase.Flying;

            public void Close()
            {
                if (bumps) bumps.HitSomething -= Remember;
            }

            public void Watch()
            {
                met.RemoveAll(other => watcher.now - other.seconds > SecondsToTurnOut);
                if (IsFlying && !wasFlying)
                    watcher.Add(HighlightKind.Crash, watcher.now - Mathf.Min(ejection.State.SecondsSinceCrash, SecondsToTurnOut), vehicle.transform.position,
                        watcher.IsPlayer(vehicle) || met.Any(other => other.vehicle && watcher.IsPlayer(other.vehicle)), ejection.State.Jolt);
                if (vehicle.IsOut && !wasOut)
                    watcher.Add(HighlightKind.EjectorSeat, watcher.now - Mathf.Min(vehicle.SecondsOut.Value, SecondsToTurnOut), vehicle.transform.position, watcher.IsPlayer(vehicle));
                (wasFlying, wasOut) = (IsFlying, vehicle.IsOut);
            }

            /// <param name="isOfPlayer">Is set if it was a Player.</param>
            /// <returns>Whether it has since the last Goal, for either of the Teams.</returns>
            public bool HasScored(Autoball autoball, ref bool isOfPlayer)
            {
                if (!vehicle || GoalsOf(autoball) <= goals) return false;
                isOfPlayer |= watcher.IsPlayer(vehicle);
                return true;
            }

            public void RememberGoals(Autoball autoball)
            {
                if (vehicle) goals = GoalsOf(autoball);
            }

            int GoalsOf(Autoball autoball) => autoball.ScoreOf(vehicle).Goals + autoball.ScoreOf(vehicle).OwnGoals;

            void Remember(BumpCounter.Hit hit)
            {
                if (hit.Other && hit.Other.TryGetComponent<Vehicle>(out var other)) met.Add((other, watcher.now));
            }
        }
    }
}
