using System;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.UI.Story
{
    /// <summary>#700: 최초 빙의 몸으로 빙의·발각·저지 세 장면을 선택한다.</summary>
    [CreateAssetMenu(menuName = "SoulShift/Story/First Possession Cutscene Art")]
    public sealed class FirstPossessionCutsceneArt : ScriptableObject
    {
        [Serializable]
        public sealed class BodyArt
        {
            [Tooltip("BodyDefinition.Id: knight, mage, assassin, golem")]
            public string bodyId;
            [Tooltip("첫 빙의 그림. 전체 320×180 구도 기준.")]
            public Sprite illustration;
            [Tooltip("발각 그림. 누락 시 같은 몸의 첫 빙의 그림으로 대체한다.")]
            public Sprite discoveryIllustration;
            [Tooltip("저지 그림. 누락 시 같은 몸의 첫 빙의 그림으로 대체한다.")]
            public Sprite interceptionIllustration;
            [Tooltip("발각 대사의 화자. 비어 있으면 카탈로그 화자를 사용한다.")]
            public string discoverySpeaker;
            [Tooltip("저지 대사의 화자. 비어 있으면 카탈로그 화자를 사용한다.")]
            public string interceptionSpeaker;
            [Tooltip("첫 빙의 그림도 없을 때 사용할 기존 possession.bytes.")]
            public TextAsset placeholder;

            public Sprite IllustrationFor(string cutId)
            {
                switch (cutId)
                {
                    case "possession": return illustration;
                    case "discovery": return discoveryIllustration != null ? discoveryIllustration : illustration;
                    case "interception": return interceptionIllustration != null ? interceptionIllustration : illustration;
                    default: return null;
                }
            }

            public string SpeakerFor(string cutId)
            {
                switch (cutId)
                {
                    case "discovery": return discoverySpeaker;
                    case "interception": return interceptionSpeaker;
                    default: return null;
                }
            }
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

        /// <summary>알 수 없는 몸은 null: 화면이 해당 장면의 기존 압축 프레임으로 대체한다.</summary>
        public BodyArt Find(BodyDefinition body)
        {
            if (body == null || string.IsNullOrEmpty(body.Id) || bodies == null) return null;
            foreach (var entry in bodies)
                if (entry != null && entry.bodyId == body.Id) return entry;
            return null;
        }
    }
}
