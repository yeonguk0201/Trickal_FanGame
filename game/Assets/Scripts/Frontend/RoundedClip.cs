using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Menu-3: clips an Image to a rounded rectangle centred on its pivot, with a smooth edge (a stencil Mask leaves
    // jagged corners). Writes the shape into TexCoord1/TexCoord2 for the TrickalFanGame/UI/RoundedClip material.
    [RequireComponent(typeof(Graphic))]
    [DisallowMultipleComponent]
    public sealed class RoundedClip : UnityEngine.UI.BaseMeshEffect
    {
        [SerializeField] private Vector2 size = new(100f, 100f);
        [SerializeField, Min(0f)] private float radius = 20f;

        public Vector2 Size => size;
        public float Radius => radius;

        public void Configure(Vector2 clipSize, float cornerRadius)
        {
            size = clipSize;
            radius = cornerRadius;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            Vector2 half = size * 0.5f;
            UIVertex vertex = default;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.uv1 = new Vector4(vertex.position.x, vertex.position.y, half.x, half.y);
                vertex.uv2 = new Vector4(radius, 0f, 0f, 0f);
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
