// Foil look for a booster pack, drawn OVER the key art: crinkles plus a glossy highlight that follows the pointer.
// The crinkles are a bumpy height field (value noise, stretched sideways); its slope gives a normal per pixel, and the
// highlight is a plain Blinn-Phong specular from a light placed at the pointer (global _PackLight, screen 0..1).
// The light works in SCREEN space on purpose: all packs, and both halves of a tearing pack, shine in step.
// Output is black (creases) and white-ish (highlight) with alpha, so the art below stays visible.
Shader "MtgPaiGow/PackGloss"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Intensity ("Highlight strength", Range(0, 3)) = 0.3
        _Wrinkle ("Crinkle depth", Range(0, 1)) = 0.07
        _Shine ("Highlight tightness", Range(4, 200)) = 45

        // standard UI properties, so masks keep working
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; float4 sp : TEXCOORD2; };

            fixed4 _Color;
            float4 _ClipRect;
            float _Intensity, _Wrinkle, _Shine;
            float4 _PackLight; // xy = pointer in screen 0..1 (set by PackView every frame)

            v2f vert (appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.sp = ComputeScreenPos(o.pos);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // the crinkled foil surface: broad folds plus finer creases, stretched along the pack's height
            float Height(float2 uv)
            {
                float2 q = uv * float2(5.0, 2.0);
                return VNoise(q) * 0.75 + VNoise(q * 2.1 + 7.1) * 0.25;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float e = 0.004;
                float gx = (Height(uv + float2(e, 0)) - Height(uv - float2(e, 0))) / (2.0 * e);
                float gy = (Height(uv + float2(0, e)) - Height(uv - float2(0, e))) / (2.0 * e);
                float3 n = normalize(float3(-gx * _Wrinkle, -gy * _Wrinkle, 1.0));

                float2 spos = i.sp.xy / i.sp.w;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 toLight = (_PackLight.xy - spos) * float2(aspect, 1.0);
                float3 l = normalize(float3(toLight, 0.45));
                float3 h = normalize(l + float3(0, 0, 1));

                float spec = pow(saturate(dot(n, h)), _Shine) * _Intensity;
                float glow = exp(-dot(toLight, toLight) * 12.0) * 0.12 * _Intensity;
                float dark = saturate(l.z - dot(n, l)) * 0.5; // creases that face away from the light

                // a faint rainbow in the highlight, like holographic foil
                float3 rainbow = 0.5 + 0.5 * cos(6.2831853 * (spos.x * 0.8 + spos.y * 0.6 + n.x * 1.5 + float3(0.0, 0.33, 0.67)));
                float3 tint = lerp(float3(1, 1, 1), rainbow * 1.4, 0.35);

                float lit = spec + glow;
                float total = lit + dark;
                fixed4 c = fixed4(tint * lit / max(total, 1e-4), saturate(total));
                c *= i.color;

                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
