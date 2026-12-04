using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Mobs;
using SoulShift.Player;
using SoulShift.WaveEvent;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 웨이브 이벤트 컴포넌트(#629). 첫 번째 보스 처치 후 몬스터가 사방에서 몰려온다.
    /// 시간·생성은 <see cref="WaveEventRunner"/>가 맡고, 이 컴포넌트는 GameFlow(재생 여부·재시작)와 연결만 한다.
    /// 실제 생성은 IWaveEnemySpawner(SpawnDirectorWaveSpawner)로 한다.
    /// 주의: 웨이브 적에는 WaveSpawnedEnemy 표식이 붙어 SpawnDirector.CountAlive()가 세지 않으므로, 웨이브 중에도 일반 생성은 구간 최대(15·25·35)까지 이어진다.
    /// 화면 제외 영역 바깥 0~OutsideBandWidth(기본 4, 임시값 TBD) 거리에 만들고, 보스 등장 연출로 SpawnDirector가 꺼져 있는 동안은 웨이브 시간·생성이 멈췄다 이어진다.
    /// 보스 처치(BossDirector.BossKilled)로 시작한다: 첫 번째 보스 → 웨이브, 두 번째 → 웨이브 + 엘리트, 최종 보스 → 없음.
    /// 주기 웨이브(#680) 도중 보스 처치 웨이브가 시작되면 주기 웨이브를 끝내고 처치 웨이브가 우선한다(#719).
    /// </summary>
    public sealed class WaveEventController : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private WaveEventSettings settings;

        [Tooltip("사방 생성의 중심(플레이어). 비우면 Player 태그 오브젝트를 찾는다.")]
        [SerializeField] private Transform center;

        [Tooltip("IWaveEnemySpawner를 구현한 컴포넌트(SpawnDirector 어댑터). 어댑터 단계에서 연결한다.")]
        [SerializeField] private MonoBehaviour spawnerBehaviour;

        [Tooltip("보스 처치 이벤트를 주는 BossDirector. 비우면 Scene에서 찾는다.")]
        [SerializeField] private BossDirector bossDirector;

        private WaveEventRunner runner;
        private readonly PeriodicWaveTimer periodicTimer = new PeriodicWaveTimer();
        private BossDirector subscribedBoss;
        private readonly HashSet<int> handledBosses = new HashSet<int>();
        private bool eliteActive;
        private int eliteCount;
        private System.Func<GameObject, bool> eliteMaker = MobElite.MakeElite;
        private System.Func<float> eliteRoll = DefaultRoll;
        private IWaveEnemySpawner injectedSpawner;
        private bool subscribed;

        public bool IsActive => runner != null && runner.IsActive;
        /// <summary>주기 웨이브(#680) 타이머의 현재 경과(시험·진단용).</summary>
        public float PeriodicElapsed => periodicTimer.Elapsed;

        /// <summary>진행 중인 웨이브가 주기 웨이브인지.</summary>
        public bool IsPeriodicWave { get; private set; }

        public int SpawnedCount => runner != null ? runner.SpawnedCount : 0;

        /// <summary>웨이브가 시작될 때(영혼 혼잣말 등 #650이 구독).</summary>
        public event Action WaveStarted;

        /// <summary>웨이브로 만든 적이 엘리트가 됐을 때(영혼 혼잣말 등 #650이 구독).</summary>
        public event Action<GameObject> EliteSpawned;

        /// <summary>이번 웨이브에서 엘리트가 된 적 수.</summary>
        public int EliteCount => eliteCount;

        /// <summary>이번 웨이브에 엘리트가 켜져 있는지.</summary>
        public bool IsEliteActive => eliteActive;

        /// <summary>시험용: 엘리트 변환·난수를 바꾼다. null이면 기본(MobElite.MakeElite, Random.value).</summary>
        public void SetEliteHooks(System.Func<GameObject, bool> maker, System.Func<float> roll)
        {
            eliteMaker = maker ?? MobElite.MakeElite;
            eliteRoll = roll ?? DefaultRoll;
        }

        private static float DefaultRoll() => UnityEngine.Random.value;

        /// <summary>웨이브가 시간이 다 돼 끝날 때.</summary>
        public event Action WaveEnded;

        private IWaveEnemySpawner Spawner => injectedSpawner ?? spawnerBehaviour as IWaveEnemySpawner;

        /// <summary>코드·시험에서 스포너를 직접 넣는다.</summary>
        public void SetSpawner(IWaveEnemySpawner value) => injectedSpawner = value;

        private void Awake()
        {
            runner = new WaveEventRunner(() => settings, ResolveCenter, () => Spawner);
            runner.WaveStarted += () =>
            {
                SoulMonologueSignals.NotifyWaveStarted();
                WaveStarted?.Invoke();
            };
            runner.WaveEnded += () =>
            {
                eliteActive = false;
                IsPeriodicWave = false;
                WaveEnded?.Invoke();
            };
            runner.EnemySpawned += OnWaveEnemySpawned;

            if (gameFlow != null)
            {
                gameFlow.RunResetRequested += OnRunResetRequested;
                subscribed = true;
            }
        }

        private void OnEnable() => SubscribeBoss();
        private void Start() => SubscribeBoss(); // BossDirector가 더 늦게 만들어지는 Scene 대응
        private void OnDisable() => UnsubscribeBoss();

        private void SubscribeBoss()
        {
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            if (bossDirector == null || subscribedBoss == bossDirector) return;

            UnsubscribeBoss();
            subscribedBoss = bossDirector;
            subscribedBoss.BossKilled += OnBossKilled;
        }

        private void UnsubscribeBoss()
        {
            if (subscribedBoss != null) subscribedBoss.BossKilled -= OnBossKilled;
            subscribedBoss = null;
        }

        // 같은 런에서 같은 번호의 보스는 한 번만 발동한다. 최종 보스는 발동하지 않는다.
        private void OnBossKilled(int spawnIndex, Vector2 position, bool isFinal)
        {
            var trigger = WaveEventRules.GetTrigger(spawnIndex, isFinal);
            if (!trigger.StartsWave || !handledBosses.Add(spawnIndex)) return;

            StartWave(trigger.WithElite);
        }

        private void OnWaveEnemySpawned(GameObject enemy, Vector2 position)
        {
            var s = settings;
            if (s == null || enemy == null) return;
            if (!WaveEventRules.ShouldBeElite(eliteActive, s.EliteChance, eliteRoll(), eliteCount, s.MaxElites)) return;
            if (!eliteMaker(enemy)) return;

            eliteCount++;
            if (ShouldNotifyEliteMonologue(eliteCount)) SoulMonologueSignals.NotifyEliteSpawned();
            EliteSpawned?.Invoke(enemy);
        }

        /// <summary>
        /// 엘리트 혼잣말은 한 이벤트의 첫 엘리트(생성 성공 후 누적 1마리째)에서만 부른다. TBD: #650 큐가 12초 간격으로 반복을 막지만,
        /// 엘리트가 한꺼번에 여러 마리 나오는 이벤트에서 같은 대사가 간격마다 되풀이되는 것을 막으려고 호출 쪽에서도 제한한다.
        /// </summary>
        public static bool ShouldNotifyEliteMonologue(int eliteCountAfterSpawn) => eliteCountAfterSpawn == 1;

        private void OnDestroy()
        {
            UnsubscribeBoss();
            if (subscribed && gameFlow != null)
            {
                gameFlow.RunResetRequested -= OnRunResetRequested;
            }
        }

        /// <summary>웨이브를 시작한다. 이미 진행 중이거나 설정·스포너가 없으면 false.</summary>
        public bool StartWave() => StartWave(false);

        /// <summary>웨이브를 시작한다. withElite면 이번 웨이브에서 일부 적이 엘리트가 된다. 이미 진행 중이면 엘리트만 켠다(두 번째 보스가 첫 웨이브 중에 죽은 경우).</summary>
        public bool StartWave(bool withElite)
        {
            if (runner.IsActive)
            {
                if (!IsPeriodicWave)
                {
                    eliteActive |= withElite;
                    return false;
                }

                // 보스 처치 웨이브 우선(#719): 주기 웨이브는 남은 생성을 취소하고 끝낸 뒤, 처치 웨이브가 새로 시작해
                // WaveStarted 1회와 엘리트 규칙(첫 보스 웨이브만, 두 번째 보스 웨이브+엘리트)이 그대로 지켜진다.
                runner.End();
            }

            eliteCount = 0;
            eliteActive = withElite;
            if (runner.Start())
            {
                return true;
            }

            eliteActive = false;

            if (!runner.IsActive)
            {
                Debug.LogWarning("[WaveEventController] 시작하지 못했습니다. settings와 스포너 연결을 확인하세요.", this);
            }

            return false;
        }

        // SpawnDirector와 같은 기준: PLAY일 때만 시간이 흐르고, Pause(메뉴·상점·상자 선택 등)에서는 멈춘다.
        // 보스 등장 연출 등으로 스포너가 꺼져 있는 동안도 같은 경로로 시간과 생성 기회를 함께 멈추고, 끝나면 남은 시간으로 이어 간다.
        private void Update()
        {
            var canRun = gameFlow != null && gameFlow.IsPlaying && IsSpawnerAvailable();
            runner.Tick(Time.deltaTime, canRun);

            // 주기 웨이브(#680): 웨이브와 같은 게이트(PLAY·스포너 사용 가능)에서만 타이머가 흐른다.
            // 겹침: 진행 중인 웨이브(보스 처치 웨이브 포함)가 있으면 이번 회차는 건너뛴다.
            var s = settings;
            if (s != null && periodicTimer.Tick(Time.deltaTime, canRun, s.PeriodicEnabled, s.PeriodicInterval, runner.IsActive))
            {
                StartPeriodicWave();
            }
        }

        /// <summary>주기 웨이브를 시작한다(경고·사이렌은 보스 처치 웨이브와 같은 WaveStarted를 쓴다). 진행 중이거나 설정·스포너가 없으면 false.</summary>
        public bool StartPeriodicWave()
        {
            var s = settings;
            if (s == null || runner.IsActive) return false;

            eliteCount = 0;
            eliteActive = false;
            if (runner.Start(s.PeriodicDuration, s.PeriodicCountMultiplier))
            {
                IsPeriodicWave = true;
                return true;
            }

            return false;
        }

        private bool IsSpawnerAvailable() => !(Spawner is IWaveSpawnAvailability gate) || gate.IsSpawnAvailable;

        private void OnRunResetRequested()
        {
            runner.Reset();
            periodicTimer.Reset();
            IsPeriodicWave = false;
            handledBosses.Clear();
            eliteActive = false;
            eliteCount = 0;
        }

        private Vector2 ResolveCenter()
        {
            if (center == null)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    center = player.transform;
                }
            }

            return center != null ? (Vector2)center.position : Vector2.zero;
        }
    }
}
