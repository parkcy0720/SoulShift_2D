using System;
using SoulShift.WaveEvent;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 웨이브 이벤트 컴포넌트(#629). 첫 번째 보스 처치 후 몬스터가 사방에서 몰려온다.
    /// 시간·생성은 <see cref="WaveEventRunner"/>가 맡고, 이 컴포넌트는 GameFlow(재생 여부·재시작)와 연결만 한다.
    /// 실제 생성은 IWaveEnemySpawner(SpawnDirector 어댑터, SpawnEnemyAt 도입 후)로 한다. Core 파일은 수정하지 않는다.
    /// </summary>
    public sealed class WaveEventController : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private WaveEventSettings settings;

        [Tooltip("사방 생성의 중심(플레이어). 비우면 Player 태그 오브젝트를 찾는다.")]
        [SerializeField] private Transform center;

        [Tooltip("IWaveEnemySpawner를 구현한 컴포넌트(SpawnDirector 어댑터). 어댑터 단계에서 연결한다.")]
        [SerializeField] private MonoBehaviour spawnerBehaviour;

        private WaveEventRunner runner;
        private IWaveEnemySpawner injectedSpawner;
        private bool subscribed;

        public bool IsActive => runner != null && runner.IsActive;
        public int SpawnedCount => runner != null ? runner.SpawnedCount : 0;

        /// <summary>웨이브가 시작될 때(영혼 혼잣말 등 #650이 구독).</summary>
        public event Action WaveStarted;

        /// <summary>웨이브가 시간이 다 돼 끝날 때.</summary>
        public event Action WaveEnded;

        private IWaveEnemySpawner Spawner => injectedSpawner ?? spawnerBehaviour as IWaveEnemySpawner;

        /// <summary>코드·시험에서 스포너를 직접 넣는다.</summary>
        public void SetSpawner(IWaveEnemySpawner value) => injectedSpawner = value;

        private void Awake()
        {
            runner = new WaveEventRunner(() => settings, ResolveCenter, () => Spawner);
            runner.WaveStarted += () => WaveStarted?.Invoke();
            runner.WaveEnded += () => WaveEnded?.Invoke();

            if (gameFlow != null)
            {
                gameFlow.RunResetRequested += OnRunResetRequested;
                subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (subscribed && gameFlow != null)
            {
                gameFlow.RunResetRequested -= OnRunResetRequested;
            }
        }

        /// <summary>웨이브를 시작한다. 이미 진행 중이거나 설정·스포너가 없으면 false.</summary>
        public bool StartWave()
        {
            if (runner.Start())
            {
                return true;
            }

            if (!runner.IsActive)
            {
                Debug.LogWarning("[WaveEventController] 시작하지 못했습니다. settings와 스포너 연결을 확인하세요.", this);
            }

            return false;
        }

        // SpawnDirector와 같은 기준: PLAY일 때만 시간이 흐르고, Pause(메뉴·상점·상자 선택 등)에서는 멈춘다.
        private void Update() => runner.Tick(Time.deltaTime, gameFlow != null && gameFlow.IsPlaying);

        private void OnRunResetRequested() => runner.Reset();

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
