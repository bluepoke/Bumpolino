using System.Collections.Generic;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>
    /// What a Player sits in after they are out of a Knockout. It hovers in front of a Vehicle that is still in and drops tomatoes,
    /// but it has no body, so that nothing can collide with it and it is no part of what a network game predicts. The Race lets it
    /// move on, so only on the Host. Everything else about it follows from its state.
    /// </summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class Balloon : MonoBehaviour
    {
        // m in front of a Vehicle at rest, and how much further that is, in seconds at its speed.
        const float LeastAhead = 5f;
        const float SecondsAhead = 0.35f;

        // The same for a tomato. Whoever drives on as before is hit, as it goes on with the Balloon while it falls.
        const float LeastAheadToLand = 2f;

        // m to each side that the wind carries it, so that a good moment has to be found.
        const float Drift = 3.2f;
        const float SecondsOfDrift = 4f;

        // So that Balloons in front of the same Vehicle are apart. In turns for each Player Marker.
        const float DriftApart = 0.38f;

        const float RoomToEdge = 1.2f;

        // m from the middle of a Vehicle to its side and to its front, with some of the tomato.
        const float HalfWidth = 1.05f + 0.5f;
        const float HalfLength = 1.9f + 0.5f;

        // m
        const float HighestHit = 2.5f;

        [SerializeField] Tomato tomato;

        readonly List<(int marker, bool isNeighbour)> stillIn = new List<(int, bool)>();
        Vehicle vehicle;
        Race race;
        Tomato falling;
        Vehicle lastAbove;
        int? nearest;

        public BalloonState State { get; private set; }

        /// <summary>Whether its Player sits in it.</summary>
        public bool IsThere => State.IsThere && vehicle.IsOut;

        /// <summary>The Vehicle that it hovers in front of. None as long as it is not there.</summary>
        public Vehicle Above => IsThere ? race.VehicleWith(State.Above) : null;

        /// <summary>From 0 right after a tomato was dropped to 1 when the next one is ready.</summary>
        public float ShareOfTomato => BalloonRules.ShareOfTomato(State, (float)race.SecondsSinceGreen);

        /// <summary>Until the next tomato is ready.</summary>
        public float SecondsToTomato => Mathf.Max(0f, State.ReadyAt - (float)race.SecondsSinceGreen);

        /// <summary>The ground below it. Only as long as it is there.</summary>
        public Vector3 Place => PlaceAhead(LeastAhead, SecondsAhead).point;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            race = FindAnyObjectByType<Contest>() as Race;
        }

        /// <summary>Takes over what the Host knows.</summary>
        public void Accept(BalloonState state) => State = state;

        /// <summary>Lets its Player steer it and drop tomatoes. Only for whoever decides that, once per step.</summary>
        /// <param name="canSteer">Not any more once the Knockout is over.</param>
        /// <returns>How many Drivers a tomato has hit in this step.</returns>
        internal int Step(bool canSteer)
        {
            var input = canSteer ? vehicle.Input : default;
            var now = (float)race.SecondsSinceGreen;
            stillIn.Clear();
            foreach (var other in race.StillIn) stillIn.Add((race.MarkerOf(other), race.AreAtSamePC(vehicle, other)));
            bool drops;
            (State, drops) = BalloonRules.Step(State, input.Steer, input.UsePowerUp, stillIn, now);
            if (drops)
            {
                var (point, up) = PlaceAhead(LeastAheadToLand, BalloonRules.SecondsOfFall);
                falling = Instantiate(tomato, point, Quaternion.FromToRotation(Vector3.up, up));
                falling.Drop(now, race.MarkerOf(vehicle));
            }
            if (!falling || !falling.HasLanded) return 0;
            var hits = 0;
            foreach (var other in race.StillIn)
                if (IsHit(other, falling.transform.position))
                {
                    other.TakeTomato();
                    hits++;
                }
            falling = null;
            return hits;
        }

        /// <summary>Whether there is a Driver whom a tomato at this place hits.</summary>
        static bool IsHit(Vehicle other, Vector3 place)
        {
            if (other.IsDriverless || other.GetComponent<PowerUps>().State.IsShielded) return false;
            var body = other.GetComponent<Rigidbody>();
            var offset = Quaternion.Inverse(body.rotation) * (place - body.position) / other.Size;
            return Mathf.Abs(offset.x) < HalfWidth && Mathf.Abs(offset.z) < HalfLength && Mathf.Abs(offset.y) < HighestHit;
        }

        /// <summary>A place on the road in front of the Vehicle, where the wind has carried the Balloon to.</summary>
        /// <param name="least">m from the middle of a Vehicle at rest.</param>
        /// <param name="seconds">How much further it is, at the speed of the Vehicle.</param>
        (Vector3 point, Vector3 up) PlaceAhead(float least, float seconds)
        {
            var above = Above;
            if (above != lastAbove) nearest = null;
            lastAbove = above;
            var body = above.GetComponent<Rigidbody>();
            var track = race.Track;
            var point = track.NearestPoint(body.position, nearest);
            nearest = point;
            var forward = track.ForwardAt(point);
            var speed = Mathf.Max(0f, Vector3.Dot(body.linearVelocity, forward));
            var ahead = Vector3.Dot(body.position - track.CentreLine[point], forward) + least + speed * seconds;
            var turns = (float)(race.SecondsSinceGreen / SecondsOfDrift % 1d) + DriftApart * race.MarkerOf(vehicle);
            var mostBeside = track.RoadWidth / 2f - RoomToEdge;
            var beside = Mathf.Clamp(Mathf.Clamp(track.LaneOf(body.position, point), -mostBeside, mostBeside) + Drift * Mathf.Sin(turns * 2f * Mathf.PI), -mostBeside, mostBeside);
            var road = track.PoseAt(Mathf.Repeat(point + ahead, track.Length), beside);
            return Ground.At(road.position) is { } ground ? (ground.point, ground.normal) : (road.position, road.rotation * Vector3.up);
        }
    }
}
