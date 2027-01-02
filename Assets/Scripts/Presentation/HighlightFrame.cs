using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>All that could be seen of the moving things at one moment. Used again and again, so that recording leaves nothing behind.</summary>
    sealed class HighlightFrame
    {
        // m/s, and m however soon the next frame follows.
        const float FastestMove = 90f;
        const float FarthestShake = 1.5f;

        /// <summary>
        /// m that anything can move in that time. Whatever is farther away in the next frame has jumped there, as in a Reset, a Swap or
        /// a kick-off, and neither glides across the picture nor pulls the camera along.
        /// </summary>
        public static float FarthestMove(float seconds) => FarthestShake + FastestMove * seconds;

        /// <summary>On the clock of the recorder.</summary>
        public float Seconds;

        /// <summary>How the camera was turned.</summary>
        public Quaternion View;

        /// <summary>The Ball, if there is one.</summary>
        public (Vector3 middle, float radius)? Ball;

        /// <summary>Only those that were to be seen, by their numbers.</summary>
        public readonly List<Piece> Pieces = new List<Piece>(1024);

        public readonly List<(HighlightSign sign, Vector3 place, float size)> Signs = new List<(HighlightSign, Vector3, float)>();
        public readonly List<Line> Lines = new List<Line>();
        public readonly List<Shine> Lights = new List<Shine>();
        public readonly List<RecordedVehicle> Vehicles = new List<RecordedVehicle>();

        /// <summary>The Obstacles and the Power-Up Crates, each as a ball of about the same size.</summary>
        public readonly List<(Vector3 middle, float radius)> Obstacles = new List<(Vector3, float)>();

        /// <summary>That were let out since the frame before. Of a system that is only there for the Highlights.</summary>
        public readonly List<(ParticleSystem what, ParticleSystem.EmitParams how)> Particles = new List<(ParticleSystem, ParticleSystem.EmitParams)>();

        /// <summary>That began since the frame before.</summary>
        public readonly List<HeardSound> Sounds = new List<HeardSound>();

        public readonly List<(AudioSource what, float volume, float pitch)> Loops = new List<(AudioSource, float, float)>();

        /// <summary>By how many it is still needed.</summary>
        public int Uses;

        public void Clear()
        {
            Pieces.Clear();
            Signs.Clear();
            Lines.Clear();
            Lights.Clear();
            Vehicles.Clear();
            Obstacles.Clear();
            Particles.Clear();
            Sounds.Clear();
            Loops.Clear();
            Ball = null;
        }

        /// <summary>Where a sign was, and how much smaller than usual in the Chase View. Null if it was not to be seen.</summary>
        public (Vector3 place, float size)? PlaceOf(HighlightSign sign)
        {
            foreach (var (other, place, size) in Signs)
                if (other == sign) return (place, size);
            return null;
        }

        public struct Piece
        {
            public int Number;
            public HighlightPiece What;
            public HighlightPiece.Look Look;
            public Matrix4x4 Place;
        }

        public struct Line
        {
            public LineRenderer What;

            /// <summary>In the world.</summary>
            public Vector3[] Points;

            public float Width;
        }

        public struct Shine
        {
            public Light What;
            public Vector3 Place;
            public Quaternion Rotation;
            public float Intensity;
        }
    }

    /// <summary>Where a Vehicle was at a moment, and how it moved.</summary>
    public struct RecordedVehicle
    {
        public Vehicle Vehicle;
        public Vector3 Place;
        public Quaternion Rotation;

        /// <summary>m/s</summary>
        public Vector3 Velocity;

        /// <summary>How many times as large as usual it was.</summary>
        public float Size;

        /// <summary>Where the Driver was, in the Vehicle or out of it.</summary>
        public Vector3 Driver;

        /// <summary>Whether it was not to be seen any more.</summary>
        public bool IsOut;
    }
}
