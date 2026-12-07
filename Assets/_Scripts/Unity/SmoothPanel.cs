using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // A smooth panel or button background for uGUI: rounded corners, vertical gradient, thin border, soft shadow.
    // It replaces an Image with a 9-sliced sprite. All the drawing is done by the MtgPaiGow/SmoothPanel shader;
    // this class only builds a quad (a little bigger than the rect, to leave room for the shadow) and passes the sizes along.
    // The Canvas must allow the extra vertex channels TexCoord1, TexCoord2 and Tangent (Canvas > Additional Shader Channels).
    [RequireComponent(typeof(CanvasRenderer))]
    public class SmoothPanel : MaskableGraphic
    {
        [SerializeField] private Color topColor = Color.white;
        [SerializeField] private Color bottomColor = Color.gray;
        [SerializeField] private Color borderColor = new Color(1f, 1f, 1f, 0.5f);
        [SerializeField] private float radius = 24f;       // canvas pixels
        [SerializeField] private float borderWidth = 2f;
        [SerializeField] private float shadowBlur = 24f;
        [SerializeField, Range(0f, 1f)] private float shadowStrength = 0.45f;

        public void Style(Color top, Color bottom, Color border, float cornerRadius, float borderPx, float blur, float shadow)
        {
            topColor = top; bottomColor = bottom; borderColor = border;
            radius = cornerRadius; borderWidth = borderPx; shadowBlur = blur; shadowStrength = shadow;
            SetVerticesDirty();
        }

        // The two looks of the app: gold for buttons, dark glass for bands and panels.
        public void StyleGold() => Style(new Color(1f, 0.85f, 0.42f), new Color(0.93f, 0.66f, 0.20f), new Color(1f, 0.96f, 0.75f, 0.7f), 36f, 2f, 24f, 0.5f);
        public void StyleGlass() => Style(new Color(0.21f, 0.19f, 0.47f, 0.94f), new Color(0.13f, 0.12f, 0.32f, 0.94f), new Color(0.62f, 0.56f, 1f, 0.35f), 28f, 2f, 20f, 0.4f);

        // A Graphic's own colour (and the button's tint transitions) multiplies the gradient, so disabled buttons get dimmed.
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0f || r.height <= 0f) return;

            float pad = shadowBlur;                         // the quad reaches this far beyond the rect on every side
            float hw = r.width * 0.5f, hh = r.height * 0.5f;
            float rad = Mathf.Min(radius, Mathf.Min(hw, hh));
            var shape = new Vector4(hw, hh, rad, borderWidth);
            var shadow = new Vector4(shadowBlur, shadowStrength, 0f, 0f);
            var border = new Vector4(borderColor.r, borderColor.g, borderColor.b, borderColor.a);

            // Four rows: the gradient only runs between the rect's top and bottom, the outer rows keep the end colours.
            float[] ys = { hh + pad, hh, -hh, -hh - pad };
            Color[] colors = { topColor, topColor, bottomColor, bottomColor };
            float[] xs = { -hw - pad, hw + pad };

            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 2; col++)
                {
                    var local = new Vector2(xs[col], ys[row]);
                    Color32 c = colors[row] * color;
                    vh.AddVert(r.center + local, c, new Vector4(local.x, local.y, 0f, 0f), shape, shadow, Vector4.zero, Vector3.back, border);
                }
            }
            for (int row = 0; row < 3; row++)
            {
                int i = row * 2;
                // clockwise on screen (rows go from top to bottom): Unity culls the other winding
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i + 1, i + 3, i + 2);
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate() { base.OnValidate(); SetVerticesDirty(); }
#endif
    }
}
