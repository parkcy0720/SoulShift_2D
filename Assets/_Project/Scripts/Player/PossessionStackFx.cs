using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 빙의 스택 임계 도달(PossessionStacks.TierReached) 때 레벨업 이펙트를, 최대 단계(50스택)에서는 뾰로롱 이펙트를 더해 보여 준다(#426).
    /// PossessionSystem이 코드로 붙인다(공용 Player 프리팹을 고치지 않는다). 프레임은 Resources/PossessionStackFx 에셋에서 읽는다.
    /// 시간은 Time.deltaTime으로 세므로 일시정지 중에는 이펙트도 멈춘다. 소리는 SoulSfxBindings(#427)가 같은 이벤트로 낸다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PossessionStackFx : MonoBehaviour
    {
        private sealed class Layer
        {
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public float Time;
            public bool Playing;
        }

        private PossessionStacks stacks;
        private PossessionStackFxAsset asset;
        private SpriteRenderer main;
        private readonly Layer levelUp = new Layer();
        private readonly Layer unlock = new Layer();

        /// <summary>어느 이펙트든 재생 중이면 true. 점검과 테스트가 쓴다.</summary>
        public bool IsPlaying => levelUp.Playing || unlock.Playing;

        private void Awake()
        {
            main = GetComponent<SpriteRenderer>();
            asset = Resources.Load<PossessionStackFxAsset>(PossessionStackFxAsset.ResourceName);
            if (asset == null)
                Debug.LogWarning($"{name}: Resources/{PossessionStackFxAsset.ResourceName} 에셋이 없어 빙의 스택 이펙트를 건너뜁니다.", this);
        }

        private void OnEnable()
        {
            if (!TryGetComponent(out stacks)) return;
            stacks.TierPresented += OnTierReached;
            stacks.Reset += StopAll;
        }

        private void OnDisable()
        {
            if (stacks != null)
            {
                stacks.TierPresented -= OnTierReached;
                stacks.Reset -= StopAll;
            }
            StopAll();
        }

        /// <summary>임계 단계 도달 시 재생할 이펙트 종류. 모든 단계에서 레벨업, 최대 단계는 뾰로롱을 더한다(소리 규칙과 같음).</summary>
        public static (bool levelUp, bool unlock) EffectsForTier(int tier, int maxTier)
        {
            if (tier <= 0) return (false, false);
            return (true, tier >= maxTier);
        }

        private void OnTierReached(BodyDefinition body, int tier)
        {
            if (asset == null || stacks == null) return;
            var maxTier = PossessionStackRules.Tier(stacks.MaxStacks, stacks.StepSize, stacks.MaxStacks);
            var (playLevelUp, playUnlock) = EffectsForTier(tier, maxTier);
            if (playLevelUp) Play(levelUp, "StackLevelUpFx", asset.levelUpFrames, 0);
            if (playUnlock) Play(unlock, "StackUnlockFx", asset.unlockFrames, 1);
        }

        private void Play(Layer layer, string objectName, Sprite[] frames, int orderOffset)
        {
            if (frames == null || frames.Length == 0) return;
            if (layer.Renderer == null)
            {
                var child = new GameObject(objectName);
                child.transform.SetParent(transform, false);
                layer.Renderer = child.AddComponent<SpriteRenderer>();
            }

            layer.Frames = frames;
            layer.Time = 0f;
            layer.Playing = true;
            layer.Renderer.transform.localPosition = asset.offset;
            layer.Renderer.transform.localScale = Vector3.one * asset.scale;
            if (main != null)
            {
                layer.Renderer.sortingLayerID = main.sortingLayerID;
                layer.Renderer.sortingOrder = main.sortingOrder + 10 + orderOffset;
            }
            layer.Renderer.sprite = frames[0];
            layer.Renderer.enabled = true;
        }

        private void Update()
        {
            Advance(levelUp);
            Advance(unlock);
        }

        private void Advance(Layer layer)
        {
            if (!layer.Playing) return;
            layer.Time += Time.deltaTime;
            var index = Mathf.FloorToInt(layer.Time * asset.fps);
            if (index >= layer.Frames.Length) { Stop(layer); return; }
            layer.Renderer.sprite = layer.Frames[index];
        }

        private void StopAll()
        {
            Stop(levelUp);
            Stop(unlock);
        }

        private static void Stop(Layer layer)
        {
            layer.Playing = false;
            if (layer.Renderer != null) layer.Renderer.enabled = false;
        }
    }
}
