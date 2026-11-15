using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>Quiet forest texture. Two reusable loop sources; stops on pause/results and fades in on resume.</summary>
    public sealed class SoulAmbientSfx : MonoBehaviour
    {
        [SerializeField, Range(0f, .2f)] private float windVolume = .035f;
        [SerializeField, Range(0f, .2f)] private float leavesVolume = .018f;
        private AudioSource wind, leaves;
        private void Awake()
        {
            var settings = Resources.Load<SoulSfxSettings>("SoulSfxSettings");
            if (settings != null) { windVolume = settings.windVolume; leavesVolume = settings.leavesVolume; }
            wind = Create("ambient.wind"); leaves = Create("ambient.leaves");
        }
        private AudioSource Create(string id)
        {
            var child = new GameObject(id); child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 0f;
            source.clip = Resources.Load<AudioClip>("SoulSfx/" + id);
            child.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1800f;
            source.volume = 0f;
            return source;
        }
        private void Update()
        {
            var playing = GameFlow.Instance != null && GameFlow.Instance.IsPlaying && Time.timeScale > 0f;
            Advance(wind, playing, windVolume); Advance(leaves, playing, leavesVolume);
        }
        private static void Advance(AudioSource source, bool playing, float volume)
        {
            if (!playing) { source.Stop(); source.volume = 0f; return; }
            if (source.clip == null) return;
            if (!source.isPlaying) source.Play();
            source.volume = Mathf.MoveTowards(source.volume, volume, Time.unscaledDeltaTime * .03f);
        }
        private void OnDisable() { if (wind != null) wind.Stop(); if (leaves != null) leaves.Stop(); }
    }
}
