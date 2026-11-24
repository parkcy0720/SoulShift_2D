using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 감찰관 새 패턴 — 교차 광선(PrismCross, 제안, 팀 합의 대기). 보스 위치(예고가 시작될 때 고정)를 중심으로
    /// 수직인 광선 두 줄(십자)이 맵 경계까지 뻗는다. 예고(스케줄러 예고 구간)에는 십자 예고선과 회전이 끝났을 때의 흐린 선이 함께 보여
    /// 회전 방향과 범위를 읽을 수 있고, 발사되면 두 광선이 고정 중심에서 천천히 회전한다. 맞은 판정은 광선마다 한 번이다.
    /// 추적 광선(플레이어를 따라가는 단일 광선)과 달리 중심·방향이 처음부터 고정이고 광선이 여러 방향이라, 사분면 사이 안전 칸으로 피한다.
    /// 영혼·무적은 PlayerStateController.TakeDamage가 맡으므로 영혼일 때도 연출은 그대로 진행되고 피해만 없다.
    /// 만든 예고는 컨트롤러의 추가 예고 목록이 추적·정리하고(실행 시작 때 컨트롤러가 지우므로 발사 광선은 이 모듈이 새로 만든다),
    /// Cancel에서도 이 모듈이 직접 지운다. 단계·각도는 BossPrismCrossSequence, 기하는 BossPrismCrossMath(둘 다 순수 C#)가 맡는다.
    /// 수치는 모두 임시값(TBD)이다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossPrismCrossPattern : MonoBehaviour, IBossPatternModule
    {
        // 모듈이 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다. 스케줄러 실행 시간은 프레임 오차로 발사가 잘리지 않게 여유를 둔다.
        private const float ActiveGuardSeconds = 0.5f;

        // 기본 예고 프리팹(Telegraph_Charge)의 Visual 자식 Animator는 Telegraph_Charge.anim으로 SpriteRenderer.m_Color.a를 매 프레임 덮어쓴다(0.35~0.8 반복).
        // 그러면 안내선 투명도 배율과 발사 알파가 사라지므로, 이 모듈이 만든 인스턴스에서만 Animator를 끄고 알파를 직접 정한다(공유 프리팹·다른 패턴은 그대로).
        [SerializeField, Range(0f, 1f), Tooltip("네 갈래 예고의 명도. 판정 폭·길이는 바꾸지 않는다.")] private float telegraphArtAlpha = .9f;
        private const float FiringAlpha = 0.9f;

        [Header("교차 광선 (임시값, TBD)")]
        [SerializeField, Min(0f), Tooltip("십자 예고선이 보이는 시간(초). 스케줄러 예고 시간이다.")] private float telegraphSeconds = 1.0f;
        [SerializeField, Min(0.01f), Tooltip("광선이 나가 있는(회전하는) 시간(초)")] private float fireSeconds = 1.2f;
        [SerializeField, Min(0f), Tooltip("발사 중 회전 총량(도). 방향은 시전마다 번갈아 바뀐다.")] private float rotationDegrees = 45f;
        [SerializeField, Min(0.1f), Tooltip("광선 폭(유닛). 판정 폭 = 발사 중 표시 폭")] private float beamWidth = 0.6f;
        [SerializeField, Min(0.5f), Tooltip("광선 한쪽 최대 길이(유닛). 맵 경계가 더 가까우면 경계에서 자른다.")] private float beamLength = 40f;
        [SerializeField, Range(0.05f, 1f), Tooltip("예고선 폭 = 광선 폭 × 이 비율")] private float telegraphWidthRatio = 0.35f;
        [SerializeField, Range(0f, 1f), Tooltip("회전이 끝난 위치를 보여 주는 흐린 선의 투명도 배율. 0이면 표시하지 않는다.")] private float endGuideAlpha = 0.35f;
        [SerializeField, Tooltip("회전 끝 방향 보조선. 실제 4갈래와 혼동되지 않도록 기본은 끈다.")] private bool showEndDirectionGuide = false;
        [SerializeField, Tooltip("첫 광선의 시작 각도(도, 0 = 오른쪽). 두 번째 광선은 +90도.")] private float startAngleDegrees = 0f;
        [SerializeField, Tooltip("켜면 시전마다 회전 방향(반시계, 시계)을 번갈아 바꾼다. 끄면 항상 반시계.")] private bool alternateDirection = true;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 피해 배율. 광선마다 같은 플레이어에게 1회.")] private float damageMultiplier = 1f;
        [SerializeField, Tooltip("광선 예고 프리팹. 비우면 컨트롤러의 돌진 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 판정만 한다.")] private GameObject telegraphPrefab;

        private readonly List<Collider2D> overlaps = new List<Collider2D>(8);
        private readonly List<GameObject> beamObjects = new List<GameObject>(BossPrismCrossMath.BeamCount);
        private readonly List<GameObject> guideObjects = new List<GameObject>(BossPrismCrossMath.BeamCount);
        private readonly List<SpriteRenderer> beamRenderers = new List<SpriteRenderer>(4);
        private readonly bool[] beamHit = new bool[BossPrismCrossMath.BeamCount];

        // 연출 그림(#504): 프리즘(중심)은 첫 광선 예고 오브젝트의 자식이라 호스트가 예고를 지울 때 함께 사라진다.
        public const string HubObjectName = "PrismCrossHub";
        private SpriteRenderer hubRenderer;

        private BossPatternController host;
        private BossPrismCrossSequence sequence;
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private Vector2 center;
        private int castCount;

        public BossPatternKind Kind => BossPatternKind.PrismCross;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, telegraphSeconds, fireSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossPrismCrossStep Step => sequence != null ? sequence.Step : BossPrismCrossStep.Idle;

        /// <summary>지금 첫 광선의 각도(도, 테스트·표시용). 둘째 광선은 +90도.</summary>
        public float AngleDegrees => sequence != null ? sequence.AngleDegrees : 0f;

        /// <summary>예고 때 정해진 회전 방향(+1 반시계, -1 시계, 테스트·표시용).</summary>
        public int RotationDirection => sequence != null ? sequence.Direction : 1;

        /// <summary>예고 시작 때 고정된 중심(월드, 테스트·표시용).</summary>
        public Vector2 Center => center;

        /// <summary>이번 패턴에서(다음 발사 시작까지 유지, 종료·취소 뒤에도 읽을 수 있다) 광선이 플레이어에게 피해를 시도한 횟수(영혼·무적으로 무시돼도 센다, 테스트·표시용). 광선마다 최대 1회라 최대 2.</summary>
        public int HitCount { get; private set; }

        /// <summary>살아 있는 광선·안내선 표시 수(테스트·표시용).</summary>
        public int VisualCount
        {
            get
            {
                beamObjects.RemoveAll(o => o == null);
                guideObjects.RemoveAll(o => o == null);
                return beamObjects.Count + guideObjects.Count;
            }
        }

        public bool HasTelegraph => VisualCount > 0;

        private BossPrismCrossSequence NewSequence() => new BossPrismCrossSequence(fireSeconds, rotationDegrees);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.Completed += OnCompleted;
            castCount = 0;
            HitCount = 0;
            ResetState();
        }

        public void BeginTelegraph()
        {
            ResetState();
            StartCast();
            CreateVisuals(sequence.StartDegrees, beamWidth * telegraphWidthRatio, beamObjects, 1f, false, true);
            if (showEndDirectionGuide && endGuideAlpha > 0f)
            {
                CreateVisuals(sequence.EndDegrees, beamWidth * telegraphWidthRatio, guideObjects, endGuideAlpha, false, false);
            }

            RefreshVisuals();
        }

        public void BeginActive()
        {
            // 예고가 없는 설정이면 실행 순간에 중심·방향을 정한다. 예고가 있었다면 방향은 그때 정한 값을 쓰고,
            // 예고는 발동까지 보스를 따라왔으므로(#563) 중심은 발동 순간의 보스 위치로 고정한다.
            if (sequence.Step != BossPrismCrossStep.Telegraph)
            {
                ResetState();
                StartCast();
            }
            else
            {
                center = host.transform.position;
            }

            // 컨트롤러가 실행 시작 때 예고(추가 예고)를 모두 지웠으므로 참조만 비우고 발사 광선을 새로 만든다.
            RemoveVisuals();
            HitCount = 0;
            System.Array.Clear(beamHit, 0, beamHit.Length);
            host.Body.linearVelocity = Vector2.zero;
            sequence.BeginFire();
            CreateVisuals(sequence.AngleDegrees, beamWidth, beamObjects, 1f, true, true);
            SetFiringColor();
            RefreshVisuals();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
            if (sequence.Step == BossPrismCrossStep.Fire)
            {
                RefreshVisuals();
            }
        }

        // 보스 부착 경고(#563): 예고 중에는 컨트롤러가 이 모듈의 Tick을 부르지 않으므로, 보스 이동이 끝난 뒤(LateUpdate)
        // 중심을 보스 위치로 갱신하고 선·프리즘을 다시 놓는다. 팔 길이(맵 경계)도 새 중심으로 다시 잰다.
        // 발동하면 BeginActive가 그 순간의 보스 위치로 중심을 고정하므로 경고와 판정이 일치한다.
        private void LateUpdate()
        {
            if (host == null || sequence == null || sequence.Step != BossPrismCrossStep.Telegraph)
            {
                return;
            }

            center = host.transform.position;
            RefreshVisuals();
        }

        public void FixedTick()
        {
            // 물리 프레임마다 판정한다: 회전 중이라 한 번만 보면 지나가는 플레이어를 놓친다. 광선마다 같은 플레이어는 1회만.
            if (sequence.Step != BossPrismCrossStep.Fire)
            {
                return;
            }

            for (int i = 0; i < beamHit.Length; i++)
            {
                if (!beamHit[i] && TryDamagePlayerInBeam(i))
                {
                    beamHit[i] = true;
                    HitCount++;
                }
            }
        }

        public void Finished()
        {
            ResetState();
        }

        public void Cancel()
        {
            castCount = 0;
            ResetState();
        }

        private void StartCast()
        {
            center = host.transform.position;
            int direction = alternateDirection && (castCount & 1) == 1 ? -1 : 1;
            castCount++;
            sequence.BeginTelegraph(startAngleDegrees, direction);
        }

        private void ResetState()
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            RemoveVisuals();
            System.Array.Clear(beamHit, 0, beamHit.Length);
        }

        private void OnCompleted()
        {
            RemoveVisuals();
            host.EndPattern();
        }

        // ── 판정 ───────────────────────────────────────────────

        /// <summary>beamIndex번째 광선(중심 고정, 지금 각도·폭, 맵 경계에서 자른 양쪽 길이) 안에 플레이어가 있으면 피해를 한 번 주고 true.</summary>
        private bool TryDamagePlayerInBeam(int beamIndex)
        {
            float angle = BossPrismCrossMath.BeamAngle(sequence.AngleDegrees, beamIndex);
            ArmLengths(angle, out float forward, out float backward);
            if (forward + backward <= 0.01f)
            {
                return false;
            }

            BossPrismCrossMath.BeamBox(center, angle, beamWidth, forward, backward, out var boxCenter, out var boxSize);
            var filter = new ContactFilter2D { useTriggers = true };
            overlaps.Clear();
            Physics2D.OverlapBox(boxCenter, boxSize, angle, filter, overlaps);
            for (int i = 0; i < overlaps.Count; i++)
            {
                var player = overlaps[i] != null ? overlaps[i].GetComponentInParent<PlayerStateController>(true) : null;
                if (player == null)
                {
                    continue;
                }

                overlaps.Clear();
                // 영혼·무적으로 피해가 무시돼도 맞은 것으로 센다. 광선마다 한 번만 부른다.
                GameObject attacker = host.gameObject;
                if (player.TakeDamage(host.ScaledDamage(damageMultiplier), attacker))
                {
                    SoulEnemySfx.PatternHit(BossPatternKind.PrismCross);
                }

                return true;
            }

            overlaps.Clear();
            return false;
        }

        private void ArmLengths(float angle, out float forward, out float backward)
        {
            ResolveMapBounds();
            BossPrismCrossMath.ArmLengths(mapBounds != null, mapBounds != null ? mapBounds.PlayableArea : default, center, angle, beamLength, out forward, out backward);
        }

        private void ResolveMapBounds()
        {
            if (mapBounds != null || mapBoundsSearched)
            {
                return;
            }

            mapBoundsSearched = true;
            mapBounds = FindFirstObjectByType<MapBounds>();
        }

        // ── 표시 ───────────────────────────────────────────────

        // beam: 발사 광선(본체 타일 반복) / false: 예고선(그림 한 장 늘리기). withHub: 첫 광선에 프리즘 그림을 붙인다.
        private void CreateVisuals(float firstAngle, float width, List<GameObject> into, float alphaScale, bool beam, bool withHub)
        {
            var prefab = telegraphPrefab != null ? telegraphPrefab : host.ChargeTelegraphPrefab;
            for (int i = 0; i < BossPrismCrossMath.BeamCount; i++)
            {
                // 예고선의 보스 따라가기(#563)는 컨트롤러의 오브젝트 단위 부착(CreateAttachedExtraTelegraph)을 쓰지 않는다.
                // 이 선들은 PlaceAll이 팔 중심 오프셋·월드 좌표 LineRenderer를 직접 정하므로, LateUpdate에서 center를 갱신하고 다시 놓는다.
                var created = host.CreateExtraTelegraph(prefab, center, Quaternion.identity, Vector3.one);
                if (created == null)
                {
                    continue;
                }

                foreach (var animator in created.GetComponentsInChildren<Animator>(true))
                {
                    animator.enabled = false;
                }

                created.GetComponentsInChildren(true, beamRenderers);
                for (int r = 0; r < beamRenderers.Count; r++)
                {
                    var color = beamRenderers[r].color;
                    color.a = telegraphArtAlpha * alphaScale;
                    beamRenderers[r].color = color;
                }

                AttachArt(created, beam, withHub && i == 0, telegraphArtAlpha * alphaScale);
                into.Add(created);
            }

            beamRenderers.Clear();
            PlaceAll(into, firstAngle, width);
        }

        // 지금 단계의 각도·폭으로 표시를 놓는다. 예고: 시작 각도 선(얇게)·끝 각도 안내선(얇게, 고정). 발사: 회전하는 광선(판정 폭).
        private void RefreshVisuals()
        {
            switch (sequence.Step)
            {
                case BossPrismCrossStep.Telegraph:
                    PlaceAll(beamObjects, sequence.StartDegrees, beamWidth * telegraphWidthRatio);
                    PlaceAll(guideObjects, sequence.EndDegrees, beamWidth * telegraphWidthRatio);
                    break;
                case BossPrismCrossStep.Fire:
                    PlaceAll(beamObjects, sequence.AngleDegrees, beamWidth);
                    break;
            }
        }

        private void PlaceAll(List<GameObject> objects, float firstAngle, float width)
        {
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i] == null)
                {
                    continue;
                }

                float angle = BossPrismCrossMath.BeamAngle(firstAngle, i);
                ArmLengths(angle, out float forward, out float backward);
                var direction = BossBeamMath.Direction(angle);
                var scale = BossTelegraphScale.Charge(width, forward + backward);
                if (scale == Vector2.zero)
                {
                    objects[i].SetActive(false);
                    continue;
                }

                objects[i].SetActive(true);
                objects[i].transform.SetPositionAndRotation(center + direction * ((forward - backward) * 0.5f),
                    Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(direction)));
                objects[i].transform.localScale = new Vector3(scale.x, scale.y, 1f);
                PlaceArt(objects[i], direction, forward, backward, width);
            }
        }

        // ── 연출 그림(#504) ─────────────────────────────────────

        // 그림이 있으면 기존 예고 스프라이트는 숨기고(색은 이미 정해 둠) 선 그림·프리즘을 자식으로 붙인다. 그림이 없으면 기존 표시 그대로.
        private void AttachArt(GameObject created, bool beam, bool withHub, float alpha)
        {
            created.GetComponentsInChildren(true, beamRenderers);
            int layer = beamRenderers.Count > 0 ? beamRenderers[0].sortingLayerID : 0;
            int order = beamRenderers.Count > 0 ? beamRenderers[0].sortingOrder : 0;
            var lineVisual = BossPrismCrossLineVisual.Create(created.transform, beam, layer, order);
            if (lineVisual == null)
            {
                return;
            }

            for (int r = 0; r < beamRenderers.Count; r++)
            {
                beamRenderers[r].enabled = false;
            }

            lineVisual.SetAlpha(alpha);
            if (withHub)
            {
                CreateHub(created.transform, layer, order + 1, alpha);
            }
        }

        private void CreateHub(Transform parent, int layer, int order, float alpha)
        {
            BossAttackVfx.SortOf(host.gameObject, out _, out var bodyOrder);
            order = Mathf.Max(order, bodyOrder + 3);
            var hub = BossPrismCrossHubAnimator.Create(parent, layer, order, alpha);
            hubRenderer = hub != null ? hub.Renderer : null;
        }

        // 선 그림은 (중심 - 뒤 길이) ~ (중심 + 앞 길이)를 판정과 같은 폭으로 그린다. 프리즘은 중심에 둔다.
        private void PlaceArt(GameObject placed, Vector2 direction, float forward, float backward, float width)
        {
            var lineVisual = placed.GetComponentInChildren<BossPrismCrossLineVisual>(true);
            if (lineVisual != null)
            {
                lineVisual.SetGeometry(center - direction * backward, center + direction * forward, width);
            }

            if (hubRenderer != null && hubRenderer.transform.parent == placed.transform)
            {
                var hubTransform = hubRenderer.transform;
                var parentScale = placed.transform.localScale;
                hubTransform.localScale = new Vector3(
                    Mathf.Abs(parentScale.x) > 0.0001f ? 1f / parentScale.x : 1f,
                    Mathf.Abs(parentScale.y) > 0.0001f ? 1f / parentScale.y : 1f,
                    1f);
                hubTransform.position = new Vector3(center.x, center.y, placed.transform.position.z);
            }
        }

        private void SetArtAlpha(GameObject target, float alpha)
        {
            var lineVisual = target.GetComponentInChildren<BossPrismCrossLineVisual>(true);
            if (lineVisual != null)
            {
                lineVisual.SetAlpha(alpha);
            }

            if (hubRenderer != null && hubRenderer.transform.parent == target.transform)
            {
                hubRenderer.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private void SetFiringColor()
        {
            for (int i = 0; i < beamObjects.Count; i++)
            {
                if (beamObjects[i] == null)
                {
                    continue;
                }

                beamObjects[i].GetComponentsInChildren(true, beamRenderers);
                for (int r = 0; r < beamRenderers.Count; r++)
                {
                    // 프리즘 그림은 원래 색을 유지한다(붉게 물들이지 않는다).
                    if (beamRenderers[r].gameObject.name == HubObjectName)
                    {
                        continue;
                    }

                    beamRenderers[r].color = new Color(1f, 0.25f, 0.25f, FiringAlpha);
                }

                SetArtAlpha(beamObjects[i], FiringAlpha);
            }

            beamRenderers.Clear();
        }

        private void RemoveVisuals()
        {
            RemoveAll(beamObjects);
            RemoveAll(guideObjects);
            hubRenderer = null;
        }

        private void RemoveAll(List<GameObject> objects)
        {
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i] != null && host != null)
                {
                    host.RemoveExtraTelegraph(objects[i]);
                }
            }

            objects.Clear();
        }
    }
}
