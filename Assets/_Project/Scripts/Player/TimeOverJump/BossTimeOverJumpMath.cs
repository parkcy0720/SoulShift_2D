using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>점프 연출 단계(대사 → 웅크림 → 상승 → 정점 → 급강하 → 착지).</summary>
    public enum BossTimeOverJumpStage
    {
        Dialogue,
        Crouch,
        Rise,
        Apex,
        Dive,
        Landed
    }

    /// <summary>
    /// 시간 종료 보스 점프 일격(#686)의 계산을 모은 상태 없는 함수들. 화면·Scene 없이 시험할 수 있게 분리했다.
    /// 바닥 위치(그림자·판정이 있는 곳)와 공중 높이(그림이 떠 있는 정도)는 서로 다른 함수로 계산한다.
    /// </summary>
    public static class BossTimeOverJumpMath
    {
        /// <summary>자세 그림의 방향 수. 순서는 S, SW, W, NW, N, NE, E, SE(EnemyAnimator2D와 같다).</summary>
        public const int DirectionCount = 8;

        /// <summary>
        /// 방향 선택 정책. 보스(from)에서 플레이어(to)를 바라보는 8방향 번호를 고른다.
        /// 두 점이 거의 같으면(거리가 너무 짧아 방향이 의미 없으면) fallback을 그대로 쓴다.
        /// 번호: 0 S(아래) 1 SW 2 W 3 NW 4 N(위) 5 NE 6 E 7 SE.
        /// </summary>
        public static int PickDirection(Vector2 from, Vector2 to, int fallback = 0)
        {
            var delta = to - from;
            if (delta.sqrMagnitude < 0.0001f) return Mathf.Abs(fallback) % DirectionCount;

            var angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            var steps = Mathf.RoundToInt(Mathf.Repeat(-90f - angle, 360f) / 45f);
            return steps % DirectionCount;
        }

        /// <summary>
        /// 점프 시작 시점의 플레이어 위치로 착지 위치를 고정한다(확정 규칙: 시간 종료 중 모든 것이 멈추므로 추적·보정 없음).
        /// 정책을 한 곳에 둔 함수라 나중에 바뀌어도 여기만 고친다.
        /// </summary>
        public static Vector2 LandingTarget(Vector2 playerPositionAtJumpStart) => playerPositionAtJumpStart;

        /// <summary>경과 시간(초)이 어느 단계인지. 대사 시간이 0이면 곧바로 웅크림이다.</summary>
        public static BossTimeOverJumpStage StageAt(float t, float dialogue, float crouch, float rise, float apex, float dive)
        {
            if (t < dialogue) return BossTimeOverJumpStage.Dialogue;
            t -= dialogue;
            if (t < crouch) return BossTimeOverJumpStage.Crouch;
            t -= crouch;
            if (t < rise) return BossTimeOverJumpStage.Rise;
            t -= rise;
            if (t < apex) return BossTimeOverJumpStage.Apex;
            t -= apex;
            return t < dive ? BossTimeOverJumpStage.Dive : BossTimeOverJumpStage.Landed;
        }

        /// <summary>전체 길이(초). 착지 순간까지.</summary>
        public static float TotalSeconds(float dialogue, float crouch, float rise, float apex, float dive)
        {
            return Mathf.Max(0f, dialogue) + Mathf.Max(0f, crouch) + Mathf.Max(0f, rise) + Mathf.Max(0f, apex) + Mathf.Max(0f, dive);
        }

        /// <summary>
        /// 바닥 위치 진행률(0 시작 위치, 1 착지 위치). 상승 동안 거리의 <paramref name="riseShare"/>만큼 감속하며 이동하고,
        /// 정점에서는 멈추며, 급강하에서 나머지를 가속하며 이동한다. 웅크림·대사 중에는 0이다.
        /// </summary>
        public static float GroundProgress(BossTimeOverJumpStage stage, float stageT, float riseShare = 0.85f)
        {
            riseShare = Mathf.Clamp01(riseShare);
            stageT = Mathf.Clamp01(stageT);
            switch (stage)
            {
                case BossTimeOverJumpStage.Rise: return riseShare * (1f - (1f - stageT) * (1f - stageT));
                case BossTimeOverJumpStage.Apex: return riseShare;
                case BossTimeOverJumpStage.Dive: return riseShare + (1f - riseShare) * stageT * stageT;
                case BossTimeOverJumpStage.Landed: return 1f;
                default: return 0f;
            }
        }

        /// <summary>
        /// 공중 높이(월드 유닛, 바닥 위치와 별개). 상승은 감속, 정점은 유지, 급강하는 가속해서 0으로 떨어진다.
        /// </summary>
        public static float AirHeight(BossTimeOverJumpStage stage, float stageT, float peak)
        {
            stageT = Mathf.Clamp01(stageT);
            switch (stage)
            {
                case BossTimeOverJumpStage.Rise: return peak * (1f - (1f - stageT) * (1f - stageT));
                case BossTimeOverJumpStage.Apex: return peak;
                case BossTimeOverJumpStage.Dive: return peak * (1f - stageT * stageT);
                default: return 0f;
            }
        }

        /// <summary>그림자 배율(높을수록 작고 옅다). 높이 0이면 1, 정점이면 minScale.</summary>
        public static float ShadowScale(float height, float peak, float minScale = 0.45f)
        {
            if (peak <= 0f) return 1f;
            return Mathf.Lerp(1f, minScale, Mathf.Clamp01(height / peak));
        }

        /// <summary>단계 안에서의 0~1 진행률.</summary>
        public static float StageProgress(float t, float dialogue, float crouch, float rise, float apex, float dive, BossTimeOverJumpStage stage)
        {
            var start = Mathf.Max(0f, dialogue);
            float length = 0f;
            switch (stage)
            {
                case BossTimeOverJumpStage.Dialogue: start = 0f; length = dialogue; break;
                case BossTimeOverJumpStage.Crouch: length = crouch; break;
                case BossTimeOverJumpStage.Rise: start += crouch; length = rise; break;
                case BossTimeOverJumpStage.Apex: start += crouch + rise; length = apex; break;
                case BossTimeOverJumpStage.Dive: start += crouch + rise + apex; length = dive; break;
                default: return 1f;
            }

            return length <= 0f ? 1f : Mathf.Clamp01((t - start) / length);
        }

        /// <summary>
        /// 점프 연출을 진행해도 되는지. TimeOver 사유로만 멈춰 있을 때만 진행하고,
        /// 메뉴·선택창·상점·개발자 창 등 다른 정지 사유가 하나라도 있으면 그 사유가 풀릴 때까지 멈춘다.
        /// </summary>
        public static bool ShouldAdvance(bool pausedForTimeOver, bool anyOtherPauseReason) => pausedForTimeOver && !anyOtherPauseReason;
    }
}
