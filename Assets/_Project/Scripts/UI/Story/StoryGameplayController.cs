using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SoulShift.UI.Story
{
    /// <summary>런의 기존 신호와 스토리 묶음을 연결한다. 플레이어/보스 전투 로직은 변경하지 않는다(#512).</summary>
    [DisallowMultipleComponent]
    public sealed class StoryGameplayController : MonoBehaviour
    {
        private const int IntroFirst = 0, IntroLast = 5;
        private const int PossessionFirst = 6, PossessionLast = 8;
        // 9번 컷(붕괴 경고)과 10~12번 컷(보스 등장)은 2026-12-04 결정으로 더 이상 띄우지 않는다. 컷 데이터는 StoryPixelScreen에 남겨 번호를 유지한다.
        private const int EndingFirst = 13;
        [Tooltip("첫 빙의 4종 이미지. 비어 있으면 Resources의 기본 매핑을 사용한다.")]
        [SerializeField] private FirstPossessionCutsceneArt possessionArt;
        private BodyDefinition firstPossessedBody;
        private GameFlow flow;
        private PossessionSystem possession;
        private PossessionEffect possessionEffect;
        private BossArrivalSequence arrival;
        private BgmDirector bgm;
        private StoryPixelScreen screen;
        private readonly Queue<int> pending = new Queue<int>();
        private readonly HashSet<int> shown = new HashSet<int>();
        private int lastCut, line;
        private float elapsed, reveal;
        private bool bypassTransition, ownsPause, pointerAdvance, pointerSkip, pendingClear;
        private Action completed;
        private Func<bool> escapeOwner;
        private int escapeConsumedFrame = -1;
        public bool IsShowing { get; private set; }

        /// <summary>설정 화면의 스토리 켜기/끄기(#518, GameSettings.StoryEnabled). 꺼져 있으면 도입·진행·보스·엔딩 스토리를 모두 건너뛴다.</summary>
        private static bool StoryOn => GameSettings.StoryPlaybackAllowed;
        public int CurrentCut { get; private set; } = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != "Assets/Scenes/Main.unity") return;
            foreach (var candidate in FindObjectsByType<GameFlow>(FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != scene) continue;
                var controller = candidate.GetComponent<StoryGameplayController>();
                if (controller == null) controller = candidate.gameObject.AddComponent<StoryGameplayController>();
                controller.Bind(candidate);
                return;
            }
        }

        public void Bind(GameFlow owner)
        {
            if (flow != null || owner == null) return;
            var view = new GameObject("StoryCutscene320", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(view, owner.gameObject.scene);
            screen = view.AddComponent<StoryPixelScreen>(); screen.Initialize();
            screen.Advance = () => pointerAdvance = true;
            screen.Skip = () => pointerSkip = true;
            flow = owner;
            // 스토리가 열려 있는 동안 ESC는 스킵에만 쓰고 일시정지 메뉴는 열지 않는다(#699).
            // ESC로 컷을 닫은 프레임에는 닫은 뒤에도 소유권을 유지한다. 실행 순서와 무관하게 같은 프레임의 GameFlow.Update가 눌린 ESC로 메뉴를 열지 않게 한다.
            escapeOwner = () => IsShowing || escapeConsumedFrame == Time.frameCount;
            flow.AddEscapeOwner(escapeOwner);
            if (possessionArt == null) possessionArt = Resources.Load<FirstPossessionCutsceneArt>("FirstPossessionCutsceneArt");
            possession = InScene<PossessionSystem>();
            possessionEffect = possession != null ? possession.GetComponent<PossessionEffect>() : null;
            arrival = InScene<BossArrivalSequence>(); bgm = InScene<BgmDirector>();
            flow.TransitionDeferralRequested += DeferTransition;
            flow.RunResetRequested += ResetRun;
            flow.StateChanged += OnStateChanged;
            if (possession != null) possession.Possessed += OnPossessed;
        }

        private T InScene<T>() where T : Component
        {
            foreach (var item in FindObjectsByType<T>(FindObjectsSortMode.None)) if (item.gameObject.scene == flow.gameObject.scene) return item;
            return null;
        }

        private bool DeferTransition(GameState next)
        {
            // 스토리를 끄면 시작·클리어 전환을 붙잡지 않고 바로 진행한다(결과 화면 진입도 그대로).
            if (bypassTransition || !isActiveAndEnabled || !StoryOn) return false;
            if (next == GameState.Play && GameFlow.IsNewRun(flow.State, next))
            {
                if (!IsShowing) Begin(IntroFirst, IntroLast, () => Transition(GameState.Play));
                return true;
            }
            if (next == GameState.Clear && flow.IsPlaying)
            {
                pending.Clear();
                if (!IsShowing) Begin(EndingFirst, screen.CutCount - 1, () => Transition(GameState.Clear));
                return true;
            }
            return false;
        }

        private void Transition(GameState next)
        {
            if (next == GameState.Clear && flow.State == GameState.Pause) { pendingClear = true; return; }
            bypassTransition = true;
            try { flow.TryChangeState(next); }
            finally { bypassTransition = false; }
        }

        private void OnPossessed(BodyDefinition body, PossessionKind kind)
        {
            // 성공 이벤트의 몸 정보를 보관한다. 선택창 대기 중 후속 빙의가 와도 덮어쓰지 않는다.
            if (shown.Contains(PossessionFirst)) return;
            firstPossessedBody = body;
            QueueOnce(PossessionFirst);
        }
        private void QueueOnce(int cut) { if (isActiveAndEnabled && StoryOn && shown.Add(cut)) pending.Enqueue(cut); }

        private void LateUpdate()
        {
            if (flow == null) return;
            if (!IsShowing)
            {
                if (pendingClear && flow.IsPlaying) { pendingClear = false; Transition(GameState.Clear); return; }
                if (!StoryOn) { pending.Clear(); return; }
                if (pending.Count > 0 && flow.IsPlaying && !flow.IsDefeatPending && !flow.IsHitStopActive &&
                    (possessionEffect == null || !possessionEffect.IsPlaying) && (arrival == null || !arrival.IsCinematic))
                {
                    var cut = pending.Dequeue();
                    // 첫 빙의·발각·저지는 한 묶음으로 재생하고, 스킵도 묶음 전체를 닫는다.
                    Begin(cut, cut == PossessionFirst ? PossessionLast : cut, null);
                }
                return;
            }
            elapsed += Time.unscaledDeltaTime;
            reveal = Mathf.Min(screen.Current.lines[line].text.Length, reveal + Time.unscaledDeltaTime * 25f);
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) escapeConsumedFrame = Time.frameCount;
            if (pointerSkip || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)) SkipCurrentStory();
            else if (pointerAdvance || (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))) Advance();
            pointerSkip = pointerAdvance = false;
            if (IsShowing) screen.Draw(elapsed, line, reveal);
        }

        private void Begin(int first, int last, Action done)
        {
            completed = done; lastCut = last; IsShowing = true;
            ownsPause = (flow.State == GameState.Play || flow.State == GameState.Pause) && flow.Pause(PauseReason.Story);
            if (bgm != null) bgm.BeginStoryCutscene();
            ShowCut(first);
        }

        private void ShowCut(int cut)
        {
            CurrentCut = cut; line = 0; elapsed = reveal = 0; pointerAdvance = pointerSkip = false;
            // #565의 대사·후속 컷(발각/저지)·보스 화면에는 적용하지 않는다.
            var art = cut == PossessionFirst && possessionArt != null ? possessionArt.Find(firstPossessedBody) : null;
            screen.Show(cut, art?.illustration, art?.placeholder);
            // 첫 대사는 실제 빙의한 몸에 맞춘다(갑옷 고정이던 문제). 매번 덮어써 이전 몸의 대사가 남지 않는다.
            if (cut == PossessionFirst) screen.Current.lines[0].text = FirstPossessionCutsceneArt.FirstLine(firstPossessedBody);
            screen.Draw(0, 0, 0);
        }

        public void Advance()
        {
            if (!IsShowing) return;
            var length = screen.Current.lines[line].text.Length;
            if (reveal < length) { reveal = length; return; }
            if (line + 1 < screen.Current.lines.Length) { line++; reveal = 0; return; }
            if (CurrentCut < lastCut) { ShowCut(CurrentCut + 1); return; }
            Finish(true);
        }

        /// <summary>현재 도입/진행/보스/엔딩 묶음만 끝낸다. 다음 묶음의 표시 이력은 바꾸지 않는다.</summary>
        public void SkipCurrentStory()
        {
            if (!IsShowing) return;
            SoulShift.Player.SoulSfx.Play("ui.story_skip", .6f, true);
            Finish(true);
        }

        private void Finish(bool continueFlow)
        {
            var callback = continueFlow ? completed : null;
            completed = null; IsShowing = false; pointerAdvance = pointerSkip = false;
            if (screen != null) screen.gameObject.SetActive(false);
            if (bgm != null) bgm.EndStoryCutscene();
            var resume = ownsPause; ownsPause = false;
            if (resume && flow != null) flow.Resume(PauseReason.Story);
            callback?.Invoke();
        }

        private void ResetRun() { pending.Clear(); shown.Clear(); firstPossessedBody = null; pendingClear = false; }
        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next == GameState.Start || next == GameState.GameOver || next == GameState.Clear)
            { pending.Clear(); pendingClear = false; if (IsShowing) Finish(false); }
        }
        private void OnDisable() { pending.Clear(); pendingClear = false; if (IsShowing) Finish(false); }
        private void OnDestroy()
        {
            if (flow != null)
            {
                flow.TransitionDeferralRequested -= DeferTransition;
                flow.RunResetRequested -= ResetRun;
                flow.StateChanged -= OnStateChanged;
                if (escapeOwner != null) flow.RemoveEscapeOwner(escapeOwner);
            }
            if (possession != null) possession.Possessed -= OnPossessed;
            if (screen != null) Destroy(screen.gameObject);
        }
    }
}
