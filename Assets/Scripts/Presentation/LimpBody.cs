using Bumpolino.Rules;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// The body of an ejected Driver, limp like a rag doll. It bounces off everything around it, but is nothing that others
    /// could collide with, so it moves on its own instead of with the physics of the Vehicles. It is guided to the place
    /// where the Driver gets up, because that is the same on all PCs.
    /// </summary>
    sealed class LimpBody
    {
        const float SecondsPerStep = 1f / 120f;
        const int Repetitions = 5;

        // From then on it only lies there.
        const float SecondsToTumble = 1.5f;

        // m/s²
        const float Gravity = 26f;
        const float FastestSpeed = 32f;

        // Of the hardest Crash that still looks different from others, in m/s.
        const float HardestJolt = 32f;

        // m above the straight line to the ground.
        const float LowestFlight = 2.2f;
        const float HighestFlight = 4.2f;

        // Radians per second.
        const float SlowestTumbling = 8f;
        const float FastestTumbling = 14f;

        // m/s
        const float WeakestFlailing = 3f;
        const float WildestFlailing = 9f;

        // m from where it hits the ground to where it comes to rest.
        const float WayToTumble = 2f;

        // m/s at which it leaves the ground again after the flight.
        const float LowestBounce = 3.5f;
        const float HighestBounce = 5.5f;
        const float Bounciness = 0.45f;
        const float Slipperiness = 0.94f;

        // Shares per second.
        const float Guidance = 7f;
        const float Drag = 0.4f;
        const float DragAtRest = 9f;

        // m
        const float HeightOfLying = 0.6f;

        // m. A step that is higher or lower is an edge that it must not fall off.
        const float HighestStep = 0.45f;
        const float NearPlace = 1.5f;
        const float NearEnough = 0.4f;

        // If something still keeps it away that late, it goes through it.
        const float SecondsToGetFree = 0.45f;
        const float FarFromPlace = 0.9f;
        const float GuidanceThroughThings = 16f;

        // m that a step can push it out of something, so that it doesn't jump.
        const float FarthestPush = 0.08f;

        // m/s
        const float SlowestVehicleToHurl = 3f;
        const float ReachOfVehicle = 0.65f;
        const float SecondsBetweenHurls = 0.4f;

        const float SecondsToLeaveVehicle = 0.15f;

        static readonly Joint[] Joints =
        {
            // The corners of the torso, which hold the limbs.
            new Joint(new Vector3(-0.42f, 0.4f, 0.03f), 0.2f),
            new Joint(new Vector3(0.42f, 0.4f, 0.03f), 0.2f),
            new Joint(new Vector3(-0.17f, -0.05f, 0.03f), 0.24f),
            new Joint(new Vector3(0.17f, -0.05f, 0.03f), 0.24f)
        };

        static readonly Limb Head = new Limb(4, 0, 1, new Vector3(0f, 0.55f, 0f), Vector3.up * 0.3f, 0.4f, new Vector3(0f, 1f, 0.15f), 40f);

        // The same order as in the pose.
        static readonly Limb[] Limbs =
        {
            Head,
            new Limb(5, 0, 0, new Vector3(-0.42f, 0.4f, 0.03f), Vector3.down * 0.84f, 0.17f, new Vector3(-1f, -0.3f, 0.3f), 95f),
            new Limb(6, 1, 1, new Vector3(0.42f, 0.4f, 0.03f), Vector3.down * 0.84f, 0.17f, new Vector3(1f, -0.3f, 0.3f), 95f),
            new Limb(7, 2, 2, new Vector3(-0.17f, -0.05f, 0.03f), Vector3.down * 0.61f, 0.15f, new Vector3(-0.3f, -1f, 0.25f), 60f),
            new Limb(8, 3, 3, new Vector3(0.17f, -0.05f, 0.03f), Vector3.down * 0.61f, 0.15f, new Vector3(0.3f, -1f, 0.25f), 60f)
        };

        // How much a limb moves the torso rather than the other way round.
        const float PullOfLimb = 0.12f;

        static readonly Collider[] Found = new Collider[24];
        static SphereCollider probe;

        readonly Vector3[] places = new Vector3[Joints.Length + 5];
        readonly Vector3[] speeds = new Vector3[Joints.Length + 5];
        readonly Vector3[] before = new Vector3[Joints.Length + 5];
        readonly Contact[] contacts = new Contact[Joints.Length + 5];
        readonly float size;
        readonly Rigidbody ownVehicle;

        readonly float violence;

        bool hasLeftVehicle;
        bool goesThroughThings;
        Rigidbody hurledBy;
        float secondsUntilHurl;
        (Vector3 speed, Vector3 tumbling)? hurl;
        (Vector3 point, Vector3 up) floor;

        /// <summary>How long it has moved already.</summary>
        public float Seconds { get; private set; }

        /// <summary>Whether it has hit the ground.</summary>
        public bool HasLanded { get; private set; }

        /// <summary>Of the torso, like the origin of the Driver.</summary>
        public Vector3 Position { get; private set; }

        public Quaternion Rotation { get; private set; }

        /// <param name="ownVehicle">The one that it flies out of.</param>
        /// <param name="size">1 for a Driver of the usual size.</param>
        /// <param name="landing">Where the Driver is going to get up, on the ground.</param>
        /// <param name="jolt">m/s by which the Crash changed the speed of the Vehicle.</param>
        public LimpBody(Rigidbody ownVehicle, Vector3 seat, Quaternion rotation, float size, Vector3 landing, float jolt)
        {
            this.ownVehicle = ownVehicle;
            this.size = size;
            (Position, Rotation) = (seat, rotation);
            for (var i = 0; i < Joints.Length; i++) places[i] = seat + rotation * Joints[i].Place * size;
            foreach (var limb in Limbs) places[limb.End] = seat + rotation * (limb.Root + limb.Rest) * size;
            floor = (Ground.At(ownVehicle.position)?.point ?? landing, Vector3.up);
            violence = Mathf.InverseLerp(EjectionRules.WeakestCrash, HardestJolt, jolt);
            Launch(landing);
        }

        void Launch(Vector3 landing)
        {
            const float Time = EjectionRules.SecondsInAir;
            var way = Vector3.ProjectOnPlane(landing - Position, Vector3.up);
            var ahead = way.normalized * (Mathf.Max(way.magnitude / 2f, way.magnitude - WayToTumble) / Time);
            var height = Mathf.Lerp(LowestFlight, HighestFlight, violence);
            var speed = ahead + Vector3.up * Mathf.Sqrt(2f * Gravity * height);
            var tumbling = Rotation * Vector3.right * Mathf.Lerp(SlowestTumbling, FastestTumbling, violence)
                + Random.insideUnitSphere * Mathf.Lerp(1f, 4f, violence);
            Throw(speed, tumbling);
            foreach (var limb in Limbs) speeds[limb.End] += Random.onUnitSphere * Mathf.Lerp(WeakestFlailing, WildestFlailing, violence);
        }

        /// <param name="tumbling">Radians per second around each axis.</param>
        void Throw(Vector3 speed, Vector3 tumbling)
        {
            for (var i = 0; i < places.Length; i++) speeds[i] = speed + Vector3.Cross(tumbling, places[i] - Position);
        }

        /// <summary>How a limb is turned at its joint, relative to the torso.</summary>
        /// <param name="number">0 for the head, then the left and the right arm, and the left and the right leg.</param>
        public Quaternion RotationOf(int number)
        {
            var limb = Limbs[number];
            var way = Quaternion.Inverse(Rotation) * (places[limb.End] - (Position + Rotation * limb.Root * size));
            return Quaternion.FromToRotation(limb.Rest, way);
        }

        /// <summary>Lets it move until then. Does nothing if it is further already, as after a prediction was corrected.</summary>
        /// <param name="seconds">Since the Crash.</param>
        /// <param name="landing">Where the Driver is going to get up, on the ground.</param>
        public void MoveUntil(float seconds, Vector3 landing)
        {
            for (; Seconds + SecondsPerStep <= seconds; Seconds += SecondsPerStep) Step(landing);
        }

        void Step(Vector3 landing)
        {
            FindFloor(landing);
            Guide(landing);
            for (var i = 0; i < places.Length; i++)
            {
                speeds[i] = Vector3.ClampMagnitude(speeds[i] + Vector3.down * (Gravity * SecondsPerStep), FastestSpeed);
                before[i] = places[i];
                places[i] += speeds[i] * SecondsPerStep;
            }
            FindContacts(landing);
            var wasInAir = !HasLanded;
            for (var i = 0; i < Repetitions; i++)
            {
                HoldTogether();
                for (var k = 0; k < places.Length; k++) KeepOut(k);
            }
            HoldTorso();
            var isLying = Seconds > SecondsToTumble && FlatDistance(Position, landing) < NearEnough && HeightAboveFloor(Position) < HeightOfLying * size;
            for (var i = 0; i < places.Length; i++)
            {
                var speed = (places[i] - before[i]) / SecondsPerStep;
                // The limbs still sink to the ground.
                speeds[i] = Bounce(i, speed) * Mathf.Exp(-(isLying && i < Joints.Length ? DragAtRest : Drag) * SecondsPerStep);
            }
            if (hurl is { } given)
            {
                Throw(given.speed, given.tumbling);
                hurl = null;
            }
            if (!wasInAir || !HasLanded) return;
            var bounce = Mathf.Lerp(LowestBounce, HighestBounce, violence);
            for (var i = 0; i < speeds.Length; i++) speeds[i].y = Mathf.Max(speeds[i].y, bounce);
        }

        /// <summary>The ground below it. Goes straight on where there is an edge, so that it stays on a Bridge and out of the Sea.</summary>
        void FindFloor(Vector3 landing)
        {
            if (FlatDistance(Position, landing) < NearPlace && Ground.At(landing) is { } there) floor = (there.point, there.normal);
            // Looked for from there, because it can fly higher than a Roof.
            var expected = Position + Vector3.down * (HeightAboveFloor(Position) / floor.up.y);
            if (Ground.At(expected) is { } found && Mathf.Abs(found.point.y - expected.y) < HighestStep * size) floor = (found.point, found.normal);
        }

        float HeightAboveFloor(Vector3 place) => Vector3.Dot(place - floor.point, floor.up);

        /// <summary>Steers the whole body, so that it keeps tumbling as it likes.</summary>
        void Guide(Vector3 landing)
        {
            if (!HasLanded && Seconds < EjectionRules.SecondsInAir) return;
            var speed = Vector3.zero;
            foreach (var each in speeds) speed += each / speeds.Length;
            var secondsLeft = Mathf.Max(0.15f, SecondsToTumble - Seconds);
            var wanted = Vector3.ProjectOnPlane(landing - Position, Vector3.up) / secondsLeft;
            var share = 1f - Mathf.Exp(-(goesThroughThings ? GuidanceThroughThings : Guidance) * SecondsPerStep);
            var change = Vector3.ProjectOnPlane(wanted - speed, Vector3.up) * share;
            for (var i = 0; i < speeds.Length; i++) speeds[i] += change;
        }

        /// <summary>Looks for everything that a part of it is in.</summary>
        void FindContacts(Vector3 landing)
        {
            goesThroughThings |= EjectionRules.SecondsOfFlying - Seconds < SecondsToGetFree && Vector3.Distance(Position, landing) > FarFromPlace;
            System.Array.Clear(contacts, 0, contacts.Length);
            var count = goesThroughThings ? 0 : Physics.OverlapSphereNonAlloc(Position, 1.5f * size, Found, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var isInVehicle = false;
            secondsUntilHurl -= SecondsPerStep;
            for (var k = 0; k < count; k++)
            {
                var other = Found[k];
                var body = other.attachedRigidbody;
                var isOwn = body == ownVehicle;
                if (body && secondsUntilHurl > 0f && body == hurledBy) continue;
                if (body && hasLeftVehicle && TryHurl(other, body)) return;
                for (var i = 0; i < places.Length; i++)
                {
                    if (!IsIn(other, i, out var way, out var depth)) continue;
                    isInVehicle |= isOwn;
                    if (isOwn && !hasLeftVehicle || depth <= contacts[i].Depth) continue;
                    contacts[i] = new Contact(places[i] + way * Mathf.Min(depth, FarthestPush), way, depth, body ? body.GetPointVelocity(places[i]) : Vector3.zero);
                }
            }
            hasLeftVehicle |= Seconds > SecondsToLeaveVehicle && !isInVehicle;
        }

        bool IsIn(Collider other, int part, out Vector3 way, out float depth)
        {
            if (!probe) probe = CreateProbe();
            probe.radius = RadiusOf(part);
            return Physics.ComputePenetration(probe, places[part], Quaternion.identity, other, other.transform.position, other.transform.rotation, out way, out depth);
        }

        /// <summary>A Vehicle that drives into it throws it into the air instead of pushing it along.</summary>
        bool TryHurl(Collider other, Rigidbody body)
        {
            if (secondsUntilHurl > 0f || !body.TryGetComponent<Vehicle>(out _)) return false;
            var way = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            if (way.magnitude < SlowestVehicleToHurl || Vector3.Dot(way, Position - body.position) < 0f
                || Vector3.Distance(other.ClosestPoint(Position), Position) > ReachOfVehicle * size) return false;
            hurledBy = body;
            secondsUntilHurl = SecondsBetweenHurls;
            var speed = Vector3.ClampMagnitude(way * 0.7f, 10f) + Vector3.up * Mathf.Clamp(way.magnitude * 0.5f, 4f, 8f);
            var tumbling = Vector3.Cross(Vector3.up, way.normalized) * SlowestTumbling + Random.insideUnitSphere * 3f;
            hurl = (speed, tumbling);
            return true;
        }

        void HoldTogether()
        {
            HoldTorso();
            foreach (var limb in Limbs)
            {
                var root = Position + Rotation * limb.Root * size;
                var way = places[limb.End] - root;
                var axis = Rotation * limb.Axis;
                way = way == Vector3.zero ? axis : way;
                var held = root + Vector3.RotateTowards(axis, way.normalized, limb.WidestAngle * Mathf.Deg2Rad, 0f) * (limb.Length * size);
                var change = held - places[limb.End];
                places[limb.End] += change * (1f - PullOfLimb);
                places[limb.Left] -= change * (PullOfLimb / 2f);
                places[limb.Right] -= change * (PullOfLimb / 2f);
            }
        }

        /// <summary>Keeps the corners of the torso in their places to each other.</summary>
        void HoldTorso()
        {
            var up = places[0] + places[1] - places[2] - places[3];
            var right = places[1] - places[0] + places[3] - places[2];
            var ahead = Vector3.Cross(right, up);
            if (ahead.sqrMagnitude > 1e-6f) Rotation = Quaternion.LookRotation(ahead, up);
            var middle = (places[0] + places[1] + places[2] + places[3]) / 4f;
            Position = middle - Rotation * new Vector3(0f, 0.175f, 0.03f) * size;
            for (var i = 0; i < Joints.Length; i++) places[i] = Position + Rotation * Joints[i].Place * size;
        }

        void KeepOut(int part)
        {
            var contact = contacts[part];
            if (contact.Depth > 0f)
            {
                var inside = Vector3.Dot(contact.Place - places[part], contact.Way);
                if (inside > 0f) places[part] += contact.Way * inside;
            }
            var below = RadiusOf(part) - HeightAboveFloor(places[part]);
            if (below > 0f) places[part] += floor.up * below;
        }

        /// <param name="speed">As it is after it was kept out of everything.</param>
        Vector3 Bounce(int part, Vector3 speed)
        {
            if (contacts[part].Depth > 0f) speed = Bounce(speed, speeds[part], contacts[part].Way, contacts[part].Speed);
            if (HeightAboveFloor(places[part]) > RadiusOf(part) + 0.01f) return speed;
            HasLanded = true;
            return Bounce(speed, speeds[part], floor.up, Vector3.zero);
        }

        /// <param name="ofOther">How fast the thing moves that it bounces off.</param>
        static Vector3 Bounce(Vector3 speed, Vector3 speedBefore, Vector3 way, Vector3 ofOther)
        {
            var into = -Vector3.Dot(speedBefore - ofOther, way);
            var along = Vector3.ProjectOnPlane(speed - ofOther, way) * Slipperiness;
            // It would tremble on the ground otherwise.
            return ofOther + along + way * (into > 1.5f ? into * Bounciness : Mathf.Max(0f, Vector3.Dot(speed - ofOther, way)));
        }

        float RadiusOf(int part) => (part < Joints.Length ? Joints[part].Radius : Limbs[part - Joints.Length].Radius) * size;

        static float FlatDistance(Vector3 from, Vector3 to) => Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z));

        /// <summary>Only measures. Lies where nothing ever gets to.</summary>
        static SphereCollider CreateProbe()
        {
            var probe = new GameObject("Probe of Limp Bodies").AddComponent<SphereCollider>();
            probe.isTrigger = true;
            probe.transform.position = Vector3.down * 5000f;
            return probe;
        }

        readonly struct Joint
        {
            public readonly Vector3 Place;
            public readonly float Radius;

            public Joint(Vector3 place, float radius) => (Place, Radius) = (place, radius);
        }

        sealed class Limb
        {
            /// <summary>The number of the part at its end.</summary>
            public readonly int End;

            /// <summary>The corners of the torso that it pulls at.</summary>
            public readonly int Left, Right;

            /// <summary>Where it is attached to the torso.</summary>
            public readonly Vector3 Root;

            /// <summary>From there to its end while it is not turned.</summary>
            public readonly Vector3 Rest;

            public readonly float Length;
            public readonly float Radius;

            /// <summary>The middle of all directions it can point to.</summary>
            public readonly Vector3 Axis;

            /// <summary>Degrees from there.</summary>
            public readonly float WidestAngle;

            public Limb(int end, int left, int right, Vector3 root, Vector3 rest, float radius, Vector3 axis, float widestAngle)
            {
                (End, Left, Right, Root, Rest, Radius, WidestAngle) = (end, left, right, root, rest, radius, widestAngle);
                Length = rest.magnitude;
                Axis = axis.normalized;
            }
        }

        /// <summary>Something that a part of the body has got into.</summary>
        readonly struct Contact
        {
            /// <summary>Where the part just touches it.</summary>
            public readonly Vector3 Place;

            /// <summary>Out of it.</summary>
            public readonly Vector3 Way;

            /// <summary>0 for none.</summary>
            public readonly float Depth;

            public readonly Vector3 Speed;

            public Contact(Vector3 place, Vector3 way, float depth, Vector3 speed) => (Place, Way, Depth, Speed) = (place, way, depth, speed);
        }
    }
}
