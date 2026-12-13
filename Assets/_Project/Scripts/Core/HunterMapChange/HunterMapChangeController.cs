using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Integration;
using SoulShift.MapEffects;
using SoulShift.MapEffectsIntegration;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.HunterMapChange
{
    /// <summary>
    /// 영혼 사냥꾼 맵 변경(#552): 사냥꾼이 나타나면 쓸 수 있는 맵 중 무작위 하나를 켜고, 전투 시간 30초마다 현재 맵을 뺀 나머지 중 하나로 바꾼다.
    /// - 전환 연출(낫 들기 0.7 → 섬광 0.3 → 맵 확산 1.5)은 단계 이벤트로 알리고(<see cref="PhaseChanged"/>), 낫 동작·섬광 그림은 구독자가 맡는다.
    /// - 확산 단계에서는 <see cref="HunterMapSpread"/>가 보스 발밑에서부터 타일을 뒤집어 새 맵을 드러낸다.
    /// - 첫 맵은 사냥꾼 등장 필드 확장의 경계를 따라 펼쳐지며 그동안 맵 효과는 멈춘다. 처치하면 효과는 바로 지우고 화면만 되돌아가는 경계를 따라 접힌다.
    /// - 확산 연출을 준비하다 실패하면 기록만 남기고 연출 없이 진행한다. 맵 전환·전투 종료와 같은 알림을 받는 다른 처리를 막지 않는다.
    /// - 연출 동안 GameFlow를 <see cref="PauseReason.MapChange"/>로 멈춰 전투·스킬·생성·진행 시간·맵 효과 타이머가 모두 멈추고, 끝나면 이 사유만 푼다.
    /// - 이전 맵은 확산이 시작될 때 지우고(<see cref="IHunterMapHandle.Deactivate"/>) 새 맵을 켠다. 새 맵 효과·면역은 전투가 재개된 뒤 적용된다.
    /// - 30초는 새 맵으로 전투가 재개된 뒤부터 센다. 진행 중인 보스 공격(예고·실행)이 끝날 때까지 전환을 미룬다.
    /// 어댑터는 <see cref="IHunterMapHandle"/>을 구현한 컴포넌트를 Scene에서 찾는다. 지금은 공포 묘지·마력 유적이며 용암·발판은 해당 PR 병합 뒤 같은 인터페이스로 합류한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HunterMapChangeController : MonoBehaviour
    {
        private const int FinalBossIndex = 2;

        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private BossDirector bossDirector;

        [Header("맵 변경 카메라 (#649, 기존 등장 연출 기준의 조정 가능 값)")]
        [SerializeField] private Camera viewCamera;
        [SerializeField, Min(0f)] private float cameraFocusSeconds = .6f;
        [SerializeField, Min(0f)] private float cameraReturnSeconds = .5f;
        [SerializeField] private Vector2 cameraFocusOffset = new Vector2(0f, .4f);
        private CameraFollow2D transitionCamera;
        private readonly List<IHunterMapHandle> handles = new List<IHunterMapHandle>();
        private readonly List<MapEffectMap> pool = new List<MapEffectMap>();
        private System.Random random;
        private Func<bool> patternBusy;
        private GameObject boss;
        private IHunterMapHandle current;
        private IHunterMapHandle target;
        private bool encounterActive;
        private bool directorSubscribed;
        private bool flowSubscribed;
        private bool holdsPause;
        private float transitionElapsed;
        private HunterMapSpread spread;
        private int spreadSeed;
        // 보스 필드 확장을 따라가는 중이면 따라갈 테마 번호(-1은 원래 맵으로 복귀).
        private BossMapThemeController followed;
        private int followedTheme;
        private bool following;
        private MapEffectHost heldHost;
        // 이번 프레임에 새 맵을 만들었으면 다음 프레임의 연출 시간만 제한한다.
        private bool builtMap;

        /// <summary>확산 중인 경계의 중심. 확산 중이 아니면 (0,0).</summary>
        public Vector2 SpreadOrigin => spread != null ? spread.Origin : Vector2.zero;

        /// <summary>확산 중인 경계의 반지름(유닛). 확산 중이 아니면 0.</summary>
        public float SpreadFrontRadius => spread != null ? spread.FrontRadius : 0f;

        /// <summary>#742: 맵 확산·필드 확장 연출이 진행 중이면 true. 공포 묘지 회색 필터가 확장이 끝난 뒤에 켜지도록 기다리는 신호다(읽기 전용).</summary>
        public bool IsRevealing => spread != null;

        /// <summary>A 표시 전용 읽기. 보스/단계 시간의 소유권은 이 컨트롤러에 있다.</summary>
        public GameObject ActiveBoss => boss;
        public float TransitionElapsed => transitionElapsed;

        public bool IsEncounterActive => encounterActive;
        public bool IsTransitioning => Phase != HunterMapChangePhase.None;
        public HunterMapChangePhase Phase { get; private set; }

        /// <summary>새 맵 전투 재개 뒤부터 센 전투 시간(초).</summary>
        public float CombatSeconds { get; private set; }

        /// <summary>지금 켜져 있는 맵. 없으면 None.</summary>
        public MapEffectMap CurrentMap => current != null ? current.Map : MapEffectMap.None;

        /// <summary>전환 중이면 바꿀 목표 맵. 아니면 None.</summary>
        public MapEffectMap TargetMap => IsTransitioning && target != null ? target.Map : MapEffectMap.None;

        /// <summary>지금까지 끝낸 맵 변경 횟수(첫 맵 선택은 세지 않는다).</summary>
        public int ChangeCount { get; private set; }

        /// <summary>맵 변경 연출 단계가 바뀔 때(Raise → Flash → Spread → None).</summary>
        public event Action<HunterMapChangePhase, MapEffectMap> PhaseChanged;

        /// <summary>새 맵이 켜졌을 때(첫 맵 포함). 확산 연출은 이 시점부터 Spread 단계 동안 보여 준다.</summary>
        public event Action<MapEffectMap> MapActivated;

        /// <summary>쓸 수 있는 맵 종류(어댑터가 찾아진 것만).</summary>
        public IReadOnlyList<MapEffectMap> Pool => pool;

        /// <summary>시험용: 난수 생성기(맵 선택 재현).</summary>
        public void SetRandomForTesting(System.Random rng) => random = rng;

        /// <summary>시험용: 보스 공격 진행 여부를 대신 알려 준다.</summary>
        public void SetPatternBusyForTesting(Func<bool> busy) => patternBusy = busy;

        private void OnEnable() => Bind();

        private void Start() => Bind();

        private void OnDisable()
        {
            Unbind();
            EndEncounter();
        }

        private void Bind()
        {
            if (gameFlow == null) gameFlow = GameFlow.Instance;
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            if (bossDirector != null && !directorSubscribed)
            {
                bossDirector.BossSpawned += OnBossSpawned;
                bossDirector.BossDefeated += OnBossDefeated;
                directorSubscribed = true;
            }

            if (gameFlow != null && !flowSubscribed)
            {
                gameFlow.RunResetRequested += EndEncounter;
                gameFlow.StateChanged += OnStateChanged;
                flowSubscribed = true;
            }
        }

        private void Unbind()
        {
            if (bossDirector != null && directorSubscribed)
            {
                bossDirector.BossSpawned -= OnBossSpawned;
                bossDirector.BossDefeated -= OnBossDefeated;
            }

            if (gameFlow != null && flowSubscribed)
            {
                gameFlow.RunResetRequested -= EndEncounter;
                gameFlow.StateChanged -= OnStateChanged;
            }

            directorSubscribed = flowSubscribed = false;
        }

        private void OnBossSpawned(int index, GameObject instance)
        {
            if (index == FinalBossIndex) BeginEncounter(instance);
        }

        private void OnBossDefeated(int index, int coin, int hp)
        {
            if (index != FinalBossIndex) return;
            var theme = FindFirstObjectByType<BossMapThemeController>();
            HunterMapSpread retiring = null;
            if (encounterActive && current != null && theme != null && theme.isActiveAndEnabled)
            {
                EndSpread();
                retiring = TryCreateSpread(theme);
                var leaving = current;
                retiring = TryPresent(retiring, s => s.CaptureOld(leaving));
            }

            EndEncounter();
            retiring = TryPresent(retiring, s => s.Prepare(null));
            if (retiring == null) return;
            spread = retiring;
            Follow(theme, -1);
        }

        // 확산은 화면 연출이다. 준비에 실패하면 기록하고 버려서 맵·전투 흐름은 계속되게 한다.
        private HunterMapSpread TryCreateSpread(BossMapThemeController theme)
        {
            try { return CreateSpread(theme); }
            catch (Exception error) { Debug.LogException(error, this); return null; }
        }

        private HunterMapSpread TryPresent(HunterMapSpread effect, Action<HunterMapSpread> step)
        {
            if (effect == null) return null;
            try { step(effect); return effect; }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                effect.Finish();
                return null;
            }
        }

        private void Follow(BossMapThemeController theme, int themeIndex)
        {
            followed = theme;
            followedTheme = themeIndex;
            following = true;
        }

        // 필드 확장은 Update에서 진행하므로 그 뒤에 따라간다.
        private void LateUpdate()
        {
            if (following && (spread == null || !spread.Follow(followed, followedTheme))) EndSpread();
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            // #781: 게임 오버·클리어 때는 맵을 그대로 두고 그 위에 창만 띄운다. 초기화는 다시 시작(RunResetRequested)과 타이틀(Start)에서 한다.
            if (to == GameState.Start) EndEncounter();
        }

        /// <summary>사냥꾼 전투를 시작한다: 쓸 수 있는 맵을 찾아 첫 맵을 무작위로 켠다. 이미 진행 중이면 처음부터 다시 시작한다.</summary>
        public void BeginEncounter(GameObject hunter)
        {
            EndEncounter();
            DiscoverHandles();
            if (handles.Count == 0)
            {
                Debug.LogWarning("[HunterMapChange] No Hunter map adapters found; map change is disabled.", this);
                return;
            }

            boss = hunter;
            if (random == null) random = new System.Random(unchecked(Environment.TickCount * 397 ^ GetInstanceID()));
            if (patternBusy == null) patternBusy = BossPatternBusy;
            encounterActive = true;
            CombatSeconds = 0f;
            ChangeCount = 0;
            Switch(PickHandle(HunterMapChangeRules.PickFirst(pool, random)));
        }

        /// <summary>사냥꾼 전투를 끝낸다: 정지를 풀고 켜진 맵과 남은 연출을 모두 지운다. 여러 번 불려도 안전하다.</summary>
        public void EndEncounter()
        {
            ReleaseTransitionCamera();
            var wasTransitioning = IsTransitioning;
            Phase = HunterMapChangePhase.None;
            transitionElapsed = 0f;
            ReleasePause();
            EndSpread();
            current?.Deactivate();
            target?.Deactivate();
            current = target = null;
            encounterActive = false;
            CombatSeconds = 0f;
            boss = null;
            if (wasTransitioning) PhaseChanged?.Invoke(HunterMapChangePhase.None, MapEffectMap.None);
        }

        private void Update()
        {
            if (!encounterActive || gameFlow == null) return;
            if (IsTransitioning)
            {
                // 연출은 우리가 건 정지만 남았을 때(다른 정지 사유가 없을 때) 실제 시간으로 진행한다.
                if (!OtherPauseReason())
                {
                    var afterBuild = builtMap;
                    builtMap = false;
                    Advance(HunterMapSpreadRules.CinematicStep(Time.unscaledDeltaTime, afterBuild));
                }

                return;
            }

            if (gameFlow.IsPlaying) Advance(Time.deltaTime);
        }

        /// <summary>
        /// 시간을 흘린다(정지 중이 아닐 때만 호출한다). 전투 중이면 전투 시간을 더하고 주기에 닿으면 연출을 시작하며,
        /// 연출 중이면 연출 시간을 더해 단계를 넘기고 끝나면 전투를 재개한다. 시험에서도 이 함수로 정확한 시간을 준다.
        /// </summary>
        public void Advance(float seconds)
        {
            if (!encounterActive || !(seconds > 0f) || float.IsInfinity(seconds)) return;
            if (IsTransitioning)
            {
                AdvanceTransition(seconds);
                return;
            }

            CombatSeconds += seconds;
            if (HunterMapChangeRules.ShouldBegin(CombatSeconds, patternBusy != null && patternBusy())) BeginTransition();
        }

        private void BeginTransition()
        {
            var next = PickHandle(HunterMapChangeRules.PickNext(pool, CurrentMap, random));
            if (next == null || next == current) { CombatSeconds = 0f; return; }   // 바꿀 맵이 없으면 주기만 다시 센다.
            if (gameFlow != null && !gameFlow.Hold(PauseReason.MapChange, this)) return;   // 정지를 걸 수 없으면 다음 프레임에 다시 시도한다.
            holdsPause = true;
            target = next;
            transitionElapsed = 0f;
            FocusTransitionCamera();
            SetPhase(HunterMapChangePhase.Raise);
        }

        private void AdvanceTransition(float seconds)
        {
            if (transitionCamera != null && (gameFlow == null || !OtherPauseReason())) transitionCamera.AdvanceCinematicFocus(seconds);
            transitionElapsed += seconds;
            var phase = HunterMapChangeRules.PhaseAt(transitionElapsed);
            if (phase == HunterMapChangePhase.Spread && Phase != HunterMapChangePhase.Spread)
            {
                if (Phase == HunterMapChangePhase.Raise) SetPhase(HunterMapChangePhase.Flash);   // 한 번에 건너뛴 경우에도 단계 이벤트는 순서대로 알린다.
                SwapMaps();
                SetPhase(HunterMapChangePhase.Spread);
            }
            else if (phase == HunterMapChangePhase.None)
            {
                if (Phase == HunterMapChangePhase.Raise) SetPhase(HunterMapChangePhase.Flash);
                if (target != null && current != target) SwapMaps();
                if (Phase != HunterMapChangePhase.Spread) SetPhase(HunterMapChangePhase.Spread);
                FinishTransition();
            }
            else if (phase != Phase)
            {
                SetPhase(phase);
            }

            spread?.Sample(HunterMapChangeRules.SpreadProgress(transitionElapsed));
        }

        // 이전 맵을 지우고 새 맵을 켠다. 맵 효과 관리자가 이전 효과를 제거한 뒤 새 효과를 적용한다.
        // 이전 맵의 모습은 확산 연출이 넘겨받아, 경계가 지나간 자리부터 새 맵으로 바뀌어 보인다.
        private void SwapMaps()
        {
            EndSpread();
            var leaving = current;
            spread = TryPresent(TryCreateSpread(FindFirstObjectByType<BossMapThemeController>()), s => s.CaptureOld(leaving));
            current?.Deactivate();
            current = target;
            try
            {
                current.Activate();
            }
            catch
            {
                EndSpread();   // 넘겨받은 옛 화면을 남기지 않는다.
                throw;
            }

            var arriving = current;
            spread = TryPresent(spread, s => s.RevealNew(arriving));

            builtMap = true;
            MapActivated?.Invoke(current.Map);
        }

        private HunterMapSpread CreateSpread(BossMapThemeController theme)
        {
            var bounds = FindFirstObjectByType<MapBounds>();
            if (bounds == null) return null;
            var origin = boss != null ? (Vector2)boss.transform.position : bounds.PlayableArea.center;
            return new HunterMapSpread(transform, bounds.GetComponentInChildren<TilemapRenderer>(),
                theme != null ? theme.FrontStyle(FinalBossIndex) : BossFieldFrontStyle.Fallback, origin, ++spreadSeed);
        }

        private void EndSpread()
        {
            spread?.Finish();
            spread = null;
            following = false;
            followed = null;
            if (heldHost != null) heldHost.ReleaseTransition(this);
            heldHost = null;
        }

        private void FinishTransition()
        {
            ReleaseTransitionCamera();
            var finished = target != null ? target.Map : MapEffectMap.None;
            target = null;
            EndSpread();
            Phase = HunterMapChangePhase.None;
            transitionElapsed = 0f;
            CombatSeconds = 0f;   // 새 맵 전투가 재개된 뒤부터 30초를 센다.
            ChangeCount++;
            ReleasePause();
            PhaseChanged?.Invoke(HunterMapChangePhase.None, finished);
        }

        // 첫 맵. 보스와 필드 테마가 있으면 등장 필드 확장의 경계를 따라 펼치고, 그동안 맵 효과를 멈춘다.
        private void Switch(IHunterMapHandle handle)
        {
            if (handle == null) return;
            current?.Deactivate();
            current = handle;
            var theme = boss != null ? FindFirstObjectByType<BossMapThemeController>() : null;
            try
            {
                if (theme != null && theme.isActiveAndEnabled) spread = TryCreateSpread(theme);
                if (spread != null)
                {
                    heldHost = MapEffectHost.Instance;
                    heldHost.HoldTransition(this);
                }

                current.Activate();
            }
            catch
            {
                EndSpread();   // 효과 정지를 풀고 연출 오브젝트를 지운다.
                current = null;
                throw;
            }

            var first = current;
            spread = TryPresent(spread, s => s.Prepare(first));
            if (spread != null) Follow(theme, FinalBossIndex);
            else EndSpread();   // 연출이 없으면 효과를 멈춰 둘 이유가 없다.

            MapActivated?.Invoke(current.Map);
        }

        private void SetPhase(HunterMapChangePhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase, target != null ? target.Map : MapEffectMap.None);
        }

        private void FocusTransitionCamera()
        {
            ReleaseTransitionCamera();
            if (boss == null) return;
            var camera = viewCamera != null ? viewCamera : Camera.main;
            if (camera == null || camera.gameObject.scene != gameObject.scene) return;
            var follow = camera.GetComponent<CameraFollow2D>();
            if (follow == null) return;
            follow.SetFocusWithOffset(boss.transform, cameraFocusOffset, cameraFocusSeconds);
            transitionCamera = follow;
        }

        private void ReleaseTransitionCamera()
        {
            if (transitionCamera != null) transitionCamera.ClearFocus(cameraReturnSeconds);
            transitionCamera = null;
        }
        private void ReleasePause()
        {
            if (!holdsPause) return;
            holdsPause = false;
            if (gameFlow != null) gameFlow.Release(PauseReason.MapChange, this);
        }

        private bool OtherPauseReason()
        {
            foreach (PauseReason reason in Enum.GetValues(typeof(PauseReason)))
                if (reason != PauseReason.MapChange && gameFlow.IsPausedFor(reason)) return true;
            return false;
        }

        // 보스의 패턴이 예고(Telegraph)나 실행(Active) 중이면 전환을 미룬다.
        private bool BossPatternBusy()
        {
            if (boss == null) return false;
            var controller = boss.GetComponent<BossPatternController>();
            return controller != null && controller.Phase != BossPatternPhase.Cooldown;
        }

        private void DiscoverHandles()
        {
            handles.Clear(); pool.Clear();
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour is IHunterMapHandle handle && !pool.Contains(handle.Map))
                {
                    handles.Add(handle); pool.Add(handle.Map);
                }
            }
        }

        private IHunterMapHandle PickHandle(MapEffectMap map)
        {
            foreach (var handle in handles) if (handle.Map == map) return handle;
            return null;
        }
    }
}
