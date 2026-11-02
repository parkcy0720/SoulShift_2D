using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 이 적이 지금 쓸 스킬 레벨을 RunClock의 경과 시간과 보스 등장 시각(0번·1번)에서 계산해 알려 준다(FR-S11).
    /// 상태를 저장하지 않고 질의 때마다 계산하므로, 이미 살아 있는 적도 올라간 레벨을 쓰고 새 런(RunClock 초기화)에서는 1로 돌아가며
    /// 일시정지 중에는 RunClock이 멈춰 있어 레벨도 바뀌지 않는다. 구독이 없어 짝 맞출 이벤트도 없다.
    /// 보스에는 붙이지 않는다(보스 스킬은 이 규칙의 대상이 아니다, §9.1).
    /// Enemies는 Core를 참조하지 않으므로 RunClock을 읽는 이 컴포넌트는 Integration 계층에 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemySkillLevel : MonoBehaviour, IEnemySkillLevelSource
    {
        private RunClock runClock;

        /// <summary>RunClock이 없는 Scene(테스트 등)에서는 시작 레벨 1이다.</summary>
        public int CurrentSkillLevel
        {
            get
            {
                var clock = ResolveClock();
                if (clock == null)
                {
                    return EnemySkillLevelRule.MinLevel;
                }

                return EnemySkillLevelRule.Compute(clock.Elapsed, BossTime(clock, 0), BossTime(clock, 1));
            }
        }

        /// <summary>RunClock을 직접 지정한다. 지정하지 않으면 Scene에서 처음 찾은 것을 쓴다.</summary>
        public void SetRunClock(RunClock value) => runClock = value;

        private RunClock ResolveClock()
        {
            if (runClock == null)
            {
                runClock = FindFirstObjectByType<RunClock>();
            }

            return runClock;
        }

        // 보스 시각이 모자라면 그 단계는 오지 않는 것으로 본다.
        private static float BossTime(RunClock clock, int index)
        {
            return index < clock.BossCount ? clock.GetBossTime(index) : float.PositiveInfinity;
        }
    }
}
