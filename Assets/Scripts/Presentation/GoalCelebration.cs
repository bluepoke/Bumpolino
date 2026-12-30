using System.Collections;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Celebrates every Goal in Autoball: the horn of the stadium sounds, confetti in the colour of the scoring Team flies up from
    /// both posts of the Goal that the Ball is in, and the Spectators cheer.
    /// </summary>
    public sealed class GoalCelebration : MonoBehaviour
    {
        const int Volleys = 5;
        const float SecondsBetweenVolleys = 0.3f;

        // m
        const float OutsideOfPosts = 1.5f;

        [SerializeField] Autoball autoball;
        [SerializeField] FinishConfetti confetti;
        [SerializeField] Spectators spectators;
        [SerializeField, Tooltip("Has the colour of the Team")] Material stripes;
        [SerializeField, Tooltip("Has the colour of the Team")] Material dots;

        Loudspeaker loudspeaker;
        int ofStripes;
        int ofDots;

        void Awake() => loudspeaker = FindAnyObjectByType<Loudspeaker>();

        void LateUpdate()
        {
            Watch(Team.Stripes, ref ofStripes);
            Watch(Team.Dots, ref ofDots);
        }

        /// <summary>A network game can go back a little to correct a prediction, but no Goal is celebrated twice. Nor are those that a PC only hears of long after they happened.</summary>
        void Watch(Team team, ref int celebrated)
        {
            var goals = autoball.Game.GoalsOf(team);
            if (goals <= celebrated) return;
            celebrated = goals;
            if (autoball.Game.Stage != AutoballStage.Cheering) return;
            if (loudspeaker) loudspeaker.Play(Sound.StadiumHorn);
            spectators.CheerAtGoal(team);
            StartCoroutine(ThrowConfetti(team));
        }

        IEnumerator ThrowConfetti(Team team)
        {
            var colour = (team == Team.Stripes ? stripes : dots).color;
            var line = autoball.GoalOf(team == Team.Stripes ? Team.Dots : Team.Stripes);
            var toPost = Vector3.forward * (autoball.Arena.Goals.x / 2f + OutsideOfPosts);
            for (var volley = 0; volley < Volleys; volley++)
            {
                if (loudspeaker && volley < 2) loudspeaker.PlayAnyway(Sound.ConfettiCannon, null, 0.7f, 1f + 0.06f * volley);
                foreach (var post in new[] { line - toPost, line + toPost }) confetti.Celebrate(post + Vector3.up, colour);
                yield return new WaitForSeconds(SecondsBetweenVolleys);
            }
        }
    }
}
