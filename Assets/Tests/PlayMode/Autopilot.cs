using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>Steers a Vehicle towards a point ahead on a closed line and slows down for corners.</summary>
    sealed class Autopilot
    {
        readonly Vehicle vehicle;
        readonly Rigidbody body;
        readonly IReadOnlyList<Vector3> line;
        readonly float pace;

        /// <summary>The nearest point of the line. Counts on after a whole lap.</summary>
        public int Nearest { get; private set; }

        /// <param name="pace">Share of the speed that the line allows.</param>
        public Autopilot(Vehicle vehicle, IReadOnlyList<Vector3> line, float pace = 1f)
        {
            this.vehicle = vehicle;
            this.line = line;
            this.pace = pace;
            body = vehicle.GetComponent<Rigidbody>();
            Nearest = Enumerable.Range(0, line.Count).OrderBy(i => (line[i] - body.position).sqrMagnitude).First();
        }

        public VehicleInput Input()
        {
            while ((At(Nearest + 1) - body.position).sqrMagnitude < (At(Nearest) - body.position).sqrMagnitude) Nearest++;

            var angle = AngleTo(At(Nearest + 5 + (int)(vehicle.ForwardSpeed * 0.2f)));
            var bend = Mathf.Abs(AngleTo(At(Nearest + 8 + (int)(vehicle.ForwardSpeed * 0.7f))));
            var speed = Mathf.Lerp(24f, 11f, bend / 60f) * pace;
            return new VehicleInput
            {
                Steer = Mathf.Clamp(angle / 20f, -1f, 1f),
                Throttle = Mathf.Clamp((speed - vehicle.ForwardSpeed) / 2f, -1f, 1f)
            };
        }

        Vector3 At(int point) => line[point % line.Count];

        float AngleTo(Vector3 target) => Vector3.SignedAngle(
            Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up), Vector3.ProjectOnPlane(target - body.position, Vector3.up), Vector3.up);
    }
}
