namespace SoulShift.Combat
{
    /// <summary>피해를 받을 수 있는 런타임 대상의 공용 계약.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        float CurrentHealth { get; }
        float MaxHealth { get; }
        bool TryTakeDamage(DamageInfo damage);
    }
}
