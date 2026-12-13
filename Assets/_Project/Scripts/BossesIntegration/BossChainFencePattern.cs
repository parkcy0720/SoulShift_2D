using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 철쇄 집행관 패턴 — 창살 가두기(#353, 제안, 팀 합의 대기). 플레이어 주위에 사슬 울타리(링)를 세워 일정 시간 이동 범위를 제한한다.
    /// 흐름: 예고(스케줄러 예고 단계, 링 모양 Telegraph_Area, 위치 고정) → 실행 시작에 울타리 생성(플레이어가 링 안에 있을 때만)
    /// → 지속 시간 동안 유지 → 종료/취소 때 즉시 제거. 플레이어가 예고 밖으로 피했으면 울타리 없이 바로 끝난다(빗나감).
    /// 울타리는 Obstacle 레이어 충돌체라 육체만 막고 영혼은 통과한다(플레이어 코드 무수정). 피해는 주지 않는다(TakeDamage 호출 없음).
    /// 위치·조각 계산은 BossFenceLayout(순수 C#)이 맡는다. 정지·사망·새 런·게임 오버·등장 연출은 컨트롤러 공통 게이트와 Cancel이 처리한다.
    /// 수치는 모두 임시값(TBD)이다. BossPatternController와 같은 GameObject에 붙이고 patternOrder에 ChainFence를 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossChainFencePattern : MonoBehaviour, IBossPatternModule
    {
        private const float DefaultPlayerRadius = 0.4f;

        [Header("창살 가두기 (임시값, TBD, #353)")]
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 이 동안 링 예고가 떠 있고 울타리는 아직 없다.")] private float telegraphSeconds = 1f;
        [SerializeField, Min(0.5f), Tooltip("울타리가 유지되는 시간(초). 스케줄러 실행 시간으로 쓴다.")] private float fenceSeconds = 4f;
        [SerializeField, Min(1f), Tooltip("울타리 링의 반지름(월드 유닛). 예고 반지름과 같다.")] private float radius = 3.5f;
        [SerializeField, Min(0.1f), Tooltip("울타리 두께(월드 유닛).")] private float thickness = 0.5f;
        [SerializeField, Range(BossFenceLayout.MinSegments, BossFenceLayout.MaxSegments), Tooltip("링을 이루는 조각 수.")] private int segmentCount = 16;
        [SerializeField, Tooltip("링 예고 프리팹(Telegraph_Area). 비우면 예고 없이 실행한다.")] private GameObject telegraphPrefab;

        private readonly List<BossFenceSegment> segments = new List<BossFenceSegment>(BossFenceLayout.MaxSegments);
        [SerializeField, Min(0.1f), Tooltip("2026-11-22 사용자 승인 시험값: 가두기 내부 공간 반경 배율. 기존 프리팹 수치에 곱하며 예고·판정·표현에 함께 적용한다.")] private float artRangeScale = 1.5f;
        private float EffectiveRadius => radius * Mathf.Max(.1f, artRangeScale);

        private BossPatternController host;
        private EnemyLifecycle2D lifecycle;
        private BossChainFence fence;
        private Vector2 center;
        private bool aimed;

        public BossPatternKind Kind => BossPatternKind.ChainFence;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, telegraphSeconds, fenceSeconds);

        /// <summary>울타리가 지금 서 있는가(테스트·표시용).</summary>
        public bool IsFenceActive => fence != null;

        /// <summary>울타리 링 중심(예고 시작 때 정해 실행 중 고정).</summary>
        public Vector2 FenceCenter => center;

        public float Radius => EffectiveRadius;
        public float Thickness => thickness;

        /// <summary>이번 패턴에서 울타리를 세운 횟수(0 = 빗나감, 1 = 가둠). 테스트·표시용.</summary>
        public int FencesBuilt { get; private set; }

        public void Bind(BossPatternController owner)
        {
            host = owner;
            lifecycle = GetComponent<EnemyLifecycle2D>();
            ResetState();
        }

        public void BeginTelegraph()
        {
            Aim();
        }

        public void BeginActive()
        {
            // 예고 시간이 0이면 BeginTelegraph 없이 오므로 여기서 중심을 정한다.
            if (!aimed)
            {
                Aim();
            }

            FencesBuilt = 0;
            DisposeFence();
            var target = Target();
            if (target == null || !BossFenceLayout.Contains(center, EffectiveRadius, thickness, target.position, TargetRadius(target)))
            {
                // 플레이어가 링 밖으로 피했거나 대상이 없다: 울타리 없이 끝(끼임 방지·빗나감).
                host.EndPattern();
                return;
            }

            ResolveArea(out bool hasArea, out Rect area);
            BossFenceLayout.Build(center, EffectiveRadius, thickness, segmentCount, hasArea, area, segments);
            fence = BossChainFence.Create(host.gameObject.scene, center, EffectiveRadius, thickness, segments);
            FencesBuilt = 1;
        }

        public void Tick(float deltaTime)
        {
        }

        public void FixedTick()
        {
        }

        public void Finished()
        {
            ResetState();
        }

        public void Cancel()
        {
            ResetState();
        }

        private void OnDisable()
        {
            DisposeFence();
        }

        private void OnDestroy()
        {
            DisposeFence();
        }

        private void ResetState()
        {
            DisposeFence();
            aimed = false;
        }

        private void DisposeFence()
        {
            if (fence == null)
            {
                return;
            }

            BossChainFence.Dispose(fence);
            fence = null;
        }

        private void Aim()
        {
            aimed = true;
            var target = Target();
            var desired = target != null ? (Vector2)target.position : (Vector2)transform.position;
            ResolveArea(out bool hasArea, out Rect area);
            center = BossFenceLayout.ResolveCenter(desired, EffectiveRadius, thickness, hasArea, area, target != null ? TargetRadius(target) : DefaultPlayerRadius);
            ShowTelegraph();
        }

        private void ShowTelegraph()
        {
            var scale = BossTelegraphScale.Area(EffectiveRadius);
            if (scale == Vector2.zero || telegraphPrefab == null)
            {
                host.ClearTelegraph();
                return;
            }

            host.CreateTelegraph(telegraphPrefab, center, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }

        private Transform Target()
        {
            var brain = lifecycle != null ? lifecycle.Brain : null;
            return brain != null ? brain.Target : null;
        }

        private static float TargetRadius(Transform target)
        {
            var collider = target.GetComponent<Collider2D>();
            if (collider == null)
            {
                return DefaultPlayerRadius;
            }

            var extents = collider.bounds.extents;
            return Mathf.Max(extents.x, extents.y);
        }

        private static void ResolveArea(out bool hasArea, out Rect area)
        {
            var bounds = FindFirstObjectByType<MapBounds>();
            hasArea = bounds != null;
            area = hasArea ? bounds.PlayableArea : default;
        }
    }
}
