using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // A vertical colour gradient as a UI element: two triangles with a different colour at the top and bottom vertices.
    [RequireComponent(typeof(CanvasRenderer))]
    public class GradientGraphic : MaskableGraphic
    {
        public Color top = Color.white;
        public Color bottom = Color.black;

        public void SetColors(Color topColor, Color bottomColor)
        {
            top = topColor;
            bottom = bottomColor;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            vh.AddVert(new Vector3(r.xMin, r.yMin), bottom * color, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin, r.yMax), top * color, Vector2.up);
            vh.AddVert(new Vector3(r.xMax, r.yMax), top * color, Vector2.one);
            vh.AddVert(new Vector3(r.xMax, r.yMin), bottom * color, Vector2.right);
            vh.AddTriangle(0, 1, 2); // clockwise: Unity culls the other direction
            vh.AddTriangle(0, 2, 3);
        }
    }
}
