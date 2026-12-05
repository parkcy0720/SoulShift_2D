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
    /// 보스 처치(BossDirector.BossKilled)로 시작한다: 첫 번째 보스 → 웨이브, 두 번째 → 웨이브 + 엘리트, 최종 보스 → 없음. 처치 즉시가 아니라 처치 대사 종료 신호(BossArrivalSequence.KillDialogueFinished, #738)를 받은 뒤 postDialogueWaveGap(기본 10초) 텀을 두고 시작한다. 신호가 끝내 안 오면 postBossKillWaveDelay(안전 상한, 기본 20초) 뒤에 시작한다.
    /// 주기 웨이브(#680) 도중 보스를 처치하면 그 시점에 주기 웨이브를 끝내고(경고가 대사 위에 남지 않게) 처치 웨이브가 우선한다(#719). 처치 웨이브 예약 중(슬로우·대사·텀)에는 주기 웨이브를 시작하지 않고 그 회차를 건너뛴다(#738). 그 앞 구간인 보스전 중(등장 연출~전투~사망 연출)에도 같다(#756). 이미 진행 중인 주기 웨이브는 보스가 나타나도 끝까지 간다.
    /// 웨이브 주기(2026-12-05 요청): 중간 보스를 처치하면 대사 뒤 30초에 첫 웨이브(20초)가 나오고, 그 시작 시점부터 60초마다 20초씩 나온다.
    /// 첫 중간 보스를 처치하기 전에는 주기 웨이브가 없다. 다음 보스 등장 30초 전부터와 보스 전투 중에는 웨이브를 시작하지 않고, 보스가 등장하면 진행 중인 주기 웨이브를 끝낸다. 보스를 처치하면 다시 처치 웨이브부터 시작한다.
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

        [Tooltip("안전 상한(fallback, 초, 실제 시간, #738). 평소에는 처치 대사 종료 신호로 웨이브가 시작되고, 이 시간이 지나도 신호가 없을 때만 시작한다. 슬로우·처치 대사 구간은 흐르고 사용자 일시정지(메뉴·상점·선택)에서만 멈춘다. 0이면 신호를 기다리지 않고 처치 즉시 시작. 기본 20초 = 슬로우 2초 + 쓰러짐 대기 최대 6초 + 처치 대사 4.4초 + 여유. 임시값(TBD).")]
        [SerializeField, Min(0f)] private float postBossKillWaveDelay = PostBossWaveScheduler.DefaultDelaySeconds;

        [Tooltip("처치 대사가 끝난 뒤(대사를 건너뛰면 처치 뒤) 웨이브가 시작되기까지의 텀(초, 실제 시간, #738). 기본 30초(사용자 요청 2026-12-05, 임시값 TBD). 0이면 대사가 끝나는 즉시 시작. 사용자 일시정지에서는 멈추고 새 런·게임 오버·타이틀 복귀에서 취소된다. 위 안전 상한이 0이면 이 값도 쓰지 않고 처치 즉시 시작한다.")]
        [SerializeField, Min(0f)] private float postDialogueWaveGap = DefaultPostDialogueWaveGap;

        /// <summary>처치 대사가 끝난 뒤 웨이브까지의 기본 텀(초). 임시값(TBD).</summary>
        public const float DefaultPostDialogueWaveGap = 30f;

        private WaveEventRunner runner;
        private readonly PeriodicWaveTimer periodicTimer = new PeriodicWaveTimer();
        private BossDirector subscribedBoss;
        private readonly HashSet<int> handledBosses = new HashSet<int>();
        private bool eliteActive;
        private int eliteCount;
        // 두 번째 보스를 처치한 뒤에는 이후 모든 웨이브(주기 웨이브 포함)에서 확률로 엘리트가 나온다. 새 런에서만 꺼진다.
        private bool eliteUnlocked;
        private System.Func<GameObject, bool> eliteMaker = MobElite.MakeElite;
        private System.Func<float> eliteRoll = DefaultRoll;
        private IWaveEnemySpawner injectedSpawner;
        private bool subscribed;
        // 주기 웨이브는 중간 보스 처치 웨이브가 시작된 뒤에만 돈다(armed). 보스가 등장하면 멈추고, 전투가 끝나야(처치) 웨이브를 다시 시작할 수 있다.
        private bool periodicArmed;
        private RunClock runClock;
        private System.Func<float> nextBossRemaining;
        // 처치 대사 종료 신호(#738): 처치(BossKilled)보다 먼저 온 신호는 여기에 모아 두고, 예약 중인 보스 번호는 따로 적는다.
        private readonly HashSet<int> finishedKillDialogues = new HashSet<int>();
        private readonly HashSet<int> pendingDialogueBosses = new HashSet<int>();
        private readonly PostBossWaveScheduler postBossScheduler = new PostBossWaveScheduler();

        /// <summary>보스 처치로 예약된 웨이브가 아직 시작되지 않았는지(#738).</summary>
        public bool IsWaveScheduled => postBossScheduler.IsPending;

        /// <summary>예약된 웨이브가 시작될 때까지 남은 시간(초, #738). 예약이 없으면 0.</summary>
        public float ScheduledWaveRemaining => postBossScheduler.Remaining;

        /// <summary>보스 등장 연출·전투·사망 연출 중인지(#756). 이 동안 주기 웨이브는 시작하지 않는다.</summary>
        public bool IsBossAlive => bossDirector != null && bossDirector.IsBossEncounterActive;

        /// <summary>보스 처치 뒤 웨이브 시작 지연(초). 시험·진단용.</summary>
        public float PostBossKillWaveDelay { get => postBossKillWaveDelay; set => postBossKillWaveDelay = Mathf.Max(0f, value); }

        /// <summary>처치 대사가 끝난 뒤 웨이브까지의 텀(초). 시험·진단용.</summary>
        public float PostDialogueWaveGap { get => postDialogueWaveGap; set => postDialogueWaveGap = Mathf.Max(0f, value); }

        public bool IsActive => runner != null && runner.IsActive;

        /// <summary>주기 웨이브 타이머가 돌고 있는지(중간 보스 처치 웨이브 시작 뒤 ~ 다음 보스 등장 전).</summary>
        public bool IsPeriodicArmed => periodicArmed;

        /// <summary>주기 웨이브 타이머를 처음부터 돌리기 시작한다(60초 뒤 첫 주기 웨이브). 중간 보스 처치 웨이브가 시작될 때 불린다.</summary>
        public void ArmPeriodicWaves()
        {
            periodicTimer.Reset();
            periodicArmed = true;
        }

        /// <summary>시험용: 다음 보스 등장까지 남은 시간(초)을 주는 함수를 바꾼다. 다음 보스가 없으면 무한대. null이면 RunClock을 쓴다.</summary>
        public void SetNextBossSource(System.Func<float> remainingSeconds) => nextBossRemaining = remainingSeconds;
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
                gameFlow.RunResetRequested += CancelScheduledWave;
                gameFlow.StateChanged += OnGameStateChanged;
                subscribed = true;
            }
        }

        private void OnEnable()
        {
            SubscribeBoss();
            BossArrivalSequence.KillDialogueFinished += OnKillDialogueFinished;
        }

        private void Start() => SubscribeBoss(); // BossDirector가 더 늦게 만들어지는 Scene 대응

        private void OnDisable()
        {
            UnsubscribeBoss();
            BossArrivalSequence.KillDialogueFinished -= OnKillDialogueFinished;
        }

        private void SubscribeBoss()
        {
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            if (bossDirector == null || subscribedBoss == bossDirector) return;

            UnsubscribeBoss();
            subscribedBoss = bossDirector;
            subscribedBoss.BossKilled += OnBossKilled;
            subscribedBoss.BossSpawned += OnBossSpawned;
        }

        private void UnsubscribeBoss()
        {
            if (subscribedBoss != null)
            {
                subscribedBoss.BossKilled -= OnBossKilled;
                subscribedBoss.BossSpawned -= OnBossSpawned;
            }
            subscribedBoss = null;
        }

        // 보스가 등장하면 진행 중인 주기 웨이브를 끝낸다(보스와 웨이브가 겹치지 않게). 보스전 중 새 주기 웨이브는 IsBossAlive(실제 보스 상태, #756)가 막는다.
        private void OnBossSpawned(int spawnIndex, GameObject boss) => EndPeriodicWaveForKill();

        // 같은 런에서 같은 번호의 보스는 한 번만 발동한다. 최종 보스는 발동하지 않는다.
        private void OnBossKilled(int spawnIndex, Vector2 position, bool isFinal)
        {
            // 처치 대사를 건너뛰는 처치(스토리 끄기 등)는 BossKilled보다 먼저 종료 신호가 와 있다(#738).
            var dialogueAlreadyFinished = finishedKillDialogues.Remove(spawnIndex);
            var trigger = WaveEventRules.GetTrigger(spawnIndex, isFinal);
            if (!trigger.StartsWave || !handledBosses.Add(spawnIndex)) return;

            if (trigger.WithElite) eliteUnlocked = true;

            ScheduleWave(spawnIndex, trigger.WithElite, dialogueAlreadyFinished);
        }

        // 처치 대사 종료 신호: 예약 중인 보스의 신호면 웨이브를 풀고, 아직 처치 전이면 기억해 둔다. 같은 신호가 또 와도 웨이브는 한 번이다.
        private void OnKillDialogueFinished(int bossIndex)
        {
            if (postBossScheduler.IsPending)
            {
                if (pendingDialogueBosses.Contains(bossIndex))
                {
                    pendingDialogueBosses.Clear();
                    // 대사가 끝난 뒤 텀을 두고 시작한다(#738). 텀이 0이면 예전처럼 바로 시작한다.
                    if (postDialogueWaveGap > 0f) postBossScheduler.Retime(postDialogueWaveGap);
                    else if (postBossScheduler.Release(out var withElite)) FireScheduledWave(withElite);
                }

                return;
            }

            finishedKillDialogues.Add(bossIndex);
        }

        // ---- 보스 처치 웨이브 시작 예약(#738): 예약·취소·실행을 이 함수군에 모아 둔다 ----
        // 평소에는 OnKillDialogueFinished가 해제하고, 신호가 없을 때만 LateUpdate의 안전 상한(postBossKillWaveDelay)이 해제한다.

        /// <summary>
        /// 보스 처치 웨이브를 예약한다. 처치 대사가 이미 끝났거나 안전 상한이 0 이하면 바로 시작한다. 그렇지 않으면 종료 신호를 기다린다.
        /// 이미 예약이 있으면 하나로 합친다(엘리트만 더한다). 예약 중에는 WaveStarted·적 생성·엘리트 생성이 일어나지 않는다.
        /// </summary>
        private void ScheduleWave(int bossIndex, bool withElite, bool dialogueAlreadyFinished)
        {
            if (postBossKillWaveDelay <= 0f || (dialogueAlreadyFinished && postDialogueWaveGap <= 0f))
            {
                StartPostBossWave(withElite);
                return;
            }

            // 이미 진행 중인 주기 웨이브는 처치 시점에 끝낸다(#719 정책을 예약 시점으로 앞당김). 그대로 두면 처치 슬로우·대사 동안 주기 웨이브의 경고·적이 남는다.
            EndPeriodicWaveForKill();

            if (dialogueAlreadyFinished)
            {
                // 대사를 건너뛴 처치(스토리 끄기 등): 신호를 기다릴 필요 없이 텀만 둔다.
                postBossScheduler.Schedule(postDialogueWaveGap, withElite);
                return;
            }

            pendingDialogueBosses.Add(bossIndex);
            postBossScheduler.Schedule(postBossKillWaveDelay, withElite);
        }

        private void EndPeriodicWaveForKill()
        {
            if (runner.IsActive && IsPeriodicWave) runner.End(); // WaveEnded가 IsPeriodicWave·엘리트를 정리하고 경고 화면이 구독해 숨긴다.
        }

        /// <summary>예약과 기억해 둔 종료 신호를 지운다(새 런·게임 오버·타이틀 복귀·클리어).</summary>
        private void CancelScheduledWave()
        {
            postBossScheduler.Cancel();
            pendingDialogueBosses.Clear();
            finishedKillDialogues.Clear();
        }

        // 예약한 웨이브를 기존과 같은 경로(StartWave)로 시작한다. 이미 웨이브가 진행 중이면 StartWave가 엘리트만 켜고 새로 시작하지 않는다(웨이브는 한 번에 최대 1개).
        private void FireScheduledWave(bool withElite)
        {
            pendingDialogueBosses.Clear();
            StartPostBossWave(withElite);
        }

        // 중간 보스 처치 웨이브를 시작하고 주기 웨이브 타이머를 켠다(이 시작 시점부터 60초마다). 다음 보스 등장 30초 전 구간이나 보스 전투 중이면 이번 웨이브는 건너뛴다.
        private void StartPostBossWave(bool withElite)
        {
            if (IsBossBlackout()) return;

            ArmPeriodicWaves();
            StartWave(withElite);
        }

        private float NextBossRemaining()
        {
            if (nextBossRemaining != null) return nextBossRemaining();
            if (runClock == null) runClock = FindFirstObjectByType<RunClock>();
            return runClock != null && runClock.HasNextBoss ? runClock.TimeUntilNextBoss : float.PositiveInfinity;
        }

        // 다음 보스 등장 직전(periodicBossBlackoutSeconds 이내) 구간인지. 보스전 중은 IsBossAlive(#756)가 따로 막는다(처치 순간에는 사망 연출이 아직 재생 중이라 처치 웨이브 판정에는 쓰지 않는다).
        private bool IsBossBlackout()
        {
            var blackout = settings != null ? settings.PeriodicBossBlackoutSeconds : 0f;
            return WaveEventRules.IsBossBlackout(false, NextBossRemaining(), blackout);
        }

        private void OnGameStateChanged(GameState previous, GameState next)
        {
            if (next == GameState.GameOver || next == GameState.Start || next == GameState.Clear) CancelScheduledWave();
        }

        // 지연 시계: 실제 시간(unscaled)으로 잰다. 처치 슬로우(timeScale 0.3)와 처치 대사 정지(BossDefeat)에서도 흘러
        // 의도한 실제 초와 어긋나지 않고, 사용자 일시정지(메뉴·상점·선택·개발자 창)에서는 멈춘다. 플레이어가 죽는 중이면 멈춘다(곧 게임 오버).
        // 주기 웨이브(#680)가 Update에서 Time.deltaTime으로 Tick하는 것과 겹치지 않게 별도 LateUpdate에서 돌린다.
        private void LateUpdate()
        {
            if (!postBossScheduler.IsPending) return;
            if (postBossScheduler.Tick(Time.unscaledDeltaTime, IsScheduleClockRunning(), out var withElite))
            {
                FireScheduledWave(withElite);
            }
        }

        private bool IsScheduleClockRunning()
        {
            if (gameFlow == null || gameFlow.IsDefeatPending) return false;
            if (gameFlow.IsPlaying) return true;
            if (gameFlow.State != GameState.Pause || !gameFlow.IsPausedFor(PauseReason.BossDefeat)) return false;

            // 처치 대사 정지(BossDefeat)만 걸려 있을 때는 흐른다. 다른 사유가 겹치면(ESC 메뉴 등) 멈춘다.
            foreach (PauseReason reason in Enum.GetValues(typeof(PauseReason)))
            {
                if (reason != PauseReason.BossDefeat && gameFlow.IsPausedFor(reason)) return false;
            }

            return true;
        }

        private void OnWaveEnemySpawned(GameObject enemy, Vector2 position)
        {
            var s = settings;
            if (s == null || enemy == null) return;
            // 엘리트는 몸 적 4종만 된다. 잡몹(표식이 IsBody=false)은 엘리트가 되지 않는다(2026-12-05). 표식이 없는 적(시험용 스포너)은 그대로 허용한다.
            var marker = enemy.GetComponent<WaveSpawnedEnemy>();
            if (marker != null && !marker.IsBody) return;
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
                gameFlow.RunResetRequested -= CancelScheduledWave;
                gameFlow.StateChanged -= OnGameStateChanged;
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
            eliteActive = withElite || eliteUnlocked;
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
            // 겹침: 진행 중인 웨이브(보스 처치 웨이브 포함)나 예약된 처치 웨이브(슬로우·대사·텀 동안, #738)가 있으면 이번 회차는 건너뛴다.
            // 보스전 중(등장 연출~전투~사망 연출, #756)에도 같다. 보스가 풀리면 다음 정상 회차부터 이어진다.
            // 건너뛴 회차는 쌓이지 않고 타이머가 다음 회차를 정상 간격으로 센다(PeriodicWaveTimer).
            var s = settings;
            // 중간 보스 처치 웨이브가 시작된 뒤에만(armed) 타이머가 흐르고, 다음 보스 등장 30초 전부터는 그 회차를 건너뛴다.
            if (s != null && periodicTimer.Tick(Time.deltaTime, canRun && periodicArmed, s.PeriodicEnabled, s.PeriodicInterval,
                    runner.IsActive || postBossScheduler.IsPending || IsBossAlive || (periodicArmed && IsBossBlackout())))
            {
                StartPeriodicWave();
            }
        }

        /// <summary>주기 웨이브를 시작한다(경고·사이렌은 보스 처치 웨이브와 같은 WaveStarted를 쓴다). 진행 중이거나 처치 웨이브 예약 중이거나 설정·스포너가 없으면 false.</summary>
        public bool StartPeriodicWave()
        {
            var s = settings;
            if (s == null || runner.IsActive || postBossScheduler.IsPending || IsBossAlive) return false; // 처치 웨이브 예약 중(#738)·보스전 중(#756)에는 주기 웨이브를 시작하지 않는다
            if (IsBossBlackout()) return false; // 다음 보스 등장 직전에는 시작하지 않는다

            eliteCount = 0;
            eliteActive = eliteUnlocked;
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
            periodicArmed = false;
            IsPeriodicWave = false;
            handledBosses.Clear();
            eliteUnlocked = false;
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
