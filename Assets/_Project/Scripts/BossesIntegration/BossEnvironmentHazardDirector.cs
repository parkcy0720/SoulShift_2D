using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스별 맵 환경 공격(AD-B03). BossDirector.BossSpawned로 해당 보스의 환경 공격을 시작하고,
    /// BossDefeated·새 런·게임 오버·클리어·타이틀 복귀에서 진행 중인 예고와 판정을 모두 지운다.
    /// 예고는 기존 Telegraph 프리팹(Telegraph_Area·Telegraph_Charge)과 BossTelegraphScale을 쓰고,
    /// 예고 시간이 끝나는 순간 같은 범위(BossHazardShape) 안에 있는 플레이어에게만 피해를 준다.
    /// 피해는 PlayerStateController.TakeDamage 경로를 쓰므로 영혼 상태(FR-P04)·정지 중·게임 오버 요청 뒤에는 무시되고,
    /// 육체 HP 0은 붕괴 0과 같이 영혼으로 돌아간다(#620). 붕괴 게이지는 건드리지 않는다.
    /// 시간은 PlayerPauseRule(GameFlow가 PLAY가 아니거나 timeScale 0)일 때 함께 멈춘다.
    /// 목록·수치는 모두 임시안(제안, 팀 합의 대기, AD-Q04)이며 BossHazardSettings 에셋에서 조정한다.
    /// 맵 테마(#279)·BossDefinition·BossPatternController는 건드리지 않는다. Main에는 이 컴포넌트만 배치하면 된다.
    /// </summary>
    public sealed class BossEnvironmentHazardDirector : MonoBehaviour
    {
        /// <summary>예고에 쓰는 오브젝트 이름(테스트·디버그 식별용).</summary>
        public const string TelegraphName = "BossHazardTelegraph";

        [SerializeField, Tooltip("보스 생성·처치 이벤트를 주는 BossDirector. 비우면 Scene에서 찾는다.")]
        private BossDirector bossDirector;

        [SerializeField, Tooltip("재시작·게임 오버 이벤트를 주는 GameFlow. 비우면 GameFlow.Instance를 쓴다.")]
        private GameFlow gameFlow;

        [SerializeField, Tooltip("피해 위치를 맵 안쪽으로 맞출 때 쓴다. 비우면 Scene에서 찾는다. 없으면 환경 공격을 시작하지 않는다.")]
        private MapBounds mapBounds;

        [SerializeField, Tooltip("피해를 줄 플레이어. 비우면 PlayerStateController를 Scene에서 찾는다.")]
        private PlayerStateController player;

        [SerializeField, Tooltip("보스별 환경 공격 설정. BossDefinition.SpawnIndex가 같은 항목이 적용된다.")]
        private BossHazardSettings[] settings = System.Array.Empty<BossHazardSettings>();

        [Header("예고 프리팹 (Art/CombatFeedback/v1/Prefabs). 비우면 그 환경 공격은 예고 없이 피해만 준다.")]
        [SerializeField, Tooltip("Circle용. 루트 스케일 = 반경 ÷ 1.375")] private GameObject areaTelegraphPrefab;
        [SerializeField, Tooltip("Band·Rift용. 기본 방향 +Y, X = 폭 ÷ 0.875, Y = 길이 ÷ 3.59")] private GameObject lineTelegraphPrefab;

        private sealed class Hazard
        {
            public BossHazardShape Shape;
            public float Remaining;
            public GameObject Telegraph;
            public bool FollowBoss;
        }

        private sealed class Runner
        {
            public int Index;
            public BossHazardSettings Settings;
            public GameObject Boss;
            public EnemyLifecycle2D Lifecycle;
            public BossEntrance Entrance;
            public EnemyStatusEffects Status;
            public bool Stopped; // ClearRunner가 올린다. 치명타 등으로 StopAll된 뒤 순회·Begin을 중단하는 기준
            public BossHazardCadence Cadence;
            public readonly List<Hazard> Hazards = new List<Hazard>(4);
        }

        private readonly List<Runner> runners = new List<Runner>(3);
        private bool subscribed;
        private GameFlow subscribedFlow;

        /// <summary>환경 공격이 피해 판정을 마칠 때마다 호출된다. (보스 번호, 범위, 피해를 줬는지)</summary>
        public event System.Action<int, BossHazardShape, bool> HazardResolved;
        /// <summary>표시·소리용 예고 시작. 범위 생성/피해 규칙은 이 디렉터만 소유한다.</summary>
        public event System.Action<int, BossHazardShape> HazardTelegraphed;
        /// <summary>처치·재시작·비활성 등으로 해당 보스의 환경 공격을 정리한다.</summary>
        public event System.Action<int> HazardsCleared;

        private void Awake() => BossHazardFeedback.Ensure(this);

        /// <summary>지금 진행 중인 환경 공격 수(예고 중 포함, 테스트·표시용).</summary>
        public int ActiveHazardCount
        {
            get
            {
                var count = 0;
                foreach (var runner in runners) count += runner.Hazards.Count;
                return count;
            }
        }

        /// <summary>환경 공격이 돌고 있는 보스 수.</summary>
        public int RunnerCount => runners.Count;

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            Subscribe(); // 참조 대상이 더 늦게 Awake된 Scene 대응
        }

        private void OnDisable()
        {
            Unsubscribe();
            StopAll();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            StopAll();
        }

        private void Subscribe()
        {
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            if (bossDirector != null && !subscribed)
            {
                bossDirector.BossSpawned += OnBossSpawned;
                bossDirector.BossDefeated += OnBossDefeated;
                subscribed = true;
            }

            var flow = gameFlow != null ? gameFlow : GameFlow.Instance;
            if (flow != null && flow != subscribedFlow)
            {
                UnsubscribeFlow();
                flow.RunResetRequested += StopAll;
                flow.StateChanged += OnStateChanged;
                subscribedFlow = flow;
            }
        }

        private void Unsubscribe()
        {
            if (subscribed && bossDirector != null)
            {
                bossDirector.BossSpawned -= OnBossSpawned;
                bossDirector.BossDefeated -= OnBossDefeated;
            }

            subscribed = false;
            UnsubscribeFlow();
        }

        private void UnsubscribeFlow()
        {
            if (subscribedFlow == null) return;
            subscribedFlow.RunResetRequested -= StopAll;
            subscribedFlow.StateChanged -= OnStateChanged;
            subscribedFlow = null;
        }

        // PLAY가 아닌 종료 상태(게임 오버·클리어·타이틀)로 가면 남은 예고와 판정을 즉시 지운다.
        private void OnStateChanged(GameState from, GameState to)
        {
            if (to == GameState.GameOver || to == GameState.Clear || to == GameState.Start)
            {
                StopAll();
            }
        }

        /// <summary>보스 인스턴스를 받아 그 보스의 환경 공격을 시작한다(BossSpawned와 같은 호출). 같은 번호가 이미 돌고 있으면 새로 시작한다.</summary>
        public void BeginFor(int index, GameObject boss)
        {
            OnBossSpawned(index, boss);
        }

        private void OnBossSpawned(int index, GameObject boss)
        {
            StopRunner(index);
            var setting = FindSettings(index);
            if (setting == null || boss == null)
            {
                return;
            }

            runners.Add(new Runner
            {
                Index = index,
                Settings = setting,
                Boss = boss,
                Lifecycle = boss.GetComponent<EnemyLifecycle2D>(),
                Entrance = boss.GetComponent<BossEntrance>(),
                Status = boss.GetComponent<EnemyStatusEffects>(),
                Cadence = new BossHazardCadence(setting.IntervalSeconds, setting.MaxConcurrent),
            });
        }

        private void OnBossDefeated(int index, int rewardCoin, int rewardHp)
        {
            StopRunner(index);
        }

        private BossHazardSettings FindSettings(int index)
        {
            foreach (var setting in settings)
            {
                if (setting != null && setting.SpawnIndex == index)
                {
                    return setting;
                }
            }

            return null;
        }

        /// <summary>모든 보스의 환경 공격을 멈추고 예고·판정을 지운다.</summary>
        public void StopAll()
        {
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                ClearRunner(runners[i]);
            }

            runners.Clear();
        }

        private void StopRunner(int index)
        {
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                if (runners[i].Index != index) continue;
                ClearRunner(runners[i]);
                runners.RemoveAt(i);
            }
        }

        private void ClearRunner(Runner runner)
        {
            runner.Stopped = true;
            foreach (var hazard in runner.Hazards)
            {
                DestroyTelegraph(hazard);
            }

            runner.Hazards.Clear();
            HazardsCleared?.Invoke(runner.Index);
        }

        private void Update()
        {
            // 정지·스킬 선택·일시정지 중에는 주기와 예고 타이머가 흐르지 않는다.
            if (runners.Count == 0 || PlayerPauseRule.IsGamePaused())
            {
                return;
            }

            ResolveReferences();
            float dt = Time.deltaTime;
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                var runner = runners[i];
                if (!IsBossAlive(runner))
                {
                    ClearRunner(runner);
                    runners.RemoveAt(i);
                    continue;
                }

                // 등장 연출(포탈·필드 확장·이동 잠금) 중에는 주기와 예고를 보류한다. 연출 컴포넌트가 없으면 바로 시작한다.
                if (IsEntrancePlaying(runner))
                {
                    continue;
                }

                // 얼린 보스는 환경 공격도 멈춘다(§18.1 이동·공격 정지). 주기와 진행 중 예고 타이머를 모두 보류하고 해제 뒤 남은 시간부터 이어 간다.
                if (runner.Status != null && runner.Status.IsFrozen)
                {
                    continue;
                }

                TickHazards(runner, dt);
                // 피해 처리 중 치명타로 StopAll이 불렸으면 runners·Hazards가 비워졌으므로 바깥 순회도 멈춘다.
                if (runner.Stopped)
                {
                    return;
                }

                if (mapBounds != null && runner.Cadence.Tick(dt, runner.Hazards.Count))
                {
                    Begin(runner);
                }
            }
        }

        private static bool IsEntrancePlaying(Runner runner)
        {
            return runner.Entrance != null && runner.Entrance.IsPlaying;
        }

        private static bool IsBossAlive(Runner runner)
        {
            if (runner.Boss == null) return false;
            var health = runner.Lifecycle != null ? runner.Lifecycle.Health : null;
            return health == null || health.IsAlive;
        }

        private void ResolveReferences()
        {
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            if (player == null) player = FindFirstObjectByType<PlayerStateController>();
        }

        private void Begin(Runner runner)
        {
            if (runner.Stopped)
            {
                return;
            }

            var playerPosition = player != null ? (Vector2)player.transform.position : mapBounds.PlayableArea.center;
            var shape = BossHazardMath.Build(runner.Settings, mapBounds.PlayableArea, playerPosition,
                runner.Boss.transform.position, Random.insideUnitCircle);
            runner.Hazards.Add(new Hazard
            {
                Shape = shape,
                Remaining = runner.Settings.TelegraphSeconds,
                Telegraph = CreateTelegraph(shape),
                // 보스에게서 뻗는 균열만 보스 부착 경고다(#563). 원·띠는 플레이어 근처 맵 위치로 정한 지면 고정 경고라 따라가지 않는다.
                FollowBoss = shape.Kind == BossHazardKind.Rift,
            });
            HazardTelegraphed?.Invoke(runner.Index, shape);
        }

        // 보스 부착 경고: 방향은 예고 시작 때 정한 값을 유지하고 시작점만 지금 보스 위치로 옮긴다. 판정도 같은 범위를 쓴다.
        private void FollowBoss(Runner runner, Hazard hazard)
        {
            if (!hazard.FollowBoss || runner.Boss == null || mapBounds == null)
            {
                return;
            }

            hazard.Shape = BossHazardMath.BuildRiftFrom(mapBounds.PlayableArea, runner.Boss.transform.position,
                hazard.Shape.Direction, runner.Settings.Width, runner.Settings.Length);
            if (hazard.Telegraph == null)
            {
                return;
            }

            var scale = BossTelegraphScale.Charge(hazard.Shape.Width, hazard.Shape.Length);
            hazard.Telegraph.transform.position = new Vector3(hazard.Shape.Center.x, hazard.Shape.Center.y, hazard.Telegraph.transform.position.z);
            if (scale != Vector2.zero)
            {
                hazard.Telegraph.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            }
        }

        private void TickHazards(Runner runner, float dt)
        {
            for (int i = runner.Hazards.Count - 1; i >= 0; i--)
            {
                var hazard = runner.Hazards[i];
                hazard.Remaining -= dt;
                // 발동 프레임에도 먼저 따라가므로, 발동 순간의 위치·방향이 곧 판정 범위다.
                FollowBoss(runner, hazard);
                if (hazard.Remaining > 0f)
                {
                    continue;
                }

                runner.Hazards.RemoveAt(i);
                DestroyTelegraph(hazard);
                Detonate(runner, hazard.Shape);
                if (runner.Stopped)
                {
                    return; // 치명타로 정리됐다. 남은 예고는 ClearRunner가 이미 지웠다.
                }
            }
        }

        private void Detonate(Runner runner, BossHazardShape shape)
        {
            var hit = false;
            if (player != null && shape.Contains(player.transform.position) && runner.Lifecycle != null && runner.Lifecycle.Definition != null)
            {
                float damage = BossHazardMath.Damage(runner.Lifecycle.Definition.AttackDamage, runner.Settings.DamageMultiplier,
                    runner.Lifecycle.DamageMultiplier);
                hit = player.TakeDamage(damage);
            }

            HazardResolved?.Invoke(runner.Index, shape, hit);
        }

        // ── 예고 ────────────────────────────────────────────────────

        private GameObject CreateTelegraph(BossHazardShape shape)
        {
            GameObject prefab;
            Vector2 scale;
            Quaternion rotation = Quaternion.identity;
            if (shape.Kind == BossHazardKind.Circle)
            {
                prefab = areaTelegraphPrefab;
                scale = BossTelegraphScale.Area(shape.Radius);
            }
            else
            {
                prefab = lineTelegraphPrefab;
                // Telegraph_Charge는 +Y가 길이 방향이다. 띠 길이를 Y, 폭을 X로 맞춘다.
                scale = BossTelegraphScale.Charge(shape.Width, shape.Length);
                rotation = Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(shape.Direction));
            }

            if (prefab == null || scale == Vector2.zero)
            {
                return null;
            }

            var telegraph = Instantiate(prefab, shape.Center, rotation);
            telegraph.name = TelegraphName;
            telegraph.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            if (gameObject.scene.IsValid() && telegraph.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(telegraph, gameObject.scene);
            }

            return telegraph;
        }

        private static void DestroyTelegraph(Hazard hazard)
        {
            if (hazard.Telegraph == null)
            {
                return;
            }

            // Destroy는 프레임 끝에 일어나므로 먼저 꺼서 같은 프레임에 겹쳐 보이지 않게 한다.
            var old = hazard.Telegraph;
            hazard.Telegraph = null;
            old.SetActive(false);
            Destroy(old);
        }
    }
}
