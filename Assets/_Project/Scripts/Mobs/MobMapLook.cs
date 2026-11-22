using SoulShift.Core;
using SoulShift.MapEffects;
using SoulShift.MapEffectsIntegration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Mobs
{
    /// <summary>
    /// 잡몹의 외형을 지금 맵에 맞춰 바꾼다(#560). 맵 종류를 읽기만 하고 맵·생성·보스 코드는 바꾸지 않는다.
    /// - 맵 종류: 맵 환경 효과 관리자(<see cref="MapEffectHost"/>)가 알려주면 그것, 아니면 맵 테마가 보여 주는 보스 번호(<see cref="MobMapLookSet.BossMaps"/>).
    /// - 맵 테마가 퍼지는 연출 중에는 지금 외형을 유지하고, 퍼짐이 끝나는 순간 이미 있는 잡몹까지 함께 바꾼다(2026-11-20 승인 시험값).
    /// - 새로 생긴 잡몹은 지금 확정된 외형으로 바로 시작한다. 숲으로 돌아가면 프리팹 원래 외형으로 되돌린다.
    /// 외형은 애니메이터 컨트롤러를 바꿔 입힌다(걷기 클립만 다른 오버라이드 컨트롤러). 바꿀 때 재생 중이던 방향·걸음 위치는 이어 간다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobMapLook : MonoBehaviour
    {
        [Tooltip("맵별 외형 목록.")]
        [SerializeField] private MobMapLookSet set;

        [Tooltip("외형을 바꿀 Animator. 비우면 자식에서 찾는다(Visual).")]
        [SerializeField] private Animator animator;

        // 모든 잡몹이 같은 맵 상태를 본다. 프레임마다 처음 부른 잡몹이 한 번만 계산한다.
        private static MapEffectHost host;
        private static BossMapThemeController themeController;
        private static float nextLookup;
        private static int stampFrame = -1;
        private static MapEffectMap settledMap = MapEffectMap.None;

        private RuntimeAnimatorController original;
        private MapEffectMap appliedMap = MapEffectMap.None;

        /// <summary>지금 입고 있는 맵 외형. None이면 숲(프리팹 원래 외형). 확인·시험용.</summary>
        public MapEffectMap AppliedMap => appliedMap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            host = null;
            themeController = null;
            nextLookup = 0f;
            stampFrame = -1;
            settledMap = MapEffectMap.None;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // Scene이 바뀌면 이전 Scene의 관리자·컨트롤러 참조는 쓸 수 없으니, 1초를 기다리지 않고 바로 다시 찾는다.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => nextLookup = 0f;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (animator != null) original = animator.runtimeAnimatorController;
        }

        // 새로 생긴 잡몹은 첫 Update를 기다리지 않고 지금 확정된 외형으로 시작한다.
        // 맵 환경 효과 호스트는 처음 쓰일 때 만들어지므로, 생성될 때는 1초 대기·같은 프레임 계산값을 건너뛰고 바로 다시 찾는다.
        private void OnEnable()
        {
            nextLookup = 0f;
            stampFrame = -1;
            Refresh();
        }

        private void Update() => Refresh();

        private void Refresh()
        {
            if (animator == null || set == null) return;
            var map = SettledMap(set);
            if (map == appliedMap) return;
            appliedMap = map;
            Apply(map);
        }

        private void Apply(MapEffectMap map)
        {
            var wanted = set.ControllerFor(map);
            if (wanted == null) wanted = original;
            if (wanted == null || animator.runtimeAnimatorController == wanted) return;

            // 컨트롤러를 바꾸면 Animator가 기본 상태로 돌아간다. EnemyAnimator2D는 현재 상태를 기억해 같은 상태를 다시 재생하지 않으므로, 이어서 재생해 준다.
            var info = animator.GetCurrentAnimatorStateInfo(0);
            animator.runtimeAnimatorController = wanted;
            if (info.shortNameHash != 0 && animator.HasState(0, info.shortNameHash))
                animator.Play(info.shortNameHash, 0, info.normalizedTime % 1f);
        }

        private static MapEffectMap SettledMap(MobMapLookSet lookSet)
        {
            if (stampFrame == Time.frameCount) return settledMap;
            stampFrame = Time.frameCount;
            FindSources();

            var managerMap = host != null ? host.Manager.Map : MapEffectMap.None;
            var themeActive = themeController != null && themeController.isActiveAndEnabled;
            var themeIndex = themeActive ? themeController.ActiveThemeIndex : -1;
            var spreading = themeActive && themeController.IsTransitioning;
            var target = MobMapLookPolicy.Resolve(managerMap, themeIndex, lookSet.BossMaps);
            settledMap = MobMapLookPolicy.NextApplied(settledMap, target, spreading);
            return settledMap;
        }

        // Scene에 없을 수 있어 만들지는 않고, 없으면 1초마다 다시 찾는다.
        // 찾아 둔 대상이 파괴됐으면(호스트·컨트롤러가 다시 만들어지는 경우) 1초를 기다리지 않고 바로 다시 찾는다.
        private static void FindSources()
        {
            var lost = (!ReferenceEquals(host, null) && host == null)
                || (!ReferenceEquals(themeController, null) && themeController == null);
            if (lost) nextLookup = 0f;
            if (host != null && themeController != null) return;
            if (Time.unscaledTime < nextLookup) return;
            nextLookup = Time.unscaledTime + 1f;
            if (host == null) host = FindFirstObjectByType<MapEffectHost>();
            if (themeController == null) themeController = FindFirstObjectByType<BossMapThemeController>();
        }
    }
}
