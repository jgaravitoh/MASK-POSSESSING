Shader "Custom/URP/PrototypeLocalGridTriplanarLitShadows"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (0.10, 0.10, 0.10, 1)
        _MinorLineColor ("Minor Line Color", Color) = (0.55, 0.55, 0.55, 1)
        _MajorLineColor ("Major Line Color", Color) = (1.00, 0.45, 0.00, 1)

        _CellSize ("Cell Size (meters)", Float) = 1.0
        _MinorLineWidth ("Minor Line Width (meters)", Float) = 0.01
        _MajorLineWidth ("Major Line Width (meters)", Float) = 0.02
        _MajorEvery ("Major Line Every N Cells", Float) = 5.0

        _BlendSharpness ("Triplanar Blend Sharpness", Range(1, 32)) = 8.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"
            "Queue"="Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _MinorLineColor;
                half4 _MajorLineColor;
                float _CellSize;
                float _MinorLineWidth;
                float _MajorLineWidth;
                float _MajorEvery;
                float _BlendSharpness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3  normalWS   : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
            };

            float GridLineMask(float2 coord, float spacing, float lineWidth)
            {
                spacing   = max(spacing,   0.0001);
                lineWidth = max(lineWidth, 0.00001);

                float2 cell = frac(coord / spacing);
                float2 distToLine = min(cell, 1.0 - cell) * spacing;
                float2 aa = max(fwidth(coord), float2(0.00001, 0.00001));

                float2 lineMask2D = 1.0 - smoothstep(lineWidth - aa, lineWidth + aa, distToLine);
                return saturate(max(lineMask2D.x, lineMask2D.y));
            }

            half3 GridColorForProjection(float2 coord)
            {
                float majorSpacing = _CellSize * max(_MajorEvery, 1.0);

                float major = GridLineMask(coord, majorSpacing, _MajorLineWidth);
                float minor = GridLineMask(coord, _CellSize, _MinorLineWidth);
                minor *= (1.0 - major);

                half3 col = _BaseColor.rgb;
                col = lerp(col, _MinorLineColor.rgb, minor);
                col = lerp(col, _MajorLineColor.rgb, major);
                return col;
            }

            float3 GetObjectScale()
            {
                float3 sx = float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20);
                float3 sy = float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21);
                float3 sz = float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22);

                return float3(length(sx), length(sy), length(sz));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs   nrmInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalOS   = normalize(IN.normalOS);
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = NormalizeNormalPerVertex(nrmInputs.normalWS);
                OUT.fogFactor  = ComputeFogFactor(posInputs.positionCS.z);

                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 objectScale = GetObjectScale();
                float3 scaledLocalPos = IN.positionOS * objectScale;

                float3 blend = abs(normalize(IN.normalOS));
                blend = pow(blend, _BlendSharpness);
                blend /= max(blend.x + blend.y + blend.z, 0.0001);

                half3 colX = GridColorForProjection(scaledLocalPos.zy);
                half3 colY = GridColorForProjection(scaledLocalPos.xz);
                half3 colZ = GridColorForProjection(scaledLocalPos.xy);

                half3 gridCol = colX * blend.x + colY * blend.y + colZ * blend.z;

                half3 normalWS = normalize(IN.normalWS);

                // Per-fragment shadow coord: better with cascades
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half NdotL = saturate(dot(normalWS, mainLight.direction));

                half3 color = gridCol * SampleSH(normalWS);
                color += gridCol * mainLight.color * (NdotL * mainLight.distanceAttenuation * mainLight.shadowAttenuation);

                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0u; lightIndex < lightCount; ++lightIndex)
                {
                    Light light = GetAdditionalLight(lightIndex, IN.positionWS);
                    half ndl = saturate(dot(normalWS, light.direction));
                    color += gridCol * light.color * (ndl * light.distanceAttenuation * light.shadowAttenuation);
                }
                #endif

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}