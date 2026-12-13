using System;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 3종의 생성·사망·클리어를 잇는다. RunClock.BossTimeReached 번호와 BossDefinition.SpawnIndex를 1:1로 맞춰
    /// 인덱스마다 한 번만 생성하고, 이전 보스가 살아 있어도 정시에 다음 보스를 생성한다(FR-B05).
    /// 최종 보스가 죽으면 남은 중간 보스와 상관없이 GameFlow.Clear()를 호출한다(TC-18).
    /// 일반 적 생성(SpawnDirector)과는 독립이라 보스 등장 중에도 일반 적이 계속 나온다(FR-B04).
    /// Core 어셈블리(Assembly-CSharp)의 GameFlow·RunClock을 쓰므로 EnemiesIntegration처럼 Integration 계층에 둔다.
    /// 등장 시각 도달 이후 처치 제한 시간은 없다(DEC-01).
    /// </summary>
    public sealed class BossDirector : MonoBehaviour, IBossDirector
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private RunClock runClock;

        [Tooltip("보스 정의. RunClock 보스 시각 번호와 SpawnIndex가 같은 항목을 생성한다.")]
        [SerializeField] private BossDefinition[] bosses = Array.Empty<BossDefinition>();

        [Tooltip("생성 위치를 맵 이동 가능 범위 안으로 맞출 때 쓴다. 비우면 범위 제한 없이 플레이어 기준으로만 정한다.")]
        [SerializeField] private MapBounds mapBounds;

        [Tooltip("보스가 추적할 대상. 비우면 Player 태그 오브젝트를 찾는다.")]
        [SerializeField] private Transform target;

        [Tooltip("생성한 보스를 모아 둘 부모. 비우면 Scene 최상단에 만든다.")]
        [SerializeField] private Transform bossParent;

        [Tooltip("플레이어에게서 이 거리만큼 떨어진 곳에 생성한다. 화면 밖이 되도록 카메라 반높이보다 크게 둔다(임시값).")]
        [SerializeField, Min(0f)] private float spawnDistance = 10f;

        [Tooltip("위치가 장애물·경계와 겹치는지 볼 반경(임시값). 큰 보스가 끼지 않도록 일반 적보다 넉넉하게 둔다.")]
        [SerializeField, Min(0f)] private float clearanceRadius = 1.5f;

        [Tooltip("생성 위치가 겹치면 안 되는 레이어. 비우면 겹침 검사를 하지 않는다.")]
        [SerializeField] private LayerMask blockingLayers;

        [SerializeField, Min(1)] private int maxPositionAttempts = 16;

        private sealed class BossEntry
        {
            public int Index;
            public BossDefinition Definition;
            public GameObject Instance;
            public EnemyHealth Health;
            public Action<EnemyDeathInfo> OnDied;
            public bool Reported;
        }

        // 이번 런에서 만든 보스. 인덱스별 한 번만 만들기 위한 기록(spawnedIndices)은 사망·소멸 뒤에도 남긴다.
        private readonly List<BossEntry> entries = new List<BossEntry>();
        private readonly HashSet<int> spawnedIndices = new HashSet<int>();

        // 사망 연출 중인 보스. entries에서는 빠졌지만 새 런이 오면 즉시 정리해야 하고, 연출이 끝나면 클리어를 알려야 한다.
        private readonly List<BossDeathSequence> dyingBosses = new List<BossDeathSequence>();

        private bool subscribed;
        private bool clearRequested;
        private BossArrivalSequence arrivalSequence;

        /// <summary>보스를 하나 생성한 뒤 호출된다. (등장 인덱스, 인스턴스)</summary>
        public event Action<int, GameObject> BossSpawned;

        /// <summary>
        /// 보스가 죽을 때 인스턴스당 한 번만 호출된다. (등장 인덱스, 보상 코인, 보상 HP)
        /// 실제 지급은 구독하는 쪽이 처리한다.
        /// </summary>
        public event Action<int, int, int> BossDefeated;

        /// <summary>
        /// 보스가 죽을 때 인스턴스당 한 번, BossDefeated 직후 호출된다. (등장 인덱스, 처치 위치, 최종 보스 여부)
        /// 중간 보스 상자 생성(#421)이 쓴다. 코인·HP 즉시 지급은 폐지됐다.
        /// </summary>
        public event Action<int, Vector2, bool> BossKilled;

        /// <summary>이번 런에서 지금 살아 있는 보스 수.</summary>
        public int AliveCount
        {
            get
            {
                var alive = 0;
                foreach (var entry in entries)
                {
                    if (entry.Instance != null && entry.Health != null && entry.Health.IsAlive)
                    {
                        alive++;
                    }
                }

                return alive;
            }
        }

        /// <summary>
        /// 보스전 중인지(#756): 보스 등장 연출(경고·등장)이 진행 중이거나, 살아 있는 보스가 있거나, 사망 연출이 재생 중이면 true.
        /// 주기 웨이브(WaveEventController)가 읽어 이 동안 시작하지 않는다. 상태를 저장하지 않고 매번 실제 보스·연출을 읽으므로
        /// 보스가 처치 없이 사라져도(새 런 정리·게임 오버·본체 제거·시간 종료 일격 뒤) 남지 않는다.
        /// 처치 순간에는 같은 호출 안에서 BossKilled가 처치 웨이브를 예약하므로 이 값과 예약 중(#738) 사이에 틈이 없다.
        /// </summary>
        public bool IsBossEncounterActive
        {
            get
            {
                if (AliveCount > 0) return true;

                if (arrivalSequence == null) arrivalSequence = GetComponent<BossArrivalSequence>();
                if (arrivalSequence != null && arrivalSequence.IsCinematic) return true;

                foreach (var dying in dyingBosses)
                {
                    if (dying != null && dying.IsPlaying) return true;
                }

                return false;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// QA용(F8): 살아 있는 보스를 모두 즉시 처치한다. 등장 연출 무적도 풀고 일반 피해 경로(TryTakeDamage)로 죽여
        /// 사망 연출·보상·클리어(최종 보스)가 실제 처치와 똑같이 진행된다. 처치한 수를 돌려준다. 릴리스 빌드에는 없다.
        /// </summary>
        public int KillAllBossesForTesting()
        {
            var killed = 0;
            // 사망 처리(HandleDied)가 entries를 바꾸므로 복사본을 돈다.
            foreach (var entry in entries.ToArray())
            {
                var health = entry.Health;
                if (entry.Instance == null || health == null || !health.IsAlive) continue;

                health.IsInvulnerable = false;
                if (health.TryTakeDamage(new SoulShift.Combat.DamageInfo(health.MaxHealth + 1f))) killed++;
            }

            return killed;
        }
#endif

        /// <summary>이번 런에서 이 인덱스의 보스를 이미 생성했는지.</summary>
        public bool HasSpawned(int index) => spawnedIndices.Contains(index);

        // 초기화 요청은 컴포넌트가 꺼져 있어도 받아야 하므로 SpawnDirector처럼 생성~파괴 동안 구독을 유지한다(NFR-08).
        private void Awake()
        {
            if (gameFlow == null || runClock == null)
            {
                Debug.LogError("[BossDirector] Inspector 참조가 없습니다: gameFlow, runClock", this);
                return;
            }

            gameFlow.RunResetRequested += OnRunResetRequested;
            runClock.BossTimeReached += OnBossTimeReached;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (subscribed)
            {
                subscribed = false;
                if (gameFlow != null) gameFlow.RunResetRequested -= OnRunResetRequested;
                if (runClock != null) runClock.BossTimeReached -= OnBossTimeReached;
            }

            foreach (var entry in entries)
            {
                Unsubscribe(entry);
            }

            foreach (var dying in dyingBosses)
            {
                if (dying != null) dying.Completed -= OnFinalDeathCompleted;
            }

            dyingBosses.Clear();
        }

        private void OnBossTimeReached(int index)
        {
            if (!enabled)
            {
                return;
            }

            // 인덱스마다 한 번만 만든다. 이전 보스가 살아 있어도 막지 않는다.
            if (spawnedIndices.Contains(index))
            {
                return;
            }

            var definition = FindDefinition(index);
            if (definition == null)
            {
                Debug.LogWarning($"[BossDirector] 보스 {index}번에 대응하는 BossDefinition이 없습니다.", this);
                return;
            }

            var arrival = GetComponent<BossArrivalSequence>();
            if (arrival != null && arrival.TryBegin(() => Spawn(definition)))
            {
                return;
            }

            Spawn(definition);
        }

        /// <summary>이 번호의 보스가 최종 보스인지. 정의가 없으면 false.</summary>
        public bool IsFinalBoss(int index)
        {
            var definition = FindDefinition(index);
            return definition != null && definition.IsFinal;
        }

        private BossDefinition FindDefinition(int index)
        {
            foreach (var definition in bosses)
            {
                if (definition != null && definition.SpawnIndex == index)
                {
                    return definition;
                }
            }

            return null;
        }

        private void Spawn(BossDefinition definition)
        {
            if (!definition.IsValid || definition.Prefab == null)
            {
                Debug.LogError($"[BossDirector] {definition.name}: 정의 또는 프리팹이 올바르지 않아 생성하지 않습니다(빙의 가능 시체 설정·프리팹 누락 등).", this);
                return;
            }

            var lifecyclePrefab = definition.Prefab.GetComponent<EnemyLifecycle2D>();
            if (lifecyclePrefab == null)
            {
                Debug.LogError($"[BossDirector] {definition.name}: 프리팹에 EnemyLifecycle2D가 없습니다.", this);
                return;
            }

            var chaseTarget = ResolveTarget();
            // 충돌체가 큰 보스가 벽·장애물에 끼지 않게 여유 반경은 인스펙터 값과 프리팹 충돌체 반지름 중 큰 값을 쓴다.
            var position = FindSpawnPosition(chaseTarget, Mathf.Max(clearanceRadius, BodyRadius(definition.Prefab)));
            var instance = Instantiate(definition.Prefab, position, Quaternion.identity, bossParent);

            // 프리팹에 붙은 적 정의와 무관하게 보스 정의를 적용한다. 시체를 남기지 않는 설정도 여기서 확정된다.
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            if (!lifecycle.Configure(definition.Enemy, chaseTarget) || lifecycle.Health == null)
            {
                Debug.LogError($"[BossDirector] {definition.name}: 보스 설정을 적용하지 못해 생성을 취소합니다.", this);
                Destroy(instance);
                return;
            }

            spawnedIndices.Add(definition.SpawnIndex);

            // 등장 연출(있으면)은 설정을 마친 이 프레임에 시작한다. 방향은 대상 쪽으로 고정한다.
            var entrance = instance.GetComponent<BossEntrance>();
            if (entrance != null)
            {
                var toTarget = chaseTarget != null ? (Vector2)chaseTarget.position - position : Vector2.zero;
                var arrival = GetComponent<BossArrivalSequence>();
                entrance.BeginAfterFocus(toTarget, arrival != null ? arrival.PresentationLeadSeconds : 0f);
            }

            var entry = new BossEntry
            {
                Index = definition.SpawnIndex,
                Definition = definition,
                Instance = instance,
                Health = lifecycle.Health,
            };
            entry.OnDied = info => HandleDied(entry);
            entry.Health.Died += entry.OnDied;
            entries.Add(entry);

            Debug.Log($"[BossDirector] 보스 {definition.SpawnIndex} 생성: {definition.name} @ {position}", this);
            BossSpawned?.Invoke(definition.SpawnIndex, instance);
        }

        private void HandleDied(BossEntry entry)
        {
            // 이미 보고했거나 재시작으로 정리된 보스는 무시한다(인스턴스당 1회).
            if (entry.Reported || !entries.Contains(entry))
            {
                return;
            }

            entry.Reported = true;
            Unsubscribe(entry);
            entries.Remove(entry);

            var definition = entry.Definition;
            BossDefeated?.Invoke(definition.SpawnIndex, definition.RewardCoin, definition.RewardHp);
            BossKilled?.Invoke(definition.SpawnIndex, entry.Instance != null ? (Vector2)entry.Instance.transform.position : Vector2.zero, definition.IsFinal);

            if (definition.IsFinal)
            {
                // 사망 연출이 있는 보스는 연출이 끝난 뒤에 클리어를 알린다(HP 0에서 바로 GameFlow.Clear()를 부르면 timeScale 0과 본체 정리로 연출이 가려진다).
                // 보상(BossDefeated)은 처치 순간 그대로 알린다(TBD).
                var death = entry.Instance != null ? entry.Instance.GetComponent<BossDeathSequence>() : null;
                if (death != null && death.HoldsBodyUntilDone)
                {
                    dyingBosses.Add(death);
                    death.Completed += OnFinalDeathCompleted;
                }
                else
                {
                    RequestClear();
                }
            }
            else
            {
                TrackDying(entry);
            }
        }

        private void TrackDying(BossEntry entry)
        {
            dyingBosses.RemoveAll(d => d == null);
            var death = entry.Instance != null ? entry.Instance.GetComponent<BossDeathSequence>() : null;
            if (death != null && death.HoldsBodyUntilDone)
            {
                dyingBosses.Add(death);
            }
        }

        private void OnFinalDeathCompleted(BossDeathSequence sequence)
        {
            sequence.Completed -= OnFinalDeathCompleted;
            dyingBosses.Remove(sequence);
            RequestClear();
        }

        // 같은 런에서 한 번만 호출한다. PLAY가 아니면(이미 CLEAR 등) 호출하지 않아 경고도 남기지 않는다.
        private void RequestClear()
        {
            if (clearRequested || gameFlow == null || !gameFlow.IsPlaying)
            {
                return;
            }

            clearRequested = true;
            gameFlow.Clear();
        }

        // 새 런 직전(시간 정지 중)에 만든 보스를 모두 지우고 목록을 비운다. 사망 구독도 풀어 이전 런 이벤트가 새 런에 새지 않게 한다.
        private void OnRunResetRequested()
        {
            foreach (var entry in entries)
            {
                Unsubscribe(entry);
                if (entry.Instance != null)
                {
                    Destroy(entry.Instance);
                }
            }

            // 사망 연출 중인 보스도 연출을 건너뛰고 즉시 지운다. 대기 중이던 클리어 알림은 취소된다.
            foreach (var dying in dyingBosses)
            {
                if (dying == null) continue;
                dying.Completed -= OnFinalDeathCompleted;
                dying.DestroyNow();
            }

            dyingBosses.Clear();
            entries.Clear();
            spawnedIndices.Clear();
            clearRequested = false;
        }

        private static void Unsubscribe(BossEntry entry)
        {
            if (entry.Health != null && entry.OnDied != null)
            {
                entry.Health.Died -= entry.OnDied;
            }

            entry.OnDied = null;
        }

        private Transform ResolveTarget()
        {
            if (target != null)
            {
                return target;
            }

            var player = GameObject.FindGameObjectWithTag("Player");
            return player != null ? player.transform : null;
        }

        /// <summary>
        /// 대상에서 spawnDistance 떨어진 무작위 방향의 위치를 고른다. 맵 범위 안이고 막는 레이어와 겹치지 않는 첫 위치를 쓰며,
        /// 모두 실패하면 마지막 후보를 맵 안으로 당겨 그대로 쓴다. 정시 등장(FR-B05)이 위치 때문에 미뤄지면 안 되기 때문이다.
        /// SpawnDirector.TryFindSpawnPosition은 카메라가 확정된 뒤에만 안전해서(내부에서 카메라를 바로 읽음) 재사용하지 않는다.
        /// </summary>
        public Vector2 FindSpawnPosition(Transform around) => FindSpawnPosition(around, clearanceRadius);

        /// <summary>프리팹 루트 충돌체를 감싸는 원의 반지름(월드 유닛). 상자는 반 대각선, 원은 반지름. 충돌체가 없으면 0.</summary>
        public static float BodyRadius(GameObject prefab)
        {
            if (prefab == null) return 0f;
            var scale = prefab.transform.lossyScale;
            var box = prefab.GetComponent<BoxCollider2D>();
            if (box != null) return 0.5f * new Vector2(box.size.x * Mathf.Abs(scale.x), box.size.y * Mathf.Abs(scale.y)).magnitude;
            var circle = prefab.GetComponent<CircleCollider2D>();
            if (circle != null) return circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            var capsule = prefab.GetComponent<CapsuleCollider2D>();
            if (capsule != null) return 0.5f * new Vector2(capsule.size.x * Mathf.Abs(scale.x), capsule.size.y * Mathf.Abs(scale.y)).magnitude;
            return 0f;
        }

        /// <summary>FindSpawnPosition(around)와 같고, 여유 반경만 지정한다(큰 충돌체 보스용).</summary>
        public Vector2 FindSpawnPosition(Transform around, float clearance)
        {
            Vector2 origin = around != null ? (Vector2)around.position : (mapBounds != null ? mapBounds.PlayableArea.center : (Vector2)transform.position);
            var candidate = origin;

            for (var attempt = 0; attempt < maxPositionAttempts; attempt++)
            {
                var direction = UnityEngine.Random.insideUnitCircle.normalized;
                if (direction == Vector2.zero)
                {
                    direction = Vector2.right;
                }

                candidate = origin + direction * spawnDistance;
                if (mapBounds != null)
                {
                    candidate = mapBounds.ClampToPlayable(candidate, clearance);
                }

                if (blockingLayers.value == 0 || Physics2D.OverlapCircle(candidate, clearance, blockingLayers) == null)
                {
                    return candidate;
                }
            }

            Debug.LogWarning("[BossDirector] 겹치지 않는 생성 위치를 찾지 못해 마지막 후보에 생성합니다.", this);
            return candidate;
        }
    }
}
