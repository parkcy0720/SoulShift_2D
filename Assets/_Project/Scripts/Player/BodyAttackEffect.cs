using System;
using System.Collections;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Integration;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 육체의 기본 공격 연출. PlayerAutoAttackController가 공격을 알리면 대상 방향의 공격 몸동작(8방향)과 이펙트를 재생한다.
    /// 육체별 프레임은 Tools/SoulShift/Art 메뉴가 채운다. 프레임이 없는 육체는 연출 없이 넘어간다.
    /// </summary>
    [RequireComponent(typeof(PlayerSpriteAnimator), typeof(SpriteRenderer))]
    public class BodyAttackEffect : MonoBehaviour
    {
        [Serializable]
        public sealed class Visual
        {
            [Tooltip("BodyDefinition.Id. 예: knight, test_knight")]
            public string bodyId;

            [Tooltip("공격 몸동작. 행 8개(S,SW,W,NW,N,NE,E,SE) × 열 수, 행 우선 순서.")]
            public Sprite[] poseFrames = Array.Empty<Sprite>();
            [Min(1)] public int poseColumns = 6;

            [Tooltip("플레이어 위치에서 재생하는 공격 이펙트. 행 8개 × 열 수, 행 우선 순서.")]
            public Sprite[] fxFrames = Array.Empty<Sprite>();
            [Min(1)] public int fxColumns = 7;

            [Tooltip("true면 대상 방향에 맞는 행을 쓰고, false면 방향 없이 첫 줄만 쓴다(골렘 원형 이펙트).")]
            public bool fxDirectional = true;

            [Tooltip("이펙트를 그릴 위치 보정(유닛).")]
            public Vector2 fxOffset;

            [Tooltip("이펙트를 공격 방향으로 밀어 그릴 거리(유닛). 찌르기처럼 몸 앞쪽에 그릴 때 쓴다.")]
            public float fxForwardOffset;

            [Tooltip("이펙트 그림이 중심에서 가장 멀리 닿는 거리(유닛, 크기 1배일 때). 0이면 크기를 맞추지 않는다. Tools/SoulShift/Art 메뉴가 채운다.")]
            [Min(0f)] public float fxReach;
        }

        [SerializeField] private Visual[] visuals = Array.Empty<Visual>();

        [Header("재생 속도 (프레임/초)")]
        [SerializeField, Min(1f)] private float poseFps = 16f;
        [SerializeField, Min(1f)] private float fxFps = 24f;

        [Tooltip("몸 스프라이트보다 위에 그리기 위한 Order in Layer.")]
        [SerializeField] private int sortingOrder = 100;

        private PlayerAutoAttackController attackController;
        private PlayerStateController state;
        private PlayerSpriteAnimator spriteAnimator;
        private PossessionStacks stacks;
        private SpriteRenderer mainRenderer;
        private Coroutine poseRoutine;
        private bool poseOverrideActive;

        /// <summary>공격 포즈가 외형 제어를 쥐고 있는 동안 true. 다른 연출(거석 폭주 등)이 끝날 때 외형 제어를 풀어도 되는지 판단한다.</summary>
        public bool IsPosing => poseOverrideActive;

        // 플레이어의 자식이 아닌 이펙트 오브젝트. 공격 주체가 꺼지거나 게임이 끝나면 한꺼번에 지운다.
        private readonly List<GameObject> activeFx = new List<GameObject>();
        private GameFlow subscribedFlow;

        private void Awake()
        {
            attackController = GetComponent<PlayerAutoAttackController>();
            state = GetComponent<PlayerStateController>();
            spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            mainRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            // PlayerAutoAttackController가 없는 Scene(예: PlayerTest)에서는 연출할 공격이 없으므로 조용히 쉰다.
            if (attackController != null) attackController.AttackPerformed += OnAttackPerformed;
        }

        // GameFlow는 Awake에서 Instance를 정하므로 모든 Awake가 끝난 Start에서 구독한다. 해제는 OnDestroy에서 한다.
        private void Start()
        {
            var flow = GameFlow.Instance;
            if (flow == null) return;

            subscribedFlow = flow;
            flow.StateChanged += OnGameStateChanged;
            flow.RunResetRequested += StopEffects;
        }

        private void OnDestroy()
        {
            if (subscribedFlow != null)
            {
                subscribedFlow.StateChanged -= OnGameStateChanged;
                subscribedFlow.RunResetRequested -= StopEffects;
            }

            subscribedFlow = null;
            StopEffects();
        }

        private void OnDisable()
        {
            if (attackController != null) attackController.AttackPerformed -= OnAttackPerformed;
            StopEffects();
        }

        // 게임 오버·클리어·타이틀 복귀처럼 런이 끝나면 몸동작과 이펙트를 정리한다. PLAY↔PAUSE는 그대로 두어 일시정지가 풀리면 이어서 재생한다.
        private void OnGameStateChanged(GameState previous, GameState next)
        {
            if (next == GameState.Play || next == GameState.Pause) return;
            StopEffects();
        }

        /// <summary>진행 중인 공격 몸동작(외형 덮어쓰기)·코루틴·생성한 이펙트를 모두 끝낸다.</summary>
        private void StopEffects()
        {
            EndPose();
            StopAllCoroutines();
            for (int i = activeFx.Count - 1; i >= 0; i--) DestroyFx(activeFx[i]);
            activeFx.Clear();
        }

        private static void DestroyFx(GameObject fx)
        {
            if (fx == null) return;
            if (Application.isPlaying) Destroy(fx);
            else DestroyImmediate(fx);
        }

        private void OnAttackPerformed(PlayerBasicAttackInfo info)
        {
            var visual = FindVisual(info.Body);
            if (visual == null) return;

            int row = PlayerSpriteAnimator.DirectionIndex(info.Direction);

            if (visual.poseFrames.Length > 0 && poseRoutine == null && !spriteAnimator.IsVisualOverridden)
                poseRoutine = StartCoroutine(PlayPose(visual, info.Body.Id, row));

            if (visual.fxFrames.Length > 0) StartCoroutine(PlayFx(visual, visual.fxDirectional ? row : 0, info.Direction, info.ImpactPoint, FxScale(visual, info)));
        }

        private Visual FindVisual(BodyDefinition body)
        {
            if (body == null) return null;
            // 50스택 스킨이 등록돼 있으면 스킨 공격 연출을 먼저 쓴다.
            if (stacks == null) TryGetComponent(out stacks);
            string preferred =PossessionStackSkin.PreferredId(stacks, body);
            Visual fallback = null;
            foreach (var visual in visuals)
            {
                if (visual == null) continue;
                if (visual.bodyId == preferred) return visual;
                if (visual.bodyId == body.Id) fallback = visual;
            }
            return fallback;
        }

        private IEnumerator PlayPose(Visual visual, string bodyId, int row)
        {
            int start = row * visual.poseColumns;
            int count = Mathf.Min(visual.poseColumns, visual.poseFrames.Length - start);
            if (count <= 0)
            {
                poseRoutine = null;
                yield break;
            }

            spriteAnimator.SetVisualOverride(true);
            poseOverrideActive = true;

            // Time.deltaTime은 timeScale이 0이면 0이므로 일시정지 중에는 몸동작도 멈춘다.
            for (float t = 0f; t * poseFps < count; t += Time.deltaTime)
            {
                // 육체가 바뀌거나 사라지면 바로 멈춘다. 빙의 연출이 재생 중이면 외형을 연출 쪽이 관리하므로 놓지 않는다.
                if (state.Form != PlayerForm.Body || state.CurrentBody == null || state.CurrentBody.Id != bodyId)
                {
                    poseRoutine = null;
                    poseOverrideActive = false;
                    var possession = GetComponent<PossessionEffect>();
                    if (possession == null || !possession.IsPlaying) spriteAnimator.SetVisualOverride(false);
                    yield break;
                }

                mainRenderer.sprite = visual.poseFrames[start + Mathf.Min(count - 1, Mathf.FloorToInt(t * poseFps))];
                yield return null;
            }

            EndPose();
        }

        private void EndPose()
        {
            if (poseRoutine != null)
            {
                StopCoroutine(poseRoutine);
                poseRoutine = null;
            }

            if (poseOverrideActive)
            {
                poseOverrideActive = false;
                spriteAnimator.SetVisualOverride(false);
            }
        }

        /// <summary>
        /// 그림이 닿는 거리를 실제 판정 거리에 맞추는 배율. 판정 원이 있으면(골렘) 그 반지름(사거리의 절반), 없으면(기사 부채꼴) 사거리다.
        /// fxReach를 모르면 1(원래 크기).
        /// </summary>
        private static float FxScale(Visual visual, PlayerBasicAttackInfo info)
        {
            if (visual.fxReach <= 0f || info.Body == null) return 1f;
            float target = info.ImpactPoint.HasValue ? info.Body.AttackRange * 0.5f : info.Body.AttackRange;
            return target / visual.fxReach;
        }

        private IEnumerator PlayFx(Visual visual, int row, Vector2 direction, Vector2? impactPoint, float scale)
        {
            int start = row * visual.fxColumns;
            int count = Mathf.Min(visual.fxColumns, visual.fxFrames.Length - start);
            if (count <= 0) yield break;

            var forward = direction.sqrMagnitude > 0.0001f ? direction.normalized * visual.fxForwardOffset : Vector2.zero;

            var fx = new GameObject("BodyAttackFx");
            var sr = fx.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            fx.transform.localScale = new Vector3(scale, scale, 1f);
            activeFx.Add(fx);

            for (float t = 0f; t * fxFps < count; t += Time.deltaTime)
            {
                fx.transform.position = impactPoint.HasValue
                    ? new Vector3(impactPoint.Value.x, impactPoint.Value.y, transform.position.z)
                    : transform.position + (Vector3)(visual.fxOffset + forward);
                sr.sprite = visual.fxFrames[start + Mathf.Min(count - 1, Mathf.FloorToInt(t * fxFps))];
                yield return null;
            }

            activeFx.Remove(fx);
            DestroyFx(fx);
        }
    }
}
