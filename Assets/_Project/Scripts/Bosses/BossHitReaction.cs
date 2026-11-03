using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스가 피해를 받고도 살아남으면 피격 모션(Hit_{방향})을 오버레이처럼 한 번 재생한다. 모션만 재생하며 패턴·공격을 취소하거나
    /// 경직·무적·넉백을 주지 않는다. 공격·패턴 모션(일회성 상태)이 재생 중이면 재생하지 않고, 최소 간격(BossLifeMotion.MinHitInterval) 안의 연속 피격은 무시한다.
    /// 방향은 지금 보고 있는 방향을 유지한다. 사망하는 피해에는 반응하지 않는다(사망 모션이 이어받는다).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth))]
    public sealed class BossHitReaction : MonoBehaviour
    {
        private EnemyHealth health;
        private EnemyAnimator2D visual;
        private bool subscribed;
        private float lastPlayedAt = float.NegativeInfinity;

        /// <summary>피격 모션을 실제로 재생한 횟수(테스트·표시용).</summary>
        public int PlayCount { get; private set; }

        private void Awake()
        {
            Resolve();
        }

        private void OnEnable()
        {
            Resolve();
            if (!subscribed)
            {
                health.Damaged += OnDamaged;
                subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (subscribed)
            {
                health.Damaged -= OnDamaged;
                subscribed = false;
            }
        }

        private void OnDamaged(float _)
        {
            if (visual == null)
            {
                return;
            }

            var since = float.IsNegativeInfinity(lastPlayedAt) ? -1f : Time.time - lastPlayedAt;
            if (!BossLifeMotion.ShouldPlayHit(health.IsAlive, visual.IsPlayingOneShot, since, BossLifeMotion.MinHitInterval))
            {
                return;
            }

            if (visual.PlayOneShot(BossLifeMotion.HitPrefix, visual.DirectionIndex, BossLifeMotion.HitDuration))
            {
                lastPlayedAt = Time.time;
                PlayCount++;
            }
        }

        private void Resolve()
        {
            if (health == null) health = GetComponent<EnemyHealth>();
            if (visual == null) visual = GetComponentInChildren<EnemyAnimator2D>(true);
        }
    }
}
