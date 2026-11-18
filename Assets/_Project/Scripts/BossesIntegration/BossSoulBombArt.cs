using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 폭탄(#505) 연출 그림 이름과 불러오기. 그림은 Assets/_Project/Art/BossSkillVfx/SoulBomb/Resources에 있다.
    /// 프레임을 하나라도 못 찾으면 null을 돌려주고, 호출한 쪽이 기존 자리표시 표시로 돌아간다.
    /// </summary>
    internal static class BossSoulBombArt
    {
        /// <summary>구체(32x32px) 6프레임 이름 앞부분. 뒤에 _01~_06이 붙는다.</summary>
        public const string OrbPathPrefix = "SoulBomb_Orb_v1_";

        public const int OrbFrameCount = 6;

        /// <summary>구체가 도는 속도(프레임/초).</summary>
        public const float OrbFps = 10f;

        /// <summary>폭발(128x128px) 7프레임 이름 앞부분. 뒤에 _01~_07이 붙는다. 지름 4유닛 기준 그림이다.</summary>
        public const string BlastPathPrefix = "SoulBomb_Blast_v1_";

        public const int BlastFrameCount = 7;

        /// <summary>폭발을 한 번 재생하는 속도(프레임/초). 7프레임 = 0.5초.</summary>
        public const float BlastFps = 14f;

        private static Sprite[] orbFrames;
        private static Sprite[] blastFrames;

        public static Sprite[] LoadOrbFrames() => Load(OrbPathPrefix, OrbFrameCount, ref orbFrames);

        public static Sprite[] LoadBlastFrames() => Load(BlastPathPrefix, BlastFrameCount, ref blastFrames);

        private static Sprite[] Load(string prefix, int count, ref Sprite[] cache)
        {
            if (cache != null && cache.Length == count && cache[0] != null)
            {
                return cache;
            }

            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                frames[i] = Resources.Load<Sprite>(prefix + (i + 1).ToString("00"));
                if (frames[i] == null)
                {
                    cache = null;
                    return null;
                }
            }

            cache = frames;
            return cache;
        }
    }
}
