using System;
using Bumpolino.Controls;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>A tile of the menu, which leads to something else.</summary>
    sealed class MenuTile : MenuEntry
    {
        readonly VisualElement tile;
        readonly string name;
        readonly string about;
        readonly Label nameLabel;
        readonly Label aboutLabel;

        /// <param name="name">The key of its text.</param>
        /// <param name="picture">The style of its picture. Null for a small tile without one.</param>
        /// <param name="about">The key of a sentence about it, if it has a picture.</param>
        public MenuTile(VisualElement line, string name, Func<bool> isOffered, Action toDo, string picture = null, string about = null) : base(isOffered, toDo)
        {
            this.name = name;
            this.about = about;
            tile = Add(line, new VisualElement(), "tile");
            tile.AddToClassList("plate");
            tile.EnableInClassList("small", picture == null);
            if (picture != null) Add(tile, new VisualElement(), "tile-picture").AddToClassList(picture);
            nameLabel = Add(tile, new Label(), "caption");
            if (about != null) aboutLabel = Add(tile, new Label(), "about");
        }

        public override void Display(bool isSelected)
        {
            Show(tile, IsOffered);
            tile.EnableInClassList("selected", isSelected);
            if (!IsOffered) return;
            nameLabel.text = Texts.Get(name);
            if (about != null) aboutLabel.text = Texts.Get(about);
        }
    }
}
