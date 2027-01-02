using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Remembers for a few seconds where everything that moves was to be seen on this PC: the Vehicles with their Drivers and whatever belongs
    /// to a Power-Up, the Obstacles, the Ball, the Power-Up Crates and what lies on the ground. Keeps only the moments that
    /// were asked for any longer than that. The scenery stays as it is.
    /// </summary>
    sealed class HighlightRecorder
    {
        // A moment is only known a little later, and may be exchanged for one from just before.
        const float SecondsKept = 4.2f;

        // Dust that hangs in the air at the beginning of a moment was thrown up before.
        const float SecondsAhead = 1f;

        // No more often than that, however fast the PC is.
        const float LeastSecondsBetween = 1f / 70f;

        const float SecondsBetweenSearches = 1f;

        // m
        const float RadiusOfCrate = 1f;

        readonly Contest contest;
        readonly Loudspeaker loudspeaker;
        readonly HighlightParticles particles = new HighlightParticles();
        readonly List<ParticleSystemRenderer> clouds = new List<ParticleSystemRenderer>();
        readonly Queue<HighlightFrame> frames = new Queue<HighlightFrame>();
        readonly Stack<HighlightFrame> spare = new Stack<HighlightFrame>();
        readonly Dictionary<Transform, Thing> things = new Dictionary<Transform, Thing>();
        readonly Dictionary<Renderer, HighlightSign> signsOf = new Dictionary<Renderer, HighlightSign>();
        readonly HashSet<Renderer> repainted = new HashSet<Renderer>();
        readonly HashSet<Component> known = new HashSet<Component>();
        readonly List<(int number, HighlightPiece piece)> pieces = new List<(int, HighlightPiece)>();
        readonly List<HighlightPiece> all = new List<HighlightPiece>();
        readonly List<HighlightSign> signs = new List<HighlightSign>();
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        readonly List<Light> lights = new List<Light>();
        readonly List<(Transform place, Vector3 middle, float radius)> obstacles = new List<(Transform, Vector3, float)>();
        PowerUpCrate[] crates = { };
        float last = float.NegativeInfinity;
        float lastSearch = float.NegativeInfinity;
        bool hasGone;

        // Since the last frame.
        readonly List<(ParticleSystem, ParticleSystem.EmitParams)> letOut = new List<(ParticleSystem, ParticleSystem.EmitParams)>();
        readonly List<HeardSound> heard = new List<HeardSound>();

        public HighlightRecorder(Contest contest)
        {
            this.contest = contest;
            loudspeaker = Object.FindAnyObjectByType<Loudspeaker>();
            clouds.AddRange(Object.FindObjectsByType<ParticleSystemRenderer>());
            Effects.LetOut += Note;
            if (loudspeaker) loudspeaker.Heard += Note;
        }

        void Note(ParticleSystem system, ParticleSystem.EmitParams how) => letOut.Add((system, how));

        void Note(HeardSound sound) => heard.Add(sound);

        /// <summary>Everything that was found so far and is still there: what it draws, and its Lights.</summary>
        public IEnumerable<Renderer> Renderers => pieces.Select(one => (Renderer)one.piece.Renderer).Concat(lines).Concat(clouds).Where(one => one);

        public HighlightParticles Particles => particles;

        public Loudspeaker Loudspeaker => loudspeaker;

        public IEnumerable<Light> Lights => lights.Where(light => light);

        /// <summary>To be called in every frame, after everything has moved.</summary>
        /// <param name="now">Seconds on a clock that never stands still between two calls.</param>
        public void Record(float now)
        {
            if (now - last < LeastSecondsBetween) return;
            last = now;
            FindThings(now);
            var frame = spare.Count > 0 ? spare.Pop() : new HighlightFrame();
            frame.Clear();
            (frame.Seconds, frame.Uses) = (now, 1);
            Fill(frame);
            frames.Enqueue(frame);
            while (frames.Peek().Seconds < now - SecondsKept) Release(frames.Dequeue());
        }

        /// <summary>Keeps a moment that has only just passed.</summary>
        public HighlightFrame[] Keep(Highlight moment)
        {
            var (from, to) = (moment.Seconds - HighlightRules.SecondsBefore(moment.Kind), moment.Seconds + HighlightRules.SecondsAfter(moment.Kind));
            var within = frames.Where(frame => frame.Seconds >= from - SecondsAhead && frame.Seconds <= to).ToArray();
            foreach (var frame in within) frame.Uses++;
            return within;
        }

        /// <summary>Forgets a moment that something better has taken the place of.</summary>
        public void Drop(HighlightFrame[] moment)
        {
            foreach (var frame in moment) Release(frame);
        }

        /// <summary>Forgets everything but the moments that were kept.</summary>
        public void Stop()
        {
            while (frames.Count > 0) Release(frames.Dequeue());
            spare.Clear();
            Effects.LetOut -= Note;
            if (loudspeaker) loudspeaker.Heard -= Note;
            letOut.Clear();
            heard.Clear();
        }

        public void Close()
        {
            Stop();
            foreach (var piece in all) piece.Remove();
            all.Clear();
            particles.Close();
        }

        void Release(HighlightFrame frame)
        {
            if (--frame.Uses == 0) spare.Push(frame);
        }

        void Fill(HighlightFrame frame)
        {
            var view = SplitScreen.Views[0].Camera;
            frame.View = view ? view.transform.rotation : Quaternion.identity;
            frame.Ball = contest is Autoball { Ball: { } ball } && ball ? (ball.transform.position, ball.Radius) : ((Vector3, float)?)null;
            foreach (var (system, how) in letOut)
                if (system) frame.Particles.Add((particles.CopyOf(system), how));
            letOut.Clear();
            frame.Sounds.AddRange(heard);
            heard.Clear();
            if (loudspeaker)
                foreach (var loop in loudspeaker.Loops)
                    if (loop) frame.Loops.Add((loop, loop.volume, loop.pitch));
            hasGone = false;
            foreach (var (number, piece) in pieces)
            {
                if (!piece.Renderer)
                {
                    hasGone = true;
                    continue;
                }
                if (!piece.GameObject.activeInHierarchy || !piece.Renderer.enabled || piece.Renderer.forceRenderingOff) continue;
                frame.Pieces.Add(new HighlightFrame.Piece { Number = number, What = piece, Look = piece.LookNow(), Place = piece.Transform.localToWorldMatrix });
            }
            if (hasGone) pieces.RemoveAll(one => !one.piece.Renderer);
            foreach (var sign in signs)
                if (sign.Transform && sign.Transform.gameObject.activeInHierarchy) frame.Signs.Add((sign, sign.Transform.position, Effects.SizeOfSign(Camera.main, sign.Transform.position)));
            foreach (var line in lines)
                if (line && line.enabled && line.gameObject.activeInHierarchy && !line.forceRenderingOff) frame.Lines.Add(LineNow(line));
            foreach (var light in lights)
                if (light && light.isActiveAndEnabled)
                    frame.Lights.Add(new HighlightFrame.Shine { What = light, Place = light.transform.position, Rotation = light.transform.rotation, Intensity = light.intensity });
            foreach (var vehicle in contest.Standings)
                if (vehicle) frame.Vehicles.Add(VehicleNow(vehicle));
            foreach (var (place, middle, radius) in obstacles)
                if (place) frame.Obstacles.Add((place.TransformPoint(middle), radius));
            foreach (var crate in crates)
                if (crate && crate.IsThere) frame.Obstacles.Add((crate.transform.position, RadiusOfCrate));
        }

        static HighlightFrame.Line LineNow(LineRenderer line)
        {
            var points = new Vector3[line.positionCount];
            line.GetPositions(points);
            if (!line.useWorldSpace)
                for (var i = 0; i < points.Length; i++) points[i] = line.transform.TransformPoint(points[i]);
            return new HighlightFrame.Line { What = line, Points = points, Width = line.widthMultiplier };
        }

        public static RecordedVehicle VehicleNow(Vehicle vehicle) => new RecordedVehicle
        {
            Vehicle = vehicle,
            Place = vehicle.transform.position,
            Rotation = vehicle.transform.rotation,
            Velocity = vehicle.GetComponent<Rigidbody>().linearVelocity,
            Size = vehicle.Size,
            Driver = vehicle.GetComponent<EjectedDriver>().Place,
            IsOut = vehicle.IsOut
        };

        /// <summary>Looks for whatever is new, also while nothing is recorded.</summary>
        public void FindThings(float now)
        {
            foreach (var vehicle in contest.Standings)
            {
                if (!vehicle) continue;
                Look(vehicle);
                if (vehicle.IsOut && vehicle.GetComponent<EjectorSeat>().Balloon is { } balloon && balloon) Look(balloon);
            }
            foreach (var tomato in Tomato.All) Look(tomato, isMeshGoneWithIt: true);
            foreach (var slick in OilSlick.All) Look(slick, isMeshGoneWithIt: true);
            if (now - lastSearch < SecondsBetweenSearches) return;
            lastSearch = now;
            // In a network game others take their places.
            foreach (var obstacle in Object.FindObjectsByType<Obstacle>())
                if (obstacle is not FixedObstacle)
                {
                    if (!things.ContainsKey(obstacle.transform)) Measure(obstacle);
                    Look(obstacle);
                }
            crates = Object.FindObjectsByType<PowerUpCrate>();
            foreach (var crate in crates) Look(crate);
            foreach (var ball in Object.FindObjectsByType<Ball>()) Look(ball);
            foreach (var cannonball in Object.FindObjectsByType<CannonballLook>()) Look(cannonball);
            foreach (var mark in Object.FindObjectsByType<LandingMark>()) Look(mark);
            foreach (var kraken in Object.FindObjectsByType<KrakenLook>()) Look(kraken);
            foreach (var gone in things.Keys.Where(root => !root).ToArray()) things.Remove(gone);
        }

        void Measure(Obstacle obstacle)
        {
            Bounds? whole = null;
            foreach (var part in obstacle.GetComponentsInChildren<MeshRenderer>())
            {
                var bounds = part.bounds;
                if (whole is { } others) bounds.Encapsulate(others);
                whole = bounds;
            }
            if (whole is not { } size) return;
            obstacles.Add((obstacle.transform, obstacle.transform.InverseTransformPoint(size.center), (size.extents.x + size.extents.y + size.extents.z) / 3f));
        }

        /// <summary>Takes note of all parts that it has not had before.</summary>
        void Look(Component what, bool isMeshGoneWithIt = false)
        {
            var root = what.transform;
            if (!things.TryGetValue(root, out var thing)) things[root] = thing = new Thing();
            // Some parts are only made when they are needed.
            if (thing.Parts == root.hierarchyCount) return;
            thing.Parts = root.hierarchyCount;
            foreach (var turning in root.GetComponentsInChildren<ITurnsToCamera>(true))
                foreach (var (transform, above) in turning.Signs)
                {
                    if (!known.Add(transform)) continue;
                    var sign = new HighlightSign(transform, above);
                    signs.Add(sign);
                    foreach (var part in transform.GetComponentsInChildren<Renderer>(true)) signsOf[part] = sign;
                }
            foreach (var painter in root.GetComponentsInChildren<IRepaints>(true)) repainted.UnionWith(painter.Repainted);
            foreach (var part in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!known.Add(part)) continue;
                if (part is LineRenderer line) lines.Add(line);
                if (part is ParticleSystemRenderer cloud) clouds.Add(cloud);
                if (part is not MeshRenderer shown) continue;
                var piece = new HighlightPiece(shown, signsOf.TryGetValue(shown, out var sign) ? sign : null, repainted.Contains(shown), isMeshGoneWithIt);
                pieces.Add((all.Count, piece));
                all.Add(piece);
            }
            foreach (var light in root.GetComponentsInChildren<Light>(true))
                if (known.Add(light)) lights.Add(light);
        }

        sealed class Thing
        {
            /// <summary>How many there were when they were last looked at, together with everything else below the same root.</summary>
            public int Parts;
        }
    }
}
