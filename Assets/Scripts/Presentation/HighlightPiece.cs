using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bumpolino.Presentation
{
    /// <summary>Something that is drawn as a single mesh, such as a wheel. Known for as long as it may be shown again, even if it is gone from the scene.</summary>
    sealed class HighlightPiece
    {
        static readonly int ColourId = Shader.PropertyToID("_BaseColor");
        static readonly int SpreadId = Shader.PropertyToID("_Spread");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        static readonly int NearId = Shader.PropertyToID("_Near");

        static readonly List<Material> Found = new List<Material>();
        static MaterialPropertyBlock Now;

        readonly MeshFilter filter;
        readonly TextMesh text;
        readonly bool isMeshGoneWithIt;
        readonly bool isRepainted;
        Look last;
        Mesh mesh;
        Material firstMaterial;
        bool isMeshOwn;

        public HighlightPiece(MeshRenderer renderer, HighlightSign sign, bool isRepainted, bool isMeshGoneWithIt)
        {
            (Renderer, Transform, GameObject) = (renderer, renderer.transform, renderer.gameObject);
            (Sign, this.isRepainted, this.isMeshGoneWithIt) = (sign, isRepainted, isMeshGoneWithIt);
            filter = renderer.GetComponent<MeshFilter>();
            IsText = renderer.TryGetComponent(out text);
            (ShadowCastingMode, ReceivesShadows, RenderingLayers) = (renderer.shadowCastingMode, renderer.receiveShadows, renderer.renderingLayerMask);
        }

        public MeshRenderer Renderer { get; }

        public Transform Transform { get; }

        public GameObject GameObject { get; }

        /// <summary>Whether it is made of letters, which only Unity can draw.</summary>
        public bool IsText { get; }

        /// <summary>What it belongs to if it always turns to the camera. Null for everything else.</summary>
        public HighlightSign Sign { get; }

        public ShadowCastingMode ShadowCastingMode { get; }

        public bool ReceivesShadows { get; }

        public uint RenderingLayers { get; }

        /// <summary>None if it has never been seen.</summary>
        public Mesh Mesh
        {
            get
            {
                if (mesh || !filter) return mesh;
                mesh = filter.sharedMesh;
                if (!isMeshGoneWithIt || !mesh) return mesh;
                mesh = Object.Instantiate(mesh);
                isMeshOwn = true;
                return mesh;
            }
        }

        /// <summary>Its materials and colours at the moment.</summary>
        public Look LookNow()
        {
            var first = Renderer.sharedMaterial;
            if (last != null && ReferenceEquals(first, firstMaterial) && !(isRepainted && last.IsRepainted(Renderer)) && (!IsText || ReferenceEquals(text.text, last.Text) || text.text == last.Text)) return last;
            firstMaterial = first;
            return last = new Look(Renderer, IsText ? text.text : null);
        }

        public void Remove()
        {
            if (isMeshOwn) Object.Destroy(mesh);
        }

        /// <summary>What a piece is painted with.</summary>
        public sealed class Look
        {
            public readonly Material[] Materials;

            /// <summary>For each of the materials. Null where it looks as usual.</summary>
            public readonly MaterialPropertyBlock[] Properties;

            /// <summary>None if it is not made of letters.</summary>
            public readonly string Text;

            readonly (Color, float, float, float) changing;

            public Look(Renderer renderer, string text)
            {
                Text = text;
                renderer.GetSharedMaterials(Found);
                Materials = Found.ToArray();
                Properties = new MaterialPropertyBlock[Materials.Length];
                changing = WhatChanges(renderer);
                if (!renderer.HasPropertyBlock()) return;
                for (var i = 0; i < Materials.Length; i++)
                {
                    var properties = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(properties, i);
                    if (properties.isEmpty) renderer.GetPropertyBlock(properties);
                    if (!properties.isEmpty) Properties[i] = properties;
                }
            }

            public bool IsRepainted(Renderer renderer) => WhatChanges(renderer) != changing;

            static (Color, float, float, float) WhatChanges(Renderer renderer)
            {
                renderer.GetPropertyBlock(Now ??= new MaterialPropertyBlock());
                return (Now.GetColor(ColourId), Now.GetFloat(SpreadId), Now.GetFloat(StrengthId), Now.GetFloat(NearId));
            }
        }
    }

    /// <summary>Something flat that always turns to the camera.</summary>
    sealed class HighlightSign
    {
        public readonly Transform Transform;

        /// <summary>m that it is above its place, as seen from the camera.</summary>
        public readonly float Above;

        public HighlightSign(Transform transform, float above) => (Transform, Above) = (transform, above);
    }

    /// <summary>Shows something flat that always turns to the camera, so that it can be turned to another one later on.</summary>
    interface ITurnsToCamera
    {
        /// <summary>All that there are at the moment, with the m that they are above their place as seen from the camera.</summary>
        IEnumerable<(Transform sign, float above)> Signs { get; }
    }

    /// <summary>Changes the colour of something, or how much of it is to be seen, from one frame to the next, with properties of its renderer.</summary>
    interface IRepaints
    {
        IEnumerable<Renderer> Repainted { get; }
    }
}
