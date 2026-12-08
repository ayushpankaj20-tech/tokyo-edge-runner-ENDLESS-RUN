// Giant street hologram (Day 5): a pixel-art sprite drawn additively with a colour tint, scanlines that
// crawl upwards, a light flicker and a horizontal "glitch" that tears the image in bands while it
// appears or vanishes. URP, unlit, no lighting or fog (it glows through the haze).
Shader "Runner/Hologram"
{
    Properties
    {
        _BaseMap ("Sprite strip", 2D) = "white" {}
        [HDR] _Color ("Tint", Color) = (0.35, 0.95, 1.6, 1)
        _Intensity ("Intensity", Float) = 1.6
        _TintMix ("Tint mix", Range(0, 1)) = 0.55
        _Alpha ("Alpha", Range(0, 1)) = 1
        _ScanDensity ("Scanlines per metre", Float) = 2.2
        _ScanSpeed ("Scan speed", Float) = 4
        _Glitch ("Glitch", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Hologram"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color;
                half _Intensity;
                half _TintMix;
                half _Alpha;
                float _ScanDensity;
                float _ScanSpeed;
                half _Glitch;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = input.uv;
                return o;
            }

            float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;

                // Glitch: tear the picture sideways in horizontal bands.
                float band = floor(uv.y * 26.0 + floor(t * 12.0) * 3.0);
                uv.x += (Hash(band) - 0.5) * 0.3 * _Glitch;
                if (uv.x < 0.0 || uv.x > 1.0) return half4(0, 0, 0, 0);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half lum = dot(tex.rgb, half3(0.3, 0.59, 0.11));
                half3 col = lerp(tex.rgb, _Color.rgb * (0.35 + lum * 1.3), _TintMix);

                half scan = 0.55 + 0.45 * sin(i.positionWS.y * _ScanDensity * 6.2831 - t * _ScanSpeed);
                half flicker = 0.9 + 0.1 * sin(t * 41.0) * sin(t * 13.0);
                return half4(col * tex.a * scan * flicker * _Alpha * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
