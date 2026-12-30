using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// Shares out among the Bots of each Team who does what, so that they don't all go for the Ball. Counts only those who drive
    /// at the moment, and also one that has taken over for a Player.
    /// </summary>
    sealed class AutoballRoles
    {
        const double SecondsUntilGone = 0.5;
        const double SecondsBetweenLooks = 0.2;

        // m by which another one has to be closer, so that they don't change all the time.
        const float MetresToTakeOver = 6f;

        // m behind the Ball. Whoever is on its wrong side first has to get around it.
        const float RoomBehindBall = 6f;

        readonly Autoball autoball;
        readonly Dictionary<Vehicle, double> lastDriven = new Dictionary<Vehicle, double>();
        readonly (Vehicle attacker, Vehicle guard, double sharedAt)[] teams = { (null, null, double.NegativeInfinity), (null, null, double.NegativeInfinity) };

        public AutoballRoles(Autoball autoball) => this.autoball = autoball;

        /// <summary>To be asked in every step by whoever drives.</summary>
        public AutoballRole Of(Vehicle vehicle)
        {
            var now = autoball.SecondsSinceGreen;
            lastDriven[vehicle] = now;
            var team = autoball.TeamOf(vehicle);
            ref var roles = ref teams[(int)team];
            if (now - roles.sharedAt >= SecondsBetweenLooks || !IsDriving(roles.attacker, now)) roles = Share(team, roles.attacker, roles.guard, now);
            return vehicle == roles.attacker ? AutoballRole.Attack : vehicle == roles.guard ? AutoballRole.Guard : AutoballRole.Support;
        }

        bool IsDriving(Vehicle vehicle, double now) => vehicle && lastDriven.TryGetValue(vehicle, out var last) && now - last < SecondsUntilGone;

        (Vehicle, Vehicle, double) Share(Team team, Vehicle attacker, Vehicle guard, double now)
        {
            var goal = autoball.GoalOf(team);
            var ball = autoball.Ball ? autoball.Ball.Body.position : autoball.Arena.Middle;
            var behindBall = ball + (goal - ball).normalized * RoomBehindBall;
            var bots = lastDriven.Keys.Where(vehicle => IsDriving(vehicle, now) && autoball.TeamOf(vehicle) == team).ToArray();
            // Somebody has to go for it, even if nobody stays behind.
            attacker = Nearest(bots, behindBall, attacker);
            return (attacker, Nearest(bots.Where(vehicle => vehicle != attacker), goal, guard), now);
        }

        static Vehicle Nearest(IEnumerable<Vehicle> vehicles, Vector3 place, Vehicle before) =>
            vehicles.OrderBy(vehicle => Vector3.Distance(vehicle.transform.position, place) - (vehicle == before ? MetresToTakeOver : 0f)).FirstOrDefault();
    }
}
