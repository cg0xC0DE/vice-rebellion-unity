Shader "ViceRebellion/WetAsphalt"
{
    Properties
    {
        _BaseColor ("Asphalt Base", Color) = (0.045, 0.048, 0.056, 1)
        _PuddleColor ("Puddle Tint", Color) = (0.018, 0.024, 0.038, 1)
        _NeonTintA ("Sunset Reflection Tint", Color) = (1.0, 0.45, 0.24, 1)
        _NeonTintB ("Neon Reflection Tint", Color) = (0.12, 0.85, 1.0, 1)
        _Wetness ("Wetness", Range(0, 1)) = 0.88
        _RainSpeed ("Rain Ripple Speed", Float) = 2.6
        _SkyReflectBoost ("Sky Reflection Boost", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS       : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float  fogFactor   : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _PuddleColor;
                half4 _NeonTintA;
                half4 _NeonTintB;
                half  _Wetness;
                half  _RainSpeed;
                half  _SkyReflectBoost;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float2 rainRipple(float2 uv, float t)
            {
                float2 cell = floor(uv);
                float2 local = frac(uv) - 0.5;
                float h = hash21(cell);
                float phase = frac(t * 0.65 + h);
                float2 rnd = float2(hash21(cell + 13.7), hash21(cell + 37.1)) - 0.5;
                float2 delta = local - rnd * 0.35;
                float d = length(delta);
                float ring = sin((d - phase * 0.42) * 38.0) * exp(-d * 10.0) * (1.0 - phase);
                float2 n = (d > 0.001) ? (delta / d) * ring * 0.14 : float2(0.0, 0.0);
                return n;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = vpi.positionCS;
                OUT.posWS = vpi.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 wp = IN.posWS.xz;
                float grain = vnoise(wp * 14.0) * 0.55 + vnoise(wp * 42.0) * 0.45;
                float puddleRaw = vnoise(wp * 0.28) * 0.65 + vnoise(wp * 0.72) * 0.35;
                float puddle = smoothstep(0.46, 0.62, puddleRaw) * _Wetness;

                float t = _Time.y * _RainSpeed;
                float2 r1 = rainRipple(wp * 1.45, t);
                float2 r2 = rainRipple(wp * 2.15 + 7.3, t * 1.17);
                float2 ripple = (r1 + r2) * puddle;

                float3 N = normalize(IN.normalWS + float3(ripple.x + (grain - 0.5) * 0.06 * (1.0 - puddle), 0.0, ripple.y + (grain - 0.5) * 0.06 * (1.0 - puddle)));
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float NdotL = saturate(dot(N, L));
                float3 H = normalize(L + V);
                float specPower = lerp(28.0, 180.0, puddle);
                float spec = pow(saturate(dot(N, H)), specPower) * lerp(0.18, 1.35, puddle);

                float fresnel = pow(1.0 - saturate(dot(N, V)), 4.0);
                float stripeMask = saturate(sin(wp.y * 0.38) * 0.5 + 0.5);
                half3 envReflect = lerp(_NeonTintB.rgb * 0.38, _NeonTintA.rgb * 0.55, stripeMask) * (0.25 + 0.75 * puddle) * fresnel * _SkyReflectBoost;

                // Subtle painted dashed center yellow line and curb wear
                float centerLine = (abs(IN.posWS.x) < 0.14) ? step(0.35, frac(IN.posWS.z * 0.18)) : 0.0;
                half3 roadAlbedo = lerp(_BaseColor.rgb * (0.78 + 0.45 * grain), _PuddleColor.rgb, puddle * 0.75);
                roadAlbedo = lerp(roadAlbedo, half3(0.48, 0.35, 0.06), centerLine * (1.0 - puddle * 0.45));

                half3 color = roadAlbedo * (mainLight.color * NdotL * mainLight.shadowAttenuation + half3(0.14, 0.14, 0.18));
                color += mainLight.color * spec * mainLight.shadowAttenuation;
                color += envReflect;
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
