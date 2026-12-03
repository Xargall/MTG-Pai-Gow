// A smooth UI panel drawn by maths instead of a texture: rounded rectangle (signed distance field), vertical gradient,
// a thin inner border line and a soft drop shadow. Pairs with SmoothPanel.cs, which feeds the sizes through the mesh.
// Because the shape is computed per pixel it stays razor sharp at any size or screen scale (no 9-slice, no pixel corners).
Shader "MtgPaiGow/SmoothPanel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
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

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;       // gradient: top vertices and bottom vertices carry different colours
                float4 uv0 : TEXCOORD0;     // xy = position in pixels from the panel centre
                float4 uv1 : TEXCOORD1;     // xy = half size, z = corner radius, w = border width (pixels)
                float4 uv2 : TEXCOORD2;     // x = shadow blur (pixels), y = shadow strength
                float4 border : TANGENT;    // border colour
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 p : TEXCOORD0;
                float4 shape : TEXCOORD1;
                float2 shadow : TEXCOORD2;
                fixed4 border : TEXCOORD3;
                float4 world : TEXCOORD4;
            };

            float4 _ClipRect;

            v2f vert (appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.p = v.uv0.xy;
                o.shape = v.uv1;
                o.shadow = v.uv2.xy;
                o.border = v.border;
                return o;
            }

            // Distance from point p to a rounded box (negative inside).
            float RoundBox(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - halfSize + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float d = RoundBox(i.p, i.shape.xy, i.shape.z);
                float w = max(fwidth(d), 1e-4);                      // one screen pixel in panel units: anti-aliasing at any scale
                float cover = saturate(0.5 - d / w);                 // 1 inside the shape, 0 outside, soft over one pixel

                // inner border: a band of width shape.w just inside the edge
                float borderMask = saturate(0.5 + (d + i.shape.w) / w);
                fixed3 rgb = lerp(i.color.rgb, i.border.rgb, borderMask * i.border.a);

                // soft shadow: the same box, pushed down, faded over the blur distance
                float blur = max(i.shadow.x, 1.0);
                float ds = RoundBox(i.p - float2(0.0, -blur * 0.35), i.shape.xy, i.shape.z);
                float sh = pow(saturate(0.5 - ds / blur), 2.0) * i.shadow.y;

                float a = cover * i.color.a + sh * (1.0 - cover * i.color.a);
                fixed3 outRgb = (rgb * cover * i.color.a) / max(a, 1e-4);   // shadow is black: it only darkens where nothing else is
                fixed4 c = fixed4(outRgb, a);

                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
