using System;
using UnityEngine;

namespace SoulShift.Combat
{
    /// <summary>
    /// 영혼 사냥꾼 "이동 입력 반전"(#555, AD-BS04)의 상태를 한 곳에 둔다. WASD 이동만 W↔S, A↔D로 뒤집는다(스킬·공격 입력은 그대로).
    /// 플레이어 오브젝트와 독립된 정적 상태라서 빙의·자발 이탈·영혼 전환으로 오브젝트가 바뀌어도 남은 시간이 유지된다.
    /// 시간은 Time.time(배율 시간)으로 세므로 일시정지·선택창·상점·히트스톱에서 같이 멈춘다.
    /// 해제: 새 판·게임 오버·클리어(PlayerInputReversalRunBinding), 상점 쉴드 사용(<see cref="Clear"/>).
    /// 차단: 상점 쉴드 지속 중에는 <see cref="TryApply"/>가 거부한다(<see cref="IsBlocked"/>, 질의 한 곳).
    /// 영혼의 일반 상태이상 면역과 무관하게 영혼도 받는 별도 예외다(적용 경로가 면역 검사를 거치지 않는다).
    /// </summary>
    public static class PlayerInputReversal
    {
        /// <summary>시험값(초). AD-BS04 반전 지속 시간.</summary>
        public const float DefaultDurationSeconds = 3f;

        private static float endTime = float.NegativeInfinity;
        private static Func<float> clock;
        private static object blockOwner;
        private static Func<bool> blockSource;

        /// <summary>시험에서 시간을 바꿔 끼운다. null이면 Time.time.</summary>
        public static Func<float> Clock
        {
            get => clock;
            set => clock = value;
        }

        private static float Now => clock != null ? clock() : Time.time;

        /// <summary>지금 이동 입력이 반전 중인가.</summary>
        public static bool IsActive => Now < endTime;

        /// <summary>남은 반전 시간(초). 꺼져 있으면 0.</summary>
        public static float Remaining => IsActive ? endTime - Now : 0f;

        /// <summary>새 반전을 막고 있는가(상점 쉴드 지속 중). 쉴드 쪽이 <see cref="RegisterBlockSource"/>로 질의를 등록한다.</summary>
        public static bool IsBlocked => blockSource != null && blockSource();

        /// <summary>
        /// seconds 동안 반전을 건다. 이미 반전 중이면 남은 시간이 더 긴 쪽을 유지한다(늘어나지만 겹쳐 쌓이지 않는다).
        /// 쉴드 지속 중이거나 seconds가 0 이하면 아무 일도 없고 false.
        /// </summary>
        public static bool TryApply(float seconds)
        {
            if (!(seconds > 0f) || float.IsInfinity(seconds) || IsBlocked) return false;

            endTime = Mathf.Max(endTime, Now + seconds);
            return true;
        }

        /// <summary>반전을 즉시 해제한다. 상점 쉴드 사용·새 판·게임 오버에서 부른다.</summary>
        public static void Clear() => endTime = float.NegativeInfinity;

        /// <summary>이동 입력에 반전을 적용한다. 반전 중이 아니면 그대로, 반전 중이면 (x, y) → (−x, −y) (W↔S, A↔D).</summary>
        public static Vector2 Apply(Vector2 input) => IsActive ? Reverse(input) : input;

        /// <summary>순수 변환: W↔S, A↔D(대각선 포함).</summary>
        public static Vector2 Reverse(Vector2 input) => new Vector2(-input.x, -input.y);

        /// <summary>쉴드 지속 여부 질의를 등록한다. 한 소유자만 등록되며 새 등록이 이전 것을 대체한다(#556 연결 지점).</summary>
        public static void RegisterBlockSource(object owner, Func<bool> isBlocking)
        {
            if (owner == null || isBlocking == null) return;
            blockOwner = owner;
            blockSource = isBlocking;
        }

        /// <summary>owner가 등록한 질의를 지운다. 다른 소유자의 등록은 건드리지 않는다.</summary>
        public static void UnregisterBlockSource(object owner)
        {
            if (owner == null || !ReferenceEquals(blockOwner, owner)) return;
            blockOwner = null;
            blockSource = null;
        }

        /// <summary>시험용: 모든 상태(시계·차단 질의 포함)를 처음으로 되돌린다.</summary>
        public static void ResetAllForTests()
        {
            Clear();
            clock = null;
            blockOwner = null;
            blockSource = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReloadDisabled() => ResetAllForTests();
    }
}
