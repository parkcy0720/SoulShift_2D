using SoulShift.EnvironmentAttacks;

namespace SoulShift.Player
{
    /// <summary>
    /// #637에서 추가한 효과음 ID와 재생 규칙(순수 함수). 음원은 Audio/Resources/SoulSfx/&lt;id&gt;.wav이며
    /// 만드는 방법은 Tools/Audio/build_issue637_sfx.py다. 재생 호출은 SoulSfxBindings가 읽기 전용 구독으로 맡는다.
    /// </summary>
    public static class SoulSfxExtraIds
    {
        /// <summary>#682: 사용자가 선택한 Pixabay Alarm을 3초로 편집한 웨이브 경고음.</summary>
        public const string WaveSiren = "wave.siren";

        public const string ShopOpen = "shop.open";
        public const string ShopHover = "shop.hover";
        public const string ShopPurchase = "shop.purchase";
        public const string LavaSizzle = "map.lava_sizzle";
        public const string PlateStep = "map.plate_step";
        public const string DeathSlow = "death.slow";

        /// <summary>이 작업에서 새로 만든 음원 6종(시험·점검용).</summary>
        public static readonly string[] All = { ShopOpen, ShopHover, ShopPurchase, LavaSizzle, PlateStep, DeathSlow };

        /// <summary>
        /// 일회용 환경 공격(상자 보상)이 터질 때 쓰는 소리. 보스 환경 공격과 같은 모양이라 같은 음원(hazard.*)을 쓴다.
        /// 알 수 없는 종류는 null(소리 없음).
        /// </summary>
        public static string EnvironmentAttackDetonation(EnvironmentAttackKind kind)
        {
            switch (kind)
            {
                case EnvironmentAttackKind.BrazierFlame: return "hazard.furnace";
                case EnvironmentAttackKind.WatcherBeam: return "hazard.watch_beam";
                case EnvironmentAttackKind.SoulRift: return "hazard.soul_rift";
                default: return null;
            }
        }

        /// <summary>슬로모션이 꺼진 상태에서 켜진 순간에만 true. 한 번의 슬로모션에 소리를 한 번만 내기 위한 판정.</summary>
        public static bool SlowMotionStarted(bool wasActive, bool isActive) => isActive && !wasActive;
    }
}
