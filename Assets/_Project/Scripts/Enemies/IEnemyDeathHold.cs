namespace SoulShift.Enemies
{
    /// <summary>
    /// 사망 연출이 끝날 때까지 본체를 남겨 두려는 컴포넌트가 구현한다(보스 사망 모션 등).
    /// EnemyLifecycle2D는 시체를 남기지 않는 개체를 바로 Destroy하는데, 이 값이 true면 대신 Destroy하지 않고 구현한 쪽이 정리한다.
    /// 값은 사망 이벤트 구독 순서와 무관하게 정해져야 한다(컴포넌트가 켜져 있으면 true).
    /// </summary>
    public interface IEnemyDeathHold
    {
        bool HoldsBodyUntilDone { get; }
    }
}
