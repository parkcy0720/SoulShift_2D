using System;
using System.Collections;
using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 영혼 자동 공격 연출. 공격이 나가면 영혼이 공격 자세를 취하고(8방향), 시전 이펙트·끈 이펙트(8방향)·적중 이펙트를 재생한다.
    /// 프레임은 Tools/SoulShift/Art/Apply Soul Attack Sprites 메뉴가 채운다. 프레임이 비어 있으면 임시 청록 원으로 대신한다.
    /// </summary>
    [RequireComponent(typeof(SoulAutoAttack), typeof(PlayerSpriteAnimator), typeof(SpriteRenderer))]
    public class SoulAttackEffect : MonoBehaviour
    {
        [Header("프레임 (메뉴로 채움)")]
        [Tooltip("영혼 공격 자세. 행 8개(S,SW,W,NW,N,NE,E,SE) × 열 6개, 행 우선 순서.")]
        [SerializeField] private Sprite[] attackPoseFrames = Array.Empty<Sprite>();
        [SerializeField, Min(1)] private int attackPoseColumns = 6;

        [Tooltip("플레이어 위치에서 재생하는 시전 이펙트.")]
        [SerializeField] private Sprite[] castFrames = Array.Empty<Sprite>();

        [Tooltip("플레이어와 대상 사이에서 재생하는 끈 이펙트. 행 8개 × 열 7개, 행 우선 순서.")]
        [SerializeField] private Sprite[] tetherFrames = Array.Empty<Sprite>();
        [SerializeField, Min(1)] private int tetherColumns = 7;

        [Tooltip("대상 위치에서 재생하는 적중 이펙트.")]
        [SerializeField] private Sprite[] hitFrames = Array.Empty<Sprite>();

        [Header("재생 속도 (프레임/초)")]
        [SerializeField, Min(1f)] private float attackPoseFps = 16f;
        [SerializeField, Min(1f)] private float fxFps = 24f;

        [Header("임시 원 (프레임이 없을 때만)")]
        [Tooltip("원의 지름(유닛).")]
        [SerializeField, Min(0.05f)] private float diameter = 0.3f;

        [Tooltip("원이 대상까지 날아가는 시간(초).")]
        [SerializeField, Min(0.02f)] private float flightSeconds = 0.12f;

        [Tooltip("도착 후 커지면서 사라지는 시간(초).")]
        [SerializeField, Min(0.02f)] private float burstSeconds = 0.1f;

        [SerializeField] private Color color = new Color(0.3f, 1f, 1f, 0.9f);

        [Tooltip("적 스프라이트보다 위에 그리기 위한 Order in Layer.")]
        [SerializeField] private int sortingOrder = 100;

        private const int TextureSize = 32;
        private static Sprite circleSprite;

        private SoulAutoAttack attack;
        private PlayerStateController state;
        private PlayerSpriteAnimator spriteAnimator;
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
            attack = GetComponent<SoulAutoAttack>();
            state = GetComponent<PlayerStateController>();
            spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            mainRenderer = GetComponent<SpriteRenderer>();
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

        private void OnEnable()
        {
            attack.AttackPerformed += OnAttackPerformed;
        }

        private void OnDisable()
        {
            attack.AttackPerformed -= OnAttackPerformed;
            StopEffects();
        }

        // 게임 오버·클리어·타이틀 복귀처럼 런이 끝나면 자세와 이펙트를 정리한다. PLAY↔PAUSE는 그대로 두어 일시정지가 풀리면 이어서 재생한다.
        private void OnGameStateChanged(GameState previous, GameState next)
        {
            if (next == GameState.Play || next == GameState.Pause) return;
            StopEffects();
        }

        /// <summary>진행 중인 공격 자세(외형 덮어쓰기)·코루틴·생성한 이펙트를 모두 끝낸다.</summary>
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

        private void OnAttackPerformed(Vector2 targetPosition)
        {
            Vector2 origin = transform.position;
            var offset = targetPosition - origin;
            var direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.down;
            int row = PlayerSpriteAnimator.DirectionIndex(direction);

            if (attackPoseFrames.Length > 0 && poseRoutine == null && !spriteAnimator.IsVisualOverridden)
                poseRoutine = StartCoroutine(PlayPose(row));

            bool hasSpriteFx = castFrames.Length > 0 || tetherFrames.Length > 0 || hitFrames.Length > 0;
            if (!hasSpriteFx)
            {
                StartCoroutine(FlyCircle(origin, targetPosition));
                return;
            }

            if (castFrames.Length > 0) StartCoroutine(PlayFx(castFrames, 0, castFrames.Length, origin, followPlayer: true));
            if (tetherFrames.Length > 0)
            {
                int start = row * tetherColumns;
                int count = Mathf.Min(tetherColumns, tetherFrames.Length - start);
                if (count > 0) StartCoroutine(PlayFx(tetherFrames, start, count, (origin + targetPosition) * 0.5f, followPlayer: false));
            }
            if (hitFrames.Length > 0) StartCoroutine(PlayFx(hitFrames, 0, hitFrames.Length, targetPosition, followPlayer: false));
        }

        private IEnumerator PlayPose(int row)
        {
            int start = row * attackPoseColumns;
            int count = Mathf.Min(attackPoseColumns, attackPoseFrames.Length - start);
            if (count <= 0)
            {
                poseRoutine = null;
                yield break;
            }

            spriteAnimator.SetVisualOverride(true);
            poseOverrideActive = true;

            // Time.deltaTime은 timeScale이 0이면 0이므로 일시정지 중에는 자세도 멈춘다.
            for (float t = 0f; t * attackPoseFps < count; t += Time.deltaTime)
            {
                // 빙의로 영혼이 아니게 되면 바로 멈춘다. 빙의 연출이 재생 중이면 외형을 연출 쪽이 관리하므로 놓지 않는다.
                if (state.Form != PlayerForm.Soul)
                {
                    poseRoutine = null;
                    poseOverrideActive = false;
                    var possession = GetComponent<PossessionEffect>();
                    if (possession == null || !possession.IsPlaying) spriteAnimator.SetVisualOverride(false);
                    yield break;
                }

                mainRenderer.sprite = attackPoseFrames[start + Mathf.Min(count - 1, Mathf.FloorToInt(t * attackPoseFps))];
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

        private IEnumerator PlayFx(Sprite[] frames, int start, int count, Vector2 position, bool followPlayer)
        {
            var fx = new GameObject("SoulAttackFx");
            fx.transform.position = position;
            var sr = fx.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            activeFx.Add(fx);

            for (float t = 0f; t * fxFps < count; t += Time.deltaTime)
            {
                if (followPlayer) fx.transform.position = transform.position;
                sr.sprite = frames[start + Mathf.Min(count - 1, Mathf.FloorToInt(t * fxFps))];
                yield return null;
            }

            activeFx.Remove(fx);
            DestroyFx(fx);
        }

        private IEnumerator FlyCircle(Vector2 from, Vector2 to)
        {
            var shot = new GameObject("SoulAttackShot");
            shot.transform.position = from;
            shot.transform.localScale = Vector3.one * diameter;

            var sr = shot.AddComponent<SpriteRenderer>();
            sr.sprite = GetCircleSprite();
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            activeFx.Add(shot);

            for (float t = 0f; t < flightSeconds; t += Time.deltaTime)
            {
                shot.transform.position = Vector2.Lerp(from, to, t / flightSeconds);
                yield return null;
            }

            // 도착하면 커지면서 사라져 맞은 위치가 보이게 한다.
            shot.transform.position = to;
            for (float t = 0f; t < burstSeconds; t += Time.deltaTime)
            {
                var k = t / burstSeconds;
                shot.transform.localScale = Vector3.one * diameter * (1f + k);
                sr.color = new Color(color.r, color.g, color.b, color.a * (1f - k));
                yield return null;
            }

            activeFx.Remove(shot);
            DestroyFx(shot);
        }

        private static Sprite GetCircleSprite()
        {
            if (circleSprite != null) return circleSprite;

            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                name = "SoulAttackCircle"
            };

            var center = (TextureSize - 1) * 0.5f;
            var radius = TextureSize * 0.5f;
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    var inside = new Vector2(x - center, y - center).sqrMagnitude <= radius * radius;
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }

            tex.Apply();
            circleSprite = Sprite.Create(tex, new Rect(0, 0, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), TextureSize);
            return circleSprite;
        }
    }
}
