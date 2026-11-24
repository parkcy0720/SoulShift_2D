using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Player;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 철쇄 집행관 패턴 — 철쇄 진군(제안, 팀 합의 대기). 보스는 제자리에서 사슬을 내리치고, 플레이어 쪽 일직선 경로에
    /// 원형 충격이 보스에서 가까운 곳부터 차례로 이어서 터진다. 예고(스케줄러 예고 단계)에는 경로 전체(띠)가 보이고(개별 원은 선택 기능, 기본 꺼짐),
    /// 방향은 예고 시작 때 한 번 고정한다(예고 중 따라가지 않는다). 실행이 시작되면 충격이 간격을 두고 하나씩 터진다.
    /// 충격 하나는 한 번만 판정한다: 그 순간 원 안에 있는 육체에게 피해 한 번, 기절은 없다. 영혼·무적이면 TakeDamage가 걸러 피해가 없다.
    /// 충격 중심이 PlayableArea(MapBounds)를 벗어나는 지점부터는 잘라 낸다(맵 밖 충격 없음). 경로 길이도 maxPathLength를 넘지 않는다.
    /// 단계·기하 계산은 BossChainMarchSequence·BossChainMarchMath(순수 C#)가 맡는다. 만든 객체(충격 표시)는 Cancel·Finished에서 지운다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 ChainMarch를 넣으면 쓰인다. 수치는 모두 임시값(TBD)이다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossChainMarchPattern : MonoBehaviour, IBossPatternModule
    {
        // 모듈이 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다. 스케줄러 실행 시간은 프레임 오차로 후딜이 잘리지 않게 여유를 둔다.
        private const float ActiveGuardSeconds = 0.5f;

        [Header("철쇄 진군 (임시값, TBD)")]
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 이 동안 경로 전체가 보이고 방향은 시작 때 고정된다.")] private float telegraphSeconds = 0.9f;
        [SerializeField, Min(1), Tooltip("연속으로 터지는 충격 개수")] private int impactCount = 5;
        [SerializeField, Min(0.1f), Tooltip("충격 하나의 반지름(유닛). 예고 원 = 판정 원.")] private float impactRadius = 1f;
        [SerializeField, Min(0.05f), Tooltip("충격 사이 간격(초)")] private float intervalSeconds = 0.25f;
        [SerializeField, Min(0f), Tooltip("보스에서 첫 충격까지의 거리(유닛)")] private float firstDistance = 1.5f;
        [SerializeField, Min(0.5f), Tooltip("경로 길이 상한(유닛, 보스 기준 거리). 맵 경계에서 더 잘릴 수 있다.")] private float maxPathLength = 8f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 피해 배율(충격 하나당 한 번)")] private float damageMultiplier = 0.8f;
        [SerializeField, Min(0.01f), Tooltip("마지막 충격 뒤 보스가 멈춰 있는 시간(초)")] private float recoverySeconds = 0.5f;
        [SerializeField, Min(0f), Tooltip("충격이 터진 자리를 보여 주는 시간(초). 0이면 표시하지 않는다.")] private float impactFlashSeconds = 0.2f;
        [SerializeField, Tooltip("원형 예고 프리팹. 비우면 컨트롤러의 원형 예고 프리팹을 쓴다. 둘 다 비면 원 표시 없이 실행한다.")] private GameObject telegraphPrefab;
        [SerializeField, Tooltip("경로 띠 예고 프리팹. 비우면 컨트롤러의 돌진 예고 프리팹을 쓴다. 둘 다 비면 띠 없이 실행한다.")] private GameObject pathTelegraphPrefab;

        [SerializeField, Min(0.1f), Tooltip("2026-11-22 사용자 승인 시험값: 진군 충격의 판정·연출 반경 배율. 기존 프리팹 수치에 곱하며 예고·판정·표현에 함께 적용한다.")] private float artRangeScale = 1.5f;
        private float EffectiveImpactRadius => impactRadius * Mathf.Max(.1f, artRangeScale);

        [SerializeField, Tooltip("충격별 원형 예고·잔광 표시. 사용자 요청으로 끄며 전체 진행 경로 예고는 유지한다.")] private bool showImpactCircles = false;
        private BossPatternController host;
        private BossChainMarchSequence sequence;
        private readonly List<Vector2> centers = new List<Vector2>();
        private readonly List<GameObject> markers = new List<GameObject>();
        private readonly List<Flash> flashes = new List<Flash>();
        private Vector2 direction = Vector2.right;
        private bool aimed;

        private struct Flash
        {
            public GameObject Object;
            public float Remaining;
        }

        public BossPatternKind Kind => BossPatternKind.ChainMarch;

        public BossPatternTiming Timing =>
            new BossPatternTiming(Kind, telegraphSeconds, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossMarchStep Step => sequence != null ? sequence.Step : BossMarchStep.Idle;

        /// <summary>이번 패턴에서 터진 충격 수(테스트·표시용).</summary>
        public int ImpactsFired => FiredOrder.Count;

        /// <summary>이번 패턴에서 플레이어에게 피해가 들어간 횟수(테스트·표시용). 충격 하나에 최대 1이다.</summary>
        public int HitCount { get; private set; }

        /// <summary>충격 순서대로 터진 충격 중심(테스트·표시용). 예고 시작 때 정해져 실행 중 바뀌지 않는다.</summary>
        public IReadOnlyList<Vector2> Centers => centers;

        /// <summary>충격 순서대로 터진 번호(테스트·표시용).</summary>
        public List<int> FiredOrder { get; } = new List<int>();

        /// <summary>예고 시작 때 고정한 진행 방향(정규화, 테스트·표시용).</summary>
        public Vector2 Direction => direction;

        public float ImpactRadius => EffectiveImpactRadius;

        private BossChainMarchSequence NewSequence() => new BossChainMarchSequence(impactCount, intervalSeconds, recoverySeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.Impact -= OnImpact;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.Impact += OnImpact;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            Aim();
        }

        public void BeginActive()
        {
            // 예고 시간이 0이면 BeginTelegraph 없이 오므로 여기서 방향을 정한다.
            if (!aimed)
            {
                Aim();
            }

            HitCount = 0;
            FiredOrder.Clear();
            host.Body.linearVelocity = Vector2.zero;
            // 예고 표시는 실행과 함께 지워지므로 아직 터지지 않은 충격 자리는 여기서 다시 만든다.
            ShowPendingMarkers();
            // 충격 0번은 Begin 안에서 바로 터진다. 위에서 만든 표시를 먼저 지우도록 표시 뒤에 시작한다.
            sequence.Begin();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
            TickFlashes(deltaTime);
        }

        public void FixedTick()
        {
            // 사슬을 내리치는 동안 보스는 제자리에 있는다(추적은 패턴이 끝난 뒤 다시 켜진다).
            host.Body.linearVelocity = Vector2.zero;
        }

        public void Finished()
        {
            // 끝난 뒤에도 이번 패턴의 충격 기록(Centers·FiredOrder·HitCount)은 남겨 시험·표시가 읽는다. 다음 예고·실행 시작 때 지운다.
            if (sequence != null)
            {
                sequence.Cancel();
            }

            ClearMarkers();
            ClearFlashes();
            aimed = false;
        }

        public void Cancel()
        {
            ResetState();
        }

        private void ResetState()
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            ClearMarkers();
            ClearFlashes();
            centers.Clear();
            FiredOrder.Clear();
            aimed = false;
        }

        private void Aim()
        {
            aimed = true;
            host.Body.linearVelocity = Vector2.zero;
            var origin = (Vector2)host.transform.position;
            var player = host.TargetPlayer;
            // 대상이 없으면 +X로 헛 타격한다. 방향·충격 자리는 예고 시작 시점에 고정한다.
            var toTarget = player != null ? (Vector2)player.transform.position - origin : Vector2.zero;
            direction = BossChainMarchMath.Direction(toTarget);

            var bounds = FindFirstObjectByType<MapBounds>();
            bool hasArea = bounds != null;
            float spacing = BossChainMarchMath.Spacing(impactCount, firstDistance, maxPathLength);
            centers.Clear();
            centers.AddRange(BossChainMarchMath.ImpactCenters(origin, direction, impactCount, firstDistance, spacing,
                maxPathLength, hasArea, hasArea ? bounds.PlayableArea : default));
            ShowTelegraph(origin);
        }

        private void OnImpact(int index)
        {
            // 예고 시작 때 자른 경로보다 많은 충격은 터지지 않는다(맵 밖 충격 없음). 번호만 소비한다.
            if (index >= centers.Count)
            {
                return;
            }

            FiredOrder.Add(index);
            RemoveMarker(index);
            ShowFlash(centers[index]);
            SoulShift.Player.BossAttackVfx.MarchStepAt(centers[index], host.gameObject, EffectiveImpactRadius); // 각 충격 위치

            var player = host.TargetPlayer;
            if (player == null || !BossChainMarchMath.IsInside(centers[index], EffectiveImpactRadius, player.transform.position))
            {
                return;
            }

            // 충격마다 판정은 이 한 번뿐이다(같은 충격에서 두 번 맞지 않는다). 기절은 주지 않는다.
            GameObject attacker = host.gameObject;
            if (player.TakeDamage(host.ScaledDamage(damageMultiplier), attacker))
            {
                HitCount++;
                SoulEnemySfx.PatternHit(BossPatternKind.ChainMarch);
            }
        }

        private void OnCompleted()
        {
            host.EndPattern();
        }

        /// <summary>예고: 경로 전체 띠 + 선택한 경우 충격별 원. 띠 폭은 실제 충격 지름과 같다.</summary>
        private void ShowTelegraph(Vector2 origin)
        {
            ClearMarkers();
            if (centers.Count == 0)
            {
                host.ClearTelegraph();
                return;
            }

            var pathPrefab = pathTelegraphPrefab != null ? pathTelegraphPrefab : host.ChargeTelegraphPrefab;
            float length = Vector2.Distance(origin, centers[centers.Count - 1]) + EffectiveImpactRadius;
            var pathScale = BossTelegraphScale.Charge(EffectiveImpactRadius * 2f, length);
            if (pathPrefab == null || pathScale == Vector2.zero)
            {
                host.ClearTelegraph();
            }
            else
            {
                // 띠는 보스 중심에서 마지막 충격 끝까지. 기존 돌진 예고처럼 구간 가운데에 놓고 프리팹 +Y를 진행 방향으로 돌린다.
                var rotation = Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(direction));
                host.CreateTelegraph(pathPrefab, origin + direction * (length * 0.5f), rotation, new Vector3(pathScale.x, pathScale.y, 1f));
            }

            ShowPendingMarkers();
        }

        private void ShowPendingMarkers()
        {
            ClearMarkers();
            if (!showImpactCircles) return;
            var prefab = ResolvePrefab();
            var scale = BossTelegraphScale.Area(EffectiveImpactRadius);
            for (int i = 0; i < centers.Count; i++)
            {
                markers.Add(scale == Vector2.zero
                    ? null
                    : host.CreateExtraTelegraph(prefab, centers[i], Quaternion.identity, new Vector3(scale.x, scale.y, 1f)));
            }
        }

        private void RemoveMarker(int index)
        {
            if (index < 0 || index >= markers.Count)
            {
                return;
            }

            if (markers[index] != null)
            {
                host.RemoveExtraTelegraph(markers[index]);
            }

            markers[index] = null;
        }

        private void ClearMarkers()
        {
            if (host != null)
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    if (markers[i] != null)
                    {
                        host.RemoveExtraTelegraph(markers[i]);
                    }
                }
            }

            markers.Clear();
        }

        /// <summary>충격이 터진 순간 그 자리를 잠깐 보여 준다. 컨트롤러가 추적하므로 놓쳐도 종료·사망·새 런에서 지워진다.</summary>
        private void ShowFlash(Vector2 center)
        {
            if (!showImpactCircles) return;
            var scale = BossTelegraphScale.Area(EffectiveImpactRadius);
            if (impactFlashSeconds <= 0f || scale == Vector2.zero)
            {
                return;
            }

            var created = host.CreateExtraTelegraph(ResolvePrefab(), center, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
            if (created != null)
            {
                flashes.Add(new Flash { Object = created, Remaining = impactFlashSeconds });
            }
        }

        private void TickFlashes(float deltaTime)
        {
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var flash = flashes[i];
                flash.Remaining -= deltaTime;
                if (flash.Remaining <= 0f)
                {
                    host.RemoveExtraTelegraph(flash.Object);
                    flashes.RemoveAt(i);
                }
                else
                {
                    flashes[i] = flash;
                }
            }
        }

        private void ClearFlashes()
        {
            if (host != null)
            {
                for (int i = 0; i < flashes.Count; i++)
                {
                    host.RemoveExtraTelegraph(flashes[i].Object);
                }
            }

            flashes.Clear();
        }

        private GameObject ResolvePrefab() => telegraphPrefab != null ? telegraphPrefab : host.AreaTelegraphPrefab;
    }
}
