using System;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>스폰·보상·보스 진행 시스템이 구독할 수 있는 사망 결과.</summary>
    public readonly struct EnemyDeathInfo
    {
        public EnemyDeathInfo(string enemyId, GameObject enemyObject, Vector3 position, DamageInfo finalBlow)
        {
            EnemyId = enemyId;
            EnemyObject = enemyObject;
            Position = position;
            FinalBlow = finalBlow;
        }

        public string EnemyId { get; }
        public GameObject EnemyObject { get; }
        public Vector3 Position { get; }
        public DamageInfo FinalBlow { get; }
    }

    public static class EnemyDeathEvents
    {
        public static event Action<EnemyDeathInfo> Died;

        internal static void Raise(EnemyDeathInfo info) => Died?.Invoke(info);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Died = null;
    }
}
