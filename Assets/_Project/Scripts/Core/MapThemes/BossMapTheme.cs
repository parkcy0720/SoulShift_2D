using System;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Core
{
    [CreateAssetMenu(menuName = "SoulShift/Map/Boss Map Theme")]
    public sealed class BossMapTheme : ScriptableObject
    {
        [Range(0, 2)] public int bossIndex;
        public string displayName;
        [Tooltip("이미 등장한 보스를 읽어 늦은 활성화·재활성화 때 테마를 복구한다.")]
        public EnemyDefinition bossEnemy;
        [Tooltip("원본 바닥색에만 곱한다. 전역 조명과 후처리 값은 바꾸지 않는다.")]
        public Color groundTint = Color.white;
        [Tooltip("필드가 퍼질 때 경계 테두리 빛 색. 조명 영향을 받지 않는다. 임시 연출값.")]
        public Color rimColor = new Color(0.72f, 0.42f, 1f, 1f);
        [Tooltip("필드가 퍼질 때(등장·처치) 경계에 빛 테두리·그림자 띠·불티를 그릴지. 끄면 바닥·소품이 바뀌는 모습만 남는다. 최종 보스는 포탈 외곽선 없이 판 뒤집기만 보이게 끈다(#638).")]
        public bool showFieldRim = true;
        [Tooltip("필드 안을 덮는 보스 색. 알파가 덮는 세기다. 숲 초록 위에서도 보스 색이 드러나게 바닥색 곱하기와 별도로 둔다. 임시 연출값.")]
        public Color fieldColor = new Color(0.42f, 0.12f, 0.72f, 0.5f);
        public PropReplacement[] replacements = Array.Empty<PropReplacement>();
        [Tooltip("충돌·피해가 없는 바닥 장식. 공격 범위 예고로 사용하지 않는다.")]
        public Sprite[] groundDetails = Array.Empty<Sprite>();
        [Range(0f, 1f)] public float detailOpacity = 0.55f;
        [Min(0.2f)] public float detailWidth = 2.5f;

        public Sprite ReplacementFor(string originalName)
        {
            foreach (var rule in replacements)
                if (rule != null && (originalName == rule.sourceName || originalName.StartsWith(rule.sourceName + "_", StringComparison.Ordinal)))
                    return rule.sprite;
            return null;
        }

        [Serializable]
        public sealed class PropReplacement
        {
            public string sourceName;
            public Sprite sprite;
        }
    }
}
