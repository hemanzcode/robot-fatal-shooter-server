// Skins das armas (URP): texturas pelo UV do modelo. Mapas: albedo, normal (OpenGL) e
// mascara R = metal, G = rugosidade, B = brilho. Sem mapas: cor lisa com metal/lisura fixos.
Shader "NeonArena/SkinSurface"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _BaseMap ("Albedo (UV)", 2D) = "white" {}
        _NormalMap ("Normal (RGB, GL)", 2D) = "bump" {}
        _MaskMap ("Metal (R) Roughness (G) Emissive (B)", 2D) = "black" {}
        _UseMaps ("Use maps", Float) = 0
        _Smoothness ("Smoothness (sem mapas)", Range(0,1)) = 0.5
        _Metallic ("Metallic (sem mapas)", Range(0,1)) = 0.2
        _EmissionColor ("Emission", Color) = (0,0,0,1)
        _EmisBoost ("Brilho do mapa emissivo", Float) = 2.2
        _TeamColor ("Team Patch Color", Color) = (0,0,0,0)
        _TriPlanar ("Estampa projetada (sem UV)", Float) = 0
        _TriSize ("Tamanho da estampa (m, u/v)", Vector) = (0.3,0.2,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float4 _EmissionColor;
            float4 _TeamColor;
            float _UseMaps;
            float _Smoothness;
            float _Metallic;
            float _EmisBoost;
            float _TriPlanar;
            float4 _TriSize;
        CBUFFER_END

        TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        TEXTURE2D(_MaskMap);   SAMPLER(sampler_MaskMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float2 uv : TEXCOORD4;
                float3 posOS : TEXCOORD5;
                float3 nrmOS : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.uv = v.uv;
                // Posicao no espaco do objeto, mas em metros (com a escala do objeto): a estampa
                // projetada fica do mesmo tamanho na arma da mao e na do boneco.
                float3 sc = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                o.posOS = v.positionOS.xyz * sc;
                o.nrmOS = v.normalOS;
                return o;
            }

            // Skin de arma: texturas pelo UV do modelo (albedo, normal, metal/rugosidade/brilho).
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 pw = i.positionWS;
                float3 N = normalize(i.normalWS);
                if (!front) N = -N;
                half3 base;
                half4 mr;
                bool tri = _TriPlanar > 0.5;
                if (tri)
                {
                    // Estampa projetada pelos 3 eixos do objeto (modelos com UV ruim, ex.: Rifle novo).
                    float3 w = pow(abs(normalize(i.nrmOS)), 4.0);
                    w /= (w.x + w.y + w.z + 1e-5);
                    float2 ts = max(_TriSize.xy, 1e-3);
                    float2 ux = i.posOS.zy / ts, uy = i.posOS.zx / ts, uz = i.posOS.xy / ts;
                    base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, ux).rgb * w.x
                         + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uy).rgb * w.y
                         + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uz).rgb * w.z;
                    mr = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, ux) * w.x
                       + SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uy) * w.y
                       + SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uz) * w.z;
                }
                else
                {
                    base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                    mr = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                }
                half3 albedo = _Color.rgb * base;
                albedo = lerp(albedo, _TeamColor.rgb * base, mr.a * _TeamColor.a * _UseMaps);
                half metallic = lerp(_Metallic, mr.r, _UseMaps);
                half smoothness = lerp(_Smoothness, 1.0 - max(mr.g, 0.04), _UseMaps);
                half3 emission = _EmissionColor.rgb + albedo * mr.b * _EmisBoost * _UseMaps;
                float3 normalWS = N;
                if (_UseMaps > 0.5 && !tri)
                {
                    half3 nt = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv).rgb * 2.0 - 1.0;
                    float3 T = normalize(i.tangentWS.xyz - N * dot(N, i.tangentWS.xyz));
                    float3 B = cross(N, T) * (i.tangentWS.w > 0.0 ? 1.0 : -1.0);
                    normalWS = normalize(T * nt.x + B * nt.y + N * max(nt.z, 0.05));
                }
                half occlusion = 1.0;

                InputData inputData = (InputData)0;
                inputData.positionWS = pw;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(pw);
                inputData.shadowCoord = TransformWorldToShadowCoord(pw);
                inputData.fogCoord = InitializeInputDataFog(float4(pw, 1.0), i.fogFactor);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = metallic;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = occlusion;
                surfaceData.emission = emission;
                surfaceData.alpha = 1.0;
                surfaceData.normalTS = half3(0, 0, 1);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return half4(color.rgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDir = normalize(_LightPosition - positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
