Shader "Turnroot/HpOverlayGauge"
{
    Properties
    {
        _HpAmount("HP Amount", Range(0, 1)) = 0
        _HpColor("HP Color", Color) = (0.849, 0.276, 0.276, 1)
        _BorderColor("Border Color", Color) = (0.75, 0.75, 0.75, 1)
        _Flash("Flash", Range(0, 1)) = 0
        _ShimmerAmount("Shimmer Amount", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType"     = "Transparent"
            "Queue"          = "Overlay"      // drawn after all regular geometry
            "IgnoreProjector"= "True"
        }

        Pass
        {
            Name "HpOverlay"

            Cull Off
            ZTest Always        // never rejected by the depth buffer
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float  _HpAmount;
                float4 _HpColor;
                float4 _BorderColor;
                float  _Flash;
                float _ShimmerAmount;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            // 1 when lo <= x <= hi, else 0
            float Band(float x, float lo, float hi)
            {
                return step(lo, x) * step(x, hi);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;

                // --- Frame (outline of the gauge) ---
                float outerY = Band(uv.y, 0.08, 0.22);
                float innerY = Band(uv.y, 0.10, 0.20);
                float outerX = Band(uv.x, 0.08, 0.92);
                float innerX = Band(uv.x, 0.10, 0.90);
                float frame  = outerX * outerY * saturate((outerY - innerY) + (outerX - innerX));

                // --- Fill (drains from the left as HP drops) ---
                float2 fuv   = uv * float2(1.05, 1.2) + float2(-0.025, -0.03);
                float  edge  = clamp(1.0 - _HpAmount, 0.1, 1.0);
                float  fill  = Band(fuv.y, 0.1, 0.2) * step(fuv.x, 0.9) * step(edge, fuv.x);

                // --- Thin border (75% white, 25% HP color) around the frame and around the fill ---
                float bw = 0.01;
                // Outside the frame: expanded frame rectangle minus the frame's outer rectangle
                float outerBorder = Band(uv.x, 0.08 - bw, 0.92 + bw) * Band(uv.y, 0.08 - bw, 0.22 + bw) * (1.0 - outerX * outerY);
                // Around the fill: expanded fill zone minus the fill itself (guarded so an empty fill shows no border)
                float fillZone    = Band(fuv.y, 0.1 - bw, 0.2 + bw) * step(fuv.x, 0.9 + bw) * step(edge - bw, fuv.x) * step(edge, 0.9);
                float fillBorder  = fillZone * (1.0 - fill);
                float border      = saturate(outerBorder + fillBorder);

                float alpha = saturate(max(max(frame, fill), border));

                // --- Color: pure HP color, with a moving highlight band toward white ---
                float t       = fmod(_Time.y / 6.0, 2.0);
                float scroll  = max(-(uv.x * 0.5 + t), uv.x * 0.05 + t);
                float band    = clamp(abs(1.0 - abs(1.0 - scroll)), 0.86, 0.96);
                band          = (band - 0.86) / 0.10;                 // remap to 0..1 (1 = center of the band)

                float3 rgb = lerp(_HpColor.rgb, float3(1, 1, 1), band * _ShimmerAmount);
                rgb        = lerp(rgb, _BorderColor.rgb, border * (1.0 - fill));
                rgb        = lerp(rgb, float3(1, 1, 1), _Flash);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}