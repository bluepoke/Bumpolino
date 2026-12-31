using System.Collections;
using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Throws confetti in the colour of its Player Marker around every Vehicle that finishes. Only for the winner two
    /// cannons fire more of it from both ends of the finish line. Nobody finishes in a Derby, so there it only celebrates who
    /// has won a Cup.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class FinishConfetti : MonoBehaviour
    {
        const int PiecesPerBurst = 60;
        const int PiecesPerBurstForWinner = 200;
        const float ShareInOwnColour = 0.65f;
        const float SecondsBetweenCannons = 0.35f;
        const float DifferenceInPitch = 0.06f;

        static readonly Color[] OtherColours = { Color.white, new Color(1f, 0.84f, 0.3f) };

        [SerializeField] Contest race;

        readonly HashSet<Vehicle> celebrated = new HashSet<Vehicle>();
        ParticleSystem pieces;
        Loudspeaker loudspeaker;

        void Awake()
        {
            pieces = GetComponent<ParticleSystem>();
            loudspeaker = FindAnyObjectByType<Loudspeaker>();
        }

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
            var colour = vehicle.GetComponent<MarkerBearer>().Marker.Colour;
            if (isWinner && race is Race { Track: var track }) StartCoroutine(FireCannons(track, colour));
            // Flies along for a while.
            var velocity = vehicle.GetComponent<Rigidbody>().linearVelocity;
            Throw(isWinner ? PiecesPerBurstForWinner : PiecesPerBurst, vehicle.transform.position + Vector3.up, velocity * 0.8f + Vector3.up * 8f, 6f, colour);
        }

        /// <summary>One at either end of the finish line, shortly after one another.</summary>
        IEnumerator FireCannons(Track track, Color colour)
        {
            var line = track.Checkpoints[0];
            foreach (var side in new[] { -1f, 1f })
            {
                if (side > 0f) yield return new WaitForSeconds(SecondsBetweenCannons);
                var end = line.Position + line.Right * (side * track.RoadWidth / 2f);
                Throw(PiecesPerBurstForWinner, end + Vector3.up * 0.5f, line.Right * (-side * 5f) + line.Forward * 3f + Vector3.up * 11f, 7f, colour);
                // Not quite the same, so that they are heard as two.
                if (loudspeaker) loudspeaker.PlayAnyway(Sound.ConfettiCannon, null, 1f, 1f - side * DifferenceInPitch);
            }
        }

        /// <summary>Throws some up from a place, to be called again and again.</summary>
        public void Celebrate(Vector3 place, Color colour) => Throw(PiecesPerBurst, place, Vector3.up * 9f, 5f, colour);

        void Throw(int count, Vector3 place, Vector3 velocity, float spread, Color colour)
        {
            for (var i = 0; i < count; i++)
                pieces.LetOutOne(new ParticleSystem.EmitParams
                {
                    position = place,
                    velocity = velocity * Random.Range(0.5f, 1.15f) + Random.insideUnitSphere * spread,
                    rotation3D = Random.insideUnitSphere * 180f,
                    angularVelocity3D = Random.insideUnitSphere * 540f,
                    startLifetime = Random.Range(2f, 3.6f),
                    startSize3D = new Vector3(Random.Range(0.22f, 0.34f), Random.Range(0.32f, 0.5f), 1f),
                    startColor = Random.value < ShareInOwnColour ? colour : OtherColours[Random.Range(0, OtherColours.Length)]
                });
        }
    }
}
