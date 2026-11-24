using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 감찰관 패턴 — 감시안 소환(#355, 제안, 팀 합의 대기). 플레이어 둘레에 눈알 오브젝트 여러 개를 설치하고,
    /// 눈알마다 충전(예고) 뒤 플레이어를 향해 직선 탄을 쏜다. 같은 박자로 정해진 횟수만 쏘고 잠깐 남았다가 모두 사라진다.
    /// 눈알은 BossWatcherEye(표시 전용)다: 체력·충돌체가 없어 플레이어가 부술 수 없고, 일반 적 처치 수·드롭·아군 전환(#332 면역) 규칙과 무관하다.
    /// 소환물(눈알·예고)은 패턴 종료(Finished)·Cancel(보스 사망·새 런·게임 오버·비활성)에서 반드시 파괴하고, 동시에 존재하는 수는 maxConcurrentEyes로 막는다.
    /// 탄 발사는 BossProjectileLauncher(공용, #357과 공유)가 맡는다. Cancel에서는 이미 쏜 탄도 지우고, 정상 종료에서는 날아가는 탄이 수명까지 남는다.
    /// 컨트롤러는 예고 단계에서 Tick을 부르지 않으므로 스케줄러 예고 시간은 0으로 두고 충전(예고)·발사를 모두 실행 구간 안에서 센다(#354와 같은 이유).
    /// 영혼·무적은 TakeDamage가 맡으므로 영혼일 때도 눈알·예고·탄 연출은 그대로 진행되고 피해만 없다. 시간은 Tick(게이트 통과 후)으로만 흐른다.
    /// 수치는 모두 임시값(TBD)이다. 단계 계산은 BossEyeSequence, 위치 계산은 BossEyePlacement(순수 C#)가 맡는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    [RequireComponent(typeof(BossProjectileLauncher))]
    public sealed class BossWatcherEyesPattern : MonoBehaviour, IBossPatternModule
    {
        // 모듈이 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다. 스케줄러 실행 시간은 프레임 오차로 마지막 발사가 잘리지 않게 여유를 둔다.
        private const float ActiveGuardSeconds = 0.5f;

        [Header("감시안 소환 (임시값, TBD, #355)")]
        [SerializeField, Range(1, 8), Tooltip("한 번에 설치하는 눈알 수")] private int eyeCount = 3;
        [SerializeField, Range(1, 12), Tooltip("동시에 존재할 수 있는 눈알 수 상한. 설치 수는 이 값을 넘지 않는다.")] private int maxConcurrentEyes = 6;
        [SerializeField, Min(0f), Tooltip("플레이어에서 눈알까지 최소 거리(유닛)")] private float minRadius = 4f;
        [SerializeField, Min(0f), Tooltip("플레이어에서 눈알까지 최대 거리(유닛)")] private float maxRadius = 8f;
        [SerializeField, Min(0f), Tooltip("눈알 사이 최소 간격(유닛)")] private float minSpacing = 3f;
        [SerializeField, Min(0f), Tooltip("보스에서 눈알까지 최소 거리(유닛)")] private float bossClearance = 3f;
        [SerializeField, Min(0f), Tooltip("맵 가장자리에서 띄울 거리(유닛)")] private float edgeMargin = 1f;
        [SerializeField, Min(0.01f), Tooltip("설치 뒤 첫 발사까지 충전 시간(초). 이 동안 눈알마다 예고가 뜬다.")] private float chargeSeconds = 1.2f;
        [SerializeField, Range(1, 6), Tooltip("눈알이 쏘는 횟수")] private int volleyCount = 2;
        [SerializeField, Min(0.01f), Tooltip("두 번째 발사부터 다음 발사까지 충전 시간(초)")] private float volleyIntervalSeconds = 1f;
        [SerializeField, Min(0f), Tooltip("마지막 발사 뒤 눈알이 남아 있는 시간(초)")] private float lingerSeconds = 0.5f;
        [SerializeField, Min(0.01f), Tooltip("탄 속도(유닛/초)")] private float shotSpeed = 7f;
        [SerializeField, Min(0.01f), Tooltip("탄 수명(초)")] private float shotLifetime = 3f;
        [SerializeField, Min(0.01f), Tooltip("탄 판정 반지름(유닛)")] private float shotHitRadius = 0.25f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 탄 피해 배율(탄 하나당 최대 1회)")] private float damageMultiplier = 0.6f;
        [SerializeField, Min(0.1f), Tooltip("눈알 그림 크기 배율")] private float eyeScale = 1.2f;
        [SerializeField, Min(0.1f), Tooltip("충전 예고 원 반지름(유닛)")] private float telegraphRadius = 0.9f;
        [SerializeField, Tooltip("충전 예고 프리팹(Telegraph_Area). 비우면 예고 원 없이 눈알의 색·크기 변화로만 충전을 보여 준다.")] private GameObject eyeTelegraphPrefab;
        [SerializeField, Tooltip("0이 아니면 이 값으로 위치를 고정한다(테스트·재현용). 0이면 매번 무작위.")] private int placementSeed;

        private sealed class Eye
        {
            public BossWatcherEye Body;
            public GameObject Telegraph;
        }

        private readonly List<Eye> eyes = new List<Eye>(8);

        private BossPatternController host;
        private BossProjectileLauncher launcher;
        private EnemyLifecycle2D lifecycle;
        private BossEyeSequence sequence;
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private float chargeElapsed;
        private float chargeDuration;

        public BossPatternKind Kind => BossPatternKind.WatcherEyes;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, 0f, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossEyeStep Step => sequence != null ? sequence.Step : BossEyeStep.Idle;

        /// <summary>지금 살아 있는 눈알 수(테스트·표시용).</summary>
        public int EyeCount
        {
            get
            {
                int alive = 0;
                for (int i = 0; i < eyes.Count; i++)
                {
                    if (eyes[i].Body != null) alive++;
                }

                return alive;
            }
        }

        /// <summary>이번 패턴에서 쏜 탄 수(테스트·표시용).</summary>
        public int ShotsFired { get; private set; }

        /// <summary>이번 패턴에서 지금까지 쏜 발사(모든 눈알이 한 번 쏘면 1) 횟수(테스트·표시용).</summary>
        public int VolleysFired { get; private set; }

        /// <summary>눈알 수 상한(설치 수 ≤ 이 값).</summary>
        public int MaxConcurrentEyes => maxConcurrentEyes;

        /// <summary>지금 살아 있는 눈알의 위치(테스트용).</summary>
        public List<Vector2> EyePositions()
        {
            var result = new List<Vector2>(eyes.Count);
            for (int i = 0; i < eyes.Count; i++)
            {
                if (eyes[i].Body != null) result.Add(eyes[i].Body.transform.position);
            }

            return result;
        }

        private BossEyeSequence NewSequence() => new BossEyeSequence(volleyCount, chargeSeconds, volleyIntervalSeconds, lingerSeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            launcher = GetComponent<BossProjectileLauncher>();
            lifecycle = GetComponent<EnemyLifecycle2D>();
            if (sequence != null)
            {
                sequence.ChargeStarted -= OnChargeStarted;
                sequence.VolleyFired -= OnVolleyFired;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.ChargeStarted += OnChargeStarted;
            sequence.VolleyFired += OnVolleyFired;
            sequence.Completed += OnCompleted;
            ResetState(true);
        }

        public void BeginTelegraph()
        {
            // 예고 시간이 0이라 보통 오지 않는다. 설정이 바뀌어 와도 아무 것도 하지 않고 실행에서 시작한다.
        }

        public void BeginActive()
        {
            // 새 패턴 시작은 이전 패턴이 남긴 탄을 지우지 않는다(탄은 수명·취소로만 사라진다).
            ResetState(false);
            ShotsFired = 0;
            VolleysFired = 0;
            host.Body.linearVelocity = Vector2.zero;
            SpawnEyes();
            sequence.Begin();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
            if (sequence.Step == BossEyeStep.Charge && chargeDuration > 0f)
            {
                chargeElapsed += deltaTime;
                var progress = Mathf.Clamp01(chargeElapsed / chargeDuration);
                for (int i = 0; i < eyes.Count; i++)
                {
                    if (eyes[i].Body != null) eyes[i].Body.SetCharge(progress);
                }
            }
        }

        public void FixedTick()
        {
            // 눈알이 쏘는 동안 보스는 제자리에 선다(추적이 꺼져 있어 속도는 0이다).
        }

        public void Finished()
        {
            // 정상 종료: 소환물은 지우되 날아가는 탄은 수명까지 둔다.
            ResetState(false);
        }

        public void Cancel()
        {
            ResetState(true);
        }

        private void ResetState(bool clearShots)
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            ClearEyes();
            chargeElapsed = 0f;
            chargeDuration = 0f;
            if (clearShots && launcher != null)
            {
                launcher.ClearAll();
            }
        }

        // ── 소환·정리 ──────────────────────────────────────────

        private Transform Target => lifecycle != null && lifecycle.Brain != null ? lifecycle.Brain.Target : null;

        private void SpawnEyes()
        {
            ResolveMapBounds();
            var bossPosition = (Vector2)host.transform.position;
            var target = Target;
            var playerPosition = target != null ? (Vector2)target.position : bossPosition + Vector2.right * ((minRadius + maxRadius) * 0.5f);
            int count = Mathf.Min(eyeCount, maxConcurrentEyes);
            var random = placementSeed != 0 ? new System.Random(placementSeed) : new System.Random(Random.Range(int.MinValue, int.MaxValue));
            var positions = BossEyePlacement.Pick(mapBounds != null, mapBounds != null ? mapBounds.PlayableArea : default,
                playerPosition, bossPosition, count, minRadius, maxRadius, minSpacing, bossClearance, edgeMargin, random);
            for (int i = 0; i < positions.Count && eyes.Count < maxConcurrentEyes; i++)
            {
                eyes.Add(new Eye { Body = BossWatcherEye.Create(positions[i], eyeScale, host.gameObject.scene) });
            }
        }

        private void ClearEyes()
        {
            for (int i = 0; i < eyes.Count; i++)
            {
                RemoveTelegraph(eyes[i]);
                if (eyes[i].Body != null)
                {
                    eyes[i].Body.gameObject.SetActive(false);
                    Destroy(eyes[i].Body.gameObject);
                }
            }

            eyes.Clear();
        }

        private void RemoveTelegraph(Eye eye)
        {
            if (eye.Telegraph != null && host != null)
            {
                host.RemoveExtraTelegraph(eye.Telegraph);
            }

            eye.Telegraph = null;
        }

        private void ShowTelegraph(Eye eye)
        {
            RemoveTelegraph(eye);
            if (eye.Body == null)
            {
                return;
            }

            var scale = BossTelegraphScale.Area(telegraphRadius);
            if (scale == Vector2.zero)
            {
                return;
            }

            eye.Telegraph = host.CreateExtraTelegraph(eyeTelegraphPrefab, eye.Body.transform.position, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }

        // ── 시퀀스 이벤트 ──────────────────────────────────────

        private void OnChargeStarted(int volleyIndex)
        {
            chargeElapsed = 0f;
            chargeDuration = volleyIndex == 0 ? chargeSeconds : volleyIntervalSeconds;
            for (int i = 0; i < eyes.Count; i++)
            {
                ShowTelegraph(eyes[i]);
                if (eyes[i].Body != null) eyes[i].Body.SetCharge(0f);
            }
        }

        private void OnVolleyFired(int volleyIndex)
        {
            VolleysFired++;
            var target = Target;
            float damage = host.ScaledDamage(damageMultiplier);
            for (int i = 0; i < eyes.Count; i++)
            {
                var eye = eyes[i];
                RemoveTelegraph(eye);
                if (eye.Body == null)
                {
                    continue;
                }

                eye.Body.SetCharge(0f);
                var origin = (Vector2)eye.Body.transform.position;
                var aim = target != null ? (Vector2)target.position - origin : Vector2.right;
                if (aim.sqrMagnitude < 0.0001f)
                {
                    aim = Vector2.right;
                }

                // 실제 공격은 날아가는 탄이다. 즉시 닿는 광선 대신 발사구만 짧게 빛낸다.
                SoulShift.Player.BossAttackVfx.WatcherMuzzleAt(origin, eye.Body.gameObject);
                if (launcher != null && launcher.Fire(origin, aim.normalized, shotSpeed, shotLifetime, shotHitRadius, damage, host.transform))
                {
                    ShotsFired++;
                }
            }

            chargeDuration = 0f;
        }

        private void OnCompleted()
        {
            ClearEyes();
            host.EndPattern();
        }

        private void ResolveMapBounds()
        {
            if (mapBounds != null || mapBoundsSearched)
            {
                return;
            }

            mapBoundsSearched = true;
            mapBounds = FindFirstObjectByType<MapBounds>();
        }
    }
}
