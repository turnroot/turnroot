Shader "Turnroot/Hair Cel Shader"
{
    Properties
    {
        [Header(Outline)]
        [Toggle(_USE_OUTLINES_ON)] _UseOutlines("Use Outlines", Float) = 0
        _OutlineWidth("Outline Width", Range(0, 0.02)) = 0.004
        [Toggle(_OUTLINE_WORLD_SPACE)] _OutlineWorldSpace("World Space Outline (off = screen)", Float) = 0
        _OutlineSilhouette("Silhouette Bias (at Bias Distance)", Range(0, 4)) = 1
        // Distance (m) at which the silhouette bias reaches its full value. Bias is 0 up close.
        _OutlineBiasDistance("Silhouette Bias Distance (m)", Float) = 10
        // Also used as the line art color (mask blue channel).
        _OutlineColor("Outline / Line Art Color", Color) = (0, 0, 0, 1)

        [Header(Mask)]
        // Channel-packed, import with sRGB off. R = always shadow, G = highlight line shape,
        // B = glow (0–0.9, full at 0.9) and line art (above 0.9).
        _MaskMap("Mask (R shadow, G highlight lines, B glow / line art)", 2D) = "black" {}

        [Header(Color Ramp)]
        _DarkColor("Dark Color", Color) = (0.35, 0.38, 0.55, 1)
        _MediumColor("Medium Color", Color) = (0.7, 0.72, 0.85, 1)
        _HighlightColor("Highlight Color", Color) = (1, 1, 1, 1)
        _GlowColor("Highlight Glow Color", Color) = (0.6, 0.8, 1, 1)
        _GlowStrength("Glow Strength", Range(0, 3)) = 1

        [Header(Highlight Lines)]
        _HighlightAmount("Highlight Amount", Range(0, 1)) = 1
        _HighlightLineColor("Highlight Line Color", Color) = (1, 1, 1, 1)

        [Header(Rim)]
        _RimColor("Rim Color", Color) = (1, 0.85, 0.7, 1)
        _RimStrength("Rim Strength", Range(0, 1)) = 0.5
        _RimThreshold("Rim Threshold", Range(0, 1)) = 0.6
        _RimSoftness("Rim Softness", Range(0.001, 1)) = 0.1

        [Header(Cel Bands)]
        _ShadowOffset("Shadow Offset", Range(-1, 1)) = 0.3
        _ShadowSoftness("Shadow Edge Softness", Range(0.001, 1)) = 0.05
        _HighlightOffset("Highlight Offset", Range(0, 1)) = 0.55
        _HighlightSoftness("Highlight Edge Softness", Range(0.001, 1)) = 0.05

        [Header(Lighting)]
        _LightColorMix("Light Color Mix", Range(0, 1)) = 0.2
        _LightIntensityInfluence("Light Intensity Influence", Range(0, 1)) = 0.5
        _AmbientStrength("Ambient Strength", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        // ─────────────────────────────────────────────────────────────
        // OUTLINE PASS (same approach as TurnrootGenericCel)
        // ─────────────────────────────────────────────────────────────
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex   outlineVert
            #pragma fragment outlineFrag
            #pragma shader_feature_local _USE_OUTLINES_ON
            #pragma shader_feature_local _OUTLINE_WORLD_SPACE
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float  _OutlineWidth;
            float  _OutlineSilhouette;
            float  _OutlineBiasDistance;
            float4 _OutlineColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            #if defined(_USE_OUTLINES_ON)
            Varyings outlineVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                // Offset in clip space so the line keeps a constant screen width, and weight the
                // offset toward silhouette edges. The silhouette bias ramps up with camera distance
                // (0 up close, _OutlineSilhouette at _OutlineBiasDistance), so far-away strands only
                // get outlined at their edges instead of filling in solid black.
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(input.normalOS);
                float3 viewDirWS  = GetWorldSpaceNormalizeViewDir(positionWS);
                float dist        = length(positionWS - _WorldSpaceCameraPos);
                float bias        = lerp(0.0, _OutlineSilhouette, saturate(dist / max(_OutlineBiasDistance, 1e-4)));
                float silhouette  = pow(saturate(1.0 - abs(dot(normalWS, viewDirWS))), bias);

                #if defined(_OUTLINE_WORLD_SPACE)
                // World-space hull: the line width scales with distance from the camera.
                positionWS += normalWS * _OutlineWidth * silhouette;
                #endif
                float4 positionCS = TransformWorldToHClip(positionWS);
                float2 normalCS   = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
                float  aspect     = _ScreenParams.x / _ScreenParams.y;
                normalCS.x       *= aspect;
                float  normalLen  = length(normalCS);
                if (normalLen > 1e-5)
                {
                    normalCS /= normalLen;
                    normalCS.x /= aspect;
                #if !defined(_OUTLINE_WORLD_SPACE)
                    positionCS.xy += normalCS * _OutlineWidth * silhouette * positionCS.w;
                #endif
                }

                output.positionCS = positionCS;
                return output;
            }

            half4 outlineFrag(Varyings input) : SV_Target
            {
                return half4(_OutlineColor.rgb, 1);
            }
            #else
            // Collapsed to a zero-area triangle — no rasterisation, no fragment cost.
            Varyings outlineVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = float4(0, 0, 0, 1);
                return output;
            }

            half4 outlineFrag(Varyings input) : SV_Target
            {
                discard;
                return 0;
            }
            #endif
            ENDHLSL
        }

        // ─────────────────────────────────────────────────────────────
        // MAIN FORWARD PASS
        // ─────────────────────────────────────────────────────────────
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            // ── URP lighting variants ───────────────────────────────
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            // Forward+ additional-light loop (see TurnrootGenericCel for the keyword history).
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            // Decals (DBuffer)
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile _ _DECAL_LAYERS

            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _MaskMap_ST;

            float4 _OutlineColor;

            float4 _DarkColor;
            float4 _MediumColor;
            float4 _HighlightColor;
            float4 _GlowColor;
            float  _GlowStrength;

            float  _HighlightAmount;
            float4 _HighlightLineColor;

            float4 _RimColor;
            float  _RimStrength;
            float  _RimThreshold;
            float  _RimSoftness;

            float  _ShadowOffset;
            float  _ShadowSoftness;
            float  _HighlightOffset;
            float  _HighlightSoftness;

            float  _LightColorMix;
            float  _LightIntensityInfluence;
            float  _AmbientStrength;
            CBUFFER_END

            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

                output.positionCS  = vertexInput.positionCS;
                output.positionWS  = vertexInput.positionWS;
                output.normalWS    = normalInput.normalWS;
                output.uv          = input.uv;
                output.shadowCoord = GetShadowCoord(vertexInput);
                output.fogFactor   = ComputeFogFactor(vertexInput.positionCS.z);
                return output;
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv_Mask = TRANSFORM_TEX(input.uv, _MaskMap);
                float4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv_Mask);
                float maskShadow  = mask.r;

                // Green: highlight line shape and location, a continuous weight.
                float highlightWeight = mask.g;
                // Blue below 0.9: glow blend (0 none → 0.9 full). Above 0.9: line art.
                float glowWeight  = saturate(mask.b / 0.9) * (1.0 - step(0.9, mask.b));
                float maskLineArt = saturate((mask.b - 0.9) / 0.1);

                // ── Main light ────────────────────────────────────────────
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light mainLight = GetMainLight(input.shadowCoord);
                #else
                    Light mainLight = GetMainLight();
                #endif

                // Back faces are lit from their inside, so flip the normal to face the viewer.
                float3 normalWS = normalize(input.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float ndl = dot(normalWS, mainLight.direction);
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float lit = ndl * atten;
                float litNatural = saturate(lit) * (1.0 - maskShadow);

                // Green blends from real lighting (0) to forced lit (1). Red shadow still wins over it.
                float highlightBlend = saturate(highlightWeight * _HighlightAmount) * (1.0 - maskShadow);
                lit = lerp(lit, 1.0, highlightBlend);
                lit = lerp(lit, -1.0, maskShadow);

                float shadowEdge    = max(_ShadowSoftness, 0.0001);
                float highlightEdge = max(_HighlightSoftness, 0.0001);
                float shadowMask    = 1.0 - smoothstep(_ShadowOffset, _ShadowOffset + shadowEdge, lit);
                float highlightMask = smoothstep(_HighlightOffset, _HighlightOffset + highlightEdge, lit);
                float mediumMask    = saturate(1.0 - shadowMask - highlightMask);

                // ── Three-color ramp + glow ─────────────────────────────
                float3 color = _DarkColor.rgb * shadowMask
                             + _MediumColor.rgb * mediumMask
                             + _HighlightColor.rgb * highlightMask;

                // Glow is gated by light so it reacts to it.
                float glowAmount = saturate(glowWeight * _GlowStrength) * highlightMask;
                color = lerp(color, _GlowColor.rgb, glowAmount);

                // Highlight strokes take the line color.
                color = lerp(color, _HighlightLineColor.rgb, highlightBlend);

                // ── Additional lights (accumulated light color) ─────────
                float3 lightSum = mainLight.color;
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint meshRenderingLayers = GetMeshRenderingLayer();

                #if defined(_ADDITIONAL_LIGHTS)
                {
                    #if USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP
                    for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                    {
                        Light dirLight = GetAdditionalLight(dirIndex, inputData.positionWS, half4(1, 1, 1, 1));
                        if (IsMatchingLightLayer(dirLight.layerMask, meshRenderingLayers))
                        {
                            lightSum += dirLight.color * dirLight.shadowAttenuation;
                        }
                    }
                    #endif

                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, inputData.positionWS, half4(1, 1, 1, 1));
                        if (IsMatchingLightLayer(addLight.layerMask, meshRenderingLayers))
                        {
                            lightSum += addLight.color * addLight.distanceAttenuation * addLight.shadowAttenuation;
                        }
                    LIGHT_LOOP_END
                }
                #endif

                // Light color mix: slight hue shift toward the incoming light, value kept.
                float lightMax = max(max(lightSum.r, lightSum.g), max(lightSum.b, 0.0001));
                float3 lightTint = lightSum / lightMax;
                color = lerp(color, color * lightTint, _LightColorMix);

                // Light intensity influence: whole surface gets darker in dim light.
                float lightLevel = saturate(dot(lightSum, float3(0.2126, 0.7152, 0.0722)));
                color *= lerp(1.0, lightLevel, _LightIntensityInfluence);

                // ── Ambient (light probes) ──────────────────────────────
                float3 ambient = SampleSH(normalWS);
                color += color * ambient * _AmbientStrength;

                // ── Rim / bounce light ─────────────────────────────────
                // Fresnel edge, gated by the unshadowed main light so it isn't lit in shadow.
                float fresnel = 1.0 - saturate(dot(normalWS, viewDirWS));
                float rim = smoothstep(_RimThreshold, _RimThreshold + max(_RimSoftness, 0.0001), fresnel)
                          * litNatural * _RimStrength;
                color = lerp(color, _RimColor.rgb, saturate(rim));

                // ── Line art (blue) — shares the outline color ─────────
                color = lerp(color, _OutlineColor.rgb, maskLineArt);

                // ── Decals (DBuffer) ────────────────────────────────────
                // Applied to the final composited color, matching TurnrootGenericCel.
                #if defined(_DBUFFER_MRT1) || defined(_DBUFFER_MRT2) || defined(_DBUFFER_MRT3)
                    ApplyDecalToBaseColor(input.positionCS, color);
                #endif

                // ── Fog ─────────────────────────────────────────────────
                color = MixFog(color, input.fogFactor);
                color = saturate(color);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
