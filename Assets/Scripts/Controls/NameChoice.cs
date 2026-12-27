using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using UnityEngine;

namespace Bumpolino.Controls
{
    /// <summary>Lets one Player take a Player Name from the list of this PC, remove one from it, or enter a new one.</summary>
    public sealed class NameChoice
    {
        readonly DeviceShare share;
        readonly GameOptions options;
        readonly Func<string, bool> isTaken;
        readonly HeldButtons held;

        // The one that can't be used.
        string refused;

        // Somebody else can shorten or lengthen the list at any time, so its number alone does not tell which one it is.
        NameEntry selected;
        int numberBefore;

        /// <param name="now">The name that the Player has. Empty if there is none.</param>
        /// <param name="isTaken">Whether somebody else on this PC has a name.</param>
        internal NameChoice(DeviceShare share, GameOptions options, string now, Func<string, bool> isTaken)
        {
            this.share = share;
            this.options = options;
            this.isTaken = isTaken;
            held = new HeldButtons(share);
            Select(Mathf.Max(0, Entries.ToList().FindIndex(entry => entry.Way == NameWay.Known && (now == "" || PlayerName.AreSame(entry.Name, now)))));
        }

        /// <summary>What can be selected: ways to a new name, none at all, and then the known ones that nobody else here has, the last used first.</summary>
        public IReadOnlyList<NameEntry> Entries => (share.IsGamepad ? new[] { NameWay.Spelled, NameWay.None } : new[] { NameWay.Typed, NameWay.Spelled, NameWay.None })
            .Select(way => new NameEntry(way, "")).Concat(options.Names.Where(name => !isTaken(name)).Select(name => new NameEntry(NameWay.Known, name))).ToArray();

        /// <summary>The number of an entry. The one that has taken its place if it is gone.</summary>
        public int Selected
        {
            get
            {
                var entries = Entries.ToList();
                var number = entries.IndexOf(selected);
                return number < 0 ? Mathf.Min(numberBefore, entries.Count - 1) : number;
            }
        }

        /// <summary>The new name as it is entered. Null if none is.</summary>
        public TextEntry NewName { get; private set; }

        /// <summary>Whether the Player is asked if they really want to remove the selected one.</summary>
        public bool IsRemoving { get; private set; }

        /// <summary>Whether the new name can't be used because somebody else on this PC has it.</summary>
        public bool IsRefused => NewName != null && refused == NewName.Text;

        /// <summary>Does what was pressed in this frame.</summary>
        /// <param name="chosen">Empty for no name. Null if everything stays as it was.</param>
        /// <returns>Whether the Player is done.</returns>
        internal bool Update(out string chosen)
        {
            chosen = null;
            if (NewName != null) return Enter(out chosen);
            if (IsRemoving)
            {
                Remove();
                return false;
            }
            Select(Selected);
            return Browse(out chosen);
        }

        void Select(int number)
        {
            var entries = Entries;
            numberBefore = (number + entries.Count) % entries.Count;
            selected = entries[numberBefore];
        }

        void Remove()
        {
            // Somebody else may have taken or removed it in the meantime.
            var isStillThere = Entries.Contains(selected);
            if (isStillThere && share.Pressed(MenuButton.Confirm)) options.ForgetName(selected.Name);
            else if (isStillThere && !share.Pressed(MenuButton.Back)) return;
            IsRemoving = false;
            Select(Selected);
        }

        bool Browse(out string chosen)
        {
            chosen = null;
            if (share.Pressed(MenuButton.Back)) return true;
            if (held.IsRepeated(MenuButton.Up)) Select(numberBefore - 1);
            if (held.IsRepeated(MenuButton.Down)) Select(numberBefore + 1);
            if (share.Pressed(MenuButton.Name)) IsRemoving = selected.Way == NameWay.Known;
            else if (share.Pressed(MenuButton.Confirm))
            {
                if (selected.Way is NameWay.Known or NameWay.None)
                {
                    chosen = selected.Name;
                    return true;
                }
                refused = null;
                NewName = new TextEntry(share, PlayerName.Letters, PlayerName.Append, selected.Way == NameWay.Typed);
            }
            return false;
        }

        bool Enter(out string chosen)
        {
            chosen = null;
            var result = NewName.Update();
            if (result == TextEntryResult.Open) return false;
            if (result == TextEntryResult.Done)
            {
                var name = PlayerName.Clean(NewName.Text);
                if (isTaken(name))
                {
                    refused = NewName.Text;
                    return false;
                }
                chosen = name;
            }
            NewName.Close();
            NewName = null;
            return chosen != null;
        }
    }

    /// <summary>How a Player gets to a name.</summary>
    public enum NameWay
    {
        /// <summary>With the keyboard.</summary>
        Typed,

        /// <summary>Letter by letter.</summary>
        Spelled,

        /// <summary>Goes on without one.</summary>
        None,

        /// <summary>It was entered on this PC before.</summary>
        Known
    }

    /// <summary>One line in the list of names.</summary>
    public readonly struct NameEntry
    {
        public readonly NameWay Way;

        /// <summary>Empty unless it is a known one.</summary>
        public readonly string Name;

        public NameEntry(NameWay way, string name) => (Way, Name) = (way, name);
    }
}
