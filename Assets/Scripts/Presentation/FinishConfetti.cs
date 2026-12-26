using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Throws confetti in the colour of its Player Marker for every Vehicle that finishes: from both ends of the finish
    /// line and around the Vehicle. The winner gets most of it.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class FinishConfetti : MonoBehaviour
    {
        const int PiecesPerBurst = 60;
        const int PiecesPerBurstForWinner = 200;
        const float ShareInOwnColour = 0.65f;

        static readonly Color[] OtherColours = { Color.white, new Color(1f, 0.84f, 0.3f) };

        [SerializeField] Race race;

        readonly HashSet<Vehicle> celebrated = new HashSet<Vehicle>();
        ParticleSystem pieces;

        void Awake() => pieces = GetComponent<ParticleSystem>();

        void LateUpdate()
        {
            foreach (var vehicle in race.Standings)
            {
                var progress = race.ProgressOf(vehicle);
                if (progress.HasFinished && celebrated.Add(vehicle)) Celebrate(vehicle, progress.FinishPosition == 1);
            }
        }

        void Celebrate(Vehicle vehicle, bool isWinner)
        {
            var count = isWinner ? PiecesPerBurstForWinner : PiecesPerBurst;
            var colour = vehicle.GetComponent<MarkerBearer>().Marker.Colour;
            var line = race.Track.Checkpoints[0];
            foreach (var side in new[] { -1f, 1f })
            {
                var end = line.Position + line.Right * (side * race.Track.RoadWidth / 2f);
                Throw(count, end + Vector3.up * 0.5f, line.Right * (-side * 5f) + line.Forward * 3f + Vector3.up * 11f, 7f, colour);
            }
            // Flies along for a while.
            var velocity = vehicle.GetComponent<Rigidbody>().linearVelocity;
            Throw(count, vehicle.transform.position + Vector3.up, velocity * 0.8f + Vector3.up * 8f, 6f, colour);
        }

        /// <summary>Throws some up from a place, to be called again and again.</summary>
        public void Celebrate(Vector3 place, Color colour) => Throw(PiecesPerBurst, place, Vector3.up * 9f, 5f, colour);

        void Throw(int count, Vector3 place, Vector3 velocity, float spread, Color colour)
        {
            for (var i = 0; i < count; i++)
                pieces.Emit(new ParticleSystem.EmitParams
                {
                    position = place,
                    velocity = velocity * Random.Range(0.5f, 1.15f) + Random.insideUnitSphere * spread,
                    rotation3D = Random.insideUnitSphere * 180f,
                    angularVelocity3D = Random.insideUnitSphere * 540f,
                    startLifetime = Random.Range(2f, 3.6f),
                    startSize3D = new Vector3(Random.Range(0.22f, 0.34f), Random.Range(0.32f, 0.5f), 1f),
                    startColor = Random.value < ShareInOwnColour ? colour : OtherColours[Random.Range(0, OtherColours.Length)]
                }, 1);
        }
    }
}
