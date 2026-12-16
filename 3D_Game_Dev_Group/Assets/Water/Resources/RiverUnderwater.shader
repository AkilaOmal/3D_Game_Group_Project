Shader "Hidden/River Guardians/Underwater River"
{
    Properties
    {
        _EffectWeight ("Effect weight", Range(0, 1)) = 0
        _SurfaceHeight ("Surface height", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" "RenderType" = "Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _EffectWeight;
                float _SurfaceHeight;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = float4(positionOS.xy, 0.5, 1.0);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool hasGeometry = rawDepth > 0.00001;
                    float worldDepth = rawDepth;
                #else
                    bool hasGeometry = rawDepth < 0.99999;
                    float worldDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                #endif
                float distanceInWater = 36.0;
                float caustics = 0.0;
                float rayHeight = 0.0;

                if (hasGeometry)
                {
                    float3 world = ComputeWorldSpacePosition(uv, worldDepth, UNITY_MATRIX_I_VP);
                    float3 ray = world - _WorldSpaceCameraPos;
                    distanceInWater = length(ray);
                    rayHeight = ray.y / max(distanceInWater, 0.001);
                    float belowSurface = _SurfaceHeight - world.y;

                    if (belowSurface < 0)
                    {
                        // An upward ray leaves the water at the surface.
                        distanceInWater *= saturate((_SurfaceHeight - _WorldSpaceCameraPos.y) / max(ray.y, 0.001));
                    }
                    else
                    {
                        float2 projected = world.xz * 1.6 + world.y * float2(0.4, -0.35);
                        float phase = _Time.y * 0.9;
                        float waveA = sin(projected.x + sin(projected.y * 1.1 + phase) * 1.2 - phase);
                        float waveB = sin(projected.y - sin(projected.x * 0.85 - phase) * 1.1 + phase * 0.7);
                        float ridges = pow(saturate(1.0 - abs(waveA + waveB) * 2.6), 3.0);
                        caustics = ridges * exp(-belowSurface * 0.25 - distanceInWater * 0.14);
                    }
                }

                float extinction = 1.0 - exp(-distanceInWater * 0.13);
                float3 deepWater = float3(0.022, 0.15, 0.15);
                float3 litWater = float3(0.07, 0.31, 0.29);
                float3 tint = lerp(deepWater, litWater, saturate(0.25 + rayHeight));
                tint += caustics * float3(0.14, 0.26, 0.19);
                float opacity = lerp(0.17, 0.91, extinction);
                return half4(tint, opacity * _EffectWeight);
            }
            ENDHLSL
        }
    }
}
