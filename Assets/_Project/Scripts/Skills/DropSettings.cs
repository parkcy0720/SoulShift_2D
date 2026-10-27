using UnityEngine;

namespace SoulShift.Skills
{
    [CreateAssetMenu(fileName = "DropSettings", menuName = "Soul Shift/Skills/Drop Settings")]
    public sealed class DropSettings : ScriptableObject
    {
        [SerializeField] private DropDefinition coin;
        [SerializeField] private DropDefinition potion;
        [SerializeField, Tooltip("0~1: 코인을 선택할 확률. 나머지는 물약입니다. -1은 미설정입니다.")]
        private float coinProbability = -1f;

        public bool IsValid => coin != null && coin.IsValid && coin.Kind == DropKind.Coin
            && potion != null && potion.IsValid && potion.Kind == DropKind.Potion
            && IsFinite(coinProbability) && coinProbability >= 0f && coinProbability <= 1f;

        // The caller supplies a sample in [0, 1). This API does not consume Unity's random state.
        public bool TryChoose(float sample, out DropDefinition definition)
        {
            definition = null;
            if (!IsValid || !IsFinite(sample) || sample < 0f || sample >= 1f) return false;
            definition = sample < coinProbability ? coin : potion;
            return true;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
