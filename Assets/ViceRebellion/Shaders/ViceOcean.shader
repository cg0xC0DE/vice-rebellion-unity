Shader "ViceRebellion/MiamiOcean"
{
    Properties
    {
        _ShallowColor ("Shallow Turquoise", Color) = (0.04, 0.36, 0.44, 1)
        _DeepColor ("Deep Atlantic", Color) = (0.015, 0.095, 0.19, 1)
        _SunsetGlow ("Sunset Specular Tint", Color) = (1.0, 0.56, 0.26, 1)
        _FoamColor ("Shoreline Foam", Color) = (0.76, 0.84, 0.88, 1)
        _ShoreX ("Shoreline World X", Float) = -19.5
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS       : TEXCOORD0;
                float  fogFactor   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SunsetGlow;
                half4 _FoamColor;
                half  _ShoreX;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y;
                float wave = sin(pWS.x * 0.45 + t * 1.45) * 0.08 + cos(pWS.z * 0.32 - t * 1.15) * 0.06;
                pWS.y += wave;
                OUT.posWS = pWS;
                OUT.positionHCS = TransformWorldToHClip(pWS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half oceanHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            half oceanNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(oceanHash(i + float2(0.0, 0.0)), oceanHash(i + float2(1.0, 0.0)), u.x),
                    lerp(oceanHash(i + float2(0.0, 1.0)), oceanHash(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.posWS.xz;
                float t = _Time.y;
                float nWarp = oceanNoise(p * 0.11 + float2(t * 0.12, -t * 0.09)) * 2.4;
                // 4-octave non-orthogonal rotated swells + capillary sunset glitter ripples
                float p1 = dot(p, float2(0.86, 0.51)) * 0.36 + nWarp + t * 1.35;
                float p2 = dot(p, float2(-0.54, 0.84)) * 0.72 - nWarp * 0.6 + t * 1.85;
                float p3 = dot(p, float2(0.31, -0.95)) * 1.48 + t * 2.55;
                float p4 = dot(p, float2(-0.91, -0.41)) * 3.85 + nWarp * 1.4 - t * 3.20;
                float dx = cos(p1) * 0.056 - sin(p2) * 0.044 + cos(p3) * 0.026 + sin(p4) * 0.015;
                float dz = sin(p1) * 0.048 + cos(p2) * 0.054 - sin(p3) * 0.029 + cos(p4) * 0.015;

                float distCam = length(_WorldSpaceCameraPos - IN.posWS);
                float rippleFade = 1.0 - smoothstep(35.0, 220.0, distCam);
                float3 N = normalize(lerp(float3(0.0, 1.0, 0.0), float3(dx, 1.0, dz), 0.32 + 0.68 * rippleFade));
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float NdotH = saturate(dot(N, H));

                float depthT = saturate((_ShoreX - IN.posWS.x) / 36.0);
                half3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthT);

                // Backlit turquoise wave crest subsurface scattering
                float sss = pow(saturate(dot(V, -L + N * 0.55)), 3.2) * (0.38 + 0.62 * (1.0 - depthT));
                half3 sssGlow = half3(0.06, 0.72, 0.68) * sss * 0.58;

                // Grazing Fresnel + blazing golden-hour sun shimmer column
                float fresnel = pow(1.0 - saturate(dot(N, V)), 4.0);
                float sunCore = pow(NdotH, 240.0) * 2.55;
                float sunHalo = pow(NdotH, 28.0) * 0.45;
                half3 skyBounce = _SunsetGlow.rgb * (0.36 * fresnel + sunCore + sunHalo) + mainLight.color * (sunCore * 0.55);

                // Gentle lacy surf foam near shoreline (-X < -19)
                float shoreDist = abs(IN.posWS.x - _ShoreX);
                float foamNoise = oceanNoise(p * 1.45 + float2(t * 0.35, -t * 0.22));
                float foamWave = sin(IN.posWS.x * 1.05 + t * 1.45 + nWarp) * 0.5 + 0.5;
                float foam = smoothstep(5.8, 0.2, shoreDist) * smoothstep(0.46, 0.86, foamWave * 0.65 + foamNoise * 0.45) * 0.62;

                half3 color = waterCol * (0.38 + 0.62 * saturate(dot(N, L))) + sssGlow + skyBounce;
                color = lerp(color, _FoamColor.rgb, foam);
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
