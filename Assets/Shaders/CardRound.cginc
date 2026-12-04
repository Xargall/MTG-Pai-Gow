// Rounded card corners for UI shaders: returns 1 inside the card, 0 outside, with a 1 px soft edge.
// radius is a fraction of the card width; aspect is width / height of the card (63:88).
float CardRoundAlpha(float2 uv, float radius, float aspect)
{
    float2 half_ = float2(aspect, 1.0) * 0.5;
    float r = radius * aspect;
    float2 p = (uv - 0.5) * float2(aspect, 1.0);
    float d = length(max(abs(p) - (half_ - r), 0.0)) - r;
    return saturate(0.5 - d / max(fwidth(d), 1e-5));
}
