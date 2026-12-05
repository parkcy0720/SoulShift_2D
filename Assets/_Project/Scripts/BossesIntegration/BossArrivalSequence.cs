using System;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>Opt-in boss arrival and encounter rules. Bind on the BossDirector in the encounter scene.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossDirector))]
    public sealed class BossArrivalSequence : MonoBehaviour
    {
        [SerializeField] private GameFlow flow;
        [SerializeField] private RunClock clock;
        [SerializeField] private SpawnDirector spawner;
        [SerializeField] private CollapseSystem collapse;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private Camera view;
        [SerializeField] private CameraShake shake;
        [SerializeField] private Sprite alertSprite;
        [SerializeField] private Material alertMaterial;
        [SerializeField] private GameObject dialogue;
        [SerializeField] private UnityEngine.UI.Image timeoutFlash;
        [SerializeField, Min(.1f)] private float dialogueSeconds = 1.08f;
        [SerializeField, Min(.1f)] private float jumpSeconds = .44f;
        [SerializeField, Min(.2f)] private float glanceSeconds = 1.18f;
        [SerializeField, Min(.1f)] private float fleeSeconds = .72f;
        [Tooltip("중간 보스 처치 제한 시간(초). 필드 확장이 끝난 뒤부터 센다.")]
        [SerializeField, Min(.1f)] private float fightSeconds = 120f;
        [Tooltip("최종 보스(영혼 사냥꾼) 처치 제한 시간(초). 5분(#684, AD4-07). 필드 확장이 끝난 뒤부터 센다.")]
        [SerializeField, Min(.1f)] private float finalFightSeconds = 300f;
        [Tooltip("켜면 제한 시간 만료 때 바로 게임 오버 대신 시간 종료 보스 점프 일격(#686)을 시작한다. 3보스 모두 점프 일격으로 정해져(AD-Q53) 기본은 켬. 시작하지 못하면 기존대로 게임 오버.")]
        [SerializeField] private bool useJumpStrikeOnTimeout = true;
        [Tooltip("보스가 나타나면 카메라가 보스 중앙으로 이동하는 시간(초). 임시값.")]
        [SerializeField, Min(0f)] private float cameraFocusSeconds = .6f;
        [Tooltip("카메라가 먼저 이동한 뒤 보스 몸체·포탈을 보여 주기까지의 시간(초, 시험값).")]
        [SerializeField, Min(0f)] private float cameraLeadSeconds = 1f;
        [Tooltip("발 위치 기준 카메라 초점 오프셋(월드 유닛, 시험값). 스프라이트 셀의 투명 여백과 무관하게 몸체·발밑 효과를 함께 비춘다.")]
        [SerializeField] private Vector2 entranceFocusOffset = new Vector2(0f, .4f);
        [Tooltip("영역 전개가 끝나고 카메라가 플레이어로 돌아오는 시간(초). 임시값.")]
        [SerializeField, Min(0f)] private float cameraReturnSeconds = .5f;
        [Tooltip("보스가 나타나는 순간 흔들림 단계.")]
        [SerializeField] private ShakeLevel entranceShakeLevel = ShakeLevel.Boss;

        // 이동이 잠긴 등장 연출 동안 플레이어를 지키는 무적 시간. 매 프레임 이 길이로 갱신하고, 연출이 끝나면 자연히 풀린다.
        // 다른 무적(빙의 연출 등)보다 짧으면 GrantInvincibility가 더 긴 쪽을 유지하므로 덮어쓰지 않는다.
        private const float CinematicProtectionSeconds = 0.25f;

        private enum Phase { Idle, Warning, Entrance, Fight }

        private sealed class Actor
        {
            public EnemyLifecycle2D Enemy;
            public EnemyAnimator2D Visual;
            public Transform VisualTransform;
            public Vector3 VisualPosition;
            public Vector3 Start;
            public Vector3 Exit;
            public Rigidbody2D Body;
            public Vector2 Velocity;
            public GameObject Alert;
            public int InitialDirection;
            public int ShownDirection = -1;
            public bool Walking;
            public bool LookAround;
            public bool WasSimulated;
            public bool WasBrainEnabled;
            public bool WasInvulnerable;
        }

        private readonly List<Actor> actors = new List<Actor>();
        private readonly List<GameObject> offscreenEnemies = new List<GameObject>();
        private readonly List<Behaviour> encounterSuspended = new List<Behaviour>();
        private readonly List<Behaviour> introSuspended = new List<Behaviour>();
        private BossDirector director;
        private Phase phase;
        private Action spawn;
        private BossEntrance entrance;
        private int bossIndex = -1;
        private float elapsed;
        private bool fleeSoundPlayed;
        // 카메라 선이동·포탈 상승이 끝난 뒤 흐른 컷씬 시간. 대사 선택과 전투 잠금에 쓴다(#565).
        private float cutsceneElapsed;
        // 설정 화면의 스토리 끄기(#518)면 컷씬 대사를 건너뛴다. 등장마다 시작 때 한 번 정해 중간에 바뀌어도 어긋나지 않는다.
        private bool cutsceneEnabled;
        private UnityEngine.UI.Text dialogueText;
        private GameObject activeBoss;
        // 시간 종료 점프 일격(#686)의 대사. 값이 있으면 RefreshUi가 가운데 대사 화면을 이 문구로 유지한다.
        private string overrideLine;
        private string warningLine;
        private float remaining;
        private bool limited;
        private float flashRemaining;
        private bool bound;
        private CameraFollow2D cameraFocus;
        private PlayerStateController attackOwner;
        private PlayerStateController drainOwner;
        private bool previousAttackSuspension;
        private bool previousSoulTimerSuspension;
        // 중간 보스 처치 대사(#693). 값이 0 이상이면 그 보스의 처치 대사를 가운데 대사 화면에 보여 주는 중이다.
        // 죽을 때 슬로우(#725)와 겹쳐도 길이가 늘지 않도록 실제 시간(unscaled)으로 센다. 일시정지 중에는 Update가 멈춰 같이 멈춘다.
        private int defeatLineBoss = -1;
        private float defeatLineElapsed;
        private bool defeatLineStarted;
        private BossDeathSequence defeatLineDeath;
        private float defeatLineWait;
        private const float MaxDefeatWaitSeconds = 6f;

        /// <summary>#624: 가운데 경고를 별도 혼잣말 UI로 전달한다. 컷신과 시간에는 영향이 없다.</summary>
        public event Action<string> WarningRequested;

        /// <summary>
        /// #738: 중간 보스 처치 대사가 끝났거나, 처치 대사 없이 건너뛰기로 정해졌을 때 보스마다 한 번 알린다(인자: 보스 등장 인덱스).
        /// 발행 시점은 (a) 대사가 끝나 BossDefeat 정지를 푼 직후 (b) 스토리 끄기·대사 없음·정지를 걸 수 없음으로 건너뛰기로 정한 시점
        /// (c) 새 보스 등장이 남은 대사를 끊을 때다. 게임 오버·새 런·타이틀 복귀로 중단될 때는 발행하지 않는다(받는 쪽이 자기 취소 규칙으로 정리한다).
        /// 건너뛰는 경우는 같은 처치의 BossDirector.BossKilled보다 먼저 발행된다(BossDefeated가 BossKilled 직전에 불리므로).
        /// </summary>
        public static event Action<int> KillDialogueFinished;

        public bool IsCinematic => phase == Phase.Warning || phase == Phase.Entrance;
        /// <summary>카메라 선이동부터 필드 확장 완료까지. 적 경고·도주 단계는 포함하지 않는다.</summary>
        public bool IsEntrancePresentation => phase == Phase.Entrance;
        public float PresentationLeadSeconds => phase == Phase.Entrance && bound && view != null &&
            view.GetComponent<CameraFollow2D>() != null ? Mathf.Max(cameraLeadSeconds, cameraFocusSeconds) : 0f;
        public float RemainingSeconds => remaining;
        public int EncounterBossIndex => bossIndex;
        /// <summary>보스 등장 연출이나 전투가 진행 중인지(HUD가 '다음 보스' 대신 제한 시간을 보여 줄 때 쓴다).</summary>
        public bool IsEncounterActive => phase != Phase.Idle;
        /// <summary>
        /// 보스 대사 구간인지: 등장 연출(경고·등장 대사)이거나, 처치 대사가 아직 끝나지 않았을 때(처치 슬로우·쓰러짐 대기 포함).
        /// 플레이어가 이 동안 빙의·이탈을 하지 못하게 PossessionSystem이 읽는다.
        /// </summary>
        public bool IsBossDialogueActive => IsCinematic || defeatLineBoss >= 0;
        /// <summary>처치 제한 시간이 흐르는 중인지. 등장 연출 중과 시간 종료 연출이 시작된 뒤에는 false. 최종 보스도 5분 제한이 있다(#684).</summary>
        public bool HasTimeLimit => limited;

        private void OnEnable()
        {
            director = GetComponent<BossDirector>();
            if (flow == null || clock == null || spawner == null || collapse == null || view == null) return;
            director.BossSpawned += OnBossSpawned;
            director.BossDefeated += OnBossDefeated;
            flow.RunResetRequested += ResetSequence;
            flow.StateChanged += OnStateChanged;
            bound = true;
            RefreshUi();
        }

        private void OnDisable()
        {
            if (bound)
            {
                director.BossSpawned -= OnBossSpawned;
                director.BossDefeated -= OnBossDefeated;
                flow.RunResetRequested -= ResetSequence;
                flow.StateChanged -= OnStateChanged;
                bound = false;
            }
            ResetSequence();
        }

        public bool TryBegin(Action spawnBoss)
        {
            if (!bound || !isActiveAndEnabled || !flow.IsPlaying || phase != Phase.Idle || spawnBoss == null)
                return false;

            // 이전 보스의 처치 대사가 남아 있어도 새 등장 연출이 우선한다(#693). 끊긴 대사도 종료로 알려 대기 중인 웨이브를 푼다(#738).
            FinishDefeatLines();
            phase = Phase.Warning;
            WarningRequested?.Invoke(WarningLine());
            fleeSoundPlayed = false;
            elapsed = 0f;
            spawn = spawnBoss;
            Suspend(clock, introSuspended);
            Suspend(movement, introSuspended);
            attackOwner = collapse.GetComponent<PlayerStateController>();
            if (attackOwner != null)
            {
                previousAttackSuspension = attackOwner.IsAttackSuspended;
                attackOwner.IsAttackSuspended = true;
                previousSoulTimerSuspension = attackOwner.IsSoulTimerSuspended;
                attackOwner.IsSoulTimerSuspended = true;
            }
            Suspend(spawner, encounterSuspended);
            Suspend(collapse, encounterSuspended);
            // 연출 동안 플레이어는 움직일 수 없으므로 이미 날아오던 적 투사체를 없앤다(PR #335 리뷰 P1).
            EnemyProjectile2D.DestroyAll();
            ProtectPlayer();
            CaptureActors();
            if (shake != null) shake.Shake(ShakeLevel.Boss);
            RefreshUi();
            return true;
        }

        private void Update()
        {
            if (flashRemaining > 0f)
            {
                flashRemaining = Mathf.Max(0f, flashRemaining - Time.unscaledDeltaTime);
                UpdateFlash();
            }

            // 처치 대사는 자기가 건 정지 동안에도 시간이 흘러야 하므로 PLAY 검사보다 먼저 처리한다(#693).
            if (bound && defeatLineBoss >= 0) TickDefeatLines();
            if (!bound || !flow.IsPlaying) return;
            if (IsCinematic) ProtectPlayer();
            if (phase == Phase.Warning)
            {
                elapsed += Time.deltaTime;
                AnimateActors(elapsed - dialogueSeconds);
                if (elapsed >= dialogueSeconds + jumpSeconds + glanceSeconds + fleeSeconds)
                    BeginEntrance();
                RefreshUi();
            }
            else if (phase == Phase.Entrance && entrance != null && entrance.IsPlaying)
            {
                // 컷씬 시간은 카메라 선이동과 포탈 상승이 모두 끝난 뒤부터 센다(#565).
                if (entrance.RemainingPresentationSeconds <= 0f) cutsceneElapsed += Time.deltaTime;
                RefreshUi();
            }
            else if (phase == Phase.Entrance && (entrance == null || !entrance.IsPlaying))
            {
                ReleaseCameraFocus(cameraReturnSeconds);
                ReleaseIntro();
                // 2026-11-12 개정(01 §17): 생성·붕괴와 화면 밖 적은 등장 연출(컷씬·필드 확장) 동안만 멈춘다.
                // 필드 확장이 끝나 전투가 시작되면 보스전 중에도 다시 돌아간다.
                ReleaseEncounterHolds();
                // 3보스 모두 처치 제한 시간이 있다: 중간 보스 120초, 영혼 사냥꾼 5분(#684, AD4-07이 #315의 '최종 보스 무제한'을 대체).
                // 판별은 BossDefinition.IsFinal 기준이다. 맵 변경 연출·일시정지 등 PAUSE 동안에는 줄지 않는다(LateUpdate).
                var isFinal = director.IsFinalBoss(bossIndex);
                remaining = Mathf.Max(.1f, isFinal ? finalFightSeconds : fightSeconds);
                limited = true;
                // 최종 보스전 내내 육체 붕괴와 영혼 제한 시간이 1.1배 빨리 줄어든다(#553, AD-MP07). 전투가 끝나거나 새 런이면 EndEncounter가 원복한다.
                if (isFinal) SetFinalBossDrain(true);
                phase = Phase.Fight;
                RefreshUi();
            }
        }

        private void LateUpdate()
        {
            // Resolve after normal combat updates so a killing blow on the last frame can finish the fight.
            if (phase != Phase.Fight || !flow.IsPlaying || !limited) return;
            remaining = Mathf.Max(0f, remaining - Time.deltaTime);
            RefreshUi();
            if (remaining > 0f) return;
            // #686: 켜져 있으면 점프 일격이 대신 처리한다(시작하지 못하면 기존대로 게임 오버). 한 번만 시작하도록 제한은 해제한다.
            if (useJumpStrikeOnTimeout && TryBeginJumpStrike())
            {
                limited = false;
                return;
            }

            flashRemaining = .28f;
            UpdateFlash();
            flow.GameOver();
        }

        private bool TryBeginJumpStrike()
        {
            if (activeBoss == null) return false;
            var strike = GetComponent<SoulShift.Player.BossTimeOverJumpStrike>();
            if (strike == null) strike = gameObject.AddComponent<SoulShift.Player.BossTimeOverJumpStrike>();
            return strike.Begin(activeBoss, bossIndex);
        }

        /// <summary>시간 종료 대사(#686)를 가운데 대사 화면에 표시한다. HideOverrideLine 전까지 RefreshUi가 지우지 않는다.</summary>
        public void ShowOverrideLine(string line)
        {
            overrideLine = line;
            RefreshUi();
        }

        public void HideOverrideLine()
        {
            overrideLine = null;
            RefreshUi();
        }

        private void CaptureActors()
        {
            var glances = 0;
            foreach (var enemy in FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.InstanceID))
            {
                if (enemy.gameObject.scene != gameObject.scene || enemy.Health == null ||
                    !enemy.Health.IsAlive || enemy.Brain == null || enemy.GetComponent<BossEntrance>() != null)
                    continue;

                var position = enemy.transform.position;
                var screen = view.WorldToViewportPoint(position);
                if (screen.z <= 0f || screen.x < 0f || screen.x > 1f || screen.y < 0f || screen.y > 1f)
                {
                    // Existing enemies outside the shot must not walk in during the encounter.
                    offscreenEnemies.Add(enemy.gameObject);
                    enemy.gameObject.SetActive(false);
                    continue;
                }

                var visual = enemy.GetComponentInChildren<EnemyAnimator2D>();
                var body = enemy.GetComponent<Rigidbody2D>();
                var actor = new Actor
                {
                    Enemy = enemy,
                    Visual = visual,
                    VisualTransform = visual != null && visual.transform != enemy.transform ? visual.transform : null,
                    Start = position,
                    Exit = ExitPosition(screen, position.z),
                    InitialDirection = visual != null ? visual.DirectionIndex : 0,
                    LookAround = glances++ < 2,
                    Body = body,
                    Velocity = body != null ? body.linearVelocity : Vector2.zero,
                    WasSimulated = body != null && body.simulated,
                    WasBrainEnabled = enemy.Brain.enabled,
                    WasInvulnerable = enemy.Health.IsInvulnerable,
                };
                if (actor.VisualTransform != null) actor.VisualPosition = actor.VisualTransform.localPosition;
                actors.Add(actor);
                enemy.Health.IsInvulnerable = true;
                enemy.Brain.enabled = false;
                if (body != null) body.simulated = false;
                Pose(actor, false, actor.InitialDirection);
            }
        }

        private Vector3 ExitPosition(Vector3 screen, float worldZ)
        {
            var start = view.ViewportToWorldPoint(screen);
            var left = view.ViewportToWorldPoint(new Vector3(-.10f, screen.y, screen.z));
            var right = view.ViewportToWorldPoint(new Vector3(1.10f, screen.y, screen.z));
            var bottom = view.ViewportToWorldPoint(new Vector3(screen.x, -.14f, screen.z));
            var top = view.ViewportToWorldPoint(new Vector3(screen.x, 1.14f, screen.z));
            var exit = (left - start).sqrMagnitude <= (right - start).sqrMagnitude ? left : right;
            if ((bottom - start).sqrMagnitude < (exit - start).sqrMagnitude) exit = bottom;
            if ((top - start).sqrMagnitude < (exit - start).sqrMagnitude) exit = top;
            exit.z = worldZ;
            return exit;
        }

        private void AnimateActors(float reactionTime)
        {
            if (reactionTime < 0f) return;
            var runTime = reactionTime - jumpSeconds - glanceSeconds;
            if (runTime >= 0f && !fleeSoundPlayed)
            {
                fleeSoundPlayed = true;
                SoulSfx.Play("cinematic.flee", .25f);
            }
            foreach (var actor in actors)
            {
                if (actor.Enemy == null) continue;
                if (actor.Alert == null && runTime < 0f) actor.Alert = CreateAlert(actor);
                var jumpT = Mathf.Clamp01(reactionTime / jumpSeconds);
                var lift = runTime < 0f ? .55f * 4f * jumpT * (1f - jumpT) : 0f;
                if (actor.VisualTransform != null)
                    actor.VisualTransform.localPosition = actor.VisualPosition + Vector3.up * lift;
                if (actor.Alert != null)
                {
                    actor.Alert.transform.position = AlertPosition(actor, lift);
                    actor.Alert.SetActive(runTime < .12f);
                }

                if (runTime >= 0f)
                {
                    var t = Mathf.Clamp01(runTime / fleeSeconds);
                    actor.Enemy.transform.position = Vector3.Lerp(actor.Start, actor.Exit, t);
                    Pose(actor, true, EnemyAnimator2D.DirectionFromVector(actor.Exit - actor.Start));
                }
                else if (actor.LookAround && reactionTime >= jumpSeconds + .12f)
                {
                    var direction = reactionTime - jumpSeconds - .12f < (glanceSeconds - .12f) * .5f ? 2 : -2;
                    Pose(actor, false, (actor.InitialDirection + direction + 8) % 8);
                }
            }
        }

        private static void Pose(Actor actor, bool walking, int direction)
        {
            if (actor.Visual == null || (actor.ShownDirection == direction && actor.Walking == walking)) return;
            actor.ShownDirection = direction;
            actor.Walking = walking;
            actor.Visual.PlayOneShot(walking ? "Walk_" : "Idle_", direction, 60f);
        }

        private GameObject CreateAlert(Actor actor)
        {
            if (alertSprite == null) return null;
            var marker = new GameObject("BossArrivalAlert");
            marker.transform.SetParent(actor.Enemy.transform, false);
            var renderer = marker.AddComponent<SpriteRenderer>();
            renderer.sprite = alertSprite;
            if (alertMaterial != null) renderer.sharedMaterial = alertMaterial;
            var enemyRenderer = actor.Enemy.GetComponentInChildren<SpriteRenderer>();
            if (enemyRenderer != null)
            {
                renderer.sortingLayerID = enemyRenderer.sortingLayerID;
                renderer.sortingOrder = enemyRenderer.sortingOrder + 100;
            }
            return marker;
        }

        private static Vector3 AlertPosition(Actor actor, float lift)
        {
            var pos = actor.Enemy.transform.position;
            var renderer = actor.Visual != null ? actor.Visual.GetComponent<SpriteRenderer>() : null;
            pos.y = renderer != null ? renderer.bounds.max.y + .1f : pos.y + 1f + lift;
            return pos;
        }

        private void BeginEntrance()
        {
            ReleaseActors(escaped: true);
            phase = Phase.Entrance;
            cutsceneElapsed = 0f;
            cutsceneEnabled = GameSettings.StoryPlaybackAllowed;
            var callback = spawn;
            spawn = null;
            callback?.Invoke();
            if (bossIndex < 0) ResetSequence();
        }

        private void OnBossSpawned(int index, GameObject boss)
        {
            if (phase != Phase.Entrance) return;
            bossIndex = index;
            activeBoss = boss;
            entrance = boss.GetComponent<BossEntrance>();
            if (entrance == null) return;
            // 보스가 나타나는 순간 흔들고, 카메라를 보스 중앙으로 옮긴다. 영역 전개가 끝나면 ReleaseCameraFocus가 되돌린다.
            if (shake != null) shake.Shake(entranceShakeLevel);
            var follow = view != null ? view.GetComponent<CameraFollow2D>() : null;
            if (follow != null)
            {
                // Full Rect 셀에는 투명 여백이 크므로 renderer.bounds를 시각적 몸체 크기로 쓰지 않는다.
                follow.SetFocusWithOffset(boss.transform, entranceFocusOffset, cameraFocusSeconds);
                cameraFocus = follow;
            }
            // 컷씬(③, #565): 포탈 상승이 끝난 뒤에도 대사를 보여 주는 동안, 그리고 필드 확장(④)이 끝날 때까지 전투를 잠근다.
            // 필드 확장 쪽이 없는 Scene에서도 컷씬은 이 잠금만으로 보인다.
            var cutsceneSeconds = CutsceneSecondsFor(index);
            BossMapThemeController themeController = null;
            foreach (var theme in FindObjectsByType<BossMapThemeController>(FindObjectsSortMode.None))
            {
                if (theme.gameObject.scene != gameObject.scene) continue;
                themeController = theme;
                break;
            }

            if (cutsceneSeconds > 0f || themeController != null)
            {
                entrance.HoldCombatWhile(() =>
                    (cutsceneSeconds > 0f && cutsceneElapsed < cutsceneSeconds)
                    || (themeController != null && themeController.isActiveAndEnabled &&
                        themeController.ActiveThemeIndex == index && themeController.IsTransitioning));
            }
        }

        private void OnBossDefeated(int index, int coins, int hp)
        {
            if (index != bossIndex)
            {
                // 이 시퀀스가 맡은 보스가 아니면 처치 대사도 없다(#738).
                KillDialogueFinished?.Invoke(index);
                return;
            }
            // ResetSequence가 activeBoss를 지우므로 사망 연출을 기다릴 본체를 먼저 잡아 둔다.
            var body = activeBoss;
            ResetSequence();
            BeginDefeatLines(index, body);
        }

        // 처치 대사를 끝낸다: 정지를 풀고 나서 종료 신호를 보낸다(#738). 중단 경로는 ClearDefeatLines만 쓴다.
        private void FinishDefeatLines()
        {
            var boss = defeatLineBoss;
            ClearDefeatLines();
            if (boss >= 0) KillDialogueFinished?.Invoke(boss);
        }

        // 처치 대사(#693): 보스 등장 때와 같은 가운데 대사 화면을 쓴다. 대사가 나오는 동안 PauseReason.BossDefeat로
        // 플레이어·적·잡몹·붕괴·타이머를 모두 멈추고, 끝나면 이 사유만 풀어 인게임으로 돌아간다.
        // 스토리 끄기(#518)면 건너뛰고, 최종 보스는 대사가 없다(컷씬이 대신한다).
        private void BeginDefeatLines(int index, GameObject body)
        {
            if (dialogue == null || !GameSettings.StoryPlaybackAllowed || BossArrivalDialogue.DefeatTotalSeconds(index) <= 0f)
            {
                KillDialogueFinished?.Invoke(index); // 대사를 건너뛰기로 정한 시점(#738)
                return;
            }
            // 보스가 쓰러져 눕는 순간(사망 클립이 끝난 때) 대사를 띄운다. 맵 복귀(바닥 확장)는 BossMapThemeController가 같은 시점까지 미룬다.
            // 처치 슬로우(#725)도 끝난 뒤여야 한다. 정지가 슬로우를 끊지 않게 TickDefeatLines가 기다렸다가 건다.
            defeatLineBoss = index;
            defeatLineElapsed = 0f;
            defeatLineStarted = false;
            defeatLineDeath = body != null ? body.GetComponent<BossDeathSequence>() : null;
            defeatLineWait = 0f;
        }

        private void TickDefeatLines()
        {
            if (!defeatLineStarted)
            {
                if (!flow.IsPlaying || flow.IsSlowMotionActive) return;
                // 사망 연출이 있으면 다 눕기 전에는 기다린다. 본체가 이미 정리돼 참조가 사라졌으면 기다리지 않는다.
                // 연출이 시작되지 않는 예외에 대비해 실제 시간으로 상한을 둔다.
                if (defeatLineDeath != null && !defeatLineDeath.IsLyingDown && !defeatLineDeath.IsCompleted
                    && (defeatLineWait += Time.unscaledDeltaTime) < MaxDefeatWaitSeconds) return;
                // 플레이어가 죽는 중이거나 정지를 걸 수 없으면 대사를 건너뛴다.
                if (!flow.Hold(PauseReason.BossDefeat, this))
                {
                    // 플레이어가 죽는 중이면 곧 게임 오버로 예약이 취소되므로 신호를 보내지 않는다(#738).
                    if (flow.IsDefeatPending) ClearDefeatLines(); else FinishDefeatLines();
                    return;
                }
                defeatLineStarted = true;
                RefreshUi();
                return;
            }

            // 새 런 등으로 정지가 밖에서 풀렸으면 대사도 끝낸다.
            if (!flow.IsPausedFor(PauseReason.BossDefeat)) { ClearDefeatLines(); RefreshUi(); return; }
            // ESC 메뉴·개발자 창 같은 다른 정지가 겹친 동안에는 대사 시간도 멈춘다.
            if (HasOtherPauseReason()) return;

            defeatLineElapsed += Time.unscaledDeltaTime;
            if (defeatLineElapsed >= BossArrivalDialogue.DefeatTotalSeconds(defeatLineBoss)) FinishDefeatLines();
            RefreshUi();
        }

        private bool HasOtherPauseReason()
        {
            foreach (PauseReason reason in Enum.GetValues(typeof(PauseReason)))
                if (reason != PauseReason.BossDefeat && flow.IsPausedFor(reason)) return true;
            return false;
        }

        private void ClearDefeatLines()
        {
            var wasStarted = defeatLineStarted;
            defeatLineBoss = -1;
            defeatLineElapsed = 0f;
            defeatLineStarted = false;
            defeatLineDeath = null;
            defeatLineWait = 0f;
            if (wasStarted && flow != null) flow.Release(PauseReason.BossDefeat, this);
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play && next != GameState.Pause)
            {
                // Keep the timeout flash alive over the result screen.
                EndEncounter();
                ClearDefeatLines();
            }
            RefreshUi();
        }

        private void ResetSequence()
        {
            EndEncounter();
            ClearDefeatLines();
            flashRemaining = 0f;
            UpdateFlash();
            RefreshUi();
        }

        private void EndEncounter()
        {
            if (phase == Phase.Idle) return;
            SetFinalBossDrain(false);
            ReleaseActors(escaped: false);
            // 재시작·게임 오버·보스 처치·중단 어디서 끝나도 카메라는 플레이어로 돌아온다.
            ReleaseCameraFocus(cameraReturnSeconds);
            ReleaseIntro();
            // 연출 도중에 끝난 경우(재시작·게임 오버·중단)에도 남은 정지를 모두 푼다. 전투 중이면 이미 풀려 있다.
            ReleaseEncounterHolds();
            if (IsCinematic && shake != null) shake.Cancel();
            if (entrance != null && entrance.IsPlaying) entrance.Skip();
            phase = Phase.Idle;
            spawn = null;
            entrance = null;
            bossIndex = -1;
            remaining = 0f;
            limited = false;
            activeBoss = null;
            overrideLine = null;
        }

        // 최종 보스전 붕괴·영혼 시간 소모 배율(#553). 켠 쪽 플레이어를 기억해 두었다가 끌 때 그대로 되돌린다(여러 번 불러도 안전).
        private void SetFinalBossDrain(bool on)
        {
            if (on)
            {
                drainOwner = collapse != null ? collapse.GetComponent<PlayerStateController>() : null;
                if (drainOwner != null) drainOwner.DrainSpeedMultiplier = PlayerDrainRules.FinalBossFightMultiplier;
                return;
            }

            if (drainOwner != null) drainOwner.DrainSpeedMultiplier = PlayerDrainRules.NormalMultiplier;
            drainOwner = null;
        }

        // 여러 번 불러도 안전하다(처음 한 번만 풀고 참조를 비운다).
        private void ReleaseCameraFocus(float returnSeconds)
        {
            if (cameraFocus == null) return;
            cameraFocus.ClearFocus(returnSeconds);
            cameraFocus = null;
        }

        private void ReleaseActors(bool escaped)
        {
            foreach (var actor in actors)
            {
                if (actor.Alert != null) Destroy(actor.Alert);
                if (actor.Enemy == null) continue;
                if (escaped)
                {
                    Destroy(actor.Enemy.gameObject);
                    continue;
                }
                actor.Enemy.transform.position = actor.Start;
                if (actor.VisualTransform != null) actor.VisualTransform.localPosition = actor.VisualPosition;
                if (actor.Visual != null) actor.Visual.CancelOneShot();
                if (actor.Body != null)
                {
                    actor.Body.simulated = actor.WasSimulated;
                    actor.Body.linearVelocity = actor.Velocity;
                }
                actor.Enemy.Health.IsInvulnerable = actor.WasInvulnerable;
                actor.Enemy.Brain.enabled = actor.WasBrainEnabled;
            }
            actors.Clear();
        }

        // 피할 수 없는 연출 중에 남은 공격(지속 피해·늦게 도착한 판정 등)으로 죽지 않게 짧은 무적을 갱신한다.
        private void ProtectPlayer()
        {
            if (attackOwner != null) attackOwner.GrantInvincibility(CinematicProtectionSeconds);
        }

        private static void Suspend(Behaviour item, List<Behaviour> suspended)
        {
            if (item == null || !item.enabled) return;
            suspended.Add(item);
            item.enabled = false;
        }

        private void ReleaseIntro()
        {
            if (attackOwner != null)
            {
                attackOwner.IsAttackSuspended = previousAttackSuspension;
                attackOwner.IsSoulTimerSuspended = previousSoulTimerSuspension;
            }
            attackOwner = null;
            Restore(introSuspended);
        }

        // 연출 동안 꺼 둔 생성·붕괴를 다시 켜고, 화면 밖에서 대기시킨 적을 되돌려 다시 추적하게 한다.
        // 여러 번 불러도 안전하다(목록을 비운다).
        private void ReleaseEncounterHolds()
        {
            foreach (var enemy in offscreenEnemies)
                if (enemy != null) enemy.SetActive(true);
            offscreenEnemies.Clear();
            Restore(encounterSuspended);
        }

        private static void Restore(List<Behaviour> suspended)
        {
            foreach (var item in suspended)
                if (item != null) item.enabled = true;
            suspended.Clear();
        }

        /// <summary>
        /// 보스 등장 컷씬(③, #565) 길이(초). 포탈 상승이 끝난 뒤 대사를 보여 주는 동안 필드 확장이 기다리도록
        /// BossMapThemeController가 시작 지연에 더한다. 등장 연출 중이 아니거나 대사 화면이 없으면 0이다.
        /// </summary>
        public float CutsceneSecondsFor(int bossIndex)
        {
            return bound && phase == Phase.Entrance && dialogue != null && cutsceneEnabled
                ? BossArrivalDialogue.TotalSeconds(bossIndex)
                : 0f;
        }

        private void RefreshUi()
        {
            var playing = bound && flow.IsPlaying;
            if (dialogue != null)
            {
                var cutsceneLine = playing && phase == Phase.Entrance && cutsceneEnabled && entrance != null
                        && entrance.RemainingPresentationSeconds <= 0f
                    ? BossArrivalDialogue.LineAt(bossIndex, cutsceneElapsed)
                    : null;
                if (bound && defeatLineStarted) cutsceneLine = BossArrivalDialogue.DefeatLineAt(defeatLineBoss, defeatLineElapsed);
                // 경고는 WarningRequested로 오른쪽 위 UI가 표시한다(#624).
                // 시간 종료 대사(#686)는 일시정지 중에도 보여야 하므로 우선한다.
                if (!string.IsNullOrEmpty(overrideLine)) cutsceneLine = overrideLine;
                SetDialogueText(cutsceneLine);
                dialogue.SetActive(cutsceneLine != null);
            }
            // 제한 시간 글자는 HUDController 한 곳에서만 보여 준다(#318). 여기서는 표시하지 않는다.
        }

        // 기존 경고 원문은 한 번 기억해 혼잣말 UI에 전달한다. 가운데 화면은 컷신 대사만 쓴다.
        private string WarningLine()
        {
            if (dialogue == null) return SoulShift.Player.Monologue.SoulMonologueCatalog.Text(SoulShift.Player.Monologue.SoulMonologueCue.BossWarning);
            if (dialogueText == null) dialogueText = dialogue.GetComponentInChildren<UnityEngine.UI.Text>(true);
            if (warningLine == null && dialogueText != null) warningLine = dialogueText.text;
            return string.IsNullOrEmpty(warningLine) ? SoulShift.Player.Monologue.SoulMonologueCatalog.Text(SoulShift.Player.Monologue.SoulMonologueCue.BossWarning) : warningLine;
        }

        private void SetDialogueText(string value)
        {
            if (dialogue == null) return;
            if (dialogueText == null) dialogueText = dialogue.GetComponentInChildren<UnityEngine.UI.Text>(true);
            if (dialogueText != null && value != null && dialogueText.text != value) dialogueText.text = value;
        }

        private void UpdateFlash()
        {
            if (timeoutFlash == null) return;
            timeoutFlash.gameObject.SetActive(flashRemaining > 0f);
            timeoutFlash.color = new Color(.94f, .26f, .29f, .65f * Mathf.Clamp01(flashRemaining / .28f));
        }
    }
}
