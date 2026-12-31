using System;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>A line of the menu: an option and its value, or something to do.</summary>
    sealed class MenuRow : MenuEntry
    {
        readonly VisualElement row;
        readonly Func<string> name;
        readonly Func<string> value;
        readonly Label nameLabel;
        readonly Label valueLabel;
        readonly Action<int> change;

        /// <param name="what">The end of the key of its text.</param>
        /// <param name="isOffered">Whether it belongs to what is on the screen now.</param>
        public MenuRow(VisualElement page, string what, Func<bool> isOffered, Action toDo) : this(page, () => Texts.Get($"menu.{what}"), null, isOffered, toDo) { }

        /// <param name="value">More about it. Can't be changed.</param>
        public MenuRow(VisualElement page, Func<string> name, Func<string> value, Func<bool> isOffered, Action toDo) : base(isOffered, toDo)
        {
            this.name = name;
            this.value = value;
            row = Add(page, new VisualElement(), "row");
            row.AddToClassList("plate");
            nameLabel = Add(row, new Label(), "caption");
            if (value != null) valueLabel = Add(row, new Label(), "value");
        }

        /// <param name="change">Goes on by so many values.</param>
        /// <param name="canChange">Whether it is up to the Players here.</param>
        public MenuRow(VisualElement page, Func<string> name, Func<bool> isOffered, Func<string> value, Action<int> change, Func<bool> canChange)
            : this(page, name, () => canChange() ? $"< {value()} >" : value(), isOffered, null)
        {
            this.change = change;
            CanChange = canChange;
        }

        Func<bool> CanChange { get; } = () => false;

        public override bool CanBeSelected => IsOffered && (Do != null || CanChange());

        public override bool TryChange(int steps)
        {
            if (!CanChange()) return false;
            change(steps);
            return true;
        }

        public override void Display(bool isSelected)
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
