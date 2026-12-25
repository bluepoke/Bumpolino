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
    }
}
