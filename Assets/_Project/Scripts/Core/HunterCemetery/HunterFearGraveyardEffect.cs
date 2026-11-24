using SoulShift.MapEffects;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.HunterCemetery
{
    /// <summary>
    /// 공포 묘지 맵 효과(#550): 기사·영혼을 뺀 육체의 이동 속도를 30% 줄인다(배율 0.7: 마법사 3.5·암살자 4.2·골렘 2.8).
    /// 특정 묘비·타일을 밟을 때가 아니라 맵이 켜져 있는 동안 계속 적용한다. 면역은 <see cref="IMapEffectContext.IsImmune"/>만 쓴다.
    /// 상점 쉴드 중에는 걸지 않는다. 다른 둔화와는 곱하지 않고 더 강한 하나만 쓴다(PlayerStatusEffects의 맵 둔화 채널).
    /// Remove에서 걸었던 둔화를 반드시 해제한다.
    /// </summary>
    public sealed class HunterFearGraveyardEffect : IMapEffect
    {
        public const float SpeedMultiplier = 0.7f;

        private readonly PlayerStateController player;
        private PlayerStatusEffects status;
        private IMapEffectContext context;

        public HunterFearGraveyardEffect(PlayerStateController target) => player = target;

        /// <summary>지금 이 효과가 플레이어에게 둔화를 걸고 있는지.</summary>
        public bool IsSlowing { get; private set; }

        public void Apply(IMapEffectContext value)
        {
            context = value;
            Evaluate();
        }

        public void Tick(float deltaTime) => Evaluate();

        // 정지 중에도 이미 걸린 둔화는 유지한다(전환 연출이 끝나거나 맵이 지워질 때까지). 재개 때 다시 판정한다.
        public void Pause() { }

        public void Resume() => Evaluate();

        public void Remove()
        {
            context = null;
            Release();
        }

        // 몸이 바뀌거나 쉴드가 켜져도 다음 프레임에 면역·쉴드를 다시 읽어 걸거나 푼다.
        private void Evaluate()
        {
            if (context == null || player == null) { Release(); return; }
            if (status == null) status = player.GetComponent<PlayerStatusEffects>();
            var affected = status != null && player.Form == PlayerForm.Body && !player.IsGameOverRequested
                && !player.IsShielded && !context.IsImmune;
            if (affected) IsSlowing = status.SetMapSlow(SpeedMultiplier);
            else Release();
        }

        private void Release()
        {
            if (status != null) status.ClearMapSlow();
            IsSlowing = false;
        }
    }
}
