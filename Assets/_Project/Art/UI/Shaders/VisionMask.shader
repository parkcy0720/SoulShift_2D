// 붕괴 시야 마스크(FR-D03). 전체 화면 UI 이미지에서 _Center 둘레를 비우고 바깥으로 갈수록 _Color로 어둡게 덮는다.
// _Radius는 절반 어두운 지점, _Softness는 그라데이션 전체 폭이다.
// 값은 CollapseVisionMask가 매 프레임 넣는다. 좌표는 이미지 UV(= 화면 뷰포트 0~1), 길이는 화면 높이 기준 비율이다.
Shader "SoulShift/UI/VisionMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Darkness Color", Color) = (0, 0, 0, 1)
        _Center ("Center (viewport)", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Radius (screen height)", Float) = 0.5
        _Softness ("Softness (screen height)", Float) = 0.1
        _Fade ("Transition fade (0-1)", Float) = 0
        _Aspect ("Aspect (width / height)", Float) = 1.7777778
        // UI 기본 셰이더와 같은 Stencil 속성. Mask 아래에 놓여도 경고 없이 동작하게 둔다.
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            fixed4 _Color;
            float4 _Center;
            float _Radius;
            float _Softness;
            float _Fade;
            float _Aspect;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.texcoord = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 가로를 화면비로 늘려야 원이 타원으로 찌그러지지 않는다.
                float2 offset = (i.texcoord - _Center.xy) * float2(_Aspect, 1.0);
                float dist = length(offset);
                float halfSoftness = max(_Softness, 0.0001) * 0.5;
                float outside = smoothstep(_Radius - halfSoftness, _Radius + halfSoftness, dist);

                fixed4 c = _Color * i.color;
                // 그라데이션이 끝난 바깥은 완전 불투명해서 먼 적이 비쳐 보이지 않는다(#124).
                // 몸 전환 페이드는 원 안쪽까지 화면 전체를 함께 덮는다.
                c.a *= max(outside, _Fade);
                return c;
            }
            ENDCG
        }
    }
}
