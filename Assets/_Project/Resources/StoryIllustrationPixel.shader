Shader "SoulShift/UI/StoryIllustrationPixel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _ArtUvRect ("Sprite UV bounds", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            float4 _ArtUvRect;
            Output vert(Input v)
            {
                Output o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                // Sample once per native story pixel, including when the source art is larger.
                float2 size = max(_ArtUvRect.zw - _ArtUvRect.xy, float2(0.00001, 0.00001));
                float2 localUv = saturate((i.uv - _ArtUvRect.xy) / size);
                float2 grid = float2(320, 180);
                localUv = (min(floor(localUv * grid), grid - 1) + 0.5) / grid;
                return tex2D(_MainTex, _ArtUvRect.xy + localUv * size) * i.color;
            }
            ENDCG
        }
    }
}
