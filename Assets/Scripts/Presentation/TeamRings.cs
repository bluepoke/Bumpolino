using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lays a ring around every Vehicle in Autoball and puts a pennant on it, both in the colour and the pattern of its Team.
    /// So the Vehicles of a Team belong together from any distance, and also for those who can't tell the colours apart.
    /// </summary>
    // After the camera has moved, because the pennants turn towards it.
    [DefaultExecutionOrder(110)]
    public sealed class TeamRings : MonoBehaviour
    {
        // m
        const float RepeatOfRing = 1.5f;

        static readonly int SizeId = Shader.PropertyToID("_Size");
        static readonly int RepeatId = Shader.PropertyToID("_Repeat");

        [SerializeField] Autoball autoball;
        [SerializeField] FuelRing ringPrefab;
        [SerializeField, Tooltip("With the pattern of the Team")] Material stripes;
        [SerializeField, Tooltip("With the pattern of the Team")] Material dots;

        readonly Dictionary<Vehicle, (FuelRing ring, TeamPennant pennant)> signs = new Dictionary<Vehicle, (FuelRing, TeamPennant)>();

        // m
        const float NearestPennant = 11f;

        void LateUpdate()
        {
            if (!Camera.main) return;
            foreach (var vehicle in autoball.Standings)
            {
                if (!vehicle) continue;
                if (!signs.TryGetValue(vehicle, out var sign)) signs[vehicle] = sign = (Instantiate(ringPrefab, transform), new TeamPennant(transform));
                var team = autoball.TeamOf(vehicle) == Team.Stripes ? stripes : dots;
                var place = Highlights.PlaceOf(vehicle);
                ShowRing(sign.ring, place, team);
                if (Highlights.AreShown && Vector3.Distance(place.Place, Camera.main.transform.position) < NearestPennant) sign.pennant.Hide();
                else sign.pennant.Show(place, team, Camera.main);
            }
        }

        void OnDestroy()
        {
            foreach (var (_, pennant) in signs.Values) pennant.Remove();
        }

        static void ShowRing(FuelRing ring, RecordedVehicle vehicle, Material team)
        {
            var radius = FuelRing.Radius * vehicle.Size;
            ring.Lay(vehicle.Place, Vector3.forward, radius);
            var length = 2f * Mathf.PI * radius;
            // The pattern has to fit all the way round.
            var look = new MaterialPropertyBlock();
            look.SetVector(SizeId, new Vector2(length, FuelRing.Width));
            look.SetVector(RepeatId, new Vector2(length / Mathf.Round(length / RepeatOfRing), FuelRing.Width));
            var renderer = ring.GetComponent<Renderer>();
            renderer.sharedMaterial = team;
            renderer.SetPropertyBlock(look);
        }
    }
}
