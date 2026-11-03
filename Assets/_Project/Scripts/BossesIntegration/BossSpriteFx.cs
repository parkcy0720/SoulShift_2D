using SoulShift.Bosses;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 스프라이트 프레임을 한 번 재생하고 스스로 사라지는 보스 FX(cast·충격파·먼지 등). 이벤트 시점에 한 번 만들며 반복 생성하지 않는다.
    /// 시간은 deltaTime이라 일시정지 중에는 멈추고, 재생이 끝나거나 새 런 시작(GameFlow.RunResetRequested)에 파괴된다.
    /// 만든 쪽(보스)이 이미 파괴돼도 정리되도록 정리 책임을 FX 자신에게 둔다. 보스 사망·비활성 때는 만든 쪽이 Cancel을 부른다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BossSpriteFx : MonoBehaviour
    {
        public const string ObjectName = "BossSpriteFx";

        private Sprite[] frames;
        private float fps;
        private float elapsed;
        private SpriteRenderer spriteRenderer;
        private GameFlow subscribedFlow;

        /// <summary>지금 보이는 프레임 번호(테스트·표시용). 끝났으면 -1.</summary>
        public int CurrentFrame { get; private set; } = -1;

        public Sprite[] Frames => frames;

        /// <summary>FX를 만든다. frames가 비었거나 fps가 0 이하이면 만들지 않고 null.</summary>
        public static BossSpriteFx Play(Sprite[] frames, float fps, Vector3 position, float scale,
            int sortingLayerId, int sortingOrder, UnityEngine.SceneManagement.Scene scene = default)
        {
            if (frames == null || frames.Length == 0 || fps <= 0f)
            {
                return null;
            }

            var go = new GameObject(ObjectName);
            go.transform.position = position;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
            var fx = go.AddComponent<BossSpriteFx>();
            fx.frames = frames;
            fx.fps = fps;
            fx.spriteRenderer = renderer;
            fx.Apply(0);
            if (scene.IsValid() && go.scene != scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            }

            return fx;
        }

        /// <summary>즉시 끈 뒤 파괴한다. 같은 프레임에 새 FX가 생겨도 겹쳐 보이지 않는다.</summary>
        public void Cancel()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnEnable() => Subscribe();

        private void Start() => Subscribe();

        private void OnDisable()
        {
            if (subscribedFlow != null)
            {
                subscribedFlow.RunResetRequested -= OnRunResetRequested;
                subscribedFlow = null;
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            var index = BossFxMath.FrameIndex(elapsed, fps, frames.Length);
            if (index < 0)
            {
                Destroy(gameObject);
                return;
            }

            if (index != CurrentFrame)
            {
                Apply(index);
            }
        }

        private void Apply(int index)
        {
            CurrentFrame = index;
            spriteRenderer.sprite = frames[index];
        }

        private void Subscribe()
        {
            var flow = GameFlow.Instance;
            if (flow == null || flow == subscribedFlow)
            {
                return;
            }

            if (subscribedFlow != null)
            {
                subscribedFlow.RunResetRequested -= OnRunResetRequested;
            }

            subscribedFlow = flow;
            subscribedFlow.RunResetRequested += OnRunResetRequested;
        }

        private void OnRunResetRequested() => Destroy(gameObject);
    }
}
