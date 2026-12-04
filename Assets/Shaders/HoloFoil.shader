// Holographic foil for UI images (rare and mythic cards). Unlit, made for RawImage/Image.
// Three layers over the card picture: a slowly drifting rainbow, a light stripe sweeping across, and twinkling glitter dots.
// Pure time-driven (a phone's tilt sensor could drive it later). Based on the ideas of Unity's Unite 2025 "Making It Shine" talk
// (CC0 sample project), but written from scratch for uGUI: Shader Graph samples target lit 3D meshes.
Shader "MtgPaiGow/HoloFoil"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Strength ("Rainbow strength", Range(0, 2)) = 0.6
        _Glitter ("Glitter strength", Range(0, 2)) = 0.5
        _Radius ("Corner radius (fraction of width)", Range(0, 0.5)) = 0.05
        _Aspect ("Card width / height", Float) = 0.7167

        // standard UI properties, so masks (RectMask2D, Mask) keep working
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
            #include "CardRound.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;
            float _Strength, _Glitter, _Radius, _Aspect;

            v2f vert (appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float2 uv = i.uv;
                float t = _Time.y;
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));

                // 1. rainbow: a cosine palette along a slanted, slowly moving, slightly wavy axis.
                //    Bright areas (the white text box) get less, so the card text stays readable.
                float axis = uv.x * 0.9 + uv.y * 0.7 + t * 0.12 + sin(uv.y * 6.0 + t * 0.7) * 0.08;
                float3 rainbow = 0.5 + 0.5 * cos(6.2831853 * (axis + float3(0.0, 0.33, 0.67)));
                float mask = lerp(1.0, 0.35, smoothstep(0.55, 0.95, lum));
                c.rgb *= 1.0 + (rainbow - 0.5) * _Strength * mask;

                // 2. a light stripe sweeping across (like the one on the packs), tinted by the rainbow
                float s = frac(uv.x + uv.y * 0.6 - t * 0.25);
                float band = pow(saturate(1.0 - abs(s - 0.5) * 7.0), 2.0);
                c.rgb += band * _Strength * 0.35 * (0.5 + rainbow);

                // 3. glitter: a grid of cells, ~7 % of them hold a round dot that twinkles with its own phase
                float2 grid = float2(60.0, 84.0);
                float2 cell = floor(uv * grid);
                float h = Hash(cell);
                float twinkle = saturate(sin(t * 3.0 + h * 40.0));
                float dist = length(frac(uv * grid) - 0.5);
                float dot_ = step(0.93, h) * twinkle * smoothstep(0.4, 0.0, dist);
                c.rgb += dot_ * _Glitter;

                c.a *= CardRoundAlpha(uv, _Radius, _Aspect);

                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
