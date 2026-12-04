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

        /// <summary>
        /// 첫 빙의 컷의 첫 대사를 처음 빙의한 몸에 맞춘다. 컷씬 비트맵 글꼴에 있는 글자만 쓴다(없는 글자는 ?로 나온다).
        /// 알 수 없는 몸·null은 몸 이름 없는 공통 대사.
        /// </summary>
        public static string FirstLine(BodyDefinition body)
        {
            switch (body != null ? body.Id : null)
            {
                case "knight": return "저 갑옷 속이라면… 다시 움직일 수 있을까.";
                case "mage": return "저 마법사의 몸이라면… 다시 움직일 수 있을까.";
                case "assassin": return "저 빠른 몸이라면… 다시 움직일 수 있을까.";
                case "golem": return "저 돌 몸이라면… 다시 움직일 수 있을까.";
                default: return "저 몸이라면… 다시 움직일 수 있을까.";
            }
        }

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
