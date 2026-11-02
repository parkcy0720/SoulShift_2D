using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// UI Image의 스프라이트를 프레임 순서대로 바꾼다(선택 커서·클리어 반짝임).
    /// 결과·시작 화면은 게임이 멈춘 상태(timeScale 0)에서도 보이므로 unscaled 시간을 쓴다.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class SpriteFrameAnimator : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames = System.Array.Empty<Sprite>();

        [Tooltip("초당 프레임 수. 에셋 문서 권장 8~12.")]
        [SerializeField, Min(0.1f)] private float framesPerSecond = 10f;

        [Tooltip("여러 개를 같이 둘 때 서로 다른 프레임에서 시작하게 하는 시간 차(초).")]
        [SerializeField] private float phaseSeconds;

        private Image image;

        private void Awake()
        {
            image = GetComponent<Image>();
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0) return;
            var index = (int)((Time.unscaledTime + phaseSeconds) * framesPerSecond) % frames.Length;
            if (image.sprite != frames[index]) image.sprite = frames[index];
        }
    }
}
