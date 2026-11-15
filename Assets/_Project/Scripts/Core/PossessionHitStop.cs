using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 빙의에 성공한 순간 게임 시간을 아주 짧게 멈춘다(AD-P01, #348).
    /// 빙의 담당 코드는 고치지 않고 공개 이벤트(PossessionSystem.Possessed)만 구독한다.
    /// 멈춤 자체는 GameFlow.RequestHitStop이 맡아, ESC·능력 선택·결과 화면의 정지를 덮어쓰지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PossessionHitStop : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("비우면 같은 오브젝트에서 찾는다.")]
        [SerializeField] private PossessionSystem possession;

        [Tooltip("끄면 멈추지 않는다(설정 화면 연결용).")]
        [SerializeField] private bool hitStopEnabled = true;

        [Tooltip("멈추는 시간(초, 실제 시간). 결정값 약 0.08초(01 §17). 플레이해 보고 조정한다.")]
        [SerializeField, Range(0f, 0.3f)] private float seconds = 0.08f;

        private bool subscribed;

        private void OnEnable()
        {
            if (possession == null) possession = GetComponent<PossessionSystem>();
            if (gameFlow == null || possession == null)
            {
                Debug.LogError("[PossessionHitStop] Inspector 참조가 없습니다: gameFlow 또는 possession", this);
                return;
            }

            possession.Possessed += OnPossessed;
            subscribed = true;
        }

        private void OnDisable()
        {
            if (!subscribed) return;
            subscribed = false;
            if (possession != null) possession.Possessed -= OnPossessed;
        }

        // 영혼→육체, 육체→육체 직접 빙의 모두 같은 길이로 멈춘다(문서가 구분하지 않았다).
        private void OnPossessed(BodyDefinition body, PossessionKind kind)
        {
            if (hitStopEnabled && seconds > 0f) gameFlow.RequestHitStop(seconds);
        }
    }
}
