using System;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the Weather of a Track or an Arena be seen and heard: the light, and in the rain the falling drops, their sound, and
    /// everything that is wet, and at night whatever is lit. The scenes themselves are made for the sun.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(AudioSource))]
    public sealed class WeatherLook : MonoBehaviour
    {
        const int Drops = 2600;

        // Corners of a drop.
        const int Corners = 4;

        static readonly int WetnessId = Shader.PropertyToID("_Wetness");
        static readonly int NightId = Shader.PropertyToID("_Night");

        static readonly Color Moonlit = new Color(0.36f, 0.42f, 0.58f);

        [SerializeField] Venue venue;
        [SerializeField] Light sun;
        [SerializeField] Daylight inRain;
        [SerializeField, Tooltip("That of the moon")] Daylight atNight;

        Daylight inSun;
        Mesh drops;
        AudioSource sound;

        /// <summary>Whether lamps are lit now.</summary>
        public static bool IsNight { get; private set; }

        /// <summary>Whenever it has become night or day.</summary>
        public static event Action NightChanged;

        /// <summary>What a colour that no light falls on looks like now, such as that of dust.</summary>
        public static Color InThisLight(Color byDay) => IsNight ? byDay * Moonlit : byDay;

        /// <summary>Whether drops are falling.</summary>
        public bool IsRaining => GetComponent<MeshRenderer>().enabled;

        void Awake()
        {
            sound = GetComponent<AudioSource>();
            drops = MakeDrops();
            GetComponent<MeshFilter>().sharedMesh = drops;
        }

        // Not earlier, because the light around belongs to the scene, which has to be the active one.
        void Start()
        {
            inSun = Daylight.Of(sun);
            venue.WeatherChanged += Show;
            Show();
        }

        void OnDestroy()
        {
            venue.WeatherChanged -= Show;
            Shader.SetGlobalFloat(WetnessId, 0f);
            LetNightFall(false);
            Destroy(drops);
        }

        void Show()
        {
            var isRaining = venue.Weather == Weather.Rain;
            var isNight = venue.Weather == Weather.Night;
            (isRaining ? inRain : isNight ? atNight : inSun).Shine(sun);
            LetNightFall(isNight);
            Shader.SetGlobalFloat(WetnessId, isRaining ? 1f : 0f);
            GetComponent<MeshRenderer>().enabled = isRaining;
            if (isRaining) sound.Play();
            else sound.Stop();
        }

        static void LetNightFall(bool isNight)
        {
            Shader.SetGlobalFloat(NightId, isNight ? 1f : 0f);
            if (IsNight == isNight) return;
            IsNight = isNight;
            NightChanged?.Invoke();
        }

        /// <summary>Random places in a cube, which the shader moves on and lays around each camera.</summary>
        static Mesh MakeDrops()
        {
            // That of Unity decides about the Race.
            var random = new System.Random(1);
            var places = new Vector3[Drops * Corners];
            var corners = new Vector2[Drops * Corners];
            var triangles = new int[Drops * 6];
            for (var drop = 0; drop < Drops; drop++)
            {
                var first = drop * Corners;
                var place = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                for (var i = 0; i < Corners; i++)
                {
                    places[first + i] = place;
                    corners[first + i] = new Vector2(i % 2 * 2 - 1, i / 2);
                }
                new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 }.CopyTo(triangles, drop * 6);
            }
            return new Mesh
            {
                name = "Rain",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = places,
                uv = corners,
                triangles = triangles,
                // In front of every camera, wherever it is.
                bounds = new Bounds(Vector3.zero, Vector3.one * 5000f)
            };
        }

        /// <summary>The light of the sun or the moon, and that from all around.</summary>
        [Serializable]
        struct Daylight
        {
            public Color colour;
            [Min(0f)] public float intensity;
            [Range(0f, 1f)] public float shadows;
            public Color sky;
            public Color horizon;
            public Color ground;
            [Tooltip("What is seen where there is nothing")] public Color distance;
            [Range(0f, 1f), Tooltip("How much of the sky smooth surfaces mirror")] public float reflections;

            /// <summary>As it is now.</summary>
            public static Daylight Of(Light sun) => new Daylight
            {
                colour = sun.color,
                intensity = sun.intensity,
                shadows = sun.shadowStrength,
                sky = RenderSettings.ambientSkyColor,
                horizon = RenderSettings.ambientEquatorColor,
                ground = RenderSettings.ambientGroundColor,
                distance = Camera.main.backgroundColor,
                reflections = RenderSettings.reflectionIntensity
            };

            public void Shine(Light sun)
            {
                sun.color = colour;
                sun.intensity = intensity;
                sun.shadowStrength = shadows;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = horizon;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.reflectionIntensity = reflections;
                Camera.main.backgroundColor = distance;
            }
        }
    }
}
