Shader "SoulShift/2D/EliteOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _OutlineColor ("Outline Color", Color) = (1,0.08,0.12,1)
        _OutlinePixels ("Outline Pixels", Range(1,2)) = 1
        [PerRendererData] _EliteUVRect ("Current Sprite UV Rect", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlinePixels;
                float4 _EliteUVRect;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                SetUpSpriteInstanceProperties();
                output.positionCS = TransformObjectToHClip(UnityFlipSprite(input.positionOS, unity_SpriteProps.xy));
                output.uv = input.uv;
                output.color = input.color * unity_SpriteColor;
                return output;
            }
            half AlphaAt(float2 uv)
            {
                // A direction/animation cell may touch its neighbour in the texture.
                float2 low = _EliteUVRect.xy + _MainTex_TexelSize.xy * 0.25;
                float2 high = _EliteUVRect.zw - _MainTex_TexelSize.xy * 0.25;
                half inside = all(uv >= low) && all(uv <= high);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, clamp(uv, low, high)).a * inside;
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                half4 body = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                half surrounding = 0;
                // Integer texel offsets retain hard pixel edges. Include radius 1 for a solid 2px band.
                [unroll] for (int y = -2; y <= 2; y++)
                [unroll] for (int x = -2; x <= 2; x++)
                {
                    if (max(abs(x),abs(y)) <= floor(_OutlinePixels + 0.5))
                        surrounding = max(surrounding, AlphaAt(input.uv + float2(x,y) * _MainTex_TexelSize.xy));
                }
                half border = step(0.5, surrounding) * (1 - step(0.01, body.a));
                return lerp(body, half4(_OutlineColor.rgb, _OutlineColor.a * input.color.a), border);
            }
            ENDHLSL
        }
    }
}
