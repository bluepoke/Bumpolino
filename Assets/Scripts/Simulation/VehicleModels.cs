using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>All Vehicle Models there are, in the order in which Players leaf through them.</summary>
    [CreateAssetMenu(menuName = "Bumpolino/Vehicle Models")]
    public sealed class VehicleModels : ScriptableObject
    {
        [SerializeField] VehicleModel[] models;

        public IReadOnlyList<VehicleModel> All => models;

        /// <summary>The one so many further on. After the last one comes the first one again.</summary>
        public VehicleModel After(VehicleModel model, int steps) =>
            models[(Array.IndexOf(models, model) + steps + models.Length) % models.Length];
    }
}
