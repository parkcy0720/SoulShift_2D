using UnityEngine;

namespace SoulShift.Skills
{
    /// <summary>Optional presentation for accepted collections; owns no reward or HP state.</summary>
    [DisallowMultipleComponent]
    public sealed class DropCollectionFeedback : MonoBehaviour
    {
        /// <summary>Optional audio sink. Return true when handled, including intentional rate-limit silence.</summary>
        public static event System.Func<DropKind, bool> SoundRequested;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSoundObservers() => SoundRequested = null;
        [SerializeField] private DropSystem drops;
        [SerializeField, Tooltip("전용 World 공간 파티클. 자동 Emission과 Play On Awake는 끕니다.")]
        private ParticleSystem coinParticles;
        [SerializeField] private ParticleSystem potionParticles;
        [SerializeField, Min(0)] private int particlesPerCollection = 1;
        [SerializeField, Tooltip("획득음 전용 AudioSource. Play On Awake를 끄고 D의 SFX 믹서에 연결합니다.")]
        private AudioSource audioSource;
        [SerializeField] private AudioClip coinClip;
        [SerializeField] private AudioClip potionClip;
        private DropSystem subscribedDrops;

        private void OnEnable()
        {
            subscribedDrops = drops;
            if (subscribedDrops != null) subscribedDrops.Collected += OnCollected;
        }

        private void OnDisable()
        {
            if (subscribedDrops != null) subscribedDrops.Collected -= OnCollected;
            subscribedDrops = null;
            ResetForNewRun();
        }

        private void OnCollected(DropCollectionSnapshot collected)
        {
            // Ignore an old source if Inspector references changed before re-enabling.
            if (!isActiveAndEnabled || subscribedDrops == null || subscribedDrops != drops) return;
            Play(collected.Kind, collected.Position);
        }

        /// <summary>
        /// 획득 연출(파티클·효과음)만 재생한다. 드롭이 아닌 획득(회복 버섯, #561)도 같은 물약 연출을 재사용한다.
        /// 보상·HP는 건드리지 않는다.
        /// </summary>
        public void Play(DropKind kind, Vector3 position)
        {
            if (!isActiveAndEnabled) return;
            ParticleSystem particles;
            AudioClip clip;
            switch (kind)
            {
                case DropKind.Coin: particles = coinParticles; clip = coinClip; break;
                case DropKind.Potion: particles = potionParticles; clip = potionClip; break;
                default: return;
            }

            // Reuse a bounded emitter, without moving earlier particles or the emitter.
            // Local/custom space is deliberately skipped instead of changing asset settings.
            if (particles != null && particles.gameObject.activeInHierarchy
                && particles.main.simulationSpace == ParticleSystemSimulationSpace.World
                && particlesPerCollection > 0)
            {
                var emission = new ParticleSystem.EmitParams
                {
                    position = position,
                    applyShapeToPosition = false
                };
                if (!particles.isPlaying) particles.Play(false);
                particles.Emit(emission, particlesPerCollection);
            }
            var handled = false;
            if (SoundRequested != null)
                foreach (System.Func<DropKind, bool> listener in SoundRequested.GetInvocationList())
                {
                    try { handled |= listener(kind); }
                    catch (System.Exception exception) { Debug.LogException(exception, this); }
                }
            if (!handled && audioSource != null && audioSource.isActiveAndEnabled && clip != null)
                audioSource.PlayOneShot(clip);
        }

        /// <summary>D calls together with DropSystem.ResetForNewRun, including while disabled.</summary>
        public void ResetForNewRun()
        {
            Clear(coinParticles);
            if (potionParticles != coinParticles) Clear(potionParticles);
            if (audioSource != null) audioSource.Stop();
        }

        private static void Clear(ParticleSystem particles)
        {
            if (particles != null)
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
