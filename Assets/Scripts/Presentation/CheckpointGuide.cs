using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows one Player the Checkpoint that they have missed: an arch over it with their Player Marker and an
    /// arrow above their Vehicle that points there.
    /// </summary>
    public sealed class CheckpointGuide : MonoBehaviour
    {
        const int PiecesOfArch = 32;
        const int SidesOfArch = 8;
        const float ArchHeight = 5f;
        const float ArchThickness = 0.28f;

        // m between the marks of several Players at the same Checkpoint, along the road and across it.
        const float MetresBetweenArches = 0.9f;
        const float MetresBetweenSigns = 3.4f;
        const float SignAboveArch = 1.5f;

        const float ArrowHeight = 4.2f;
        const float ArrowSwing = 0.35f;

        // In the Chase View. From that low it would only be seen from the side, and it must not hide the road.
        const float ArrowHeightInChase = 4.6f;
        const float ArrowSizeInChase = 0.6f;
        const float TurnedUpInChase = 50f;

        const float SwingsPerSecond = 1.5f;

        static readonly int ColourId = Shader.PropertyToID("_BaseColor");
        static readonly int SymbolId = Shader.PropertyToID("_BaseMap");

        [SerializeField] MeshFilter arch;
        [SerializeField, Tooltip("Turns to the camera")] Transform sign;
        [SerializeField] Renderer symbol;
        [SerializeField, Tooltip("Points along its z axis")] Transform arrow;
        [SerializeField, Tooltip("Get the colour of the Player")] Renderer[] coloured;

        // m from the origin of the arrow to its edges: to the sides, back and ahead.
        const float ArrowReach = 1.65f;
        const float ArrowReachBack = 1.55f;
        const float ArrowReachAhead = 2.1f;

        (int checkpoint, int number, int count)? shown;
        PlayerView view;
        Vector3 middleOfSwing;

        /// <summary>The number of the Checkpoint that it leads to.</summary>
        public int Checkpoint => shown?.checkpoint ?? -1;

        /// <param name="number">Which of the guides to this Checkpoint it is, from 0.</param>
        /// <param name="count">How many guides lead to this Checkpoint.</param>
        /// <param name="view">The only one that shows it.</param>
        public void LeadTo(Track track, int checkpoint, Vehicle vehicle, int number, int count, PlayerView view)
        {
            this.view = view;
            view.Claim(gameObject);
            if (shown != (checkpoint, number, count))
            {
                shown = (checkpoint, number, count);
                Wear(vehicle.GetComponent<MarkerBearer>().Marker);
                Build(track, checkpoint, number, count);
            }
            if (view.Camera) sign.rotation = view.Camera.transform.rotation;
            PointTo(track.Checkpoints[checkpoint], vehicle);
        }

        /// <summary>What the arrow takes up on the screen while it swings, in pixels. Null if this view doesn't show it.</summary>
        public Rect? ArrowOnScreen(Vector2 screen, PlayerView from)
        {
            if (!isActiveAndEnabled || from != view) return null;
            var (lowest, highest) = (Vector2.positiveInfinity, Vector2.negativeInfinity);
            foreach (var across in new[] { -ArrowReach, ArrowReach })
                foreach (var along in new[] { -ArrowReachBack - ArrowSwing, ArrowReachAhead + ArrowSwing })
                {
                    var place = from.Camera.WorldToViewportPoint(middleOfSwing + arrow.rotation * new Vector3(across, 0f, along) * arrow.localScale.x);
                    if (place.z <= 0f) return null;
                    var corner = Elements.OnScreen(screen, from.Camera, place);
                    (lowest, highest) = (Vector2.Min(lowest, corner), Vector2.Max(highest, corner));
                }
            return Rect.MinMaxRect(lowest.x, lowest.y, highest.x, highest.y);
        }

        void OnDestroy() => Destroy(arch.sharedMesh);

        void PointTo(Checkpoint checkpoint, Vehicle vehicle)
        {
            var place = vehicle.transform.position;
            var isChased = ChaseView.SeenFromBehind == vehicle;
            var way = Vector3.ProjectOnPlane(checkpoint.Position - place, Vector3.up);
            var direction = way == Vector3.zero ? checkpoint.Forward : way.normalized;
            var swing = Mathf.Sin(Time.time * SwingsPerSecond * 2f * Mathf.PI) * ArrowSwing;
            middleOfSwing = place + Vector3.up * (isChased ? ArrowHeightInChase * vehicle.Size : ArrowHeight);
            // Towards the camera.
            var turn = isChased ? Quaternion.AngleAxis(-TurnedUpInChase, view.Camera.transform.right) : Quaternion.identity;
            arrow.localScale = Vector3.one * (isChased ? ArrowSizeInChase : 1f);
            arrow.SetPositionAndRotation(middleOfSwing + turn * direction * swing, turn * Quaternion.LookRotation(direction));
        }

        void Wear(PlayerMarker marker)
        {
            var colour = new MaterialPropertyBlock();
            foreach (var part in coloured)
            {
                var strength = part.sharedMaterial.GetColor(ColourId).a;
                colour.SetColor(ColourId, new Color(marker.Colour.r, marker.Colour.g, marker.Colour.b, strength));
                part.SetPropertyBlock(colour);
            }
            var picture = new MaterialPropertyBlock();
            picture.SetTexture(SymbolId, marker.Symbol);
            symbol.SetPropertyBlock(picture);
        }

        void Build(Track track, int missed, int number, int count)
        {
            var checkpoint = track.Checkpoints[missed];
            Destroy(arch.sharedMesh);
            var forward = checkpoint.Forward * (number * MetresBetweenArches);
            var road = Ground.At(checkpoint.Position + forward);
            var left = Ground.Beside(road, checkpoint.LeftEnd + forward, Bridge.LevelApart).point;
            var right = Ground.Beside(road, checkpoint.RightEnd + forward, Bridge.LevelApart).point;
            var height = ArchHeight;
            if (track.RoomBeneathRoof(track.PointOf(missed)) is { } room)
            {
                // Between the walls and below the Roof.
                var foot = checkpoint.Right * (track.RoadWidth / 2f - ArchThickness);
                (left, right) = (checkpoint.Position + forward - foot, checkpoint.Position + forward + foot);
                height = room - 2f * ArchThickness;
            }
            arch.sharedMesh = Arch(left, right, height);
            var beside = (number - (count - 1) / 2f) * MetresBetweenSigns;
            sign.position = (left + right) / 2f + checkpoint.Right * beside + Vector3.up * (ArchHeight + SignAboveArch);
        }

        /// <summary>A bent tube from one foot to the other, steep at the sides and flat on top.</summary>
        static Mesh Arch(Vector3 left, Vector3 right, float height)
        {
            var middle = new Vector3[PiecesOfArch + 1];
            for (var i = 0; i <= PiecesOfArch; i++)
            {
                var angle = i * Mathf.PI / PiecesOfArch;
                var across = -Mathf.Sign(Mathf.Cos(angle)) * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle)), 0.6f);
                middle[i] = Vector3.Lerp(left, right, (across + 1f) / 2f) + Vector3.up * (height * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(angle)), 0.6f));
            }

            var along = Vector3.Cross(right - left, Vector3.up).normalized;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (var i = 0; i <= PiecesOfArch; i++)
            {
                var direction = (middle[Mathf.Min(i + 1, PiecesOfArch)] - middle[Mathf.Max(i - 1, 0)]).normalized;
                var outwards = Vector3.Cross(direction, along);
                for (var side = 0; side < SidesOfArch; side++)
                {
                    var angle = -side * 2f * Mathf.PI / SidesOfArch;
                    vertices.Add(middle[i] + (along * Mathf.Cos(angle) + outwards * Mathf.Sin(angle)) * ArchThickness);
                    if (i == PiecesOfArch) continue;
                    var next = (side + 1) % SidesOfArch;
                    var (a, b, c, d) = (i * SidesOfArch + side, i * SidesOfArch + next, (i + 1) * SidesOfArch + side, (i + 1) * SidesOfArch + next);
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            }
            var mesh = new Mesh { name = "Arch", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
