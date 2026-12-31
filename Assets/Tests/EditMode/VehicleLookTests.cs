using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>The shapes and the materials of the Vehicles.</summary>
    [TestFixture("Buggy"), TestFixture("Mini"), TestFixture("Pickup"), TestFixture("Sports Car"), TestFixture("Bumper Car")]
    public class VehicleLookTests
    {
        readonly string model;
        GameObject vehicle;

        public VehicleLookTests(string model) => this.model = model;

        [SetUp]
        public void PutUpVehicle() => vehicle = PutUp(model);

        internal static GameObject PutUp(string model)
        {
            var vehicle = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Vehicle.prefab"));
            vehicle.GetComponent<VehicleLook>().Show(AssetDatabase.LoadAssetAtPath<VehicleModel>($"Assets/Vehicles/{model}.asset"));
            return vehicle;
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(vehicle);

        [Test]
        public void The_bodywork_is_shiny_paint()
        {
            var paint = vehicle.transform.Find("Look/Body").GetComponent<Renderer>().sharedMaterial;
            Assert.That(paint.GetFloat("_Reflectivity"), Is.GreaterThan(0f));
        }

        [Test]
        public void All_shaders_work()
        {
            foreach (var material in vehicle.GetComponentsInChildren<Renderer>(true).SelectMany(part => part.sharedMaterials))
            {
                Assert.That(material, Is.Not.Null);
                Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False, material.name);
            }
        }

        [Test]
        public void Only_what_is_at_the_front_or_the_rear_shines_at_night()
        {
            var lamps = vehicle.transform.Find("Look/Lamps").GetComponent<MeshFilter>().sharedMesh;
            // The sports car has none.
            if (!lamps) return;
            Assert.That(lamps.vertices.Min(corner => Mathf.Abs(corner.z)), Is.GreaterThan(0.5f));
        }

        [Test]
        public void The_roof_is_open_above_the_Driver()
        {
            var driver = vehicle.transform.Find("Look/Driver");
            var helmet = driver.Find("Head/Helmet").GetComponent<Renderer>().bounds;
            // Shapes as detailed as these only work on something that physics does not move.
            vehicle.GetComponent<Rigidbody>().isKinematic = true;
            foreach (var part in vehicle.transform.Find("Look").GetComponentsInChildren<MeshFilter>())
                if (!part.transform.IsChildOf(driver)) part.gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();

            for (var x = -0.8f; x <= 0.8f; x += 0.4f)
                for (var z = -0.8f; z <= 0.8f; z += 0.4f)
                {
                    var above = helmet.center + new Vector3(helmet.extents.x * x, 5f, helmet.extents.z * z);
                    var covered = Physics.RaycastAll(above, Vector3.down, 5f).Where(hit => hit.collider is MeshCollider).Select(hit => hit.collider.name);
                    Assert.That(covered, Is.Empty);
                }
        }

        [Test]
        public void Only_the_sports_car_has_open_wheels_and_the_Driver_in_the_middle()
        {
            var isSportsCar = model == "Sports Car";
            var look = vehicle.transform.Find("Look");
            Assert.That(Mathf.Abs(look.Find("Driver").localPosition.x) < 0.01f, Is.EqualTo(isSportsCar));

            vehicle.GetComponent<Rigidbody>().isKinematic = true;
            look.Find("Body").gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            foreach (var wheel in new[] { "Wheel Front Left", "Wheel Front Right", "Wheel Rear Left", "Wheel Rear Right" })
            {
                var wheelPlace = vehicle.transform.Find(wheel).position;
                var above = new Vector3(wheelPlace.x * 0.85f, 5f, wheelPlace.z);
                var covered = Physics.RaycastAll(above, Vector3.down, 5f).Any(hit => hit.collider is MeshCollider);
                Assert.That(covered, Is.EqualTo(!isSportsCar), wheel);
            }
        }

        [Test]
        public void The_look_matches_what_can_be_hit()
        {
            var hull = new Bounds(Vector3.zero, new Vector3(2.1f, 0f, 3.8f));
            foreach (var part in vehicle.transform.Find("Look").GetComponentsInChildren<MeshRenderer>())
            {
                var bounds = part.bounds;
                Assert.That(Mathf.Max(bounds.max.x, -bounds.min.x), Is.LessThan(hull.extents.x + 0.2f), part.name);
                Assert.That(Mathf.Max(bounds.max.z, -bounds.min.z), Is.LessThan(hull.extents.z + 0.2f), part.name);
            }
            var body = vehicle.transform.Find("Look/Body").GetComponent<Renderer>().bounds;
            Assert.That(body.size.x, Is.EqualTo(hull.size.x).Within(0.25f));
            Assert.That(body.size.z, Is.EqualTo(hull.size.z).Within(0.25f));
        }
    }
}
