using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>Presentation-only, bounded 2D sound bank. All WAV sources are documented in Audio/README_SFX.md.</summary>
    [DisallowMultipleComponent]
    public sealed class SoulSfx : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.65f;
        [SerializeField, Range(1, 24)] private int voiceLimit = 12;
        [SerializeField, Range(800f, 10000f)] private float lowPassHz = 6000f;
        [SerializeField, Min(0f)] private float repeatInterval = 0.14f;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> ready = new Dictionary<string, float>();
        /// <summary>
        /// 기존 AudioSource 직접 재생 음량(Inspector `volume`, 예: UI 0.18)을 뱅크 gain으로 옮길 때 곱하는 배수.
        /// 뱅크 경로 최종 음량은 masterVolume(0.65) × volume × 3 ≈ volume × 1.95로, 폴백(PlayOneShot volume)보다 약 +5.8dB 크다.
        /// 새 WAV의 RMS가 기존 음원보다 낮아 청취로 맞춘 임시값이며 측정 dB 근거는 없다(AD-Q02에서 최종 믹스 때 재조정).
        /// </summary>
        public const float LegacyVolumeToBankGain = 3f;

        [Tooltip("사망·보스 처치 슬로우 효과음만 낮은 피치로 늘인다. 마지막 0.3초에 정상 복귀한다.")]
        [SerializeField, Range(SlowMotionFx.MinAllowedSlowPitch, SlowMotionFx.MaxAllowedSlowPitch)]
        private float deathSlowPitch = SlowMotionFx.DefaultSlowPitch;
        private float deathSlowStartedAt = -1f;
        private AudioSource[] voices;
        private bool[] presentationVoices;
        private bool[] priorityVoices;
        private string[] voiceIds;
        private bool menuPaused;
        private GameFlow flow;
        private static SoulSfx instance;
        public static bool IsAvailable => instance != null && instance.isActiveAndEnabled;
        public int AcceptedCount { get; private set; }
        /// <summary>재생을 승인한 효과음 ID. 시험·진단용이며 게임 규칙은 구독하지 않는다.</summary>
        public static event System.Action<string> Accepted;
        public int DroppedCount { get; private set; }
        public int ActiveVoiceCount
        {
            get { var n = 0; if (voices != null) foreach (var v in voices) if (v.clip != null && v.isPlaying) n++; return n; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() { instance = null; Accepted = null; }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            var settings = Resources.Load<SoulSfxSettings>("SoulSfxSettings");
            if (settings != null)
            {
                masterVolume = settings.masterVolume; voiceLimit = settings.maxVoices;
                lowPassHz = settings.lowPassHz; repeatInterval = settings.repeatInterval;
            }
            voices = new AudioSource[Mathf.Clamp(voiceLimit, 1, 24)];
            presentationVoices = new bool[voices.Length];
            priorityVoices = new bool[voices.Length];
            voiceIds = new string[voices.Length];
            for (var i = 0; i < voices.Length; i++)
            {
                var child = new GameObject("SfxVoice " + i);
                child.transform.SetParent(transform, false);
                var voice = voices[i] = child.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.Stop();
                voice.spatialBlend = 0f;
                voice.priority = 150;
                child.AddComponent<AudioLowPassFilter>().cutoffFrequency = lowPassHz;
            }
        }

        private void Start() => BindFlow();
        private void Update() => BindFlow();
        private void LateUpdate()
        {
            if (voices == null) return;
            for (var i = 0; i < voices.Length; i++)
            {
                if (voiceIds[i] != SoulSfxExtraIds.DeathSlow) continue;
                if (flow == null || !flow.IsSlowMotionActive || Time.unscaledTime - deathSlowStartedAt >= 2f)
                {
                    voices[i].Stop();
                    voices[i].pitch = 1f;
                }
                else voices[i].pitch = SlowMotionFx.SlowPitchAt(Time.unscaledTime - deathSlowStartedAt, 2f, 0.3f, deathSlowPitch);
            }
        }
        private void BindFlow()
        {
            if (flow != null || GameFlow.Instance == null) return;
            flow = GameFlow.Instance;
            flow.StateChanged += StateChanged;
            flow.RunResetRequested += StopAll;
        }

        /// <summary>Returns false on silence, rate limit or full pool. Never steals/cuts an audible tail (PlayPriority만 예외).</summary>
        public static bool Play(string id, float gain = 1f, bool presentation = false) => SafePlay(id, gain, presentation, false);

        // 이번 한 번의 재생에만 쓰는 피치. TryPlay가 읽고 PlayWithPitch가 1로 되돌린다(한 스레드에서만 호출).
        private float pendingPitch = 1f;

        /// <summary>피치를 바꿔 한 번 재생한다. 피치를 올리면 소리가 높아지고 그만큼 짧아진다. 0.5~2 밖의 값은 잘라 쓴다.</summary>
        public static bool PlayWithPitch(string id, float gain, float pitch, bool presentation = false)
        {
            if (instance == null) return false;
            instance.pendingPitch = Mathf.Clamp(IsFinite(pitch) ? pitch : 1f, 0.5f, 2f);
            try { return instance.TryPlay(id, gain, presentation, false); }
            finally { instance.pendingPitch = 1f; }
        }

        /// <summary>
        /// 겹칠 때 우선하는 소리(보스 공격 예고음, 2026-11-10 확정 규칙). 음성이 모두 차 있으면
        /// 표시용(UI·결과)·다른 우선 소리가 아닌 일반 전투음 중 가장 끝에 가까운 것을 끊고 재생한다.
        /// </summary>
        public static bool PlayPriority(string id, float gain = 1f) => SafePlay(id, gain, false, true);

        // 효과음은 표현 전용이므로 실패가 사망·피해 처리 같은 호출자로 번지지 않게 막는다.
        private static bool SafePlay(string id, float gain, bool presentation, bool priority)
        {
            if (instance == null) return false;
            try { return instance.TryPlay(id, gain, presentation, priority); }
            catch (System.Exception exception) { Debug.LogException(exception, instance); return false; }
        }

        public bool TryPlay(string id, float gain = 1f, bool presentation = false) => TryPlay(id, gain, presentation, false);

        public bool TryPlay(string id, float gain, bool presentation, bool priority)
        {
            if (!isActiveAndEnabled || string.IsNullOrEmpty(id) || !IsFinite(gain) || gain <= 0f
                || (!presentation && ((GameFlow.Instance != null && !GameFlow.Instance.IsPlaying) || Time.timeScale <= 0f))) return false;
            var now = Time.unscaledTime;
            if (ready.TryGetValue(id, out var next) && now < next) { DroppedCount++; return false; }
            AudioSource free = null;
            var active = 0;
            foreach (var voice in voices)
                if (voice.clip != null && voice.isPlaying) active++; else if (free == null) free = voice;
            if (free == null && priority) free = FindStealableVoice();
            if (free == null) { DroppedCount++; return false; }
            if (!clips.TryGetValue(id, out var clip))
            {
                clip = Resources.Load<AudioClip>("SoulSfx/" + id);
                // 전용 클립이 없는 ID는 임시 연결 표의 기존 클립을 쓴다(#372). 둘 다 없으면 경고만 남기고 무음.
                if (clip == null && SoulSfxTemporaryClips.TryGetClipId(id, out var temporary))
                    clip = Resources.Load<AudioClip>("SoulSfx/" + temporary);
                clips[id] = clip;
                if (clip == null) Debug.LogWarning("SFX not found: " + id, this);
            }
            if (clip == null) return false;
            ready[id] = now + repeatInterval;
            if (free.isPlaying) { free.Stop(); active--; }
            free.clip = clip;
            for (var i = 0; i < voices.Length; i++)
                if (voices[i] == free) { presentationVoices[i] = presentation; priorityVoices[i] = priority; voiceIds[i] = id; }
            free.pitch = pendingPitch;
            if (id == SoulSfxExtraIds.DeathSlow)
            {
                BindFlow();
                deathSlowStartedAt = now;
                free.pitch = SlowMotionFx.SlowPitchAt(0f, 2f, 0.3f, deathSlowPitch);
            }
            free.volume = Mathf.Clamp01(masterVolume * gain) / Mathf.Sqrt(Mathf.Max(1, active + 1));
            free.Play();
            AcceptedCount++;
            Accepted?.Invoke(id);
            return true;
        }

        private AudioSource FindStealableVoice()
        {
            AudioSource best = null;
            var bestProgress = -1f;
            for (var i = 0; i < voices.Length; i++)
            {
                var voice = voices[i];
                if (presentationVoices[i] || priorityVoices[i] || voice.clip == null || voice.clip.length <= 0f) continue;
                var progress = voice.time / voice.clip.length;
                if (progress > bestProgress) { bestProgress = progress; best = voice; }
            }
            return best;
        }

        public static bool IsAudible(Vector3 position)
        {
            var view = Camera.main;
            if (view == null) return true;
            var p = view.WorldToViewportPoint(position);
            return p.z > 0f && p.x >= -0.05f && p.x <= 1.05f && p.y >= -0.05f && p.y <= 1.05f;
        }

        /// <summary>빙의 스택 임계 도달 소리(player.stack_levelup·player.stack_unlock)인지.</summary>
        public static bool IsStackSound(string id) => id != null && id.StartsWith("player.stack_", System.StringComparison.Ordinal);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private void StateChanged(GameState previous, GameState current)
        {
            if (current != GameState.Play)
                for (var i = 0; i < voices.Length; i++)
                    if (voiceIds[i] == SoulSfxExtraIds.DeathSlow) { voices[i].Stop(); voices[i].pitch = 1f; }
            // Combat tails do not leak through menus, skill selection or results.
            if (current != GameState.Play)
                for (var i = 0; i < voices.Length; i++) if (!presentationVoices[i]) voices[i].Stop();
            if (current == GameState.Start || current == GameState.Shop) StopAll();
            // 빙의 스택 소리(#427)는 빙의 직후 능력 선택 화면에서는 끝까지 들려주지만, ESC 메뉴·상점 같은 정지에서는 끊는다.
            if (current == GameState.Pause && !flow.IsPausedFor(PauseReason.Selection)) StopVoices(IsStackSound);
            if (current == GameState.Pause)
            {
                menuPaused = flow.IsPausedFor(PauseReason.Menu);
                if (menuPaused) Play("ui.pause", .35f, true);
            }
            else if (previous == GameState.Pause && current == GameState.Play)
            {
                if (menuPaused) Play("ui.resume", .3f, true);
                menuPaused = false;
            }
        }

        /// <summary>지금 재생 중인 소리 중 ID가 조건에 맞는 것만 끊는다(예: 보스 처치 뒤 패턴 소리 정리). 뱅크가 없으면 무시.</summary>
        public static void StopMatching(System.Func<string, bool> match)
        {
            if (instance == null || match == null) return;
            instance.StopVoices(match);
        }

        private void StopVoices(System.Func<string, bool> match)
        {
            if (voices == null) return;
            for (var i = 0; i < voices.Length; i++)
                if (voices[i] != null && voices[i].isPlaying && voiceIds[i] != null && match(voiceIds[i])) voices[i].Stop();
        }

        public void StopAll()
        {
            if (voices != null) foreach (var voice in voices) if (voice != null) { voice.Stop(); voice.pitch = 1f; }
            ready.Clear();
        }
        private void OnDisable() => StopAll();
        private void OnDestroy()
        {
            if (flow != null) { flow.StateChanged -= StateChanged; flow.RunResetRequested -= StopAll; }
            if (instance == this) instance = null;
        }
    }
}
