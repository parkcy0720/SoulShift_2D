using UnityEngine;

namespace SoulShift.ShopFreeze
{
    /// <summary>
    /// 상점 얼리기(#418)의 순수 규칙. 얼림 시간과 "화면 안" 판정, 대상 조건을 한곳에 둔다.
    /// 5초는 시험값(TBD)이며 실제 값은 <see cref="ShopFreezeEffect"/>의 Inspector에서 바꾼다.
    /// 화면 영역 계산은 #417(ShopMeteorRules)과 같은 식이지만 두 브랜치가 서로 의존하지 않도록 여기에 최소만 따로 둔다(병합 뒤 통합 가능).
    /// </summary>
    public static class ShopFreezeRules
    {
        /// <summary>얼림 지속 시간(초, 시험값, TC-43).</summary>
        public const float DefaultFreezeSeconds = 5f;

        public static bool IsValidSeconds(float seconds) => seconds > 0f && !float.IsInfinity(seconds);

        /// <summary>정사영 카메라가 보여주는 월드 영역(읽기 전용). 정사영이 아니거나 크기가 0이면 false.</summary>
        public static bool TryGetVisibleArea(Camera camera, out Rect area)
        {
            area = default;
            if (camera == null || !camera.orthographic) return false;
            var height = camera.orthographicSize * 2f;
            var width = height * camera.aspect;
            if (!(width > 0f) || !(height > 0f) || float.IsInfinity(width) || float.IsInfinity(height)) return false;
            var center = camera.transform.position;
            area = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            return true;
        }

        /// <summary>
        /// 대상 몸(충돌체 bounds)이 카메라 화면 영역과 조금이라도 겹치면 "화면 안"이다. 붕괴 시야(마스크)로 가려졌는지는 보지 않는다.
        /// 화면에 걸쳐 있는 큰 보스도 포함된다. 영역이 비정상이면 false.
        /// </summary>
        public static bool IsInView(Rect visibleArea, Rect body)
        {
            return visibleArea.width > 0f && visibleArea.height > 0f
                && body.xMax >= visibleArea.xMin && body.xMin <= visibleArea.xMax
                && body.yMax >= visibleArea.yMin && body.yMin <= visibleArea.yMax;
        }

        /// <summary>충돌체가 없을 때 쓰는 점 판정.</summary>
        public static bool IsInView(Rect visibleArea, Vector2 point) => IsInView(visibleArea, new Rect(point, Vector2.zero));

        /// <summary>얼릴 수 있는 대상인지. 죽은 대상과 정신 지배로 아군이 된 잡몹은 제외한다.</summary>
        public static bool IsEligibleTarget(bool alive, bool isAlly) => alive && !isAlly;
    }
}
