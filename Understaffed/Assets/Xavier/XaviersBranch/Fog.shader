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

            #define MAX_INTERIORS 8
            float4 _InteriorMin[MAX_INTERIORS];
            float4 _InteriorMax[MAX_INTERIORS];
            int    _InteriorCount;
            float4 _FogColor, _SunColor;
            float _Density, _HeightFalloff, _BaseHeight, _MaxDistance, _SunPower, _SunIntensity;

            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = depth <= 0.0001;
                    float nearDepth = 1.0;
                #else
                    bool isSky = depth >= 0.9999;
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                    float nearDepth = UNITY_NEAR_CLIP_VALUE;
                #endif

                float3 worldPos = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);

                // Ray origin and direction: perspective vs orthographic
                float3 origin;
                float3 dir;
                if (unity_OrthoParams.w > 0.5)
                {
                    // Ortho: parallel rays, origin is this pixel's point on the near plane
                    origin = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                    dir    = normalize(-UNITY_MATRIX_V[2].xyz);   // camera forward
                }
                else
                {
                    origin = _WorldSpaceCameraPos;
                    dir    = normalize(worldPos - origin);
                }

                float dist = isSky ? _MaxDistance : min(length(worldPos - origin), _MaxDistance);

                // Exponential height fog optical depth along the ray
                float camH  = origin.y - _BaseHeight;
                float k     = _HeightFalloff * dir.y;
                float baseD = _Density * exp(clamp(-_HeightFalloff * camH, -20, 20));

                #define FOG_I(t) (abs(k) > 1e-4 ? (1.0 - exp(clamp(-k * (t), -20, 20))) / k : (t))

                float fog = baseD * FOG_I(dist);

                // Subtract the stretch of the ray that is inside each interior box
                float3 inv = 1.0 / (dir + 1e-5);
                for (int n = 0; n < _InteriorCount; n++)
                {
                    float3 t0 = (_InteriorMin[n].xyz - origin) * inv;
                    float3 t1 = (_InteriorMax[n].xyz - origin) * inv;
                    float3 tn = min(t0, t1);
                    float3 tf = max(t0, t1);
                    float tNear = max(max(tn.x, tn.y), tn.z);
                    float tFar  = min(min(tf.x, tf.y), tf.z);

                    float a = max(tNear, 0.0);
                    float b = min(tFar, dist);
                    if (b > a)
                        fog -= baseD * (FOG_I(b) - FOG_I(a));
                }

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