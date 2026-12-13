using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 웨이브 이벤트(#629)로 만든 적에 붙는 표식. SpawnDirector.CountAlive()가 이 표식이 있는 적은 세지 않아,
    /// 웨이브 적이 많아도 일반 생성(구간 최대 15·25·35)이 멈추지 않는다. 적이 사라지면 표식도 함께 사라진다.
    /// </summary>
    public sealed class WaveSpawnedEnemy : MonoBehaviour
    {
        /// <summary>몸 적 4종(잡몹이 아님)인지. 웨이브 4종 동시 마릿수 상한(WaveEventSettings.MaxAliveWaveBodies)이 센다.</summary>
        public bool IsBody;
    }
}
