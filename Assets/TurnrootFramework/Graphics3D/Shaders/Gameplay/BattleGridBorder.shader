Shader "Turnroot/BattleGridBorder"
{
    Properties
    {
        _BorderWidth("Border Width (px)", Float) = 1
        _BorderColor("Border Color", Color) = (0.75, 0.75, 0.75, 0.4)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType"     = "Transparent"
            "Queue"          = "Overlay"
            "IgnoreProjector"= "True"
        }

        Pass
        {
            Name "BattleGridBorder"

            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float  _BorderWidth;
                float4 _BorderColor;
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

            half4 frag(Varyings IN) : SV_Target
            {
                // Border thickness is measured in screen pixels: one uv unit spans 1/fwidth(uv) pixels.
                float2 borderUv = _BorderWidth * fwidth(IN.uv);
                float2 edgeDistance = min(IN.uv, 1.0 - IN.uv);

                // 1 when the fragment lies inside the border band on either axis.
                float inBorder = 1.0 - step(borderUv.x, edgeDistance.x) * step(borderUv.y, edgeDistance.y);

                return half4(_BorderColor.rgb, _BorderColor.a * inBorder);
            }
            ENDHLSL
        }
    }
}
