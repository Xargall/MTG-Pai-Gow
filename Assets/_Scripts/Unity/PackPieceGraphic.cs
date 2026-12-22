using MtgPaiGow.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // One half of a pack that is being torn open: the body (below the tear line) or the strip (above it).
    // Both show the same picture of the whole pack; each mesh covers only its part, and along the tear its edge is the
    // ragged TearEdge line, so the two fit together like puzzle pieces. The strip also bends: from the tip of the tear
    // backwards it peels up and curls, like a strip of foil that is being pulled off.
    // Drawn by the MtgPaiGow/PackPiece shader (back of the foil, glowing rim). The Canvas must allow TexCoord1.
    [RequireComponent(typeof(CanvasRenderer))]
    public class PackPieceGraphic : MaskableGraphic
    {
        public enum Part { Body, Strip }

        private const int Columns = 56;             // across the pack: enough to follow the teeth (about 90 teeth) and the bend
        private const int StripRows = 6;            // across the strip's height
        private const float TeethHeight = 9f;       // pixels: how far the edge swings up and down
        private const float CurlRadius = 180f;      // pixels: the smaller, the tighter the strip curls
        private const float CurlAngle = 2.4f;       // radians (about 137 degrees): how far the strip turns away at the end of the curl

        [SerializeField] private Part part;
        private Texture _texture;
        private float _tipU;            // 0..1 how far along the top edge the tear has gone
        private float _tearV = 0.925f;  // the tear line as a fraction of the pack height
        private int _seed;
        private float _curl = 1f;       // 1 = peels and curls; 0 = stays flat (Reduce Motion)

        public override Texture mainTexture => _texture;

        public void Setup(Part which, Texture picture, float tearV, int seed)
        {
            part = which;
            _texture = picture;
            _tearV = tearV;
            _seed = seed;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        // tipU: how far the tear has gone (0..1). curl: 1 normally, 0 for a strip that stays flat.
        public void SetTear(float tipU, float curl)
        {
            if (Mathf.Approximately(tipU, _tipU) && Mathf.Approximately(curl, _curl)) return;
            _tipU = tipU;
            _curl = curl;
            SetVerticesDirty();
        }

        // Where the cut runs at column u, as a fraction of the pack height: straight where it is not torn yet,
        // ragged behind the tip (fading in over 3 % of the width, so there is no step at the tip).
        private float CutV(float u, float height, out float tornAmount)
        {
            tornAmount = Mathf.Clamp01((_tipU - u) / 0.03f);
            return _tearV + tornAmount * TearEdge.Jag(u, _seed) * TeethHeight / height;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float w = r.width, h = r.height;
            if (w <= 0f || h <= 0f) return;

            int rows = part == Part.Body ? 2 : StripRows;
            for (int row = 0; row <= rows; row++)
            {
                for (int col = 0; col <= Columns; col++)
                {
                    float u = (float)col / Columns;
                    float cutV = CutV(u, h, out float torn);
                    float far = (1f - torn) * 1000f; // not torn here: the glowing rim is far away

                    float v;
                    Vector2 pos;
                    Vector4 aux;
                    if (part == Part.Body)
                    {
                        v = Mathf.Lerp(0f, cutV, (float)row / rows);
                        pos = new Vector2(r.xMin + u * w, r.yMin + v * h);
                        aux = new Vector4(0f, (cutV - v) * h + far, 1f, 0f);
                    }
                    else
                    {
                        v = Mathf.Lerp(cutV, 1f, (float)row / rows);
                        pos = StripPoint(r, u, (v - _tearV) * h, out float turn);
                        aux = new Vector4(Mathf.SmoothStep(0f, 1f, (turn - 1.0f) / 0.6f), (v - cutV) * h + far, 1f - 0.8f * Mathf.Clamp01(turn / CurlAngle), 0f);
                    }
                    vh.AddVert(pos, color, new Vector4(u, v, 0f, 0f), aux, Vector4.zero, Vector4.zero, Vector3.back, Vector4.zero);
                }
            }

            int stride = Columns + 1;
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < Columns; col++)
                {
                    int i = row * stride + col;
                    vh.AddTriangle(i, i + stride, i + stride + 1);
                    vh.AddTriangle(i, i + stride + 1, i + 1);
                }
        }

        // Position of a point of the strip: column u, height above the nominal tear line. Behind the tip the strip follows a curve
        // that starts flat and turns up (the turning angle grows with the distance s from the tip, up to CurlAngle);
        // the height is measured along the curve's normal. Also gives the turning angle (for the back of the foil).
        private Vector2 StripPoint(Rect r, float u, float aboveLine, out float turn)
        {
            float w = r.width, h = r.height;
            float flatX = r.xMin + u * w;
            float lineY = r.yMin + _tearV * h;
            turn = 0f;
            float s = (_tipU - u) * w; // distance behind the tip, in pixels
            if (_curl <= 0f || s <= 0f) return new Vector2(flatX, lineY + aboveLine);

            float tipX = r.xMin + _tipU * w;
            float k = 1f / CurlRadius;
            float maxTurn = CurlAngle * _curl;
            float sBend = maxTurn / k; // beyond this distance the strip runs straight along its final direction
            float sc = Mathf.Min(s, sBend);
            turn = k * sc;

            // centre line of the strip: heading (-cos t, sin t) with t = k * s, integrated
            float x = tipX - Mathf.Sin(turn) / k;
            float y = lineY + (1f - Mathf.Cos(turn)) / k;
            if (s > sBend)
            {
                float extra = s - sBend;
                x += -Mathf.Cos(maxTurn) * extra;
                y += Mathf.Sin(maxTurn) * extra;
            }
            float t = turn;
            return new Vector2(x + Mathf.Sin(t) * aboveLine, y + Mathf.Cos(t) * aboveLine);
        }
    }
}
