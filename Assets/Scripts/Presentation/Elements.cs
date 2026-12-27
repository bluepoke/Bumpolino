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

        /// <summary>Nothing if there is none.</summary>
        public static void ShowPowerUp(VisualElement slot, PowerUp carried)
        {
            slot.EnableInClassList("turbo", carried == PowerUp.Turbo);
            slot.EnableInClassList("oil-slick", carried == PowerUp.OilSlick);
            slot.EnableInClassList("shield", carried == PowerUp.Shield);
            slot.EnableInClassList("giant-car", carried == PowerUp.GiantCar);
            slot.EnableInClassList("jump-spring", carried == PowerUp.JumpSpring);
            slot.EnableInClassList("boxing-glove", carried == PowerUp.BoxingGlove);
        }

        /// <summary>Moves an element to a place, but not over the edge of what the camera shows.</summary>
        /// <param name="place">From 0 to 1 across the picture of the camera, beginning at the lower left.</param>
        public static void Put(VisualElement element, Vector2 screen, Camera view, Vector3 place)
        {
            var half = element.layout.size / 2f;
            // Without a layout yet there is nowhere to put it.
            if (float.IsNaN(half.x) || float.IsNaN(screen.x)) return;
            var (left, right) = (view.rect.xMin * screen.x, view.rect.xMax * screen.x);
            element.style.left = Mathf.Clamp(Mathf.LerpUnclamped(left, right, place.x), left + half.x, right - half.x) - half.x;
            element.style.top = Mathf.Clamp((1f - place.y) * screen.y, half.y, screen.y - half.y) - half.y;
        }
    }
}
