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
        private AudioSource[] voices;
        private bool[] presentationVoices;
        private bool menuPaused;
        private GameFlow flow;
        private static SoulSfx instance;
        public static bool IsAvailable => instance != null && instance.isActiveAndEnabled;
        public int AcceptedCount { get; private set; }
        public int DroppedCount { get; private set; }
        public int ActiveVoiceCount
        {
            get { var n = 0; if (voices != null) foreach (var v in voices) if (v.clip != null && v.isPlaying) n++; return n; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => instance = null;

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
        private void BindFlow()
        {
            if (flow != null || GameFlow.Instance == null) return;
            flow = GameFlow.Instance;
            flow.StateChanged += StateChanged;
            flow.RunResetRequested += StopAll;
        }

        /// <summary>Returns false on silence, rate limit or full pool. Never steals/cuts an audible tail.</summary>
        public static bool Play(string id, float gain = 1f, bool presentation = false)
        {
            return instance != null && instance.TryPlay(id, gain, presentation);
        }

        public bool TryPlay(string id, float gain = 1f, bool presentation = false)
        {
            if (!isActiveAndEnabled || string.IsNullOrEmpty(id) || !IsFinite(gain) || gain <= 0f
                || (!presentation && ((GameFlow.Instance != null && !GameFlow.Instance.IsPlaying) || Time.timeScale <= 0f))) return false;
            var now = Time.unscaledTime;
            if (ready.TryGetValue(id, out var next) && now < next) { DroppedCount++; return false; }
            AudioSource free = null;
            var active = 0;
            foreach (var voice in voices)
                if (voice.clip != null && voice.isPlaying) active++; else if (free == null) free = voice;
            if (free == null) { DroppedCount++; return false; }
            if (!clips.TryGetValue(id, out var clip))
            {
                clip = Resources.Load<AudioClip>("SoulSfx/" + id);
                clips[id] = clip;
                if (clip == null) Debug.LogWarning("SFX not found: " + id, this);
            }
            if (clip == null) return false;
            ready[id] = now + repeatInterval;
            free.clip = clip;
            for (var i = 0; i < voices.Length; i++) if (voices[i] == free) presentationVoices[i] = presentation;
            free.pitch = 1f;
            free.volume = Mathf.Clamp01(masterVolume * gain) / Mathf.Sqrt(Mathf.Max(1, active + 1));
            free.Play();
            AcceptedCount++;
            return true;
        }

        public static bool IsAudible(Vector3 position)
        {
            var view = Camera.main;
            if (view == null) return true;
            var p = view.WorldToViewportPoint(position);
            return p.z > 0f && p.x >= -0.05f && p.x <= 1.05f && p.y >= -0.05f && p.y <= 1.05f;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private void StateChanged(GameState previous, GameState current)
        {
            // Combat tails do not leak through menus, skill selection or results.
            if (current != GameState.Play)
                for (var i = 0; i < voices.Length; i++) if (!presentationVoices[i]) voices[i].Stop();
            if (current == GameState.Start || current == GameState.Shop) StopAll();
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

        public void StopAll()
        {
            if (voices != null) foreach (var voice in voices) if (voice != null) voice.Stop();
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
