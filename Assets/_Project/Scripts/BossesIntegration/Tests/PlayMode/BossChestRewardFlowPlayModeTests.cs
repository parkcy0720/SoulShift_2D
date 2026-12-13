#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// #690 보스 상자 3종 보상 흐름: 개봉 이벤트 1회, 확인 전 지급 없음·중복 개봉 방지, 확인 후 코인·HP·환경 공격 1회,
    /// 화면 없을 때 자동 수령 폴백, 기존 선택 화면(SelectionRequested) 호환, 지워진 상자의 늦은 확인.
    /// 지급은 스파이로 센다(실제 코인 지갑·HP 지급은 BossChestImmediateRewardPlayModeTests가 확인한다). BossChest는 Assembly-CSharp라 리플렉션으로 쓴다.
    /// </summary>
    public sealed class BossChestRewardFlowPlayModeTests
    {
        private static readonly BossChestTier Tier1 = new BossChestTier(0, 10, 10, 30);

        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        private sealed class RewardSpy : IBossChestRewardSpawner
        {
            public int Calls;
            public int FailFirst; // 앞의 n번 호출은 실패(false)
            public int CoinGrants;
            public int HealGrants;

            public bool SpawnRewards(BossChestOpenInfo info)
            {
                Calls++;
                if (Calls <= FailFirst) return false;
                var progress = info.Progress ?? new BossChestRewardProgress();
                if (progress.CoinsSpawned < info.Tier.coinCount) { progress.CoinsSpawned = info.Tier.coinCount; CoinGrants++; }
                if (!progress.PotionSpawned) { progress.PotionSpawned = true; HealGrants++; }
                return true;
            }
        }

        private sealed class EnvSpy : IBossChestEnvironmentGrant
        {
            public int Attempts;
            public int Granted;
            public bool Allow = true;
            public int LastId = -99;

            public bool TryGrant(int environmentAttackId)
            {
                Attempts++;
                LastId = environmentAttackId;
                if (!Allow) return false;
                Granted++;
                return true;
            }
        }

        private static Type ChestType()
        {
            var type = Type.GetType("SoulShift.Bosses.BossChest, Assembly-CSharp");
            Assert.IsNotNull(type);
            return type;
        }

        private Component MakeChest(IBossChestRewardSpawner rewards, EnvSpy env, int envId, bool autoClaim)
        {
            var go = new GameObject("RewardFlowChest");
            created.Add(go);
            go.transform.position = new Vector3(70f, 71f);
            go.AddComponent<BoxCollider2D>().isTrigger = true;
            var chest = go.AddComponent(ChestType());
            ChestType().GetMethod("Initialize").Invoke(chest, new object[] { 0, Tier1, rewards });
            ChestType().GetMethod("ConfigureRewardFlow").Invoke(chest, new object[] { env, envId, autoClaim });
            return chest;
        }

        private static bool Open(Component chest) => (bool)ChestType().GetMethod("TryOpen").Invoke(chest, null);
        private static bool Bool(Component chest, string property) => (bool)ChestType().GetProperty(property).GetValue(chest);

        private sealed class Offers
        {
            public readonly List<BossChestRewardSession> Sessions = new List<BossChestRewardSession>();
        }

        private static Offers Listen(Component chest)
        {
            var offers = new Offers();
            var ev = ChestType().GetEvent("RewardOffered");
            Action<object, BossChestRewardSession> handler = (c, s) => offers.Sessions.Add(s);
            ev.AddEventHandler(chest, Delegate.CreateDelegate(ev.EventHandlerType, handler.Target, handler.Method));
            return offers;
        }

        private sealed class Legacy
        {
            public int Count;
            public void On(object chest) => Count++;
        }

        private static Legacy ListenLegacy(Component chest)
        {
            var legacy = new Legacy();
            var ev = ChestType().GetEvent("SelectionRequested");
            ev.AddEventHandler(chest, Delegate.CreateDelegate(ev.EventHandlerType, legacy, typeof(Legacy).GetMethod("On")));
            return legacy;
        }

        [Test]
        public void Open_PublishesOfferOnce_GrantsNothingBeforeConfirm_AndLocksChest()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 1, true);
            var offers = Listen(chest);

            Assert.IsTrue(Open(chest));

            Assert.AreEqual(1, offers.Sessions.Count, "개봉 이벤트 1회");
            var context = offers.Sessions[0].Context;
            Assert.AreEqual(100, context.Coins);
            Assert.AreEqual(30, context.HealAmount);
            Assert.AreEqual(1, context.EnvironmentAttackId);
            Assert.AreEqual(0, context.SpawnIndex);
            Assert.AreEqual(new Vector2(70f, 71f), context.Position);
            Assert.AreEqual(0, rewards.Calls, "확인 전에는 코인·HP 지급 없음");
            Assert.AreEqual(0, env.Attempts, "확인 전에는 환경 공격 지급 없음");
            Assert.IsFalse(Bool(chest, "CanOpen"), "확인 전 중복 개봉 방지");
            Assert.IsFalse(Open(chest));
            Assert.AreEqual(1, offers.Sessions.Count);
        }

        [Test]
        public void Confirm_GrantsAllThreeOnce_ThenSecondConfirmIsIgnored_AndChestConsumed()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 2, true);
            var offers = Listen(chest);
            Open(chest);

            Assert.AreEqual(BossChestConfirmResult.Claimed, offers.Sessions[0].Confirm());
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(1, rewards.HealGrants);
            Assert.AreEqual(1, env.Granted);
            Assert.AreEqual(2, env.LastId);
            Assert.IsTrue(Bool(chest, "IsConsumed"));
            Assert.IsTrue(Bool(chest, "RewardsClaimed"));

            Assert.AreEqual(BossChestConfirmResult.AlreadyClaimed, offers.Sessions[0].Confirm());
            Assert.IsFalse(Open(chest), "소비된 상자는 다시 열리지 않는다");
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(1, env.Granted);
        }

        [Test]
        public void Dismiss_GrantsNothing_ReopenOffersAgain_ThenConfirmGrantsOnce()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 0, true);
            var offers = Listen(chest);
            Open(chest);

            offers.Sessions[0].Dismiss();
            Assert.AreEqual(0, rewards.Calls);
            Assert.AreEqual(BossChestConfirmResult.NotActive, offers.Sessions[0].Confirm(), "닫은 세션은 더 쓸 수 없다");
            Assert.IsTrue(Bool(chest, "CanOpen"), "닫으면 E로 다시 열 수 있다");

            Assert.IsTrue(Open(chest));
            Assert.AreEqual(2, offers.Sessions.Count);
            Assert.AreEqual(BossChestConfirmResult.Claimed, offers.Sessions[1].Confirm());
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(1, env.Granted);
        }

        [Test]
        public void EnvironmentBlocked_KeepsCoinsAndHp_ReopenRetriesOnlyTheEnvironmentAttack()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy { Allow = false };
            var chest = MakeChest(rewards, env, 1, true);
            var offers = Listen(chest);
            Open(chest);

            Assert.AreEqual(BossChestConfirmResult.EnvironmentBlocked, offers.Sessions[0].Confirm());
            Assert.AreEqual(1, rewards.CoinGrants, "코인은 이미 지급");
            Assert.AreEqual(1, rewards.HealGrants);
            Assert.IsFalse(Bool(chest, "IsConsumed"));
            Assert.IsTrue(Bool(chest, "CanOpen"), "보류되어 다시 열 수 있다");

            env.Allow = true;
            Assert.IsTrue(Open(chest));
            Assert.AreEqual(0, offers.Sessions[1].Context.Coins, "이미 준 코인은 재개봉 화면에 다시 표시하지 않는다");
            Assert.AreEqual(0, offers.Sessions[1].Context.HealAmount);
            Assert.AreEqual(BossChestConfirmResult.Claimed, offers.Sessions[1].Confirm());
            Assert.AreEqual(1, rewards.CoinGrants, "코인·HP는 중복 지급하지 않는다");
            Assert.AreEqual(1, rewards.HealGrants);
            Assert.AreEqual(1, env.Granted);
            Assert.AreEqual(2, env.Attempts);
        }

        [Test]
        public void RewardFailed_KeepsSessionActive_RetryGrantsOnce()
        {
            var rewards = new RewardSpy { FailFirst = 1 }; var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 0, true);
            var offers = Listen(chest);
            Open(chest);

            Assert.AreEqual(BossChestConfirmResult.RewardFailed, offers.Sessions[0].Confirm());
            Assert.AreEqual(0, env.Attempts, "코인·HP가 끝나기 전에는 환경 공격을 주지 않는다");
            Assert.IsFalse(Bool(chest, "CanOpen"), "화면은 그대로 열려 있다");

            Assert.AreEqual(BossChestConfirmResult.Claimed, offers.Sessions[0].Confirm());
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(1, env.Granted);
        }

        [Test]
        public void AutomaticClaimFailure_UnlocksChestAndAllowsRetry()
        {
            var rewards = new RewardSpy { FailFirst = 1 };
            var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 0, true);

            Assert.IsFalse(Open(chest));
            Assert.IsTrue(Bool(chest, "CanOpen"));
            Assert.IsTrue(Open(chest));
            Assert.IsTrue(Bool(chest, "RewardsClaimed"));
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(1, rewards.HealGrants);
            Assert.AreEqual(1, env.Granted);
        }

        [Test]
        public void NoEnvironmentAttack_StillClaimsCoinsAndHp()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, BossChestRewardContext.NoEnvironmentAttack, true);
            var offers = Listen(chest);
            Open(chest);

            Assert.IsFalse(offers.Sessions[0].Context.HasEnvironmentAttack);
            Assert.AreEqual(BossChestConfirmResult.Claimed, offers.Sessions[0].Confirm());
            Assert.AreEqual(0, env.Attempts);
            Assert.AreEqual(1, rewards.CoinGrants);
        }

        [Test]
        public void NoScreen_AutoClaimsAllThreeOnOpen_NoWorldPickups()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 1, true);

            Assert.IsTrue(Open(chest));

            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(1, rewards.HealGrants);
            Assert.AreEqual(1, env.Granted);
            Assert.IsTrue(Bool(chest, "IsConsumed"));
            Assert.IsFalse(Open(chest), "중복 개봉 없음");
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(0, Object.FindObjectsByType<DropItem>(FindObjectsSortMode.None).Length, "바닥 오브젝트 없음");
        }

        [Test]
        public void NoScreen_EnvironmentBlocked_DoesNotLockUp_ReopenRetries()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy { Allow = false };
            var chest = MakeChest(rewards, env, 1, true);

            Assert.IsTrue(Open(chest));
            Assert.IsFalse(Bool(chest, "IsConsumed"));
            Assert.IsTrue(Bool(chest, "CanOpen"), "게임이 막히지 않는다");

            env.Allow = true;
            Assert.IsTrue(Open(chest));
            Assert.IsTrue(Bool(chest, "IsConsumed"));
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(1, env.Granted);
        }

        [Test]
        public void AutoClaimOff_NoScreen_KeepsLegacyDeferral()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 1, false);

            Assert.IsTrue(Open(chest));
            Assert.AreEqual(1, rewards.CoinGrants, "기존 흐름: 코인·HP는 열 때 즉시");
            Assert.AreEqual(0, env.Attempts, "환경 공격은 기존 선택 흐름 몫");
            Assert.IsTrue(Bool(chest, "CanOpen"));
        }

        [Test]
        public void LegacySelectionScreen_PresentWithAutoClaim_KeepsOldFlow_NoAutoEnvironmentGrant()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 1, true);
            var legacy = ListenLegacy(chest);

            Assert.IsTrue(Open(chest));

            Assert.AreEqual(1, legacy.Count, "기존 선택창 요청 1회");
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(0, env.Attempts, "D 화면이 오기 전까지 환경 공격은 기존 선택 흐름 몫");
            Assert.IsFalse(Bool(chest, "CanOpen"));
        }

        [Test]
        public void OfferSubscriber_SuppressesLegacySelectionRequest()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 1, true);
            var legacy = ListenLegacy(chest);
            var offers = Listen(chest);

            Open(chest);

            Assert.AreEqual(0, legacy.Count);
            Assert.AreEqual(1, offers.Sessions.Count);
            Assert.AreEqual(0, rewards.Calls);
        }

        [Test]
        public void ChestDestroyedBeforeConfirm_LateConfirmGrantsNothing()
        {
            var rewards = new RewardSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 1, true);
            var offers = Listen(chest);
            Open(chest);

            Object.DestroyImmediate(chest.gameObject); // 새 판 시작(ClearChests)과 같은 결과

            Assert.AreEqual(BossChestConfirmResult.NotActive, offers.Sessions[0].Confirm());
            Assert.AreEqual(0, rewards.Calls);
            Assert.AreEqual(0, env.Attempts);
        }

        [Test]
        public void NoScreen_AutoClaimFails_UnlocksChest_AndSecondTryGrantsOnce()
        {
            var rewards = new RewardSpy { FailFirst = 2 }; var env = new EnvSpy();
            var chest = MakeChest(rewards, env, 1, true);

            Assert.IsFalse(Open(chest), "무화면 자동 수령 실패는 개봉 실패");
            Assert.IsFalse(Bool(chest, "IsSelectionActive"), "실패 뒤 선택 잠금이 남지 않는다");
            Assert.IsTrue(Bool(chest, "CanOpen"), "재개봉 가능");
            Assert.IsFalse(Bool(chest, "RewardsClaimed"));
            Assert.AreEqual(0, env.Attempts, "코인·HP 실패 시 환경 공격은 시도하지 않는다");

            Assert.IsFalse(Open(chest), "연속 실패도 매번 잠금 없이 한 번씩만 시도한다");
            Assert.IsTrue(Bool(chest, "CanOpen"));
            Assert.AreEqual(2, rewards.Calls, "E 한 번에 지급 시도 한 번(루프 없음)");

            Assert.IsTrue(Open(chest), "세 번째 시도 성공");
            Assert.AreEqual(1, rewards.CoinGrants);
            Assert.AreEqual(1, rewards.HealGrants);
            Assert.AreEqual(1, env.Granted);
            Assert.IsTrue(Bool(chest, "RewardsClaimed"));
            Assert.IsTrue(Bool(chest, "IsConsumed"));
        }

        [Test]
        public void NoScreen_AutoClaimFailsAfterPartialGrant_RetryDoesNotDuplicate()
        {
            var rewards = new PartialSpy(); var env = new EnvSpy();
            var chest = MakeChest(rewards, env, -1, true);

            Assert.IsFalse(Open(chest), "코인만 들어가고 HP 실패");
            Assert.IsTrue(Bool(chest, "CanOpen"));
            Assert.AreEqual(1, rewards.CoinGrants);

            Assert.IsTrue(Open(chest));
            Assert.AreEqual(1, rewards.CoinGrants, "이미 넣은 코인은 건너뛴다");
            Assert.AreEqual(1, rewards.HealGrants);
        }

        private sealed class PartialSpy : IBossChestRewardSpawner
        {
            public int CoinGrants;
            public int HealGrants;
            private bool healFailed;

            public bool SpawnRewards(BossChestOpenInfo info)
            {
                var progress = info.Progress ?? new BossChestRewardProgress();
                if (progress.CoinsSpawned < info.Tier.coinCount) { progress.CoinsSpawned = info.Tier.coinCount; CoinGrants++; }
                if (!healFailed) { healFailed = true; return false; }
                if (!progress.PotionSpawned) { progress.PotionSpawned = true; HealGrants++; }
                return true;
            }
        }
    }
}
#endif
