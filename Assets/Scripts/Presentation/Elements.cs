using Bumpolino.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bumpolino.Presentation
{
    /// <summary>Short ways to put something on the screen and to hide it.</summary>
    static class Elements
    {
        /// <param name="kind">Its name and its style.</param>
        public static T Add<T>(VisualElement parent, T element, string kind) where T : VisualElement
        {
            element.name = kind;
            element.pickingMode = PickingMode.Ignore;
            element.AddToClassList(kind);
            // Player Names and the names of PCs come from elsewhere.
            if (element is Label label) label.enableRichText = false;
            parent.Add(element);
            return element;
        }

        /// <param name="around">Is hidden together with the label if there is no text.</param>
        public static void Show(Label label, string text, VisualElement around = null)
        {
            label.text = text;
            Show(around ?? label, text != "");
        }

        public static void Show(VisualElement element, bool isShown) => element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;

        public static VisualElement AddSymbol(VisualElement parent, PlayerMarker marker)
        {
            var symbol = Add(parent, new VisualElement(), "symbol");
            ShowMarker(symbol, marker);
            return symbol;
        }

        public static void ShowMarker(VisualElement symbol, PlayerMarker marker)
        {
            symbol.style.backgroundColor = marker.Colour;
            symbol.style.backgroundImage = marker.Symbol;
        }

        /// <summary>The pennant of a Team. It has the colour and the pattern that its Vehicles have as well.</summary>
        public static void ShowTeam(VisualElement pennant, Team team)
        {
            pennant.EnableInClassList("stripes", team == Team.Stripes);
            pennant.EnableInClassList("dots", team == Team.Dots);
        }

        /// <summary>Nothing if there is none.</summary>
        public static void ShowPowerUp(VisualElement slot, PowerUp carried)
        {
            slot.EnableInClassList("turbo", carried == PowerUp.Turbo);
            slot.EnableInClassList("oil-slick", carried == PowerUp.OilSlick);
            slot.EnableInClassList("shield", carried == PowerUp.Shield);
            slot.EnableInClassList("giant-car", carried == PowerUp.GiantCar);
            slot.EnableInClassList("jump-spring", carried == PowerUp.JumpSpring);
            slot.EnableInClassList("boxing-glove", carried == PowerUp.BoxingGlove);
            slot.EnableInClassList("magnet", carried == PowerUp.Magnet);
            slot.EnableInClassList("bee-swarm", carried == PowerUp.BeeSwarm);
            slot.EnableInClassList("scare-horn", carried == PowerUp.ScareHorn);
            slot.EnableInClassList("swap", carried == PowerUp.Swap);
        }

        /// <summary>Moves an element to a place, but not over the edge of what the camera shows.</summary>
        /// <param name="place">From 0 to 1 across the picture of the camera, beginning at the lower left.</param>
        /// <returns>Where it is now. Nowhere without a layout.</returns>
        public static Rect Put(VisualElement element, Vector2 screen, Camera view, Vector3 place)
        {
            var size = element.layout.size;
            // Without a layout yet it has no size to put anywhere.
            if (float.IsNaN(size.x) || float.IsNaN(screen.x)) return default;
            var shown = OnScreen(screen, view);
            var middle = OnScreen(screen, view, place);
            var corner = new Vector2(
                Mathf.Clamp(middle.x - size.x / 2f, shown.xMin, shown.xMax - size.x),
                Mathf.Clamp(middle.y - size.y / 2f, shown.yMin, shown.yMax - size.y));
            element.style.left = corner.x;
            element.style.top = corner.y;
            return new Rect(corner, size);
        }

        /// <summary>The part of the screen that a camera fills.</summary>
        public static Rect OnScreen(Vector2 screen, Camera view) => new Rect(view.rect.xMin * screen.x, 0f, view.rect.width * screen.x, screen.y);

        /// <param name="place">From 0 to 1 across the picture of the camera, beginning at the lower left.</param>
        public static Vector2 OnScreen(Vector2 screen, Camera view, Vector3 place) =>
            new Vector2(Mathf.LerpUnclamped(view.rect.xMin, view.rect.xMax, place.x), 1f - place.y) * screen;
    }
}
