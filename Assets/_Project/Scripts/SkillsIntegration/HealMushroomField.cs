using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>
    /// 회복 버섯(#561): 맵에 무작위로 20개를 놓고, 플레이어가 직접 닿으면 기존 체력 물약과 같은 양을 회복한다.
    /// 먹힌 버섯마다 30초 뒤 다른 무작위 위치에 다시 놓인다. 자석 효과는 없다.
    /// 회복·상한·"영혼이거나 최대 HP면 소비하지 않음"은 A의 PlayerPotionReceiver(PotionReceiver)가 정하므로,
    /// 받아들이지 않으면 버섯은 그대로 남는다. 획득 연출은 물약과 같은 DropCollectionFeedback을 재사용한다.
    /// 개수·재생성 규칙은 HealMushroomPlan, 위치 선택과 판정만 여기서 한다.
    /// 시간은 Time.deltaTime으로만 흐르고 정지·일시정지·게임 오버 중에는 멈춘다. 새 런 시작·비활성에서 모두 지운다.
    /// 그림은 기존 장식 버섯 프리팹(orange_mushrooms)을 그대로 쓴다(신규 에셋 없음).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HealMushroomField : MonoBehaviour
    {
        [Header("회복 버섯 (승인된 시험값 — 플레이테스트 후 조정)")]
        [SerializeField, Tooltip("기존 장식 버섯 프리팹(Prefabs/Map/Props/orange_mushrooms). 충돌체가 없는 그림이다.")]
        private GameObject mushroomPrefab;
        [SerializeField, Tooltip("기존 체력 물약 정의(Drop_Potion). 회복량은 이 정의의 값을 그대로 쓴다.")]
        private DropDefinition healing;
        [SerializeField, Min(1)] private int count = 20;
        [SerializeField, Min(0.1f), Tooltip("먹힌 뒤 다시 놓일 때까지의 시간(초).")] private float respawnSeconds = 30f;
        [SerializeField, Min(0.05f), Tooltip("플레이어 중심에서 버섯까지 이 거리 이하로 닿으면 먹는다(월드 유닛).")]
        private float pickupRadius = 0.6f;

        [Header("배치")]
        [SerializeField, Min(0f), Tooltip("이동 가능 영역 가장자리에서 이만큼 안쪽에만 놓는다.")] private float edgeMargin = 1f;
        [SerializeField, Min(0f), Tooltip("막는 소품·맵 경계에서 이만큼 떨어뜨린다.")] private float obstacleClearance = 0.8f;
        [SerializeField, Min(0f), Tooltip("버섯끼리 이 거리 이상 떨어뜨린다.")] private float minSpacing = 2f;
        [SerializeField, Min(1)] private int placementAttempts = 40;
        [SerializeField, Min(0.1f), Tooltip("자리를 못 찾았을 때 다시 시도하기까지의 시간(초).")] private float retrySeconds = 1f;
        [SerializeField, Tooltip("0이면 Obstacle·MapBoundary 레이어(몹 생성과 같은 기준).")] private LayerMask blockingLayers;

        [Header("연결 (비우면 실행 중에 Scene에서 찾는다)")]
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private PotionReceiver potionReceiver;
        [SerializeField] private DropCollectionSource collectionSource;
        [SerializeField] private DropCollectionFeedback feedback;

        private readonly List<GameObject> mushrooms = new List<GameObject>(24);
        private readonly Collider2D[] overlaps = new Collider2D[4];
        private HealMushroomPlan plan;
        private Transform container;
        private GameFlow subscribedFlow;
        private bool running;

        /// <summary>지금 맵에 놓인 회복 버섯 수.</summary>
        public int LiveCount
        {
            get
            {
                mushrooms.RemoveAll(m => m == null);
                return mushrooms.Count;
            }
        }

        /// <summary>재생성을 기다리는 버섯 수.</summary>
        public int WaitingCount => plan != null ? plan.Waiting : 0;

        public bool IsRunning => running;

        /// <summary>놓인 버섯의 월드 위치(읽기 전용 복사본).</summary>
        public List<Vector2> Positions()
        {
            var result = new List<Vector2>(mushrooms.Count);
            foreach (var mushroom in mushrooms)
                if (mushroom != null) result.Add(mushroom.transform.position);
            return result;
        }

        private void OnEnable() => Bind();

        private void Start() => Bind();

        private void OnDisable()
        {
            Unbind();
            ClearAll();
        }

        private void OnDestroy()
        {
            Unbind();
            ClearAll();
        }

        private void Bind()
        {
            var flow = gameFlow != null ? gameFlow : GameFlow.Instance;
            if (flow == null || subscribedFlow == flow) return;
            Unbind();
            subscribedFlow = flow;
            subscribedFlow.RunResetRequested += StartRun;
        }

        private void Unbind()
        {
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= StartRun;
            subscribedFlow = null;
        }

        /// <summary>새 런: 이전 버섯을 모두 지우고 count개를 새로 놓는다. 자리가 아직 없으면 다음 프레임부터 놓는다.</summary>
        public void StartRun()
        {
            ClearAll();
            plan = new HealMushroomPlan(count, respawnSeconds);
            plan.StartRun();
            running = true;
        }

        private void ClearAll()
        {
            for (var i = mushrooms.Count - 1; i >= 0; i--)
                if (mushrooms[i] != null) Destroy(mushrooms[i]);
            mushrooms.Clear();
            plan?.Clear();
            running = false;
        }

        private void Update()
        {
            if (!running || plan == null || !CanSimulate()) return;

            var ready = plan.Tick(Time.deltaTime);
            if (ready > 0 || LiveCount < plan.Live) PlaceMissing();
            CollectTouching();
        }

        private bool CanSimulate()
        {
            Bind();
            return subscribedFlow != null && subscribedFlow.isActiveAndEnabled && subscribedFlow.IsPlaying
                && Time.timeScale > 0f && !PlayerPauseRule.IsPlayerControlLocked();
        }

        // 놓여야 하는데 아직 없는 만큼 놓는다. 자리를 못 찾으면 잠시 뒤 다시 시도하도록 되돌린다.
        private void PlaceMissing()
        {
            var missing = plan.Live - LiveCount;
            var failed = 0;
            for (var i = 0; i < missing; i++)
                if (!TryPlace()) failed++;
            if (failed > 0) plan.Defer(failed, retrySeconds);
        }

        private bool TryPlace()
        {
            if (mushroomPrefab == null || !ResolveMap()) return false;
            var area = mapBounds.PlayableArea;
            var inner = Rect.MinMaxRect(area.xMin + edgeMargin, area.yMin + edgeMargin,
                area.xMax - edgeMargin, area.yMax - edgeMargin);
            if (inner.width <= 0f || inner.height <= 0f) inner = area;

            var layers = blockingLayers.value != 0 ? blockingLayers : (LayerMask)LayerMask.GetMask("Obstacle", "MapBoundary");
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = layers, useTriggers = false };
            for (var attempt = 0; attempt < placementAttempts; attempt++)
            {
                var point = new Vector2(Random.Range(inner.xMin, inner.xMax), Random.Range(inner.yMin, inner.yMax));
                if (!IsFree(point, filter)) continue;
                Spawn(point);
                return true;
            }

            return false;
        }

        private bool IsFree(Vector2 point, ContactFilter2D filter)
        {
            foreach (var mushroom in mushrooms)
                if (mushroom != null && ((Vector2)mushroom.transform.position - point).sqrMagnitude < minSpacing * minSpacing)
                    return false;
            return Physics2D.OverlapCircle(point, obstacleClearance, filter, overlaps) == 0;
        }

        private void Spawn(Vector2 point)
        {
            if (container == null)
            {
                var holder = new GameObject("HealMushrooms");
                holder.transform.SetParent(transform, false);
                container = holder.transform;
            }

            var instance = Instantiate(mushroomPrefab, new Vector3(point.x, point.y, 0f), Quaternion.identity, container);
            instance.name = "HealMushroom";
            mushrooms.Add(instance);
        }

        private bool ResolveMap()
        {
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            return mapBounds != null;
        }

        private void CollectTouching()
        {
            if (healing == null || mushrooms.Count == 0) return;
            if (collectionSource == null) collectionSource = FindFirstObjectByType<DropCollectionSource>();
            if (potionReceiver == null) potionReceiver = FindFirstObjectByType<PotionReceiver>();
            if (collectionSource == null || potionReceiver == null || !potionReceiver.isActiveAndEnabled) return;

            for (var i = mushrooms.Count - 1; i >= 0; i--)
            {
                // 영혼이거나 최대 HP면 닿아도 소비하지 않는다(물약과 같은 규칙). 회복할 때마다 다시 읽는다.
                if (!collectionSource.CanCollectPotion) return;
                var mushroom = mushrooms[i];
                if (mushroom == null)
                {
                    mushrooms.RemoveAt(i);
                    continue;
                }

                var target = (Vector2)collectionSource.Position;
                var position = (Vector2)mushroom.transform.position;
                if ((target - position).sqrMagnitude > pickupRadius * pickupRadius) continue;
                if (!potionReceiver.TryReceivePotion(healing.Amount)) continue;

                mushrooms.RemoveAt(i);
                Destroy(mushroom);
                plan.Collected();
                if (feedback == null) feedback = GetComponent<DropCollectionFeedback>();
                if (feedback != null) feedback.Play(DropKind.Potion, position);
            }
        }
    }
}
