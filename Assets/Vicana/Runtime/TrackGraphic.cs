using UnityEngine;
using UnityEngine.UI;

namespace Vicana
{
    /// <summary>Projects a lane or Hold ribbon onto the receding playfield.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TrackGraphic : MaskableGraphic
    {
        private float left, right, bottom, top;
        public void Set(float l, float r, float b, float t)
        {
            left = l; right = r; bottom = b; top = t;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float near = VicanaGameplay.DepthScale(bottom), far = VicanaGameplay.DepthScale(top);
            mesh.AddVert(new Vector3(left * near, bottom), color, Vector2.zero);
            mesh.AddVert(new Vector3(left * far, top), color, Vector2.up);
            mesh.AddVert(new Vector3(right * far, top), color, Vector2.one);
            mesh.AddVert(new Vector3(right * near, bottom), color, Vector2.right);
            mesh.AddTriangle(0, 1, 2); mesh.AddTriangle(0, 2, 3);
        }
    }
}
