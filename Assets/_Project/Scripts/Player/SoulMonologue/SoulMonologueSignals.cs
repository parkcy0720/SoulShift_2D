using System;
using SoulShift.Player.Monologue;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>#629의 실제 사건 발생 지점에서 호출할 A 소유 인터페이스. 일반 적 생성 알림을 웨이브로 대체하지 않는다.</summary>
    public static class SoulMonologueSignals
    {
        public static event Action<SoulMonologueCue> CueRaised;
        public static void NotifyWaveStarted() => CueRaised?.Invoke(SoulMonologueCue.Wave);
        public static void NotifyEliteSpawned() => CueRaised?.Invoke(SoulMonologueCue.Elite);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => CueRaised = null;
    }
}
