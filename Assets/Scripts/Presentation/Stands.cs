using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>What Spectators can stand on around an Arena. It is on the same object.</summary>
    public interface IStands
    {
        /// <summary>One row after the other, each clockwise as seen from above.</summary>
        IEnumerable<PartOfRow> Rows { get; }
    }

    /// <summary>A straight part of a row in which Spectators stand next to each other and look to its right.</summary>
    public readonly struct PartOfRow
    {
        public readonly Vector3 From;
        public readonly Vector3 To;

        /// <summary>Whether something held up high hides nothing of the Arena.</summary>
        public readonly bool HasRoomAbove;

        public PartOfRow(Vector3 from, Vector3 to, bool hasRoomAbove = true) => (From, To, HasRoomAbove) = (from, to, hasRoomAbove);
    }
}
