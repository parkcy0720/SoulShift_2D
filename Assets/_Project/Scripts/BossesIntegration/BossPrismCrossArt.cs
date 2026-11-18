using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 교차 광선(#504) 연출 그림 이름과 불러오기. 그림은 Assets/_Project/Art/BossSkillVfx/PrismCross/Resources에 있다.
    /// 그림을 하나라도 못 찾으면 null을 돌려주고, 패턴은 기존 예고 프리팹 표시를 그대로 쓴다.
    /// </summary>
    internal static class BossPrismCrossArt
    {
        /// <summary>발사 광선 본체 한 칸(48x19px). 길이에 맞춰 이어 붙이므로 가로 Wrap은 Repeat다.</summary>
        public const string BeamTilePath = "PrismCross_BeamTile_v1";

        /// <summary>얇은 예고선(48x7px). 한 장을 선 길이만큼 늘려 그린다.</summary>
        public const string WarningPath = "PrismCross_Warning_v1";

        /// <summary>프리즘(40x40px) 6프레임 이름 앞부분. 뒤에 _01~_06이 붙는다.</summary>
        public const string HubPathPrefix = "PrismCross_Hub_v1_";

        public const int HubFrameCount = 6;

        /// <summary>프리즘이 도는 속도(프레임/초).</summary>
        public const float HubFps = 12f;

        private static Sprite[] hubFrames;

        public static Texture2D LoadBeamTexture() => Resources.Load<Texture2D>(BeamTilePath);

        public static Texture2D LoadWarningTexture() => Resources.Load<Texture2D>(WarningPath);

        /// <summary>프리즘 6프레임. 하나라도 없으면 null.</summary>
        public static Sprite[] LoadHubFrames()
        {
            if (hubFrames != null && hubFrames.Length == HubFrameCount && hubFrames[0] != null)
            {
                return hubFrames;
            }

            var frames = new Sprite[HubFrameCount];
            for (int i = 0; i < HubFrameCount; i++)
            {
                frames[i] = Resources.Load<Sprite>(HubPathPrefix + (i + 1).ToString("00"));
                if (frames[i] == null)
                {
                    hubFrames = null;
                    return null;
                }
            }

            hubFrames = frames;
            return hubFrames;
        }
    }
}
