using System;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>A line of the menu: an option and its value, or something to do.</summary>
    sealed class MenuRow
    {
        readonly VisualElement row;
        readonly string what;
        readonly Func<string> value;
        readonly Label name;
        readonly Label valueLabel;

        /// <summary>Goes on by so many values. Null if there is nothing to set.</summary>
        public readonly Action<int> Change;

        /// <summary>What happens when it is confirmed. Null if there is something to set.</summary>
        public readonly Action Do;

        /// <param name="what">The end of the key of its text.</param>
        public MenuRow(VisualElement page, string what, Action toDo) : this(page, what) => Do = toDo;

        /// <param name="what">The end of the key of its text.</param>
        public MenuRow(VisualElement page, string what, Func<string> value, Action<int> change) : this(page, what)
        {
            this.value = value;
            Change = change;
            valueLabel = Add(row, new Label(), "value");
        }

        MenuRow(VisualElement page, string what)
        {
            this.what = what;
            row = Add(page, new VisualElement(), "row");
            row.AddToClassList("plate");
            name = Add(row, new Label(), "caption");
        }

        public void Display(bool isSelected)
        {
            row.EnableInClassList("selected", isSelected);
            name.text = Texts.Get($"menu.{what}");
            if (value != null) valueLabel.text = $"< {value()} >";
        }
    }
}
