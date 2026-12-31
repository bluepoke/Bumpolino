using System;

namespace Bumpolino.Presentation
{
    /// <summary>Something in the menu that can be selected: a line or a tile.</summary>
    abstract class MenuEntry
    {
        readonly Func<bool> isOffered;

        /// <param name="isOffered">Whether it belongs to what is on the screen now.</param>
        /// <param name="toDo">Null if there is something to set.</param>
        protected MenuEntry(Func<bool> isOffered, Action toDo)
        {
            this.isOffered = isOffered;
            Do = toDo;
        }

        /// <summary>What happens when it is confirmed. Null if there is something to set.</summary>
        public Action Do { get; }

        public bool IsOffered => isOffered();

        public virtual bool CanBeSelected => IsOffered;

        /// <returns>False if there is nothing to set.</returns>
        public virtual bool TryChange(int steps) => false;

        public abstract void Display(bool isSelected);
    }
}
