using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Bumpolino.Presentation
{
    /// <summary>Draws what was recorded in the place of the things themselves, which go on unseen, and puts everything back in the end.</summary>
    sealed class HighlightStage
    {
        // m/s. Whatever was faster has jumped, as in a Reset, a Swap or a kick-off, and must not glide across the picture.
        const float FastestMove = 90f;
        const float FarthestShake = 1.5f;

        // They were made for a camera that is far away.
        const float SizeOfSigns = 0.55f;

        readonly HighlightRecorder recorder;
        readonly Transform root;
        readonly Dictionary<Renderer, bool> hidden = new Dictionary<Renderer, bool>();
        readonly Dictionary<Light, bool> dark = new Dictionary<Light, bool>();
        readonly Dictionary<Light, Light> lights = new Dictionary<Light, Light>();
        readonly Dictionary<LineRenderer, LineRenderer> lines = new Dictionary<LineRenderer, LineRenderer>();
        readonly Dictionary<HighlightPiece, TextMesh> texts = new Dictionary<HighlightPiece, TextMesh>();
        readonly Dictionary<Vehicle, RecordedVehicle> vehicles = new Dictionary<Vehicle, RecordedVehicle>();
        Material letters;

        public HighlightStage(HighlightRecorder recorder)
        {
            this.recorder = recorder;
            root = new GameObject("Highlights").transform;
        }

        /// <summary>Where a Vehicle is on this stage. Null if it is not to be seen.</summary>
        public RecordedVehicle? PlaceOf(Vehicle vehicle) => vehicles.TryGetValue(vehicle, out var place) && !place.IsOut ? place : (RecordedVehicle?)null;

        /// <summary>To be called in every frame, because others show them again, and new ones come.</summary>
        public void HideThings()
        {
            recorder.FindThings(Time.time);
            foreach (var part in recorder.Renderers) Hide(part);
            foreach (var light in recorder.Lights)
            {
                if (!dark.ContainsKey(light)) dark[light] = light.enabled;
                light.enabled = false;
            }
        }

        public void Hide(Renderer part)
        {
            if (!hidden.ContainsKey(part)) hidden[part] = part.forceRenderingOff;
            part.forceRenderingOff = true;
        }

        /// <summary>Everything looks as it does by itself again.</summary>
        public void Leave()
        {
            foreach (var (part, before) in hidden)
                if (part) part.forceRenderingOff = before;
            foreach (var (light, before) in dark)
                if (light) light.enabled = before;
            if (letters) Object.Destroy(letters);
            // Not if the whole scene is going.
            if (root) Object.Destroy(root.gameObject);
        }

        /// <summary>Shows a moment as it was at some time, for a single frame.</summary>
        /// <param name="moment">In the order of time.</param>
        public void Show(HighlightFrame[] moment, float seconds, Camera view)
        {
            var next = 1;
            while (next < moment.Length - 1 && moment[next].Seconds < seconds) next++;
            var (from, to) = (moment[Mathf.Min(next - 1, moment.Length - 1)], moment[Mathf.Min(next, moment.Length - 1)]);
            var share = from == to ? 0f : Mathf.Clamp01(Mathf.InverseLerp(from.Seconds, to.Seconds, seconds));
            var farthest = FarthestShake + FastestMove * (to.Seconds - from.Seconds);
            foreach (var text in texts.Values) text.gameObject.SetActive(false);
            Draw(from, to, share, farthest, view.transform.rotation);
            ShowLines(from, to, share, farthest);
            ShowLights(from, to, share, farthest);
            vehicles.Clear();
            foreach (var vehicle in from.Vehicles)
                if (vehicle.Vehicle) vehicles[vehicle.Vehicle] = Between(vehicle, to, share, farthest);
        }

        static RecordedVehicle Between(RecordedVehicle before, HighlightFrame to, float share, float farthest)
        {
            foreach (var after in to.Vehicles)
            {
                if (after.Vehicle != before.Vehicle) continue;
                if (Vector3.Distance(before.Place, after.Place) > farthest) return share < 0.5f ? before : after;
                var between = before;
                between.Place = Vector3.Lerp(before.Place, after.Place, share);
                between.Rotation = Quaternion.Slerp(before.Rotation, after.Rotation, share);
                between.Velocity = Vector3.Lerp(before.Velocity, after.Velocity, share);
                between.Size = Mathf.Lerp(before.Size, after.Size, share);
                between.Driver = Vector3.Lerp(before.Driver, after.Driver, share);
                return between;
            }
            return before;
        }

        void Draw(HighlightFrame from, HighlightFrame to, float share, float farthest, Quaternion view)
        {
            var other = 0;
            foreach (var before in from.Pieces)
            {
                while (other < to.Pieces.Count && to.Pieces[other].Number < before.Number) other++;
                var place = before.Place;
                if (other < to.Pieces.Count && to.Pieces[other].Number == before.Number)
                {
                    var after = to.Pieces[other].Place;
                    if ((after.GetColumn(3) - place.GetColumn(3)).magnitude <= farthest) place = Between(place, after, share);
                    else if (share >= 0.5f) place = after;
                }
                if (before.What.Sign is { } sign && from.PlaceOf(sign) is { } middle) place = Turned(sign, middle, from.View, view) * place;
                Draw(before, place);
            }
        }

        /// <summary>Turns something flat from the camera of that time to the one of now.</summary>
        static Matrix4x4 Turned(HighlightSign sign, Vector3 place, Quaternion before, Quaternion now)
        {
            var below = place - before * Vector3.up * sign.Above;
            return Matrix4x4.TRS(below, now * Quaternion.Inverse(before), Vector3.one * SizeOfSigns) * Matrix4x4.Translate(-below);
        }

        void Draw(HighlightFrame.Piece piece, Matrix4x4 place)
        {
            if (piece.What.IsText) ShowText(piece, place);
            var mesh = piece.What.Mesh;
            if (!mesh) return;
            for (var i = 0; i < piece.Look.Materials.Length; i++)
            {
                var material = piece.Look.Materials[i];
                if (!material) continue;
                var how = new RenderParams(material)
                {
                    matProps = piece.Look.Properties[i],
                    shadowCastingMode = piece.What.ShadowCastingMode,
                    receiveShadows = piece.What.ReceivesShadows,
                    renderingLayerMask = piece.What.RenderingLayers,
                    lightProbeUsage = LightProbeUsage.BlendProbes,
                    reflectionProbeUsage = ReflectionProbeUsage.BlendProbes
                };
                Graphics.RenderMesh(how, mesh, Mathf.Min(i, mesh.subMeshCount - 1), place);
            }
        }

        void ShowText(HighlightFrame.Piece piece, Matrix4x4 place)
        {
            if (!texts.TryGetValue(piece.What, out var text))
            {
                if (!piece.What.Renderer) return;
                texts[piece.What] = text = Object.Instantiate(piece.What.Renderer, root).GetComponent<TextMesh>();
                text.GetComponent<Renderer>().forceRenderingOff = false;
                text.gameObject.layer = 0;
                if (!letters) letters = new Material(Resources.Load<Shader>("Shaders/Letters"));
                letters.mainTexture = piece.What.Renderer.sharedMaterial.mainTexture;
                text.GetComponent<Renderer>().sharedMaterial = letters;
            }
            text.gameObject.SetActive(true);
            text.text = piece.Look.Text;
            text.transform.SetPositionAndRotation(place.GetColumn(3), place.rotation);
            text.transform.localScale = place.lossyScale;
        }

        /// <summary>Turns on the way there as well, however fast a wheel is, instead of only moving its corners.</summary>
        static Matrix4x4 Between(Matrix4x4 from, Matrix4x4 to, float share)
        {
            var between = new Matrix4x4();
            for (var axis = 0; axis < 3; axis++)
            {
                var (before, after) = ((Vector3)from.GetColumn(axis), (Vector3)to.GetColumn(axis));
                between.SetColumn(axis, Vector3.Lerp(before, after, share).normalized * Mathf.Lerp(before.magnitude, after.magnitude, share));
            }
            between.SetColumn(3, Vector4.Lerp(from.GetColumn(3), to.GetColumn(3), share));
            return between;
        }

        void ShowLines(HighlightFrame from, HighlightFrame to, float share, float farthest)
        {
            foreach (var line in lines.Values) line.enabled = false;
            foreach (var before in from.Lines)
            {
                if (!before.What) continue;
                if (!lines.TryGetValue(before.What, out var line)) lines[before.What] = line = Copy(before.What);
                var points = before.Points;
                var width = before.Width;
                foreach (var after in to.Lines)
                {
                    // A ring that begins afresh somewhere else must not fly there.
                    if (after.What != before.What || after.Points.Length != points.Length || Vector3.Distance(after.Points[0], points[0]) > farthest) continue;
                    points = points.Select((point, i) => Vector3.Lerp(point, after.Points[i], share)).ToArray();
                    width = Mathf.Lerp(width, after.Width, share);
                }
                line.enabled = true;
                line.forceRenderingOff = false;
                line.positionCount = points.Length;
                line.SetPositions(points);
                line.widthMultiplier = width;
            }
        }

        LineRenderer Copy(LineRenderer original)
        {
            var copy = Object.Instantiate(original, root);
            copy.useWorldSpace = true;
            var properties = new MaterialPropertyBlock();
            original.GetPropertyBlock(properties);
            copy.SetPropertyBlock(properties);
            copy.gameObject.SetActive(true);
            return copy;
        }

        void ShowLights(HighlightFrame from, HighlightFrame to, float share, float farthest)
        {
            foreach (var light in lights.Values) light.enabled = false;
            foreach (var before in from.Lights)
            {
                if (!before.What) continue;
                if (!lights.TryGetValue(before.What, out var light)) lights[before.What] = light = Copy(before.What);
                var (place, rotation, intensity) = (before.Place, before.Rotation, before.Intensity);
                foreach (var after in to.Lights)
                {
                    if (after.What != before.What || Vector3.Distance(after.Place, place) > farthest) continue;
                    (place, rotation, intensity) = (Vector3.Lerp(place, after.Place, share), Quaternion.Slerp(rotation, after.Rotation, share), Mathf.Lerp(intensity, after.Intensity, share));
                }
                light.enabled = true;
                light.transform.SetPositionAndRotation(place, rotation);
                light.intensity = intensity;
            }
        }

        /// <summary>Nothing but the Light itself.</summary>
        Light Copy(Light original)
        {
            var copy = Object.Instantiate(original, root);
            foreach (Transform part in copy.transform) Object.Destroy(part.gameObject);
            foreach (var other in copy.GetComponents<MonoBehaviour>())
                if (other is not UniversalAdditionalLightData) Object.Destroy(other);
            foreach (var other in copy.GetComponents<Renderer>()) Object.Destroy(other);
            copy.gameObject.SetActive(true);
            return copy;
        }
    }
}
