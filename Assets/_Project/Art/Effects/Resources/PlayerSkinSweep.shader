// 50스택 스킨 전환 연출(#426): 스프라이트를 머리(위)에서 발끝(아래)으로 그라데이션을 그리며 지운다.
// _Progress 0 = 전부 보임, 1 = 전부 사라짐. 지워지는 경계(_Softness 폭)에는 _GlowColor 띠가 지나간다.
// 높이는 월드 Y 기준이고 _YMin(발끝)·_YMax(머리)는 PossessionSkinSweep이 스프라이트 경계에서 넣어 준다.
Shader "SoulShift/Sprites/PlayerSkinSweep"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
        _Color("Tint", Color) = (1,1,1,1)
        _GlowColor("Glow Color", Color) = (1,0.95,0.7,1)
        _GlowStrength("Glow Strength", Range(0,1)) = 0.8
        _Softness("Softness", Range(0.05,1)) = 0.35
        _Progress("Progress", Range(0,1)) = 0
        _YMin("World Y Min", Float) = 0
        _YMax("World Y Max", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color;
            half4 _GlowColor;
            half _GlowStrength;
            half _Softness;
            half _Progress;
            float _YMin;
            float _YMax;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
            float worldY : TEXCOORD1;
        };

        Varyings vert(Attributes input)
        {
            Varyings output;
            float3 positionWS = TransformObjectToWorld(input.positionOS);
            output.positionCS = TransformWorldToHClip(positionWS);
            output.uv = TRANSFORM_TEX(input.uv, _MainTex);
            output.color = input.color * _Color;
            output.worldY = positionWS.y;
            return output;
        }

        half4 frag(Varyings input) : SV_Target
        {
            half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;

            // t: 발끝 0, 머리 1. 지우는 경계(front)가 머리 위에서 발끝 아래까지 내려온다.
            float t = saturate((input.worldY - _YMin) / max(_YMax - _YMin, 0.0001));
            float front = lerp(1.0 + _Softness, 0.0, _Progress);
            float keep = 1.0 - smoothstep(front - _Softness, front, t);

            // 경계 한가운데에서 가장 밝은 띠.
            float band = keep * (1.0 - keep) * 4.0;
            color.rgb = lerp(color.rgb, _GlowColor.rgb, saturate(band * _GlowStrength));
            color.a *= keep;
            return color;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue" = "Transparent" "RenderType" = "Transparent" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }

    Fallback "Sprites/Default"
}
