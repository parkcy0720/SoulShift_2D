using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 시간 종료 보스 점프 일격(#686, AD-Q53·AD-Q59). 3보스 어느 쪽이든 <see cref="Begin"/>을 한 번 부르면
    /// 대사 → 웅크림 → 현재 자리에서 점프 → 점프 시작 시점의 플레이어 위치로 내려찍기 → 착지 순간
    /// <see cref="PlayerTimeOverDeath.Kill"/> 순서로 진행한다. 워프·낙하 철퇴·레이저는 쓰지 않는다.
    ///
    /// - 정지: <see cref="PauseReason.TimeOver"/>로 GameFlow를 멈춰 플레이어·적·투사체·타이머가 모두 멈춘다.
    ///   이 연출은 unscaled 시간으로 진행하므로 timeScale이 0이어도 보스만 움직인다.
    ///   메뉴·선택창 등 다른 정지 사유가 끼면 그 사유가 풀릴 때까지 연출도 멈춘다.
    /// - Kill 거부 대응: PR #722의 Kill은 PAUSE 중 GameFlow(RequestDefeat)가 거부한다. 그래서 착지 직전에
    ///   TimeOver 사유만 해제(Resume)해 PLAY로 돌아온 같은 프레임에 Kill을 부른다. Kill 코드는 고치지 않는다.
    /// - 그림: 보스 프리팹은 수정하지 않는다. 보스 그림을 숨기고 같은 자리에 8방향 자세 그림(Resources 데이터)을 겹쳐 그린다.
    ///   통째로 납작하게 누르거나 늘리는 효과는 쓰지 않는다. 그림자는 바닥에 따로 그린다.
    /// - 재시작·타이틀·게임 오버 뒤: 연출·대사·그림·정지 사유가 남지 않게 정리한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossTimeOverJumpStrike : MonoBehaviour
    {
        [SerializeField] private BossTimeOverJumpData data;

        private GameFlow flow;
        private GameObject boss;
        private BossTimeOverJumpData.BossEntry entry;
        private SpriteRenderer reference;
        private SpriteRenderer overlay;
        private SpriteRenderer shadow;
        private Sprite shadowSprite;
        private Texture2D shadowTexture;
        private readonly List<KeyValuePair<SpriteRenderer, bool>> hidden = new List<KeyValuePair<SpriteRenderer, bool>>();
        private Behaviour brain;
        private bool brainWasEnabled;
        private Vector2 groundStart;
        private Vector2 groundTarget;
        private Vector2 anchorOffset;
        private int direction;
        private float elapsed;
        private bool jumpSoundPlayed;
        private bool killed;
        private bool active;
        private bool subscribed;
        private string reason;
        private BossArrivalSequence lineOwner;
        private BossTimeOverJumpStage shownStage = (BossTimeOverJumpStage)(-1);

        /// <summary>연출이 진행 중인지(대사 시작부터 착지 직후까지). 정리되면 false.</summary>
        public bool IsRunning => active;

        /// <summary>착지 일격(Kill 호출)이 끝났는지.</summary>
        public bool HasLanded => killed;

        public BossTimeOverJumpStage Stage { get; private set; } = BossTimeOverJumpStage.Dialogue;

        /// <summary>지금 보여 주는 점프 그림(없으면 null). 시험·확인용 읽기.</summary>
        public SpriteRenderer Overlay => overlay;

        /// <summary>점프 시작 때 한 번(보스, 착지 목표). 착지 위치는 이 값으로 고정이다.</summary>
        public event Action<GameObject, Vector2> JumpStarted;

        /// <summary>
        /// 시간 종료 점프 일격을 시작한다. 이미 진행 중이거나, 게임이 PLAY가 아니거나(죽는 중 포함),
        /// 플레이어·보스가 없으면 false이므로 부르는 쪽이 기존 처리(GameOver)로 돌아가면 된다.
        /// </summary>
        public bool Begin(GameObject bossObject, int bossIndex)
        {
            if (active || bossObject == null) return false;

            flow = GameFlow.Instance;
            var victim = PlayerTimeOverDeath.Instance;
            if (flow == null || victim == null || !flow.IsPlaying || flow.IsDefeatPending) return false;

            if (data == null) data = Resources.Load<BossTimeOverJumpData>(BossTimeOverJumpData.ResourcePath);
            entry = data != null ? data.Find(bossIndex) : null;
            if (entry == null)
            {
                Debug.LogWarning($"{name}: 시간 종료 점프 데이터에 보스 {bossIndex} 항목이 없어 시작하지 않습니다.", this);
                return false;
            }

            if (!flow.Pause(PauseReason.TimeOver)) return false;

            boss = bossObject;
            reason = string.IsNullOrEmpty(entry.displayName) ? "시간 종료" : $"시간 종료({entry.displayName})";
            killed = false;
            jumpSoundPlayed = false;
            elapsed = 0f;
            shownStage = (BossTimeOverJumpStage)(-1);
            Stage = BossTimeOverJumpStage.Dialogue;

            // 점프 시작 시점의 플레이어 위치로 착지 위치를 고정한다.
            var bossRenderer = FindReference(boss);
            reference = bossRenderer;
            var anchor = bossRenderer != null ? (Vector2)bossRenderer.transform.position : (Vector2)boss.transform.position;
            anchorOffset = anchor - (Vector2)boss.transform.position;
            groundStart = anchor;
            groundTarget = BossTimeOverJumpMath.LandingTarget(victim.transform.position);
            direction = BossTimeOverJumpMath.PickDirection(groundStart, groundTarget);

            EnemyProjectile2D.DestroyAll();
            HideBossBody();
            BuildOverlay();
            Subscribe();
            active = true;

            lineOwner = FindFirstObjectByType<BossArrivalSequence>();
            if (lineOwner != null) lineOwner.ShowOverrideLine(entry.line);
            Apply();
            return true;
        }

        private static SpriteRenderer FindReference(GameObject bossObject)
        {
            var animator = bossObject.GetComponentInChildren<EnemyAnimator2D>();
            var renderer = animator != null ? animator.GetComponentInChildren<SpriteRenderer>() : null;
            return renderer != null ? renderer : bossObject.GetComponentInChildren<SpriteRenderer>();
        }

        private void HideBossBody()
        {
            hidden.Clear();
            foreach (var renderer in boss.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer == null || !renderer.enabled) continue;
                hidden.Add(new KeyValuePair<SpriteRenderer, bool>(renderer, true));
                renderer.enabled = false;
            }

            var enemy = boss.GetComponent<EnemyLifecycle2D>();
            brain = enemy != null ? enemy.Brain : null;
            brainWasEnabled = brain != null && brain.enabled;
            if (brain != null) brain.enabled = false;
        }

        private void RestoreBossBody()
        {
            foreach (var pair in hidden)
                if (pair.Key != null) pair.Key.enabled = pair.Value;
            hidden.Clear();
            if (brain != null && brainWasEnabled) brain.enabled = true;
            brain = null;
        }

        private void BuildOverlay()
        {
            var layerId = reference != null ? reference.sortingLayerID : 0;
            var order = reference != null ? reference.sortingOrder : 0;

            var shadowObject = new GameObject("BossTimeOverShadow");
            shadowObject.transform.SetParent(transform, false);
            shadow = shadowObject.AddComponent<SpriteRenderer>();
            shadow.sprite = ShadowSprite();
            shadow.sortingLayerID = layerId;
            shadow.sortingOrder = order - 1;

            var overlayObject = new GameObject("BossTimeOverPose");
            overlayObject.transform.SetParent(transform, false);
            overlay = overlayObject.AddComponent<SpriteRenderer>();
            overlay.sortingLayerID = layerId;
            overlay.sortingOrder = order + 1;
        }

        private Sprite ShadowSprite()
        {
            if (shadowSprite != null) return shadowSprite;
            const int w = 32, h = 16;
            shadowTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var dx = (x + .5f - w * .5f) / (w * .5f);
                    var dy = (y + .5f - h * .5f) / (h * .5f);
                    shadowTexture.SetPixel(x, y, new Color(0f, 0f, 0f, dx * dx + dy * dy <= 1f ? 1f : 0f));
                }
            }

            shadowTexture.Apply();
            shadowSprite = Sprite.Create(shadowTexture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), w);
            shadowSprite.hideFlags = HideFlags.HideAndDontSave;
            return shadowSprite;
        }

        private void Subscribe()
        {
            if (subscribed || flow == null) return;
            flow.StateChanged += OnStateChanged;
            flow.RunResetRequested += Cleanup;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed || flow == null) { subscribed = false; return; }
            flow.StateChanged -= OnStateChanged;
            flow.RunResetRequested -= Cleanup;
            subscribed = false;
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (!active) return;
            // 착지 전에 PAUSE를 벗어나거나(타이틀·재시작 등) 착지 뒤 새 판·타이틀로 가면 모두 정리한다. 착지 뒤 게임 오버 화면에서는 착지 자세를 그대로 둔다.
            if (!killed && next != GameState.Pause) Cleanup();
            else if (killed && (next == GameState.Start || next == GameState.Play && previous != GameState.Pause)) Cleanup();
        }

        private void Update()
        {
            if (!active || killed || flow == null) return;

            var other = false;
            foreach (PauseReason r in Enum.GetValues(typeof(PauseReason)))
                if (r != PauseReason.TimeOver && flow.IsPausedFor(r)) { other = true; break; }
            if (!BossTimeOverJumpMath.ShouldAdvance(flow.IsPausedFor(PauseReason.TimeOver), other)) return;

            elapsed += Time.unscaledDeltaTime;
            Apply();
        }

        private void Apply()
        {
            var d = data;
            var t = elapsed;
            var stage = BossTimeOverJumpMath.StageAt(t, d.dialogueSeconds, d.crouchSeconds, d.riseSeconds, d.apexSeconds, d.diveSeconds);
            Stage = stage;
            var p = BossTimeOverJumpMath.StageProgress(t, d.dialogueSeconds, d.crouchSeconds, d.riseSeconds, d.apexSeconds, d.diveSeconds, stage);

            if (!jumpSoundPlayed && stage >= BossTimeOverJumpStage.Rise)
            {
                jumpSoundPlayed = true;
                PlayerTimeOverDeath.PlayJumpSound();
                JumpStarted?.Invoke(boss, groundTarget);
            }

            // 바닥 위치와 공중 높이는 따로 구한다.
            var ground = Vector2.Lerp(groundStart, groundTarget, BossTimeOverJumpMath.GroundProgress(stage, p, d.riseDistanceShare));
            var height = BossTimeOverJumpMath.AirHeight(stage, p, d.peakHeight);

            var scale = (reference != null ? reference.transform.lossyScale.x : 1f) * entry.spriteScale;
            overlay.transform.position = new Vector3(ground.x, ground.y + height, reference != null ? reference.transform.position.z : 0f);
            overlay.transform.localScale = new Vector3(scale, scale, 1f);

            if (stage != shownStage)
            {
                shownStage = stage;
                overlay.sprite = PoseFor(stage);
                if (lineOwner != null && stage > BossTimeOverJumpStage.Dialogue) lineOwner.HideOverrideLine();
            }

            var shadowScale = BossTimeOverJumpMath.ShadowScale(height, d.peakHeight, d.shadowMinScale);
            shadow.transform.position = new Vector3(ground.x, ground.y, overlay.transform.position.z);
            var width = d.shadowWidth * shadowScale;
            shadow.transform.localScale = new Vector3(width / (shadow.sprite.rect.width / shadow.sprite.pixelsPerUnit), width / (shadow.sprite.rect.width / shadow.sprite.pixelsPerUnit), 1f);
            shadow.color = new Color(0f, 0f, 0f, d.shadowAlpha * shadowScale);

            if (stage == BossTimeOverJumpStage.Landed) Land();
        }

        private Sprite PoseFor(BossTimeOverJumpStage stage)
        {
            switch (stage)
            {
                case BossTimeOverJumpStage.Dialogue:
                case BossTimeOverJumpStage.Crouch: return entry.crouch.Get(direction);
                case BossTimeOverJumpStage.Rise:
                case BossTimeOverJumpStage.Apex: return entry.air.Get(direction);
                case BossTimeOverJumpStage.Dive: return entry.dive.Get(direction);
                default: return entry.land.Get(direction);
            }
        }

        // 착지 순간: PAUSE 사유를 풀어 PLAY로 돌아온 같은 프레임에 Kill을 부른다(PAUSE 중에는 GameFlow가 사망 요청을 거부한다).
        private void Land()
        {
            if (killed) return;
            killed = true;
            if (flow != null) flow.Resume(PauseReason.TimeOver);
            PlayerTimeOverDeath.Kill(reason);
        }

        /// <summary>연출·대사·그림·정지 사유를 모두 정리한다. 재시작·타이틀·비활성화 때 불린다. 여러 번 불러도 안전하다.</summary>
        public void Cleanup()
        {
            var wasActive = active;
            active = false;
            if (lineOwner != null) lineOwner.HideOverrideLine();
            lineOwner = null;
            Unsubscribe();
            if (wasActive && !killed && flow != null && flow.IsPausedFor(PauseReason.TimeOver)) flow.Resume(PauseReason.TimeOver);
            RestoreBossBody();
            if (overlay != null) Destroy(overlay.gameObject);
            if (shadow != null) Destroy(shadow.gameObject);
            overlay = null;
            shadow = null;
            boss = null;
            killed = false;
        }

        private void OnDisable() => Cleanup();

        private void OnDestroy()
        {
            Cleanup();
            if (shadowSprite != null) Destroy(shadowSprite);
            if (shadowTexture != null) Destroy(shadowTexture);
        }
    }
}
