using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// BossDirector가 밖에 내놓는 계약. 보상을 지급하는 쪽과, Core 어셈블리를 직접 참조할 수 없는 테스트가 이 인터페이스로 구독한다.
    /// </summary>
    public interface IBossDirector
    {
        /// <summary>보스를 하나 생성한 뒤 호출된다. (등장 인덱스, 인스턴스)</summary>
        event Action<int, GameObject> BossSpawned;

        /// <summary>보스가 죽을 때 인스턴스당 한 번만 호출된다. (등장 인덱스, 보상 코인, 보상 HP)</summary>
        event Action<int, int, int> BossDefeated;

        /// <summary>이번 런에서 지금 살아 있는 보스 수.</summary>
        int AliveCount { get; }

        /// <summary>이번 런에서 이 인덱스의 보스를 이미 생성했는지.</summary>
        bool HasSpawned(int index);
    }
}
