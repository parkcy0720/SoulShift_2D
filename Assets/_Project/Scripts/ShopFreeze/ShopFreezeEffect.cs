using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.ShopFreeze
{
    /// <summary>
    /// 상점 얼리기 실행기(#418). <see cref="Cast"/>를 부르면 그 순간 카메라 화면 안(충돌체가 화면과 겹침)에 있는 일반 적·잡몹·보스를
    /// EnemyStatusEffects.ApplyFreeze로 얼린다. 이동·공격 정지와 파란 필터 표시는 기존 상태 효과 시스템(EnemyBrain2D·BossPatternController·EnemyStatusIndicator)이 맡는다.
    /// 붕괴 시야(마스크)에 가려져도 화면 안이면 포함하고, 화면 밖 대상은 바꾸지 않으며, 정신 지배로 아군이 된 잡몹은 제외한다.
    /// 영혼 상태에서도 쓸 수 있도록 플레이어 상태를 읽지 않는다. 지속 시간은 EnemyStatusEffects가 scaled deltaTime으로 세므로
    /// 일시정지·선택창·상점(timeScale 0) 중에는 흐르지 않는다. 새 런에서는 EnemyStatusEffectsRunResetBinding이 ClearAll로 정리한다.
    /// 구매·슬롯(C #414)은 공개 진입점 Cast만 부른다. 5초는 시험값(TBD).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopFreezeEffect : MonoBehaviour
    {
        [SerializeField, Min(0.01f), Tooltip("얼림 지속 시간(초). 시험값 5(TC-43, TBD)")] private float freezeSeconds = ShopFreezeRules.DefaultFreezeSeconds;
        [SerializeField, Tooltip("비우면 Camera.main의 정사영 범위를 읽는다(읽기 전용)")] private Camera viewCamera;

        public float FreezeSeconds => freezeSeconds;

        /// <summary>얼림 시간을 코드로 정한다(시험·상점 데이터 연결용). 잘못된 값이면 false.</summary>
        public bool Configure(float seconds)
        {
            if (!ShopFreezeRules.IsValidSeconds(seconds)) return false;
            freezeSeconds = seconds;
            return true;
        }

        /// <summary>얼리기를 쓴다. 꺼져 있거나 설정이 잘못됐거나 화면 범위를 읽을 수 없으면 false.</summary>
        public bool Cast() => Cast(out _);

        /// <summary>얼리기를 쓰고 실제로 얼린 대상 수를 돌려준다.</summary>
        public bool Cast(out int frozenCount)
        {
            frozenCount = 0;
            var camera = viewCamera != null ? viewCamera : Camera.main;
            if (!isActiveAndEnabled || !ShopFreezeRules.IsValidSeconds(freezeSeconds)
                || !ShopFreezeRules.TryGetVisibleArea(camera, out var area))
            {
                return false;
            }

            Physics2D.SyncTransforms();
            foreach (var status in FindObjectsByType<EnemyStatusEffects>(FindObjectsSortMode.None))
            {
                var health = status.GetComponent<EnemyHealth>();
                if (health == null || !ShopFreezeRules.IsEligibleTarget(health.IsAlive, status.IsAlly)) continue;
                if (!IsInView(area, status)) continue;
                if (status.ApplyFreeze(freezeSeconds)) frozenCount++;
            }

            return true;
        }

        private static bool IsInView(Rect area, EnemyStatusEffects status)
        {
            var collider = status.GetComponent<Collider2D>();
            if (collider != null && collider.enabled)
            {
                var bounds = collider.bounds;
                return ShopFreezeRules.IsInView(area, new Rect(bounds.min, bounds.size));
            }

            return ShopFreezeRules.IsInView(area, (Vector2)status.transform.position);
        }
    }
}
