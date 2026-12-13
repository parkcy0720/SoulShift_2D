using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 보스 생성 직후 한 번 재생하는 등장 연출(Entrance_{방향} 몸체 12프레임 + 발 위치의 등장 FX 12프레임).
    /// 연출 중에는 피해를 모두 무시(EnemyHealth.IsInvulnerable)하고, AI(EnemyBrain2D)와 패턴을 멈추고, 모든 충돌체를 끈다.
    /// 끝나면(또는 컴포넌트가 꺼지거나 보스가 죽으면) 켜 둔 것만 원래대로 되돌리고 FX를 지운다. 등장은 인스턴스당 한 번만 한다.
    /// 시간은 deltaTime이라 일시정지(timeScale 0)에서는 멈췄다가 이어진다. 새 런에서는 BossDirector가 보스를 파괴한다.
    /// BossDirector가 생성·설정 직후 Begin을 호출한다. 프리팹을 직접 Instantiate하는 곳(테스트·디버그)에서는 자동으로 시작하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyHealth), typeof(EnemyBrain2D))]
    public sealed class BossEntrance : MonoBehaviour
    {
        [SerializeField, Tooltip("등장 FX(*_entrance_fx) 0~11번 프레임. 비우면 FX 없이 몸체만 재생한다.")]
        private Sprite[] fxFrames;

        private EnemyHealth health;
        private EnemyBrain2D brain;
        private EnemyAnimator2D visual;
        private SpriteRenderer visualRenderer;
        private BossSpriteFx fx;
        private readonly List<Collider2D> disabledColliders = new List<Collider2D>(4);
        private bool brainWasEnabled;
        private bool started;
        private bool stepDustFired;
        private BossMovementFx movementFx;
        private float elapsed;
        private float presentationDelay;
        private int presentationDirection;
        private readonly List<SpriteRenderer> hiddenRenderers = new List<SpriteRenderer>();
        private Func<bool> holdCombat;

        /// <summary>등장 연출이 진행 중인지.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>등장 연출이 끝났거나 취소돼 다시 시작하지 않는 상태인지.</summary>
        public bool IsFinished { get; private set; }

        public float Duration => BossLifeMotion.EntranceDuration;

        public int FxCount => fx != null ? 1 : 0;

        /// <summary>카메라 선이동 중에는 false. 기존 Begin 호출은 즉시 재생한다.</summary>
        public bool HasPresentationStarted { get; private set; }

        public float RemainingPresentationSeconds => Mathf.Max(0f, presentationDelay) + Mathf.Max(0f, Duration - elapsed);

        private void Awake()
        {
            Resolve();
        }

        private void Update()
        {
            if (!IsPlaying)
            {
                return;
            }

            if (!HasPresentationStarted)
            {
                if (Time.deltaTime <= 0f) return;
                presentationDelay = Mathf.Max(0f, presentationDelay - Time.deltaTime);
                if (presentationDelay > 0f) return;
                StartPresentation();
                return;
            }

            elapsed += Time.deltaTime;
            // 집행관의 무거운 걸음(등장 7번 프레임)에 발 먼지를 한 번만 만든다. 걸음 먼지 프레임이 없는 보스는 건너뛴다.
            if (BossDustFxMath.ShouldFire(stepDustFired, elapsed, BossDustFxMath.StepTime(BossDustFxMath.WardenStepFrame, BossLifeMotion.EntranceFps)))
            {
                stepDustFired = true;
                if (movementFx != null) movementFx.PlayStepDust();
            }

            if (elapsed + 1e-5f >= Duration)
            {
                ClearFx();
                if (holdCombat?.Invoke() != true) Finish();
            }
        }

        private void OnDisable()
        {
            // 연출 도중 꺼지면(풀 반환 등) 무적·정지·충돌체를 되돌려 남기지 않고, 이 인스턴스는 다시 등장하지 않는다.
            if (IsPlaying)
            {
                Finish();
            }
        }

        private void OnDestroy()
        {
            ClearFx();
        }

        /// <summary>
        /// 등장 연출을 시작한다(인스턴스당 한 번). 방향은 시작 때 고정한다. 이미 시작했거나 죽었거나 꺼져 있으면 false.
        /// </summary>
        public bool Begin(Vector2 directionToTarget)
            => BeginAfterFocus(directionToTarget, 0f);

        /// <summary>카메라 선이동 중에도 무적·AI 정지를 유지하고 표시·애니메이션만 기다린다.</summary>
        public bool BeginAfterFocus(Vector2 directionToTarget, float leadSeconds)
        {
            Resolve();
            if (started || !isActiveAndEnabled || health == null || !health.IsAlive)
            {
                return false;
            }

            started = true;
            IsPlaying = true;
            elapsed = 0f;
            presentationDelay = Mathf.Max(0f, leadSeconds);
            HasPresentationStarted = false;
            stepDustFired = false;
            movementFx = GetComponent<BossMovementFx>();

            health.IsInvulnerable = true;
            brainWasEnabled = brain.enabled;
            brain.enabled = false;
            foreach (var collider in GetComponentsInChildren<Collider2D>(true))
            {
                if (collider.enabled)
                {
                    collider.enabled = false;
                    disabledColliders.Add(collider);
                }
            }

            var rigidbody = GetComponent<Rigidbody2D>();
            if (rigidbody != null)
            {
                rigidbody.linearVelocity = Vector2.zero;
            }

            presentationDirection = visual != null
                ? (directionToTarget.sqrMagnitude > 0.0001f ? EnemyAnimator2D.DirectionFromVector(directionToTarget) : visual.DirectionIndex)
                : 0;
            if (presentationDelay > 0f)
            {
                foreach (var renderer in GetComponentsInChildren<SpriteRenderer>(true))
                {
                    // enabled는 다른 표시 제어가 소유한다. 선이동은 렌더링만 억제한다.
                    if (renderer.forceRenderingOff) continue;
                    hiddenRenderers.Add(renderer);
                    renderer.forceRenderingOff = true;
                }
            }
            else StartPresentation();

            return true;
        }

        private void RestoreRenderers()
        {
            foreach (var renderer in hiddenRenderers) if (renderer != null) renderer.forceRenderingOff = false;
            hiddenRenderers.Clear();
        }

        private void StartPresentation()
        {
            RestoreRenderers();
            HasPresentationStarted = true;
            if (visual == null) return;
            visual.PlayOneShot(BossLifeMotion.EntrancePrefix, presentationDirection, Duration);
            SpawnFx();
        }

        /// <summary>Keep the entrance's combat lock after the animation while a scene transition is active.</summary>
        public void HoldCombatWhile(Func<bool> condition)
        {
            if (IsPlaying) holdCombat = condition;
        }

        /// <summary>진행 중인 등장 연출을 건너뛰고 지금 끝낸다(무적·정지·충돌체 복구). 연출 중이 아니면 아무것도 하지 않는다. 테스트·디버그용.</summary>
        public void Skip()
        {
            if (IsPlaying)
            {
                Finish();
            }
        }

        private void SpawnFx()
        {
            if (fxFrames == null || fxFrames.Length == 0)
            {
                return;
            }

            // FX 칸은 중앙 피벗이고 몸체 피벗이 발 위치라, Visual 위치(=발)에 놓고 몸체와 같은 월드 배율로 맞춘다. 바닥의 그림자 문이라 몸 아래에 그린다.
            var layerId = visualRenderer != null ? visualRenderer.sortingLayerID : 0;
            var order = (visualRenderer != null ? visualRenderer.sortingOrder : 0) - 1;
            var scale = Mathf.Abs(visual.transform.lossyScale.x);
            fx = BossSpriteFx.Play(fxFrames, BossLifeMotion.EntranceFps, visual.transform.position, scale, layerId, order, gameObject.scene);
        }

        private void Finish()
        {
            RestoreRenderers();
            presentationDelay = 0f;
            holdCombat = null;
            IsPlaying = false;
            IsFinished = true;
            if (health != null)
            {
                health.IsInvulnerable = false;
            }

            for (var i = 0; i < disabledColliders.Count; i++)
            {
                if (disabledColliders[i] != null)
                {
                    disabledColliders[i].enabled = true;
                }
            }

            disabledColliders.Clear();

            // 이미 죽은 보스(MarkDead)는 다시 켜지 않는다.
            if (brain != null && brainWasEnabled && health != null && health.IsAlive)
            {
                brain.enabled = true;
            }

            if (visual != null)
            {
                visual.CancelOneShot();
            }

            ClearFx();
        }

        private void ClearFx()
        {
            if (fx != null)
            {
                fx.Cancel();
            }

            fx = null;
        }

        private void Resolve()
        {
            if (health == null) health = GetComponent<EnemyHealth>();
            if (brain == null) brain = GetComponent<EnemyBrain2D>();
            if (visual == null)
            {
                visual = GetComponentInChildren<EnemyAnimator2D>(true);
                visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
            }
        }
    }
}
