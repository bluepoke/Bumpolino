using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>The shapes and the materials of the Vehicles.</summary>
    [TestFixtureSource(nameof(Models))]
    public class VehicleLookTests
    {
        /// <summary>The names of all Vehicle Models.</summary>
        internal static readonly string[] Models = { "Buggy", "Mini", "Pickup", "Sports Car", "Bumper Car", "Tractor", "Ice Cream Van", "Fire Engine" };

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
        public void Only_the_sports_car_has_open_wheels_and_the_tractor_in_front_and_in_both_the_Driver_is_in_the_middle()
        {
            var isSportsCar = model == "Sports Car";
            var isTractor = model == "Tractor";
            var look = vehicle.transform.Find("Look");
            Assert.That(Mathf.Abs(look.Find("Driver").localPosition.x) < 0.01f, Is.EqualTo(isSportsCar || isTractor));

            vehicle.GetComponent<Rigidbody>().isKinematic = true;
            look.Find("Body").gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            foreach (var wheel in new[] { "Wheel Front Left", "Wheel Front Right", "Wheel Rear Left", "Wheel Rear Right" })
            {
                var wheelPlace = vehicle.transform.Find(wheel).position;
                var above = new Vector3(wheelPlace.x * 0.85f, 5f, wheelPlace.z);
                var covered = Physics.RaycastAll(above, Vector3.down, 5f).Any(hit => hit.collider is MeshCollider);
                Assert.That(covered, Is.EqualTo(!isSportsCar && !(isTractor && wheel.Contains("Front"))), wheel);
            }
        }

        /// <summary>The camera looks down the least when the Players are close together.</summary>
        [Test]
        public void The_Driver_and_the_symbol_are_easy_to_see_from_the_camera_whichever_way_it_drives([Values(42f, 62f)] float down)
        {
            vehicle.GetComponent<Rigidbody>().isKinematic = true;
            foreach (var part in vehicle.transform.Find("Look").GetComponentsInChildren<MeshFilter>()) part.gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            var helmet = vehicle.transform.Find("Look/Driver/Head/Helmet").GetComponent<Collider>();
            var bodywork = vehicle.transform.Find("Look/Body").GetComponent<Collider>();
            var symbol = vehicle.transform.TransformPoint(0f, 0.5f, bodywork.GetComponent<Renderer>().sharedMaterial.GetFloat("_SymbolMiddle"));

            const int directions = 24;
            var hidden = 0;
            for (var i = 0; i < directions; i++)
            {
                var view = Quaternion.Euler(down, i * 360f / directions, 0f);
                Assert.That(Seen(view, helmet.bounds.center, 0.45f, helmet, helmet.transform.parent), Is.GreaterThan(0.5f), $"helmet, {view.eulerAngles.y} degrees");
                if (Seen(view, symbol, 0.4f, bodywork, bodywork.transform) < 0.5f) hidden++;
            }
            // Its own Driver is in front of it when it drives straight away from a flat camera.
            Assert.That(hidden, Is.LessThanOrEqualTo(down < 50f ? directions / 6 : 0));
        }

        /// <returns>How much of a thing is not hidden, compared to how it would be without the rest of the Vehicle.</returns>
        /// <param name="whole">What it is a part of, which may be in front of it.</param>
        static float Seen(Quaternion view, Vector3 middle, float reach, Collider thing, Transform whole)
        {
            var (seen, all) = (0, 0);
            for (var x = -1f; x <= 1.01f; x += 0.1f)
                for (var y = -1f; y <= 1.01f; y += 0.1f)
                {
                    var ray = new Ray(middle + view * new Vector3(x * reach, y * reach, -10f), view * Vector3.forward);
                    if (new Vector2(x, y).magnitude > 1f || !thing.Raycast(ray, out var hit, 20f)) continue;
                    all++;
                    if (Physics.RaycastAll(ray, hit.distance - 0.02f).All(other => other.collider is not MeshCollider || other.collider.transform.IsChildOf(whole))) seen++;
                }
            return seen / (float)all;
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
