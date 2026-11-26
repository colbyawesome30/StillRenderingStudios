Shader "Hidden/HeightFog"
{
    Properties
    {
        _FogColor      ("Fog Color (cool)", Color) = (0.12, 0.2, 0.42, 1)
        _SunColor      ("Sun Scatter Color", Color) = (1, 0.6, 0.3, 1)
        _Density       ("Density", Range(0, 1)) = 0.08
        _HeightFalloff ("Height Falloff", Range(0.05, 4)) = 0.8
        _BaseHeight    ("Base Height (floor Y)", Float) = 0
        _MaxDistance   ("Max Distance", Float) = 40
        _SunPower      ("Sun Scatter Tightness", Range(1, 32)) = 6
        _SunIntensity  ("Sun Scatter Intensity", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "HeightFog"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _FogColor, _SunColor;
            float _Density, _HeightFalloff, _BaseHeight, _MaxDistance, _SunPower, _SunIntensity;

            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = depth <= 0.0001;
                #else
                    bool isSky = depth >= 0.9999;
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif

                float3 worldPos = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 camPos   = _WorldSpaceCameraPos;
                float3 ray      = worldPos - camPos;
                float  dist     = isSky ? _MaxDistance : min(length(ray), _MaxDistance);
                float3 dir      = normalize(ray);

                // Analytic integral of density = D * exp(-b * height) along the ray
                float camH = camPos.y - _BaseHeight;
                float k    = _HeightFalloff * dir.y;
                float integral = abs(k) > 1e-4
                    ? (1.0 - exp(clamp(-k * dist, -20, 20))) / k
                    : dist;
                float fog = _Density * exp(clamp(-_HeightFalloff * camH, -20, 20)) * integral;
                float amount = saturate(1.0 - exp(-max(fog, 0)));

                // Warm in-scatter when looking toward the sun, cool otherwise
                float sunDot = saturate(dot(dir, _MainLightPosition.xyz));
                float3 fogCol = lerp(_FogColor.rgb, _SunColor.rgb,
                                     pow(sunDot, _SunPower) * _SunIntensity);

                return float4(lerp(col, fogCol, amount), 1);
            }
            ENDHLSL
        }
    }
}