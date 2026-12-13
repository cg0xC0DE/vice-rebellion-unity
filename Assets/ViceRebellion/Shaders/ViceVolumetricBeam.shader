Shader "ViceRebellion/VolumetricBeam"
{
    Properties
    {
        _BeamColor ("Beam Color", Color) = (0.78, 0.90, 1.0, 0.34)
        _Intensity ("Intensity", Float) = 1.65
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "VolumetricBeam"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                float2 uv          : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                half  _Intensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = vpi.positionCS;
                OUT.posWS = vpi.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));
                float edgeSoft = pow(abs(dot(N, V)), 1.6);
                float verticalFade = smoothstep(0.0, 0.15, IN.uv.y) * smoothstep(1.0, 0.25, IN.uv.y);
                half alpha = _BeamColor.a * edgeSoft * verticalFade;
                return half4(_BeamColor.rgb * _Intensity, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
