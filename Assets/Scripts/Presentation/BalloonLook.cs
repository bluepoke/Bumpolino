using System.Collections.Generic;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows a Balloon in the colour and with the symbol of its Player Marker, and the Driver in it. It opens above the ejector
    /// seat and flies to the Vehicle that it belongs to. Below the basket grows the next tomato. Turns transparent as long as it is in
    /// front of a Vehicle for any of the Players on this PC. Where exactly it is on the way is up to each PC.
    /// </summary>
    public sealed class BalloonLook : MonoBehaviour
    {
        /// <summary>From the ejector seat until the Balloon carries the Driver, when the seat is at its highest.</summary>
        public const float SecondsInSeat = 1.1f;

        /// <summary>When it begins to open.</summary>
        public const float OpensAt = 0.6f;

        const float SecondsToInflate = 0.55f;
        const float SecondsToMove = BalloonRules.SecondsToOpen - SecondsInSeat;
        const float SecondsToTurnUpright = 0.35f;

        // m from the ground to the basket, and in the basket to the origin of the Driver.
        const float Height = 6.5f;
        const float StandingHeight = 0.72f;

        const float RopeOfTomato = 0.95f;

        // How fast it makes up for what it is off, and from how many m on it flies there instead.
        const float Haste = 9f;
        const float FarthestToCatchUp = 8f;

        const float ArcOnTheWay = 1.5f;
        const float SwayAngle = 3.5f;
        const float SwaysPerSecond = 0.35f;
        const float TurnAngle = 14f;
        const float TurnsPerSecond = 0.11f;
        const float LeanPerSpeed = 0.35f;
        const float MostLean = 9f;

        const float LeastOpacity = 0.22f;
        const float SecondsToFade = 0.2f;

        // m around the line from the camera to a Vehicle that have to be free.
        const float RoomForVehicle = 1.9f;

        const float SecondsToSwell = 0.45f;
        const float SwingAngle = 12f;
        const float SwingsPerSecond = 0.7f;

        static readonly int ColourId = Shader.PropertyToID("_BaseColor");
        static readonly int SymbolId = Shader.PropertyToID("_SymbolMap");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        [SerializeField, Tooltip("Opens. Its origin is where the ropes begin")] Transform envelope;
        [SerializeField, Tooltip("Its first material gets the colour and the symbol")] Renderer cloth;
        [SerializeField] Transform basket;
        [SerializeField, Tooltip("The next one, hangs below the basket")] Transform tomato;
        [SerializeField, Tooltip("On the ground below it")] Renderer shadow;
        [SerializeField, Tooltip("For everything about the Driver, which can't turn transparent otherwise")] Material forDriver;
        [SerializeField, Tooltip("m from the bottom of the basket to the middle of the envelope, its radius, and up to its top")] Vector3 size = new Vector3(4.2f, 1.8f, 6.2f);

        readonly List<Material> materials = new List<Material>();
        readonly Dictionary<Renderer, Material[]> clothes = new Dictionary<Renderer, Material[]>();
        MaterialPropertyBlock ofShadow;
        Balloon balloon;
        Race race;
        Transform driver;
        Vehicle lastAbove;
        Vector3 goal;
        Vector3 from;
        Vector3 velocity;
        float secondsOnTheWay;
        float secondsReady;
        bool isCarrying;

        /// <summary>Whether it is large enough to be recognised.</summary>
        public bool IsOpen => isCarrying;

        /// <summary>Whether it is where it belongs, and not on the way there from somewhere else.</summary>
        public bool HasArrived => secondsOnTheWay >= SecondsToMove;

        /// <summary>From 0 to 1.</summary>
        public float Opacity { get; private set; } = 1f;

        /// <summary>The highest place of it.</summary>
        public Vector3 Top => transform.TransformPoint(0f, size.z, 0f);

        public Vector3 Bottom => transform.position;

        /// <summary>Where a tomato falls from.</summary>
        public Vector3 PlaceOfTomato => transform.TransformPoint(0f, -RopeOfTomato, 0f);

        /// <param name="owner">The one that its Player was thrown out of.</param>
        /// <param name="ownDriver">Stays a part of that Vehicle, but is shown here.</param>
        public void Open(Vehicle owner, Transform ownDriver)
        {
            balloon = owner.GetComponent<Balloon>();
            race = FindAnyObjectByType<Race>();
            driver = ownDriver;
            ofShadow = new MaterialPropertyBlock();
            foreach (var part in GetComponentsInChildren<Renderer>(true))
                if (part != shadow) materials.AddRange(part.materials);
            var marker = owner.GetComponent<MarkerBearer>().Marker;
            cloth.materials[0].SetColor(ColourId, marker.Colour);
            cloth.materials[0].SetTexture(SymbolId, marker.Symbol);
            shadow.gameObject.SetActive(false);
        }

        /// <summary>Gives the Driver back.</summary>
        void OnDestroy()
        {
            foreach (var (part, before) in clothes)
                if (part) part.sharedMaterials = before;
            foreach (var material in materials) Destroy(material);
        }

        /// <summary>Moves on by one frame.</summary>
        /// <param name="seat">Where the ejector seat has the Driver now, or had them when it was at its highest.</param>
        /// <param name="seconds">How long the Player has been out.</param>
        public void Show(Pose seat, float seconds)
        {
            var open = Mathf.Clamp01((seconds - OpensAt) / SecondsToInflate);
            // A little too large at first.
            envelope.localScale = new Vector3(Overshoot(open), Overshoot(Mathf.Sqrt(open)), Overshoot(open));
            basket.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, open * 1.5f);
            var inSeat = seat.position + Vector3.down * StandingHeight;
            if (seconds < SecondsInSeat)
            {
                Place(inSeat);
                tomato.localScale = Vector3.zero;
                return;
            }
            if (!isCarrying) Take(inSeat);
            Fly();
            driver.SetPositionAndRotation(transform.TransformPoint(0f, StandingHeight, 0f),
                Quaternion.Slerp(seat.rotation, transform.rotation * Quaternion.Euler(0f, 180f, 0f), (seconds - SecondsInSeat) / SecondsToTurnUpright));
            ShowTomato();
            ShowShadow();
            var wanted = !Highlights.AreShown && IsInFrontOfAnyone() ? LeastOpacity : 1f;
            Opacity = Mathf.MoveTowards(Opacity, wanted, (1f - LeastOpacity) * Time.deltaTime / SecondsToFade);
            foreach (var material in materials) material.SetFloat(OpacityId, Opacity);
        }

        void Take(Vector3 place)
        {
            isCarrying = true;
            goal = from = place;
            foreach (var part in driver.GetComponentsInChildren<MeshRenderer>())
            {
                clothes[part] = part.sharedMaterials;
                var thin = new Material[part.sharedMaterials.Length];
                for (var i = 0; i < thin.Length; i++) materials.Add(thin[i] = new Material(forDriver) { color = part.sharedMaterials[i].color });
                part.sharedMaterials = thin;
            }
        }

        void Fly()
        {
            var place = transform.position;
            // After the end it can have nowhere to go for a moment.
            if (balloon.Above is { } above && above)
            {
                var wanted = balloon.Place + Vector3.up * Height;
                // What it is above moves in steps, and a network game corrects it.
                goal += above.GetComponent<Rigidbody>().linearVelocity * Time.deltaTime;
                goal = Vector3.Lerp(wanted, goal, Mathf.Exp(-Haste * Time.deltaTime));
                if (above != lastAbove || Vector3.Distance(goal, wanted) > FarthestToCatchUp)
                {
                    from = place - wanted;
                    goal = wanted;
                    secondsOnTheWay = 0f;
                }
                lastAbove = above;
            }
            secondsOnTheWay += Time.deltaTime;
            var share = Mathf.SmoothStep(0f, 1f, secondsOnTheWay / SecondsToMove);
            Place(goal + from * (1f - share) + Vector3.up * (ArcOnTheWay * Mathf.Sin(share * Mathf.PI)));
            if (Time.deltaTime > 0f) velocity = Vector3.Lerp(velocity, (transform.position - place) / Time.deltaTime, 3f * Time.deltaTime);
        }

        /// <summary>Turned so that the symbol can be seen, but never quite still.</summary>
        void Place(Vector3 place)
        {
            var heading = Camera.main ? Camera.main.transform.eulerAngles.y : 0f;
            var turned = Quaternion.Euler(0f, heading + TurnAngle * Mathf.Sin(Time.time * TurnsPerSecond * 2f * Mathf.PI), 0f);
            var sway = Time.time * SwaysPerSecond * 2f * Mathf.PI;
            var lean = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(velocity, Vector3.up) * LeanPerSpeed, MostLean);
            transform.SetPositionAndRotation(place, Quaternion.AngleAxis(lean.magnitude, Vector3.Cross(Vector3.up, lean)) * Quaternion.Euler(SwayAngle * Mathf.Sin(sway), 0f, SwayAngle * Mathf.Cos(sway * 0.8f)) * turned);
        }

        /// <summary>Grows until it can be dropped, and then swells once and swings.</summary>
        void ShowTomato()
        {
            var share = balloon.ShareOfTomato;
            secondsReady = share < 1f ? 0f : secondsReady + Time.deltaTime;
            var swelling = Mathf.Sin(Mathf.Clamp01(secondsReady / SecondsToSwell) * Mathf.PI);
            // Clearly smaller until it is ready.
            tomato.localScale = Vector3.one * (share < 1f ? 0.7f * share : Mathf.Lerp(0.7f, 1f, secondsReady / SecondsToSwell) + 0.35f * swelling);
            tomato.localRotation = Quaternion.Euler(0f, 0f, share < 1f ? 0f : SwingAngle * Mathf.Sin(secondsReady * SwingsPerSecond * 2f * Mathf.PI));
        }

        void ShowShadow()
        {
            var ground = Ground.At(transform.position + Vector3.down * Height);
            shadow.gameObject.SetActive(ground != null);
            if (ground is not { } below) return;
            shadow.transform.SetPositionAndRotation(below.point + below.normal * 0.08f, Quaternion.FromToRotation(Vector3.up, below.normal));
            shadow.SetPropertyBlock(ofShadow);
        }

        /// <summary>Whether it hides a Vehicle that is still in from any camera of this PC.</summary>
        bool IsInFrontOfAnyone()
        {
            foreach (var view in SplitScreen.Views)
            {
                var camera = view.Camera;
                if (!camera) continue;
                foreach (var vehicle in race.Standings)
                    if (!vehicle.IsOut && (IsBetween(camera, vehicle, size.x, size.y) || IsBetween(camera, vehicle, 0.4f, 0.9f))) return true;
            }
            return false;
        }

        /// <param name="height">m from the bottom of the basket to the middle of a part of it.</param>
        bool IsBetween(Camera camera, Vehicle vehicle, float height, float radius)
        {
            var eye = camera.transform.position;
            var way = vehicle.transform.position - eye;
            var place = transform.TransformPoint(0f, height, 0f) - eye;
            var along = Vector3.Dot(place, way.normalized);
            return along > 0f && along < way.magnitude && Vector3.Distance(place, way.normalized * along) < radius + RoomForVehicle * vehicle.Size;
        }

        static float Overshoot(float share) => share <= 0f ? 0.02f : Mathf.LerpUnclamped(0.02f, 1f, 1f + 2.7f * Mathf.Pow(share - 1f, 3f) + 1.7f * Mathf.Pow(share - 1f, 2f));
    }
}
