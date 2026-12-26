using System;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>A line of the menu: an option and its value, or something to do.</summary>
    sealed class MenuRow
    {
        readonly VisualElement row;
        readonly Func<string> name;
        readonly Func<string> value;
        readonly Func<bool> isOffered;
        readonly Label nameLabel;
        readonly Label valueLabel;
        readonly Action<int> change;

        /// <param name="what">The end of the key of its text.</param>
        /// <param name="isOffered">Whether it belongs to what is on the screen now.</param>
        public MenuRow(VisualElement page, string what, Func<bool> isOffered, Action toDo) : this(page, () => Texts.Get($"menu.{what}"), null, isOffered) => Do = toDo;

        /// <param name="value">More about it. Can't be changed.</param>
        public MenuRow(VisualElement page, Func<string> name, Func<string> value, Func<bool> isOffered, Action toDo) : this(page, name, value, isOffered) => Do = toDo;

        /// <param name="what">The end of the key of its text.</param>
        /// <param name="change">Goes on by so many values.</param>
        /// <param name="canChange">Whether it is up to the Players here.</param>
        public MenuRow(VisualElement page, string what, Func<bool> isOffered, Func<string> value, Action<int> change, Func<bool> canChange)
            : this(page, () => Texts.Get($"menu.{what}"), () => canChange() ? $"< {value()} >" : value(), isOffered)
        {
            this.change = change;
            CanChange = canChange;
        }

        MenuRow(VisualElement page, Func<string> name, Func<string> value, Func<bool> isOffered)
        {
            this.name = name;
            this.value = value;
            this.isOffered = isOffered;
            row = Add(page, new VisualElement(), "row");
            row.AddToClassList("plate");
            nameLabel = Add(row, new Label(), "caption");
            if (value != null) valueLabel = Add(row, new Label(), "value");
        }

        /// <summary>What happens when it is confirmed. Null if there is something to set.</summary>
        public Action Do { get; }

        Func<bool> CanChange { get; } = () => false;

        public bool IsOffered => isOffered();

        public bool CanBeSelected => IsOffered && (Do != null || CanChange());

        /// <returns>False if there is nothing to set.</returns>
        public bool TryChange(int steps)
        {
            if (!CanChange()) return false;
            change(steps);
            return true;
        }

        public void Display(bool isSelected)
        {
            Show(row, IsOffered);
            row.EnableInClassList("selected", isSelected);
            if (!IsOffered) return;
            row.EnableInClassList("settled", !CanBeSelected);
            nameLabel.text = name();
            if (value != null) valueLabel.text = value();
        }
    }
}
