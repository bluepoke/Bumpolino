using System;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>A line of the menu: a setting and its value, or something to do.</summary>
    sealed class MenuRow
    {
        readonly VisualElement row;
        readonly string what;
        readonly Func<string> value;
        readonly Label name;
        readonly Label valueLabel;

        /// <summary>Goes on by so many values. Null if there is nothing to set.</summary>
        public readonly Action<int> Change;

        /// <param name="what">The end of the key of its text.</param>
        public MenuRow(VisualElement page, string what, Func<string> value = null, Action<int> change = null)
        {
            this.what = what;
            this.value = value;
            Change = change;
            row = Add(page, new VisualElement(), "row");
            row.AddToClassList("plate");
            name = Add(row, new Label(), "setting");
            if (value != null) valueLabel = Add(row, new Label(), "value");
        }

        public void Display(bool isSelected)
        {
            row.EnableInClassList("selected", isSelected);
            name.text = Texts.Get($"menu.{what}");
            if (value != null) valueLabel.text = $"< {value()} >";
        }
    }
}
