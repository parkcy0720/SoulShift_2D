using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 사냥꾼 패턴 — 분신 소환(#361, 제안, 팀 합의 대기). 약한 분신 2기가 보스 양옆에 나타나 예고 뒤 플레이어 쪽으로 짧게 돌진한다.
    /// 분신은 보스와 별도 GameObject(BossShadowClone)이며 적 시스템에 등록되지 않는다 → 처치 수·드롭·시체를 만들지 않고 빙의할 수 없다.
    /// 흐름: 예고(분신 등장 + 분신마다 돌진 선, 스케줄러 예고 단계) → 돌진(분신마다 피해 최대 1회) → 돌진이 끝나면 분신 제거 → 끝.
    /// 돌진 방향은 예고가 시작될 때의 플레이어 위치로 고정한다. 단계는 BossShadowCloneSequence, 배치·방향은 BossShadowClonePlacement(순수 C#).
    /// 정지·사망·새 런·게임 오버·비활성에서는 컨트롤러가 Cancel을 불러 분신·예고를 지운다. 수치는 모두 임시값(TBD)이다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 ShadowClone을 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossShadowClonePattern : MonoBehaviour, IBossPatternModule
    {
        private const float ActiveGuardSeconds = 0.5f;
        [SerializeField, Min(1f), Tooltip("사용자 승인 분신 돌진 사거리 보정. 예고 길이에도 함께 적용.")] private float artRangeScale = 1.25f;

        [Header("분신 소환 (임시값, TBD, #361)")]
        [SerializeField, Range(1, 6), Tooltip("소환하는 분신 수. 이슈 기준 2기.")] private int cloneCount = 2;
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 분신이 나타나 돌진 선을 보이는 시간(스케줄러 예고 단계).")] private float telegraphSeconds = 0.8f;
        [SerializeField, Min(0.05f), Tooltip("돌진 시간(초). 짧게 돌진하고 끝나면 분신이 사라진다. 속도 × 시간이 최대 거리다.")] private float dashSeconds = 0.6f;
        [SerializeField, Min(0.01f), Tooltip("EnemyDefinition.MoveSpeed에 곱하는 분신 돌진 속도 배율")] private float speedMultiplier = 3f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 분신 피해 배율(분신 하나에 최대 1회). 약한 분신이라 보스 돌진(1.5)보다 낮다.")] private float damageMultiplier = 0.5f;
        [SerializeField, Min(0.01f), Tooltip("분신 체력(플레이어 공격으로 처치 가능). 처치해도 처치 수·드롭·시체는 없다.")] private float cloneHealth = 20f;
        [SerializeField, Min(0.1f), Tooltip("보스에서 분신까지 거리(유닛)")] private float spawnDistance = 2.5f;
        [SerializeField, Range(10f, 170f), Tooltip("보스가 플레이어를 보는 방향에서 양옆으로 벌어지는 각도(도). 90 = 정확히 양옆.")] private float sideAngleDegrees = 90f;
        [SerializeField, Min(0.1f), Tooltip("분신 충돌체 반지름(유닛). 돌진 예고 폭 = 지름.")] private float cloneRadius = 0.5f;
        [SerializeField, Tooltip("분신 몸 색(보스 스프라이트에 곱한다). 어두운 반투명.")] private Color cloneTint = new Color(0.35f, 0.4f, 0.7f, 0.75f);
        [SerializeField, Tooltip("돌진 예고 프리팹. 비우면 컨트롤러의 돌진 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 실행한다.")] private GameObject telegraphPrefab;

        private readonly List<BossShadowClone> clones = new List<BossShadowClone>();
        private BossPatternController host;
        private BossShadowCloneSequence sequence;
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private bool summoned;

        public BossPatternKind Kind => BossPatternKind.ShadowClone;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, telegraphSeconds, dashSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossShadowCloneStep Step => sequence != null ? sequence.Step : BossShadowCloneStep.Idle;

        /// <summary>지금 살아 있는 분신 수(테스트·표시용).</summary>
        public int LiveCloneCount
        {
            get
            {
                clones.RemoveAll(c => c == null || !c.IsAlive);
                return clones.Count;
            }
        }

        /// <summary>이번 패턴에서 소환한 분신 수(테스트·표시용). 다음 패턴 예고에서 0으로 돌아간다.</summary>
        public int SummonedCount { get; private set; }

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.Completed -= OnCompleted;
            }

            sequence = new BossShadowCloneSequence(dashSeconds);
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            Summon();
        }

        public void BeginActive()
        {
            // 예고 시간이 0이면 BeginTelegraph 없이 오므로 여기서 소환한다.
            if (!summoned)
            {
                Summon();
            }

            sequence.Begin();
            foreach (var clone in clones) if (clone != null) SoulShift.Player.BossHunterDashTrailFx.Begin(clone.gameObject);
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
        }

        public void FixedTick()
        {
            if (sequence.Step != BossShadowCloneStep.Dash)
            {
                return;
            }

            ResolveMapBounds();
            float dt = Time.fixedDeltaTime;
            float speed = host.MoveSpeed * speedMultiplier * artRangeScale;
            bool anyMoving = false;
            for (int i = 0; i < clones.Count; i++)
            {
                var clone = clones[i];
                if (clone == null || !clone.IsAlive)
                {
                    continue;
                }

                if (!clone.Blocked)
                {
                    var position = (Vector2)clone.transform.position;
                    bool inside = mapBounds == null || BossChargeStepMath.IsStepInside(mapBounds.PlayableArea, position, clone.Direction,
                        host.MoveSpeed, speedMultiplier * artRangeScale, dt, false, Vector2.zero, Vector2.zero);
                    if (inside)
                    {
                        clone.transform.position = position + clone.Direction * (speed * dt);
                    }
                    else
                    {
                        clone.Blocked = true;
                    }
                }

                // 닿은 순간 이 분신의 피해는 끝난다(영혼·무적으로 무시돼도 다시 시도하지 않는다).
                clone.TryDamagePlayerOnContact(host.ScaledDamage(damageMultiplier), host.gameObject);
                anyMoving |= !clone.Blocked;
            }

            // 분신이 전부 처치되거나 경계에 막혔으면 시간이 남아도 돌진을 끝낸다.
            if (!anyMoving)
            {
                sequence.EndDash();
            }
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

            RemoveClones();
            summoned = false;
        }

        private void RemoveClones()
        {
            for (int i = 0; i < clones.Count; i++)
            {
                if (clones[i] != null)
                {
                    clones[i].Remove();
                }
            }

            clones.Clear();
        }

        private void OnCompleted()
        {
            // 돌진이 끝나면 분신을 즉시 제거하고 패턴을 끝낸다.
            RemoveClones();
            host.EndPattern();
        }

        private void Summon()
        {
            RemoveClones();
            summoned = true;
            SummonedCount = 0;

            var bossPosition = (Vector2)host.transform.position;
            var forward = host.DirectionToTarget();
            var target = TargetPosition(bossPosition + forward);
            var positions = BossShadowClonePlacement.Positions(bossPosition, forward, cloneCount, spawnDistance, sideAngleDegrees);
            var sprite = host.GetComponentInChildren<SpriteRenderer>();
            float length = host.MoveSpeed * speedMultiplier * artRangeScale * dashSeconds;
            var prefab = telegraphPrefab != null ? telegraphPrefab : host.ChargeTelegraphPrefab;
            ResolveMapBounds();

            for (int i = 0; i < positions.Length; i++)
            {
                var position = positions[i];
                if (mapBounds != null)
                {
                    position = mapBounds.ClampToPlayable(position, cloneRadius);
                }

                var direction = BossShadowClonePlacement.DashDirection(position, target, forward);
                var clone = CreateClone(i, position, direction, sprite);
                SoulShift.Player.BossAttackVfx.CloneSpawnAt(position, clone.gameObject); // 분신이 생기는 좌표
                clones.Add(clone);
                SummonedCount++;
                ShowTelegraph(prefab, position, direction, length);
            }
        }

        private BossShadowClone CreateClone(int index, Vector2 position, Vector2 direction, SpriteRenderer source)
        {
            var go = new GameObject("BossShadowClone_" + index);
            go.layer = host.gameObject.layer;
            go.transform.position = position;
            if (source != null)
            {
                go.transform.localScale = source.transform.lossyScale;
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = source.sprite;
                renderer.flipX = source.flipX;
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder;
                // 본체보다 청보라색이지만 배경에 묻히지 않도록 승인된 표시 배율만 보정한다.
                renderer.color = new Color(Mathf.Min(1f, source.color.r * cloneTint.r * 2.2f), Mathf.Min(1f, source.color.g * cloneTint.g * 2.2f), Mathf.Min(1f, source.color.b * cloneTint.b * 1.4f), cloneTint.a);
            }

            if (host.gameObject.scene.IsValid() && go.scene != host.gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, host.gameObject.scene);
            }

            var clone = go.AddComponent<BossShadowClone>();
            clone.Initialize(cloneHealth, cloneRadius / Mathf.Max(0.01f, Mathf.Max(go.transform.lossyScale.x, go.transform.lossyScale.y)), direction);
            return clone;
        }

        /// <summary>분신마다 돌진 예고(추가 예고 API). 컨트롤러가 실행 시작·종료·사망·새 런·게임 오버·비활성에서 지운다.</summary>
        private void ShowTelegraph(GameObject prefab, Vector2 position, Vector2 direction, float length)
        {
            var scale = BossTelegraphScale.Charge(cloneRadius * 2f, length);
            if (scale == Vector2.zero)
            {
                return;
            }

            var center = position + direction * (length * 0.5f);
            var rotation = Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(direction));
            host.CreateExtraTelegraph(prefab, center, rotation, new Vector3(scale.x, scale.y, 1f));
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
