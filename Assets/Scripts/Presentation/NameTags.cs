using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows in one view the names above the Vehicles of Bots and of Players who have one, each with the Player Marker, so that it
    /// is clear whose it is in a crowd. In a Knockout the Balloons have them too, those of Players without a name only the Player Marker.
    /// </summary>
    sealed class NameTags
    {
        // Pixels between a name and whatever is below it.
        const float Gap = 4f;

        // Pixels between two names.
        const float GapBetweenNames = 3f;

        // Pixels that a Vehicle has to be in front of another one before their names change places, or side by side they never
        // would come to rest.
        const float LeadToChangePlaces = 16f;

        // m above the middle of a Vehicle, where its Driver ends.
        const float Top = 1.3f;

        // m behind the middle of a Vehicle as seen by the camera, where it ends however it is turned.
        const float Reach = 1.6f;

        // How much of a name is left that would cover the Fuel Ring or the position of somebody else.
        const float FaintOpacity = 0.5f;

        // Of the displays of the Players at the upper edge, in pixels.
        const float HeightOfDisplays = 64f;

        // m from the Vehicle that the Chase View follows. Names fade away between them, or there would be a crowd at the horizon.
        const float FadesFrom = 55f;
        const float FadesUntil = 75f;

        // How fast a name moves because something is in its way.
        const float Haste = 20f;

        readonly Dictionary<Vehicle, Tag> all = new Dictionary<Vehicle, Tag>();

        // From the lowest on the screen to the highest.
        readonly List<Tag> shown = new List<Tag>();

        /// <param name="layer">Covers the whole screen, and is below the numbers.</param>
        /// <param name="rings">Those in this view, by the Vehicles that have them.</param>
        /// <param name="found">The symbols that flash in this view.</param>
        /// <param name="arrows">Those to missed Checkpoints in this view.</param>
        public void Show(Contest race, VisualElement layer, Camera view, IReadOnlyDictionary<Vehicle, RingOnScreen> rings, FoundPowerUps found, IEnumerable<Rect> arrows)
        {
            var screen = layer.layout.size;
            foreach (var vehicle in race.Standings)
            {
                var name = race.NameOf(vehicle);
                var balloon = vehicle.IsOut ? vehicle.GetComponent<EjectorSeat>().Balloon : null;
                if (name == "" && !balloon) continue;
                if (!all.TryGetValue(vehicle, out var tag)) all.Add(vehicle, tag = AddTag(layer, vehicle, name));
                var size = tag.Plate.layout.size;
                tag.Opacity = balloon ? 1f : OpacityOf(vehicle);
                var place = view.WorldToViewportPoint(balloon ? balloon.Top : vehicle.transform.position);
                tag.Plate.visible = tag.Opacity > 0f && (vehicle.IsOut ? balloon && balloon.IsOpen : name != "") && place is { z: > 0f, x: > 0f and < 1f, y: > 0f and < 1f } && !float.IsNaN(size.x) && !float.IsNaN(screen.x);
                if (!tag.Plate.visible)
                {
                    shown.Remove(tag);
                    tag.Distance = 0f;
                    continue;
                }

                (tag.Place, tag.PlaceBelow) = balloon ? PlacesBeside(balloon, size, screen, view) : PlacesBeside(vehicle, race is Autoball, size, screen, view, rings, found);
                tag.Middle = OnScreen(screen, view, place).y;
                if (!shown.Contains(tag)) shown.Add(tag);
            }
            Sort();
            KeepApart(shown.Where(tag => found.IsFlashing(tag.Vehicle)).Select(tag => FoundPowerUps.PlaceOnScreen(tag.Vehicle, screen, view)).Concat(arrows));
            foreach (var tag in shown)
            {
                tag.Plate.style.left = tag.Place.x;
                tag.Plate.style.top = tag.Place.y = tag.Middle + tag.Distance;
                tag.Plate.style.opacity = rings.Any(ring => ring.Key != tag.Vehicle && ring.Value.Overlaps(tag.Place)) ? Mathf.Min(FaintOpacity, tag.Opacity) : tag.Opacity;
            }
        }

        /// <summary>In the Chase View the Player knows their own Vehicle, and its name would hide the road.</summary>
        static float OpacityOf(Vehicle vehicle)
        {
            if (!(ChaseView.SeenFromBehind is { } own)) return 1f;
            return vehicle == own ? 0f : Mathf.InverseLerp(FadesUntil, FadesFrom, Vector3.Distance(vehicle.transform.position, own.transform.position));
        }

        static Tag AddTag(VisualElement layer, Vehicle vehicle, string name)
        {
            var plate = Add(layer, new VisualElement(), "name-tag");
            AddSymbol(plate, vehicle.GetComponent<MarkerBearer>().Marker);
            if (name != "") Add(plate, new Label(name), "name-tag-text");
            return new Tag { Plate = plate, Vehicle = vehicle };
        }

        /// <param name="hasPennant">Which must not be covered either.</param>
        /// <returns>Where a name is if nothing is in its way, and the height that it has if there is no room above the Vehicle.</returns>
        static (Rect above, float below) PlacesBeside(Vehicle vehicle, bool hasPennant, Vector2 size, Vector2 screen, Camera view, IReadOnlyDictionary<Vehicle, RingOnScreen> rings, FoundPowerUps found)
        {
            var picture = OnScreen(screen, view);
            var away = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized * Reach;
            var middle = vehicle.transform.position;
            var (highest, lowest) = (float.PositiveInfinity, float.NegativeInfinity);
            foreach (var edge in new[] { Vector3.up * Top, away, -away }) Include(OnScreen(screen, view, view.WorldToViewportPoint(middle + edge * vehicle.Size)).y);
            if (hasPennant) Include(OnScreen(screen, view, view.WorldToViewportPoint(TeamPennant.TopOf(vehicle, view))).y);
            if (rings.TryGetValue(vehicle, out var ring))
            {
                Include(ring.All.yMin);
                Include(ring.All.yMax);
            }
            if (found.IsFlashing(vehicle))
            {
                var symbol = FoundPowerUps.PlaceOnScreen(vehicle, screen, view);
                Include(symbol.yMin);
                Include(symbol.yMax);
            }
            var left = OnScreen(screen, view, view.WorldToViewportPoint(middle)).x - size.x / 2f;
            return (new Rect(Mathf.Clamp(left, picture.xMin, picture.xMax - size.x), highest - Gap - size.y, size.x, size.y), lowest + Gap);

            void Include(float height) => (highest, lowest) = (Mathf.Min(highest, height), Mathf.Max(lowest, height));
        }

        /// <summary>The same for a Balloon.</summary>
        static (Rect above, float below) PlacesBeside(BalloonLook balloon, Vector2 size, Vector2 screen, Camera view)
        {
            var picture = OnScreen(screen, view);
            var top = OnScreen(screen, view, view.WorldToViewportPoint(balloon.Top));
            var bottom = OnScreen(screen, view, view.WorldToViewportPoint(balloon.Bottom));
            return (new Rect(Mathf.Clamp(top.x - size.x / 2f, picture.xMin, picture.xMax - size.x), top.y - Gap - size.y, size.x, size.y), bottom.y + Gap);
        }

        void Sort()
        {
            for (var i = 1; i < shown.Count; i++)
                for (var j = i; j > 0 && shown[j].Middle > shown[j - 1].Middle + LeadToChangePlaces; j--)
                    (shown[j], shown[j - 1]) = (shown[j - 1], shown[j]);
        }

        /// <summary>Moves names that would cover each other further away from their Vehicles, smoothly.</summary>
        /// <param name="uncovered">Places of found Power-Ups and arrows, which must not be covered either.</param>
        void KeepApart(IEnumerable<Rect> uncovered)
        {
            var taken = uncovered.ToList();
            // From the lowest on, so that a name moves over those of the Vehicles in front of it.
            foreach (var tag in shown)
            {
                var free = Free(tag.Place, isUpwards: true);
                if (free.y < HeightOfDisplays)
                {
                    free.y = tag.PlaceBelow;
                    free = Free(free, isUpwards: false);
                }
                taken.Add(free);
                var wanted = free.y - tag.Middle;
                // If it is new, or has to go to the other side of its Vehicle.
                var isAtOnce = tag.Distance * wanted <= 0f;
                tag.Distance = isAtOnce ? wanted : Mathf.Lerp(wanted, tag.Distance, Mathf.Exp(-Haste * Time.deltaTime));
            }

            Rect Free(Rect place, bool isUpwards)
            {
                for (var i = taken.Count; i > 0 && taken.Any(other => other.Overlaps(place)); i--)
                {
                    var inTheWay = taken.First(other => other.Overlaps(place));
                    place.y = isUpwards ? inTheWay.yMin - place.height - GapBetweenNames : inTheWay.yMax + GapBetweenNames;
                }
                return place;
            }
        }

        sealed class Tag
        {
            public VisualElement Plate;
            public Vehicle Vehicle;
            public Rect Place;

            /// <summary>1 unless it is far away in the Chase View.</summary>
            public float Opacity;

            /// <summary>Its height if there is no room above the Vehicle.</summary>
            public float PlaceBelow;

            /// <summary>Where the middle of the Vehicle is, in pixels from the upper edge.</summary>
            public float Middle;

            /// <summary>Pixels from there down to the name. 0 as long as it was not seen before.</summary>
            public float Distance;
        }
    }
}
