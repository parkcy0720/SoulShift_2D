using System;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.UI.Story
{
    /// <summary>#700: 기존 BodyDefinition.Id로 첫 빙의 일러스트를 선택한다.</summary>
    [CreateAssetMenu(menuName = "SoulShift/Story/First Possession Cutscene Art")]
    public sealed class FirstPossessionCutsceneArt : ScriptableObject
    {
        [Serializable]
        public sealed class BodyArt
        {
            [Tooltip("BodyDefinition.Id와 같은 값: knight, mage, assassin, golem")]
            public string bodyId;
            [Tooltip("새 컷씬 일러스트. 비어 있으면 기존 압축 컷씬을 표시한다. 전체 320×180 구도 기준.")]
            public Sprite illustration;
            [Tooltip("일러스트 제작 전 임시 이미지. 기존 possession.bytes를 연결한다.")]
            public TextAsset placeholder;
        }

        [SerializeField] private BodyArt[] bodies = new BodyArt[0];

        /// <summary>알 수 없는 몸·누락 슬롯은 null: 화면이 기존 possession 컷으로 대체한다.</summary>
        public BodyArt Find(BodyDefinition body)
        {
            if (body == null || string.IsNullOrEmpty(body.Id) || bodies == null) return null;
            foreach (var entry in bodies)
                if (entry != null && entry.bodyId == body.Id) return entry;
            return null;
        }
    }
}
