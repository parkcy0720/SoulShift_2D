using System;
using UnityEngine;

namespace SoulShift.Combat
{
    /// <summary>유효 피해가 확정된 순간의 연출 알림. 사망 처리 전에 위치와 모습을 읽을 수 있다.</summary>
    public static class ImpactEvents
    {
        public static event Action<GameObject, DamageInfo, bool> Accepted;

        public static void Raise(GameObject target, DamageInfo damage, bool lethal) =>
            Accepted?.Invoke(target, damage, lethal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Accepted = null;
    }
}
