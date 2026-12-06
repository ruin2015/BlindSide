// The intro hologram's "city viewer" look (IntroHologram, city style): solid blocks, unlit. A dark body (_Color) with a lighter
// roof (_TopColor on faces that look up, sides shaded a little by which way they face), each face outlined by a thin line of
// constant screen width (_EdgeColor; from a 0..1-per-face UV set: _EdgeUV 0 = the first set — the map's wall cubes —, 1 = the
// second — the street set's far house; _EdgeWidth 0 = no outline), and optionally diagonal hatching in world space (_Hatch: the
// target building). _Reveal builds the object up from the ground as Blindside/Hologram does (the build-up edge glowing),
// _Alpha fades it toward black (the view's ground).
Shader "Blindside/HoloSolid"
{
    Properties
    {
        _Color ("Body colour", Color) = (0.05, 0.09, 0.17, 1)
        _TopColor ("Top colour", Color) = (0.1, 0.17, 0.3, 1)
        _EdgeColor ("Edge colour", Color) = (0.35, 0.5, 0.75, 1)
        _EdgeWidth ("Edge width (px)", Range(0, 6)) = 1.2
        _EdgeUV ("Edge UV set (0 / 1)", Float) = 0
        _Hatch ("Hatch strength", Range(0, 1)) = 0
        _HatchColor ("Hatch colour", Color) = (0.3, 0.22, 0.02, 1)
        _HatchDensity ("Hatch lines per metre", Float) = 1.6
        _Reveal ("Reveal height (m, from y0)", Float) = 1000
        _RevealBase ("Reveal base y", Float) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        ZWrite On
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _TopColor, _EdgeColor, _HatchColor;
                float _EdgeWidth, _EdgeUV, _Hatch, _HatchDensity, _Reveal, _RevealBase, _Alpha;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = _EdgeUV > 0.5 ? i.uv2 : i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // build-up from the ground: hidden above the reveal line, a bright band at it
                float above = i.positionWS.y - (_RevealBase + _Reveal);
                clip(-above);
                float front = saturate(1.0 - abs(above) * 4.0);

                float3 n = normalize(i.normalWS);
                float up = saturate(n.y);
                // sides: the ones facing +x / +z a little lighter than the others, so a block reads as a solid
                float side = 0.78 + 0.22 * saturate(n.x * 0.6 + n.z * 0.8);
                half3 body = lerp(_Color.rgb * side, _TopColor.rgb, up * up);

                // diagonal hatching (world space, so it runs on across the faces of one building)
                float h = (i.positionWS.x + i.positionWS.y + i.positionWS.z) * _HatchDensity;
                float hw = max(fwidth(h), 1e-4);
                float band = saturate((abs(frac(h) - 0.5) - 0.25) / hw + 0.5);
                body = lerp(body, _HatchColor.rgb, band * _Hatch);

                // face outlines at a constant screen width
                float2 d = min(i.uv, 1.0 - i.uv) / max(fwidth(i.uv), 1e-5);
                float edge = _EdgeWidth > 0.01 ? 1.0 - saturate(min(d.x, d.y) / max(_EdgeWidth, 0.01)) : 0.0;

                half3 col = lerp(body, _EdgeColor.rgb, edge) + _EdgeColor.rgb * front * 0.8;
                return half4(col * _Alpha, 1.0);
            }
            ENDHLSL
        }
    }
}
