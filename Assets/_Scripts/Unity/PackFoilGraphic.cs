using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // The foil wrapper of a booster pack, drawn as ONE mesh instead of an image:
    //  - zigzag top and bottom edges with a darker, ridged "crimp" band behind them (the heat-sealed ends),
    //  - a smooth body whose colour fades from top to bottom and darkens towards the sides (looks puffy),
    //  - a diagonal highlight stripe that sweeps across (Shine), like light moving over foil.
    // All colours are vertex colours, so it needs no texture and scales to any size.
    [RequireComponent(typeof(CanvasRenderer))] // without it a Graphic has nothing to draw with
    public class PackFoilGraphic : MaskableGraphic
    {
        private const int Teeth = 24;             // zigzag teeth along one edge (2 vertices each)
        private const int BodyRows = 14;          // vertical subdivisions of the smooth body
        private const float CrimpHeight = 0.065f; // height of one crimp band, relative to the pack
        private const float ToothDepth = 0.007f;  // how far the teeth dip in, relative to the pack

        [SerializeField] private Color topColor = new Color(0.17f, 0.20f, 0.50f);
        [SerializeField] private Color bottomColor = new Color(0.07f, 0.08f, 0.26f);

        private float _shine;

        // Position of the highlight stripe: 0 = left edge ... 1 = right edge, above 1 = resting off-screen.
        public float Shine
        {
            get => _shine;
            set
            {
                if (Mathf.Approximately(_shine, value)) return;
                _shine = value;
                SetVerticesDirty();
            }
        }

        public void SetColors(Color top, Color bottom)
        {
            topColor = top;
            bottomColor = bottom;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float w = r.width, h = r.height;
            if (w <= 0f || h <= 0f) return;

            float crimp = h * CrimpHeight, depth = h * ToothDepth;
            int cols = Teeth * 2;
            int rowCount = BodyRows + 3; // top edge, crimp end, BodyRows more body rows, bottom edge

            for (int row = 0; row < rowCount; row++)
            {
                bool topEdge = row == 0, bottomEdge = row == rowCount - 1;
                float yFromTop = topEdge ? 0f
                    : bottomEdge ? h
                    : crimp + (h - 2f * crimp) * (row - 1) / BodyRows;
                float v = yFromTop / h;
                bool inCrimp = row <= 1 || row >= rowCount - 2;

                // slightly narrower at the sealed ends than in the middle: a pillow shape
                float inset = w * 0.015f * (1f - Mathf.Sin(Mathf.PI * v));

                for (int col = 0; col <= cols; col++)
                {
                    float u = col / (float)cols;
                    float y = yFromTop;
                    if (col % 2 == 1) // odd columns dip inwards: that is the zigzag
                    {
                        if (topEdge) y += depth;
                        if (bottomEdge) y -= depth;
                    }
                    var position = new Vector3(r.xMin + inset + u * (w - 2f * inset), r.yMax - y);
                    vh.AddVert(position, VertexColor(u, v, col, inCrimp), new Vector2(u, 1f - v));
                }
            }

            for (int row = 0; row < rowCount - 1; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int i = row * (cols + 1) + col;
                    // clockwise on screen: Unity culls triangles wound the other way
                    vh.AddTriangle(i, i + 1, i + cols + 1);
                    vh.AddTriangle(i + 1, i + cols + 2, i + cols + 1);
                }
            }
        }

        private Color VertexColor(float u, float v, int col, bool inCrimp)
        {
            Color c = Color.Lerp(topColor, bottomColor, v);

            // darker towards the left and right edge
            float edge = Mathf.Min(u, 1f - u);
            c *= Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, edge / 0.12f));

            // crimp ridges: alternating dark and darker columns, so the heat seal looks corrugated
            if (inCrimp) c *= col % 2 == 0 ? 0.65f : 0.42f;

            // highlights: one fixed soft reflection and one moving stripe, both slanted
            float slant = u + 0.35f * v;
            float moving = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(slant - (_shine * 1.7f - 0.3f)) / 0.14f), 2f) * 0.45f;
            float fixedLight = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(slant - 0.28f) / 0.10f), 2f) * 0.12f;
            float light = moving + fixedLight;
            c.r += light; c.g += light; c.b += light;
            c.a = 1f;

            return c * color; // Graphic.color is a tint on top (alpha too)
        }
    }
}
