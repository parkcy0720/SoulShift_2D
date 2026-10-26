using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>플레이어 빙의 시스템이 의존하는 최소 시체 계약.</summary>
    public interface IPossessableCorpse
    {
        string BodyId { get; }
        EnemyDefinition Definition { get; }
        Transform Transform { get; }
        bool IsAvailable { get; }
        float RemainingLifetime { get; }
        bool TryConsume();
    }
}
