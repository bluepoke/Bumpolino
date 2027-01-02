using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Swings the camera round for a moment when a Player whom it follows is about to win, and shows from the front how they
    /// cross the finish line between the confetti. Then hands the picture back to the Shared Zoom or the Chase View.
    /// </summary>
    [RequireComponent(typeof(SharedZoom))]
    // After the Shared Zoom and the Chase View, and before whatever is put on the screen beside a Vehicle.
    [DefaultExecutionOrder(50)]
    public sealed class FinishView : MonoBehaviour
    {
        const float SecondsBeforeLine = 1.4f;
        const float SecondsAfterLine = 1.8f;
        const float SecondsToSwingIn = 0.7f;
        const float SecondsToSwingBack = 0.9f;

        // Whoever stops right in front of the line gets the usual picture back.
        const float MostSecondsBeforeLine = 3f;
        const float SlowestApproach = 5f;

        const float MetresInFront = 17f;
        const float MetresAbove = 5.5f;
        const float MetresAboveGround = 4f;
        const float DownAngle = 12f;
        // So that both ends of the line stay in the picture even if the Vehicle drives along one edge.
        const float ShareOfWayAside = 0.35f;

        [SerializeField] Race race;

        SharedZoom zoom;
        Camera view;
        Vehicle winner;
        float secondsShown;
        float secondsSinceFinish;
        float share;

        // Degrees from the usual view to the one in front. Null before it begins.
        float? turn;

        /// <summary>From the beginning of the swing until the usual picture is back.</summary>
        public bool IsShowing => share > 0f || winner;

        void Awake()
        {
            zoom = GetComponent<SharedZoom>();
            view = GetComponent<Camera>();
        }

        void LateUpdate() => Follow(Time.deltaTime);

        /// <summary>Moves on by one frame, after the Shared Zoom and the Chase View.</summary>
        public void Follow(float deltaTime)
        {
            if (!IsShowing && !(winner = FindWinner())) return;

            secondsShown += deltaTime;
            var hasFinished = race.ProgressOf(winner).HasFinished;
            if (hasFinished) secondsSinceFinish += deltaTime;
            var isWanted = hasFinished ? secondsSinceFinish < SecondsAfterLine : secondsShown < MostSecondsBeforeLine && !HasSomebodyFinished;
            share = Mathf.MoveTowards(share, isWanted ? 1f : 0f, deltaTime / (isWanted ? SecondsToSwingIn : SecondsToSwingBack));
            if (share > 0f)
            {
                Swing(Mathf.SmoothStep(0f, 1f, share));
                return;
            }
            (winner, turn) = (null, null);
            secondsShown = secondsSinceFinish = 0f;
        }

        bool HasSomebodyFinished => race.Standings.Any(vehicle => race.ProgressOf(vehicle).HasFinished);

        /// <summary>Whoever leads and is about to cross the line for the last time, if the camera follows them.</summary>
        Vehicle FindWinner()
        {
            if (!race.Clock.IsRunning || HasSomebodyFinished) return null;
            var first = race.Standings.FirstOrDefault();
            if (!first || !zoom.Followed.Contains(first)) return null;

            var configuration = race.Configuration;
            // One more than those that are left may be missing, because a single one is forgiven.
            if (race.ProgressOf(first).CheckpointsPassed < configuration.Laps * configuration.Checkpoints - 1) return null;
            var line = race.Track.Checkpoints[0];
            var metres = Vector3.Dot(line.Position - first.transform.position, line.Forward);
            var speed = Vector3.Dot(first.GetComponent<Rigidbody>().linearVelocity, line.Forward);
            return metres > 0f && speed > SlowestApproach && metres < speed * SecondsBeforeLine ? first : null;
        }

        /// <summary>Goes around the Vehicle on the way there and back, so that it never leaves the picture.</summary>
        void Swing(float amount)
        {
            var pivot = winner.transform.position;
            var (from, to) = (new Pose(transform.position, transform.rotation), PoseInFront());
            var (start, end) = (from.rotation.eulerAngles, to.rotation.eulerAngles);
            // Always around the same side. From the Chase View it is half a turn, and the shorter way could change in the middle.
            var shortest = Mathf.DeltaAngle(start.y, end.y);
            turn = turn is { } last ? last + Mathf.DeltaAngle(last, shortest) : shortest;
            var rotation = Quaternion.Euler(Mathf.LerpAngle(start.x, end.x, amount), start.y + turn.Value * amount, 0f);
            var place = Vector3.Lerp(SeenFrom(from, pivot), SeenFrom(to, pivot), amount);
            transform.SetPositionAndRotation(pivot - rotation * place, rotation);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, zoom.FieldOfView, amount);
        }

        static Vector3 SeenFrom(Pose camera, Vector3 place) => Quaternion.Inverse(camera.rotation) * (place - camera.position);

        Pose PoseInFront()
        {
            var line = race.Track.Checkpoints[0];
            var forward = Vector3.ProjectOnPlane(line.Forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var offset = winner.transform.position - line.Position;
            var aside = Vector3.Dot(offset, right);
            // Through the Pit Lane it is too far from the road to see both.
            if (Mathf.Abs(aside) < race.Track.RoadWidth / 2f) aside *= ShareOfWayAside;
            var position = line.Position + forward * (Vector3.Dot(offset, forward) + MetresInFront * (zoom.Only ? CameraFrame.TimesFurther(view) : 1f)) + right * aside;
            position.y = winner.transform.position.y + MetresAbove;
            if (Ground.At(position) is { } ground) position.y = Mathf.Max(position.y, ground.point.y + MetresAboveGround);
            return new Pose(position, Quaternion.LookRotation(-forward) * Quaternion.Euler(DownAngle, 0f, 0f));
        }
    }
}
