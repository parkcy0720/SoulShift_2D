using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 이전 씬·외부 코드의 컴포넌트 참조 호환용. 육체→영혼 전환에는 슬로우를 걸지 않는다(2026-12-04 A 결정).
    /// 기존 BodyDied 구독과 자동 설치를 제거했다. 영혼 시간 만료·보스 처치 슬로우는 각 흐름에서 유지한다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController))]
    public sealed class BodyDeathSlowMotion : MonoBehaviour { }
}
