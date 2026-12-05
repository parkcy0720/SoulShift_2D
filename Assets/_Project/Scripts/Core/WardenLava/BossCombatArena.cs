using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.WardenLava
{
    /// <summary>Temporary encounter bounds, physical barriers and world-space cues; exploration is untouched.</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class BossCombatArena : MonoBehaviour
    {
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private Vector2 arenaSize = new Vector2(50, 34);
        [SerializeField] private Vector2 inspectorArenaSize = new Vector2(40, 28);
        [SerializeField] private Sprite boundaryRock;
        [SerializeField] private Sprite boundaryPillar;
        private BossDirector director;
        private GameFlow flow;
        private PlayerStateController player;
        private GameObject boundaryRoot;
        private readonly List<BoxCollider2D> walls = new List<BoxCollider2D>();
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
            if (director != null && director.AliveCount > 0 && mapBounds != null)
            {
                var size = arenaSize;
                foreach (var actor in FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
                    if (actor.Definition != null && actor.Definition.Id == "boss.mid2" && actor.Health != null && actor.Health.IsAlive)
                    { size = inspectorArenaSize; break; }
                EnterSized(Area.width > 0 ? Area.center : player != null ? (Vector2)player.transform.position : mapBounds.ExplorationPlayableArea.center, size);
            }
        }
        private void Spawned(int index, GameObject boss)
        {
            living.Add(index); bossBodies[index] = boss;
            pendingExit = -1f; // 새 보스가 오면 대기 중이던 경계 해제는 취소한다.
            // A late Inspector arrival also contracts an already-active earlier encounter.
            if (IsActive && index == 1 && Area.size != inspectorArenaSize) Exit();
            if (!IsActive) EnterSized(player != null ? (Vector2)player.transform.position : mapBounds.ExplorationPlayableArea.center,
                index == 1 ? inspectorArenaSize : arenaSize);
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
            if (player == null) player = FindFirstObjectByType<PlayerStateController>();
            Enter(player != null ? (Vector2)player.transform.position : mapBounds.ExplorationPlayableArea.center);
        }

        public void Enter(Vector2 center) => EnterSized(center, arenaSize);

        private void EnterSized(Vector2 center, Vector2 requestedSize)
        {
            if (IsActive) return;
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            if (mapBounds == null) throw new System.InvalidOperationException("Boss arena requires MapBounds.");
            var original = mapBounds.ExplorationPlayableArea;
            var size = new Vector2(Mathf.Min(requestedSize.x, original.width), Mathf.Min(requestedSize.y, original.height));
            var min = new Vector2(Mathf.Clamp(Mathf.Round(center.x - size.x / 2), original.xMin, original.xMax - size.x),
                Mathf.Clamp(Mathf.Round(center.y - size.y / 2), original.yMin, original.yMax - size.y));
            Area = new Rect(min, size);
            var world = new Rect(min - Vector2.one * 3, size + Vector2.one * 6);
            mapBounds.SetEncounterArea(this, world, Area);
            BuildBoundary(); boundaryRoot.SetActive(true); foreach (var wall in walls) wall.enabled = true;
            IsActive = true; actorCheck = 0;
        }

        public void Exit()
        {
            pendingExit = -1f;
            if (mapBounds != null) mapBounds.ClearEncounterArea(this);
            foreach (var wall in walls) if (wall != null) wall.enabled = false;
            if (boundaryRoot != null) boundaryRoot.SetActive(false);
            IsActive = false;
        }

        private void BuildBoundary()
        {
            if (boundaryRoot != null)
            {
                boundaryRoot.SetActive(false);
                if (Application.isPlaying) Destroy(boundaryRoot); else DestroyImmediate(boundaryRoot);
            }
            walls.Clear(); boundaryRoot = new GameObject("BossArenaBoundary"); boundaryRoot.transform.SetParent(transform, false);
            var layer = LayerMask.NameToLayer("MapBoundary"); boundaryRoot.layer = layer >= 0 ? layer : 0;
            Wall(new Vector2(Area.xMin - .5f, Area.center.y), new Vector2(1, Area.height + 2));
            Wall(new Vector2(Area.xMax + .5f, Area.center.y), new Vector2(1, Area.height + 2));
            Wall(new Vector2(Area.center.x, Area.yMin - .5f), new Vector2(Area.width, 1));
            Wall(new Vector2(Area.center.x, Area.yMax + .5f), new Vector2(Area.width, 1));
            if (boundaryRock == null) return;
            for (var x = Area.xMin; x <= Area.xMax; x += 1.5f)
            {
                Marker(new Vector2(x, Area.yMin - .25f), boundaryRock, .65f);
                Marker(new Vector2(x, Area.yMax + .25f), boundaryRock, .65f);
            }
            for (var y = Area.yMin + 1; y < Area.yMax; y += 1.5f)
            {
                Marker(new Vector2(Area.xMin - .25f, y), boundaryRock, .65f);
                Marker(new Vector2(Area.xMax + .25f, y), boundaryRock, .65f);
            }
            if (boundaryPillar != null)
            {
                foreach (var corner in new[] { Area.min, new Vector2(Area.xMax, Area.yMin), Area.max, new Vector2(Area.xMin, Area.yMax) }) Marker(corner, boundaryPillar, 1);
            }
        }
        private void Wall(Vector2 center, Vector2 size)
        {
            var wall = boundaryRoot.AddComponent<BoxCollider2D>(); wall.offset = boundaryRoot.transform.InverseTransformPoint(center); wall.size = size; walls.Add(wall);
        }
        private void Marker(Vector2 point, Sprite sprite, float scale)
        {
            var go = new GameObject("Arena basalt boundary"); go.transform.SetParent(boundaryRoot.transform, false);
            go.transform.position = point; go.transform.localScale = Vector3.one * scale;
            var renderer = go.AddComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = -65;
            var reference = mapBounds.GetComponentInChildren<SpriteRenderer>();
            if (reference != null) { renderer.sharedMaterial = reference.sharedMaterial; renderer.sortingLayerID = reference.sortingLayerID; }
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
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
            // Existing off-screen enemies rejoin at the inner edge instead of getting stranded beyond the new walls.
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
