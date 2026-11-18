using System.Collections.Generic;
using System.Linq;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 사냥꾼 패턴 — 영혼 폭탄(제안, 팀 합의 대기). 보스가 영혼 구체 여럿을 소환하고, 구체는 느리게 플레이어를 따라간다.
    /// 제한 시간 안에 구체를 공격으로 부수면 폭발 없이 사라지고(보상·처치 수 없음), 못 부수면 마지막 1초에 제자리에 멈춰 원형 예고를 보인 뒤 폭발한다.
    /// 흐름: 소환(스케줄러 예고 단계, 구체 등장·정지) → 추격(구체 이동) → 폭발 예고(링, 구체 정지) → 폭발(구체당 1회) → 끝.
    /// 구체는 보스와 별도 GameObject(BossSoulOrb)이며 적 시스템에 등록되지 않는다 → 처치 수·드롭·시체를 만들지 않고 빙의할 수 없다.
    /// 시간 흐름은 BossSoulBombSequence, 배치·추격·체력 계산은 BossSoulBombMath(순수 C#). 영혼 상태 플레이어는 TakeDamage에서 면역이다.
    /// 정지·사망·새 런·게임 오버·비활성에서는 컨트롤러가 Cancel을 불러 구체·예고를 지운다. 수치는 모두 임시값(TBD)이다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 SoulBomb을 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossSoulBombPattern : MonoBehaviour, IBossPatternModule
    {
        private const float ActiveGuardSeconds = 0.5f;

        [Header("영혼 폭탄 (임시값, TBD)")]
        [SerializeField, Range(1, 6), Tooltip("소환하는 구체 수. 보스 체력 구간으로 늘거나 줄지 않는다.")] private int orbCount = 3;
        [SerializeField, Min(0f), Tooltip("소환 연출 시간(초). 구체가 나타나 가만히 있는 시간(스케줄러 예고 단계).")] private float summonSeconds = 0.8f;
        [SerializeField, Min(0.1f), Tooltip("구체가 폭발하기까지 총 시간(초). 이 안에 부수지 못하면 폭발한다.")] private float fuseSeconds = 5f;
        [SerializeField, Min(0.05f), Tooltip("폭발 예고 링이 보이는 시간(초). fuse의 마지막 구간이며 이때 구체는 제자리에 멈춘다.")] private float warningSeconds = 1f;
        [SerializeField, Min(0.1f), Tooltip("폭발 반지름(유닛). 예고 링 반지름과 같다(판정 = 예고).")] private float blastRadius = 2f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 폭발 피해 배율(구체당 1회)")] private float damageMultiplier = 1.2f;
        [SerializeField, Min(0.1f), Tooltip("구체 체력 = 플레이어 육체 기본 공격 피해 × 이 타수. 육체가 없으면 Body_Warrior 기준 공격력(12)을 쓴다.")] private float hitsToDestroy = 2.5f;
        [SerializeField, Min(0.01f), Tooltip("플레이어 육체 이동 속도에 곱하는 구체 이동 속도 배율")] private float speedRatioToPlayer = 0.5f;
        [SerializeField, Min(0.01f), Tooltip("플레이어 육체가 없을 때(영혼 상태 등) 기준으로 쓰는 플레이어 이동 속도")] private float fallbackPlayerSpeed = 5f;
        [SerializeField, Min(0.01f), Tooltip("육체가 없을 때 체력 계산에 쓰는 플레이어 기본 공격 피해(Body_Warrior 12)")] private float fallbackPlayerAttackDamage = 12f;
        [SerializeField, Min(0.5f), Tooltip("소환 위치 최소 반지름(보스 기준, 유닛)")] private float spawnMinRadius = 3f;
        [SerializeField, Min(0.5f), Tooltip("소환 위치 최대 반지름(보스 기준, 유닛)")] private float spawnMaxRadius = 4f;
        [SerializeField, Min(0.1f), Tooltip("구체 충돌체 반지름(유닛). 플레이어 자동 공격이 맞히는 크기.")] private float orbRadius = 0.5f;
        [SerializeField, Min(0f), Tooltip("플레이어와 이 거리 안에서는 구체가 더 다가가지 않는다(떨림 방지)")] private float stopDistance = 0.3f;
        [SerializeField, Tooltip("구체 색(자리표시 도형). 아트는 별도 이슈.")] private Color orbColor = new Color(0.55f, 0.85f, 1f, 0.9f);
        [SerializeField, Tooltip("폭발 예고 프리팹. 비우면 컨트롤러의 원형 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 실행한다.")] private GameObject telegraphPrefab;

        private readonly List<BossSoulOrb> orbs = new List<BossSoulOrb>();
        private readonly List<BossSoulBombBlastFx> blasts = new List<BossSoulBombBlastFx>();
        // RemoveBlasts(취소·게임 오버 정리)가 불릴 때마다 오른다. OnExploded가 정리 여부를 알아채는 데 쓴다.
        private int blastCleanupVersion;
        private BossPatternController host;
        private BossSoulBombSequence sequence;
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private bool summoned;

        public BossPatternKind Kind => BossPatternKind.SoulBomb;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, summonSeconds, fuseSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossSoulBombStep Step => sequence != null ? sequence.Step : BossSoulBombStep.Idle;

        /// <summary>지금 살아 있는 구체 수(테스트·표시용). 목록을 바꾸지 않는다(파괴된 구체의 예고 링 정리는 Tick이 맡는다).</summary>
        public int LiveOrbCount => orbs.Count(o => o != null && o.IsAlive);

        /// <summary>이번 패턴에서 소환한 구체 수(테스트·표시용). 다음 패턴 소환에서 다시 센다.</summary>
        public int SummonedCount { get; private set; }

        /// <summary>이번 패턴에서 폭발한 구체 수(테스트·표시용).</summary>
        public int ExplodedCount { get; private set; }

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.WarningStarted -= OnWarningStarted;
                sequence.Exploded -= OnExploded;
                sequence.Completed -= OnCompleted;
            }

            sequence = new BossSoulBombSequence(fuseSeconds, warningSeconds);
            sequence.WarningStarted += OnWarningStarted;
            sequence.Exploded += OnExploded;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            Summon();
        }

        public void BeginActive()
        {
            // 소환 시간이 0이면 BeginTelegraph 없이 오므로 여기서 소환한다.
            if (!summoned)
            {
                Summon();
            }

            sequence.Begin();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
            if (sequence.Step == BossSoulBombStep.Chase || sequence.Step == BossSoulBombStep.Warning)
            {
                PruneDestroyedOrbs();
                // 구체가 전부 파괴되면 시간이 남아도 폭발 없이 끝낸다.
                if (orbs.Count == 0)
                {
                    sequence.EndEarly();
                }
            }
        }

        public void FixedTick()
        {
            if (sequence.Step != BossSoulBombStep.Chase)
            {
                return;
            }

            ResolveMapBounds();
            float speed = PlayerSpeed() * speedRatioToPlayer;
            var target = TargetPosition((Vector2)host.transform.position);
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < orbs.Count; i++)
            {
                var orb = orbs[i];
                if (orb == null || !orb.IsAlive || orb.Armed)
                {
                    continue;
                }

                var next = BossSoulBombMath.ChaseStep(orb.transform.position, target, speed, dt, stopDistance);
                if (mapBounds != null)
                {
                    next = mapBounds.ClampToPlayable(next, orbRadius);
                }

                orb.transform.position = next;
            }
        }

        public void Finished()
        {
            ResetState();
        }

        public void Cancel()
        {
            ResetState();
            RemoveBlasts();
        }

        private void OnDisable()
        {
            RemoveBlasts();
            if (host != null)
            {
                ResetState();
            }
        }

        private void ResetState()
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            RemoveOrbs();
            summoned = false;
        }

        private void RemoveOrbs()
        {
            for (int i = 0; i < orbs.Count; i++)
            {
                if (orbs[i] != null)
                {
                    RemoveTelegraphOf(orbs[i]);
                    orbs[i].Remove();
                }
            }

            orbs.Clear();
        }

        private void RemoveTelegraphOf(BossSoulOrb orb)
        {
            if (orb.Telegraph != null)
            {
                host.RemoveExtraTelegraph(orb.Telegraph);
                orb.Telegraph = null;
            }
        }

        /// <summary>
        /// 파괴된 구체를 목록에서 빼고, 그 구체의 폭발 예고 링도 함께 지운다.
        /// 파괴된 구체는 프레임이 끝나면 Unity null이 되므로 링은 C# 참조(ReferenceEquals)로 찾아 지운다.
        /// </summary>
        private void PruneDestroyedOrbs()
        {
            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                var orb = orbs[i];
                if (!ReferenceEquals(orb, null) && orb != null && orb.IsAlive)
                {
                    continue;
                }

                if (!ReferenceEquals(orb, null))
                {
                    RemoveTelegraphOf(orb);
                }

                orbs.RemoveAt(i);
            }
        }

        private void OnWarningStarted()
        {
            var prefab = telegraphPrefab != null ? telegraphPrefab : host.AreaTelegraphPrefab;
            var scale = BossTelegraphScale.Area(blastRadius);
            for (int i = 0; i < orbs.Count; i++)
            {
                var orb = orbs[i];
                if (orb == null || !orb.IsAlive)
                {
                    continue;
                }

                // 마지막 1초: 제자리에 멈추고 폭발 범위를 보인다.
                orb.Armed = true;
                if (scale != Vector2.zero)
                {
                    orb.Telegraph = host.CreateExtraTelegraph(prefab, orb.transform.position, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
                }
            }
        }

        private void OnExploded()
        {
            ExplodedCount = 0;
            float damage = host.ScaledDamage(damageMultiplier);
            int cleanupVersion = blastCleanupVersion;
            for (int i = 0; i < orbs.Count; i++)
            {
                var orb = orbs[i];
                if (orb != null && orb.TryExplode(blastRadius, damage, host.gameObject))
                {
                    ExplodedCount++;
                    // 치명 피해로 게임 오버·취소가 동기로 정리를 끝냈으면 새 폭발 그림을 만들지 않고 반복도 멈춘다.
                    if (cleanupVersion != blastCleanupVersion)
                    {
                        break;
                    }

                    PlayBlast(orb);
                }
            }
        }

        // 실제로 폭발한 구체의 위치에서 폭발 그림(지름 = 폭발 반지름 x 2, 기본 4유닛)을 한 번 재생한다.
        // 공격으로 파괴된 구체는 TryExplode를 거치지 않으므로 폭발 그림이 나오지 않는다.
        private void PlayBlast(BossSoulOrb orb)
        {
            orb.GetSorting(out int layer, out int order);
            var fx = BossSoulBombBlastFx.Play(orb.transform.position, blastRadius * 2f, layer, order + 1);
            if (fx == null)
            {
                return;
            }

            if (host.gameObject.scene.IsValid() && fx.gameObject.scene != host.gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx.gameObject, host.gameObject.scene);
            }

            blasts.RemoveAll(b => b == null);
            blasts.Add(fx);
        }

        // 폭발 그림은 스스로 끝나므로 패턴이 정상으로 끝날 때(Finished)는 남겨 둔다. 취소·사망·재시작·비활성화에서만 즉시 지운다.
        private void RemoveBlasts()
        {
            blastCleanupVersion++;
            for (int i = 0; i < blasts.Count; i++)
            {
                if (blasts[i] != null)
                {
                    blasts[i].Remove();
                }
            }

            blasts.Clear();
        }

        private void OnCompleted()
        {
            // 폭발했거나 전부 파괴됐다: 남은 구체와 링을 즉시 치우고 패턴을 끝낸다.
            RemoveOrbs();
            host.EndPattern();
        }

        private void Summon()
        {
            RemoveOrbs();
            summoned = true;
            SummonedCount = 0;
            ExplodedCount = 0;

            var bossPosition = (Vector2)host.transform.position;
            var forward = host.DirectionToTarget();
            var positions = BossSoulBombMath.Positions(bossPosition, forward, orbCount, spawnMinRadius, spawnMaxRadius);
            var sprite = host.GetComponentInChildren<SpriteRenderer>();
            float health = BossSoulBombMath.OrbHealth(PlayerAttackDamage(), hitsToDestroy);
            ResolveMapBounds();

            for (int i = 0; i < positions.Length; i++)
            {
                var position = positions[i];
                if (mapBounds != null)
                {
                    position = mapBounds.ClampToPlayable(position, orbRadius);
                }

                orbs.Add(CreateOrb(i, position, health, sprite));
                SummonedCount++;
            }
        }

        private BossSoulOrb CreateOrb(int index, Vector2 position, float health, SpriteRenderer source)
        {
            var go = new GameObject("BossSoulOrb_" + index);
            go.layer = host.gameObject.layer;
            go.transform.position = position;
            if (host.gameObject.scene.IsValid() && go.scene != host.gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, host.gameObject.scene);
            }

            var orb = go.AddComponent<BossSoulOrb>();
            float diameter = orbRadius * 2f;
            int sortingLayer = source != null ? source.sortingLayerID : 0;
            int sortingOrder = source != null ? source.sortingOrder : 0;
            // 구체 그림(#505)이 있으면 그림을, 없으면 예전 자리표시 원을 쓴다. 표시 지름은 어느 쪽이든 diameter(= orbRadius x 2)다.
            if (!orb.ApplyArtVisual(diameter, sortingLayer, sortingOrder))
            {
                orb.ApplyPlaceholderVisual(orbColor, diameter, sortingLayer, sortingOrder);
            }
            // 스프라이트 지름이 1유닛 × scale이므로 충돌체 반지름은 로컬 0.5(= 월드 orbRadius).
            orb.Initialize(health, 0.5f);
            return orb;
        }

        private float PlayerSpeed()
        {
            var player = host.TargetPlayer;
            var body = player != null ? player.CurrentBody : null;
            return body != null ? body.MoveSpeed : fallbackPlayerSpeed;
        }

        private float PlayerAttackDamage()
        {
            var player = host.TargetPlayer;
            var body = player != null ? player.CurrentBody : null;
            return body != null && body.AttackDamage > 0f ? body.AttackDamage : fallbackPlayerAttackDamage;
        }

        private Vector2 TargetPosition(Vector2 fallback)
        {
            var lifecycle = host.GetComponent<EnemyLifecycle2D>();
            var target = lifecycle != null && lifecycle.Brain != null ? lifecycle.Brain.Target : null;
            return target != null ? (Vector2)target.position : fallback;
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
