using System;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 사망 연출 동안 본체를 남기고, 연출이 끝나면(사망 클립 길이 + 마지막 자세 유지) 본체를 정리하며 Completed를 알린다.
    /// 사망 모션 자체(Death_{방향}→Corpse_{방향})는 EnemyAnimator2D가 사망 때 방향을 고정해 1회 재생한다.
    /// 연출 중에는 모든 충돌체를 꺼 판정을 없애고 진행 중이던 공격을 피해 없이 취소한다(AI는 EnemyBrain2D.MarkDead, 패턴은 컨트롤러가 사망 때 이미 끈다).
    /// 시간은 deltaTime이라 일시정지(timeScale 0)에서는 멈췄다가 재개 뒤 이어진다. 새 런 정리는 BossDirector가 즉시 한다(DestroyNow).
    /// EnemyLifecycle2D는 이 컴포넌트가 켜져 있으면 본체를 바로 Destroy하지 않는다(IEnemyDeathHold).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth))]
    public sealed class BossDeathSequence : MonoBehaviour, IEnemyDeathHold
    {
        [SerializeField, Min(0f), Tooltip("사망 클립 길이(초). 14프레임 ÷ 12FPS(README).")]
        private float clipSeconds = BossLifeMotion.DeathClipDuration;

        [SerializeField, Min(0f), Tooltip("클립이 끝난 뒤 마지막 자세를 보여 주는 시간(초, 임시 TBD).")]
        private float holdSeconds = BossLifeMotion.DeathHoldSeconds;

        private EnemyHealth health;
        private bool subscribed;
        private float elapsed;

        public bool HoldsBodyUntilDone => isActiveAndEnabled;

        /// <summary>사망 연출이 진행 중인지(사망 후 정리 전).</summary>
        public bool IsPlaying { get; private set; }

        public bool IsCompleted { get; private set; }

        public float TotalSeconds => BossLifeMotion.DeathPresentationDuration(clipSeconds, holdSeconds);
        public float ElapsedSeconds => elapsed;

        /// <summary>사망 클립(쓰러지는 동작) 길이. 이 시간이 지나면 보스가 완전히 누운 자세를 유지한다(#693 처치 대사 시점).</summary>
        public float ClipSeconds => clipSeconds;

        /// <summary>쓰러지는 동작이 끝나 보스가 누운 상태인지. 클립이 없으면 처음부터 true다.</summary>
        public bool IsLyingDown => elapsed + 1e-5f >= clipSeconds;

        /// <summary>연출이 끝나 본체를 정리하기 직전에 한 번 호출된다. 즉시 정리(DestroyNow)에서는 호출되지 않는다.</summary>
        public event Action<BossDeathSequence> Completed;

        /// <summary>테스트·에디터 설정용.</summary>
        public void Configure(float clip, float hold)
        {
            clipSeconds = Mathf.Max(0f, clip);
            holdSeconds = Mathf.Max(0f, hold);
        }

        private void Awake()
        {
            Resolve();
        }

        private void OnEnable()
        {
            Resolve();
            if (!subscribed)
            {
                health.Died += OnDied;
                subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (subscribed)
            {
                health.Died -= OnDied;
                subscribed = false;
            }
        }

        private void OnDied(EnemyDeathInfo _)
        {
            if (IsPlaying || IsCompleted)
            {
                return;
            }

            IsPlaying = true;
            elapsed = 0f;
            foreach (var collider in GetComponentsInChildren<Collider2D>(true))
            {
                collider.enabled = false;
            }

            var attack = GetComponent<BossAttackSequence>();
            if (attack != null)
            {
                attack.Cancel();
            }
        }

        private void Update()
        {
            if (!IsPlaying)
            {
                return;
            }

            elapsed += Time.deltaTime;
            if (elapsed + 1e-5f < TotalSeconds)
            {
                return;
            }

            IsPlaying = false;
            IsCompleted = true;
            Completed?.Invoke(this);
            Destroy(gameObject);
        }

        /// <summary>새 런 등에서 연출을 건너뛰고 본체를 즉시 정리한다. Completed는 호출하지 않는다.</summary>
        public void DestroyNow()
        {
            IsPlaying = false;
            IsCompleted = true;
            Destroy(gameObject);
        }

        private void Resolve()
        {
            if (health == null) health = GetComponent<EnemyHealth>();
        }
    }
}
