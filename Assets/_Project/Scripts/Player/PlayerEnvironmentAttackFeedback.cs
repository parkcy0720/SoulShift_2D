using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.EnvironmentAttacks;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 플레이어 환경 공격(#696)의 폭발 그림. PlayerEnvironmentAttack.Detonated(범위 하나마다 한 번)를 받아 보스 환경 공격과 같은 BossHazardVfxLibrary 그림을 그 범위에 한 번 재생한다.
    /// 소리는 #637 SoulSfxBindings가 이미 재생하므로 여기서는 만들지 않는다. 피해·범위·쿨다운은 건드리지 않는다.
    /// PlayerEnvironmentAttack이 켜질 때 자동으로 붙는다(PlayerEnvironmentAttackRunResetBinding과 같은 방식).
    /// 새 런·게임 오버·상점 전환 때 남은 그림은 BossVfxLifetime이 지우고, 이 컴포넌트가 꺼지면 남은 그림을 모두 지운다.
    /// 라이브러리를 읽지 못하면 아무것도 만들지 않고 오류도 내지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerEnvironmentAttack))]
    public sealed class PlayerEnvironmentAttackFeedback : MonoBehaviour
    {
        private PlayerEnvironmentAttack source;
        private BossHazardVfxLibrary library;
        private readonly List<BossHazardVfxInstance> active = new List<BossHazardVfxInstance>();

        /// <summary>지금 남아 있는 그림 수(시험·디버그용).</summary>
        public int ActiveCount
        {
            get
            {
                active.RemoveAll(fx => fx == null);
                return active.Count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InstallAutoBinding()
        {
            PlayerEnvironmentAttack.Enabled -= EnsureFeedback;
            PlayerEnvironmentAttack.Enabled += EnsureFeedback;
        }

        private static void EnsureFeedback(PlayerEnvironmentAttack target)
        {
            if (target != null && !target.TryGetComponent<PlayerEnvironmentAttackFeedback>(out _))
                target.gameObject.AddComponent<PlayerEnvironmentAttackFeedback>();
        }

        private void OnEnable()
        {
            source = GetComponent<PlayerEnvironmentAttack>();
            if (source != null) source.Detonated += OnDetonated;
        }

        private void OnDisable()
        {
            if (source != null) source.Detonated -= OnDetonated;
            foreach (var fx in active) if (fx != null) fx.Remove();
            active.Clear();
        }

        private static bool CanPlay => !PlayerPauseRule.IsGamePaused() && (GameFlow.Instance == null || GameFlow.Instance.State == GameState.Play);

        private void OnDetonated(EnvironmentAttackKind kind, BossHazardShape shape, int hits)
        {
            if (!CanPlay) return; // 런이 끝난 뒤·정지 중에는 새 그림을 만들지 않는다
            if (library == null) library = Resources.Load<BossHazardVfxLibrary>(BossHazardVfxLibrary.ResourcePath);
            if (library == null) return;
            active.RemoveAll(fx => fx == null); // 끝난 그림이 쌓이지 않게 폭발마다 정리
            var created = BossHazardVfxInstance.Create(library, shape, gameObject);
            if (created != null) active.Add(created);
        }
    }
}
