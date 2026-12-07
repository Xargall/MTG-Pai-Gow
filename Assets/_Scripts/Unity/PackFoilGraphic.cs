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
        private const int Teeth = 44;             // zigzag teeth along one edge (2 vertices each)
        private const int BodyRows = 14;
        private const int CrimpRows = 6;          // vertical subdivisions of one crimp band (the shading profile runs across them)
        private const float ShadowHeight = 0.012f; // how far below the seam its shadow starts, relative to the pack          // vertical subdivisions of the smooth body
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

            float crimp = h * CrimpHeight, depth = h * ToothDepth, shadow = h * ShadowHeight;
            int cols = Teeth * 2;

            // Rows from top to bottom: the top crimp (outer edge ... seam), the body (its first and last row carry
            // the shadow of the seam), the bottom crimp (seam ... outer edge). t = 0 on the outer edge, 1 on the seam, -1 in the body.
            var rows = new System.Collections.Generic.List<(float y, float t, bool shade)>();
            for (int k = 0; k <= CrimpRows; k++) rows.Add((crimp * k / CrimpRows, k / (float)CrimpRows, false));
            for (int j = 0; j <= BodyRows; j++)
                rows.Add((Mathf.Lerp(crimp + shadow, h - crimp - shadow, j / (float)BodyRows), -1f, j == 0 || j == BodyRows));
            for (int k = CrimpRows; k >= 0; k--) rows.Add((h - crimp * k / CrimpRows, k / (float)CrimpRows, false));

            for (int row = 0; row < rows.Count; row++)
            {
                var (yFromTop, t, shade) = rows[row];
                bool topEdge = row == 0, bottomEdge = row == rows.Count - 1;
                float v = yFromTop / h;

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
                    vh.AddVert(position, VertexColor(u, v, col, t, shade), new Vector2(u, 1f - v));
                }
            }

            for (int row = 0; row < rows.Count - 1; row++)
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

        private Color VertexColor(float u, float v, int col, float crimpT, bool shade)
        {
            Color c = Color.Lerp(topColor, bottomColor, v);

            // darker towards the left and right edge
            float edge = Mathf.Min(u, 1f - u);
            c *= Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, edge / 0.12f));

            float light = 0f;
            if (crimpT >= 0f)
            {
                // ridges: the dark/light columns are strongest in the middle of the band and flatten out at both rims
                float ridge = col % 2 == 0 ? 0f : 1f;
                float contrast = Mathf.Sin(Mathf.PI * Mathf.Clamp01(crimpT)) * 0.6f + 0.25f;
                c *= Mathf.Lerp(0.78f, 0.78f - contrast * 0.45f, ridge);
                // bright rim on the outer edge and a bright seam line where the crimp meets the body: foil catching the light
                light += 0.22f * Mathf.Clamp01(1f - crimpT / 0.25f) + 0.28f * Mathf.Clamp01((crimpT - 0.75f) / 0.25f);
            }
            else if (shade) c *= 0.55f; // the seam casts a soft shadow on the body below it

            // highlights: one fixed soft reflection and one moving stripe, both slanted
            float slant = u + 0.35f * v;
            float moving = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(slant - (_shine * 1.7f - 0.3f)) / 0.14f), 2f) * 0.45f;
            float fixedLight = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(slant - 0.28f) / 0.10f), 2f) * 0.12f;
            light += moving + fixedLight;
            c.r += light; c.g += light; c.b += light;
            c.a = 1f;

            return c * color; // Graphic.color is a tint on top (alpha too)
        }
    }
}
