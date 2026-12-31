using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets a tomato fall out of its Balloon onto the shadow that grows where it is going to land, and burst there.</summary>
    [RequireComponent(typeof(Tomato))]
    public sealed class TomatoLook : MonoBehaviour, IRepaints
    {
        const float SmallestShadow = 0.35f;
        const float FaintestShadow = 0.6f;
        const float SecondsToSpread = 0.12f;
        const float SecondsToFade = 1f;
        const float TurnsPerSecond = 0.9f;

        // Whoever sees it later than that has missed it.
        const float SecondsToBurst = 0.4f;
        const int Drops = 34;

        // If the Balloon is not to be seen here.
        const float HeightOfFall = 6f;

        static readonly int SpreadId = Shader.PropertyToID("_Spread");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");

        [SerializeField] Transform fruit;
        [SerializeField] MeshRenderer shadow;
        [SerializeField, Tooltip("What is left of it on the ground")] MeshRenderer patch;
        [SerializeField] ParticleSystem drops;

        Tomato tomato;
        Mesh mesh;
        MaterialPropertyBlock properties;
        Vector3? start;
        bool hasBurst;

        IEnumerable<Renderer> IRepaints.Repainted => new Renderer[] { shadow, patch };

        void Awake()
        {
            tomato = GetComponent<Tomato>();
            properties = new MaterialPropertyBlock();
        }

        void Start()
        {
            mesh = GroundPatch.Lay(transform, Tomato.Radius, "Tomato");
            shadow.GetComponent<MeshFilter>().sharedMesh = patch.GetComponent<MeshFilter>().sharedMesh = mesh;
            // So that no two look the same.
            fruit.localRotation = Quaternion.Euler(0f, 137f * tomato.DroppedAt, 0f);
        }

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            var seconds = tomato.SecondsSinceDropped;
            shadow.gameObject.SetActive(!tomato.HasLanded);
            fruit.gameObject.SetActive(!tomato.HasLanded);
            patch.gameObject.SetActive(tomato.HasLanded);
            if (tomato.HasLanded) ShowPatch(seconds - BalloonRules.SecondsOfFall);
            else Fall(seconds / BalloonRules.SecondsOfFall);
        }

        void Fall(float share)
        {
            start ??= Beginning();
            var place = Vector3.Lerp(start.Value, transform.position, share);
            // Faster and faster.
            place.y = Mathf.Lerp(start.Value.y, transform.position.y, share * share);
            fruit.position = place;
            fruit.Rotate(360f * TurnsPerSecond * Time.deltaTime, 0f, 0f, Space.Self);
            Paint(shadow, Mathf.Lerp(SmallestShadow, 1f, share), Mathf.Lerp(FaintestShadow, 1f, share));
        }

        void ShowPatch(float seconds)
        {
            Paint(patch, Mathf.Clamp01(seconds / SecondsToSpread), Mathf.Clamp01(tomato.SecondsLeft / SecondsToFade));
            if (hasBurst) return;
            hasBurst = true;
            if (seconds < SecondsToBurst) Burst();
        }

        void Paint(Renderer spot, float spread, float strength)
        {
            properties.SetFloat(SpreadId, spread);
            properties.SetFloat(StrengthId, strength);
            spot.SetPropertyBlock(properties);
        }

        Vector3 Beginning()
        {
            var contest = FindAnyObjectByType<Contest>();
            var thrower = contest.Standings.FirstOrDefault(vehicle => contest.MarkerOf(vehicle) == tomato.Thrower);
            return thrower && thrower.GetComponent<EjectorSeat>().Balloon is { } balloon && balloon ? balloon.PlaceOfTomato : transform.position + Vector3.up * HeightOfFall;
        }

        void Burst()
        {
            for (var i = 0; i < Drops; i++)
            {
                var way = Random.insideUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.3f;
                drops.LetOutOne(new ParticleSystem.EmitParams
                {
                    position = transform.position + Vector3.up * 0.3f,
                    velocity = way * Random.Range(4f, 9f),
                    startLifetime = Random.Range(0.45f, 0.8f),
                    startSize = Random.Range(0.25f, 0.7f),
                    startColor = WeatherLook.InThisLight(Color.Lerp(new Color(0.75f, 0.06f, 0.04f), new Color(1f, 0.32f, 0.16f), Random.value))
                });
            }
        }
    }
}
