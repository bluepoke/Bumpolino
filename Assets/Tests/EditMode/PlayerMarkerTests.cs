using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bumpolino.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bumpolino.Tests
{
    /// <summary>The eight Player Markers and how a Vehicle carries them.</summary>
    public class PlayerMarkerTests
    {
        // About as large as on a screen with 1080 lines in the Full Track View.
        const int PixelsInFullTrackView = 9;

        PlayerMarkers markers;
        GameObject vehicle;

        [SetUp]
        public void PutUpVehicle()
        {
            markers = AssetDatabase.LoadAssetAtPath<PlayerMarkers>("Assets/Vehicles/Player Markers.asset");
            vehicle = VehicleLookTests.PutUp("Mini");
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(vehicle);

        [Test]
        public void There_are_eight_with_different_colours_and_symbols()
        {
            Assert.That(markers.All.Count, Is.EqualTo(8));
            Assert.That(markers.All.Select(marker => marker.Colour).Distinct().Count(), Is.EqualTo(8));
            Assert.That(markers.All.Select(marker => marker.Symbol.name),
                Is.EquivalentTo(new[] { "Star", "Heart", "Lightning Bolt", "Moon", "Circle", "Triangle", "Square", "Cross" }));
        }

        [Test]
        public void The_symbols_can_be_told_apart_in_grey_small_and_however_the_Vehicle_is_turned()
        {
            var symbols = markers.All.Select(marker => marker.Symbol).ToArray();
            var greys = symbols.Select(Brightness).ToArray();
            var closest = float.MaxValue;
            for (var a = 0; a < symbols.Length; a++)
                for (var b = 0; b < symbols.Length; b++)
                {
                    if (a == b) continue;
                    var difference = Enumerable.Range(0, 36).Min(turn => Difference(Small(greys[a], 0f), Small(greys[b], turn * 10f)));
                    if (difference < closest) TestContext.WriteLine($"{symbols[a].name} and {symbols[b].name}: {difference:P1}");
                    closest = Mathf.Min(closest, difference);
                }
            // Circle, square and cross are the closest. Two that hardly differ would be below 5 %.
            Assert.That(closest, Is.GreaterThan(0.07f));
        }

        [Test]
        public void The_symbol_fills_the_bonnet_with_nothing_above_it([ValueSource(typeof(VehicleLookTests), nameof(VehicleLookTests.Models))] string model)
        {
            Remove();
            vehicle = VehicleLookTests.PutUp(model);
            var look = vehicle.transform.Find("Look");
            var paint = look.Find("Body").GetComponent<Renderer>().sharedMaterial;
            var size = paint.GetFloat("_SymbolSize");
            var middle = new Vector3(0f, 0f, paint.GetFloat("_SymbolMiddle"));
            Assert.That(size, Is.GreaterThan(0.8f), "m");

            // Shapes as detailed as these only work on something that physics does not move.
            vehicle.GetComponent<Rigidbody>().isKinematic = true;
            foreach (var part in look.GetComponentsInChildren<MeshFilter>()) part.gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            // A little inside, because the pictures have an empty edge.
            for (var x = -0.45f; x <= 0.451f; x += 0.09f)
                for (var z = -0.45f; z <= 0.451f; z += 0.09f)
                {
                    var place = middle + new Vector3(x, 0f, z) * size;
                    var top = Physics.RaycastAll(place + Vector3.up * 5f, Vector3.down, 10f).Where(hit => hit.collider is MeshCollider).OrderBy(hit => hit.distance).FirstOrDefault();
                    Assert.That(top.collider ? top.collider.name : "nothing", Is.EqualTo("Body"), $"at {place}");
                    Assert.That(top.normal.y, Is.GreaterThan(0.4f), $"faces upwards at {place}");
                }
        }

        /// <summary>On grey paint, because colours must not matter.</summary>
        static float[,] Brightness(Texture2D symbol)
        {
            var picture = new Texture2D(2, 2);
            picture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(symbol)));
            var pixels = picture.GetPixels();
            var brightness = new float[picture.width, picture.height];
            for (var i = 0; i < pixels.Length; i++)
                brightness[i % picture.width, i / picture.width] = Mathf.Lerp(0.5f, pixels[i].grayscale, pixels[i].a);
            Object.DestroyImmediate(picture);
            return brightness;
        }

        static float[] Small(float[,] picture, float turnedBy)
        {
            const int samples = 4;
            var size = picture.GetLength(0);
            var turn = Quaternion.Euler(0f, 0f, turnedBy);
            var small = new float[PixelsInFullTrackView * PixelsInFullTrackView];
            for (var i = 0; i < small.Length * samples * samples; i++)
            {
                var x = i % (PixelsInFullTrackView * samples);
                var y = i / (PixelsInFullTrackView * samples);
                var place = turn * (new Vector3(x + 0.5f, y + 0.5f) / (PixelsInFullTrackView * samples) - new Vector3(0.5f, 0.5f)) + new Vector3(0.5f, 0.5f);
                var isInside = Mathf.Min(place.x, place.y) >= 0f && Mathf.Max(place.x, place.y) < 1f;
                small[y / samples * PixelsInFullTrackView + x / samples] +=
                    (isInside ? picture[(int)(place.x * size), (int)(place.y * size)] : 0.5f) / (samples * samples);
            }
            return small;
        }

        static float Difference(IReadOnlyList<float> one, IReadOnlyList<float> other) => one.Zip(other, (a, b) => Mathf.Abs(a - b)).Average();
    }
}
