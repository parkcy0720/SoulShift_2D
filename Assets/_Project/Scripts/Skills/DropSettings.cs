using UnityEngine;

namespace SoulShift.Skills
{
    public enum DropPolicy { CoinOrPotion = 0, CoinAndOptionalPotion = 1 }

    [CreateAssetMenu(fileName = "DropSettings", menuName = "Soul Shift/Skills/Drop Settings")]
    public sealed class DropSettings : ScriptableObject
    {
        [SerializeField] private DropPolicy policy;
        [SerializeField] private DropDefinition coin;
        [SerializeField] private DropDefinition potion;
        [SerializeField, Tooltip("Coin Or Potion 정책 전용. 0~1: 코인 확률, 나머지는 물약. -1은 미설정.")]
        private float coinProbability = -1f;
        [SerializeField, Tooltip("Coin And Optional Potion 정책 전용. 코인은 항상 지급하며 0~1 확률로 물약도 추가합니다. -1은 미설정.")]
        private float potionProbability = -1f;

        public bool IsValid => coin != null && coin.IsValid && coin.Kind == DropKind.Coin
            && potion != null && potion.IsValid && potion.Kind == DropKind.Potion
            && (policy == DropPolicy.CoinOrPotion ? IsProbability(coinProbability)
                : policy == DropPolicy.CoinAndOptionalPotion && IsProbability(potionProbability));

        // The caller supplies a sample in [0, 1). This API does not consume Unity's random state.
        public bool TryChoose(float sample, out DropDefinition definition)
        {
            definition = null;
            // A single-result caller must not silently lose the bonus reward.
            if (policy != DropPolicy.CoinOrPotion || !IsValid || !IsSample(sample)) return false;
            definition = sample < coinProbability ? coin : potion;
            return true;
        }

        /// <summary>Plans one or two rewards using one sample in [0,1), without consuming Random state.</summary>
        public bool TryChooseRewards(float sample, out DropDefinition first, out DropDefinition second)
        {
            first = second = null;
            if (!IsValid || !IsSample(sample)) return false;
            if (policy == DropPolicy.CoinOrPotion)
                first = sample < coinProbability ? coin : potion;
            else
            {
                first = coin;
                if (sample < potionProbability) second = potion;
            }
            return true;
        }

        private static bool IsProbability(float value) => IsFinite(value) && value >= 0f && value <= 1f;
        private static bool IsSample(float value) => IsFinite(value) && value >= 0f && value < 1f;
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
