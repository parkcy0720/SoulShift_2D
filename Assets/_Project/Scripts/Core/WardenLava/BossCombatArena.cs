using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.WardenLava
{
    /// <summary>
    /// 보스전 영역. #779부터 보스전 맵 크기는 기존(탐색) 맵과 완전히 같다: 이동 범위와 카메라 범위를
    /// 탐색 맵 값 그대로 쓰고, 맵 가장자리는 기존 경계가 막으므로 보스전용 벽·경계 바위를 세우지 않는다.
    /// 보스전 동안 영역이 확정돼 있다는 사실(IsActive·Area)은 용암·발판·사냥꾼 맵이 계속 읽는다.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class BossCombatArena : MonoBehaviour
    {
        [SerializeField] private MapBounds mapBounds;
        private BossDirector director;
        private GameFlow flow;
        private PlayerStateController player;
        private readonly HashSet<int> living = new HashSet<int>();
        private bool started, bound;
        private float actorCheck;
        // 처치 대사가 있는 보스는 쓰러져 눕는 순간 대사가 먼저 떠야 하므로 경계(벽·바위)를 대사 뒤에 푼다(#693).
        // 게임 시간으로 재서 대사 정지(BossDefeat)에서는 흐르지 않는다. 임시값 0.15초는 BossMapThemeController.fieldStartDelay와 같다.
        private const float ExitAfterLyingSeconds = 0.15f;
        private readonly Dictionary<int, GameObject> bossBodies = new Dictionary<int, GameObject>();
        private float pendingExit = -1f;
        public bool IsActive { get; private set; }
        public Rect Area { get; private set; }

        private void Start() { started = true; Bind(); }
        private void OnEnable() { if (started) Bind(); }
        private void Bind()
        {
            if (bound) return;
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            director = FindFirstObjectByType<BossDirector>(); flow = GameFlow.Instance; player = FindFirstObjectByType<PlayerStateController>();
            if (director != null) { director.BossSpawned += Spawned; director.BossDefeated += Defeated; }
            if (flow != null) { flow.RunResetRequested += ResetRun; flow.StateChanged += StateChanged; }
            bound = true;
            if (director != null && director.AliveCount > 0 && mapBounds != null) EnterFullMap();
        }
        private void Spawned(int index, GameObject boss)
        {
            living.Add(index); bossBodies[index] = boss;
            pendingExit = -1f; // 새 보스가 오면 대기 중이던 경계 해제는 취소한다.
            if (!IsActive) EnterFullMap();
            if (boss != null) KeepInside(boss.transform, 1.6f);
        }
        private void Defeated(int index, int coin, int hp)
        {
            living.Remove(index);
            bossBodies.TryGetValue(index, out var body); bossBodies.Remove(index);
            if (!(director != null ? director.AliveCount == 0 : living.Count == 0)) return;
            var delay = ExitDelayFor(index, body);
            if (delay > 0f && IsActive) pendingExit = delay; else Exit();
        }

        // 처치 대사가 나올 보스면 눕는 순간까지 남은 사망 클립 시간 + 여유(게임 시간), 아니면 0(즉시).
        private static float ExitDelayFor(int index, GameObject body)
        {
            if (body == null || !GameSettings.StoryPlaybackAllowed || BossArrivalDialogue.DefeatTotalSeconds(index) <= 0f) return 0f;
            var death = body.GetComponent<BossDeathSequence>();
            return death == null ? 0f : Mathf.Max(0f, death.ClipSeconds - death.ElapsedSeconds) + ExitAfterLyingSeconds;
        }
        private void StateChanged(GameState from, GameState to)
        {
            // #781: 게임 오버·클리어 때는 맵을 그대로 두고 그 위에 창만 띄운다. 초기화는 다시 시작(RunResetRequested)과 타이틀(Start)에서 한다.
            if (to == GameState.Start) ResetRun();
        }
        private void ResetRun() { living.Clear(); bossBodies.Clear(); pendingExit = -1f; Exit(); Area = default; }

        /// <summary>보스 영역이 아직 확정되지 않았다면 지금 확정한다. 이벤트 구독 순서와 무관하게 용암 등이 확정된 영역을 읽게 한다.</summary>
        public void EnsureEncounter()
        {
            if (IsActive) return;
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            if (mapBounds == null) return;
            EnterFullMap();
        }

        /// <summary>보스전 영역을 확정한다. center는 예전 축소 영역의 중심이었고, 지금은 맵 전체를 쓰므로 쓰지 않는다.</summary>
        public void Enter(Vector2 center) => EnterFullMap();

        // #779: 보스전 맵 = 기존 맵. 이동 범위·카메라 범위 모두 탐색 맵 값 그대로.
        private void EnterFullMap()
        {
            if (IsActive) return;
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            if (mapBounds == null) throw new System.InvalidOperationException("Boss arena requires MapBounds.");
            Area = mapBounds.ExplorationPlayableArea;
            mapBounds.SetEncounterArea(this, mapBounds.ExplorationWorldArea, Area);
            IsActive = true; actorCheck = 0;
        }

        public void Exit()
        {
            pendingExit = -1f;
            if (mapBounds != null) mapBounds.ClearEncounterArea(this);
            IsActive = false;
        }

        private void LateUpdate()
        {
            if (!IsActive || flow != null && !flow.IsPlaying || Time.timeScale <= 0) return;
            if (pendingExit >= 0f)
            {
                pendingExit -= Time.deltaTime;
                if (pendingExit < 0f)
                {
                    pendingExit = -1f;
                    if (director == null || director.AliveCount == 0) { Exit(); return; }
                }
            }
            if (player != null) KeepInside(player.transform, .4f);
            actorCheck -= Time.deltaTime; if (actorCheck > 0) return; actorCheck = .25f;
            // 맵 밖으로 밀려난 적이 있으면 안쪽 가장자리로 되돌린다.
            foreach (var actor in FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
                if (actor.Health != null && actor.Health.IsAlive) KeepInside(actor.transform, actor.Definition != null && actor.Definition.Id.StartsWith("boss.") ? 1.6f : .4f);
        }
        private void KeepInside(Transform actor, float radius)
        {
            var position = (Vector2)actor.position;
            var clamped = mapBounds.ClampToPlayable(position, radius + .1f);
            if ((position - clamped).sqrMagnitude < .0001f) return;
            var mask = LayerMask.GetMask("Obstacle", "MapBoundary");
            // Relocation happens only on contraction/out-of-bounds recovery, never through normal movement.
            for (var ring = 0; ring < 12; ring++) for (var n = 0; n < 12; n++)
            {
                var angle = n * Mathf.PI / 6;
                var candidate = mapBounds.ClampToPlayable(clamped + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ring * .5f, radius + .1f);
                if (Physics2D.OverlapCircle(candidate, radius, mask) != null) continue;
                var body = actor.GetComponent<Rigidbody2D>();
                if (body != null) body.position = candidate; else actor.position = new Vector3(candidate.x, candidate.y, actor.position.z);
                return;
            }
        }
        private void OnDisable()
        {
            if (director != null) { director.BossSpawned -= Spawned; director.BossDefeated -= Defeated; }
            if (flow != null) { flow.RunResetRequested -= ResetRun; flow.StateChanged -= StateChanged; }
            bound = false; living.Clear(); Exit();
        }
    }
}
