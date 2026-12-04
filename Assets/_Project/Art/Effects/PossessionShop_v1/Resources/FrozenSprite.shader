Shader "SoulShift/2D/FrozenSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _IceShadow ("Ice Shadow", Color) = (0.05, 0.16, 0.31, 1)
        _IceLight ("Ice Light", Color) = (0.68, 0.93, 1, 1)
        _Amount ("Freeze Tint", Range(0, 1)) = 0.82
        _Glint ("Frost Glint", Range(0, 1)) = 0.38
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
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

            CBUFFER_START(UnityPerMaterial)
                half4 _IceShadow;
                half4 _IceLight;
                half _Amount;
                half _Glint;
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
                float2 localPosition : TEXCOORD1;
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
                output.localPosition = input.positionOS.xy;
                output.color = input.color * unity_SpriteColor;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half luminance = dot(sprite.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 ice = lerp(_IceShadow.rgb, _IceLight.rgb, luminance);
                sprite.rgb = lerp(sprite.rgb, ice, _Amount);

                // Local coordinates keep the glint attached to the sprite across atlas frames.
                // Snap to the project's 32-PPU grid so the glint has pixel edges.
                float2 pixel = floor(input.localPosition * 32.0);
                float diagonal = pixel.x + 0.65 * pixel.y;
                float sweep = frac((diagonal - _Time.y * 32.0 + 48.0) / 96.0);
                half glint = smoothstep(0.0, 0.014, sweep) * (1.0 - smoothstep(0.014, 0.075, sweep));
                sprite.rgb = lerp(sprite.rgb, _IceLight.rgb, glint * (0.35 + 0.65 * luminance) * _Glint * _Amount);
                return sprite * input.color;
            }
            ENDHLSL
        }
    }
}
