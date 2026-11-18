using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 보스 등장·처치, 일반 적 처치 연출 시트를 Resources에서 읽어 프레임 배열로 돌려준다(PR #538 에셋).
    /// 파일이 없으면 빈 배열을 돌려주고, 연출 쪽은 빈 배열이면 아무것도 하지 않는다. 시트마다 한 번만 읽는다.
    /// </summary>
    public static class BossFeelFxSprites
    {
        public const string EntranceShockwave = "BossEntrance_Shockwave_v1";
        public const string EntranceDust = "BossEntrance_Dust_v1";
        public const string BossDefeatBurst = "BossDefeat_Burst_v1";
        public const string EnemyPuff = "EnemyDeath_Puff_v1";
        public const string EnemyDebris = "EnemyDeath_Debris_v1";

        // README 재생 규격(FPS). 보스 등장 충격파 20, 먼지 16, 보스 폭발 16, 일반 연기 20.
        public const float ShockwaveFps = 20f;
        public const float DustFps = 16f;
        public const float BossBurstFps = 16f;
        public const float PuffFps = 20f;

        private static readonly Dictionary<string, Sprite[]> Cache = new Dictionary<string, Sprite[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => Cache.Clear();

        /// <summary>시트의 스프라이트를 이름 끝 번호(00부터) 순서로 돌려준다. 없으면 빈 배열.</summary>
        public static Sprite[] Load(string sheetName)
        {
            if (Cache.TryGetValue(sheetName, out var cached) && IsAlive(cached)) return cached;
            var sprites = Resources.LoadAll<Sprite>(sheetName) ?? new Sprite[0];
            Array.Sort(sprites, (a, b) => string.CompareOrdinal(a.name, b.name));
            Cache[sheetName] = sprites;
            return sprites;
        }

        private static bool IsAlive(Sprite[] sprites)
        {
            foreach (var sprite in sprites) if (sprite == null) return false;
            return true;
        }
    }
}
