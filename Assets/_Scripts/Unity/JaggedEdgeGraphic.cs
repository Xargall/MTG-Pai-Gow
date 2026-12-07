using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // A strip with one straight edge and one torn, jagged edge, like the inside of ripped foil.
    // Teeth have a fixed width in pixels, so making the strip wider just reveals more teeth (the tear can "grow").
    // The tooth heights come from a hash of the tooth number: random-looking, but identical every frame.
    [RequireComponent(typeof(CanvasRenderer))]
    public class JaggedEdgeGraphic : MaskableGraphic
    {
        private const float ToothWidth = 11f;

        public bool pointsDown = true; // true: straight edge on top, teeth hang down

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 1f || r.height <= 1f) return;

            int teeth = Mathf.Max(1, Mathf.CeilToInt(r.width / ToothWidth));
            Color bright = Color.Lerp(color, Color.white, 0.55f), dark = color * new Color(0.65f, 0.68f, 0.8f, 1f); // the ragged side is a bit darker
            for (int i = 0; i <= teeth; i++)
            {
                float x = r.xMin + Mathf.Min(i * ToothWidth, r.width);
                float depth = (0.3f + 0.45f * Hash(i) + 0.25f * Hash(i / 3 + 101)) * r.height; // fine teeth plus a slower wobble
                float yBase = pointsDown ? r.yMax : r.yMin;
                float yEdge = pointsDown ? r.yMax - depth : r.yMin + depth;
                vh.AddVert(new Vector3(x, yBase), bright, Vector2.zero);
                vh.AddVert(new Vector3(x, yEdge), dark, Vector2.zero);
            }
            for (int i = 0; i < teeth; i++)
            {
                int a = 2 * i, b = a + 1, c = a + 2, d = a + 3; // a/b: base/edge on the left, c/d: on the right
                if (pointsDown) { vh.AddTriangle(a, c, d); vh.AddTriangle(a, d, b); }
                else { vh.AddTriangle(a, b, d); vh.AddTriangle(a, d, c); } // mirrored, so still clockwise
            }
        }

        private static float Hash(int i)
        {
            float s = Mathf.Sin(i * 12.9898f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }
    }
}
