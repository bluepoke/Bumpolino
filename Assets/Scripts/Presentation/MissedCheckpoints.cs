using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Gives every Player on this PC who has missed a Checkpoint a guide back to it.</summary>
    // After the cameras have moved, because the signs turn to them.
    [DefaultExecutionOrder(100)]
    public sealed class MissedCheckpoints : MonoBehaviour
    {
        [SerializeField] Race race;
        [SerializeField] Track track;
        [SerializeField] LocalPlayers players;
        [SerializeField] CheckpointGuide guidePrefab;

        readonly List<CheckpointGuide> guides = new List<CheckpointGuide>();

        /// <summary>What the arrows in this view take up on the screen, in pixels.</summary>
        public IEnumerable<Rect> ArrowsOnScreen(Vector2 screen, PlayerView view) =>
            guides.Select(guide => guide.ArrowOnScreen(screen, view)).Where(place => place.HasValue).Select(place => place.Value);

        void LateUpdate()
        {
            for (var i = guides.Count; i < players.Vehicles.Count; i++) guides.Add(Instantiate(guidePrefab, transform));

            var missed = players.Vehicles.Select(MissedBy).ToArray();
            for (var i = 0; i < guides.Count; i++)
            {
                guides[i].gameObject.SetActive(missed[i] != null);
                if (!(missed[i] is { } checkpoint)) continue;
                // Those who look for the same one in the same view get their marks side by side.
                var view = SplitScreen.ViewOf(players.Vehicles[i]);
                var together = Enumerable.Range(0, guides.Count).Where(other => missed[other] == checkpoint && SplitScreen.ViewOf(players.Vehicles[other]) == view).ToList();
                guides[i].LeadTo(track, checkpoint, players.Vehicles[i], together.IndexOf(i), together.Count, view);
            }
        }

        int? MissedBy(Vehicle vehicle) =>
            race.Clock.Phase != RacePhase.Over && race.ProgressOf(vehicle).HasMissedCheckpoint ? race.DueCheckpointOf(vehicle) : null;
    }
}
