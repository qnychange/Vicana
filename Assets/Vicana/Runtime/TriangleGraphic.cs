using UnityEngine;
using UnityEngine.UI;

namespace Vicana
{
    /// <summary>A crisp, text-free upward gesture marker for Flick notes.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TriangleGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            mesh.AddVert(new Vector3(r.xMin, r.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector3(r.center.x, r.yMax), color, Vector2.up);
            mesh.AddVert(new Vector3(r.xMax, r.yMin), color, Vector2.right);
            mesh.AddTriangle(0, 1, 2);
        }
    }
}
