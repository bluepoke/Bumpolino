using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Gives every Player on this PC who has missed a Checkpoint a guide back to it.</summary>
    public sealed class MissedCheckpoints : MonoBehaviour
    {
        [SerializeField] Race race;
        [SerializeField] Track track;
        [SerializeField] LocalPlayers players;
        [SerializeField] CheckpointGuide guidePrefab;

        readonly List<CheckpointGuide> guides = new List<CheckpointGuide>();

        void LateUpdate()
        {
            for (var i = guides.Count; i < players.Vehicles.Count; i++) guides.Add(Instantiate(guidePrefab, transform));

            var missed = players.Vehicles.Select(MissedBy).ToArray();
            for (var i = 0; i < guides.Count; i++)
            {
                guides[i].gameObject.SetActive(missed[i] != null);
                if (!(missed[i] is { } checkpoint)) continue;
                // Those who look for the same one get their marks side by side.
                var number = missed.Take(i).Count(other => other == checkpoint);
                guides[i].LeadTo(track, checkpoint, players.Vehicles[i], number, missed.Count(other => other == checkpoint));
            }
        }

        int? MissedBy(Vehicle vehicle) =>
            race.Clock.Phase != RacePhase.Over && race.ProgressOf(vehicle).HasMissedCheckpoint ? race.NextCheckpointOf(vehicle) : null;
    }
}
