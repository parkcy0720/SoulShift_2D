using System;

namespace SoulShift.EnvironmentAttacks
{
    /// <summary>
    /// 일회용 환경 공격 보유 수량 규칙(순수). 종류당 최대 <see cref="EnvironmentAttackRules.MaxHoldPerKind"/>개이고,
    /// 상자 선택 결과는 TryAdd, 사용(슬롯 소비)은 TryUse로 처리한다. 슬롯 번호·입력은 C(#414)가 이 객체를 읽어 연결한다.
    /// </summary>
    public sealed class EnvironmentAttackHoldings
    {
        private readonly int[] counts = new int[EnvironmentAttackRules.KindCount];

        /// <summary>수량이 바뀔 때마다 (종류, 새 수량)으로 불린다.</summary>
        public event Action<EnvironmentAttackKind, int> Changed;

        public int Count(EnvironmentAttackKind kind) => EnvironmentAttackRules.IsValidKind(kind) ? counts[(int)kind] : 0;

        /// <summary>해당 종류가 이미 최대(5개)인가. 잘못된 종류는 true로 보아 추가를 막는다.</summary>
        public bool IsFull(EnvironmentAttackKind kind) => !EnvironmentAttackRules.IsValidKind(kind) || counts[(int)kind] >= EnvironmentAttackRules.MaxHoldPerKind;

        /// <summary>1개 추가. 가득 찼거나 종류가 잘못되면 false(수량 불변, 상자 선택은 보류해야 한다).</summary>
        public bool TryAdd(EnvironmentAttackKind kind)
        {
            if (IsFull(kind)) return false;
            counts[(int)kind]++;
            Changed?.Invoke(kind, counts[(int)kind]);
            return true;
        }

        /// <summary>1개 소비. 없으면 false.</summary>
        public bool TryUse(EnvironmentAttackKind kind)
        {
            if (Count(kind) <= 0) return false;
            counts[(int)kind]--;
            Changed?.Invoke(kind, counts[(int)kind]);
            return true;
        }

        /// <summary>모든 수량을 0으로(새 판 초기화용, 호출 시점은 C가 정한다).</summary>
        public void Clear()
        {
            for (var i = 0; i < counts.Length; i++)
            {
                if (counts[i] == 0) continue;
                counts[i] = 0;
                Changed?.Invoke((EnvironmentAttackKind)i, 0);
            }
        }
    }
}
