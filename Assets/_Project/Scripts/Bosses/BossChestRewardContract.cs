using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 상자 보상 이벤트 계약(#690, 결정 문서 §3). 상자를 열면 환경 공격·코인·체력 물약 3종을 함께 보여 주고
    /// 확인 버튼 한 번으로 모두 지급한다(고르지 않는다). B는 이 계약과 BossChest/BossChestSpawner를, C는 지급 API를, D는 화면을 맡는다.
    /// 환경 공격 id는 (int)EnvironmentAttackKind다(이 어셈블리는 EnvironmentAttacks를 참조하지 않아 int로 둔다). 값 -1은 환경 공격 없음.
    /// 수치·정책은 모두 시험값(TBD)이다.
    /// </summary>
    public readonly struct BossChestRewardContext
    {
        public const int NoEnvironmentAttack = -1;

        public readonly int SpawnIndex;
        public readonly Vector2 Position;
        /// <summary>지급할 코인 합계(개수×개당 값).</summary>
        public readonly int Coins;
        /// <summary>지급할 체력 물약 회복량.</summary>
        public readonly int HealAmount;
        /// <summary>지급할 환경 공격 종류 id. NoEnvironmentAttack이면 없음.</summary>
        public readonly int EnvironmentAttackId;

        public BossChestRewardContext(int spawnIndex, Vector2 position, int coins, int healAmount, int environmentAttackId)
        {
            SpawnIndex = spawnIndex;
            Position = position;
            Coins = coins;
            HealAmount = healAmount;
            EnvironmentAttackId = environmentAttackId;
        }

        public bool HasEnvironmentAttack => EnvironmentAttackId != NoEnvironmentAttack;
    }

    /// <summary>화면이 확인(Confirm)을 눌렀을 때 B가 돌려주는 결과.</summary>
    public enum BossChestConfirmResult
    {
        /// <summary>3종 지급을 마쳤다. 상자는 소비되고 화면을 닫아도 된다.</summary>
        Claimed,
        /// <summary>코인·HP 지급이 실패했다(지갑·플레이어 없음). 화면을 유지하고 다시 Confirm할 수 있다. 이미 넣은 것은 중복되지 않는다.</summary>
        RewardFailed,
        /// <summary>코인·HP는 지급했지만 환경 공격을 넣을 수 없다(종류 5개·슬롯 가득, AD-Q44 TBD). 상자는 보류되어 E로 다시 열 수 있고, 다시 열면 환경 공격만 다시 시도한다.</summary>
        EnvironmentBlocked,
        /// <summary>이미 지급을 마친 세션이다. 아무것도 하지 않는다.</summary>
        AlreadyClaimed,
        /// <summary>세션이 더 이상 유효하지 않다(보류·소비·새 판으로 지워짐). 아무것도 하지 않는다.</summary>
        NotActive,
    }

    /// <summary>
    /// 상자 개봉 한 번에 대응하는 화면용 세션. D의 화면은 BossChest.RewardOffered로 받은 세션의
    /// Context를 표시하고, 확인 버튼에서 Confirm()을, 화면을 지우거나 닫을 때 Dismiss()를 부른다.
    /// 확인 전에는 상자가 잠겨 중복 개봉·중복 지급이 없다.
    /// </summary>
    public sealed class BossChestRewardSession
    {
        private readonly Func<BossChestConfirmResult> confirm;
        private readonly Action dismiss;

        public BossChestRewardContext Context { get; }

        public BossChestRewardSession(BossChestRewardContext context, Func<BossChestConfirmResult> confirm, Action dismiss)
        {
            Context = context;
            this.confirm = confirm;
            this.dismiss = dismiss;
        }

        /// <summary>확인 버튼. 3종을 한 번만 지급한다.</summary>
        public BossChestConfirmResult Confirm() => confirm != null ? confirm() : BossChestConfirmResult.NotActive;

        /// <summary>확인하지 않고 화면을 닫았다. 아무것도 지급하지 않고 상자를 보류해 E로 다시 열 수 있게 한다.</summary>
        public void Dismiss() => dismiss?.Invoke();
    }

    /// <summary>
    /// 환경 공격 지급 접점(C #691). 지급 규칙(5개 한도·슬롯)은 C의 쪽이 정하고 B는 호출 시점만 정한다.
    /// true면 지급했다. false면 지급하지 못했다(상자는 보류).
    /// </summary>
    public interface IBossChestEnvironmentGrant
    {
        bool TryGrant(int environmentAttackId);
    }

    /// <summary>환경 공격 종류를 정하는 임시 정책(AD-Q44 TBD). BossChestSettings(Inspector)에서 고른다.</summary>
    public enum BossChestEnvironmentPolicy
    {
        /// <summary>보스 번호 순환: spawnIndex % 종류 수. 결정적이다(1차 중간=0번, 2차 중간=1번).</summary>
        CycleBySpawnIndex = 0,
        /// <summary>Inspector의 고정 종류.</summary>
        Fixed = 1,
        /// <summary>환경 공격을 주지 않는다(코인·HP만).</summary>
        None = 2,
    }
}
