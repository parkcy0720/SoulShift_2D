using System;
using SoulShift.InspectorMap;
using SoulShift.WaveEvent;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 영혼 감찰관 발판 웨이브(#683). 감찰관 전투에서 플레이어가 발판을 밟으면 5초 동안 웨이브 적을 만든다.
    /// 정규 웨이브(WaveEventController)와 따로 움직이며 WaveEventController.WaveStarted를 부르지 않는다
    /// (#714 경고 화면은 정규 웨이브에서만 뜬다). 대신 PlateWaveStarted/PlateWaveEnded를 쓴다.
    /// 시간·생성은 WaveEventRunner와 SpawnDirectorWaveSpawner(공개 API)를 그대로 쓰므로 일시정지·보스 등장 연출 중 정지 규칙도 같다.
    /// 규칙: 진행 중 추가 발판은 무시(연장 없음), 끝난 뒤 plateWaveCooldown이 지나야 재발동, 정규 웨이브 중에는 시작하지 않고
    /// 발판 웨이브 중 정규 웨이브가 시작되면 발판 웨이브를 끊는다(동시에 최대 1개). 소울 헌터(최종 보스) 발판에서는 발동하지 않는다.
    /// </summary>
    public sealed class PlateWaveController : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlateWaveSettings settings;

        [Tooltip("사방 생성의 중심(플레이어). 비우면 Player 태그 오브젝트를 찾는다.")]
        [SerializeField] private Transform center;

        [Tooltip("IWaveEnemySpawner를 구현한 컴포넌트(SpawnDirectorWaveSpawner).")]
        [SerializeField] private MonoBehaviour spawnerBehaviour;

        [Tooltip("발판 밟음 이벤트를 주는 감찰관 맵. 비우면 Scene에서 찾는다.")]
        [SerializeField] private InspectorObservationMap plateMap;

        [Tooltip("정규 웨이브 컨트롤러. 비우면 Scene에서 찾는다(겹침 방지용).")]
        [SerializeField] private WaveEventController regularWave;

        private WaveEventRunner runner;
        private WaveEventSettings runnerSettings;
        private InspectorObservationMap subscribedMap;
        private IWaveEnemySpawner injectedSpawner;
        private float cooldownRemaining;

        public bool IsActive => runner != null && runner.IsActive;
        public int SpawnedCount => runner != null ? runner.SpawnedCount : 0;
        public float CooldownRemaining => cooldownRemaining;

        /// <summary>발판 웨이브가 시작될 때. 구독자가 없어도 안전하다.</summary>
        public event Action PlateWaveStarted;

        /// <summary>발판 웨이브가 시간이 다 돼, 감찰관 전투 종료로, 또는 정규 웨이브에 밀려 끝날 때.</summary>
        public event Action PlateWaveEnded;

        private IWaveEnemySpawner Spawner => injectedSpawner ?? spawnerBehaviour as IWaveEnemySpawner;

        public void SetSpawner(IWaveEnemySpawner value) => injectedSpawner = value;

        private void Awake()
        {
            runner = new WaveEventRunner(() => runnerSettings, ResolveCenter, () => Spawner);
            runner.WaveEnded += FinishWave;
            if (gameFlow != null) gameFlow.RunResetRequested += OnRunResetRequested;
        }

        private void OnEnable() => SubscribeMap();
        private void Start() => SubscribeMap();
        private void OnDisable() => UnsubscribeMap();

        private void OnDestroy()
        {
            UnsubscribeMap();
            if (gameFlow != null) gameFlow.RunResetRequested -= OnRunResetRequested;
        }

        private void SubscribeMap()
        {
            if (plateMap == null) plateMap = FindFirstObjectByType<InspectorObservationMap>(FindObjectsInactive.Include);
            if (plateMap == null || subscribedMap == plateMap) return;
            UnsubscribeMap();
            subscribedMap = plateMap;
            subscribedMap.PlateStepped += OnPlateStepped;
        }

        private void UnsubscribeMap()
        {
            if (subscribedMap != null) subscribedMap.PlateStepped -= OnPlateStepped;
            subscribedMap = null;
        }

        private void OnPlateStepped(Vector2 at)
        {
            if (plateMap != null && plateMap.IsActive) return; // 소울 헌터 발판: 감찰관 전투가 아니다.
            if (regularWave == null) regularWave = FindFirstObjectByType<WaveEventController>();
            if (!PlateWaveRules.CanStart(IsActive, cooldownRemaining, regularWave != null && regularWave.IsActive)) return;
            StartPlateWave();
        }

        /// <summary>발판 웨이브를 시작한다. 설정·스포너가 없거나 이미 진행 중이면 false.</summary>
        public bool StartPlateWave()
        {
            if (runner.IsActive || settings == null) return false;
            runnerSettings = settings.BuildRunnerSettings();
            if (!runner.Start()) return false;
            PlateWaveStarted?.Invoke();
            return true;
        }

        private void FinishWave()
        {
            cooldownRemaining = settings != null ? settings.PlateWaveCooldown : 0f;
            PlateWaveEnded?.Invoke();
        }

        private void CancelWave()
        {
            if (!runner.IsActive) return;
            runner.Reset();
            FinishWave();
        }

        private void Update()
        {
            if (subscribedMap == null) SubscribeMap(); // 감찰관 맵이 더 늦게 만들어지는 Scene 대응
            var playing = gameFlow != null && gameFlow.IsPlaying;
            if (runner.IsActive)
            {
                // 정규 웨이브가 시작됐거나 감찰관 전투(발판)가 끝났으면 끊는다.
                if (regularWave != null && regularWave.IsActive || plateMap != null && !plateMap.IsActive && plateMap.PlateCount == 0)
                {
                    CancelWave();
                    return;
                }
            }
            else if (playing && cooldownRemaining > 0f)
            {
                cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
            }

            runner.Tick(Time.deltaTime, playing && IsSpawnerAvailable());
        }

        private bool IsSpawnerAvailable() => !(Spawner is IWaveSpawnAvailability gate) || gate.IsSpawnAvailable;

        private void OnRunResetRequested()
        {
            runner.Reset();
            cooldownRemaining = 0f;
        }

        private Vector2 ResolveCenter()
        {
            if (center == null)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) center = player.transform;
            }

            return center != null ? (Vector2)center.position : Vector2.zero;
        }
    }
}
