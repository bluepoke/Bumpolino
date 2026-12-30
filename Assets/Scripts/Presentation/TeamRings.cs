using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lays a ring in the colour of its Team around every Vehicle in Autoball.</summary>
    public sealed class TeamRings : MonoBehaviour
    {
        [SerializeField] Autoball autoball;
        [SerializeField] FuelRing ringPrefab;
        [SerializeField] Color stripes = new Color(1f, 0.5f, 0.1f);
        [SerializeField] Color dots = new Color(0.2f, 0.45f, 1f);

        readonly Dictionary<Vehicle, FuelRing> rings = new Dictionary<Vehicle, FuelRing>();

        void LateUpdate()
        {
            foreach (var vehicle in autoball.Standings)
            {
                if (!vehicle) continue;
                if (!rings.TryGetValue(vehicle, out var ring)) ring = rings[vehicle] = Instantiate(ringPrefab, transform);
                ring.Show(vehicle.transform.position, Vector3.forward, FuelRing.Radius * vehicle.Size, autoball.TeamOf(vehicle) == Team.Stripes ? stripes : dots);
            }
        }
    }
}
