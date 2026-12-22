// One half of a torn pack (the body or the strip), drawn from the picture of the whole pack.
// On top of the plain picture it adds two things that the mesh passes along in TEXCOORD1:
//   x = how far the piece is turned over (0 = front, 1 = we see its back: plain silver foil)
//   y = distance from the torn edge in pixels (a hot, glowing rim along the tear)
//   z = a little shading for the curl (1 = facing us)
// The picture comes from a RenderTexture drawn with alpha blending, so its colours are already multiplied by its alpha:
// the blend mode is "One OneMinusSrcAlpha".
// The Canvas must allow the extra vertex channel TexCoord1 (Canvas > Additional Shader Channels).
Shader "MtgPaiGow/PackPiece"
{
    Properties
    {
        [PerRendererData] _MainTex ("Pack picture", 2D) = "white" {}
        _Silver ("Foil on the back", Color) = (0.86, 0.88, 0.97, 1)
        _Rim ("Torn edge (rgb) and strength (a)", Color) = (1, 0.9, 0.78, 1)
        _SpecPos ("Highlight position along the pack diagonal (0 to 1)", Float) = 0.3
        _Spec ("Highlight strength", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 aux : TEXCOORD1;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 aux : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Silver;
            fixed4 _Rim;
            float _SpecPos;
            fixed _Spec;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.aux = v.aux;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv); // colours already multiplied by alpha
                // the pack art is a little see-through (alpha 0.85 to 0.97), so the cards behind it would shine through:
                // push everything that is mostly there to fully there, and keep only the soft rim of the silhouette
                fixed solid = smoothstep(0.55, 0.8, t.a);
                t.rgb = t.rgb / max(t.a, 0.001) * solid;
                t.a = solid;

                // the back of the foil: plain silver with a soft light, same outline as the front
                float back = saturate(i.aux.x);
                fixed3 silver = _Silver.rgb * (0.35 + 0.65 * saturate(i.aux.z)) * t.a; // darker than the front, and shaded harder where it bends away
                t.rgb = lerp(t.rgb, silver, back);

                // the torn edge glows: a sharp white-hot line and a wider soft halo
                float core = exp(-i.aux.y * 0.35);
                float halo = exp(-i.aux.y * 0.05);
                t.rgb += _Rim.rgb * 1.5 * (core + 0.25 * halo) * _Rim.a * t.a;

                // a soft diagonal streak of light on the front, as on a shiny foil; the controller slides it with the swipe.
                // d is the distance from the streak's centre line, measured along the pack's diagonal
                float d = i.uv.x * 0.7 + i.uv.y * 0.3 - _SpecPos;
                t.rgb += (exp(-d * d * 160.0) * _Spec * (1.0 - back)) * t.a;

                // the Graphic's colour fades and tints the piece (premultiplied)
                t.rgb *= i.color.rgb * i.color.a;
                t.a *= i.color.a;
                return t;
            }
            ENDCG
        }
    }
}
