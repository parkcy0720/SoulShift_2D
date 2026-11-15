Shader "SoulShift/Player/PossessionAtmosphere"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Focus ("Soul position", Vector) = (0.5, 0.5, 0, 0)
        _Target ("Corpse position", Vector) = (0.5, 0.5, 0, 0)
        _ScreenShape ("Screen aspect and radius", Vector) = (1.777, 0.2, 0, 0)
        _Intensity ("Darkness, glow, impact", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Focus, _Target, _ScreenShape, _Intensity;
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }
            float Falloff(float2 p, float radius)
            {
                float2 q = p * float2(_ScreenShape.x, 1.16) / max(radius, 0.001);
                return exp(-2.8 * dot(q, q));
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                float focal = Falloff(uv - _Focus.xy, _ScreenShape.y);
                float target = Falloff(uv - _Target.xy, _ScreenShape.y * 1.1);
                float relief = max(focal, target * 0.90);
                float dim = _Intensity.x * (1.0 - relief);
                float flare = Falloff(uv - _Target.xy, _ScreenShape.y * 0.38) * _Intensity.z;
                float3 light = max(focal, 0.48 * target) * _Intensity.y * float3(0.018, 0.052, 0.048);
                light += flare * float3(0.10, 0.23, 0.21);
                return half4(light, dim);
            }
            ENDHLSL
        }
    }
}
