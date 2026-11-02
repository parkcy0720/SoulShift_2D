using SoulShift.Enemies;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.Mobs
{
    /// <summary>
    /// 잡몹이 죽으면 DropSettings 정책에 따라 보상을 요청한다. 기본 설정은 코인 확정 + 물약 추가 확률이다.
    /// 시체는 EnemyDefinition.LeavesPossessableCorpse가 꺼져 있어 EnemyLifecycle2D가 즉시 제거한다.
    /// 드롭 종류·확률은 DropSettings(C 담당)가 정한다. DropSettings가 비었거나 Scene에 DropSystem이 없으면
    /// 오류 없이 드롭하지 않고 한 번만 경고한다.
    /// </summary>
    [RequireComponent(typeof(EnemyHealth))]
    [DisallowMultipleComponent]
    public sealed class MobDropOnDeath : MonoBehaviour
    {
        [Tooltip("코인·물약 확률 설정. C가 만든 DropSettings 에셋을 연결한다. 비어 있으면 드롭하지 않는다.")]
        [SerializeField] private DropSettings dropSettings;

        private EnemyHealth health;
        private DropSystem dropSystem;
        private bool warned;

        private void Awake()
        {
            health = GetComponent<EnemyHealth>();
        }

        private void OnEnable()
        {
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Died -= OnDied;
        }

        private void OnDied(EnemyDeathInfo info)
        {
            RequestDrop(info.Position);
        }

        /// <summary>
        /// 위치에 설정된 보상을 요청한다. sample은 0 이상 1 미만의 값이며 음수면 무작위 값을 쓴다.
        /// 하나 이상 생성되면 true. 설정이 없거나 DropSystem이 없으면 false.
        /// </summary>
        public bool RequestDrop(Vector3 position, float sample = -1f)
        {
            if (dropSettings == null || !dropSettings.IsValid)
            {
                WarnOnce("DropSettings가 비었거나 올바르지 않아 드롭하지 않습니다.");
                return false;
            }

            if (dropSystem == null) dropSystem = FindFirstObjectByType<DropSystem>();
            if (dropSystem == null)
            {
                WarnOnce("Scene에 DropSystem이 없어 드롭하지 않습니다.");
                return false;
            }

            // Random.value includes 1; the DropSettings sample contract excludes it.
            var value = sample < 0f ? Mathf.Min(Random.value, 0.99999994f) : sample;
            return dropSystem.SpawnRewardsFromSettings(dropSettings, value, position) > 0;
        }

        private void WarnOnce(string message)
        {
            if (warned) return;

            warned = true;
            Debug.LogWarning($"{name}: {message}", this);
        }
    }
}
