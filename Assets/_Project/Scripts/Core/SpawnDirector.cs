using System;
using System.Collections.Generic;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 진행 시간 구간에 따라 일반 적을 카메라 밖·맵 경계 안 유효 위치에 생성한다(FR-E02, FR-E03).
    /// 보스 등장과 무관하게 계속 생성한다(FR-B04). 적의 행동·사망·시체는 B 담당 컴포넌트가 처리한다.
    /// </summary>
    // A boss time reached this frame may suspend spawning before this Update runs.
    [DefaultExecutionOrder(10)]
    public class SpawnDirector : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private RunClock runClock;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private SpawnSettings settings;

        [Tooltip("화면 밖 판정 기준 카메라. 비우면 Main Camera를 쓴다.")]
        [SerializeField] private Camera viewCamera;

        [Tooltip("생성한 적을 모아 둘 부모. 비우면 Scene 최상단에 만든다.")]
        [SerializeField] private Transform enemyParent;

        [Tooltip("새 런(재시작)에서 이 Director가 만든 적과 남은 시체를 지운다(FR-G07).")]
        [SerializeField] private bool clearOnRunReset = true;

        // 이 Director가 만든 적. 파괴된 항목은 셀 때 정리한다.
        private readonly List<GameObject> spawned = new List<GameObject>();

        // 탐지 범위 경고를 이미 남긴 적 Prefab. 같은 경고를 반복하지 않는다.
        private readonly HashSet<GameObject> rangeWarned = new HashSet<GameObject>();

        private bool subscribed;
        private bool ready;
        private bool cameraWarned;
        private float timer;
        private int phaseIndex = -1;

        // 몸 적 비율 섞기(#631): 지금 쓰는 몫과 그 몫을 뽑은 구간·주기. 구간이나 주기가 바뀌면 다시 뽑는다.
        private float[] mixShares;
        private int mixPhase = -1;
        private int mixPeriod = -1;

        /// <summary>현재 구간 번호(0부터). 아직 시작 전이면 -1.</summary>
        public int PhaseIndex => phaseIndex;

        /// <summary>지금 쓰는 몸 적 몫(SpawnSettings 구간의 enemies와 같은 순서, 섞는 항목 합 1). 섞지 않으면 null. 확인·디버그용.</summary>
        public IReadOnlyList<float> MixShares => mixShares;

        /// <summary>몸 적 몫을 새로 나눈 뒤 호출된다(구간 번호, 주기 번호). 확인·디버그용.</summary>
        public event Action<int, int> MixRolled;

        /// <summary>적을 하나 생성한 뒤 호출된다. 확인·디버그용.</summary>
        public event Action<GameObject> EnemySpawned;

        // 초기화 요청은 컴포넌트가 꺼져 있어도 받아야 한다. 꺼진 동안 새 런이 시작되면 이전 런의 적·시체·구간이 남기 때문이다.
        // 그래서 OnEnable/OnDisable이 아니라 생성~파괴 동안 구독을 유지한다(RunClock과 같은 방식). 같은 런에서 껐다 켜는 것만으로는 정리하지 않는다.
        private void Awake()
        {
            if (gameFlow == null)
            {
                return;
            }

            gameFlow.RunResetRequested += OnRunResetRequested;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (!subscribed)
            {
                return;
            }

            subscribed = false;
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested -= OnRunResetRequested;
            }
        }

        private void OnEnable()
        {
            ready = HasRequiredReferences();
        }

        // 카메라는 늦게 생기는 Scene도 있어 여기서 검사하지 않고 Update에서 다시 찾는다(TryResolveCamera).
        private bool HasRequiredReferences()
        {
            var missing = new List<string>();
            if (gameFlow == null) missing.Add(nameof(gameFlow));
            if (runClock == null) missing.Add(nameof(runClock));
            if (mapBounds == null) missing.Add(nameof(mapBounds));
            if (settings == null) missing.Add(nameof(settings));

            if (missing.Count == 0)
            {
                return true;
            }

            Debug.LogError($"[SpawnDirector] Inspector 참조가 없습니다: {string.Join(", ", missing)}", this);
            return false;
        }

        // 지정한 카메라가 없으면 Main Camera를 찾는다. 찾을 때까지 생성하지 않고, 경고는 한 번만 남긴다.
        private bool TryResolveCamera()
        {
            if (viewCamera != null)
            {
                return true;
            }

            viewCamera = Camera.main;
            if (viewCamera != null)
            {
                return true;
            }

            if (!cameraWarned)
            {
                cameraWarned = true;
                Debug.LogWarning("[SpawnDirector] 카메라를 찾지 못해 생성을 미룹니다. viewCamera를 연결하거나 Main Camera 태그를 확인하세요.", this);
            }

            return false;
        }

        private void Update()
        {
            // PLAY가 아니면 생성하지 않는다(FR-G03). Pause 사유와 무관하게 IsPlaying 하나로 판단한다.
            if (!ready || !gameFlow.IsPlaying || !TryResolveCamera())
            {
                return;
            }

            var index = settings.GetPhaseIndex(runClock.Elapsed);
            if (index < 0)
            {
                return;
            }

            if (index != phaseIndex)
            {
                phaseIndex = index;
                var p = settings.GetPhase(index);
                Debug.Log($"[SpawnDirector] 구간 {index} 시작 ({RunClock.FormatTime(p.startTime)}): 간격 {p.spawnInterval}초, 최대 {p.maxAlive}마리", this);
            }

            var phase = settings.GetPhase(phaseIndex);
            timer += Time.deltaTime;
            if (timer < phase.spawnInterval)
            {
                return;
            }

            // 프레임이 길어도 한 번에 몰아서 만들지 않도록 남은 시간은 한 간격까지만 넘긴다.
            timer = Mathf.Min(timer - phase.spawnInterval, phase.spawnInterval);

            if (CountAlive() >= phase.maxAlive)
            {
                return;
            }

            TrySpawn(phaseIndex, phase);
        }

        // 구간이나 섞기 주기가 바뀌었으면 몸 적 몫을 다시 나눈다(#631). 일반 생성과 웨이브 생성이 같은 몫을 쓴다.
        private void EnsureMix(int index, SpawnSettings.Phase phase)
        {
            var period = settings.GetShufflePeriod(runClock.Elapsed);
            if (index == mixPhase && period == mixPeriod) return;
            mixPhase = index;
            mixPeriod = period;
            mixShares = period < 0 ? null : SpawnSettings.RollShares(phase, () => UnityEngine.Random.value, settings.MinShuffleShare);
            MixRolled?.Invoke(index, period);
        }

        /// <summary>살아 있는 적 수. 시체(사망한 적)는 세지 않는다.</summary>
        public int CountAlive()
        {
            var alive = 0;
            for (var i = spawned.Count - 1; i >= 0; i--)
            {
                var enemy = spawned[i];
                if (enemy == null)
                {
                    spawned.RemoveAt(i);
                    continue;
                }

                if (enemy.GetComponent<WaveSpawnedEnemy>() != null) continue; // 웨이브(#629) 적은 일반 생성 마릿수에서 제외

                var health = enemy.GetComponent<EnemyHealth>();
                if (health == null || health.IsAlive)
                {
                    alive++;
                }
            }

            return alive;
        }

        private bool TrySpawn(int index, SpawnSettings.Phase phase)
        {
            EnsureMix(index, phase);
            var prefab = SpawnSettings.PickEnemy(phase, UnityEngine.Random.value, mixShares);
            if (prefab == null)
            {
                return false;
            }

            if (!TryFindSpawnPosition(out var position))
            {
                return false;
            }

            CreateEnemy(prefab, position, phase);
            return true;
        }

        /// <summary>
        /// 지정 위치에 현재 구간의 적 1마리를 만든다(웨이브 이벤트 #629). 간격 타이머·최대 마릿수는 무시한다.
        /// 프리팹 선택·난이도 배율·새 런 정리 대상 등록은 일반 생성과 같다. 위치 검사는 호출한 쪽이 한다(IsValidSpawnPosition).
        /// 아직 구간이 없거나 준비가 안 됐으면 null.
        /// </summary>
        public GameObject SpawnEnemyAt(Vector2 position) => SpawnEnemyAtCore(position, false, false, out _);

        /// <summary>
        /// SpawnEnemyAt과 같되, skipBodies가 true면 뽑힌 적이 몸 적 4종(shuffleShare 항목)일 때 만들지 않고 null을 돌려준다(잡몹으로 바꿔 만들지 않는다).
        /// pickedBody는 뽑힌 적이 4종인지(웨이브 4종 상한용, 만들지 않았어도 값이 채워진다).
        /// </summary>
        public GameObject SpawnEnemyAt(Vector2 position, bool skipBodies, out bool pickedBody) => SpawnEnemyAtCore(position, false, skipBodies, out pickedBody);

        /// <summary>현재 구간의 잡몹(shuffleShare가 꺼진 항목)만 뽑아 1마리 만든다(발판 웨이브, 2026-12-05). 고를 잡몹이 없으면 null.</summary>
        public GameObject SpawnMobAt(Vector2 position) => SpawnEnemyAtCore(position, true, false, out _);

        private GameObject SpawnEnemyAtCore(Vector2 position, bool mobsOnly, bool skipBodies, out bool pickedBody)
        {
            pickedBody = false;
            // 보스 등장 연출이 이 컴포넌트를 꺼 둔 동안은 만들지 않는다(연출이 기존 적을 정리한 뒤 적이 생기지 않게).
            if (!isActiveAndEnabled || !ready || !TryResolveCamera())
            {
                return null;
            }

            var index = settings.GetPhaseIndex(runClock.Elapsed);
            if (index < 0)
            {
                return null;
            }

            var phase = settings.GetPhase(index);
            EnsureMix(index, phase);
            var picked = SpawnSettings.PickEnemyIndex(phase, UnityEngine.Random.value, mixShares, mobsOnly);
            if (picked < 0 || phase.enemies[picked].prefab == null)
            {
                return null;
            }

            pickedBody = phase.enemies[picked].shuffleShare;
            if (pickedBody && skipBodies)
            {
                return null;
            }

            return CreateEnemy(phase.enemies[picked].prefab, position, phase);
        }

        // 일반 생성(TrySpawn)과 SpawnEnemyAt이 같이 쓰는 생성 부분.
        private GameObject CreateEnemy(GameObject prefab, Vector2 position, SpawnSettings.Phase phase)
        {
            WarnIfOutsideDetection(prefab);

            var enemy = Instantiate(prefab, position, Quaternion.identity, enemyParent);
            ApplyDifficulty(enemy, phase, runClock.Elapsed);
            spawned.Add(enemy);
            EnemySpawned?.Invoke(enemy);
            return enemy;
        }

        /// <summary>화면 중심(플레이어)에서 가장 가까운 생성 위치까지의 거리. 화면 반높이·반너비 중 짧은 쪽 + 여유선.</summary>
        public float GetMinSpawnDistance()
        {
            var view = GetCameraRect();
            return Mathf.Min(view.width, view.height) / 2f + settings.OffscreenMargin;
        }

        // 구간 배율과 분당 선형 배율(SpawnSettings)을 곱해 B의 ApplyDifficulty로 이 개체에만 적용한다(원본 EnemyDefinition은 그대로).
        // 생성 순간의 진행 시간 기준이라 이미 살아 있는 적은 바뀌지 않는다.
        // Instantiate 안에서 Awake가 정의를 적용한 직후라 체력 배율이 최대·현재 체력에 함께 반영된다.
        private void ApplyDifficulty(GameObject enemy, SpawnSettings.Phase phase, float elapsed)
        {
            var lifecycle = enemy.GetComponent<EnemyLifecycle2D>();
            var health = settings.GetHealthMultiplier(phase, elapsed);
            var damage = settings.GetDamageMultiplier(phase, elapsed);
            if (lifecycle == null || lifecycle.ApplyDifficulty(health, damage))
            {
                return;
            }

            Debug.LogWarning(
                $"[SpawnDirector] {enemy.name}: 난이도 배율(체력 {health}, 공격력 {damage})을 적용하지 못했습니다.", this);
        }

        // 생성 위치가 적 탐지 범위보다 멀면 적이 제자리에 멈춰 다가오지 않는다.
        // "생성 즉시 추적" 정책은 B가 EnemyDefinition.AlwaysChase로 구현했으므로(#67), 이 옵션이 꺼진 적만 알린다.
        private void WarnIfOutsideDetection(GameObject prefab)
        {
            if (!rangeWarned.Add(prefab))
            {
                return;
            }

            var lifecycle = prefab.GetComponent<EnemyLifecycle2D>();
            var definition = lifecycle != null ? lifecycle.Definition : null;
            if (definition == null || definition.AlwaysChase)
            {
                return;
            }

            var minDistance = GetMinSpawnDistance();
            if (minDistance > definition.DetectionRange)
            {
                Debug.LogWarning(
                    $"[SpawnDirector] {prefab.name}: 최소 생성 거리 {minDistance:0.0}이 탐지 범위 {definition.DetectionRange:0.0}보다 멀어 " +
                    "플레이어가 다가가기 전까지 적이 움직이지 않을 수 있습니다. EnemyDefinition의 AlwaysChase를 확인하세요.", this);
            }
        }

        /// <summary>
        /// 카메라 화면을 둘러싼 띠 안에서 무작위 위치를 고른다.
        /// 맵 이동 가능 범위 안이고 장애물·경계와 겹치지 않는 첫 위치를 쓴다.
        /// </summary>
        public bool TryFindSpawnPosition(out Vector2 position)
        {
            var view = GetCameraRect();
            var playable = mapBounds.PlayableArea;
            var mask = settings.BlockingLayers;

            for (var attempt = 0; attempt < settings.MaxPositionAttempts; attempt++)
            {
                var candidate = RandomPointInBand(view, settings.OffscreenMargin, settings.SpawnBandWidth);
                if (!IsValidSpawnPosition(candidate, view, playable, mask))
                {
                    continue;
                }

                position = candidate;
                return true;
            }

            position = default;
            return false;
        }

        /// <summary>생성 위치 규칙(FR-E02). 테스트에서도 같은 규칙으로 확인한다.</summary>
        public bool IsValidSpawnPosition(Vector2 candidate, Rect view, Rect playable, LayerMask mask)
        {
            // 화면 안(여유선 포함)이면 생성 모습이 보이므로 제외한다.
            var margin = settings.OffscreenMargin;
            var visible = new Rect(view.xMin - margin, view.yMin - margin, view.width + margin * 2f, view.height + margin * 2f);
            if (visible.Contains(candidate))
            {
                return false;
            }

            // 경계 충돌체에 걸리지 않게 반경만큼 안쪽이어야 한다.
            var radius = settings.ClearanceRadius;
            var inner = new Rect(playable.xMin + radius, playable.yMin + radius, playable.width - radius * 2f, playable.height - radius * 2f);
            if (!inner.Contains(candidate))
            {
                return false;
            }

            return Physics2D.OverlapCircle(candidate, radius, mask) == null;
        }

        /// <summary>정사영 카메라가 지금 비추는 월드 범위.</summary>
        public Rect GetCameraRect()
        {
            var height = viewCamera.orthographicSize * 2f;
            var width = height * viewCamera.aspect;
            var center = (Vector2)viewCamera.transform.position;
            return new Rect(center.x - width / 2f, center.y - height / 2f, width, height);
        }

        // 화면 바깥 여유선(margin)에서 band만큼 더 바깥까지의 사각 띠에서 한 점을 고른다.
        private static Vector2 RandomPointInBand(Rect view, float margin, float band)
        {
            var inner = new Rect(view.xMin - margin, view.yMin - margin, view.width + margin * 2f, view.height + margin * 2f);
            var outer = new Rect(inner.xMin - band, inner.yMin - band, inner.width + band * 2f, inner.height + band * 2f);

            // 띠를 위·아래·왼쪽·오른쪽 네 조각으로 나눠 넓이에 비례해 고른다.
            var top = new Rect(outer.xMin, inner.yMax, outer.width, band);
            var bottom = new Rect(outer.xMin, outer.yMin, outer.width, band);
            var left = new Rect(outer.xMin, inner.yMin, band, inner.height);
            var right = new Rect(inner.xMax, inner.yMin, band, inner.height);

            var areas = new[] { top, bottom, left, right };
            var total = 0f;
            foreach (var r in areas) total += r.width * r.height;

            var pick = UnityEngine.Random.value * total;
            foreach (var r in areas)
            {
                pick -= r.width * r.height;
                if (pick <= 0f)
                {
                    return new Vector2(UnityEngine.Random.Range(r.xMin, r.xMax), UnityEngine.Random.Range(r.yMin, r.yMax));
                }
            }

            return new Vector2(UnityEngine.Random.Range(right.xMin, right.xMax), UnityEngine.Random.Range(right.yMin, right.yMax));
        }

        // 새 런 직전(시간 정지 중)에 이전 런의 적·시체를 지우고 처음 구간부터 다시 센다.
        private void OnRunResetRequested()
        {
            timer = 0f;
            phaseIndex = -1;
            mixShares = null;
            mixPhase = -1;
            mixPeriod = -1;

            if (!clearOnRunReset)
            {
                return;
            }

            foreach (var enemy in spawned)
            {
                if (enemy != null)
                {
                    Destroy(enemy);
                }
            }

            spawned.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            if (settings == null || viewCamera == null)
            {
                return;
            }

            var view = GetCameraRect();
            var m = settings.OffscreenMargin;
            var b = settings.SpawnBandWidth;
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(view.center, new Vector3(view.width + m * 2f, view.height + m * 2f));
            Gizmos.DrawWireCube(view.center, new Vector3(view.width + (m + b) * 2f, view.height + (m + b) * 2f));
        }
    }
}
